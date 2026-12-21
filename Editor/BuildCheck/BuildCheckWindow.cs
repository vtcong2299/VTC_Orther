using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    internal class BuildCheckWindow : EditorWindow
    {
        private static readonly BuildTarget[] Targets = { BuildTarget.Android, BuildTarget.iOS, BuildTarget.StandaloneWindows64, BuildTarget.WebGL };
        private static readonly string[] TargetNames = { "Android", "iOS", "Windows", "WebGL" };

        private int targetIndex;
        private bool development;
        private List<CheckResult> results = new List<CheckResult>();
        private string summary;
        private Vector2 scroll;
        private SizeEstimate size;
        private bool onlyHints;
        private GUIContent iconError, iconWarn, iconInfo, iconOk;
        private UnityEditor.Build.Reporting.BuildReport lastReport;

        private BuildTarget Target => Targets[targetIndex];
        private static string SnapshotKey => "vtcong.buildcheck.snapshot." + Application.dataPath;

        [MenuItem("VTC/Build Check", priority = 3)]
        private static void Open() => GetWindow<BuildCheckWindow>("Build Check").minSize = new Vector2(460, 420);

        // Lấy platform đang chọn làm mặc định và nạp icon
        private void OnEnable()
        {
            targetIndex = Mathf.Max(0, Array.IndexOf(Targets, EditorUserBuildSettings.activeBuildTarget));
            iconError = EditorGUIUtility.IconContent("console.erroricon.sml");
            iconWarn = EditorGUIUtility.IconContent("console.warnicon.sml");
            iconInfo = EditorGUIUtility.IconContent("console.infoicon.sml");
            iconOk = EditorGUIUtility.IconContent("TestPassed");
            lastReport = BuildCheck.LoadLastReport();
        }

        private void OnFocus() => lastReport = BuildCheck.LoadLastReport();

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawCheck();
            EditorGUILayout.Space(10);
            DrawSize();
            EditorGUILayout.Space(10);
            DrawSpeed();
            EditorGUILayout.Space(10);
            DrawLastBuild();
            EditorGUILayout.EndScrollView();
        }

        #region Kiểm tra

        // Chọn platform, chạy kiểm tra và in kết quả
        private void DrawCheck()
        {
            EditorGUILayout.LabelField("Kiểm tra trước khi build", EditorStyles.boldLabel);
            targetIndex = EditorGUILayout.Popup("Platform", targetIndex, TargetNames);
            development = EditorGUILayout.Toggle(new GUIContent("Development build", "Compile với define DEVELOPMENT_BUILD"), development);
            BuildCheck.AutoCheck = EditorGUILayout.ToggleLeft("Tự kiểm tra nhanh mỗi lần bấm Build, có lỗi thì dừng ngay", BuildCheck.AutoCheck);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Kiểm tra nhanh", GUILayout.Height(26))) EditorApplication.delayCall += () => Run(false);
                if (GUILayout.Button("Kiểm tra đầy đủ (compile script)", GUILayout.Height(26))) EditorApplication.delayCall += () => Run(true);
            }
            using (new EditorGUI.DisabledScope(Target != EditorUserBuildSettings.activeBuildTarget))
            {
                if (GUILayout.Button("Kiểm tra đầy đủ rồi mở Build Settings")) EditorApplication.delayCall += () =>
                {
                    if (Run(true)) BuildPlayerWindow.ShowBuildPlayerWindow();
                };
            }

            if (summary != null) EditorGUILayout.HelpBox(summary, results.Any(r => r.Level == CheckLevel.Error) ? MessageType.Error : MessageType.Info);
            foreach (var r in results) DrawResult(r);
        }

        // Một dòng kết quả, bấm vào để chọn file liên quan
        private void DrawResult(CheckResult r)
        {
            var icon = r.Level == CheckLevel.Error ? iconError : r.Level == CheckLevel.Warning ? iconWarn : r.Level == CheckLevel.Info ? iconInfo : iconOk;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUILayout.Label(icon, GUILayout.Width(20));
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.LabelField(r.Title, EditorStyles.wordWrappedLabel);
                    if (!string.IsNullOrEmpty(r.Detail)) EditorGUILayout.LabelField(r.Detail, EditorStyles.wordWrappedMiniLabel);
                }
                if (!string.IsNullOrEmpty(r.Path) && GUILayout.Button("Mở", GUILayout.Width(40)))
                {
                    var asset = AssetDatabase.LoadMainAssetAtPath(r.Path);
                    if (asset) { EditorGUIUtility.PingObject(asset); AssetDatabase.OpenAsset(asset); }
                }
            }
        }

        // Chạy kiểm tra nhanh (và compile nếu chọn), trả true khi không có lỗi
        private bool Run(bool compile)
        {
            var start = DateTime.Now;
            try
            {
                EditorUtility.DisplayProgressBar("Build Check", "Kiểm tra scene, plugin, keystore...", 0.2f);
                results = BuildCheck.RunFast(Target, true);
                if (compile)
                {
                    EditorUtility.DisplayProgressBar("Build Check", $"Compile script cho {Target} (như lúc build)...", 0.5f);
                    results.AddRange(BuildCheck.CompilePlayer(Target, development));
                    if (Target == EditorUserBuildSettings.activeBuildTarget && EstimateSize()) results.Add(BuildSize.ToResult(size));
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            results.Sort((a, b) => b.Level.CompareTo(a.Level));
            int errors = results.Count(r => r.Level == CheckLevel.Error), warnings = results.Count(r => r.Level == CheckLevel.Warning);
            summary = $"{Target}: {errors} lỗi, {warnings} cảnh báo ({(DateTime.Now - start).TotalSeconds:0.0}s)." +
                      (errors == 0 ? " Không thấy lỗi chắc chắn làm hỏng build." : " Sửa lỗi đỏ trước khi build.") +
                      (compile ? "" : "\nKiểm tra nhanh không compile script, bấm 'Kiểm tra đầy đủ' để bắt lỗi code.");
            Repaint();
            return errors == 0;
        }

        #endregion

        #region Ước lượng size

        // Đo lại size, trả false nếu người dùng huỷ
        private bool EstimateSize()
        {
            var estimate = BuildSize.Run();
            if (estimate == null) return false;
            size = estimate;
            Repaint();
            return true;
        }

        // Tổng size, phần chia theo loại và danh sách asset nặng nhất
        private void DrawSize()
        {
            EditorGUILayout.LabelField("Ước lượng size trước khi build", EditorStyles.boldLabel);
            BuildSize.LimitMb = EditorGUILayout.DelayedIntField("Cảnh báo khi vượt (MB)", BuildSize.LimitMb);
            bool active = Target == EditorUserBuildSettings.activeBuildTarget;
            using (new EditorGUI.DisabledScope(!active))
            {
                if (GUILayout.Button("Ước lượng size", GUILayout.Height(26))) EditorApplication.delayCall += () => EstimateSize();
            }
            if (!active)
            {
                EditorGUILayout.HelpBox($"Asset chỉ được import cho platform đang active ({EditorUserBuildSettings.activeBuildTarget}). Switch Platform sang {Target} để ước lượng.", MessageType.Info);
                return;
            }
            if (size == null || size.Target != Target) return;

            bool over = size.Total > BuildSize.LimitMb * 1024L * 1024L;
            var text = size.HasLastBuild
                ? $"Khoảng {BuildSize.Format(size.Total)}: lần build trước {BuildSize.Format(size.LastBuild)} ({size.LastBuildName}), asset đổi từ đó {(size.Delta >= 0 ? "+" : "")}{BuildSize.Format(size.Delta)}."
                : $"Asset khoảng {BuildSize.Format(size.Total)}, chưa gồm code, engine và shader. Build một lần để có tổng sát hơn.";
            EditorGUILayout.HelpBox(text + "\nSize asset tính trước khi nén vào APK/AAB, chưa gồm Addressables.", over ? MessageType.Warning : MessageType.Info);

            foreach (var group in size.Items.GroupBy(i => i.Category).OrderByDescending(g => g.Sum(i => i.Size)))
                EditorGUILayout.LabelField(group.Key, $"{BuildSize.Format(group.Sum(i => i.Size))}  ({group.Count()} file)");

            EditorGUILayout.Space(4);
            onlyHints = EditorGUILayout.ToggleLeft("Chỉ hiện asset có gợi ý tối ưu", onlyHints);
            foreach (var item in size.Items.Where(i => !onlyHints || i.Hint != null).Take(40)) DrawSizeItem(item);
        }

        // Một asset nặng kèm gợi ý, bấm Chọn để mở trong Inspector
        private static void DrawSizeItem(SizeItem item)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUILayout.Label(BuildSize.Format(item.Size), GUILayout.Width(64));
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.LabelField(item.Path, EditorStyles.wordWrappedLabel);
                    if (item.Hint != null) EditorGUILayout.LabelField(item.Hint, EditorStyles.wordWrappedMiniLabel);
                }
                if (!GUILayout.Button("Chọn", GUILayout.Width(48))) return;
                var asset = AssetDatabase.LoadMainAssetAtPath(item.Path);
                if (!asset) return;
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
            }
        }

        #endregion

        #region Tốc độ build

        private struct SpeedItem
        {
            public string Label, Current, Fast;
            public bool IsFast;
            public Action Apply;
        }

        // Liệt kê các setting ảnh hưởng thời gian build của platform đang chọn
        private List<SpeedItem> SpeedItems()
        {
            var items = new List<SpeedItem>();
            var named = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(Target));
            if (PlayerSettings.GetScriptingBackend(named) == ScriptingImplementation.IL2CPP)
            {
                var gen = PlayerSettings.GetIl2CppCodeGeneration(named);
                items.Add(new SpeedItem
                {
                    Label = "IL2CPP Code Generation", Current = gen == Il2CppCodeGeneration.OptimizeSize ? "Faster (smaller) builds" : "Faster runtime",
                    Fast = "Faster (smaller) builds", IsFast = gen == Il2CppCodeGeneration.OptimizeSize,
                    Apply = () => PlayerSettings.SetIl2CppCodeGeneration(named, Il2CppCodeGeneration.OptimizeSize)
                });
                var config = PlayerSettings.GetIl2CppCompilerConfiguration(named);
                items.Add(new SpeedItem
                {
                    Label = "C++ Compiler Configuration", Current = config.ToString(), Fast = "Debug (bản test)",
                    IsFast = config == Il2CppCompilerConfiguration.Debug,
                    Apply = () => PlayerSettings.SetIl2CppCompilerConfiguration(named, Il2CppCompilerConfiguration.Debug)
                });
            }
            if (Target == BuildTarget.Android)
            {
                var arch = PlayerSettings.Android.targetArchitectures;
                items.Add(new SpeedItem
                {
                    Label = "Target Architectures", Current = arch.ToString(), Fast = "ARM64 (bỏ ARMv7: IL2CPP chạy 1 lần thay vì 2)",
                    IsFast = arch == AndroidArchitecture.ARM64, Apply = () => PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64
                });
                var aab = EditorUserBuildSettings.buildAppBundle;
                items.Add(new SpeedItem
                {
                    Label = "Build App Bundle", Current = aab ? "AAB" : "APK", Fast = "APK (cài thẳng lên máy test)",
                    IsFast = !aab, Apply = () => EditorUserBuildSettings.buildAppBundle = false
                });
            }
            return items;
        }

        // Bảng setting tốc độ, nút áp dụng cấu hình build test và khôi phục
        private void DrawSpeed()
        {
            EditorGUILayout.LabelField("Build nhanh hơn (cho bản test)", EditorStyles.boldLabel);
            var items = SpeedItems();
            EditorGUIUtility.labelWidth = 190;
            if (items.Count == 0) EditorGUILayout.HelpBox("Platform này không có setting tăng tốc nào cần chỉnh (Mono backend).", MessageType.None);
            foreach (var item in items)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(item.IsFast ? iconOk : iconWarn, GUILayout.Width(20));
                    EditorGUILayout.LabelField(item.Label, item.IsFast ? item.Current : $"{item.Current}  →  {item.Fast}", EditorStyles.wordWrappedLabel);
                    using (new EditorGUI.DisabledScope(item.IsFast))
                    {
                        if (GUILayout.Button("Đổi", GUILayout.Width(44))) { SaveSnapshot(); item.Apply(); }
                    }
                }
            }

            EditorGUIUtility.labelWidth = 0;
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(items.All(i => i.IsFast)))
                {
                    if (GUILayout.Button("Áp dụng tất cả (build test)")) { SaveSnapshot(); foreach (var i in items) if (!i.IsFast) i.Apply(); }
                }
                using (new EditorGUI.DisabledScope(!EditorPrefs.HasKey(SnapshotKey)))
                {
                    if (GUILayout.Button("Khôi phục cấu hình release")) RestoreSnapshot();
                }
            }

            EditorGUILayout.HelpBox(
                "• Build vào cùng một thư mục, không xoá Library: Unity chỉ build lại phần đổi (lần sau nhanh hơn nhiều).\n" +
                "• Loại trừ thư mục project và .gradle khỏi Windows Defender: thường nhanh thêm 20-40%.\n" +
                "• Nhiều mini game dùng chung URP: tắt feature không dùng trong URP Asset để giảm số shader variant.\n" +
                "• Xem 'Lần build gần nhất' bên dưới để biết bước nào tốn thời gian nhất.", MessageType.None);
            if (GUILayout.Button("Copy lệnh loại trừ Windows Defender (dán vào PowerShell chạy Admin)"))
            {
                var root = Path.GetDirectoryName(Application.dataPath);
                var gradle = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gradle");
                EditorGUIUtility.systemCopyBuffer = $"Add-MpPreference -ExclusionPath \"{root}\",\"{gradle}\"";
                ShowNotification(new GUIContent("Đã copy lệnh"));
            }
        }

        // Lưu setting hiện tại (1 lần) để sau này trả về bản release
        private void SaveSnapshot()
        {
            if (EditorPrefs.HasKey(SnapshotKey)) return;
            var named = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(Target));
            EditorPrefs.SetString(SnapshotKey, string.Join("|", (int)Target, (int)PlayerSettings.GetIl2CppCodeGeneration(named),
                (int)PlayerSettings.GetIl2CppCompilerConfiguration(named), (int)PlayerSettings.Android.targetArchitectures,
                EditorUserBuildSettings.buildAppBundle ? 1 : 0));
        }

        // Trả lại setting đã lưu trước khi áp dụng cấu hình test
        private void RestoreSnapshot()
        {
            var v = EditorPrefs.GetString(SnapshotKey).Split('|').Select(int.Parse).ToArray();
            var named = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup((BuildTarget)v[0]));
            PlayerSettings.SetIl2CppCodeGeneration(named, (Il2CppCodeGeneration)v[1]);
            PlayerSettings.SetIl2CppCompilerConfiguration(named, (Il2CppCompilerConfiguration)v[2]);
            if ((BuildTarget)v[0] == BuildTarget.Android)
            {
                PlayerSettings.Android.targetArchitectures = (AndroidArchitecture)v[3];
                EditorUserBuildSettings.buildAppBundle = v[4] == 1;
            }
            EditorPrefs.DeleteKey(SnapshotKey);
            AssetDatabase.SaveAssets();
            ShowNotification(new GUIContent("Đã khôi phục cấu hình release"));
        }

        #endregion

        #region Lần build gần nhất

        // Tổng thời gian và các bước lâu nhất của lần build trước (đọc Library/LastBuild.buildreport)
        private void DrawLastBuild()
        {
            EditorGUILayout.LabelField("Lần build gần nhất", EditorStyles.boldLabel);
            var report = lastReport;
            if (report == null)
            {
                EditorGUILayout.HelpBox("Chưa có báo cáo build trong project này.", MessageType.None);
                return;
            }
            var s = report.summary;
            EditorGUILayout.LabelField($"{s.platform} - {s.result} - {s.totalTime:hh\\:mm\\:ss} - {s.buildEndedAt.ToLocalTime():dd/MM HH:mm}");
            foreach (var step in report.steps.Where(st => st.depth > 0).OrderByDescending(st => st.duration).Take(8))
                EditorGUILayout.LabelField($"{step.duration:mm\\:ss}", step.name, EditorStyles.wordWrappedLabel);
        }

        #endregion
    }
}
