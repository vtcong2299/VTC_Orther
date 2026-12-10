using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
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
        private Sheet _previewSheet;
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
            var root = Path.Combine(PixelFxSetup.RepoPath, "src", "fx");
            _effects = !Directory.Exists(root) ? new List<string>() : Directory.GetFiles(root, "*.js", SearchOption.AllDirectories)
                .Select(f => f.Substring(root.Length + 1).Replace('\\', '/').Replace(".js", ""))
                .Where(id => id.Contains('/') && !Path.GetFileName(id).StartsWith("_")).OrderBy(s => s).ToList();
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
                ExportAnimation(_selected, _palette, _output, rendered);
            if (GUILayout.Button(new GUIContent("Export ParticleSystem", "Prefab ParticleSystem chạy sprite bằng Texture Sheet Animation, kèm material"), GUILayout.Height(28)))
                ExportParticle(_selected, _palette, _output, rendered, _additive);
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
            var args = RenderArgs(_selected, _palette);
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
            var record = RecordPath(id);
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
            _previewSheet = JsonUtility.FromJson<Sheet>(File.ReadAllText(Path.Combine(record, name + ".json")));
            _previewKey = key;
            _previewStart = EditorApplication.timeSinceStartup;
        }

        private static string Key(string id, string palette) => id + "|" + palette;

        private static string RecordPath(string id) => Path.Combine(PixelFxSetup.RepoPath, "records", id);

        private static string RenderArgs(string id, string palette)
        {
            var args = $"tools/render.mjs {id} --sheet";
            var colors = palette.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (colors.Length > 0) args += " --opts \"{\\\"palette\\\":[" + string.Join(",", colors.Select(c => "\\\"" + c + "\\\"")) + "]}\"";
            return args;
        }

        private static GUIStyle CenteredLabel() => new(EditorStyles.whiteLabel) { alignment = TextAnchor.MiddleCenter };

        private static Texture2D Checker()
        {
            var tex = new Texture2D(2, 2) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
            Color a = new(0.35f, 0.35f, 0.35f), b = new(0.5f, 0.5f, 0.5f);
            tex.SetPixels(new[] { a, b, b, a });
            tex.Apply();
            return tex;
        }

        // Xuất sprite đã cắt và AnimationClip cho SpriteRenderer
        private static void ExportAnimation(string id, string palette, string output, bool rendered)
        {
            if (!Prepare(id, palette, output, rendered, out var folder, out var sprites, out var sheet)) return;
            var clip = CreateClip(folder + "/" + Path.GetFileName(id) + ".anim", sprites, sheet.meta.pixelfx);
            EditorGUIUtility.PingObject(clip);
            Debug.Log($"[PixelFX] Đã xuất Animation {id}: {sprites.Length} frame, {sheet.meta.pixelfx.fps} fps -> {AssetDatabase.GetAssetPath(clip)}");
        }

        // Xuất prefab ParticleSystem phát 1 hạt chạy hết các sprite bằng Texture Sheet Animation, kèm material URP Particles
        private static void ExportParticle(string id, string palette, string output, bool rendered, bool additive)
        {
            if (!Prepare(id, palette, output, rendered, out var folder, out var sprites, out var sheet)) return;
            var name = Path.GetFileName(id);
            var fx = sheet.meta.pixelfx;
            var material = CreateParticleMaterial(folder + "/" + name + "_Particle.mat", sprites[0].texture, additive);
            var life = (float)sprites.Length / fx.fps;

            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = life;
            main.loop = fx.loop;
            main.startLifetime = life;
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startSizeX = fx.frameSize[0] / Ppu;
            main.startSizeY = fx.frameSize[1] / Ppu;
            main.startSizeZ = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 2;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var shape = ps.shape;
            shape.enabled = false;
            var sheetAnim = ps.textureSheetAnimation;
            sheetAnim.enabled = true;
            sheetAnim.mode = ParticleSystemAnimationMode.Sprites;
            foreach (var sprite in sprites) sheetAnim.AddSprite(sprite);
            sheetAnim.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            sheetAnim.cycleCount = 1;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.pivot = new Vector3(0.5f - (float)fx.pivot[0] / fx.frameSize[0], (float)fx.pivot[1] / fx.frameSize[1] - 0.5f, 0f);

            var path = folder + "/" + name + "_Particle.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            DestroyImmediate(go);
            EditorGUIUtility.PingObject(prefab);
            Debug.Log($"[PixelFX] Đã xuất ParticleSystem {id}: {sprites.Length} frame, {life:0.##}s, {(additive ? "Additive" : "Alpha")} -> {path}");
        }

        private static Material CreateParticleMaterial(string path, Texture texture, bool additive)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var urp = shader != null;
            if (!urp) shader = Shader.Find(additive ? "Legacy Shaders/Particles/Additive" : "Legacy Shaders/Particles/Alpha Blended");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.mainTexture = texture;
            if (urp)
            {
                material.SetTexture("_BaseMap", texture);
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", additive ? 2f : 0f);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
                material.SetFloat("_ZWrite", 0f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }

        // Render sprite sheet (bỏ qua nếu preview vừa render đúng bản này), chép PNG vào Assets và cắt sprite theo frame
        private static bool Prepare(string id, string palette, string output, bool rendered, out string folder, out Sprite[] sprites, out Sheet sheet)
        {
            var name = Path.GetFileName(id);
            var record = RecordPath(id);
            folder = null;
            sprites = null;
            sheet = null;
            if (!rendered)
            {
                EditorUtility.DisplayProgressBar("PixelFX", "Đang render " + id, 0.5f);
                var (exit, log) = VtcProcess.Run("node", RenderArgs(id, palette), PixelFxSetup.RepoPath);
                EditorUtility.ClearProgressBar();
                if (exit != 0 || !File.Exists(Path.Combine(record, name + ".json")))
                {
                    Debug.LogError($"[PixelFX] Render {id} lỗi:\n{log}");
                    return false;
                }
            }

            folder = output.TrimEnd('/') + "/" + Path.GetDirectoryName(id).Replace('\\', '/');
            Directory.CreateDirectory(folder);
            var png = folder + "/" + name + ".png";
            File.Copy(Path.Combine(record, name + ".png"), png, true);
            sheet = JsonUtility.FromJson<Sheet>(File.ReadAllText(Path.Combine(record, name + ".json")));
            AssetDatabase.ImportAsset(png);
            sprites = Slice(png, name, sheet);
            return sprites.Length > 0;
        }

        private static Sprite[] Slice(string png, string name, Sheet sheet)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(png);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.spritePixelsPerUnit = Ppu;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var fx = sheet.meta.pixelfx;
            var pivot = new Vector2((float)fx.pivot[0] / fx.frameSize[0], 1f - (float)fx.pivot[1] / fx.frameSize[1]);
            var rects = sheet.frames.Select((f, i) => new SpriteRect
            {
                name = $"{name}_{i}",
                spriteID = GUID.Generate(),
                rect = new Rect(f.frame.x, sheet.meta.size.h - f.frame.y - f.frame.h, f.frame.w, f.frame.h),
                alignment = SpriteAlignment.Custom,
                pivot = pivot
            }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();

            var order = rects.Select(r => r.name).ToList();
            return AssetDatabase.LoadAllAssetsAtPath(png).OfType<Sprite>().OrderBy(s => order.IndexOf(s.name)).ToArray();
        }

        private static AnimationClip CreateClip(string path, Sprite[] sprites, PixelFxMeta fx)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (!clip)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.frameRate = fx.fps;
            var keys = sprites.Select((s, i) => new ObjectReferenceKeyframe { time = (float)i / fx.fps, value = s }).ToArray();
            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = fx.loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssets();
            return clip;
        }

        [Serializable] private class Sheet { public Frame[] frames; public Meta meta; }
        [Serializable] private class Frame { public RectInt frame; }
        [Serializable] private class RectInt { public int x, y, w, h; }
        [Serializable] private class Meta { public Size size; public PixelFxMeta pixelfx; }
        [Serializable] private class Size { public int w, h; }
        [Serializable] private class PixelFxMeta { public string name; public int fps; public bool loop; public int[] frameSize; public int[] pivot; }
    }
}
