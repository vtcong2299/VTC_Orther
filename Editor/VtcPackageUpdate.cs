using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Vtcong.Orther.Editor
{
    // Kiểm tra bản mới trên GitHub cho các package VTC đã cài
    internal static class VtcPackageUpdate
    {
        public const string Github = "https://github.com/vtcong2299/";
        private const string AutoKey = "Vtcong.Orther.AutoCheckUpdate";
        private const string LastKey = "Vtcong.Orther.LastUpdateCheck";
        private const string SessionKey = "Vtcong.Orther.UpdateChecked";

        // tên package -> repo trên github.com/vtcong2299
        public static readonly Dictionary<string, string> Repos = new Dictionary<string, string>
        {
            { "com.vtcong.core", "VTC_CORE" },
            { "com.vtcong.singleton", "VTC_Singleton" },
            { "com.vtcong.extensions", "VTC_Extensions" },
            { "com.vtcong.event", "VTC_Event" },
            { "com.vtcong.custombehaviour", "VTC_CustomBehavior" },
            { "com.vtcong.fastpool", "VTC_FastPool" },
            { "com.vtcong.fastsave", "VTC_FastSaveData" },
            { "com.vtcong.fsm", "VTC_FSM" },
            { "com.vtcong.weightedrandomizer", "VTC_WeightedRandomizer" },
            { "com.vtcong.ui", "VTC_UI" },
            { "com.vtcong.mcp", "MCP_Unity" },
            { "com.vtcong.multileg", "VTC_MultiLeg" },
            { "com.vtcong.sheetimporter", "VTC_GoogleSheetImporter" },
            { "com.vtcong.assetbrowser", "VTC_AssetBrowser" },
            { "com.vtcong.pushnoti", "VTC_PushNoti" },
            { "com.vtcong.orther", "VTC_Orther" },
        };

        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        private static readonly Regex VersionRegex = new Regex("\"version\"\\s*:\\s*\"([^\"]+)\"");

        public enum State { Checking, Latest, NewVersion, NewCommit, Pinned, Error }

        public class Entry
        {
            public string Name;
            public string Display;
            public string Installed;
            public string Latest;
            public string Url;
            public string Folder;
            public string LocalHash;
            public string RemoteHash;
            public string Error;
            public PackageSource Source;
            public bool IsDirect;
            public State State;

            public bool IsGit => Source == PackageSource.Git;
            public bool IsLocalRepo => Source == PackageSource.Embedded && Directory.Exists(Path.Combine(Folder, ".git"));
            public bool HasUpdate => State == State.NewVersion || State == State.NewCommit;
            public bool CanUpdate => HasUpdate && (IsGit || IsLocalRepo);
            // package nhúng nằm trong Packages/ nên không gỡ, tránh xoá mất code đang làm
            public bool CanRemove => IsDirect && Source != PackageSource.Embedded;
            public string Page => Url?.Replace(".git", "");
        }

        public static bool AutoCheck
        {
            get => EditorPrefs.GetBool(AutoKey, true);
            set => EditorPrefs.SetBool(AutoKey, value);
        }

        public static string Url(string name) => Github + Repos[name] + ".git";

        [InitializeOnLoadMethod]
        private static void AutoCheckOnLoad()
        {
            if (!AutoCheck || SessionState.GetBool(SessionKey, false)) return;
            SessionState.SetBool(SessionKey, true);
            var today = DateTime.Now.ToString("yyyy-MM-dd");
            if (EditorPrefs.GetString(LastKey, "") == today) return;
            EditorPrefs.SetString(LastKey, today);
            EditorApplication.delayCall += () => Run(Collect(), LogUpdates);
        }

        // ghi log khi có package cần cập nhật (chạy lúc mở Unity)
        private static void LogUpdates(List<Entry> entries)
        {
            var updates = entries.Where(e => e.HasUpdate).ToList();
            if (updates.Count == 0) return;
            var list = string.Join(", ", updates.Select(e => $"{e.Display} {e.Installed} → {e.Latest}"));
            Debug.LogWarning($"<color=cyan><b>[VTC] Có {updates.Count} package VTC cần cập nhật:</b></color> {list}. Mở VTC > Add Package > Check Package Update.");
        }

        // đọc danh sách package VTC đang cài (phải chạy trên main thread)
        public static List<Entry> Collect()
        {
            return PackageInfo.GetAllRegisteredPackages()
                .Where(p => Repos.ContainsKey(p.name) || p.name.StartsWith("com.vtcong."))
                .OrderBy(p => p.displayName)
                .Select(ToEntry)
                .ToList();
        }

        // dựng Entry từ PackageInfo, lấy URL git theo nguồn cài
        private static Entry ToEntry(PackageInfo p)
        {
            var entry = new Entry
            {
                Name = p.name,
                Display = p.displayName,
                Installed = p.version,
                Folder = p.resolvedPath,
                Source = p.source,
                IsDirect = p.isDirectDependency,
                LocalHash = p.git?.hash,
                State = State.Checking,
            };
            int at = p.packageId.IndexOf('@');
            var id = at >= 0 ? p.packageId.Substring(at + 1) : "";
            if (p.source == PackageSource.Git) entry.Url = id;
            else if (Repos.TryGetValue(p.name, out var repo)) entry.Url = Github + repo + ".git";
            else entry.Url = p.repository?.url;
            if (entry.Url != null && entry.Url.Contains("#")) entry.State = State.Pinned;
            return entry;
        }

        // hỏi GitHub ở luồng nền rồi gọi done trên main thread
        public static void Run(List<Entry> entries, Action<List<Entry>> done)
        {
            var task = Task.Run(() => Parallel.ForEach(entries, Fetch));
            void Poll()
            {
                if (!task.IsCompleted) return;
                EditorApplication.update -= Poll;
                done(entries);
            }
            EditorApplication.update += Poll;
        }

        // lấy version mới nhất và hash HEAD của một package
        private static void Fetch(Entry e)
        {
            if (e.State == State.Pinned) return;
            if (string.IsNullOrEmpty(e.Url) || !e.Url.Contains("github.com/"))
            {
                Fail(e, "Không có URL GitHub");
                return;
            }
            var repo = Regex.Replace(e.Url, "\\.git$|[?#].*$", "");
            try
            {
                var raw = repo.Replace("github.com", "raw.githubusercontent.com") + "/HEAD/package.json";
                var json = Http.GetStringAsync(raw).GetAwaiter().GetResult();
                e.Latest = VersionRegex.Match(json).Groups[1].Value;
            }
            catch (Exception ex)
            {
                Fail(e, "Không đọc được package.json (repo riêng tư hoặc mất mạng): " + ex.GetBaseException().Message);
                return;
            }
            if (e.IsGit) e.RemoteHash = Hash(VtcProcess.Run("git", $"ls-remote {e.Url} HEAD", Path.GetTempPath(), 20000));
            else if (e.IsLocalRepo) e.LocalHash = Hash(VtcProcess.Run("git", "rev-parse HEAD", e.Folder, 10000));
            e.State = Compare(e.Latest, e.Installed) > 0 ? State.NewVersion
                : e.IsGit && e.RemoteHash != null && e.LocalHash != null && e.RemoteHash != e.LocalHash ? State.NewCommit
                : State.Latest;
        }

        private static void Fail(Entry e, string message)
        {
            e.Error = message;
            e.State = State.Error;
        }

        // 40 ký tự đầu của output git là hash, lỗi thì null
        private static string Hash((int exit, string log) result) =>
            result.exit == 0 && result.log.Length >= 40 ? result.log.Substring(0, 40) : null;

        // so sánh semver, bỏ phần -preview / +build
        public static int Compare(string a, string b)
        {
            Version.TryParse(Regex.Replace(a ?? "0", "[-+].*$", ""), out var va);
            Version.TryParse(Regex.Replace(b ?? "0", "[-+].*$", ""), out var vb);
            return (va ?? new Version(0, 0)).CompareTo(vb ?? new Version(0, 0));
        }

        // cài lại các package git từ URL để Package Manager lấy commit mới nhất
        public static void UpdateGit(IEnumerable<Entry> entries)
        {
            var urls = entries.Where(e => e.IsGit && e.HasUpdate).Select(e => e.Url).ToArray();
            if (urls.Length == 0) return;
            Client.AddAndRemove(urls);
            Debug.Log("<color=cyan>[VTC] Đang cập nhật:</color> " + string.Join(", ", urls));
        }

        // các package khác đang khai báo cần package này trong package.json
        public static List<Entry> Dependents(Entry e, IEnumerable<Entry> entries)
        {
            return entries.Where(o => o != e && File.ReadAllText(Path.Combine(o.Folder, "package.json")).Contains("\"" + e.Name + "\"")).ToList();
        }

        // gỡ package khỏi manifest.json, xong thì gọi done
        public static void Remove(Entry e, Action done)
        {
            var request = Client.Remove(e.Name);
            void Poll()
            {
                if (!request.IsCompleted) return;
                EditorApplication.update -= Poll;
                if (request.Status == StatusCode.Success) Debug.Log("<color=cyan>[VTC] Đã gỡ:</color> " + e.Name);
                else Debug.LogError($"[VTC] Không gỡ được {e.Name}: {request.Error?.message}");
                done();
            }
            EditorApplication.update += Poll;
        }

        // git pull --ff-only cho package nhúng là repo git (máy làm package)
        public static string Pull(Entry e)
        {
            var result = VtcProcess.Run("git", "pull --ff-only", e.Folder, 60000);
            if (result.exit == 0) Client.Resolve();
            return result.log;
        }
    }

    internal sealed class VtcPackageUpdateWindow : EditorWindow
    {
        private List<VtcPackageUpdate.Entry> _entries = new List<VtcPackageUpdate.Entry>();
        private bool _checking;
        private bool _removing;
        private Vector2 _scroll;

        [MenuItem(VtcPackageMenu.Root + "Check Package Update", priority = 95)]
        private static void Open() => GetWindow<VtcPackageUpdateWindow>().Show();

        private void OnEnable()
        {
            titleContent = new GUIContent("VTC Update");
            minSize = new Vector2(610, 220);
            Check();
        }

        // đọc lại danh sách và hỏi GitHub
        private void Check()
        {
            _entries = VtcPackageUpdate.Collect();
            _checking = true;
            VtcPackageUpdate.Run(_entries, _ =>
            {
                _checking = false;
                Repaint();
            });
        }

        private void OnGUI()
        {
            DrawToolbar();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var e in _entries) DrawRow(e);
            if (_entries.Count == 0) EditorGUILayout.HelpBox("Project chưa cài package VTC nào. Cài ở VTC > Add Package.", MessageType.Info);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox("Package cài từ git: bấm Cập nhật để Package Manager lấy commit mới nhất. Package nhúng trong Packages/ là repo git: Pull. Package ghim #tag thì sửa tag trong manifest.json.", MessageType.None);
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                using (new EditorGUI.DisabledScope(_checking || _removing))
                {
                    if (GUILayout.Button(_checking ? "Đang kiểm tra..." : "Kiểm tra lại", EditorStyles.toolbarButton, GUILayout.Width(110))) Check();
                    var gitUpdates = _entries.Count(e => e.IsGit && e.HasUpdate);
                    using (new EditorGUI.DisabledScope(gitUpdates == 0))
                    {
                        if (GUILayout.Button($"Cập nhật tất cả ({gitUpdates})", EditorStyles.toolbarButton, GUILayout.Width(140))) VtcPackageUpdate.UpdateGit(_entries);
                    }
                }
                GUILayout.FlexibleSpace();
                VtcPackageUpdate.AutoCheck = GUILayout.Toggle(VtcPackageUpdate.AutoCheck, "Tự kiểm tra khi mở Unity (1 lần/ngày)", EditorStyles.toolbarButton);
            }
        }

        private void DrawRow(VtcPackageUpdate.Entry e)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUILayout.Label(new GUIContent(e.Display, e.Name + "\n" + e.Url), EditorStyles.boldLabel, GUILayout.Width(180));
                GUILayout.Label(e.Installed, GUILayout.Width(60));
                GUILayout.Label("→", GUILayout.Width(16));
                GUILayout.Label(e.Latest ?? "?", GUILayout.Width(60));
                var old = GUI.contentColor;
                GUI.contentColor = Color(e.State);
                GUILayout.Label(new GUIContent(Status(e), e.Error), GUILayout.ExpandWidth(true));
                GUI.contentColor = old;
                DrawAction(e);
                DrawRemove(e);
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(e.Page)))
                {
                    if (GUILayout.Button("Trang", GUILayout.Width(50))) Application.OpenURL(e.Page);
                }
            }
        }

        // nút cập nhật theo nguồn cài
        private void DrawAction(VtcPackageUpdate.Entry e)
        {
            using (new EditorGUI.DisabledScope(!e.CanUpdate || _checking || _removing))
            {
                if (!GUILayout.Button(e.IsLocalRepo ? "Pull" : "Cập nhật", GUILayout.Width(70))) return;
                if (e.IsGit)
                {
                    VtcPackageUpdate.UpdateGit(new[] { e });
                    return;
                }
                Debug.Log($"[VTC] git pull {e.Name}:\n{VtcPackageUpdate.Pull(e)}");
                Check();
            }
        }

        // nút gỡ, hỏi lại và báo package nào đang cần nó
        private void DrawRemove(VtcPackageUpdate.Entry e)
        {
            using (new EditorGUI.DisabledScope(!e.CanRemove || _checking || _removing))
            {
                var tip = e.CanRemove ? "Gỡ khỏi manifest.json" : "Package nhúng trong Packages/ hoặc do package khác kéo về, không gỡ ở đây";
                if (!GUILayout.Button(new GUIContent("Gỡ", tip), GUILayout.Width(40))) return;
            }
            var message = $"Gỡ {e.Display} ({e.Name}) khỏi project? Code đang dùng package này sẽ báo lỗi.";
            var dependents = VtcPackageUpdate.Dependents(e, _entries);
            if (dependents.Count > 0) message += "\n\nĐang được cần bởi: " + string.Join(", ", dependents.Select(d => d.Display)) + ". Gỡ có thể gây lỗi hoặc bị tự cài lại.";
            if (EditorUtility.DisplayDialog("Gỡ package", message, "Gỡ", "Huỷ"))
            {
                _removing = true;
                VtcPackageUpdate.Remove(e, () =>
                {
                    _removing = false;
                    if (this) Check();
                });
            }
            GUIUtility.ExitGUI();
        }

        private static string Status(VtcPackageUpdate.Entry e)
        {
            switch (e.State)
            {
                case VtcPackageUpdate.State.Checking: return "Đang kiểm tra...";
                case VtcPackageUpdate.State.NewVersion: return e.CanUpdate ? "Có bản mới" : "Có bản mới (cập nhật tay)";
                case VtcPackageUpdate.State.NewCommit: return "Có commit mới";
                case VtcPackageUpdate.State.Pinned: return "Ghim tag, sửa trong manifest";
                case VtcPackageUpdate.State.Error: return "Lỗi (rê chuột để xem)";
                default: return "Mới nhất";
            }
        }

        private static Color Color(VtcPackageUpdate.State state)
        {
            switch (state)
            {
                case VtcPackageUpdate.State.NewVersion:
                case VtcPackageUpdate.State.NewCommit: return new Color(0.4f, 0.85f, 1f);
                case VtcPackageUpdate.State.Error: return new Color(1f, 0.55f, 0.4f);
                case VtcPackageUpdate.State.Latest: return new Color(0.5f, 0.9f, 0.5f);
                default: return UnityEngine.Color.gray;
            }
        }
    }
}
