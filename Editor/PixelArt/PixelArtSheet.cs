using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // Ngữ cảnh một biến thể khi dựng sheet: frame đã có trong project, frame thân gốc, kết quả soát lỗi.
    // Mỗi frame là một ô width x height pixel, hàng 0 ở trên cùng, khoá "Animation:frame"
    public sealed class PixelArtContext
    {
        public bool IsSlot;
        public Dictionary<string, Color32[]> Stored;
        public Dictionary<string, Color32[]> Body;
        public readonly HashSet<string> Drawn = new(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Issues = new();
    }

    // Lưới sheet: mỗi hàng là một animation trong cài đặt (từ trên xuống), mỗi cột một frame; loại tĩnh là 1 ô
    public static class PixelArtSheet
    {
        public const string IndexChars = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
        public const int MaxChars = 25000;

        private static readonly List<PixelArtAnim> Single = new() { new PixelArtAnim { name = "Default", frames = 1, fps = 1, loop = false } };

        [Serializable] private class GridData { public string[] palette; public int scale; public GridAnim[] anims; }
        [Serializable] private class GridAnim { public string name; public GridFrame[] frames; }
        [Serializable] private class GridFrame { public string[] rows; public string from; public GridMove[] move; public GridPut[] put; }
        [Serializable] private class GridMove { public int x, y, w, h, dx, dy; }
        [Serializable] private class GridPut { public int x, y; public string[] rows; }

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

        // mọi hàng của sheet lưu trong project: đủ animation trong cài đặt, hoặc 1 ô với loại tĩnh
        public static List<PixelArtAnim> All(PixelArtKind kind)
        {
            var all = PixelArtSettings.instance.animations;
            return kind.animated && all.Count > 0 ? all : Single;
        }

        // hàng của lần vẽ này: animation đang bật Vẽ, hoặc 1 ô với loại tĩnh
        public static List<PixelArtAnim> Layout(PixelArtKind kind)
        {
            var all = All(kind);
            if (!kind.animated) return all;
            var layout = all.FindAll(a => a.generate);
            if (layout.Count == 0) layout.Add(all[0]);
            return layout;
        }

        // khoá nhận biết bố cục sheet, đổi khung hay danh sách animation thì khoá đổi
        public static string LayoutKey(PixelArtKind kind)
        {
            var sb = new StringBuilder(kind.width + "x" + kind.height);
            foreach (var anim in All(kind)) sb.Append('|').Append(anim.name).Append(':').Append(anim.frames);
            return sb.ToString();
        }

        // khoá của một frame trong bảng frame
        public static string Key(string anim, int frame) => anim + ":" + frame;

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

        // kích thước pixel của sheet: mặc định đủ mọi animation, truyền rows để tính riêng cho các hàng đang vẽ
        public static Vector2Int Size(PixelArtKind kind, List<PixelArtAnim> rows = null)
        {
            rows ??= All(kind);
            var cols = 1;
            foreach (var anim in rows) cols = Mathf.Max(cols, anim.frames);
            return new Vector2Int(cols * kind.width, rows.Count * kind.height);
        }

        // đổi JSON lưới (bản cũ chỉ có rows, bản mới có from/move/put) thành sheet đủ mọi animation
        public static Texture2D FromGrid(string text, PixelArtKind kind, PixelArtContext ctx = null)
        {
            int start = text.IndexOf('{'), end = text.LastIndexOf('}');
            if (start < 0 || end <= start) throw new FormatException("Không thấy JSON trong kết quả.");
            GridData data;
            try
            {
                data = JsonUtility.FromJson<GridData>(text.Substring(start, end - start + 1));
            }
            catch (ArgumentException e)
            {
                throw new FormatException("JSON hỏng: " + e.Message);
            }
            if (data?.anims == null || data.anims.Length == 0) throw new FormatException("JSON thiếu \"anims\".");
            ctx ??= new PixelArtContext();
            var composer = new Composer(data, kind, ctx);
            var layout = Layout(kind);
            var sheet = Build(kind, ctx, (anim, f) => composer.Resolve(composer.Find(anim.name, layout.IndexOf(anim)), anim.name, f), anim => composer.Find(anim.name, layout.IndexOf(anim)) != null);
            if (kind.animated && !ctx.IsSlot && composer.FullFrames > 1) ctx.Issues.Add($"Có {composer.FullFrames} frame gõ đủ rows: nét dễ lệch giữa các frame, nên chỉ gõ đủ frame gốc rồi dùng from + move + put");
            return sheet;
        }

        // dựng lại sheet chỉ từ frame đã có: slot trang bị đi theo thân mới mà không cần vẽ lại
        public static Texture2D Follow(PixelArtKind kind, PixelArtContext ctx) => Build(kind, ctx, (_, _) => null, _ => false);

        // co ảnh bất kỳ về lưới các hàng layout (mặc định là animation đang bật Vẽ): lấy mẫu tâm ô, xoá nền; hàng khác giữ từ frame đã có
        public static Texture2D FromImage(Texture2D src, PixelArtKind kind, bool removeBackground, PixelArtContext ctx = null, List<PixelArtAnim> layout = null)
        {
            layout ??= Layout(kind);
            var size = Size(kind, layout);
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
            return Build(kind, ctx ?? new PixelArtContext(), (anim, f) =>
            {
                var cell = Cut(output, size.x, new RectInt(f * kind.width, size.y - (layout.IndexOf(anim) + 1) * kind.height, kind.width, kind.height));
                return Array.Exists(cell, c => c.a != 0) ? cell : null;
            }, layout.Contains);
        }

        // ghép sheet đủ mọi animation: frame vừa vẽ, không có thì frame đã lưu, slot trang bị thì tự dời theo thân
        private static Texture2D Build(PixelArtKind kind, PixelArtContext ctx, Func<PixelArtAnim, int, Color32[]> draw, Predicate<PixelArtAnim> has)
        {
            var all = All(kind);
            var cells = new Dictionary<string, Color32[]>(StringComparer.OrdinalIgnoreCase);
            var keyName = Key(all[0].name, 0);
            foreach (var anim in all)
            {
                var inRun = has(anim);
                Color32[] last = null;
                for (int f = 0; f < anim.frames; f++)
                {
                    var key = Key(anim.name, f);
                    var cell = inRun ? draw(anim, f) : null;
                    if (cell == null && ctx.Stored != null) ctx.Stored.TryGetValue(key, out cell);
                    if (cell != null) ctx.Drawn.Add(key);
                    else if (ctx.Body != null && key != keyName) cell = FollowBody(cells[keyName], ctx.Body, keyName, key, kind, ctx.Issues);
                    else if (!ctx.IsSlot && last != null)
                    {
                        cell = last;
                        if (inRun) ctx.Issues.Add($"{anim.name}: thiếu frame {f}, đã lặp frame trước");
                    }
                    cells[key] = cell;
                    last = cell ?? last;
                }
            }
            if (kind.animated && !ctx.IsSlot) Check(cells, all, kind, ctx, has);
            return Finish(cells, kind, all);
        }

        // dựng frame của một JSON: rows, hoặc from rồi move rồi put; frame được tham chiếu thì dựng trước và nhớ lại
        private sealed class Composer
        {
            public int FullFrames;

            private readonly GridData _data;
            private readonly PixelArtKind _kind;
            private readonly PixelArtContext _ctx;
            private readonly Color32[] _palette;
            private readonly Dictionary<string, Color32[]> _done = new(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<string> _busy = new(StringComparer.OrdinalIgnoreCase);
            private readonly int _w, _h, _scale, _lw, _lh;

            // đọc palette và tỉ lệ ô lưới của JSON
            public Composer(GridData data, PixelArtKind kind, PixelArtContext ctx)
            {
                _data = data;
                _kind = kind;
                _ctx = ctx;
                _w = kind.width;
                _h = kind.height;
                var settings = PixelArtSettings.instance.palette;
                var fromJson = data.palette is { Length: > 0 };
                _palette = new Color32[fromJson ? data.palette.Length : settings.Count];
                for (int i = 0; i < _palette.Length; i++) _palette[i] = !fromJson ? settings[i] : ColorUtility.TryParseHtmlString(data.palette[i], out var c) ? c : Color.magenta;
                _scale = data.scale > 0 ? data.scale : RowsScale(data, kind);
                _lw = Mathf.Max(1, _w / _scale);
                _lh = Mathf.Max(1, _h / _scale);
            }

            // JSON không ghi scale: chọn ước của chiều cao khung khớp nhất với số hàng và độ dài hàng dài nhất của frame gõ đủ đầu tiên, hoà thì theo loại
            private static int RowsScale(GridData data, PixelArtKind kind)
            {
                foreach (var anim in data.anims)
                foreach (var frame in anim.frames ?? Array.Empty<GridFrame>())
                {
                    if (!Has(frame?.rows)) continue;
                    int rows = frame.rows.Length, length = 0, best = kind.Scale;
                    foreach (var row in frame.rows) length = Mathf.Max(length, row?.Length ?? 0);
                    for (int d = 1; d <= kind.height; d++)
                        if (kind.height % d == 0 && Miss(kind, d, rows, length) < Miss(kind, best, rows, length)) best = d;
                    return best;
                }
                return kind.Scale;
            }

            // độ lệch của một tỉ lệ so với số hàng và số ký tự mỗi hàng đã gõ
            private static int Miss(PixelArtKind kind, int scale, int rows, int length) => Mathf.Abs(kind.height / scale - rows) + Mathf.Abs(kind.width / scale - length);

            // tìm animation theo tên; JSON đặt tên lạ thì mới lấy theo thứ tự của lần vẽ (bản cũ)
            public GridAnim Find(string name, int index)
            {
                foreach (var anim in _data.anims)
                    if (string.Equals(anim.name, name, StringComparison.OrdinalIgnoreCase)) return anim;
                if (index < 0 || index >= _data.anims.Length) return null;
                var candidate = _data.anims[index];
                var known = _kind.animated && PixelArtSettings.instance.animations.Exists(a => string.Equals(a.name, candidate.name, StringComparison.OrdinalIgnoreCase));
                return known ? null : candidate;
            }

            // dựng frame f của một animation trong JSON; trả null nếu JSON không viết frame đó
            public Color32[] Resolve(GridAnim source, string anim, int f)
            {
                var key = Key(anim, f);
                if (_done.TryGetValue(key, out var cell)) return cell;
                var frame = source?.frames != null && f >= 0 && f < source.frames.Length ? source.frames[f] : null;
                if (frame == null || (!Has(frame.rows) && string.IsNullOrEmpty(frame.from) && !Has(frame.move) && !Has(frame.put))) return null;
                if (!_busy.Add(key))
                {
                    _ctx.Issues.Add($"{key}: from tham chiếu vòng");
                    return null;
                }
                cell = new Color32[_w * _h];
                int bad = 0;
                if (Has(frame.rows)) bad += Rows(cell, frame.rows, key);
                else if (!string.IsNullOrEmpty(frame.from)) Copy(cell, frame.from, anim, key);
                foreach (var move in frame.move ?? Array.Empty<GridMove>()) Move(cell, move, key);
                foreach (var put in frame.put ?? Array.Empty<GridPut>())
                    for (int j = 0; put.rows != null && j < put.rows.Length; j++) bad += Stamp(cell, put.x, put.y + j, put.rows[j]);
                if (bad > 0) _ctx.Issues.Add($"{key}: {bad} ký tự sai màu hoặc rơi ngoài khung");
                _busy.Remove(key);
                _done[key] = cell;
                return cell;
            }

            // mảng có phần tử
            private static bool Has(Array array) => array != null && array.Length > 0;

            // tô frame gõ đủ; sai số hàng thì canh theo đáy khi pivot ở chân để bàn chân không trôi
            private int Rows(Color32[] cell, string[] rows, string key)
            {
                FullFrames++;
                int wrong = 0, bad = 0, shift = _kind.pivot.y < 0.5f ? _lh - rows.Length : 0;
                for (int y = 0; y < rows.Length; y++)
                {
                    var row = rows[y] ?? "";
                    if (row.Length != _lw) wrong++;
                    bad += Stamp(cell, 0, y + shift, row.Length > _lw ? row.Substring(0, _lw) : row);
                }
                if (rows.Length != _lh) _ctx.Issues.Add($"{key}: {rows.Length}/{_lh} hàng{(shift != 0 ? " (đã canh theo đáy)" : "")}");
                if (wrong > 0) _ctx.Issues.Add($"{key}: {wrong} hàng không đủ {_lw} ký tự");
                return bad;
            }

            // chép frame gốc: "Tên:số" hoặc "Tên/số", chỉ có số thì là frame của chính animation này; tìm trong JSON rồi tới frame đã lưu
            private void Copy(Color32[] cell, string from, string anim, string key)
            {
                int cut = from.LastIndexOfAny(new[] { ':', '/' });
                var name = cut < 0 ? anim : from.Substring(0, cut).Trim();
                Color32[] source = null;
                if (int.TryParse(cut < 0 ? from : from.Substring(cut + 1), out var index))
                {
                    source = Resolve(Find(name, -1), name, index);
                    if (source == null && _ctx.Stored != null) _ctx.Stored.TryGetValue(Key(name, index), out source);
                }
                if (source == null || source.Length != cell.Length) _ctx.Issues.Add($"{key}: không thấy frame gốc '{from}'");
                else Array.Copy(source, cell, cell.Length);
            }

            // cắt khối chữ nhật rồi dán lệch (dx, dy) ô; ô trong suốt của khối không đè lên chỗ mới
            private void Move(Color32[] cell, GridMove m, string key)
            {
                int x0 = Mathf.Clamp(m.x, 0, _lw) * _scale, y0 = Mathf.Clamp(m.y, 0, _lh) * _scale;
                int x1 = Mathf.Clamp(m.w > 0 ? m.x + m.w : _lw, 0, _lw) * _scale, y1 = Mathf.Clamp(m.h > 0 ? m.y + m.h : _lh, 0, _lh) * _scale;
                int bw = x1 - x0, bh = y1 - y0, lost = 0;
                if (bw <= 0 || bh <= 0) return;
                var block = new Color32[bw * bh];
                for (int y = 0; y < bh; y++)
                {
                    Array.Copy(cell, (y0 + y) * _w + x0, block, y * bw, bw);
                    Array.Clear(cell, (y0 + y) * _w + x0, bw);
                }
                for (int y = 0; y < bh; y++)
                for (int x = 0; x < bw; x++)
                {
                    var c = block[y * bw + x];
                    if (c.a == 0) continue;
                    int tx = x0 + x + m.dx * _scale, ty = y0 + y + m.dy * _scale;
                    if (tx < 0 || ty < 0 || tx >= _w || ty >= _h) lost++;
                    else cell[ty * _w + tx] = c;
                }
                if (lost > 0) _ctx.Issues.Add($"{key}: move đẩy {lost / (_scale * _scale)} ô ra ngoài khung");
            }

            // tô một chuỗi ký tự vào hàng lưới y từ cột x0, mỗi ký tự một khối scale x scale ('.' xoá); trả số ký tự sai màu hoặc rơi ngoài khung
            private int Stamp(Color32[] cell, int x0, int y, string row)
            {
                int bad = 0;
                for (int i = 0; row != null && i < row.Length; i++)
                {
                    int index = row[i] == '.' ? -1 : IndexChars.IndexOf(row[i]);
                    int px = (x0 + i) * _scale, py = y * _scale;
                    if (px < 0 || py < 0 || px + _scale > _w || py + _scale > _h || (row[i] != '.' && (index < 0 || index >= _palette.Length)))
                    {
                        bad++;
                        continue;
                    }
                    var color = index < 0 ? default : _palette[index];
                    for (int by = 0; by < _scale; by++)
                    for (int bx = 0; bx < _scale; bx++) cell[(py + by) * _w + px + bx] = color;
                }
                return bad;
            }
        }

        // dời nguyên lớp trang bị theo độ lệch của thân giữa frame gốc và frame này, so khớp điểm ảnh ở các hàng có trang bị
        private static Color32[] FollowBody(Color32[] slotKey, Dictionary<string, Color32[]> body, string keyName, string key, PixelArtKind kind, List<string> issues)
        {
            if (slotKey == null || !body.TryGetValue(keyName, out var bodyKey) || !body.TryGetValue(key, out var bodyFrame)) return null;
            int w = kind.width, h = kind.height, step = kind.Scale, range = 7 * Mathf.Max(1, kind.Lh / 32) * step, total = 0;
            var box = Box(slotKey, w, h);
            if (box.bottom < 0) return null;
            int top = Mathf.Max(0, box.top - range), bottom = Mathf.Min(h - 1, box.bottom + range);
            for (int y = box.top; y <= box.bottom; y++)
            for (int x = 0; x < w; x++)
                if (bodyKey[y * w + x].a != 0) total++;
            var best = (score: -1, near: -1, distance: int.MaxValue, dx: 0, dy: 0);
            for (int pass = 0; pass < (step > 1 ? 2 : 1); pass++)
            {
                int centerX = best.dx, centerY = best.dy, reach = pass == 0 ? range : step - 1, stride = pass == 0 ? step : 1;
                for (int dy = centerY - reach; dy <= centerY + reach; dy += stride)
                for (int dx = centerX - reach; dx <= centerX + reach; dx += stride)
                {
                    int score = 0, near = 0, distance = Mathf.Abs(dx) + Mathf.Abs(dy);
                    for (int y = Mathf.Max(top, -dy); y <= bottom && y + dy < h; y++)
                    for (int x = Mathf.Max(0, -dx); x < w && x + dx < w; x++)
                    {
                        var a = bodyKey[y * w + x];
                        if (a.a == 0) continue;
                        var b = bodyFrame[(y + dy) * w + x + dx];
                        if (b.a == 0 || a.r != b.r || a.g != b.g || a.b != b.b) continue;
                        if (y >= box.top && y <= box.bottom) score++;
                        else near++;
                    }
                    if (score < best.score || (score == best.score && (near < best.near || (near == best.near && distance >= best.distance)))) continue;
                    best = (score, near, distance, dx, dy);
                }
            }
            if (total > 0 && best.score * 2 < total) issues.Add($"{key}: thân đổi dáng nhiều ở vùng trang bị (khớp {best.score * 100 / total}%), nên vẽ tay frame này");
            else if (Mathf.Abs(best.dx) >= range || Mathf.Abs(best.dy) >= range) issues.Add($"{key}: thân dời xa hơn tầm dò {range / step} ô, trang bị có thể bị bỏ lại, nên vẽ tay frame này");
            var cell = new Color32[w * h];
            for (int y = Mathf.Max(0, -best.dy); y < h && y + best.dy < h; y++)
            for (int x = Mathf.Max(0, -best.dx); x < w && x + best.dx < w; x++) cell[(y + best.dy) * w + x + best.dx] = slotKey[y * w + x];
            return cell;
        }

        // soát các animation vừa vẽ của thân: chạm đất, bàn chân trụ, bước nhảy đỉnh đầu, frame trùng, chạm mép khung, hàng trống giữa hình
        private static void Check(Dictionary<string, Color32[]> cells, List<PixelArtAnim> all, PixelArtKind kind, PixelArtContext ctx, Predicate<PixelArtAnim> has)
        {
            int w = kind.width, h = kind.height, step = kind.Scale, u = Mathf.Max(1, kind.Lh / 32) * step, band = kind.FootBand;
            var keyCell = cells[Key(all[0].name, 0)];
            var ground = keyCell == null || !kind.Grounded ? -1 : Box(keyCell, w, h).bottom;
            foreach (var anim in all)
            {
                if (!has(anim)) continue;
                for (int f = 0; f < anim.frames; f++)
                {
                    var key = Key(anim.name, f);
                    var cell = cells[key];
                    var box = cell == null ? default : Box(cell, w, h);
                    if (cell == null || box.bottom < 0)
                    {
                        ctx.Issues.Add($"{key}: frame trống");
                        continue;
                    }
                    if (box.edge) ctx.Issues.Add($"{key}: hình chạm mép khung");
                    if (box.gap) ctx.Issues.Add($"{key}: có hàng trống giữa hình (move dời lên bị hở?)");
                    int lift = ground - box.bottom;
                    var strict = f == 0 || anim == all[0];
                    if (ground >= 0 && lift != 0 && (strict || lift < 0 || lift < 2 * u)) ctx.Issues.Add($"{key}: chân {(lift > 0 ? "hở" : "lún dưới")} mặt đất {Mathf.Abs(lift) / step} ô");
                    if (anim == all[0] && f > 0 && ground >= 0 && !Same(cell, keyCell, w, Mathf.Max(0, ground - band + 1), ground)) ctx.Issues.Add($"{key}: bàn chân trụ đổi pixel so với frame gốc");
                    var previous = f > 0 || (anim.loop && anim.frames > 2) ? cells[Key(anim.name, (f + anim.frames - 1) % anim.frames)] : null;
                    if (previous == null) continue;
                    int jump = Mathf.Abs(box.top - Box(previous, w, h).top);
                    if (anim.loop && jump > u) ctx.Issues.Add($"{key}: đỉnh đầu nhảy {jump / step} ô so với frame trước");
                    if (Same(cell, previous, w, 0, h - 1)) ctx.Issues.Add($"{key}: giống hệt frame trước, dùng cột Giữ thay vì vẽ 2 frame giống nhau");
                }
            }
        }

        // khung dọc của hình trong ô: hàng đục đầu và cuối, có hàng trống ở giữa không, có chạm mép trái/phải/trên không
        private static (int top, int bottom, bool gap, bool edge) Box(Color32[] cell, int w, int h)
        {
            int top = -1, bottom = -1;
            bool gap = false, edge = false;
            for (int y = 0; y < h; y++)
            {
                var any = false;
                for (int x = 0; x < w; x++)
                {
                    if (cell[y * w + x].a == 0) continue;
                    any = true;
                    if (x == 0 || x == w - 1 || y == 0) edge = true;
                }
                if (!any) continue;
                if (top < 0) top = y;
                if (bottom >= 0 && y - bottom > 1) gap = true;
                bottom = y;
            }
            return (top, bottom, gap, edge);
        }

        // hai ô giống hệt nhau trong các hàng y0..y1
        private static bool Same(Color32[] a, Color32[] b, int w, int y0, int y1)
        {
            for (int i = y0 * w; i < (y1 + 1) * w; i++)
            {
                if (a[i].a == 0 && b[i].a == 0) continue;
                if (a[i].a != b[i].a || a[i].r != b[i].r || a[i].g != b[i].g || a[i].b != b[i].b) return false;
            }
            return true;
        }

        // cắt một ô khỏi mảng pixel của texture (gốc dưới-trái) thành ô có hàng 0 ở trên cùng
        public static Color32[] Cut(Color32[] pixels, int textureWidth, RectInt rect)
        {
            var cell = new Color32[rect.width * rect.height];
            for (int y = 0; y < rect.height; y++) Array.Copy(pixels, (rect.yMax - 1 - y) * textureWidth + rect.x, cell, y * rect.width, rect.width);
            return cell;
        }

        // neo pivot đo trên frame gốc (ô đầu của sheet): hàng đục thấp nhất và tâm bề ngang bàn chân, làm tròn về góc ô lưới
        public static Vector2Int FootAnchor(Texture2D sheet, PixelArtKind kind, List<string> issues = null)
        {
            var nominal = kind.PivotPx();
            int w = kind.width, h = kind.height, step = kind.Scale;
            if (!kind.Grounded || sheet.width < w || sheet.height < h) return nominal;
            var cell = Cut(sheet.GetPixels32(), sheet.width, new RectInt(0, sheet.height - h, w, h));
            var box = Box(cell, w, h);
            if (box.bottom < 0) return nominal;
            int minX = w, maxX = -1;
            for (int y = Mathf.Max(0, box.bottom - kind.FootBand + 1); y <= box.bottom; y++)
            for (int x = 0; x < w; x++)
            {
                if (cell[y * w + x].a == 0) continue;
                minX = Mathf.Min(minX, x);
                maxX = Mathf.Max(maxX, x);
            }
            int span = (maxX - minX + 1) / step, ax = Mathf.FloorToInt((minX + maxX + 1) * 0.5f / step + 0.5f) * step;
            if (span % 2 != 0) issues?.Add($"Bề ngang chạm đất lẻ ({span} ô): pivot lệch nửa ô, lật hình sẽ lệch 1 ô");
            if (Mathf.Abs(ax - nominal.x) > w / 8)
            {
                issues?.Add($"Tâm chân lệch giữa khung {Mathf.Abs(ax - nominal.x) / step} ô: pivot ngang giữ ở giữa khung");
                ax = nominal.x;
            }
            return new Vector2Int(ax, h - 1 - box.bottom);
        }

        // palette trong cài đặt dạng Color32, giới hạn ở số màu đánh chỉ số được
        private static List<Color32> IndexedPalette()
        {
            var settings = PixelArtSettings.instance.palette;
            var palette = new List<Color32>();
            for (int i = 0; i < Mathf.Min(settings.Count, PixelArtSettings.MaxColors); i++) palette.Add(settings[i]);
            return palette;
        }

        // đổi một ô thành các hàng ký tự chỉ số ở lưới logic để làm mẫu canh; legend là bảng màu đang dùng, mặc định là palette cài đặt
        public static string[] ToRows(Color32[] cell, PixelArtKind kind, List<Color32> legend = null)
        {
            legend ??= IndexedPalette();
            var rows = new string[kind.Lh];
            var sb = new StringBuilder(kind.Lw);
            for (int y = 0; y < rows.Length; y++)
            {
                sb.Clear();
                for (int x = 0; x < kind.Lw; x++)
                {
                    var c = cell[y * kind.Scale * kind.width + x * kind.Scale];
                    int index = c.a < 128 ? -1 : LegendIndex(c, legend);
                    sb.Append(index < 0 ? '.' : IndexChars[index]);
                }
                rows[y] = sb.ToString();
            }
            return rows;
        }

        // chỉ số của một màu trong bảng: khớp đúng thì lấy; không ép palette thì thêm màu lạ vào cuối bảng, còn lại lấy màu gần nhất
        private static int LegendIndex(Color32 c, List<Color32> legend)
        {
            int index = legend.FindIndex(p => p.r == c.r && p.g == c.g && p.b == c.b);
            if (index >= 0) return index;
            if (PixelArtSettings.instance.lockPalette || legend.Count >= PixelArtSettings.MaxColors) return legend.Count > 0 ? Nearest(c, legend) : -1;
            legend.Add(c);
            return legend.Count - 1;
        }

        // ước số ký tự model phải gõ: frame gốc gõ đủ, frame còn lại chỉ là from + move + put
        public static int Estimate(PixelArtKind kind, bool slot, bool keyStored)
        {
            var layout = Layout(kind);
            int full = (kind.Lw + 3) * kind.Lh, frames = 0;
            foreach (var anim in layout) frames += anim.frames;
            if (!kind.animated) return full;
            if (slot) return full / 4 + frames * full / 20;
            var typeKey = !keyStored || layout.Contains(All(kind)[0]);
            return (typeKey ? full : 0) + (frames - (typeKey ? 1 : 0)) * full * 3 / 10;
        }

        // trạng thái chung khi dựng prompt lưới: bảng màu của các hàng mẫu, đã in hàng mẫu chưa, frame gốc đã lưu để tham chiếu
        private sealed class PromptState
        {
            public readonly List<Color32> Legend = IndexedPalette();
            public bool Sampled;
            public string StoredKey;
        }

        // prompt chung cho Claude Code (lưới JSON) và API ảnh (sprite sheet)
        public static string BuildPrompt(PixelArtKind kind, string subject, string slot, string variant, string refPath, string basePath, string baseRows, bool grid, PixelArtContext ctx = null)
        {
            var s = PixelArtSettings.instance;
            var sb = new StringBuilder();
            var state = new PromptState();
            var isSlot = kind.animated && !string.IsNullOrEmpty(slot) && slot != s.BaseSlot;
            sb.AppendLine($"Asset: {kind.name}. {kind.notes}");
            sb.AppendLine($"Chủ đề: {subject}");
            sb.AppendLine($"Phong cách: {s.style}");
            if (!grid)
            {
                AppendImage(sb, kind, slot, variant, isSlot);
                return sb.ToString();
            }
            AppendGrid(sb, kind, slot, variant, isSlot, basePath, baseRows, ctx, state);
            if (!string.IsNullOrEmpty(refPath)) sb.AppendLine($"Ảnh tham khảo: {refPath} - mở ra xem, giữ thiết kế và màu, vẽ lại ở độ phân giải trên.");
            AppendFormat(sb, kind, isSlot, state);
            return sb.ToString();
        }

        // phần prompt cho API sinh ảnh: kích thước, pivot, animation và yêu cầu sprite sheet
        private static void AppendImage(StringBuilder sb, PixelArtKind kind, string slot, string variant, bool isSlot)
        {
            var s = PixelArtSettings.instance;
            var layout = Layout(kind);
            sb.AppendLine($"Mỗi frame {kind.width}x{kind.height} pixel. Pivot ({kind.pivot.x:0.##}, {kind.pivot.y:0.##}) tính từ góc dưới-trái; mọi frame giữ cùng vị trí và tỉ lệ.");
            if (kind.animated)
            {
                sb.Append("Animation (đúng thứ tự):");
                foreach (var anim in layout) sb.Append($" {anim.name} {anim.frames} frame{(anim.loop ? " lặp liền mạch" : "")};");
                sb.AppendLine();
                if (isSlot) sb.AppendLine($"Chỉ vẽ lớp '{slot}' ({variant}); mọi chỗ khác trong suốt. Lớp này đè lên thân gốc nên phải khớp dáng thân trong từng frame của từng animation.");
            }
            var size = Size(kind, layout);
            sb.AppendLine(kind.animated
                ? $"Xuất một sprite sheet dạng lưới, mỗi hàng là một animation theo thứ tự trên, mỗi ô một frame, tỉ lệ toàn ảnh {size.x}:{size.y}, nền một màu phẳng hoặc trong suốt."
                : "Một hình duy nhất, nền một màu phẳng hoặc trong suốt.");
            if (s.lockPalette) sb.AppendLine("Chỉ dùng các màu: " + PaletteHex(s.palette));
        }

        // phần mô tả cho backend gõ lưới: lưới logic, mặt đất, animation kèm thời lượng và kịch bản dáng, quy tắc chuyển động, mẫu canh
        private static void AppendGrid(StringBuilder sb, PixelArtKind kind, string slot, string variant, bool isSlot, string basePath, string baseRows, PixelArtContext ctx, PromptState state)
        {
            var layout = Layout(kind);
            var first = All(kind)[0];
            int lw = kind.Lw, lh = kind.Lh, scale = kind.Scale, u = Mathf.Max(1, lh / 32), feet = (kind.FootBand + scale - 1) / scale;
            var pivot = kind.PivotPx() / scale;
            sb.AppendLine($"Lưới {lw}x{lh} ô{(scale > 1 ? $", mỗi ô là một khối {scale}x{scale} pixel của khung {kind.width}x{kind.height}" : "")}. x = cột tính từ trái (0..{lw - 1}), y = hàng tính từ trên (0..{lh - 1}).");
            if (!isSlot && !kind.Grounded) sb.AppendLine($"Tâm hình nằm giữa cột {pivot.x - 1} và cột {pivot.x}, giữa hàng {lh - pivot.y - 1} và hàng {lh - pivot.y}.");
            else if (!isSlot && kind.animated) sb.AppendLine($"Mặt đất là hàng {lh - 1}: bàn chân chạm hàng {lh - 1}, không chừa hàng trống bên dưới, không vẽ bóng đổ. Tâm hai bàn chân nằm giữa cột {pivot.x - 1} và cột {pivot.x}; bề ngang phần chạm đất là số chẵn.");
            else if (!isSlot) sb.AppendLine($"Đáy hình chạm hàng {lh - 1}, không chừa hàng trống bên dưới, không vẽ bóng đổ. Tâm đáy nằm giữa cột {pivot.x - 1} và cột {pivot.x}.");
            if (!kind.animated) return;

            sb.AppendLine($"Animation (đúng tên, đúng số frame; u = {u} ô):");
            foreach (var anim in layout) sb.AppendLine($"- {anim.name}: {anim.frames} frame, {(anim.loop ? "lặp liền mạch" : "chạy một lần")}, mỗi frame {Durations(anim)} ms. {anim.notes}");
            Color32[] keyCell = null;
            (isSlot ? ctx?.Body : ctx?.Stored)?.TryGetValue(Key(first.name, 0), out keyCell);
            if (isSlot)
            {
                AppendSlot(sb, kind, slot, variant, keyCell, basePath, baseRows, ctx, state);
                return;
            }

            var typeKey = keyCell == null || layout.Contains(first);
            var key = Key((typeKey && !layout.Contains(first) ? layout[0] : first).name, 0);
            int body = Mathf.RoundToInt(0.8125f * lh), head = lh - body, torso = head + Mathf.RoundToInt(0.35f * body), legs = torso + Mathf.RoundToInt(0.31f * body);
            sb.AppendLine($"Gợi ý chia khối cho dáng người cao {body} ô: đầu và tóc hàng {head}-{torso - 1}, thân và tay hàng {torso}-{legs - 1}, chân hàng {legs}-{lh - 1}. Dáng khác thì tự chia nhưng nhớ hàng của từng khối để dời.");
            sb.AppendLine("Quy tắc chuyển động:");
            sb.AppendLine((typeKey ? $"1. Chỉ frame gốc {key} được vẽ đủ bằng \"rows\". Mọi frame khác" : $"1. Frame gốc {key} đã có sẵn, không gõ frame \"rows\" nào. Mọi frame") + " = \"from\" (chép một frame đã có) + \"move\" (dời nguyên khối theo số nguyên ô) + \"put\" (vá vùng nhỏ đổi hình: tay, chân, mắt). Không gõ lại đầu, mặt, thân: ô nào không dời thì giữ nguyên.");
            sb.AppendLine("2. Khối đầu và thân dời cùng nhau, không tách cổ. Frame gốc là dáng đứng cao nhất: khối chỉ dời xuống hoặc ngang; dời lên sẽ hở một hàng trống, khi đó phải put vá hàng hở.");
            sb.AppendLine($"3. Chân trụ luôn chạm hàng {lh - 1}. Trong {first.name}, {feet} hàng dưới cùng (bàn chân) giữ nguyên từng ô ở mọi frame.");
            sb.AppendLine($"4. Đỉnh đầu lệch tối đa {u} ô giữa hai frame liền nhau, kể cả từ frame cuối về frame đầu của animation lặp.");
            sb.AppendLine($"5. Dời xa thì bước ngắn dần ({3 * u}, {2 * u}, {u} ô); lấy đà thì ngược lại. Phần phụ (đuôi tóc, áo choàng) có thể trễ hơn thân 1 frame bằng \"put\" nhỏ.");
            sb.AppendLine("6. Giữ khối lượng: bẹt ra thì thấp xuống, kéo dài thì hẹp lại.");
            sb.AppendLine("7. Animation lặp: frame cuối là frame đứng ngay TRƯỚC frame đầu, không chép lại frame đầu. Hai frame liền nhau không được giống hệt nhau (muốn giữ lâu đã có thời lượng ghi ở trên).");
            sb.AppendLine($"8. Không để hình chạm cột 0, cột {lw - 1} hoặc hàng 0.");
            sb.AppendLine("9. Mỗi vật liệu dùng 3 sắc độ liền nhau trong palette và giữ đúng ký tự màu đó ở mọi frame.");
            sb.AppendLine("10. Vũ khí, khiên, mũ, áo giáp thuộc slot riêng: không vẽ vào thân.");
            if (typeKey) return;
            state.StoredKey = key;
            sb.AppendLine($"Frame gốc {key} đã có trong project. KHÔNG vẽ lại, chỉ tham chiếu bằng \"from\":\"{key}\" (số ở đầu dòng là số hàng, không thuộc dữ liệu):");
            AppendRows(sb, keyCell, kind, state);
        }

        // phần prompt cho slot trang bị: frame gốc đã có của lớp, thân gốc dạng chữ để canh từng ô, và luật tool tự dời lớp theo thân
        private static void AppendSlot(StringBuilder sb, PixelArtKind kind, string slot, string variant, Color32[] bodyKey, string basePath, string baseRows, PixelArtContext ctx, PromptState state)
        {
            var first = All(kind)[0];
            var key = Key(first.name, 0);
            Color32[] own = null;
            if (!Layout(kind).Contains(first)) ctx?.Stored?.TryGetValue(key, out own);
            sb.AppendLine($"Chỉ vẽ lớp '{slot}' ({variant}); mọi chỗ khác trong suốt. Lớp này nằm đè lên thân gốc, cùng lưới, cùng toạ độ.");
            if (own == null) sb.AppendLine($"Bắt buộc vẽ {key} của lớp này: gõ đủ \"rows\", hoặc \"put\" một khối nhỏ lên ô trống.");
            else
            {
                state.StoredKey = key;
                sb.AppendLine($"Lớp này đã có {key} trong project. KHÔNG vẽ lại {first.name}, chỉ tham chiếu bằng \"from\":\"{key}\". Lớp hiện có ở {key} (số ở đầu dòng là số hàng, không thuộc dữ liệu):");
                AppendRows(sb, own, kind, state);
            }
            sb.AppendLine("Frame nào không viết (để {} hoặc bỏ hẳn animation) thì tool tự dời lớp theo đúng chuyển động của thân, nên KHÔNG viết những frame mà trang bị chỉ đi theo thân. Chỉ viết thêm frame mà trang bị đổi hình hoặc đổi chỗ so với thân (vd vũ khí lúc tấn công) bằng \"from\" / \"move\" / \"put\".");
            sb.AppendLine($"\"from\" chỉ chép được frame có viết trong chính JSON này hoặc frame đã vẽ của lớp (thường là {key}); frame do tool tự dời thì KHÔNG chép được.");
            if (bodyKey == null)
            {
                if (!string.IsNullOrEmpty(basePath)) sb.AppendLine($"Thân gốc: {basePath} - mở ra xem rồi canh theo. Sheet này mỗi ô {kind.width}x{kind.height}, hàng từ trên xuống: {baseRows}; animation nào thân không có thì tự suy dáng.");
                return;
            }
            sb.AppendLine($"Thân gốc ở frame {key} (chỉ để canh từng ô, không chép vào kết quả; số ở đầu dòng là số hàng, không thuộc dữ liệu):");
            AppendRows(sb, bodyKey, kind, state);
            int budget = 20000;
            foreach (var anim in Layout(kind))
            {
                if (anim.loop) continue;
                for (int f = 0; f < anim.frames; f++)
                {
                    if (!ctx.Body.TryGetValue(Key(anim.name, f), out var cell)) continue;
                    budget -= (kind.Lw + 4) * kind.Lh;
                    if (budget < 0) return;
                    sb.AppendLine($"Thân ở {Key(anim.name, f)}:");
                    AppendRows(sb, cell, kind, state);
                }
            }
        }

        // phần yêu cầu định dạng trả về: mẫu JSON khớp với việc phải làm (gõ frame gốc, chỉ dựng từ frame đã lưu, hoặc đặt trang bị), giải nghĩa từng trường và bảng palette
        private static void AppendFormat(StringBuilder sb, PixelArtKind kind, bool isSlot, PromptState state)
        {
            var s = PixelArtSettings.instance;
            int lw = kind.Lw, lh = kind.Lh, body = Mathf.RoundToInt(0.8125f * lh), legs = lh - body + Mathf.RoundToInt(0.35f * body) + Mathf.RoundToInt(0.31f * body);
            var placeSlot = isSlot && state.StoredKey == null;
            var first = (placeSlot ? All(kind) : Layout(kind))[0].name;
            var from = state.StoredKey ?? first + ":0";
            var open = "{" + (s.lockPalette ? "" : "\"palette\":[\"#rrggbb\",...],") + $"\"scale\":{kind.Scale},\"anims\":[{{\"name\":\"{first}\",\"frames\":[";
            var full = $"{{\"rows\":[\"<{lw} ký tự>\",\"...\"]}}";
            var put = $"\"put\":[{{\"x\":{lw / 3},\"y\":{lh / 3},\"rows\":[\"1ff1\",\"....\"]}}]";
            var move = isSlot ? "{\"dx\":2,\"dy\":1}" : $"{{\"x\":0,\"y\":0,\"w\":{lw},\"h\":{legs},\"dx\":0,\"dy\":1}}";
            var derived = $"{{\"from\":\"{from}\",\"move\":[{move}],{put}}}";
            var frames = !kind.animated ? full : placeSlot ? "{" + put + "}" : state.StoredKey != null ? derived : full + "," + derived;
            sb.AppendLine();
            sb.AppendLine("Tự gõ rồi in thẳng ra câu trả lời: không viết script, không chạy lệnh, không ghi file (chỉ được dùng Read để xem ảnh).");
            sb.AppendLine("Trả về DUY NHẤT một object JSON, không giải thích, không code fence:");
            sb.AppendLine(open + frames + "]}]}");
            sb.AppendLine(state.StoredKey == null
                ? $"- \"rows\": gõ đủ một frame: đúng {lh} chuỗi (từ trên xuống), mỗi chuỗi đúng {lw} ký tự. '.' = trong suốt, ký tự khác = màu theo bảng palette bên dưới."
                : $"- Không gõ frame \"rows\" nào: {state.StoredKey} đã có sẵn, mọi frame bắt đầu bằng \"from\". Trong \"put\": '.' = xoá ô, ký tự khác = màu theo bảng palette bên dưới.");
            if (kind.animated)
            {
                sb.AppendLine($"- \"from\": frame dùng làm gốc để chép: \"TênAnimation:sốFrame\" (vd \"{from}\"), hoặc chỉ số frame của chính animation này (vd \"1\").");
                sb.AppendLine("- \"move\": cắt khối chữ nhật có góc trên-trái (x, y), rộng w, cao h rồi dán lệch dx cột (dương = sang phải) và dy hàng (dương = xuống). Bỏ x, y = 0; bỏ w hoặc h = lấy tới mép phải hoặc mép dưới. Ô trong suốt của khối không đè lên chỗ mới.");
                sb.AppendLine($"- \"put\": thay vùng bắt đầu tại cột x, hàng y bằng các chuỗi trong \"rows\" ('.' xoá ô cũ). Vùng càng nhỏ càng tốt; không chắc số cột thì bỏ x (= 0) và gõ đủ {lw} ký tự cho các hàng cần thay.");
                sb.AppendLine("- Thứ tự trong một frame: chép \"from\", rồi mọi \"move\", rồi mọi \"put\". Toạ độ của \"put\" là vị trí sau khi đã dời.");
            }
            if (s.lockPalette) sb.Append("Palette (ký tự=màu), KHÔNG in lại palette trong JSON:");
            else
            {
                sb.AppendLine($"Tự chọn palette tối đa {PixelArtSettings.MaxColors} màu và in ở trường \"palette\"; '0'-'9' rồi 'a'-'z' rồi 'A'-'Z' (phân biệt hoa thường) là chỉ số trong palette đó.");
                if (!state.Sampled) return;
                sb.Append("Các hàng mẫu ở trên dùng bảng sau; trường \"palette\" phải bắt đầu bằng đúng các màu này theo thứ tự, màu mới thêm vào sau:");
            }
            for (int i = 0; i < state.Legend.Count; i++) sb.Append(' ').Append(IndexChars[i]).Append("=#").Append(ColorUtility.ToHtmlStringRGB(state.Legend[i]).ToLowerInvariant());
            sb.AppendLine();
        }

        // in một frame thành các hàng ký tự kèm số hàng ở đầu dòng để model dò toạ độ
        private static void AppendRows(StringBuilder sb, Color32[] cell, PixelArtKind kind, PromptState state)
        {
            state.Sampled = true;
            var rows = ToRows(cell, kind, state.Legend);
            for (int y = 0; y < rows.Length; y++) sb.Append(y.ToString("00")).Append('|').AppendLine(rows[y]);
        }

        // thời lượng từng frame tính bằng ms, cách nhau dấu gạch chéo
        public static string Durations(PixelArtAnim anim)
        {
            var ticks = anim.Ticks();
            var parts = new string[anim.frames];
            for (int f = 0; f < parts.Length; f++) parts[f] = Mathf.RoundToInt(1000f * (ticks[f + 1] - ticks[f]) / anim.fps).ToString();
            return string.Join("/", parts);
        }

        // palette dạng mảng JSON hex
        private static string PaletteHex(List<Color> palette)
        {
            var parts = new string[palette.Count];
            for (int i = 0; i < parts.Length; i++) parts[i] = "\"#" + ColorUtility.ToHtmlStringRGB(palette[i]).ToLowerInvariant() + "\"";
            return "[" + string.Join(",", parts) + "]";
        }

        // tô các ô vào sheet (mỗi hàng một animation, mỗi cột một frame), cắt alpha về 0/1 và ép palette nếu bật
        private static Texture2D Finish(Dictionary<string, Color32[]> cells, PixelArtKind kind, List<PixelArtAnim> all)
        {
            var s = PixelArtSettings.instance;
            var size = Size(kind);
            var pixels = new Color32[size.x * size.y];
            var palette = new Color32[s.palette.Count];
            for (int i = 0; i < palette.Length; i++) palette[i] = s.palette[i];
            for (int r = 0; r < all.Count; r++)
            for (int f = 0; f < all[r].frames; f++)
            {
                if (!cells.TryGetValue(Key(all[r].name, f), out var cell) || cell == null || cell.Length != kind.width * kind.height) continue;
                for (int y = 0; y < kind.height; y++) Array.Copy(cell, y * kind.width, pixels, (size.y - r * kind.height - 1 - y) * size.x + f * kind.width, kind.width);
            }
            for (int i = 0; i < pixels.Length; i++)
            {
                var c = pixels[i];
                if (c.a < 128)
                {
                    pixels[i] = default;
                    continue;
                }
                if (s.lockPalette && palette.Length > 0) c = palette[Nearest(c, palette)];
                c.a = 255;
                pixels[i] = c;
            }
            var tex = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        // chỉ số màu gần nhất trong palette
        private static int Nearest(Color32 c, IList<Color32> palette)
        {
            int best = 0, bestDistance = int.MaxValue;
            for (int i = 0; i < palette.Count; i++)
            {
                var d = Distance(c, palette[i]);
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = i;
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
