using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Player;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    internal enum CheckLevel { Ok, Info, Warning, Error }

    internal readonly struct CheckResult
    {
        public readonly CheckLevel Level;
        public readonly string Title;
        public readonly string Detail;
        public readonly string Path;

        public CheckResult(CheckLevel level, string title, string detail = null, string path = null)
        {
            Level = level; Title = title; Detail = detail; Path = path;
        }
    }

    // Các bước kiểm tra trước khi build: bắt những lỗi chỉ lộ ra khi build thật (compile player, keystore, thư viện trùng)
    internal static class BuildCheck
    {
        private const string CompileDir = "Temp/VtcBuildCheck";
        private static readonly Regex VersionSuffix = new Regex(@"[-_]v?\d+(\.\d+)+.*$", RegexOptions.Compiled);
        private static readonly Regex AppId = new Regex(@"^[a-zA-Z][a-zA-Z0-9_]*(\.[a-zA-Z][a-zA-Z0-9_]*)+$", RegexOptions.Compiled);

        private static string AutoKey => "vtcong.buildcheck.auto." + Application.dataPath;

        // Bật/tắt chặn build sớm khi kiểm tra nhanh thấy lỗi (lưu theo project)
        public static bool AutoCheck
        {
            get => EditorPrefs.GetBool(AutoKey, true);
            set => EditorPrefs.SetBool(AutoKey, value);
        }

        // Kiểm tra mọi thứ không cần compile, chạy trong vài giây
        public static List<CheckResult> RunFast(BuildTarget target, bool includeShaders)
        {
            var list = new List<CheckResult>();
            if (EditorUtility.scriptCompilationFailed)
                list.Add(new CheckResult(CheckLevel.Error, "Editor đang có lỗi compile", "Sửa hết lỗi đỏ trong Console trước khi build."));

            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
                list.Add(new CheckResult(CheckLevel.Error, $"Chưa cài module build {target}", "Unity Hub > Installs > Add modules."));

            CheckScenes(list);
            CheckPlugins(target, list);
            if (target == BuildTarget.Android) CheckAndroid(list);
            if (includeShaders) CheckShaders(list);
            CheckProjectPath(list);
            return list;
        }

        // Compile toàn bộ script như lúc build player (define của platform, bỏ code Editor), không cần đổi platform
        public static List<CheckResult> CompilePlayer(BuildTarget target, bool development)
        {
            var list = new List<CheckResult>();
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
            {
                list.Add(new CheckResult(CheckLevel.Error, $"Không compile được cho {target}: chưa cài module build"));
                return list;
            }

            var compilerErrors = new List<CompilerMessage>();
            var logErrors = new List<string>();
            void OnAssembly(string _, CompilerMessage[] messages)
            {
                foreach (var m in messages) if (m.type == CompilerMessageType.Error) compilerErrors.Add(m);
            }
            void OnLog(string message, string _, LogType type)
            {
                if (type == LogType.Error && message.Contains("error CS")) logErrors.Add(message);
            }

            var settings = new ScriptCompilationSettings
            {
                target = target,
                group = group,
                options = development ? ScriptCompilationOptions.DevelopmentBuild : ScriptCompilationOptions.None
            };
            var watch = Stopwatch.StartNew();
            ScriptCompilationResult result;
            CompilationPipeline.assemblyCompilationFinished += OnAssembly;
            Application.logMessageReceived += OnLog;
            try { result = PlayerBuildInterface.CompilePlayerScripts(settings, CompileDir); }
            finally
            {
                CompilationPipeline.assemblyCompilationFinished -= OnAssembly;
                Application.logMessageReceived -= OnLog;
            }

            var time = $"{watch.Elapsed.TotalSeconds:0.0}s";
            if (compilerErrors.Count > 0)
            {
                foreach (var e in compilerErrors.GroupBy(e => e.message).Select(g => g.First()))
                    list.Add(new CheckResult(CheckLevel.Error, ShortMessage(e.message), e.message, ToAssetPath(e.file)));
            }
            else if (logErrors.Count > 0)
            {
                foreach (var e in logErrors.Distinct()) list.Add(new CheckResult(CheckLevel.Error, ShortMessage(e), e));
            }
            else if (result.assemblies == null || result.assemblies.Count == 0)
            {
                list.Add(new CheckResult(CheckLevel.Error, $"Compile script cho {target} thất bại", "Xem chi tiết trong Console."));
            }

            list.Insert(0, list.Count == 0
                ? new CheckResult(CheckLevel.Ok, $"Script compile được cho {target}{(development ? " (Development)" : "")} - {result.assemblies.Count} assembly, {time}")
                : new CheckResult(CheckLevel.Error, $"Script KHÔNG compile được cho {target}: {list.Count} lỗi ({time})",
                    "Thường do dùng UnityEditor trong code runtime (thiếu #if UNITY_EDITOR hoặc thư mục Editor), hoặc code nằm trong #if của platform khác."));
            return list;
        }

        // Đọc báo cáo của lần build gần nhất: tổng thời gian và các bước tốn thời gian nhất
        public static BuildReport LoadLastReport()
        {
            const string path = "Library/LastBuild.buildreport";
            if (!File.Exists(path)) return null;
            return UnityEditorInternal.InternalEditorUtility.LoadSerializedFileAndForget(path).OfType<BuildReport>().FirstOrDefault();
        }

        // Scene trong Build Settings: phải có ít nhất 1 scene bật và file phải còn
        private static void CheckScenes(List<CheckResult> list)
        {
            var scenes = EditorBuildSettings.scenes;
            int enabled = 0;
            foreach (var s in scenes)
            {
                if (!s.enabled) continue;
                enabled++;
                if (!File.Exists(s.path)) list.Add(new CheckResult(CheckLevel.Error, $"Scene trong Build Settings không còn: {s.path}", "Xoá dòng này khỏi danh sách scene hoặc trỏ lại scene đúng."));
            }
            if (enabled == 0) list.Add(new CheckResult(CheckLevel.Error, "Build Settings chưa bật scene nào"));
        }

        // Plugin trùng tên (Unity dừng build) và thư viện Android trùng nhau (Gradle báo Duplicate class ở cuối build)
        private static void CheckPlugins(BuildTarget target, List<CheckResult> list)
        {
            var dlls = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var libs = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var testables = Testables();
            foreach (var p in PluginImporter.GetAllImporters())
            {
                bool on = p.GetCompatibleWithAnyPlatform() ? !p.GetExcludeFromAnyPlatform(target) : p.GetCompatibleWithPlatform(target);
                if (!on || (p.DefineConstraints != null && p.DefineConstraints.Length > 0)) continue;
                var path = p.assetPath;
                if (IsUnusedPackageTest(path, testables)) continue;
                var file = System.IO.Path.GetFileName(path);
                var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".dll" && !p.isNativePlugin) Add(dlls, file, path);
                else if (target == BuildTarget.Android && (ext == ".aar" || ext == ".jar"))
                    Add(libs, VersionSuffix.Replace(System.IO.Path.GetFileNameWithoutExtension(path), ""), path);
            }

            foreach (var pair in dlls)
            {
                if (pair.Value.Count < 2) continue;
                var versions = pair.Value.Select(AssemblyVersion).ToArray();
                var lines = string.Join("\n", pair.Value.Select((v, i) => $"{v} (v{versions[i]?.ToString() ?? "?"})"));
                // khác phiên bản: Unity tự lấy bản mới nhất và chỉ ghi warning; cùng phiên bản mới là lỗi chặn build
                bool sameVersion = versions.All(v => v != null) && versions.Distinct().Count() == 1;
                list.Add(sameVersion
                    ? new CheckResult(CheckLevel.Error, $"Plugin {pair.Key} có {pair.Value.Count} bản cùng phiên bản cho {target}",
                        "Unity dừng build với lỗi 'Multiple precompiled assemblies with the same name'. Giữ 1 bản, xoá hoặc bỏ tick platform các bản còn lại:\n" + lines, pair.Value[0])
                    : new CheckResult(CheckLevel.Warning, $"Plugin {pair.Key} có {pair.Value.Count} bản cho {target}",
                        "Khác phiên bản: Unity tự dùng bản mới nhất, bỏ các bản cũ (không chặn build). Nên xoá bản cũ để tránh code gọi nhầm API:\n" + lines, pair.Value[0]));
            }

            foreach (var pair in libs)
            {
                if (pair.Value.Count < 2) continue;
                bool versioned = pair.Value.All(v => VersionSuffix.IsMatch(System.IO.Path.GetFileNameWithoutExtension(v)));
                list.Add(new CheckResult(versioned ? CheckLevel.Error : CheckLevel.Warning, $"Thư viện Android {pair.Key} có {pair.Value.Count} bản",
                    "Gradle sẽ báo 'Duplicate class' ở cuối build. Thường do mỗi mini game mang theo một bản SDK. Giữ bản mới nhất (hoặc để External Dependency Manager resolve lại):\n" +
                    string.Join("\n", pair.Value), pair.Value[0]));
            }
        }

        // Package name và keystore: sai là build chạy hết rồi mới lỗi ở bước ký APK/AAB
        private static void CheckAndroid(List<CheckResult> list)
        {
            var id = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            if (string.IsNullOrEmpty(id) || !AppId.IsMatch(id))
                list.Add(new CheckResult(CheckLevel.Error, $"Package name không hợp lệ: '{id}'", "Dạng com.studio.game, mỗi đoạn bắt đầu bằng chữ, chỉ chữ/số/gạch dưới."));
            else if (id.StartsWith("com.DefaultCompany") || id.StartsWith("com.Company."))
                list.Add(new CheckResult(CheckLevel.Warning, $"Package name còn mặc định: {id}"));

            if (!PlayerSettings.Android.useCustomKeystore)
            {
                if (EditorUserBuildSettings.buildAppBundle)
                    list.Add(new CheckResult(CheckLevel.Warning, "Build AAB bằng debug keystore", "Google Play không nhận. Dùng VTC > Create KeyStore."));
                return;
            }
            var keystore = PlayerSettings.Android.keystoreName;
            if (string.IsNullOrEmpty(keystore) || !File.Exists(System.IO.Path.GetFullPath(keystore)))
                list.Add(new CheckResult(CheckLevel.Error, $"Không tìm thấy keystore: '{keystore}'", "Player Settings > Android > Publishing Settings > Keystore Manager."));
            if (string.IsNullOrEmpty(PlayerSettings.Android.keyaliasName))
                list.Add(new CheckResult(CheckLevel.Error, "Keystore chưa chọn alias"));
            if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                list.Add(new CheckResult(CheckLevel.Error, "Chưa nhập mật khẩu keystore / alias", "Unity không lưu mật khẩu sau khi mở lại Editor. Nhập ở Publishing Settings."));
        }

        // Shader lỗi trong Assets: build vẫn chạy nhưng object hiện màu hồng
        private static void CheckShaders(List<CheckResult> list)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (shader && ShaderUtil.ShaderHasError(shader))
                    list.Add(new CheckResult(CheckLevel.Warning, $"Shader lỗi: {shader.name}", "Object dùng shader này sẽ bị hồng trong bản build.", path));
            }
        }

        // Đường dẫn dài hoặc có dấu tiếng Việt hay làm Gradle/IL2CPP lỗi trên Windows
        private static void CheckProjectPath(List<CheckResult> list)
        {
            var root = System.IO.Path.GetDirectoryName(Application.dataPath) ?? "";
            if (root.Any(c => c > 127))
                list.Add(new CheckResult(CheckLevel.Warning, "Đường dẫn project có ký tự Unicode (dấu)", $"{root}\nGradle và IL2CPP hay lỗi với đường dẫn có dấu. Chuyển project sang thư mục không dấu."));
            else if (root.Length > 90)
                list.Add(new CheckResult(CheckLevel.Warning, $"Đường dẫn project dài ({root.Length} ký tự)", "Windows giới hạn 260 ký tự, IL2CPP/Gradle có thể lỗi 'path too long'. Đặt project gần ổ gốc, vd D:\\Projects\\Game."));
        }

        // Package được khai báo trong "testables" của manifest.json (chỉ những package này mới đưa thư mục Tests vào)
        private static HashSet<string> Testables()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            const string manifest = "Packages/manifest.json";
            if (!File.Exists(manifest)) return set;
            var match = Regex.Match(File.ReadAllText(manifest), "\"testables\"\\s*:\\s*\\[([^\\]]*)\\]");
            if (match.Success) foreach (Match m in Regex.Matches(match.Groups[1].Value, "\"([^\"]+)\"")) set.Add(m.Groups[1].Value);
            return set;
        }

        // Plugin nằm trong thư mục Tests của package không bật testables: Unity không đưa vào build
        private static bool IsUnusedPackageTest(string path, HashSet<string> testables)
        {
            if (!path.StartsWith("Packages/", StringComparison.Ordinal)) return false;
            var parts = path.Split('/');
            if (parts.Length < 3 || testables.Contains(parts[1])) return false;
            for (int i = 2; i < parts.Length - 1; i++)
                if (parts[i].Equals("Tests", StringComparison.OrdinalIgnoreCase) || parts[i].EndsWith(".Tests", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // Phiên bản assembly của một dll managed, null nếu không đọc được
        private static Version AssemblyVersion(string assetPath)
        {
            try { return System.Reflection.AssemblyName.GetAssemblyName(System.IO.Path.GetFullPath(assetPath)).Version; }
            catch { return null; }
        }

        private static void Add(Dictionary<string, List<string>> map, string key, string value)
        {
            if (!map.TryGetValue(key, out var values)) map[key] = values = new List<string>();
            values.Add(value);
        }

        private static string ShortMessage(string message)
        {
            int cut = message.IndexOf("error CS", StringComparison.Ordinal);
            var text = cut >= 0 ? message.Substring(cut) : message;
            var file = message.Length > 0 && cut > 0 ? System.IO.Path.GetFileName(message.Substring(0, cut).Split('(')[0]) + ": " : "";
            return file + (text.Length > 140 ? text.Substring(0, 140) + "..." : text);
        }

        private static string ToAssetPath(string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            var root = System.IO.Path.GetDirectoryName(Application.dataPath)?.Replace('\\', '/') + "/";
            var path = file.Replace('\\', '/');
            return path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? path.Substring(root.Length) : path;
        }
    }

    // Chạy kiểm tra nhanh ngay khi bấm Build: thấy lỗi thì dừng trong 1-2 giây thay vì chờ hết quá trình build.
    // Chạy sau các preprocess khác (vd tool tắt plugin theo platform) để thấy đúng bộ plugin sẽ vào build.
    internal class BuildCheckHook : IPreprocessBuildWithReport
    {
        public int callbackOrder => 10000;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!BuildCheck.AutoCheck) return;
            var errors = BuildCheck.RunFast(report.summary.platform, false).Where(r => r.Level == CheckLevel.Error).ToList();
            if (errors.Count == 0) return;
            foreach (var e in errors) UnityEngine.Debug.LogError($"[VTC Build Check] {e.Title}\n{e.Detail}");
            throw new BuildFailedException($"[VTC Build Check] {errors.Count} lỗi chắc chắn làm build hỏng, đã dừng build sớm. Xem VTC > Build Check (có thể tắt tự kiểm tra ở đó).");
        }
    }
}
