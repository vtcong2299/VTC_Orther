using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Experimental;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.U2D;

namespace Vtcong.Orther.Editor
{
    // Một asset sẽ vào build: size ước lượng và gợi ý giảm size
    internal class SizeItem
    {
        public string Path, Category, Hint;
        public long Size;
    }

    // Kết quả ước lượng: tổng asset, và tổng cả bản build khi có báo cáo của lần build trước
    internal class SizeEstimate
    {
        public BuildTarget Target;
        public List<SizeItem> Items = new List<SizeItem>();
        public long Assets, LastBuild, Delta;
        public string LastBuildName;

        public bool HasLastBuild => LastBuild > 0;
        public long Total => HasLastBuild ? Math.Max(0, LastBuild + Delta) : Assets;
    }

    // Ước lượng size trước khi build: gom asset được scene, Resources, StreamingAssets dùng tới rồi cộng size sau import
    internal static class BuildSize
    {
        private const string Texture = "Texture", Audio = "Audio", Model = "Model", Animation = "Animation", Font = "Font",
            SceneCategory = "Scene, prefab", Streaming = "StreamingAssets", Native = "Thư viện native", Video = "Video", Other = "Khác";
        private const long HintMinSize = 200 * 1024;
        // file scene, .anim là YAML, dữ liệu nhị phân trong build nhỏ hơn nhiều lần
        private const int SceneYamlRatio = 4;

