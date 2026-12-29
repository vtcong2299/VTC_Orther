using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // Đọc Spine atlas + skeleton JSON: vẽ từng slot ở tư thế gốc ra PNG cùng một khung, kèm khớp và thứ tự vẽ. Không dùng Spine Runtime
    public static class Rig2DSpine
    {
        private const int Pad = 4;
        private const int MaxCanvas = 4096;

        public struct Bone
        {
            public string Name;
            public int Parent;
            public float A, B, C, D;
            public Vector2 At;

            // đổi điểm cục bộ sang thế giới
            public Vector2 Apply(float x, float y) => new(A * x + B * y + At.x, C * x + D * y + At.y);
        }

        private class Region
        {
            public string Page;
            public bool Rotate;
            public float X, Y, W, H, OffsetX, OffsetY, OrigW, OrigH;
        }

        private class Image
        {
            public Color32[] Px;
            public int W, H;
        }

        private class Slot
        {
            public string Name;
            public int Bone;
            public int Order;
            public bool Use;
            public Image Image;
            public Vector2[] Verts;
            public Vector2[] Uvs;
            public int[] Tris;
        }

        // tìm cặp atlas và json từ một trong hai file; thiếu thì trả null
        public static (string atlas, string json) FindPair(string path)
        {
            var dir = Path.GetDirectoryName(path) ?? "";
            var name = Path.GetFileName(path);
            name = name[..name.IndexOf('.')];
            string First(params string[] suffixes) => suffixes.Select(s => Path.Combine(dir, name + s)).FirstOrDefault(File.Exists);
            return (First(".atlas", ".atlas.txt"), First(".json", ".json.txt"));
        }

        // nạp nhân vật Spine vào rig, PNG từng part ghi vào partsFolder; trả ghi chú
        public static string Load(Rig2DRig rig, string atlasPath, string jsonPath, string partsFolder)
        {
            if (Rig2DJson.Parse(File.ReadAllText(jsonPath)) is not Dictionary<string, object> json || !json.ContainsKey("bones") || !json.ContainsKey("slots")) throw new FormatException("File JSON không phải skeleton của Spine.");
            var bones = ReadBones(json);
            var regions = ReadAtlas(File.ReadAllLines(atlasPath));
            var pages = new Dictionary<string, (Image image, float scale)>();
            var skipped = new List<string>();
            var slots = ReadSlots(json, bones, regions, Path.GetDirectoryName(atlasPath), pages, skipped);
            if (slots.Count == 0) throw new InvalidOperationException("Không đọc được part nào từ file Spine.");

            // vẽ gấp đôi độ phân giải ảnh gốc để part xoay lẻ góc không bị nhoè
            var shown = slots.Where(s => s.Use).DefaultIfEmpty(slots[0]).SelectMany(s => s.Verts).ToArray();
            Vector2 min = shown.Aggregate(Vector2.Min), max = shown.Aggregate(Vector2.Max);
            var scale = Mathf.Min(pages.Values.Max(p => p.scale) * 2f, (MaxCanvas - Pad * 2) / Mathf.Max(max.x - min.x, max.y - min.y));
            int w = Mathf.CeilToInt((max.x - min.x) * scale) + Pad * 2, h = Mathf.CeilToInt((max.y - min.y) * scale) + Pad * 2;
            Vector2 ToCanvas(Vector2 p) => (p - min) * scale + new Vector2(Pad, Pad);

            Directory.CreateDirectory(partsFolder);
            foreach (var old in Directory.GetFiles(partsFolder, "*.png")) File.Delete(old);
            var bySafeName = new Dictionary<string, Slot>();
            foreach (var slot in slots.Where(s => s.Use))
            {
                var safe = string.Concat(slot.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
                while (bySafeName.ContainsKey(safe)) safe += "_2";
                bySafeName[safe] = slot;
                File.WriteAllBytes($"{partsFolder}/{safe}.png", Draw(slot, ToCanvas, w, h));
            }

            rig.sourceFolder = partsFolder;
            rig.referenceImage = "";
            rig.spineFile = jsonPath.Replace('\\', '/');
            rig.pixelsPerUnit = 100f * scale;
            Rig2DSource.Load(rig, true);
            var roles = new Dictionary<int, Rig2DPart>();
            foreach (var part in rig.parts)
            {
                var slot = bySafeName[part.name];
                part.order = slot.Order;
                if (part.role != Rig2DRole.Extra && !roles.ContainsKey(slot.Bone) && bones[slot.Bone].Parent >= 0) roles[slot.Bone] = part;
            }
            Rig2DSource.PlaceJoints(rig);
            foreach (var pair in roles) rig.joints[(int)Rig2DRig.Chain(pair.Value)[0]] = ToCanvas(bones[pair.Key].At);
            // slot thân thường gắn vào xương sống nằm trên hông: hông lấy ở xương cha
            foreach (var pair in roles.Where(p => p.Value.role == Rig2DRole.Torso)) rig.joints[0] = ToCanvas(bones[bones[pair.Key].Parent].At);
            foreach (var part in rig.parts) AttachExtra(rig, part, bySafeName[part.name].Bone, bones, roles);
            foreach (var (whole, middle) in new[] { (Rig2DRole.LegL, Rig2DBone.ShinL), (Rig2DRole.LegR, Rig2DBone.ShinR), (Rig2DRole.ArmL, Rig2DBone.ForearmL), (Rig2DRole.ArmR, Rig2DBone.ForearmR) })
            {
                if (rig.parts.Exists(p => p.role == whole)) rig.joints[(int)middle] = (rig.joints[(int)middle - 1] + rig.joints[(int)middle + 1]) / 2f;
            }

            var off = slots.Where(s => !s.Use).Select(s => s.Name).Concat(skipped).ToArray();
            return $"Đã đọc Spine {Rig2DJson.Str(Rig2DJson.Obj(json, "skeleton") ?? new(), "spine")}: {rig.parts.Count} part." + (off.Length > 0 ? " Bỏ qua: " + string.Join(", ", off) + "." : "");
        }

        // gắn part phụ theo xương Spine gần nhất có part chính; vũ khí thì theo bàn tay đang đè lên nó
        private static void AttachExtra(Rig2DRig rig, Rig2DPart part, int bone, Bone[] bones, Dictionary<int, Rig2DPart> roles)
        {
            if (part.role != Rig2DRole.Extra) return;
            if (part.bone is Rig2DBone.HandL or Rig2DBone.HandR)
            {
                foreach (var hand in rig.parts)
                {
                    if (hand.role is not (Rig2DRole.HandL or Rig2DRole.HandR) || !part.Rect.Contains(hand.center)) continue;
                    var p = hand.center - part.Rect.min;
                    if (part.Tex.GetPixel((int)p.x, (int)p.y).a < 0.5f) continue;
                    part.bone = Rig2DRig.Chain(hand)[0];
                    rig.attackWithLeft = part.bone == Rig2DBone.HandL;
                    return;
                }
            }
            for (int b = bone; b >= 0; b = bones[b].Parent)
            {
                if (!roles.TryGetValue(b, out var main)) continue;
                part.bone = Rig2DRig.Chain(main)[^1];
                return;
            }
            part.bone = Rig2DBone.Hips;
        }

        // tính ma trận thế giới của xương ở tư thế gốc, hoặc cộng thêm độ lệch của anim theo tên xương
        public static Bone[] ReadBones(Dictionary<string, object> json, Func<string, (float turn, Vector2 move, Vector2 scale)> pose = null)
        {
            var list = Rig2DJson.List(json, "bones").Cast<Dictionary<string, object>>().ToArray();
            var bones = new Bone[list.Length];
            var index = new Dictionary<string, int>();
            for (int i = 0; i < list.Length; i++)
            {
                var o = list[i];
                var (turn, move, scale) = pose?.Invoke(Rig2DJson.Str(o, "name")) ?? (0f, Vector2.zero, Vector2.one);
                float sx = Rig2DJson.Num(o, "scaleX", 1f) * scale.x, sy = Rig2DJson.Num(o, "scaleY", 1f) * scale.y;
                turn += Rig2DJson.Num(o, "rotation");
                var parentName = Rig2DJson.Str(o, "parent");
                var parent = parentName == null ? -1 : index[parentName];
                Vector2 x = Rig2DRig.Rotate(Vector2.right, turn + Rig2DJson.Num(o, "shearX")) * sx;
                Vector2 y = Rig2DRig.Rotate(Vector2.up, turn + Rig2DJson.Num(o, "shearY")) * sy;
                var at = new Vector2(Rig2DJson.Num(o, "x"), Rig2DJson.Num(o, "y")) + move;
                var b = new Bone { Name = Rig2DJson.Str(o, "name"), Parent = parent, A = x.x, B = y.x, C = x.y, D = y.y, At = at };
                if (parent >= 0)
                {
                    var p = bones[parent];
                    b.At = p.Apply(at.x, at.y);
                    (b.A, b.B, b.C, b.D) = (p.A * x.x + p.B * x.y, p.A * y.x + p.B * y.y, p.C * x.x + p.D * x.y, p.C * y.x + p.D * y.y);
                }
                bones[i] = b;
                index[b.Name] = i;
            }
            return bones;
        }

        // đọc file atlas, cả kiểu cũ (xy, size, orig) và kiểu 4.x (bounds, offsets)
        private static Dictionary<string, Region> ReadAtlas(string[] lines)
        {
            var regions = new Dictionary<string, Region>();
            string page = null;
            Region region = null;
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0)
                {
                    page = null;
                    continue;
                }
                var colon = line.IndexOf(':');
                if (colon < 0)
                {
                    region = null;
                    if (page == null) page = line;
                    else regions[line] = region = new Region { Page = page };
                    continue;
                }
                var key = line[..colon];
                var text = line[(colon + 1)..].Trim();
                if (region == null)
                {
                    if (key == "size") regions["\n" + page] = new Region { W = Numbers(text)[0] };
                    continue;
                }
                if (key == "rotate")
                {
                    if (text is not ("true" or "false" or "90" or "0")) throw new FormatException($"Atlas có góc xoay {text} chưa hỗ trợ.");
                    region.Rotate = text is "true" or "90";
                }
                else if (key == "xy") (region.X, region.Y) = (Numbers(text)[0], Numbers(text)[1]);
                else if (key == "size") (region.W, region.H) = (Numbers(text)[0], Numbers(text)[1]);
                else if (key == "bounds") (region.X, region.Y, region.W, region.H) = (Numbers(text)[0], Numbers(text)[1], Numbers(text)[2], Numbers(text)[3]);
                else if (key == "orig") (region.OrigW, region.OrigH) = (Numbers(text)[0], Numbers(text)[1]);
                else if (key == "offset") (region.OffsetX, region.OffsetY) = (Numbers(text)[0], Numbers(text)[1]);
                else if (key == "offsets") (region.OffsetX, region.OffsetY, region.OrigW, region.OrigH) = (Numbers(text)[0], Numbers(text)[1], Numbers(text)[2], Numbers(text)[3]);
            }
            return regions;
        }

        // tách dãy số cách nhau bằng dấu phẩy
        private static float[] Numbers(string text) => text.Split(',').Select(t => float.Parse(t.Trim(), CultureInfo.InvariantCulture)).ToArray();

        // đổi mảng JSON sang mảng số
        private static float[] Floats(Dictionary<string, object> o, string key) => Rig2DJson.List(o, key).Select(v => (float)(double)v).ToArray();

        // dựng hình từng slot ở tư thế gốc, ẩn hiện theo frame đầu của anim idle nếu có
        private static List<Slot> ReadSlots(Dictionary<string, object> json, Bone[] bones, Dictionary<string, Region> regions, string dir, Dictionary<string, (Image, float)> pages, List<string> skipped)
        {
            var names = bones.Select((b, i) => (b.Name, i)).ToDictionary(p => p.Name, p => p.i);
            var animations = Rig2DJson.Obj(json, "animations");
            var idle = animations?.Keys.OrderBy(k => k.Length).FirstOrDefault(k => k.ToLowerInvariant().Contains("idle") || k.ToLowerInvariant().Contains("stand"));
            var idleSlots = idle == null ? null : Rig2DJson.Obj(Rig2DJson.Obj(animations, idle), "slots");
            var skins = Skins(json);
            var result = new List<Slot>();
            foreach (Dictionary<string, object> o in Rig2DJson.List(json, "slots"))
            {
                var name = Rig2DJson.Str(o, "name");
                var attachment = Rig2DJson.Str(o, "attachment");
                if (Rig2DJson.List(Rig2DJson.Obj(idleSlots, name), "attachment").FirstOrDefault() is Dictionary<string, object> key && Rig2DJson.Num(key, "time") <= 0f) attachment = Rig2DJson.Str(key, "name");
                var order = result.Count + skipped.Count;
                var data = attachment == null ? null : skins.Select(s => Rig2DJson.Obj(Rig2DJson.Obj(s, name), attachment)).FirstOrDefault(a => a != null);
                var slot = data == null ? null : Build(data, attachment, names[Rig2DJson.Str(o, "bone")], bones, regions, dir, pages);
                if (slot == null)
                {
                    skipped.Add(name);
                    continue;
                }
                slot.Name = name;
                slot.Order = order;
                // bóng và vùng bấm không thuộc cơ thể
                var lower = name.ToLowerInvariant();
                slot.Use = !lower.Contains("shadow") && !lower.Contains("click") && !lower.Contains("hitbox");
                result.Add(slot);
            }
            return result;
        }

        // các skin, default đứng đầu; 3.x là object, 4.x là mảng
        private static List<Dictionary<string, object>> Skins(Dictionary<string, object> json)
        {
            if (Rig2DJson.Obj(json, "skins") is { } map) return map.OrderBy(p => p.Key == "default" ? 0 : 1).Select(p => (Dictionary<string, object>)p.Value).ToList();
            return Rig2DJson.List(json, "skins").Cast<Dictionary<string, object>>().OrderBy(s => Rig2DJson.Str(s, "name") == "default" ? 0 : 1).Select(s => Rig2DJson.Obj(s, "attachments")).ToList();
        }

        // dựng tam giác của một attachment ở toạ độ thế giới; loại không có hình thì trả null
        private static Slot Build(Dictionary<string, object> a, string name, int bone, Bone[] bones, Dictionary<string, Region> regions, string dir, Dictionary<string, (Image, float)> pages)
        {
            var type = Rig2DJson.Str(a, "type") ?? "region";
            if (type is not ("region" or "mesh" or "weightedmesh" or "skinnedmesh")) return null;
            if (!regions.TryGetValue(Rig2DJson.Str(a, "path") ?? Rig2DJson.Str(a, "name") ?? name, out var region)) return null;
            var slot = new Slot { Bone = bone, Image = Extract(region, regions, dir, pages) };
            if (type == "region")
            {
                float w = Rig2DJson.Num(a, "width") * Rig2DJson.Num(a, "scaleX", 1f) / 2f, h = Rig2DJson.Num(a, "height") * Rig2DJson.Num(a, "scaleY", 1f) / 2f;
                var at = new Vector2(Rig2DJson.Num(a, "x"), Rig2DJson.Num(a, "y"));
                slot.Verts = new[] { new Vector2(-w, h), new Vector2(w, h), new Vector2(w, -h), new Vector2(-w, -h) }.Select(v => at + Rig2DRig.Rotate(v, Rig2DJson.Num(a, "rotation"))).Select(v => bones[bone].Apply(v.x, v.y)).ToArray();
                slot.Uvs = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                slot.Tris = new[] { 0, 1, 2, 0, 2, 3 };
                return slot;
            }
            float[] uvs = Floats(a, "uvs"), raw = Floats(a, "vertices");
            var count = uvs.Length / 2;
            slot.Uvs = Enumerable.Range(0, count).Select(i => new Vector2(uvs[i * 2], uvs[i * 2 + 1])).ToArray();
            slot.Tris = Floats(a, "triangles").Select(t => (int)t).ToArray();
            slot.Verts = new Vector2[count];
            if (raw.Length == uvs.Length)
            {
                for (int i = 0; i < count; i++) slot.Verts[i] = bones[bone].Apply(raw[i * 2], raw[i * 2 + 1]);
                return slot;
            }
            // mesh có trọng số: [số xương, (xương, x, y, trọng số)...]; slot gắn vào xương nặng nhất
            var total = new float[bones.Length];
            for (int i = 0, k = 0; i < count; i++)
            {
                for (int n = (int)raw[k++]; n > 0; n--, k += 4)
                {
                    var b = (int)raw[k];
                    slot.Verts[i] += bones[b].Apply(raw[k + 1], raw[k + 2]) * raw[k + 3];
                    total[b] += raw[k + 3];
                }
            }
            slot.Bone = Array.IndexOf(total, total.Max());
            return slot;
        }

        // cắt một vùng khỏi atlas, xoay lại và bù viền đã bị cắt
        private static Image Extract(Region r, Dictionary<string, Region> regions, string dir, Dictionary<string, (Image image, float scale)> pages)
        {
            if (!pages.TryGetValue(r.Page, out var page))
            {
                var path = Path.Combine(dir, r.Page);
                if (!File.Exists(path)) throw new FileNotFoundException("Không thấy ảnh atlas: " + path);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.LoadImage(File.ReadAllBytes(path));
                // PNG có thể lớn hơn cỡ ghi trong atlas
                var scale = regions.TryGetValue("\n" + r.Page, out var size) && size.W > 0f ? tex.width / size.W : 1f;
                pages[r.Page] = page = (new Image { Px = tex.GetPixels32(), W = tex.width, H = tex.height }, scale);
                UnityEngine.Object.DestroyImmediate(tex);
            }
            var s = page.scale;
            int w = Mathf.RoundToInt(r.W * s), h = Mathf.RoundToInt(r.H * s), x0 = Mathf.RoundToInt(r.X * s), y0 = Mathf.RoundToInt(r.Y * s);
            float origW = r.OrigW > 0f ? r.OrigW : r.W, origH = r.OrigH > 0f ? r.OrigH : r.H;
            var image = new Image { W = Mathf.RoundToInt(origW * s), H = Mathf.RoundToInt(origH * s) };
            image.Px = new Color32[image.W * image.H];
            int left = Mathf.RoundToInt(r.OffsetX * s), bottom = Mathf.RoundToInt(r.OffsetY * s);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // y tính từ trên xuống, giống toạ độ atlas
                    int ax = x0 + (r.Rotate ? y : x), ay = y0 + (r.Rotate ? w - 1 - x : y);
                    int ox = left + x, oy = bottom + h - 1 - y;
                    if (ax >= page.image.W || ay >= page.image.H || ox >= image.W || oy < 0 || oy >= image.H) continue;
                    image.Px[oy * image.W + ox] = page.image.Px[(page.image.H - 1 - ay) * page.image.W + ax];
                }
            }
            return image;
        }

        // tô tam giác của slot lên khung chung, trả PNG
        private static byte[] Draw(Slot slot, Func<Vector2, Vector2> toCanvas, int w, int h)
        {
            var px = new Color32[w * h];
            var v = slot.Verts.Select(toCanvas).ToArray();
            for (int t = 0; t < slot.Tris.Length; t += 3)
            {
                int i = slot.Tris[t], j = slot.Tris[t + 1], k = slot.Tris[t + 2];
                Vector2 a = v[i], ab = v[j] - a, ac = v[k] - a;
                var area = ab.x * ac.y - ab.y * ac.x;
                if (Mathf.Abs(area) < 1e-5f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, v[j].x, v[k].x))), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, v[j].x, v[k].x)));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, v[j].y, v[k].y))), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, v[j].y, v[k].y)));
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f) - a;
                        float m = (p.x * ac.y - p.y * ac.x) / area, n = (ab.x * p.y - ab.y * p.x) / area;
                        if (m < -1e-4f || n < -1e-4f || m + n > 1.0001f) continue;
                        px[y * w + x] = Sample(slot.Image, slot.Uvs[i] + (slot.Uvs[j] - slot.Uvs[i]) * m + (slot.Uvs[k] - slot.Uvs[i]) * n);
                    }
                }
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            var png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            return png;
        }

        // lấy màu nội suy, trung bình theo alpha để viền không bị ám màu; uv có y hướng xuống
        private static Color32 Sample(Image image, Vector2 uv)
        {
            float x = uv.x * image.W - 0.5f, y = (1f - uv.y) * image.H - 0.5f;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float r = 0f, g = 0f, b = 0f, alpha = 0f;
            for (int dy = 0; dy < 2; dy++)
            {
                for (int dx = 0; dx < 2; dx++)
                {
                    var c = image.Px[Mathf.Clamp(y0 + dy, 0, image.H - 1) * image.W + Mathf.Clamp(x0 + dx, 0, image.W - 1)];
                    var weight = (dx == 0 ? 1f - (x - x0) : x - x0) * (dy == 0 ? 1f - (y - y0) : y - y0) * c.a;
                    r += c.r * weight;
                    g += c.g * weight;
                    b += c.b * weight;
                    alpha += weight;
                }
            }
            return alpha < 0.5f ? default : new Color32((byte)(r / alpha), (byte)(g / alpha), (byte)(b / alpha), (byte)Mathf.Min(255f, alpha));
        }
    }
}
