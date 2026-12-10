using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // Lưới sheet: mỗi hàng là một animation (từ trên xuống theo settings), mỗi cột một frame; loại tĩnh là 1 ô
    public static class PixelArtSheet
    {
        public const string IndexChars = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

        [Serializable] private class GridData { public string[] palette; public GridAnim[] anims; }
        [Serializable] private class GridAnim { public string name; public GridFrame[] frames; }
        [Serializable] private class GridFrame { public string[] rows; }

        public readonly struct RefMeasure
        {
            public readonly int Scale;
            public readonly Vector2Int Native;
            public readonly RectInt Subject;

            // kết quả đo ảnh ref: số pixel ảnh cho 1 pixel art, kích thước gốc, khung vật thể (đơn vị pixel art)
            public RefMeasure(int scale, Vector2Int native, RectInt subject)
            {
                Scale = scale;
                Native = native;
                Subject = subject;
            }
        }

        // danh sách hàng của sheet: animation đang bật Vẽ, hoặc 1 ô với loại tĩnh
        public static List<PixelArtAnim> Layout(PixelArtKind kind)
        {
            if (!kind.animated) return new List<PixelArtAnim> { new() { name = "Default", frames = 1, fps = 1, loop = false } };
            var all = PixelArtSettings.instance.animations;
            var layout = all.FindAll(a => a.generate);
            if (layout.Count == 0 && all.Count > 0) layout.Add(all[0]);
            return layout;
        }

        // khoá nhận biết bố cục, đổi animation bật/tắt thì khoá đổi
        public static string LayoutKey(PixelArtKind kind)
        {
            var sb = new StringBuilder(kind.width + "x" + kind.height);
            foreach (var anim in Layout(kind)) sb.Append('|').Append(anim.name).Append(':').Append(anim.frames);
            return sb.ToString();
        }

        // đo ảnh ref: tìm bước lưới pixel art theo các điểm đổi màu, rồi khung vật thể khác màu nền
        public static RefMeasure Measure(Texture2D src)
        {
            var pixels = src.GetPixels32();
            int w = src.width, h = src.height;
            var scaleX = GridStep(pixels, w, h, true);
            var scaleY = GridStep(pixels, w, h, false);
            var scale = scaleX == scaleY ? scaleX : Mathf.Max(1, Gcd(scaleX, scaleY));
            var key = pixels[(h - 1) * w];
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = pixels[y * w + x];
                if (c.a < 128 || Distance(c, key) < 1200) continue;
                minX = Mathf.Min(minX, x);
                maxX = Mathf.Max(maxX, x);
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }
            var native = new Vector2Int(Mathf.RoundToInt((float)w / scale), Mathf.RoundToInt((float)h / scale));
            var subject = maxX < 0 ? new RectInt(0, 0, native.x, native.y)
                : new RectInt(minX / scale, minY / scale, Mathf.CeilToInt((maxX - minX + 1f) / scale), Mathf.CeilToInt((maxY - minY + 1f) / scale));
            return new RefMeasure(scale, native, subject);
        }

        // bước lưới lớn nhất mà gần hết điểm đổi màu rơi đúng một vị trí theo modulo
        private static int GridStep(Color32[] pixels, int w, int h, bool horizontal)
        {
            int length = horizontal ? w : h, lines = horizontal ? h : w;
            var counts = new int[length];
            var total = 0;
            for (int line = 0; line < lines; line++)
            for (int i = 1; i < length; i++)
            {
                var a = horizontal ? pixels[line * w + i - 1] : pixels[(i - 1) * w + line];
                var b = horizontal ? pixels[line * w + i] : pixels[i * w + line];
                if (Distance(a, b) + (a.a - b.a) * (a.a - b.a) * 9 < 1200) continue;
                counts[i]++;
                total++;
            }
            if (total < 8) return 1;
            for (int step = Mathf.Min(64, length / 4); step >= 2; step--)
            {
                var best = 0;
                for (int offset = 0; offset < step; offset++)
                {
                    var aligned = 0;
                    for (int i = offset; i < length; i += step) aligned += counts[i];
                    best = Mathf.Max(best, aligned);
                }
                if (best >= total * 0.95f) return step;
            }
            return 1;
        }

        // ước chung lớn nhất
        private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);

        // kích thước pixel của cả sheet
        public static Vector2Int Size(PixelArtKind kind)
        {
            var layout = Layout(kind);
            var cols = 1;
            foreach (var anim in layout) cols = Mathf.Max(cols, anim.frames);
            return new Vector2Int(cols * kind.width, layout.Count * kind.height);
        }

        // đổi JSON lưới pixel (định dạng trong prompt) thành sheet, thiếu frame thì lặp frame cuối
        public static Texture2D FromGrid(string text, PixelArtKind kind)
        {
            int start = text.IndexOf('{'), end = text.LastIndexOf('}');
            if (start < 0 || end <= start) throw new FormatException("Không thấy JSON trong kết quả.");
            var data = JsonUtility.FromJson<GridData>(text.Substring(start, end - start + 1));
            if (data?.anims == null || data.anims.Length == 0) throw new FormatException("JSON thiếu \"anims\".");
            var settingsPalette = PixelArtSettings.instance.palette;
            var fromJson = data.palette is { Length: > 0 };
            var palette = new Color32[fromJson ? data.palette.Length : settingsPalette.Count];
            for (int i = 0; i < palette.Length; i++) palette[i] = !fromJson ? settingsPalette[i] : ColorUtility.TryParseHtmlString(data.palette[i], out var c) ? c : Color.magenta;

            var layout = Layout(kind);
            var tex = NewSheet(kind);
            for (int r = 0; r < layout.Count; r++)
            {
                var source = FindAnim(data.anims, layout[r].name, r);
                if (source?.frames == null || source.frames.Length == 0) continue;
                for (int f = 0; f < layout[r].frames; f++) PaintFrame(tex, kind, r, f, source.frames[Mathf.Min(f, source.frames.Length - 1)].rows, palette);
            }
            return Finish(tex);
        }

        // co ảnh bất kỳ về đúng lưới sheet bằng lấy mẫu tâm ô, xoá nền, ép palette
        public static Texture2D FromImage(Texture2D src, PixelArtKind kind, bool removeBackground)
        {
            var size = Size(kind);
            var pixels = src.GetPixels32();
            var key = pixels[(src.height - 1) * src.width];
            var output = new Color32[size.x * size.y];
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
            {
                int sx = Mathf.Min(src.width - 1, (int)((x + 0.5f) * src.width / size.x));
                int sy = Mathf.Min(src.height - 1, (int)((y + 0.5f) * src.height / size.y));
                var c = pixels[sy * src.width + sx];
                if (removeBackground && key.a > 0 && Distance(c, key) < 900) c.a = 0;
                output[y * size.x + x] = c;
            }
            var tex = NewSheet(kind);
            tex.SetPixels32(output);
            return Finish(tex);
        }

        // prompt chung cho Claude Code (lưới JSON) và API ảnh (sprite sheet)
        public static string BuildPrompt(PixelArtKind kind, string subject, string slot, string variant, string refPath, string basePath, string baseRows, bool grid)
        {
            var s = PixelArtSettings.instance;
            var sb = new StringBuilder();
            var layout = Layout(kind);
            sb.AppendLine($"Asset: {kind.name}. {kind.notes}");
            sb.AppendLine($"Chủ đề: {subject}");
            sb.AppendLine($"Phong cách: {s.style}");
            sb.AppendLine($"Mỗi frame {kind.width}x{kind.height} pixel. Pivot ({kind.pivot.x:0.##}, {kind.pivot.y:0.##}) tính từ góc dưới-trái; mọi frame giữ cùng vị trí và tỉ lệ.");
            if (kind.animated)
            {
                sb.Append("Animation (đúng thứ tự):");
                foreach (var anim in layout) sb.Append($" {anim.name} {anim.frames} frame{(anim.loop ? " lặp liền mạch" : "")};");
                sb.AppendLine();
                if (!string.IsNullOrEmpty(slot) && slot != s.BaseSlot)
                {
                    sb.AppendLine($"Chỉ vẽ lớp '{slot}' ({variant}); mọi chỗ khác trong suốt. Lớp này đè lên thân gốc nên phải khớp dáng thân trong từng frame của từng animation.");
                    if (!string.IsNullOrEmpty(basePath)) sb.AppendLine($"Thân gốc: {basePath} - mở ra xem rồi canh theo. Sheet này mỗi ô {kind.width}x{kind.height}, hàng từ trên xuống: {baseRows}; animation nào thân không có thì tự suy dáng.");
                }
            }
            if (!string.IsNullOrEmpty(refPath)) sb.AppendLine($"Ảnh tham khảo: {refPath} - mở ra xem, giữ thiết kế và màu, vẽ lại ở độ phân giải trên.");

            if (grid)
            {
                sb.AppendLine();
                sb.AppendLine("Tự gõ từng pixel rồi in thẳng ra câu trả lời: không viết script, không chạy lệnh, không ghi file (chỉ được dùng Read để xem ảnh).");
                sb.AppendLine("Trả về DUY NHẤT một object JSON, không giải thích, không code fence:");
                sb.AppendLine("{\"palette\":[\"#rrggbb\",...],\"anims\":[{\"name\":\"" + layout[0].name + "\",\"frames\":[{\"rows\":[\"...\"]}]}]}");
                sb.AppendLine($"Mỗi frame có đúng {kind.height} chuỗi trong rows (từ trên xuống), mỗi chuỗi đúng {kind.width} ký tự: '.' = trong suốt, '0'-'9' rồi 'a'-'z' rồi 'A'-'Z' (phân biệt hoa thường) = chỉ số trong palette.");
                if (s.lockPalette) sb.AppendLine("Palette bắt buộc, dùng nguyên danh sách này (chỉ số theo thứ tự): " + PaletteHex(s.palette.GetRange(0, Mathf.Min(s.palette.Count, PixelArtSettings.MaxColors))));
                else sb.AppendLine($"Tự chọn palette tối đa {PixelArtSettings.MaxColors} màu.");
            }
            else
            {
                var size = Size(kind);
                sb.AppendLine(kind.animated
                    ? $"Xuất một sprite sheet dạng lưới, mỗi hàng là một animation theo thứ tự trên, mỗi ô một frame, tỉ lệ toàn ảnh {size.x}:{size.y}, nền một màu phẳng hoặc trong suốt."
                    : "Một hình duy nhất, nền một màu phẳng hoặc trong suốt.");
                if (s.lockPalette) sb.AppendLine("Chỉ dùng các màu: " + PaletteHex(s.palette));
            }
            return sb.ToString();
        }

        // palette dạng mảng JSON hex
        private static string PaletteHex(List<Color> palette)
        {
            var parts = new string[palette.Count];
            for (int i = 0; i < parts.Length; i++) parts[i] = "\"#" + ColorUtility.ToHtmlStringRGB(palette[i]).ToLowerInvariant() + "\"";
            return "[" + string.Join(",", parts) + "]";
        }

        // tìm anim theo tên, không có thì theo thứ tự
        private static GridAnim FindAnim(GridAnim[] anims, string name, int index)
        {
            foreach (var anim in anims)
                if (string.Equals(anim.name, name, StringComparison.OrdinalIgnoreCase)) return anim;
            return index < anims.Length ? anims[index] : null;
        }

        // tô một frame từ các hàng ký tự vào ô của sheet
        private static void PaintFrame(Texture2D tex, PixelArtKind kind, int row, int col, string[] rows, Color32[] palette)
        {
            if (rows == null) return;
            int top = tex.height - row * kind.height - 1;
            for (int y = 0; y < Mathf.Min(rows.Length, kind.height); y++)
            for (int x = 0; x < Mathf.Min(rows[y].Length, kind.width); x++)
            {
                int index = IndexChars.IndexOf(rows[y][x]);
                if (index < 0 || index >= palette.Length) continue;
                tex.SetPixel(col * kind.width + x, top - y, palette[index]);
            }
        }

        // texture trong suốt đúng kích thước sheet
        private static Texture2D NewSheet(PixelArtKind kind)
        {
            var size = Size(kind);
            var tex = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixels32(new Color32[size.x * size.y]);
            return tex;
        }

        // cắt alpha về 0/1 và ép palette nếu bật
        private static Texture2D Finish(Texture2D tex)
        {
            var s = PixelArtSettings.instance;
            var pixels = tex.GetPixels32();
            var palette = new Color32[s.palette.Count];
            for (int i = 0; i < palette.Length; i++) palette[i] = s.palette[i];
            for (int i = 0; i < pixels.Length; i++)
            {
                var c = pixels[i];
                if (c.a < 128)
                {
                    pixels[i] = default;
                    continue;
                }
                if (s.lockPalette && palette.Length > 0) c = Nearest(c, palette);
                c.a = 255;
                pixels[i] = c;
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        // màu gần nhất trong palette
        private static Color32 Nearest(Color32 c, Color32[] palette)
        {
            var best = palette[0];
            var bestDistance = int.MaxValue;
            foreach (var p in palette)
            {
                var d = Distance(c, p);
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = p;
            }
            return best;
        }

        // khoảng cách màu có trọng số theo mắt
        private static int Distance(Color32 a, Color32 b)
        {
            int dr = a.r - b.r, dg = a.g - b.g, db = a.b - b.b;
            return dr * dr * 3 + dg * dg * 4 + db * db * 2;
        }
    }
}