        private static readonly HashSet<string> SkippedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".cs", ".dll", ".asmdef", ".asmref", ".shader", ".shadergraph", ".shadersubgraph", ".compute", ".hlsl", ".cginc", ".shadervariants", ".rendertexture", ".spriteatlas", ".spriteatlasv2" };
        private static readonly HashSet<string> NativeExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".aar", ".jar", ".so", ".a", ".dll" };

        private static readonly MethodInfo TextureSize = typeof(AssetDatabase).Assembly.GetType("UnityEditor.TextureUtil")
            ?.GetMethod("GetStorageMemorySizeLong", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(Texture) }, null);
        private static readonly PropertyInfo AudioSize = typeof(AudioImporter).GetProperty("compSize", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly MethodInfo AtlasPages = typeof(SpriteAtlasExtensions).GetMethod("GetPreviewTextures", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        private static string LimitKey => "vtcong.buildcheck.sizelimit." + Application.dataPath;

        // Ngưỡng cảnh báo tính bằng MB (lưu theo project)
        public static int LimitMb
        {
            get => EditorPrefs.GetInt(LimitKey, 150);
            set => EditorPrefs.SetInt(LimitKey, Mathf.Max(1, value));
        }

        // Ước lượng cho platform đang active, trả null nếu người dùng bấm huỷ
        public static SizeEstimate Run()
        {
            var estimate = new SizeEstimate { Target = EditorUserBuildSettings.activeBuildTarget };
            var used = new HashSet<string>(AssetDatabase.GetDependencies(SceneRoots(), true));
            var all = new HashSet<string>(used);
            all.UnionWith(AssetDatabase.GetDependencies(ResourcesAssets(), true));
            all.RemoveWhere(p => !IsPacked(p));

            try
            {
                AddAtlases(estimate.Items, all);
                var paths = all.ToArray();
                for (int i = 0; i < paths.Length; i++)
                {
                    if (i % 20 == 0 && EditorUtility.DisplayCancelableProgressBar("Ước lượng size", paths[i], (float)i / paths.Length)) return null;
                    // tránh giữ hàng nghìn texture trong RAM
                    if (i % 300 == 299) EditorUtility.UnloadUnusedAssetsImmediate();
                    var item = Measure(paths[i], estimate.Target);
                    if (item == null) continue;
                    if (!used.Contains(item.Path)) item.Hint = Join(item.Hint, "Vào build chỉ vì Resources: nếu code không Resources.Load tới thì chuyển ra ngoài hoặc xoá");
                    estimate.Items.Add(item);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.UnloadUnusedAssetsImmediate();
            }

            AddStreamingAssets(estimate.Items);
            AddNativePlugins(estimate.Items, estimate.Target);
            estimate.Items.Sort((a, b) => b.Size.CompareTo(a.Size));
            estimate.Assets = estimate.Items.Sum(i => i.Size);
            CompareLastBuild(estimate);
            return estimate;
        }

        // Đổi kết quả thành một dòng của Build Check, cảnh báo khi vượt ngưỡng
        public static CheckResult ToResult(SizeEstimate e)
        {
            var title = $"Size ước lượng {Format(e.Total)} (ngưỡng {LimitMb} MB)";
            if (e.Total <= LimitMb * 1024L * 1024L) return new CheckResult(CheckLevel.Ok, title);
            return new CheckResult(CheckLevel.Warning, "Vượt ngưỡng: " + title, "Nặng nhất:\n" + string.Join("\n", e.Items.Take(5).Select(i => $"{Format(i.Size)}  {i.Path}")));
        }

        // Đổi byte ra KB/MB dễ đọc
        public static string Format(long bytes)
            => Math.Abs(bytes) >= 1024 * 1024 ? $"{bytes / 1048576f:0.0} MB" : $"{bytes / 1024f:0} KB";

        #region Gom asset

        // Scene đang bật, preloaded asset và render pipeline: những gốc luôn vào build
        private static string[] SceneRoots()
        {
            var roots = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToList();
            roots.AddRange(PlayerSettings.GetPreloadedAssets().Where(a => a).Select(AssetDatabase.GetAssetPath));
            if (GraphicsSettings.defaultRenderPipeline) roots.Add(AssetDatabase.GetAssetPath(GraphicsSettings.defaultRenderPipeline));
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                var pipeline = QualitySettings.GetRenderPipelineAssetAt(i);
                if (pipeline) roots.Add(AssetDatabase.GetAssetPath(pipeline));
            }
            return roots.Where(p => !string.IsNullOrEmpty(p)).Distinct().ToArray();
        }

        // Mọi asset trong các thư mục Resources, luôn vào build dù có dùng hay không
        private static string[] ResourcesAssets()
            => AssetDatabase.GetAllAssetPaths().Where(p => p.Contains("/Resources/") && IsPacked(p) && !AssetDatabase.IsValidFolder(p)).ToArray();

        // Asset có vào build và đo được, loại code, shader và thư mục Editor
        private static bool IsPacked(string path)
            => (path.StartsWith("Assets/") || path.StartsWith("Packages/")) && !path.Contains("/Editor/") && !path.StartsWith("Assets/StreamingAssets/")
               && !SkippedExtensions.Contains(Path.GetExtension(path));

        // Sprite nằm trong atlas: build chứa trang atlas thay cho từng texture gốc
        private static void AddAtlases(List<SizeItem> items, HashSet<string> all)
        {
            if (AtlasPages == null || EditorSettings.spritePackerMode == SpritePackerMode.Disabled) return;
            foreach (var guid in AssetDatabase.FindAssets("t:SpriteAtlas"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path);
                if (!atlas || !(AtlasPages.Invoke(null, new object[] { atlas }) is Texture2D[] pages)) continue;
                // chưa pack thì chưa có trang, giữ nguyên cách tính theo texture gốc
                var size = pages.Where(t => t).Sum(t => StorageSize(t));
                if (size == 0) continue;

                var sources = AtlasSprites(atlas).Where(all.Contains).ToList();
                if (sources.Count == 0) continue;
                all.ExceptWith(sources);
                bool raw = pages.Any(t => t && !GraphicsFormatUtility.IsCompressedFormat(t.graphicsFormat));
                items.Add(new SizeItem { Path = path, Category = Texture, Size = size, Hint = raw && size >= HintMinSize ? "Atlas không nén: chọn định dạng nén (ASTC) trong Sprite Atlas" : null });
            }
        }

        // Đường dẫn texture của các sprite được khai báo trong atlas (kể cả khai báo cả thư mục)
        private static HashSet<string> AtlasSprites(SpriteAtlas atlas)
        {
            var paths = new HashSet<string>();
            var source = atlas.isVariant && atlas.GetMasterAtlas() ? atlas.GetMasterAtlas() : atlas;
            foreach (var packable in source.GetPackables())
            {
                if (!packable) continue;
                var path = AssetDatabase.GetAssetPath(packable);
                if (AssetDatabase.IsValidFolder(path)) paths.UnionWith(AssetDatabase.FindAssets("t:Sprite", new[] { path }).Select(AssetDatabase.GUIDToAssetPath));
                else paths.Add(path);
            }
            return paths;
        }

        // File trong Assets/StreamingAssets được chép nguyên vào build
        private static void AddStreamingAssets(List<SizeItem> items)
        {
            const string root = "Assets/StreamingAssets";
            if (!Directory.Exists(root)) return;
            foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                if (!file.EndsWith(".meta")) items.Add(new SizeItem { Path = file.Replace('\\', '/'), Category = Streaming, Size = new FileInfo(file).Length });
        }

        // Plugin native bật cho platform; dll managed bỏ qua vì được strip và biên dịch lại
        private static void AddNativePlugins(List<SizeItem> items, BuildTarget target)
        {
            foreach (var p in PluginImporter.GetAllImporters())
            {
                if (!p.isNativePlugin || !NativeExtensions.Contains(Path.GetExtension(p.assetPath))) continue;
                bool on = p.GetCompatibleWithAnyPlatform() ? !p.GetExcludeFromAnyPlatform(target) : p.GetCompatibleWithPlatform(target);
                var file = Path.GetFullPath(p.assetPath);
                if (on && File.Exists(file)) items.Add(new SizeItem { Path = p.assetPath, Category = Native, Size = new FileInfo(file).Length });
            }
        }

        #endregion

        #region Đo từng asset

        // Đo size một asset theo loại, null nếu asset không vào build
        private static SizeItem Measure(string path, BuildTarget target)
        {
            var type = AssetDatabase.GetMainAssetTypeAtPath(path);
            // LightingDataAsset chỉ Editor dùng, lightmap của nó đã được tính riêng
            if (type == null || type == typeof(LightingDataAsset) || type == typeof(DefaultAsset)) return null;

            var item = new SizeItem { Path = path };
            var importer = AssetImporter.GetAtPath(path);
            if (typeof(Texture).IsAssignableFrom(type))
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture>(path);
                if (!texture) return null;
                item.Category = Texture;
                item.Size = StorageSize(texture);
                if (item.Size >= HintMinSize) item.Hint = TextureHint(texture, importer as TextureImporter);
            }
            else if (importer is AudioImporter audio)
            {
                item.Category = Audio;
                item.Size = AudioSize != null ? Convert.ToInt64(AudioSize.GetValue(audio)) : ArtifactSize(path);
                if (item.Size >= HintMinSize) item.Hint = AudioHint(audio, target);
            }
            else if (type == typeof(SceneAsset))
            {
                item.Category = SceneCategory;
                item.Size = new FileInfo(Path.GetFullPath(path)).Length / SceneYamlRatio;
            }
            else
            {
                item.Size = ArtifactSize(path);
                // .asset/.anim: Library chỉ lưu vài KB thông tin, không có dữ liệu thật
                if (item.Size < 4096) item.Size = Math.Max(item.Size, NativeAssetSize(path));
                item.Category = importer is ModelImporter || type == typeof(Mesh) ? Model
                    : type == typeof(AnimationClip) ? Animation
                    : type == typeof(Font) || type.Name == "TMP_FontAsset" ? Font
                    : type == typeof(GameObject) ? SceneCategory
                    : type.Name == "VideoClip" ? Video : Other;
                if (importer is ModelImporter model && item.Size >= HintMinSize) item.Hint = ModelHint(model);
                if (item.Category == Font && item.Size >= 3 * 1024 * 1024) item.Hint = "Font nặng: chỉ giữ ký tự cần dùng, hoặc giảm Atlas Resolution của TMP";
            }
            return item;
        }

        // Size texture trên platform đang active
        private static long StorageSize(Texture texture)
            => TextureSize != null ? (long)TextureSize.Invoke(null, new object[] { texture }) : UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(texture) / 2;

        // Đo mesh, texture bên trong file .asset, không có (vd .anim) thì ước theo size file YAML
        private static long NativeAssetSize(string path)
        {
            long yaml = new FileInfo(Path.GetFullPath(path)).Length / SceneYamlRatio;
            if (yaml < 4096) return yaml;
            long size = 0;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Texture texture) size += StorageSize(texture);
                else if (asset is Mesh mesh) size += MeshSize(mesh);
            }
            return size > 0 ? size : yaml;
        }

        // Size vertex buffer cộng index buffer của mesh
        private static long MeshSize(Mesh mesh)
        {
            long size = 0;
            for (int i = 0; i < mesh.vertexBufferCount; i++) size += (long)mesh.vertexCount * mesh.GetVertexBufferStride(i);
            for (int i = 0; i < mesh.subMeshCount; i++) size += (long)mesh.GetIndexCount(i) * (mesh.indexFormat == IndexFormat.UInt16 ? 2 : 4);
            return size;
        }

        // Size kết quả import trong Library, gần với dữ liệu nhị phân được đóng vào build
        private static long ArtifactSize(string path)
        {
            var id = AssetDatabaseExperimental.LookupArtifact(new ArtifactKey(new GUID(AssetDatabase.AssetPathToGUID(path))));
            if (!id.isValid || !AssetDatabaseExperimental.GetArtifactPaths(id, out var files)) return new FileInfo(Path.GetFullPath(path)).Length;
            return files.Where(File.Exists).Sum(f => new FileInfo(f).Length);
        }

        // Gợi ý cho texture: định dạng không nén, quá lớn, mipmap thừa
        private static string TextureHint(Texture texture, TextureImporter importer)
        {
            string hint = null;
            if (!GraphicsFormatUtility.IsCompressedFormat(texture.graphicsFormat))
                hint = $"Không nén ({texture.graphicsFormat}, {texture.width}x{texture.height}): chọn ASTC, hoặc cho cạnh chia hết cho 4 nếu dùng ETC2/DXT";
            if (Mathf.Max(texture.width, texture.height) >= 2048) hint = Join(hint, $"{texture.width}x{texture.height}: hiển thị nhỏ thì giảm Max Size (giảm một nửa cạnh còn khoảng 1/4 size)");
            if (importer && importer.textureType == TextureImporterType.Sprite && importer.mipmapEnabled) hint = Join(hint, "Sprite bật Mipmap: tắt nếu là UI, bớt khoảng 25%");
            return hint;
        }

        // Gợi ý cho audio: định dạng, chất lượng và số kênh
        private static string AudioHint(AudioImporter importer, BuildTarget target)
        {
            var platform = BuildPipeline.GetBuildTargetGroup(target).ToString();
            var settings = importer.ContainsSampleSettingsOverride(platform) ? importer.GetOverrideSampleSettings(platform) : importer.defaultSampleSettings;
            string hint = null;
            if (settings.compressionFormat == AudioCompressionFormat.PCM || settings.compressionFormat == AudioCompressionFormat.ADPCM)
                hint = $"Đang dùng {settings.compressionFormat}: đổi sang Vorbis";
            else if (settings.quality > 0.7f) hint = $"Quality {settings.quality * 100:0}: thử 50-70";
            return importer.forceToMono ? hint : Join(hint, "Bật Force To Mono nếu không cần stereo");
        }

        // Gợi ý cho model: nén mesh, Read/Write
        private static string ModelHint(ModelImporter importer)
        {
            var hint = importer.meshCompression == ModelImporterMeshCompression.Off ? "Mesh Compression đang Off: thử Low/Medium" : null;
            return importer.isReadable ? Join(hint, "Read/Write đang bật: tốn thêm RAM, tắt nếu code không đọc mesh") : hint;
        }

        // Nối 2 gợi ý, mỗi gợi ý một dòng
        private static string Join(string a, string b) => string.IsNullOrEmpty(a) ? b : a + "\n" + b;

        #endregion

        #region So với lần build trước

        // Lấy size thật của lần build trước (đã gồm code, engine, shader) rồi cộng trừ phần asset đã đổi từ đó
        private static void CompareLastBuild(SizeEstimate e)
        {
            var report = BuildCheck.LoadLastReport();
            if (report == null || report.summary.platform != e.Target || report.summary.result != BuildResult.Succeeded) return;
            // build AssetBundle cũng ghi đè báo cáo này, chỉ nhận báo cáo của bản build game
            if (!report.packedAssets.Any(p => p.shortPath.StartsWith("sharedassets") || p.shortPath.StartsWith("globalgamemanagers"))) return;

            var packed = new Dictionary<string, long>();
            foreach (var content in report.packedAssets.SelectMany(p => p.contents))
            {
                if (string.IsNullOrEmpty(content.sourceAssetPath)) continue;
                packed.TryGetValue(content.sourceAssetPath, out var size);
                packed[content.sourceAssetPath] = size + (long)content.packedSize;
            }

            var output = report.summary.outputPath;
            bool isPackage = output.EndsWith(".apk") || output.EndsWith(".aab");
            e.LastBuild = isPackage && File.Exists(output) ? new FileInfo(output).Length : (long)report.summary.totalSize;
            e.LastBuildName = $"{Path.GetFileName(output)}, {report.summary.buildEndedAt.ToLocalTime():dd/MM HH:mm}";

            // buildStartedAt đã là giờ UTC
            var since = report.summary.buildStartedAt;
            foreach (var item in e.Items)
            {
                bool known = packed.Remove(item.Path, out var last);
                bool listed = item.Category != Streaming && item.Category != Native && !item.Path.Contains(".spriteatlas");
                // không đổi từ lần build trước: size thật đã nằm trong LastBuild
                if (ChangedSince(item.Path, since) || (listed && !known)) e.Delta += item.Size - last;
            }
            // còn lại là asset đã xoá hoặc không còn được dùng
            foreach (var pair in packed)
                if (IsPacked(pair.Key)) e.Delta -= pair.Value;
        }

        // File hoặc setting import (.meta) đã sửa sau thời điểm cho trước
        private static bool ChangedSince(string path, DateTime utc)
        {
            var file = Path.GetFullPath(path);
            return File.GetLastWriteTimeUtc(file) > utc || File.GetLastWriteTimeUtc(file + ".meta") > utc;
        }

        #endregion
    }
}
