using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // render hiệu ứng pixelfx bằng node rồi xuất Animation hoặc prefab ParticleSystem; dùng chung cho cửa sổ PixelFX và MCP tool
    public static class PixelFxExporter
    {
        public const float Ppu = 32f;

        // tạo material cho prefab particle (path, texture, additive); null thì dùng URP Particles/Unlit
        public static Func<string, Texture, bool, Material> MaterialFactory;

        // danh sách id hiệu ứng dạng category/name, lọc theo chuỗi
        public static List<string> List(string query = "")
        {
            var root = Path.Combine(PixelFxSetup.RepoPath, "src", "fx");
            if (!Directory.Exists(root)) return new List<string>();
            return Directory.GetFiles(root, "*.js", SearchOption.AllDirectories)
                .Select(f => f.Substring(root.Length + 1).Replace('\\', '/').Replace(".js", ""))
                .Where(id => id.Contains('/') && !Path.GetFileName(id).StartsWith("_") && id.IndexOf(query ?? "", StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(s => s).ToList();
        }

        public static string RecordPath(string id) => Path.Combine(PixelFxSetup.RepoPath, "records", id);

        // tham số node cho tools/render.mjs
        public static string RenderArgs(string id, string palette)
        {
            var args = $"tools/render.mjs {id} --sheet";
            var colors = (palette ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (colors.Length > 0) args += " --opts \"{\\\"palette\\\":[" + string.Join(",", colors.Select(c => "\\\"" + c + "\\\"")) + "]}\"";
            return args;
        }

        // xuất sprite đã cắt và AnimationClip cho SpriteRenderer, trả đường dẫn clip
        public static string ExportAnimation(string id, string palette, string output, bool rendered)
        {
            var (folder, sprites, sheet) = Prepare(id, palette, output, rendered);
            var clip = CreateClip(folder + "/" + Path.GetFileName(id) + ".anim", sprites, sheet.meta.pixelfx);
            return AssetDatabase.GetAssetPath(clip);
        }

        // xuất prefab ParticleSystem phát 1 hạt chạy hết các sprite bằng Texture Sheet Animation, trả đường dẫn prefab
        public static string ExportParticle(string id, string palette, string output, bool rendered, bool additive)
        {
            var (folder, sprites, sheet) = Prepare(id, palette, output, rendered);
            var name = Path.GetFileName(id);
            var fx = sheet.meta.pixelfx;
            var matPath = folder + "/" + name + "_Particle.mat";
            var material = MaterialFactory != null ? MaterialFactory(matPath, sprites[0].texture, additive) : CreateParticleMaterial(matPath, sprites[0].texture, additive);
            var life = (float)sprites.Length / fx.fps;

            var go = new GameObject(name);
            try
            {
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
                PrefabUtility.SaveAsPrefabAsset(go, path);
                return path;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // tóm tắt sheet đã render: số frame, fps, lặp, kích thước frame
        public static string Describe(string id)
        {
            var json = Path.Combine(RecordPath(id), Path.GetFileName(id) + ".json");
            if (!File.Exists(json)) return id;
            var fx = JsonUtility.FromJson<Sheet>(File.ReadAllText(json)).meta.pixelfx;
            return $"{id}: {fx.fps} fps, {(fx.loop ? "loop" : "once")}, frame {fx.frameSize[0]}x{fx.frameSize[1]}px";
        }

        // material URP Particles/Unlit mặc định khi không có MaterialFactory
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

        // render sprite sheet (bỏ qua nếu preview vừa render đúng bản này), chép PNG vào Assets và cắt sprite theo frame
        private static (string folder, Sprite[] sprites, Sheet sheet) Prepare(string id, string palette, string output, bool rendered)
        {
            if (!PixelFxSetup.IsInstalled) throw new InvalidOperationException("chưa cài pixelfx: VTC > Add Package > PixelFX");
            if (string.IsNullOrEmpty(output) || !output.StartsWith("Assets")) throw new ArgumentException($"thư mục xuất phải nằm trong Assets, nhận '{output}'");
            var name = Path.GetFileName(id);
            var record = RecordPath(id);
            if (!rendered)
            {
                EditorUtility.DisplayProgressBar("PixelFX", "Đang render " + id, 0.5f);
                var (exit, log) = VtcProcess.Run("node", RenderArgs(id, palette), PixelFxSetup.RepoPath);
                EditorUtility.ClearProgressBar();
                if (exit != 0 || !File.Exists(Path.Combine(record, name + ".json"))) throw new InvalidOperationException($"render {id} lỗi:\n{log}");
            }

            var folder = output.TrimEnd('/') + "/" + Path.GetDirectoryName(id).Replace('\\', '/');
            Directory.CreateDirectory(folder);
            var png = folder + "/" + name + ".png";
            File.Copy(Path.Combine(record, name + ".png"), png, true);
            var sheet = JsonUtility.FromJson<Sheet>(File.ReadAllText(Path.Combine(record, name + ".json")));
            AssetDatabase.ImportAsset(png);
            var sprites = Slice(png, name, sheet);
            if (sprites.Length == 0) throw new InvalidOperationException($"không cắt được sprite từ {png}");
            return (folder, sprites, sheet);
        }

        // cắt sprite theo frame của sheet, import kiểu pixel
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

        // tạo AnimationClip đổi sprite theo fps của hiệu ứng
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

        [Serializable] public class Sheet { public Frame[] frames; public Meta meta; }
        [Serializable] public class Frame { public RectInt frame; }
        [Serializable] public class RectInt { public int x, y, w, h; }
        [Serializable] public class Meta { public Size size; public PixelFxMeta pixelfx; }
        [Serializable] public class Size { public int w, h; }
        [Serializable] public class PixelFxMeta { public string name; public int fps; public bool loop; public int[] frameSize; public int[] pivot; }
    }
}
