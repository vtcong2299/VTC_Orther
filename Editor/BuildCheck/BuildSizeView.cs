using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
#if ODIN_INSPECTOR
using Sirenix.Utilities.Editor;
#endif

namespace Vtcong.Orther.Editor
{
    // Phần size của cửa sổ Build Check: ô size nổi bật, các phần trong APK, danh sách asset lọc và thu gọn được
    [Serializable]
    internal class BuildSizeView
    {
        private const int PageSize = 30;
        private const long Mb = 1024 * 1024;
        private static readonly long[] MinSizes = { 0, 100 * 1024, 500 * 1024, Mb, 5 * Mb, 10 * Mb };
        private static readonly string[] MinSizeNames = { "Mọi size", "≥ 100 KB", "≥ 500 KB", "≥ 1 MB", "≥ 5 MB", "≥ 10 MB" };
        private static readonly string[] SortNames = { "Nặng trước", "Nhẹ trước", "Theo tên" };
        private static readonly Color Green = new Color(0.37f, 0.83f, 0.55f), Orange = new Color(1f, 0.72f, 0.3f), Red = new Color(1f, 0.42f, 0.37f), Gray = new Color(0.7f, 0.7f, 0.7f);

        [SerializeField] private string search = "";
        [SerializeField] private int minSize, sort;
        [SerializeField] private bool onlyHints, showParts = true;
        [SerializeField] private List<string> opened = new List<string>();

        private readonly Dictionary<string, int> shown = new Dictionary<string, int>();
        private List<Group> groups;
        private GUIStyle bigLabel, sizeLabel;

        private class Group
        {
            public string Name;
            public List<SizeItem> Items;
            public long Size;
        }

        public SizeEstimate Result { get; private set; }

        // Tính lại size, trả false nếu người dùng huỷ
        public bool Check()
        {
            var result = BuildSize.Run();
            if (result == null) return false;
            Result = result;
            groups = null;
            return true;
        }

        // Vẽ toàn bộ phần size
        public void Draw(EditorWindow window, BuildTarget target)
        {
            bigLabel ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 22, fixedHeight = 30, alignment = TextAnchor.MiddleLeft };
            sizeLabel ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleRight };

