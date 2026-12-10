using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    public class PixelFxWindow : EditorWindow
    {
        private const string FolderKey = "VTC.PixelFX.Output";
        private const float Ppu = 32f;

        private static readonly string[] Backgrounds = { "Tối", "Sáng", "Ô cờ" };

        private List<string> _effects = new();
        private string _search = "";
        private string _selected;
        private string _palette = "";
        private string _output;
        private Vector2 _scroll;

        private System.Threading.Tasks.Task<(int exit, string log)> _render;
        private string _renderingKey;
        private string _previewKey;
        private Texture2D _previewTex;
        private PixelFxExporter.Sheet _previewSheet;
        private double _previewStart;
        private int _background;
        private float _zoom = 3f;
        private Texture2D _checker;
        private bool _additive;

        [MenuItem("VTC/PixelFX/Export Effect", priority = 85)]
        private static void Open()
        {
            var window = GetWindow<PixelFxWindow>("PixelFX");
            window.minSize = new Vector2(620, 420);
        }

        [MenuItem("VTC/PixelFX/Update pixelfx", priority = 86)]
        private static void UpdateRepo() => PixelFxSetup.Update();

        [MenuItem("VTC/PixelFX/Open Gallery (web)", priority = 87)]
        private static void Gallery() => Application.OpenURL("https://patch-gg.github.io/pixelfx/");

        private void OnEnable()
        {
            _output = EditorPrefs.GetString(FolderKey, "Assets/PixelFX");
            _effects = PixelFxExporter.List();
        }

        private void OnDisable()
        {
            if (_previewTex) DestroyImmediate(_previewTex);
            if (_checker) DestroyImmediate(_checker);
        }

        private void Update()
        {
            if (_render != null && _render.IsCompleted) OnRenderDone();
            if (_previewTex) Repaint();
        }

        private void OnGUI()
        {
            if (_effects.Count == 0)
            {
                EditorGUILayout.HelpBox("Chưa có pixelfx. Cài bằng VTC > Add Package > PixelFX (2D pixel art).", MessageType.Warning);
                return;
            }
            EditorGUILayout.BeginHorizontal();
            DrawList();
            EditorGUILayout.BeginVertical();
            DrawPreview();
            DrawExport();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawList()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(230));
            _search = EditorGUILayout.TextField(_search, EditorStyles.toolbarSearchField);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var id in _effects.Where(e => e.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0))
                if (GUILayout.Toggle(_selected == id, id, "Button") && _selected != id)
                {
                    _selected = id;
                    StartRender();
                }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        // Phát sprite sheet đã render theo đúng fps, khung giữ tỉ lệ pixel và nền chọn được
        private void DrawPreview()
        {
            EditorGUILayout.BeginHorizontal();
            _background = GUILayout.Toolbar(_background, Backgrounds, GUILayout.Width(180));
            GUILayout.Label("Zoom", GUILayout.Width(36));
            _zoom = Mathf.Round(GUILayout.HorizontalSlider(_zoom, 1f, 8f, GUILayout.Width(100)));
            GUILayout.Label(_zoom + "x", GUILayout.Width(24));
            if (GUILayout.Button("Phát lại", GUILayout.Width(70))) _previewStart = EditorApplication.timeSinceStartup;
            EditorGUILayout.EndHorizontal();

            var area = GUILayoutUtility.GetRect(10, 10, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            DrawBackground(area);
            if (_render != null)
            {
                GUI.Label(area, "Đang render " + _renderingKey.Split('|')[0] + " ...", CenteredLabel());
                return;
            }
            if (!_previewTex || _previewSheet == null)
            {
                GUI.Label(area, string.IsNullOrEmpty(_selected) ? "Chọn một hiệu ứng ở danh sách bên trái" : "Không có preview", CenteredLabel());
                return;
            }

            var fx = _previewSheet.meta.pixelfx;
            var count = _previewSheet.frames.Length;
            var elapsed = (EditorApplication.timeSinceStartup - _previewStart) * fx.fps;
            var index = fx.loop ? (int)elapsed % count : Mathf.Min((int)(elapsed % (count + fx.fps * 0.6f)), count - 1);
            var f = _previewSheet.frames[index].frame;
            float texW = _previewSheet.meta.size.w, texH = _previewSheet.meta.size.h;
            var scale = Mathf.Min(_zoom, Mathf.Floor(Mathf.Min(area.width / f.w, area.height / f.h)));
            var size = new Vector2(f.w, f.h) * Mathf.Max(1f, scale);
            var rect = new Rect(area.center - size * 0.5f, size);
            GUI.DrawTextureWithTexCoords(rect, _previewTex, new Rect(f.x / texW, 1f - (f.y + f.h) / texH, f.w / texW, f.h / texH));
            GUI.Label(new Rect(area.x + 6, area.yMax - 20, area.width, 18),
                $"{fx.name}   frame {index + 1}/{count}   {fx.fps} fps   {(fx.loop ? "lặp" : "1 lần")}   {f.w}x{f.h}px", EditorStyles.whiteMiniLabel);
        }

        private void DrawExport()
        {
            EditorGUI.BeginChangeCheck();
            _palette = EditorGUILayout.DelayedTextField(new GUIContent("Palette (tuỳ chọn)", "Dải màu tối đến sáng, cách nhau dấu phẩy: #102,#43a,#8cf,#fff. Enter để xem lại"), _palette);
            if (EditorGUI.EndChangeCheck() && !string.IsNullOrEmpty(_selected)) StartRender();
            EditorGUI.BeginChangeCheck();
            _output = EditorGUILayout.TextField("Lưu vào", _output);
            if (EditorGUI.EndChangeCheck()) EditorPrefs.SetString(FolderKey, _output);

            _additive = EditorGUILayout.Popup(new GUIContent("Blend (Particle)", "Additive cho hiệu ứng phát sáng: lửa, sét, phép"), _additive ? 1 : 0, new[] { "Alpha", "Additive" }) == 1;

            GUI.enabled = !string.IsNullOrEmpty(_selected) && _output.StartsWith("Assets") && _render == null;
            var rendered = _previewKey == Key(_selected, _palette);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("Export Animation", "Sprite đã cắt + AnimationClip cho SpriteRenderer"), GUILayout.Height(28)))
                Export(() => PixelFxExporter.ExportAnimation(_selected, _palette, _output, rendered), "Animation");
            if (GUILayout.Button(new GUIContent("Export ParticleSystem", "Prefab ParticleSystem chạy sprite bằng Texture Sheet Animation, kèm material"), GUILayout.Height(28)))
                Export(() => PixelFxExporter.ExportParticle(_selected, _palette, _output, rendered, _additive), _additive ? "ParticleSystem (Additive)" : "ParticleSystem (Alpha)");
            EditorGUILayout.EndHorizontal();
            GUI.enabled = true;
        }

        private void DrawBackground(Rect area)
        {
            if (_background == 2)
            {
                if (!_checker) _checker = Checker();
                GUI.DrawTextureWithTexCoords(area, _checker, new Rect(0, 0, area.width / 16f, area.height / 16f));
            }
            else EditorGUI.DrawRect(area, _background == 0 ? new Color(0.09f, 0.09f, 0.11f) : new Color(0.85f, 0.85f, 0.85f));
        }

        // Render hiệu ứng đang chọn ở luồng nền để danh sách không bị khựng
        private void StartRender()
        {
            var key = Key(_selected, _palette);
            if (key == _previewKey || key == _renderingKey) return;
            _renderingKey = key;
            var args = PixelFxExporter.RenderArgs(_selected, _palette);
            _render = System.Threading.Tasks.Task.Run(() => VtcProcess.Run("node", args, PixelFxSetup.RepoPath));
        }

        private void OnRenderDone()
        {
            var (exit, log) = _render.Result;
            var key = _renderingKey;
            _render = null;
            _renderingKey = null;
            if (key != Key(_selected, _palette))
            {
                StartRender();
                return;
            }
            var id = key.Split('|')[0];
            var record = PixelFxExporter.RecordPath(id);
            var name = Path.GetFileName(id);
            if (exit != 0 || !File.Exists(Path.Combine(record, name + ".json")))
            {
                Debug.LogError($"[PixelFX] Render {id} lỗi:\n{log}");
                _previewKey = null;
                return;
            }
            if (!_previewTex) _previewTex = new Texture2D(2, 2) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            _previewTex.LoadImage(File.ReadAllBytes(Path.Combine(record, name + ".png")));
            _previewTex.filterMode = FilterMode.Point;
            _previewSheet = JsonUtility.FromJson<PixelFxExporter.Sheet>(File.ReadAllText(Path.Combine(record, name + ".json")));
            _previewKey = key;
            _previewStart = EditorApplication.timeSinceStartup;
        }

        private static string Key(string id, string palette) => id + "|" + palette;

        private static GUIStyle CenteredLabel() => new(EditorStyles.whiteLabel) { alignment = TextAnchor.MiddleCenter };

        private static Texture2D Checker()
        {
            var tex = new Texture2D(2, 2) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
            Color a = new(0.35f, 0.35f, 0.35f), b = new(0.5f, 0.5f, 0.5f);
            tex.SetPixels(new[] { a, b, b, a });
            tex.Apply();
            return tex;
        }

        // chạy một lệnh export, ping kết quả hoặc log lỗi
        private static void Export(Func<string> export, string kind)
        {
            try
            {
                var path = export();
                EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path));
                Debug.Log($"[PixelFX] Đã xuất {kind} -> {path}");
            }
            catch (Exception e)
            {
                EditorUtility.ClearProgressBar();
                Debug.LogError("[PixelFX] " + e.Message);
            }
        }
    }
}
