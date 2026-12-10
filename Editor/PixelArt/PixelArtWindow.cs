using System.IO;
using System.Linq;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    public class PixelArtWindow : EditorWindow
    {
        private static readonly string[] Tabs = { "Vẽ", "Cài đặt" };

        [SerializeField] private int _tab;
        [SerializeField] private int _kind;
        [SerializeField] private string _asset = "Hero";
        [SerializeField] private int _slot;
        [SerializeField] private string _variant = "";
        [SerializeField] private string _prompt = "";
        [SerializeField] private string _refPath = "";
        [SerializeField] private float _zoom = 4f;
        [SerializeField] private int _previewAnim;

        private PixelArtJob _job;
        private Texture2D _result;
        private string _error;
        private Vector2 _scroll;
        private double _previewStart;
        private string _resultLayout;
        private PixelArtSheet.RefMeasure? _measure;
        private PropertyTree _settingsTree;
        private bool _settingsDirty;

        // mở cửa sổ ở tab vẽ
        [MenuItem("VTC/Pixel Art/Generator", priority = 88)]
        private static void Open() => OpenTab(0);

        // mở cửa sổ ở tab cài đặt
        [MenuItem("VTC/Pixel Art/Settings", priority = 89)]
        private static void OpenSettings() => OpenTab(1);

        // mở cửa sổ và chọn tab
        private static void OpenTab(int tab)
        {
            var window = GetWindow<PixelArtWindow>("Pixel Art");
            window.minSize = new Vector2(460, 560);
            window._tab = tab;
        }

        // lưu cài đặt, dọn texture, cây Odin và huỷ việc đang chạy
        private void OnDisable()
        {
            SaveSettings();
            _settingsTree?.Dispose();
            _settingsTree = null;
            if (_job is { IsDone: false }) _job.Cancel();
            if (_result) DestroyImmediate(_result);
        }

        // theo dõi job và chạy preview
        private void Update()
        {
            if (_job != null)
            {
                _job.Poll();
                if (_job.IsDone) OnJobDone();
                Repaint();
            }
            else if (_result) Repaint();
        }

        // vẽ toàn bộ cửa sổ
        private void OnGUI()
        {
            var s = PixelArtSettings.instance;
            _tab = GUILayout.Toolbar(_tab, Tabs, GUILayout.Height(24));
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (_tab == 1) DrawSettings();
            else if (s.kinds.Count == 0) EditorGUILayout.HelpBox("Chưa có loại asset nào. Thêm trong tab Cài đặt > Loại asset.", MessageType.Warning);
            else
            {
                DrawRequest(s);
                DrawActions();
                DrawPreview();
            }
            EditorGUILayout.EndScrollView();
        }

        // cài đặt theo project vẽ bằng Odin, đổi gì lưu ngay
        private void DrawSettings()
        {
            EditorGUILayout.HelpBox("Lưu ở ProjectSettings/VtcPixelArt.asset, commit cùng project. API key lưu riêng trên máy.", MessageType.Info);
            if (_settingsTree == null)
            {
                _settingsTree = PropertyTree.Create(PixelArtSettings.instance);
                _settingsTree.OnPropertyValueChanged += (_, _) => _settingsDirty = true;
            }
            _settingsTree.Draw(false);
            if (PixelArtSettings.instance.backend == PixelArtBackend.Http)
                PixelArtSettings.ApiKey = EditorGUILayout.PasswordField("API Key", PixelArtSettings.ApiKey);
            SaveSettings();
        }

        // ghi cài đặt nếu có thay đổi
        private void SaveSettings()
        {
            if (!_settingsDirty) return;
            _settingsDirty = false;
            PixelArtSettings.instance.SaveSettings();
        }

        // các trường mô tả asset cần vẽ
        private void DrawRequest(PixelArtSettings s)
        {
            EditorGUILayout.BeginHorizontal();
            var backend = (PixelArtBackend)EditorGUILayout.EnumPopup("Backend", s.backend);
            if (backend != s.backend)
            {
                s.backend = backend;
                s.SaveSettings();
            }
            if (GUILayout.Button("Cài đặt", GUILayout.Width(70))) _tab = 1;
            EditorGUILayout.EndHorizontal();

            _kind = Mathf.Clamp(EditorGUILayout.Popup("Loại", _kind, s.kinds.Select(k => k.name).ToArray()), 0, s.kinds.Count - 1);
            var kind = s.kinds[_kind];
            EditorGUILayout.LabelField(" ", $"{kind.width}x{kind.height} px", EditorStyles.miniLabel);
            _asset = EditorGUILayout.TextField(kind.animated ? "Nhân vật" : "Tên asset", _asset);
            if (kind.animated) DrawAnimToggles(s);
            DrawCostHint(s, kind);
            if (kind.animated && s.slots.Count > 0)
            {
                _slot = Mathf.Clamp(EditorGUILayout.Popup("Slot", _slot, s.slots.ToArray()), 0, s.slots.Count - 1);
                _variant = EditorGUILayout.TextField("Biến thể", _variant);
                var variants = PixelArtImporter.Variants(kind, _asset, s.slots[_slot]);
                if (variants.Length > 0) EditorGUILayout.LabelField(" ", "Đã có: " + string.Join(", ", variants), EditorStyles.miniLabel);
                if (_slot > 0 && PixelArtImporter.BaseSheetPath(kind, _asset) == null)
                    EditorGUILayout.HelpBox($"Chưa có slot gốc '{s.BaseSlot}' cho {_asset}. Vẽ thân trước để trang bị khớp dáng.", MessageType.Warning);
            }

            EditorGUILayout.LabelField("Mô tả");
            _prompt = EditorGUILayout.TextArea(_prompt, GUILayout.MinHeight(60));
            EditorGUILayout.BeginHorizontal();
            var refAsset = AssetDatabase.LoadAssetAtPath<Texture2D>(_refPath);
            var picked = (Texture2D)EditorGUILayout.ObjectField("Ảnh ref", refAsset, typeof(Texture2D), false, GUILayout.Height(18), GUILayout.MinWidth(0));
            if (picked != refAsset) _refPath = picked ? AssetDatabase.GetAssetPath(picked) : "";
            if (GUILayout.Button("File...", GUILayout.Width(50)))
            {
                var path = EditorUtility.OpenFilePanel("Ảnh tham khảo", "", "png,jpg,jpeg");
                if (!string.IsNullOrEmpty(path)) _refPath = path;
            }
            if (GUILayout.Button("X", GUILayout.Width(22))) _refPath = "";
            EditorGUILayout.EndHorizontal();
            if (picked != refAsset) _measure = null;
            if (string.IsNullOrEmpty(_refPath)) return;
            if (!refAsset) EditorGUILayout.LabelField(" ", _refPath, EditorStyles.miniLabel);
            DrawMeasure(kind);
        }

        // cảnh báo khi lưới pixel Claude phải gõ quá lớn
        private static void DrawCostHint(PixelArtSettings s, PixelArtKind kind)
        {
            if (s.backend != PixelArtBackend.ClaudeCode) return;
            var frames = PixelArtSheet.Layout(kind).Sum(a => a.frames);
            var pixels = frames * kind.width * kind.height;
            if (pixels <= 32 * 32 * 16) return;
            EditorGUILayout.HelpBox($"Claude phải gõ {pixels / 1000} nghìn pixel ({frames} frame {kind.width}x{kind.height}): rất lâu, dễ lệch hàng. Nên giảm khung, bớt animation, hoặc dùng backend Http cho khung lớn.", MessageType.Warning);
        }

        // bật/tắt animation sẽ vẽ, lưu thẳng vào cài đặt
        private void DrawAnimToggles(PixelArtSettings s)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("Animation");
            foreach (var anim in s.animations)
            {
                var on = GUILayout.Toggle(anim.generate, anim.name, "Button", GUILayout.MinWidth(0));
                if (on == anim.generate) continue;
                anim.generate = on;
                s.SaveSettings();
            }
            EditorGUILayout.EndHorizontal();
        }

        // đo tỉ lệ pixel của ảnh ref và áp kích thước vào loại đang chọn
        private void DrawMeasure(PixelArtKind kind)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(" ");
            if (GUILayout.Button("Đo pixel ảnh ref", GUILayout.MinWidth(0))) MeasureRef();
            EditorGUILayout.EndHorizontal();
            if (_measure is not { } r) return;
            EditorGUILayout.LabelField(" ", $"1 pixel art = {r.Scale} px ảnh · ảnh gốc {r.Native.x}x{r.Native.y} · vật {r.Subject.width}x{r.Subject.height}", EditorStyles.miniLabel);
            int w = Even(r.Subject.width + 2), h = Even(r.Subject.height + 2);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel(new GUIContent(" ", $"Áp vào loại {kind.name}"));
            if (GUILayout.Button(new GUIContent($"Khung {w}x{h}", "Khung = vật + lề 1px"), GUILayout.MinWidth(0))) ApplySize(kind, w, h);
            if (GUILayout.Button(new GUIContent($"Khung {r.Native.x}x{r.Native.y}", "Khung = cả ảnh"), GUILayout.MinWidth(0))) ApplySize(kind, r.Native.x, r.Native.y);
            if (GUILayout.Button(new GUIContent($"PPU {r.Subject.height}", "1 unit = chiều cao vật"), GUILayout.MinWidth(0))) ApplyPpu(r.Subject.height);
            EditorGUILayout.EndHorizontal();
        }

        // đọc ảnh ref (asset hoặc file ngoài) và đo
        private void MeasureRef()
        {
            var src = new Texture2D(2, 2);
            try
            {
                if (!src.LoadImage(File.ReadAllBytes(Path.GetFullPath(_refPath)))) throw new IOException("Không đọc được ảnh.");
                _measure = PixelArtSheet.Measure(src);
            }
            catch (System.Exception e)
            {
                _error = e.Message;
            }
            finally
            {
                DestroyImmediate(src);
            }
        }

        // đặt kích thước khung cho loại và lưu
        private static void ApplySize(PixelArtKind kind, int width, int height)
        {
            kind.width = width;
            kind.height = height;
            PixelArtSettings.instance.SaveSettings();
        }

        // đặt Pixels Per Unit và lưu
        private static void ApplyPpu(int ppu)
        {
            PixelArtSettings.instance.pixelsPerUnit = Mathf.Max(1, ppu);
            PixelArtSettings.instance.SaveSettings();
        }

        // làm tròn lên số chẵn
        private static int Even(int value) => value + (value & 1);

        // nút sinh, huỷ, mở file và báo lỗi
        private void DrawActions()
        {
            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            if (_job != null)
            {
                GUILayout.Label($"Đang vẽ bằng {PixelArtSettings.instance.backend}... {EditorApplication.timeSinceStartup - _job.StartTime:0}s");
                if (GUILayout.Button("Huỷ", GUILayout.Width(60))) _job.Cancel();
            }
            else
            {
                GUI.enabled = !string.IsNullOrWhiteSpace(_prompt) || !string.IsNullOrEmpty(_refPath);
                if (GUILayout.Button("Vẽ", GUILayout.Height(26))) Generate();
                GUI.enabled = true;
                if (GUILayout.Button("Mở JSON/PNG...", GUILayout.Width(110), GUILayout.Height(26))) LoadFile();
            }
            EditorGUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(_error)) EditorGUILayout.HelpBox(_error.Length > 1500 ? _error.Substring(0, 1500) + "..." : _error, MessageType.Error);
        }

        // phát preview từng animation, zoom, nút nhập vào project
        private void DrawPreview()
        {
            if (!_result) return;
            var s = PixelArtSettings.instance;
            var kind = s.kinds[_kind];
            if (PixelArtSheet.LayoutKey(kind) != _resultLayout)
            {
                EditorGUILayout.HelpBox("Loại, kích thước hoặc animation đã đổi sau khi vẽ. Vẽ lại hoặc trả về như cũ để xem và nhập.", MessageType.Warning);
                return;
            }
            var layout = PixelArtSheet.Layout(kind);
            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            if (kind.animated) _previewAnim = Mathf.Clamp(GUILayout.Toolbar(_previewAnim, layout.Select(a => a.name).ToArray()), 0, layout.Count - 1);
            GUILayout.FlexibleSpace();
            GUILayout.Label("Zoom", GUILayout.Width(36));
            _zoom = Mathf.Round(GUILayout.HorizontalSlider(_zoom, 1f, 10f, GUILayout.Width(90)));
            GUILayout.Label(_zoom + "x", GUILayout.Width(28));
            EditorGUILayout.EndHorizontal();

            var anim = layout[_previewAnim];
            var frame = (int)((EditorApplication.timeSinceStartup - _previewStart) * anim.fps);
            frame = anim.loop ? frame % anim.frames : Mathf.Min(frame % (anim.frames + anim.fps / 2), anim.frames - 1);
            var area = GUILayoutUtility.GetRect(kind.width * _zoom, kind.height * _zoom, GUILayout.ExpandWidth(false));
            area.x = (position.width - area.width) * 0.5f;
            EditorGUI.DrawRect(area, new Color(0.3f, 0.3f, 0.3f));
            var size = PixelArtSheet.Size(kind);
            GUI.DrawTextureWithTexCoords(area, _result, new Rect((float)frame * kind.width / size.x, 1f - (_previewAnim + 1f) * kind.height / size.y, (float)kind.width / size.x, (float)kind.height / size.y));

            EditorGUILayout.Space();
            if (GUILayout.Button("Nhập vào project", GUILayout.Height(28))) ImportResult(kind);
        }

        // bắt đầu sinh với backend đang chọn
        private void Generate()
        {
            var s = PixelArtSettings.instance;
            var kind = s.kinds[_kind];
            var slot = kind.animated && s.slots.Count > 0 ? s.slots[_slot] : null;
            var refFull = string.IsNullOrEmpty(_refPath) ? null : Path.GetFullPath(_refPath);
            var basePng = kind.animated && _slot > 0 ? PixelArtImporter.BaseSheetPath(kind, _asset) : null;
            _error = null;
            _job = new PixelArtJob(kind, _prompt, slot, _variant, refFull, basePng == null ? null : Path.GetFullPath(basePng), PixelArtImporter.BaseRows(basePng), s.backend);
        }

        // nhận kết quả job vào preview
        private void OnJobDone()
        {
            _error = _job.Error;
            if (_job.Result) SetResult(_job.Result);
            _job = null;
        }

        // nạp lưới JSON hoặc PNG có sẵn (agent viết ra, hoặc vẽ tay) vào preview
        private void LoadFile()
        {
            var path = EditorUtility.OpenFilePanel("Mở lưới JSON hoặc PNG", Path.Combine(PixelFxSetup.ProjectRoot, "Temp", "PixelArt"), "json,png");
            if (string.IsNullOrEmpty(path)) return;
            var kind = PixelArtSettings.instance.kinds[_kind];
            _error = null;
            try
            {
                if (path.EndsWith(".json"))
                {
                    SetResult(PixelArtSheet.FromGrid(File.ReadAllText(path), kind));
                    return;
                }
                var src = new Texture2D(2, 2);
                src.LoadImage(File.ReadAllBytes(path));
                SetResult(PixelArtSheet.FromImage(src, kind, PixelArtSettings.instance.removeBackground));
                DestroyImmediate(src);
            }
            catch (System.Exception e)
            {
                _error = e.Message;
            }
        }

        // thay texture preview và phát lại từ đầu
        private void SetResult(Texture2D tex)
        {
            if (_result) DestroyImmediate(_result);
            _result = tex;
            _resultLayout = PixelArtSheet.LayoutKey(PixelArtSettings.instance.kinds[_kind]);
            _previewAnim = 0;
            _previewStart = EditorApplication.timeSinceStartup;
        }

        // ghi kết quả vào project và ping asset
        private void ImportResult(PixelArtKind kind)
        {
            var s = PixelArtSettings.instance;
            var slot = kind.animated && s.slots.Count > 0 ? s.slots[_slot] : null;
            var asset = PixelArtImporter.Import(_result, kind, _asset, slot, _variant);
            EditorGUIUtility.PingObject(asset);
        }
    }
}
