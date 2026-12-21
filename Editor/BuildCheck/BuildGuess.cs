using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Compilation;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // Khoảng size ước lượng của một phần trong APK/AAB
    internal class GuessPart
    {
        public string Name;
        public long Low, High;
    }

    // Ước lượng khoảng size APK/AAB cho project chưa có lần build nào làm chuẩn.
    // Các tỉ lệ rút từ APK thật của 5 project Unity 6 (4 game/demo và 1 project trống).
    internal class BuildGuess
    {
        private const long Mb = 1024 * 1024;
        private const string StrippedFolder = "Library/Bee/artifacts/Android/ManagedStripped";
        private const int SampleFiles = 60, SampleBytes = 512 * 1024;

        public readonly List<GuessPart> Parts = new List<GuessPart>();
        public long Low => Parts.Sum(p => p.Low);
        public long High => Parts.Sum(p => p.High);

        // Ước lượng từng phần rồi cộng lại, null nếu không phải Android
        public static BuildGuess Make(BuildTarget target, List<SizeItem> items)
        {
            if (target != BuildTarget.Android) return null;
            var guess = new BuildGuess();
            int archs = Mathf.Max(1, CountBits((int)PlayerSettings.Android.targetArchitectures));
            guess.AddAssets(items);
            guess.AddCode(archs);
            guess.AddEngine(archs);
            guess.AddSdk(items);
            return guess;
        }

        // Asset: nén thử các file nặng nhất để biết tỉ lệ nén
        private void AddAssets(List<SizeItem> items)
        {
            var packed = items.Where(i => i.Category != BuildSize.Streaming && i.Category != BuildSize.Native).ToList();
            double total = packed.Sum(i => i.Size), ratio = CompressRatio(packed);
            // LZ4 của Unity nén kém Deflate nên cận trên lấy cao hơn; cộng thêm shader và asset có sẵn của Unity (không đo được)
            Add(BuildBaseline.AssetPart, total * ratio * 0.9 + 0.5 * Mb, total * (ratio + (1 - ratio) * 0.7) + 4 * Mb);
            double streaming = items.Where(i => i.Category == BuildSize.Streaming).Sum(i => i.Size);
            if (streaming > 0) Add(BuildBaseline.FilePart, streaming * 0.7, streaming);
        }

        // Code: từ DLL đã strip của lần build cũ còn trong Library, không có thì đoán theo size assembly
        private void AddCode(int archs)
        {
            double low, high;
            if (Directory.Exists(StrippedFolder) && Directory.GetFiles(StrippedFolder, "*.dll").Length > 0)
            {
                double stripped = Directory.GetFiles(StrippedFolder, "*.dll").Sum(f => new FileInfo(f).Length);
                low = stripped * 1.4;
                high = stripped * 1.65;
            }
            else
            {
                double scripts = CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies).Where(a => File.Exists(a.outputPath)).Sum(a => new FileInfo(a.outputPath).Length);
                low = 3.3 * Mb + scripts;
                high = 3.6 * Mb + scripts * 2.4;
            }
            // Mono đóng gói thẳng DLL, nhỏ hơn IL2CPP nhiều
            bool il2cpp = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) == ScriptingImplementation.IL2CPP;
            Add(BuildBaseline.CodePart, low * (il2cpp ? archs : 0.3), high * (il2cpp ? archs : 0.5));
        }

        // Engine: libunity.so trong bộ cài Unity, vào APK còn khoảng 30-38% sau khi strip và nén
        private void AddEngine(int archs)
        {
            var backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) == ScriptingImplementation.IL2CPP ? "il2cpp" : "mono";
            var lib = $"{BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None)}/Variations/{backend}/Release/Libs/arm64-v8a/libunity.so";
            double size = File.Exists(lib) ? new FileInfo(lib).Length : 28 * Mb;
            Add(BuildBaseline.EnginePart, size * 0.3 * archs, size * 0.38 * archs);
        }

        // SDK: đếm thư viện Gradle sẽ tải và size .aar/.jar có sẵn, kèm phần khung Android luôn có
        private void AddSdk(List<SizeItem> items)
        {
            int count = GradleLibraries().Count;
            double local = items.Where(i => i.Category == BuildSize.Native).Sum(i => i.Size);
            Add($"{BuildBaseline.JavaPart} ({count} thư viện Gradle)", 2.7 * Mb + Math.Max(local * 0.4, count * 0.5 * Mb), 3 * Mb + Math.Max(local, count * 0.9 * Mb));
            Add(BuildBaseline.RestPart, 0.4 * Mb, (count > 0 ? 4.5 : 0.6) * Mb);
        }

        // Tên các thư viện khai báo trong *Dependencies.xml (EDM4U) và mainTemplate.gradle, bỏ số phiên bản
        private static HashSet<string> GradleLibraries()
        {
            var names = new HashSet<string>();
            foreach (var path in AssetDatabase.GetAllAssetPaths().Where(p => p.EndsWith("Dependencies.xml")))
                AddLibraries(names, path, "androidPackage\\s+spec\\s*=\\s*\"([^\":]+:[^\":]+)");
            AddLibraries(names, "Assets/Plugins/Android/mainTemplate.gradle", "implementation\\s*\\(?\\s*['\"]([^'\":]+:[^'\":]+):");
            return names;
        }

        // Thêm tên thư viện khớp mẫu trong một file
        private static void AddLibraries(HashSet<string> names, string path, string pattern)
        {
            var file = Path.GetFullPath(path);
            if (!File.Exists(file)) return;
            foreach (Match match in Regex.Matches(File.ReadAllText(file), pattern)) names.Add(match.Groups[1].Value);
        }

        // Tỉ lệ còn lại sau khi nén, đo trên phần giữa của các asset nặng nhất
        private static double CompressRatio(List<SizeItem> items)
        {
            double weight = 0, packed = 0;
            foreach (var item in items.OrderByDescending(i => i.Size).Take(SampleFiles))
            {
                var file = BuildSize.ArtifactFiles(item.Path).OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault();
                // scene, atlas, .asset không có dữ liệu thật trong Library nên không dùng làm mẫu
                if (file == null || new FileInfo(file).Length < 4096) continue;
                using var source = File.OpenRead(file);
                var data = new byte[Math.Min(source.Length, SampleBytes)];
                source.Position = (source.Length - data.Length) / 2;
                int read = source.Read(data, 0, data.Length);
                if (read <= 0) continue;
                using var target = new MemoryStream();
                using (var zip = new DeflateStream(target, System.IO.Compression.CompressionLevel.Fastest, true)) zip.Write(data, 0, read);
                weight += item.Size;
                packed += item.Size * Math.Min(1.0, target.Length / (double)read);
            }
            return weight > 0 ? packed / weight : 0.8;
        }

        // Số kiến trúc CPU được bật
        private static int CountBits(int value)
        {
            int count = 0;
            for (; value != 0; value &= value - 1) count++;
            return count;
        }

        // Thêm một phần vào kết quả
        private void Add(string name, double low, double high) => Parts.Add(new GuessPart { Name = name, Low = (long)low, High = (long)high });
    }
}
