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
        private static GUIStyle _wrapArea;

        [SerializeField] private int _tab;
        [SerializeField] private int _kind;
        [SerializeField] private string _asset = "Hero";
        [SerializeField] private int _slot;
        [SerializeField] private string _variant = "";
        [SerializeField] private string _prompt = "";
        [SerializeField] private string _refPath = "";
        [SerializeField] private float _zoom = 4f;
        [SerializeField] private int _previewAnim;
        [SerializeField] private bool _paused;
        [SerializeField] private int _frame;
        [SerializeField] private bool _onion = true;

        // đích của lần vẽ đang chạy và của kết quả đang xem: kết quả luôn được nhập vào đúng nơi nó được vẽ cho, dù các ô nhập đã đổi
        private (PixelArtKind kind, string asset, string slot, string variant, PixelArtContext ctx) _pending, _shown;
        private PixelArtJob _job;
        private Texture2D _result;
        private Texture2D _under;
        private Vector2Int _anchor;
        private string _error;
        private string _stats;
        private Vector2 _scroll;
        private double _previewStart;
        private string _resultLayout;
        private PixelArtSheet.RefMeasure? _measure;
        private PropertyTree _settingsTree;
        private bool _settingsDirty;
        private bool _blocked;
        private string _keyStamp;
        private bool _keyStored;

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
            else if (_result && !_paused) Repaint();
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
            EditorGUILayout.LabelField(" ", kind.Scale > 1 ? $"{kind.width}x{kind.height} px, gõ lưới {kind.Lw}x{kind.Lh} (phóng {kind.Scale})" : $"{kind.width}x{kind.height} px", EditorStyles.miniLabel);
            _asset = EditorGUILayout.TextField(kind.animated ? "Nhân vật" : "Tên asset", _asset);
            if (kind.animated) DrawAnimToggles(s);
            if (kind.animated && s.slots.Count > 0)
            {
                _slot = Mathf.Clamp(EditorGUILayout.Popup("Slot", _slot, s.slots.ToArray()), 0, s.slots.Count - 1);
                _variant = EditorGUILayout.TextField("Biến thể", _variant);
                var variants = PixelArtImporter.Variants(kind, _asset, s.slots[_slot]);
                if (variants.Length > 0) EditorGUILayout.LabelField(" ", "Đã có: " + string.Join(", ", variants), EditorStyles.miniLabel);
                if (_slot > 0 && PixelArtImporter.BaseSheetPath(kind, _asset) == null)
                    EditorGUILayout.HelpBox($"Chưa có slot gốc '{s.BaseSlot}' cho {_asset}. Vẽ thân trước để trang bị khớp dáng.", MessageType.Warning);
            }
            _blocked = DrawEstimate(s, kind);

            EditorGUILayout.LabelField("Mô tả");
            _wrapArea ??= new GUIStyle(EditorStyles.textArea) { wordWrap = true };
            _prompt = EditorGUILayout.TextArea(_prompt, _wrapArea, GUILayout.MinHeight(60));
            var before = _refPath;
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
            if (_refPath != before) _measure = null;
            if (string.IsNullOrEmpty(_refPath)) return;
            if (!refAsset) EditorGUILayout.LabelField(" ", _refPath, EditorStyles.miniLabel);
            DrawMeasure(kind);
        }

        // ước tính số ký tự và thời gian gõ lưới; chặn lần vẽ quá lớn, gợi ý phóng lưới hoặc đổi model; trả true khi phải chặn
        private bool DrawEstimate(PixelArtSettings s, PixelArtKind kind)
        {
            if (s.backend != PixelArtBackend.ClaudeCode) return false;
            var first = PixelArtSheet.All(kind)[0];
            var keyStored = kind.animated && KeyStored(kind, first.name);
            var chars = PixelArtSheet.Estimate(kind, kind.animated && _slot > 0, keyStored);
            var model = s.claudeModel ?? "";
            var slow = (model.Contains("opus") ? 3.6f : model.Contains("haiku") ? 4.2f : 1f) * (s.claudeEffort == "low" ? 1f : 1.9f);
            var seconds = 2 + chars * 0.0142f * slow;
            EditorGUILayout.LabelField(" ", $"Ước tính: ~{chars:N0} ký tự phải gõ · ~{seconds:0}s ({(model.Length > 0 ? model : "mặc định")} {s.claudeEffort})", EditorStyles.miniLabel);
            if (kind.width % kind.Scale != 0 || kind.height % kind.Scale != 0) EditorGUILayout.HelpBox($"Khung {kind.width}x{kind.height} không chia hết cho Phóng {kind.Scale}: phần dư bên phải và phía dưới sẽ để trống.", MessageType.Warning);
            if (kind.animated && _slot == 0 && !keyStored && !PixelArtSheet.Layout(kind).Contains(first)) EditorGUILayout.HelpBox($"Chưa có frame gốc: nên bật vẽ {first.name} trước, các animation khác dựng từ {first.name}:0.", MessageType.Info);
            if (slow > 1f)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.HelpBox($"Model {model} / effort {s.claudeEffort} gõ lưới chậm hơn sonnet + low khoảng {slow:0.#} lần mà hình không đẹp hơn rõ (đo nhân vật 14 frame: 78s với sonnet + low, 525s với opus + medium).", MessageType.Warning);
                if (GUILayout.Button("Dùng\nsonnet + low", GUILayout.Width(90), GUILayout.Height(38)))
                {
                    s.claudeModel = "sonnet";
                    s.claudeEffort = "low";
                    s.SaveSettings();
                }
                EditorGUILayout.EndHorizontal();
            }
            if (chars <= PixelArtSheet.MaxChars && seconds <= s.timeoutSeconds) return false;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.HelpBox($"Quá lớn để gõ lưới (giới hạn {PixelArtSheet.MaxChars:N0} ký tự / {s.timeoutSeconds}s một lần vẽ). Phóng lưới lên, bớt animation, đổi model nhanh hơn, hoặc dùng backend Http.", MessageType.Error);
            for (int factor = 2; factor <= 4; factor *= 2)
            {
                var scale = kind.Scale * factor;
                if (kind.width % scale != 0 || kind.height % scale != 0) continue;
                if (!GUILayout.Button($"Phóng x{factor}\n{kind.width / scale}x{kind.height / scale}", GUILayout.Width(70), GUILayout.Height(38))) continue;
                kind.scale = scale;
                s.SaveSettings();
            }
            EditorGUILayout.EndHorizontal();
            return true;
        }

        // frame gốc đã lưu thật chưa (cùng nguồn với prompt); chỉ đọc lại PNG khi file, khung hoặc animation đầu đổi
        private bool KeyStored(PixelArtKind kind, string first)
        {
            var path = PixelArtImporter.SheetPath(kind, _asset, null, _slot == 0 ? _variant : null);
            var stamp = File.Exists(path) ? $"{path}|{File.GetLastWriteTimeUtc(path).Ticks}|{kind.width}x{kind.height}|{first}" : null;
            if (stamp == _keyStamp) return _keyStored;
            _keyStamp = stamp;
            _keyStored = stamp != null && PixelArtImporter.StoredFrames(path, kind, true).ContainsKey(PixelArtSheet.Key(first, 0));
            return _keyStored;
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
            if (GUILayout.Button(new GUIContent($"Khung {Even(r.Native.x)}x{Even(r.Native.y)}", "Khung = cả ảnh"), GUILayout.MinWidth(0))) ApplySize(kind, Even(r.Native.x), Even(r.Native.y));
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

        // đặt kích thước khung cho loại (lưới gõ đúng bằng khung) và lưu
        private static void ApplySize(PixelArtKind kind, int width, int height)
        {
            kind.width = width;
            kind.height = height;
            kind.scale = 1;
            PixelArtSettings.instance.SaveSettings();
        }

        // đặt Pixels Per Unit và lưu
        private static void ApplyPpu(int ppu)
        {
            PixelArtSettings.instance.pixelsPerUnit = Mathf.Max(1, ppu);
            PixelArtSettings.instance.SaveSettings();
        }

        // làm tròn lên số chẵn để pivot giữa khung rơi vào góc pixel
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
                GUI.enabled = !_blocked && (!string.IsNullOrWhiteSpace(_prompt) || !string.IsNullOrEmpty(_refPath));
                if (GUILayout.Button("Vẽ", GUILayout.Height(26))) Generate();
                GUI.enabled = true;
                if (GUILayout.Button("Mở JSON/PNG...", GUILayout.Width(110), GUILayout.Height(26))) LoadFile();
            }
            EditorGUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(_stats)) EditorGUILayout.LabelField("Lần vẽ gần nhất", _stats, EditorStyles.miniLabel);
            if (!string.IsNullOrEmpty(_error)) EditorGUILayout.HelpBox(_error.Length > 1500 ? _error.Substring(0, 1500) + "..." : _error, MessageType.Error);
        }

        // preview từng animation theo nhịp giữ: dừng, lật frame, bóng mờ frame trước, vạch mặt đất và pivot, lớp thân dưới trang bị
        private void DrawPreview()
        {
            if (!_result) return;
            var kind = _shown.kind;
            if (kind == null || !PixelArtSettings.instance.kinds.Contains(kind) || PixelArtSheet.LayoutKey(kind) != _resultLayout)
            {
                EditorGUILayout.HelpBox("Loại, kích thước hoặc danh sách animation đã đổi sau khi vẽ. Vẽ lại hoặc trả về như cũ để xem và nhập.", MessageType.Warning);
                return;
            }
            var all = PixelArtSheet.All(kind);
            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            var picked = kind.animated ? Mathf.Clamp(GUILayout.Toolbar(_previewAnim, all.Select(a => a.name).ToArray()), 0, all.Count - 1) : 0;
            if (picked != _previewAnim)
            {
                _previewAnim = picked;
                _previewStart = EditorApplication.timeSinceStartup;
                _frame = 0;
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label("Zoom", GUILayout.Width(36));
            _zoom = Mathf.Round(GUILayout.HorizontalSlider(_zoom, 1f, 10f, GUILayout.Width(90)));
            GUILayout.Label(_zoom + "x", GUILayout.Width(28));
            EditorGUILayout.EndHorizontal();

            var anim = all[_previewAnim];
            var frame = _paused ? Mathf.Clamp(_frame, 0, anim.frames - 1) : Playing(anim);
            if (kind.animated)
            {
                EditorGUILayout.BeginHorizontal();
                _paused = GUILayout.Toggle(_paused, _paused ? "Chạy" : "Dừng", "Button", GUILayout.Width(50));
                GUI.enabled = _paused;
                _frame = EditorGUILayout.IntSlider(frame, 0, anim.frames - 1);
                _onion = GUILayout.Toggle(_onion, new GUIContent("Bóng mờ", "Vẽ mờ frame trước dưới frame đang xem; ở frame 0 của animation lặp là frame cuối"), GUILayout.Width(70));
                GUI.enabled = true;
                GUILayout.Label(PixelArtSheet.Durations(anim).Split('/')[frame] + " ms", EditorStyles.miniLabel, GUILayout.Width(50));
                EditorGUILayout.EndHorizontal();
            }

            var area = GUILayoutUtility.GetRect(kind.width * _zoom, kind.height * _zoom, GUILayout.ExpandWidth(false));
            area.x = Mathf.Max(area.x, Mathf.Round((position.width - area.width) * 0.5f));
            EditorGUI.DrawRect(area, new Color(0.3f, 0.3f, 0.3f));
            var size = PixelArtSheet.Size(kind);
            if (_under && _under.width == size.x && _under.height == size.y) DrawFrame(area, _under, kind, size, frame, 0.6f);
            if (_paused && _onion && anim.frames > 1 && (frame > 0 || anim.loop)) DrawFrame(area, _result, kind, size, (frame + anim.frames - 1) % anim.frames, 0.35f);
            DrawFrame(area, _result, kind, size, frame, 1f);
            EditorGUI.DrawRect(new Rect(area.x, area.yMax - _anchor.y * _zoom - 1, area.width, 1), Color.green);
            EditorGUI.DrawRect(new Rect(area.x + _anchor.x * _zoom, area.y, 1, area.height), Color.green);

            var issues = _shown.ctx.Issues;
            if (issues.Count > 0) EditorGUILayout.HelpBox($"Soát lỗi ({issues.Count}):\n{string.Join("\n", issues.Take(8))}{(issues.Count > 8 ? $"\n... và {issues.Count - 8} dòng nữa (xem Console sau khi nhập)" : "")}", MessageType.Warning);
            EditorGUILayout.Space();
            GUI.enabled = _job == null;
            if (GUILayout.Button("Nhập vào project: " + (kind.animated ? $"{_shown.asset} / {_shown.slot} / {(string.IsNullOrWhiteSpace(_shown.variant) ? _shown.slot : _shown.variant)}" : $"{kind.name} / {_shown.asset}"), GUILayout.Height(28))) ImportResult();
            GUI.enabled = true;
        }

        // vẽ một frame của sheet (hàng = animation đang xem) vào vùng preview với độ mờ cho trước
        private void DrawFrame(Rect area, Texture2D sheet, PixelArtKind kind, Vector2Int size, int frame, float alpha)
        {
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTextureWithTexCoords(area, sheet, new Rect((float)frame * kind.width / size.x, 1f - (_previewAnim + 1f) * kind.height / size.y, (float)kind.width / size.x, (float)kind.height / size.y));
            GUI.color = Color.white;
        }

        // frame đang phát theo nhịp giữ; animation không lặp thì nghỉ nửa giây ở frame cuối rồi phát lại
        private int Playing(PixelArtAnim anim)
        {
            var ticks = anim.Ticks();
            int total = ticks[anim.frames], tick = (int)((EditorApplication.timeSinceStartup - _previewStart) * anim.fps), frame = 0;
            tick = anim.loop ? tick % total : Mathf.Min(tick % (total + Mathf.Max(1, anim.fps / 2)), total - 1);
            while (frame < anim.frames - 1 && ticks[frame + 1] <= tick) frame++;
            return frame;
        }

        // bắt đầu sinh với backend đang chọn; lỗi lúc chuẩn bị (đọc file, URL) hiện trong cửa sổ
        private void Generate()
        {
            var s = PixelArtSettings.instance;
            var kind = s.kinds[_kind];
            var slot = kind.animated && s.slots.Count > 0 ? s.slots[_slot] : null;
            _error = null;
            _stats = null;
            try
            {
                var refFull = string.IsNullOrEmpty(_refPath) ? null : Path.GetFullPath(_refPath);
                var basePng = kind.animated && _slot > 0 ? PixelArtImporter.BaseSheetPath(kind, _asset) : null;
                _pending = (kind, _asset, slot, _variant, PixelArtImporter.Context(kind, _asset, slot, _variant));
                _job = new PixelArtJob(kind, _prompt, slot, _variant, refFull, basePng == null ? null : Path.GetFullPath(basePng), PixelArtImporter.BaseRows(basePng), s.backend, _pending.ctx);
            }
            catch (System.Exception e)
            {
                _error = e.Message;
            }
        }

        // nhận kết quả job vào preview
        private void OnJobDone()
        {
            var job = _job;
            _job = null;
            _error = job.Error;
            _stats = job.Stats;
            if (!string.IsNullOrEmpty(_stats)) Debug.Log("[PixelArt] Claude Code: " + _stats);
            if (job.Result) SetResult(job.Result);
        }

        // nạp lưới JSON hoặc PNG có sẵn (agent viết ra, hoặc vẽ tay) vào preview; PNG đúng cỡ sheet đủ mọi animation thì đọc mọi hàng
        private void LoadFile()
        {
            var path = EditorUtility.OpenFilePanel("Mở lưới JSON hoặc PNG", Path.Combine(PixelFxSetup.ProjectRoot, "Temp", "PixelArt"), "json,png");
            if (string.IsNullOrEmpty(path)) return;
            var s = PixelArtSettings.instance;
            var kind = s.kinds[_kind];
            var slot = kind.animated && s.slots.Count > 0 ? s.slots[_slot] : null;
            _error = null;
            _stats = null;
            var src = new Texture2D(2, 2);
            try
            {
                _pending = (kind, _asset, slot, _variant, PixelArtImporter.Context(kind, _asset, slot, _variant));
                if (path.EndsWith(".json"))
                {
                    SetResult(PixelArtSheet.FromGrid(File.ReadAllText(path), kind, _pending.ctx));
                    return;
                }
                src.LoadImage(File.ReadAllBytes(path));
                var full = PixelArtSheet.Size(kind);
                SetResult(PixelArtSheet.FromImage(src, kind, s.removeBackground, _pending.ctx, src.width == full.x && src.height == full.y ? PixelArtSheet.All(kind) : null));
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

        // nhận texture preview cho đích đang chờ: đo neo pivot, nạp lớp thân để xem dưới trang bị và phát lại từ đầu
        private void SetResult(Texture2D tex)
        {
            if (_result) DestroyImmediate(_result);
            _shown = _pending;
            _result = tex;
            _resultLayout = PixelArtSheet.LayoutKey(_shown.kind);
            _previewAnim = 0;
            _frame = 0;
            _previewStart = EditorApplication.timeSinceStartup;
            _under = _shown.ctx.IsSlot ? AssetDatabase.LoadAssetAtPath<Texture2D>(PixelArtImporter.BaseSheetPath(_shown.kind, _shown.asset) ?? "") : null;
            try
            {
                _anchor = PixelArtImporter.Anchor(tex, _shown.kind, _shown.asset, _shown.slot, _shown.variant);
            }
            catch (System.InvalidOperationException e)
            {
                _anchor = _shown.kind.PivotPx();
                _error = e.Message;
            }
        }

        // ghi kết quả vào đúng đích nó được vẽ cho và ping asset
        private void ImportResult()
        {
            try
            {
                EditorGUIUtility.PingObject(PixelArtImporter.Import(_result, _shown.kind, _shown.asset, _shown.slot, _shown.variant, _shown.ctx));
            }
            catch (System.InvalidOperationException e)
            {
                _error = e.Message;
            }
        }
    }
}
