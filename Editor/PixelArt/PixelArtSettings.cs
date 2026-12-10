using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    public enum PixelArtBackend { ClaudeCode, Http }

    [Serializable]
    public class PixelArtKind
    {
        [TableColumnWidth(90, false)] public string name;
        [TableColumnWidth(50, false), MinValue(1)] public int width = 32;
        [TableColumnWidth(50, false), MinValue(1)] public int height = 32;
        [TableColumnWidth(50, false), MinValue(1), LabelText("Phóng"), Tooltip("Vẽ lưới nhỏ hơn rồi phóng nguyên lần: khung 128x128 phóng 4 = gõ lưới 32x32. Số ký tự phải gõ giảm theo bình phương")] public int scale = 1;
        [TableColumnWidth(110, false), Tooltip("0..1 tính từ góc dưới-trái, (0.5, 0) = giữa chân. Y = 0 thì pivot đo theo bàn chân của hình")] public Vector2 pivot = new(0.5f, 0f);
        [TableColumnWidth(60, false), Tooltip("Có animation và slot trang bị (paper doll)")] public bool animated;
        [Tooltip("Ghi chú gửi kèm prompt")] public string notes;

        public int Scale => Mathf.Max(1, scale);
        public int Lw => Mathf.Max(1, width / Scale);
        public int Lh => Mathf.Max(1, height / Scale);
        public bool Grounded => pivot.y <= 0f;
        public int FootBand => Mathf.Max(2 * Scale, height / 16);

        // pivot danh nghĩa tính bằng pixel từ góc dưới-trái, luôn rơi vào góc ô lưới
        public Vector2Int PivotPx() => new(Mathf.RoundToInt(pivot.x * Lw) * Scale, Mathf.RoundToInt(pivot.y * Lh) * Scale);
    }

    [Serializable]
    public class PixelArtAnim
    {
        [TableColumnWidth(40, false), LabelText("Vẽ"), Tooltip("Tắt thì lần vẽ tới bỏ qua animation này; frame đã có vẫn được giữ")] public bool generate = true;
        [TableColumnWidth(80, false)] public string name;
        [TableColumnWidth(60, false), MinValue(1)] public int frames = 4;
        [TableColumnWidth(50, false), MinValue(1)] public int fps = 8;
        [TableColumnWidth(70, false), LabelText("Giữ"), Tooltip("Số nhịp 1/fps mỗi frame đứng lại, vd 3,2,3,2. Trống = mỗi frame 1 nhịp")] public string holds = "";
        [TableColumnWidth(45, false)] public bool loop = true;
        [LabelText("Dáng"), Tooltip("Kịch bản dáng từng frame, gửi kèm prompt")] public string notes = "";

        // mốc bắt đầu từng frame tính bằng nhịp 1/fps, phần tử cuối là tổng số nhịp
        public int[] Ticks()
        {
            var parts = string.IsNullOrWhiteSpace(holds) ? Array.Empty<string>() : holds.Split(',');
            var ticks = new int[frames + 1];
            for (int f = 0; f < frames; f++) ticks[f + 1] = ticks[f] + (f < parts.Length && int.TryParse(parts[f], out var hold) ? Mathf.Max(1, hold) : 1);
            return ticks;
        }
    }

    [UnityEditor.FilePath("ProjectSettings/VtcPixelArt.asset", UnityEditor.FilePathAttribute.Location.ProjectFolder)]
    public class PixelArtSettings : ScriptableSingleton<PixelArtSettings>
    {
        private const string General = "Chung";
        private const string Kinds = "Loại asset";
        private const string Doll = "Paper doll";
        private const string Backend = "Backend";

        // fps mặc định của bản cũ, cùng thứ tự với Presets
        private static readonly int[] OldFps = { 6, 10, 12 };

        [FoldoutGroup(General, true), FolderPath, LabelText("Thư mục xuất")] public string outputFolder = "Assets/PixelArt";
        [FoldoutGroup(General), MinValue(1), LabelText("Pixels Per Unit")] public int pixelsPerUnit = 32;
        [FoldoutGroup(General), MultiLineProperty(3), LabelText("Phong cách")] public string style = "Pixel art sạch, viền tối 1px, ánh sáng từ trên-trái, mỗi vật liệu 3-4 sắc độ, không khử răng cưa, không gradient mượt.";
        [FoldoutGroup(General), LabelText("Ép về palette"), Tooltip("Mọi pixel bị đưa về màu gần nhất trong palette")] public bool lockPalette = true;
        [FoldoutGroup(General), ListDrawerSettings(NumberOfItemsPerPage = 12), LabelText("Palette")]
        [InfoBox("Tối đa 62 màu (Claude Code đánh chỉ số 0-9, a-z, A-Z).", InfoMessageType.Warning, nameof(TooManyColors))]
        public List<Color> palette = new()
        {
            Hex("0f0f14"), Hex("2b2b36"), Hex("4d4d5c"), Hex("7a7a8a"), Hex("b0b0bd"), Hex("f2f2f5"),
            Hex("3b0f14"), Hex("6e1a22"), Hex("a3232e"), Hex("d63c3c"), Hex("f07a6a"), Hex("ffc2b3"),
            Hex("3d2112"), Hex("6b3a1f"), Hex("9c5a2b"), Hex("d48a3a"), Hex("f2b65e"), Hex("ffe0a3"),
            Hex("4a3b0d"), Hex("7d6614"), Hex("b39a1f"), Hex("e6cc33"), Hex("f7e670"), Hex("fff7c2"),
            Hex("0f2e1a"), Hex("1c5230"), Hex("2e7d3d"), Hex("4fae4a"), Hex("8fd66b"), Hex("d1f5a8"),
            Hex("0d2b33"), Hex("145257"), Hex("1f7f80"), Hex("33b3aa"), Hex("6fe0d0"), Hex("c2fff2"),
            Hex("141a3d"), Hex("1f2f6b"), Hex("2e4da3"), Hex("4078d6"), Hex("7aaef2"), Hex("c2e0ff"),
            Hex("2b1238"), Hex("4d1f63"), Hex("7a2e8f"), Hex("ad4bb8"), Hex("d983d1"), Hex("f5c2ec")
        };

        public const int MaxColors = 62;

        [FoldoutGroup(Kinds), TableList(AlwaysExpanded = true, DrawScrollView = false), HideLabel]
        public List<PixelArtKind> kinds = new()
        {
            new PixelArtKind { name = "Character", width = 32, height = 32, pivot = new Vector2(0.5f, 0f), animated = true, notes = "Nhân vật nhìn nghiêng 3/4 quay phải, chân chạm hàng pixel cuối." },
            new PixelArtKind { name = "Icon", width = 32, height = 32, pivot = new Vector2(0.5f, 0.5f), notes = "Icon vật phẩm, nằm giữa khung, chừa lề 1px." },
            new PixelArtKind { name = "Prop", width = 32, height = 32, pivot = new Vector2(0.5f, 0f), notes = "Đồ vật đặt trên mặt đất." },
            new PixelArtKind { name = "Tile", width = 16, height = 16, pivot = new Vector2(0.5f, 0.5f), notes = "Tile lặp liền mạch 4 cạnh." },
            new PixelArtKind { name = "Background", width = 320, height = 180, pivot = new Vector2(0.5f, 0.5f), notes = "Nền phủ kín khung, không ô trong suốt." }
        };

        [FoldoutGroup(Doll), LabelText("Slot"), InfoBox("Slot đầu là thân gốc, các slot sau vẽ đè theo dáng thân. Thứ tự = sortingOrder.")]
        public List<string> slots = new() { "Body", "Armor", "Hair", "Helmet", "Weapon", "Shield" };
        [FoldoutGroup(Doll), TableList(AlwaysExpanded = true, DrawScrollView = false), LabelText("Animation")]
        [InfoBox("Animation đầu tiên là dáng gốc: frame 0 của nó được vẽ đủ, mọi frame khác dựng từ đó. Thời lượng mỗi frame = Giữ / fps.")]
        public List<PixelArtAnim> animations = Presets();

        [FoldoutGroup(Backend), EnumToggleButtons, HideLabel] public PixelArtBackend backend = PixelArtBackend.ClaudeCode;
        [FoldoutGroup(Backend), ShowIf(nameof(IsClaude)), LabelText("Model"), ValueDropdown(nameof(Models), AppendNextDrawer = true), Tooltip("sonnet nhanh và rẻ nhất mà vẫn đẹp. Trống = model mặc định của Claude Code")]
        public string claudeModel = "sonnet";
        [FoldoutGroup(Backend), ShowIf(nameof(IsClaude)), LabelText("Effort"), ValueDropdown(nameof(Efforts)), Tooltip("low nhanh hơn nhiều: model ít suy nghĩ, vẽ thẳng")]
        public string claudeEffort = "low";
        [FoldoutGroup(Backend), MinValue(10), LabelText("Timeout (giây)")] public int timeoutSeconds = 600;
        [FoldoutGroup(Backend), ShowIf(nameof(IsHttp)), LabelText("URL")] public string httpUrl = "https://api.openai.com/v1/images/generations";
        [FoldoutGroup(Backend), ShowIf(nameof(IsHttp)), LabelText("Header xác thực")] public string httpAuthHeader = "Authorization";
        [FoldoutGroup(Backend), ShowIf(nameof(IsHttp)), LabelText("Tiền tố key")] public string httpAuthPrefix = "Bearer ";
        [FoldoutGroup(Backend), ShowIf(nameof(IsHttp)), MultiLineProperty(5), LabelText("Body JSON")]
        [InfoBox("Biến: {prompt} {width} {height} {sheet_width} {sheet_height} {ref_base64} {ref_data_url}")]
        public string httpBody = "{\"model\":\"gpt-image-1\",\"prompt\":\"{prompt}\",\"size\":\"1024x1024\",\"background\":\"transparent\"}";
        [FoldoutGroup(Backend), ShowIf(nameof(IsHttp)), LabelText("Trường ảnh"), Tooltip("Tên trường trong JSON trả về chứa ảnh: base64, data URL hoặc URL")] public string httpImageField = "b64_json";
        [FoldoutGroup(Backend), ShowIf(nameof(IsHttp)), LabelText("Xoá nền"), Tooltip("Xoá màu nền lấy theo pixel góc trên-trái")] public bool removeBackground = true;

        [SerializeField, HideInInspector] private int version;

        private bool IsClaude => backend == PixelArtBackend.ClaudeCode;
        private static string[] Models => new[] { "sonnet", "opus", "haiku", "" };
        private static string[] Efforts => new[] { "low", "medium", "high", "" };
        private bool IsHttp => backend == PixelArtBackend.Http;
        private bool TooManyColors => palette.Count > MaxColors;

        // tìm loại theo tên, không có thì lấy loại đầu
        public PixelArtKind GetKind(string kindName) => kinds.Find(k => k.name == kindName) ?? kinds[0];

        public string BaseSlot => slots.Count > 0 ? slots[0] : "Body";

        public static string ApiKey
        {
            get => EditorPrefs.GetString(ApiKeyPref, "");
            set => EditorPrefs.SetString(ApiKeyPref, value);
        }

        private static string ApiKeyPref => "VTC.PixelArt.ApiKey." + PlayerSettings.productGUID;

        // bỏ cờ NotEditable để sửa được trong cửa sổ, rồi nâng cài đặt bản cũ
        private void OnEnable()
        {
            hideFlags &= ~HideFlags.NotEditable;
            Upgrade();
        }

        // nâng một lần từ bản chưa có Giữ/Dáng; ghi đè cả hai trường vì file cũ thiếu chúng thì Unity để lại giá trị của phần tử mặc định cùng vị trí
        private void Upgrade()
        {
            if (version >= 2) return;
            version = 2;
            var fresh = !System.IO.File.Exists(GetFilePath());
            var presets = Presets();
            foreach (var anim in animations)
            {
                int i = presets.FindIndex(p => p.name == anim.name);
                var sameFrames = i >= 0 && anim.frames == presets[i].frames;
                var preset = sameFrames && (anim.fps == OldFps[i] || (fresh && anim.fps == presets[i].fps)) ? presets[i] : null;
                anim.notes = sameFrames ? presets[i].notes : "";
                anim.holds = preset?.holds ?? "";
                if (preset != null) anim.fps = preset.fps;
            }
        }

        // animation mặc định: số frame, fps, nhịp giữ và kịch bản dáng (u = 1 ô ở lưới cao 32)
        private static List<PixelArtAnim> Presets() => new()
        {
            new PixelArtAnim
            {
                name = "Idle", frames = 4, fps = 10, holds = "3,2,3,2", loop = true,
                notes = "f0 đứng thẳng (frame gốc). f1 = from 0: dời khối đầu+thân xuống 1u (gối chùng). f2 = from 1: put hai tay hạ thêm 1u (vai thả lỏng). f3 = from 0: put hai tay còn thấp 1u. Hai hàng bàn chân giữ nguyên từng ô ở cả 4 frame."
            },
            new PixelArtAnim
            {
                name = "Walk", frames = 6, fps = 8, holds = "", loop = true,
                notes = "Mọi frame from frame gốc, giữ nguyên đầu+thân, chỉ put chân và tay. f0 chạm đất: khối đầu+thân xuống 1u; chân gần duỗi ra trước 3u gót chạm, chân xa ra sau 3u nhón mũi; tay ngược chân, lệch 2u. f1 lún: đầu+thân vẫn xuống 1u; bàn chân trước đặt phẳng lùi còn 1u, chân sau nhấc 1u; tay rộng nhất 3u. f2 qua: đầu+thân về cao độ gốc; chân trụ thẳng dưới thân, chân kia co gối nhấc 2u; tay dọc thân. f3, f4, f5 = from 0, 1, 2 rồi put lại chân và tay đổi bên; chân và tay phía xa tối hơn 1 sắc độ."
            },
            new PixelArtAnim
            {
                name = "Attack", frames = 4, fps = 24, holds = "1,3,2,2", loop = false,
                notes = "f0 vung: from frame gốc, khối đầu+thân tới 2u, chân trước bước tới 2u, tay cầm vũ khí vung từ sau-trên ra trước. f1 trúng đòn (giữ lâu nhất): from 0, đầu+thân tới thêm 1u và xuống 1u, tay duỗi hết ra trước. f2 đà tiếp: from 1, tay hạ thấp 2u. f3 thu về: from frame gốc, đầu+thân còn tới 1u, tay về gần thế đứng. Vệt chém thuộc slot vũ khí: dày 2u ở f0, mảnh 1u ở f1."
            }
        };

        // ghi xuống ProjectSettings/VtcPixelArt.asset
        public void SaveSettings() => Save(true);

        // đổi mã hex sang màu
        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;
    }
}