            bool active = target == EditorUserBuildSettings.activeBuildTarget;
            var kind = BuildBaseline.KindOf(target);
            EditorGUILayout.LabelField($"Size {kind} khi build", EditorStyles.boldLabel);
            BuildSize.LimitMb = EditorGUILayout.DelayedIntField("Cảnh báo khi vượt (MB)", BuildSize.LimitMb);
            using (new EditorGUI.DisabledScope(!active))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button($"Check size {kind}", GUILayout.Height(26))) EditorApplication.delayCall += () =>
                {
                    Check();
                    window.Repaint();
                };
                if (GUILayout.Button(new GUIContent("Build thử đo size thật", "Build thật vào thư mục tạm với setting hiện tại, đọc size rồi xoá"), GUILayout.Height(26))) EditorApplication.delayCall += () => TestBuild(window, kind);
            }
            if (!active)
            {
                EditorGUILayout.HelpBox($"Asset chỉ được import cho platform đang active ({EditorUserBuildSettings.activeBuildTarget}). Switch Platform sang {target} để tính size.", MessageType.Info);
                return;
            }
            if (Result == null || Result.Target != target) return;

            DrawTotal();
            DrawParts();
            DrawFilter();
            foreach (var group in groups) DrawGroup(group);
            if (groups.Count == 0) EditorGUILayout.HelpBox("Không có asset nào khớp bộ lọc.", MessageType.None);
        }

        // Hỏi rồi build thử, đọc size file thật và xoá file đó
        private void TestBuild(EditorWindow window, string kind)
        {
            if (!EditorUtility.DisplayDialog("Build thử", $"Build thật một {kind} với setting hiện tại để lấy size chính xác. Unity sẽ bận vài phút, lần đầu có thể lâu hơn. File build được xoá sau khi đo.", "Build thử", "Huỷ")) return;
            var report = BuildBaseline.TestBuild(EditorUserBuildSettings.development);
            // lỗi trước khi bắt đầu build thì BuildPlayer trả về null
            if (report == null || report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("[VTC Build Check] Build thử không thành công, xem lỗi phía trên trong Console.");
                return;
            }
            var items = BuildSize.Scan(report.summary.platform);
            if (items != null) BuildBaseline.Capture(report, items);
            BuildBaseline.DeleteTestBuild();
            Check();
            window.Repaint();
        }

        // Ô size nổi bật: xanh dưới 80% ngưỡng, cam gần ngưỡng, đỏ vượt ngưỡng
        private void DrawTotal()
        {
            var b = Result.Baseline;
            var guess = Result.Guess;
            float limit = BuildSize.LimitMb * Mb;
            float used = (guess?.High ?? Result.Total) / limit;
            // chưa có lần build làm chuẩn: số này chỉ là phần asset, chưa kết luận được đạt ngưỡng hay không
            var color = guess != null ? guess.Low > limit ? Red : used > 1f ? Orange : Green
                : used > 1f ? Red : b == null ? Gray : used > 0.8f ? Orange : Green;

            var rect = EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUI.DrawRect(rect, new Color(color.r, color.g, color.b, 0.12f));
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 5, rect.height), color);
            bigLabel.normal.textColor = color;
            bool exact = b != null && Result.Changed == 0 && b.UnknownChanges == 0;
            GUILayout.Label(guess != null ? $"  {BuildBaseline.KindOf(Result.Target)} khoảng {BuildSize.FormatRange(guess.Low, guess.High)}" : b == null ? "  Chưa biết size " + BuildBaseline.KindOf(Result.Target) : $"  {b.Kind} {(exact ? "=" : "≈")} {BuildSize.Format(Result.Total)}", bigLabel);

            var bar = GUILayoutUtility.GetRect(10, 6, GUILayout.ExpandWidth(true));
            bar.xMin += 8;
            EditorGUI.DrawRect(bar, new Color(0.5f, 0.5f, 0.5f, 0.3f));
            EditorGUI.DrawRect(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(used), bar.height), color);

            var note = $"{used * 100:0}% ngưỡng {BuildSize.LimitMb} MB" + (used > 1f ? $", vượt {BuildSize.Format(Result.Total - BuildSize.LimitMb * Mb)}" : "");
            if (guess != null)
            {
                note = guess.Low > limit ? $"Chắc chắn vượt ngưỡng {BuildSize.LimitMb} MB." : used > 1f ? $"Có thể vượt ngưỡng {BuildSize.LimitMb} MB." : $"Nằm trong ngưỡng {BuildSize.LimitMb} MB.";
                note += "\nĐoán trước vì project chưa có lần build nào làm chuẩn. Build một lần, hoặc bấm Build thử đo size thật, để có số chính xác.";
            }
            else if (b == null) note = $"Riêng asset khoảng {BuildSize.Format(Result.Total)}, chưa gồm code và engine.\nBấm Build thử đo size thật một lần, từ đó Check size sẽ ra size cả file.";
            else
            {
                note += $"\nLần build {b.BuiltAt:dd/MM HH:mm} ({b.Name}): {BuildSize.Format(b.PackageSize)}";
                note += Result.Changed == 0 ? ", asset không đổi từ đó." : $", {Result.Changed} asset đổi từ đó: {(Result.Delta >= 0 ? "+" : "")}{BuildSize.Format(Result.Delta)}.";
                if (b.UnknownChanges > 0) note += $"\n{b.UnknownChanges} asset đã sửa sau lần build đó nhưng trước lần check đầu, chưa tính được. Build thử để có số đúng.";
            }
            EditorGUILayout.LabelField(note, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }

        // Size thật từng phần trong file của lần build trước
        private void DrawParts()
        {
            var b = Result.Baseline;
            if (Result.Guess != null)
            {
                if (BeginFold("Đoán trước từng phần", ref showParts))
                    foreach (var part in Result.Guess.Parts) EditorGUILayout.LabelField(part.Name, BuildSize.FormatRange(part.Low, part.High), sizeLabel);
                EndFold();
                return;
            }
            if (b == null || b.Parts.Count == 0) return;
            if (BeginFold($"Trong {b.Kind} của lần build trước", ref showParts))
                foreach (var part in b.Parts) DrawBar(part.Name, part.Size, b.PackageSize);
            EndFold();
        }

        // Một dòng tên, thanh tỉ lệ và size
        private void DrawBar(string name, long size, long total)
        {
            var rect = EditorGUILayout.GetControlRect();
            float share = total > 0 ? Mathf.Clamp01(size / (float)total) : 0f;
            GUI.Label(new Rect(rect.x, rect.y, 190, rect.height), name);
            var bar = new Rect(rect.x + 195, rect.y + 5, Mathf.Max(0, rect.width - 325), rect.height - 10);
            EditorGUI.DrawRect(bar, new Color(0.5f, 0.5f, 0.5f, 0.2f));
            EditorGUI.DrawRect(new Rect(bar.x, bar.y, bar.width * share, bar.height), new Color(0.35f, 0.65f, 1f, 0.8f));
            GUI.Label(new Rect(rect.xMax - 125, rect.y, 125, rect.height), $"{BuildSize.Format(size)}  ({share * 100:0}%)", sizeLabel);
        }

        // Ô tìm tên, lọc size, sắp xếp; đổi bộ lọc thì gom lại danh sách
        private void DrawFilter()
        {
            EditorGUILayout.Space(4);
            EditorGUI.BeginChangeCheck();
            using (new EditorGUILayout.HorizontalScope())
            {
                search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
                minSize = EditorGUILayout.Popup(minSize, MinSizeNames, GUILayout.Width(90));
                sort = EditorGUILayout.Popup(sort, SortNames, GUILayout.Width(95));
            }
            onlyHints = EditorGUILayout.ToggleLeft("Chỉ hiện asset có gợi ý tối ưu", onlyHints);
            if (EditorGUI.EndChangeCheck()) groups = null;
            if (groups != null) return;

            shown.Clear();
            var items = Result.Items.Where(i => i.Size >= MinSizes[minSize] && (!onlyHints || !string.IsNullOrEmpty(i.Hint))
                                                && (string.IsNullOrEmpty(search) || i.Path.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0));
            items = sort == 0 ? items.OrderByDescending(i => i.Size) : sort == 1 ? items.OrderBy(i => i.Size) : items.OrderBy(i => Path.GetFileName(i.Path));
            groups = items.GroupBy(i => i.Category).Select(g => new Group { Name = g.Key, Items = g.ToList(), Size = g.Sum(i => i.Size) }).OrderByDescending(g => g.Size).ToList();
        }

        // Một loại asset, bấm tiêu đề để mở hoặc thu gọn
        private void DrawGroup(Group group)
        {
            bool open = opened.Contains(group.Name);
            bool was = open;
            if (BeginFold($"{group.Name}   {BuildSize.Format(group.Size)}   ({group.Items.Count} file)", ref open))
            {
                if (!shown.TryGetValue(group.Name, out var count)) count = PageSize;
                foreach (var item in group.Items.Take(count)) DrawItem(item);
                if (group.Items.Count > count && GUILayout.Button($"Hiện thêm ({group.Items.Count - count} file nữa)")) shown[group.Name] = count + PageSize * 2;
            }
            EndFold();
            if (open == was) return;
            if (open) opened.Add(group.Name);
            else opened.Remove(group.Name);
        }

        // Một asset kèm gợi ý, size tô đỏ từ 5 MB và cam từ 1 MB, bấm Chọn để mở trong Inspector
        private void DrawItem(SizeItem item)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                var old = GUI.contentColor;
                if (item.Size >= Mb) GUI.contentColor = item.Size >= 5 * Mb ? Red : Orange;
                GUILayout.Label(new GUIContent((item.Real ? "" : "≈ ") + BuildSize.Format(item.Size), item.Real ? "Size thật trong lần build trước, chưa nén vào APK/AAB" : "Size ước lượng, chưa nén vào APK/AAB"), sizeLabel, GUILayout.Width(76));
                GUI.contentColor = old;
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.LabelField(new GUIContent(Path.GetFileName(item.Path), item.Path), EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(Path.GetDirectoryName(item.Path)?.Replace('\\', '/'), EditorStyles.miniLabel);
                    if (!string.IsNullOrEmpty(item.Hint)) EditorGUILayout.LabelField(item.Hint, EditorStyles.wordWrappedMiniLabel);
                }
                if (!GUILayout.Button("Chọn", GUILayout.Width(48))) return;
                var asset = AssetDatabase.LoadMainAssetAtPath(item.Path);
                if (!asset) return;
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
            }
        }

        // Mở khung thu gọn được, project có Odin thì dùng khung của Odin
        private static bool BeginFold(string title, ref bool open)
        {
#if ODIN_INSPECTOR
            SirenixEditorGUI.BeginBox();
            SirenixEditorGUI.BeginBoxHeader();
            open = SirenixEditorGUI.Foldout(open, title);
            SirenixEditorGUI.EndBoxHeader();
#else
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            open = EditorGUILayout.Foldout(open, title, true);
#endif
            return open;
        }

        // Đóng khung thu gọn
        private static void EndFold()
        {
#if ODIN_INSPECTOR
            SirenixEditorGUI.EndBox();
#else
            EditorGUILayout.EndVertical();
#endif
        }
    }
}
