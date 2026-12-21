using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // Một phần của file APK/AAB và size thật của nó trong file
    [Serializable]
    internal class PackagePart
    {
        public string Name;
        public long Size;
    }

    // Số đo của lần build gần nhất, dùng làm chuẩn: size file thật cộng trừ asset đã đổi ra size file sắp build
    [Serializable]
    internal class BuildBaseline
    {
        public const string Folder = "Library/VtcBuildSize";
        public const string AssetPart = "Asset game", CodePart = "Code C# (IL2CPP)", EnginePart = "Engine Unity", JavaPart = "SDK, thư viện Java", FilePart = "StreamingAssets, file của SDK", RestPart = "Khác (icon, manifest, chữ ký)";
        // thư viện .so/.aar nén trong APK còn khoảng 40%
        private const float NativeRatio = 0.4f;

        [Serializable]
        private class Entry
        {
            public string Path, Hash;
            // Real là size trong báo cáo build, -1 khi báo cáo không có
            public long Estimate, Real;

            public long Best => Real >= 0 ? Real : Estimate;
        }

        public string Name, Kind;
        public long PackageSize, EndTicks;
        // tỉ lệ nén của asset khi vào file build
        public float AssetRatio = 1f;
        // asset đã sửa giữa lần build và lúc ghi số đo, không biết size cũ
        public int UnknownChanges;
        public List<PackagePart> Parts = new List<PackagePart>();
        [SerializeField] private List<Entry> entries = new List<Entry>();

        public DateTime BuiltAt => new DateTime(EndTicks, DateTimeKind.Utc).ToLocalTime();

        // Loại file build theo setting hiện tại
        public static string KindOf(BuildTarget target) => target != BuildTarget.Android ? "bản build" : EditorUserBuildSettings.buildAppBundle ? "AAB" : "APK";

        private static string FilePath(BuildTarget target, string kind) => $"{Folder}/{target}.{(target == BuildTarget.Android ? kind : "build")}.json";

        // Đọc số đo đã lưu cho loại file đang chọn, null nếu chưa build lần nào
        public static BuildBaseline Load(BuildTarget target) => Load(target, KindOf(target));

        private static BuildBaseline Load(BuildTarget target, string kind)
        {
            var path = FilePath(target, kind);
            return File.Exists(path) ? JsonUtility.FromJson<BuildBaseline>(File.ReadAllText(path)) : null;
        }

        #region Ghi số đo

        // Ghi số đo từ báo cáo build gần nhất nếu đó là bản build game chưa được ghi
        public static BuildBaseline CaptureLastBuild(BuildTarget target, List<SizeItem> items)
        {
            var report = BuildCheck.LoadLastReport();
            return report != null && report.summary.platform == target ? Capture(report, items) : null;
        }

        // Ghi số đo của một báo cáo build, trả null nếu báo cáo không dùng được
        public static BuildBaseline Capture(BuildReport report, List<SizeItem> items)
        {
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded) return null;
            var output = summary.outputPath;
            bool android = summary.platform == BuildTarget.Android;
            var kind = !android ? "bản build" : output.EndsWith(".aab", StringComparison.OrdinalIgnoreCase) ? "AAB" : "APK";
            var previous = Load(summary.platform, kind);
            if (previous != null && previous.EndTicks == summary.buildEndedAt.Ticks) return previous;

            var baseline = new BuildBaseline { Name = Path.GetFileName(output), Kind = kind, EndTicks = summary.buildEndedAt.Ticks };
            if (android)
            {
                // totalSize của Android gồm cả file trung gian nên sai nhiều lần, phải đọc thẳng file
                // file ghi sau lần build này là của bản khác; file cũ hơn là bình thường vì không đổi gì thì Unity giữ nguyên
                if (!File.Exists(output) || Directory.Exists(output) || File.GetLastWriteTimeUtc(output) > summary.buildEndedAt.AddMinutes(10)) return null;
                baseline.ReadPackage(output);
            }
            else
            {
                // build AssetBundle cũng ghi báo cáo này, bỏ qua
                if (!report.packedAssets.Any(p => p.shortPath.StartsWith("sharedassets") || p.shortPath.StartsWith("globalgamemanagers"))) return null;
                baseline.PackageSize = (long)summary.totalSize;
            }

            // lúc bắt đầu build Unity tự lưu lại vài asset (font TMP, URP Asset), nên so với giờ kết thúc
            baseline.AddEntries(items, PackedSizes(report), previous, summary.buildEndedAt);
            if (android)
            {
                long assets = baseline.entries.Where((e, i) => items[i].Category != BuildSize.Streaming && items[i].Category != BuildSize.Native).Sum(e => e.Best);
                long packed = baseline.Parts.Where(p => p.Name == AssetPart).Sum(p => p.Size);
                if (assets > 0 && packed > 0) baseline.AssetRatio = Mathf.Clamp((float)packed / assets, 0.05f, 1f);
            }
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath(summary.platform, kind), JsonUtility.ToJson(baseline));
            return baseline;
        }

        // Size thật của từng asset trong báo cáo, trang atlas gộp về tên atlas
        private static Dictionary<string, long> PackedSizes(BuildReport report)
        {
            var sizes = new Dictionary<string, long>();
            foreach (var content in report.packedAssets.SelectMany(p => p.contents))
            {
                var path = content.sourceAssetPath;
                if (string.IsNullOrEmpty(path)) continue;
                var page = Regex.Match(path, @"sactx-\d+-\d+x\d+-.+?-(.+)-[0-9a-f]{8}$");
                if (page.Success) path = "atlas:" + page.Groups[1].Value;
                sizes.TryGetValue(path, out var size);
                sizes[path] = size + (long)content.packedSize;
            }
            return sizes;
        }

        // Lưu size và hash của mọi asset tại thời điểm build
        private void AddEntries(List<SizeItem> items, Dictionary<string, long> packed, BuildBaseline previous, DateTime builtAt)
        {
            var old = previous?.entries.ToDictionary(e => e.Path) ?? new Dictionary<string, Entry>();
            foreach (var item in items)
            {
                var entry = new Entry { Path = item.Path, Hash = item.Hash, Estimate = item.Size, Real = -1 };
                bool raw = item.Category == BuildSize.Streaming || item.Category == BuildSize.Native || item.Path.EndsWith(".unity");
                bool atlas = item.Path.Contains(".spriteatlas");
                if (ChangedSince(item.Path, builtAt)) UnknownChanges++;
                else if (packed.Count == 0)
                {
                    // build lại không đổi asset thì báo cáo trống, dùng tiếp số của lần trước
                    if (old.TryGetValue(item.Path, out var last) && last.Hash == item.Hash) entry.Real = last.Real;
                }
                else if (packed.TryGetValue(atlas ? "atlas:" + Path.GetFileNameWithoutExtension(item.Path) : item.Path, out var size)) entry.Real = size;
                // scene, prefab con... được tham chiếu nhưng không nằm riêng trong build
                else if (!raw && !atlas) entry.Real = 0;
                entries.Add(entry);
            }
        }

        // File hoặc setting import (.meta) đã sửa sau thời điểm cho trước
        private static bool ChangedSince(string path, DateTime utc)
        {
            var file = Path.GetFullPath(path);
            return File.GetLastWriteTimeUtc(file) > utc || File.GetLastWriteTimeUtc(file + ".meta") > utc;
        }

        // Đọc file APK/AAB: size thật và chia theo asset, code, engine, SDK
        private void ReadPackage(string path)
        {
            PackageSize = new FileInfo(path).Length;
            var sizes = new Dictionary<string, long>();
            using (var zip = ZipFile.OpenRead(path))
            {
                foreach (var entry in zip.Entries)
                {
                    var part = PartOf(entry.FullName);
                    sizes.TryGetValue(part, out var size);
                    sizes[part] = size + entry.CompressedLength;
                }
            }
            sizes.TryGetValue(RestPart, out var rest);
            sizes[RestPart] = rest + PackageSize - sizes.Values.Sum();
            Parts = sizes.Select(p => new PackagePart { Name = p.Key, Size = p.Value }).OrderByDescending(p => p.Size).ToList();
        }

        // File trong APK/AAB thuộc phần nào
        private static string PartOf(string name)
        {
            if (name.EndsWith("/libil2cpp.so") || name.Contains("assets/bin/Data/Managed/")) return CodePart;
            if (name.Contains("assets/bin/Data/")) return AssetPart;
            if (name.EndsWith("/libunity.so") || name.EndsWith("/libmain.so")) return EnginePart;
            if (name.EndsWith(".dex") || name.EndsWith(".so")) return JavaPart;
            return name.StartsWith("assets/") || name.StartsWith("base/assets/") ? FilePart : RestPart;
        }

        #endregion

        // So asset hiện tại với lần build: lấy size thật cho asset không đổi, cộng trừ phần đã đổi vào tổng
        public void Compare(SizeEstimate e)
        {
            var old = entries.ToDictionary(x => x.Path);
            double delta = 0;
            foreach (var item in e.Items)
            {
                if (!old.TryGetValue(item.Path, out var last))
                {
                    e.Changed++;
                    delta += item.Size * Ratio(item.Path);
                    continue;
                }
                old.Remove(item.Path);
                bool same = last.Hash == item.Hash;
                item.Real = same && last.Real >= 0;
                // asset đã đổi: nhân theo độ lệch giữa số đo và size thật của lần trước
                if (same) item.Size = last.Best;
                else if (last.Real >= 0 && last.Estimate > 0) item.Size = (long)((double)item.Size * last.Real / last.Estimate);
                if (same) continue;
                e.Changed++;
                delta += (item.Size - last.Best) * Ratio(item.Path);
            }
            foreach (var removed in old.Values.Where(x => x.Best > 0))
            {
                e.Changed++;
                delta -= removed.Best * Ratio(removed.Path);
            }
            e.Delta = (long)delta;
            e.Items.RemoveAll(i => i.Size == 0);
        }

        // Tỉ lệ nén khi vào file build theo loại file
        private float Ratio(string path)
        {
            if (Kind != "APK" && Kind != "AAB") return 1f;
            if (path.StartsWith("Assets/StreamingAssets/")) return 1f;
            var ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".so" || ext == ".aar" || ext == ".jar" ? NativeRatio : AssetRatio;
        }

        // Nơi chứa bản build thử, Unity không cho build vào Library
        private static string TestFolder => Path.Combine(Path.GetTempPath(), "VtcBuildSize", PlayerSettings.productGUID.ToString());

        // Xoá bản build thử sau khi đo
        public static void DeleteTestBuild()
        {
            if (Directory.Exists(TestFolder)) Directory.Delete(TestFolder, true);
        }

        // Build thử ra thư mục tạm của máy với setting hiện tại để lấy size thật, trả về báo cáo build
        public static BuildReport TestBuild(bool development)
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            var group = BuildPipeline.GetBuildTargetGroup(target);
            var ext = target != BuildTarget.Android ? target == BuildTarget.StandaloneWindows64 ? ".exe" : "" : EditorUserBuildSettings.buildAppBundle ? ".aab" : ".apk";
            var options = development ? BuildOptions.Development : BuildOptions.None;
            // kiểu nén chọn ở Build Settings ảnh hưởng trực tiếp tới size
            var compression = typeof(EditorUserBuildSettings).GetMethod("GetCompressionType", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(null, new object[] { group })?.ToString();
            if (compression == "Lz4") options |= BuildOptions.CompressWithLz4;
            else if (compression == "Lz4HC") options |= BuildOptions.CompressWithLz4HC;

            // chưa nhập mật khẩu keystore thì ký tạm bằng debug key, size không đổi
            bool noPassword = target == BuildTarget.Android && PlayerSettings.Android.useCustomKeystore && (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass));
            var output = Path.Combine(TestFolder, "BuildThu" + ext).Replace('\\', '/');
            Directory.CreateDirectory(TestFolder);
            try
            {
                if (noPassword) PlayerSettings.Android.useCustomKeystore = false;
                return BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = output, target = target, targetGroup = group, options = options
                });
            }
            finally
            {
                if (noPassword)
                {
                    PlayerSettings.Android.useCustomKeystore = true;
                    AssetDatabase.SaveAssets();
                }
            }
        }
    }

    // Build xong thì in size file thật ra Console và ghi lại làm chuẩn cho lần kiểm tra sau
    internal class BuildSizeHook : IPostprocessBuildWithReport
    {
        public int callbackOrder => 10000;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (!Application.isBatchMode) EditorApplication.delayCall += Report;
        }

        // Chạy sau khi build kết thúc hẳn, lúc này file và báo cáo đã đầy đủ
        private static void Report()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            var items = BuildSize.Scan(target);
            var baseline = items == null ? null : BuildBaseline.CaptureLastBuild(target, items);
            if (baseline == null) return;
            bool over = baseline.PackageSize > BuildSize.LimitMb * 1024L * 1024L;
            var text = $"<color={(over ? "#FF6B5E" : "#5FD38D")}><b>[VTC Build Check] {baseline.Kind} {BuildSize.Format(baseline.PackageSize)}</b></color> - {baseline.Name} (ngưỡng {BuildSize.LimitMb} MB)\n" +
                       string.Join("\n", baseline.Parts.Select(p => $"{BuildSize.Format(p.Size)}  {p.Name}"));
            if (over) Debug.LogWarning(text);
            else Debug.Log(text);
        }
    }
}
