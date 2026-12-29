using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // Đọc thư mục part, đoán role theo tên file, tìm vị trí ghép và đặt khớp ban đầu
    public static class Rig2DSource
    {
        private const byte AlphaCut = 8;
        private const int MaxDiff = 36;
        private const int Candidates = 40;

        // từ khoá tên file, xét từ trên xuống; bone chỉ dùng cho role Extra
        private static readonly (string words, Rig2DRole role, Rig2DBone bone)[] Keywords =
        {
            ("sword weapon gun shield staff bow axe spear knife kiem vukhi khien sung", Rig2DRole.Extra, Rig2DBone.HandL),
            ("hair hat helmet crown eye eyes mouth nose ear beard brow glasses toc mu mat mieng", Rig2DRole.Extra, Rig2DBone.Head),
            ("cape cloak tail wing wings backpack scarf canh duoi khan", Rig2DRole.Extra, Rig2DBone.Chest),
            ("skirt belt vay", Rig2DRole.Extra, Rig2DBone.Hips),
            ("upperarm armupper shoulder baptay", Rig2DRole.UpperArmL, 0),
            ("forearm lowerarm armlower cangtay", Rig2DRole.ForearmL, 0),
            ("hand bantay", Rig2DRole.HandL, 0),
            ("thigh upperleg legupper dui", Rig2DRole.ThighL, 0),
            ("shin calf lowerleg leglower cangchan ongchan", Rig2DRole.ShinL, 0),
            ("foot shoe boot banchan giay", Rig2DRole.FootL, 0),
            ("arm tay", Rig2DRole.ArmL, 0),
            ("leg chan", Rig2DRole.LegL, 0),
            ("head face dau", Rig2DRole.Head, 0),
            ("torso body chest than", Rig2DRole.Torso, 0),
            ("pelvis hip hips hong", Rig2DRole.Extra, Rig2DBone.Hips)
        };

        // nạp mọi PNG trong thư mục, trả ghi chú; aligned = biết chắc các ảnh cùng một khung
        public static string Load(Rig2DRig rig, bool aligned = false)
        {
            // bỏ atlas do tool xuất ra, phòng khi thư mục part cũng là thư mục xuất
            var files = rig.sourceFiles.Count > 0 ? rig.sourceFiles.ToArray() : Directory.GetFiles(rig.sourceFolder, "*.png").Where(f => !f.EndsWith("_Atlas.png")).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
            if (files.Length == 0) return "Thư mục không có file PNG nào.";
            rig.parts.Clear();
            var sizes = new List<Vector2Int>();
            var trimmed = 0f;
            foreach (var file in files)
            {
                var part = new Rig2DPart { name = Path.GetFileNameWithoutExtension(file), file = rig.sourceFiles.Count > 0 ? file : Path.GetFileName(file) };
                // ảnh chọn từ nhiều thư mục có thể trùng tên
                while (rig.parts.Exists(p => p.name == part.name)) part.name += "_2";
                var full = LoadTexture(rig, part, out var offset);
                if (!part.Tex) continue;
                part.center = offset + part.Size / 2f;
                sizes.Add(full);
                trimmed += part.Size.x * part.Size.y / (full.x * full.y);
                rig.parts.Add(part);
            }
            if (rig.parts.Count == 0) return "Không đọc được ảnh nào (ảnh trống hoặc hỏng).";
            GuessAll(rig);
            SetOrders(rig);

            string note;
            var sameCanvas = aligned || sizes.Count > 1 && sizes.All(s => s == sizes[0]) && trimmed / sizes.Count < 0.6f;
            if (sameCanvas) note = "Các part cùng một khung ảnh: giữ nguyên vị trí gốc.";
            else if (File.Exists(rig.referenceImage)) note = MatchReference(rig);
            else
            {
                Assemble(rig);
                note = "Part rời, không có ảnh mẫu: đã ghép tạm theo dáng người, hãy kéo chỉnh hoặc bấm AI.";
            }
            PlaceJoints(rig);
            return note;
        }

        // cắt một ảnh chứa nhiều part ra folder: theo sprite đã slice trong Unity, chưa slice thì tách theo vùng trong suốt; trả số part
        public static int CutSheet(string image, string folder)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                tex.LoadImage(File.ReadAllBytes(image));
                var rects = new List<(string name, Rect rect)>();
                foreach (var sprite in AssetDatabase.LoadAllAssetsAtPath(image).OfType<Sprite>())
                {
                    // texture đã import có thể bị thu nhỏ so với file gốc
                    float x = (float)tex.width / sprite.texture.width, y = (float)tex.height / sprite.texture.height;
                    rects.Add((sprite.name, new Rect(sprite.rect.x * x, sprite.rect.y * y, sprite.rect.width * x, sprite.rect.height * y)));
                }
                if (rects.Count < 2) rects = InternalSpriteUtility.GenerateAutomaticSpriteRectangles(tex, 8, 0).Select((r, i) => ($"part_{i + 1:00}", r)).ToList();
                if (rects.Count < 2) return rects.Count;

                Directory.CreateDirectory(folder);
                foreach (var old in Directory.GetFiles(folder, "*.png")) File.Delete(old);
                foreach (var (name, r) in rects)
                {
                    int x = Mathf.Clamp(Mathf.RoundToInt(r.x), 0, tex.width - 1), y = Mathf.Clamp(Mathf.RoundToInt(r.y), 0, tex.height - 1);
                    int w = Mathf.Clamp(Mathf.RoundToInt(r.width), 1, tex.width - x), h = Mathf.Clamp(Mathf.RoundToInt(r.height), 1, tex.height - y);
                    var part = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    part.SetPixels(tex.GetPixels(x, y, w, h));
                    var file = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
                    while (File.Exists($"{folder}/{file}.png")) file += "_2";
                    File.WriteAllBytes($"{folder}/{file}.png", part.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(part);
                }
                return rects.Count;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        // nạp lại texture sau khi Unity reload hoặc mở lại file rig
        public static void Reload(Rig2DRig rig)
        {
            foreach (var part in rig.parts)
            {
                if (!part.Tex) LoadTexture(rig, part, out _);
            }
        }

        // đọc PNG và cắt viền trong suốt, trả cỡ ảnh gốc
        private static Vector2Int LoadTexture(Rig2DRig rig, Rig2DPart part, out Vector2 offset)
        {
            offset = Vector2.zero;
            var path = Path.Combine(rig.sourceFolder, part.file);
            if (!File.Exists(path)) return Vector2Int.one;
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(File.ReadAllBytes(path));
            int w = src.width, h = src.height, x0 = w, x1 = -1, y0 = h, y1 = -1;
            var px = src.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                if (px[i].a <= AlphaCut) continue;
                int x = i % w, y = i / w;
                x0 = Mathf.Min(x0, x);
                x1 = Mathf.Max(x1, x);
                y0 = Mathf.Min(y0, y);
                y1 = Mathf.Max(y1, y);
            }
            if (x1 >= 0)
            {
                part.Tex = new Texture2D(x1 - x0 + 1, y1 - y0 + 1, TextureFormat.RGBA32, false) { name = part.name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                part.Tex.SetPixels(src.GetPixels(x0, y0, part.Tex.width, part.Tex.height));
                part.Tex.Apply();
                offset = new Vector2(x0, y0);
            }
            UnityEngine.Object.DestroyImmediate(src);
            return new Vector2Int(w, h);
        }

        // đoán role cho mọi part từ tên, gỡ các chỗ trùng nhau
        public static void GuessAll(Rig2DRig rig)
        {
            foreach (var part in rig.parts) Guess(part);
            FixSides(rig);
            FixWhole(rig);
            // nhiều part cùng là đầu (head, face): giữ part lớn nhất, còn lại gắn theo đầu
            foreach (var extra in rig.parts.Where(p => p.role == Rig2DRole.Head).OrderByDescending(p => p.Size.x * p.Size.y).ThenBy(p => p.name.Length).Skip(1).ToArray()) (extra.role, extra.bone) = (Rig2DRole.Extra, Rig2DBone.Head);
        }

        // đoán role và bên trái, phải từ tên file (tiếng Anh hoặc tiếng Việt)
        private static void Guess(Rig2DPart part)
        {
            var text = Regex.Replace(part.name, "([a-z0-9])([A-Z])", "$1 $2").Normalize(NormalizationForm.FormD).Replace('đ', 'd').Replace('Đ', 'D');
            text = new string(text.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
            var tokens = Regex.Split(text, "[^a-z]+").Where(t => t.Length > 0).ToList();
            var right = tokens.RemoveAll(t => t is "r" or "right" or "phai" or "back" or "far" or "sau") > 0;
            tokens.RemoveAll(t => t is "l" or "left" or "trai" or "front" or "near" or "truoc");
            var joined = string.Concat(tokens);
            part.role = Rig2DRole.Extra;
            foreach (var (words, role, bone) in Keywords)
            {
                if (!words.Split(' ').Any(w => tokens.Contains(w) || w.Length > 4 && joined.Contains(w))) continue;
                part.role = role;
                part.bone = bone;
                break;
            }
            if (!right) return;
            if (part.role >= Rig2DRole.ArmL) part.role = Mirror(part.role);
            else if (part.bone == Rig2DBone.HandL) part.bone = Rig2DBone.HandR;
        }

        // role cùng loại ở bên phải
        private static Rig2DRole Mirror(Rig2DRole left) => left switch
        {
            >= Rig2DRole.ArmL and <= Rig2DRole.HandL or >= Rig2DRole.LegL and <= Rig2DRole.FootL => left + 4,
            _ => left
        };

        // hai part trùng role bên trái mà bên phải còn trống: part sau thành bên phải
        private static void FixSides(Rig2DRig rig)
        {
            var seen = new HashSet<Rig2DRole>();
            foreach (var part in rig.parts)
            {
                if (part.role < Rig2DRole.ArmL || seen.Add(part.role)) continue;
                var other = Mirror(part.role);
                if (other == part.role || rig.parts.Exists(p => p.role == other)) continue;
                part.role = other;
                seen.Add(other);
            }
        }

        // "arm" đi cùng "shoulder", "leg" đi cùng "thigh": là cẳng tay, cẳng chân chứ không phải cả chi
        private static void FixWhole(Rig2DRig rig)
        {
            foreach (var (whole, upper, lower) in new[] { (Rig2DRole.ArmL, Rig2DRole.UpperArmL, Rig2DRole.ForearmL), (Rig2DRole.ArmR, Rig2DRole.UpperArmR, Rig2DRole.ForearmR), (Rig2DRole.LegL, Rig2DRole.ThighL, Rig2DRole.ShinL), (Rig2DRole.LegR, Rig2DRole.ThighR, Rig2DRole.ShinR) })
            {
                if (!rig.parts.Exists(p => p.role == upper) || rig.parts.Exists(p => p.role == lower)) continue;
                foreach (var part in rig.parts) part.role = part.role == whole ? lower : part.role;
            }
        }

        // thứ tự vẽ mặc định: tay phải, chân phải, chân trái, thân, đầu, tay trái
        public static void SetOrders(Rig2DRig rig)
        {
            foreach (var part in rig.parts) part.order = Order(part.role == Rig2DRole.Extra ? RoleOf(part.bone) : part.role) + (part.role == Rig2DRole.Extra ? 5 : 0);
        }

        // role chính ứng với một xương
        private static Rig2DRole RoleOf(Rig2DBone bone) => bone switch
        {
            Rig2DBone.Hips or Rig2DBone.Chest => Rig2DRole.Torso,
            _ => (Rig2DRole)Enum.Parse(typeof(Rig2DRole), bone.ToString())
        };

        // thứ tự vẽ của một role
        private static int Order(Rig2DRole role) => role switch
        {
            >= Rig2DRole.ArmR and <= Rig2DRole.HandR => (role - Rig2DRole.ArmR) * 2,
            >= Rig2DRole.LegR => 20 + (Rig2DRole.FootR - role) * 2,
            >= Rig2DRole.LegL and <= Rig2DRole.FootL => 40 + (Rig2DRole.FootL - role) * 2,
            Rig2DRole.Torso => 60,
            Rig2DRole.Head => 70,
            >= Rig2DRole.ArmL and <= Rig2DRole.HandL => 80 + (role - Rig2DRole.ArmL) * 2,
            _ => 65
        };

        // dò vị trí từng part trên ảnh mẫu: quét thô trên ảnh thu nhỏ rồi tinh chỉnh ở cỡ thật
        private static string MatchReference(Rig2DRig rig)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(rig.referenceImage));
            int w = tex.width, h = tex.height;
            var target = tex.GetPixels32();
            UnityEngine.Object.DestroyImmediate(tex);
            var weak = new List<string>();
            var step = Mathf.Max(1, Mathf.Max(w, h) / 256);
            foreach (var part in rig.parts)
            {
                int pw = part.Tex.width, ph = part.Tex.height;
                var px = part.Tex.GetPixels32();
                var solid = Enumerable.Range(0, px.Length).Where(i => px[i].a > 200).ToArray();
                if (solid.Length == 0 || pw > w || ph > h)
                {
                    weak.Add(part.name);
                    continue;
                }
                var samples = Enumerable.Range(0, Mathf.Min(400, solid.Length)).Select(i => solid[(long)i * solid.Length / Mathf.Min(400, solid.Length)]).ToArray();
                var best = Vector2Int.zero;
                var score = float.MaxValue;
                foreach (var c in Scan(px, pw, samples, target, w, new RectInt(0, 0, w - pw, h - ph), step, Candidates))
                {
                    var near = new RectInt();
                    near.SetMinMax(new Vector2Int(Mathf.Max(0, c.at.x - step), Mathf.Max(0, c.at.y - step)), new Vector2Int(Mathf.Min(w - pw, c.at.x + step), Mathf.Min(h - ph, c.at.y + step)));
                    var fine = Scan(px, pw, samples, target, w, near, 1, 1)[0];
                    if (fine.score >= score) continue;
                    (best, score) = fine;
                }
                part.center = best + part.Size / 2f;
                // quá 35% số điểm không khớp: part bị che nhiều hoặc khác tỉ lệ, vị trí không chắc chắn
                if (score > MaxDiff * 0.35f) weak.Add(part.name);
            }
            // part bị che gần hết, hoặc giống hệt nên trùng chỗ với bên kia: mượn vị trí bên trái làm điểm bắt đầu
            foreach (var part in rig.parts)
            {
                var left = rig.parts.Find(p => p != part && p.role >= Rig2DRole.ArmL && Mirror(p.role) == part.role && Mirror(p.role) != p.role);
                if (left == null) continue;
                if (weak.Contains(part.name) && !weak.Contains(left.name)) part.center = left.center;
                else if ((part.center - left.center).magnitude < 3f && !weak.Contains(part.name)) weak.Add(part.name);
            }
            return weak.Count == 0 ? "Đã ghép theo ảnh mẫu." : "Đã ghép theo ảnh mẫu, cần tự kéo lại (bị che nhiều hoặc giống part khác): " + string.Join(", ", weak) + ". Part phải cùng tỉ lệ và góc xoay với ảnh mẫu.";
        }

        // các vị trí khớp màu nhất trong vùng (tính cả biên), tốt nhất đứng đầu; sai lệch mỗi điểm bị chặn trên để chịu được chỗ bị che
        private static List<(Vector2Int at, float score)> Scan(Color32[] px, int pw, int[] samples, Color32[] target, int w, RectInt area, int step, int keep)
        {
            var best = new List<(Vector2Int at, float score)>();
            for (int y = area.yMin; y <= area.yMax; y += step)
            {
                for (int x = area.xMin; x <= area.xMax; x += step)
                {
                    var limit = best.Count < keep ? int.MaxValue : best[keep - 1].score * samples.Length;
                    var sum = 0;
                    foreach (var i in samples)
                    {
                        var a = px[i];
                        var b = target[(y + i / pw) * w + x + i % pw];
                        sum += b.a < 128 ? MaxDiff : Mathf.Min(MaxDiff, Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b));
                        if (sum >= limit) break;
                    }
                    if (sum >= limit) continue;
                    var score = sum / (float)samples.Length;
                    var at = best.FindIndex(c => c.score > score);
                    best.Insert(at < 0 ? best.Count : at, (new Vector2Int(x, y), score));
                    if (best.Count > keep) best.RemoveAt(keep);
                }
            }
            return best;
        }

        // ghép tạm các part rời quanh thân
        private static void Assemble(Rig2DRig rig)
        {
            var torso = rig.parts.Find(p => p.role == Rig2DRole.Torso) ?? rig.parts.OrderByDescending(p => p.Size.x * p.Size.y).First();
            torso.center = Vector2.zero;
            var t = torso.Rect;
            Put(rig, Rig2DRole.Head, new Vector2(0f, t.yMax - t.height * 0.05f), true);
            foreach (var left in new[] { true, false })
            {
                var side = (left ? 1f : -1f) * rig.Facing;
                var at = new Vector2(side * t.width * 0.38f, t.yMax - t.height * 0.08f);
                foreach (var role in new[] { Rig2DRole.ArmL, Rig2DRole.UpperArmL, Rig2DRole.ForearmL, Rig2DRole.HandL }) at = Put(rig, left ? role : Mirror(role), at, false);
                at = new Vector2(side * t.width * 0.2f, t.yMin + t.height * 0.08f);
                foreach (var role in new[] { Rig2DRole.LegL, Rig2DRole.ThighL, Rig2DRole.ShinL, Rig2DRole.FootL }) at = Put(rig, left ? role : Mirror(role), at, false);
            }
            PlaceJoints(rig);
            foreach (var part in rig.parts)
            {
                if (part.role == Rig2DRole.Extra) part.center = (rig.joints[(int)part.bone] + rig.Tip((int)part.bone)) / 2f;
            }
        }

        // đặt part treo dưới (hoặc đứng trên) một điểm, trả điểm nối cho part kế tiếp
        private static Vector2 Put(Rig2DRig rig, Rig2DRole role, Vector2 at, bool above)
        {
            var part = rig.parts.Find(p => p.role == role);
            if (part == null) return at;
            part.center = at + Vector2.up * (part.Size.y * (above ? 0.5f : -0.5f));
            return at + Vector2.down * (part.Size.y * 0.88f);
        }

        // suy vị trí khớp từ khung bao của các part
        public static void PlaceJoints(Rig2DRig rig)
        {
            var all = rig.Bounds();
            Rect? Find(Rig2DRole role) => rig.parts.Find(p => p.use && p.Tex && p.role == role)?.Rect;
            var torso = Find(Rig2DRole.Torso) ?? Rect.MinMaxRect(all.x + all.width * 0.3f, all.y + all.height * 0.4f, all.x + all.width * 0.7f, all.y + all.height * 0.7f);
            var j = rig.joints;
            j[(int)Rig2DBone.Hips] = new Vector2(torso.center.x, torso.yMin + torso.height * 0.12f);
            j[(int)Rig2DBone.Chest] = new Vector2(torso.center.x, torso.yMin + torso.height * 0.45f);
            j[(int)Rig2DBone.Head] = Find(Rig2DRole.Head) is { } head ? new Vector2(Mathf.Lerp(head.center.x, torso.center.x, 0.5f), head.yMin + head.height * 0.08f) : new Vector2(torso.center.x, torso.yMax);

            foreach (var left in new[] { true, false })
            {
                Rect? Side(Rig2DRole role) => Find(left ? role : Mirror(role));
                var side = (left ? 1f : -1f) * rig.Facing;

                var i = (int)(left ? Rig2DBone.UpperArmL : Rig2DBone.UpperArmR);
                var from = new Vector2(torso.center.x + side * torso.width * 0.4f, torso.yMax - torso.height * 0.12f);
                Limb(j, i, Side(Rig2DRole.ArmL), Side(Rig2DRole.UpperArmL), Side(Rig2DRole.ForearmL), Side(Rig2DRole.HandL), from, new Vector2(torso.center.x, torso.yMax - torso.height * 0.12f), torso.height * 0.9f, true);

                i = (int)(left ? Rig2DBone.ThighL : Rig2DBone.ThighR);
                from = new Vector2(torso.center.x + side * torso.width * 0.2f, torso.yMin + torso.height * 0.08f);
                Limb(j, i, Side(Rig2DRole.LegL), Side(Rig2DRole.ThighL), Side(Rig2DRole.ShinL), Side(Rig2DRole.FootL), from, new Vector2(torso.center.x, torso.yMax), Mathf.Max(1f, torso.yMin - all.yMin), false);
            }
        }

        // đặt 3 khớp của một tay hoặc chân: gốc, giữa, cuối
        private static void Limb(Vector2[] j, int i, Rect? whole, Rect? upper, Rect? lower, Rect? end, Vector2 from, Vector2 body, float length, bool arm)
        {
            if (whole is { } r)
            {
                var (near, far) = Ends(r, body, arm);
                j[i] = near;
                j[i + 1] = Vector2.Lerp(near, far, 0.5f);
                j[i + 2] = Vector2.Lerp(near, far, arm ? 0.85f : 0.9f);
                if (end is { } tail) j[i + 2] = Ends(tail, j[i + 1], arm).near;
                return;
            }
            j[i] = from;
            j[i + 1] = from + Vector2.down * (length * 0.5f);
            var last = from + Vector2.down * length;
            if (upper is { } u) (j[i], j[i + 1]) = Ends(u, body, arm);
            if (upper != null) last = j[i + 1] + (j[i + 1] - j[i]);
            if (lower is { } l) (j[i + 1], last) = Ends(l, j[i], arm);
            j[i + 2] = end is { } e ? Ends(e, j[i + 1], arm).near : last;
        }

        // hai đầu của một part dài, lùi vào trong nửa bề ngang; near là đầu gần điểm cho trước
        private static (Vector2 near, Vector2 far) Ends(Rect r, Vector2 toward, bool allowHorizontal)
        {
            if (allowHorizontal && r.width > r.height * 1.3f)
            {
                var pad = Mathf.Min(r.height * 0.5f, r.width * 0.2f);
                Vector2 a = new(r.xMin + pad, r.center.y), b = new(r.xMax - pad, r.center.y);
                return Mathf.Abs(a.x - toward.x) < Mathf.Abs(b.x - toward.x) ? (a, b) : (b, a);
            }
            var inset = Mathf.Min(r.width * 0.5f, r.height * 0.2f);
            return (new Vector2(r.center.x, r.yMax - inset), new Vector2(r.center.x, r.yMin + inset));
        }
    }
}
