using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Editor
{
    // Inspector của LoopScroll: chọn bố cục, xem trước ghim trên, 5 tab
    [CustomEditor(typeof(LoopScroll))]
    [CanEditMultipleObjects]
    internal sealed partial class LoopScrollEditor : UnityEditor.Editor
    {
        private const string TabKey = "Vtcong.Scroll.Tab";
        private const float PreviewHeight = 180f;
        private const float NarrowWidth = 400f;

        private static readonly string[] TabNames = { "Items", "Layout", "Scroll", "Animation", "Advanced" };
        private static readonly string[] LayoutNames = { "List", "Grid", "Staggered" };
        private static readonly GUIContent[] DirectionButtons =
        {
            new GUIContent("↓", "Top To Bottom: item đầu ở trên"),
            new GUIContent("↑", "Bottom To Top: item đầu ở dưới"),
            new GUIContent("→", "Left To Right: item đầu ở bên trái"),
            new GUIContent("←", "Right To Left: item đầu ở bên phải")
        };
        private static readonly GUIContent[] GridStartButtons =
        {
            new GUIContent("↖", "Top Left"), new GUIContent("↑", "Top Center"), new GUIContent("↗", "Top Right"),
            new GUIContent("←", "Middle Left"), new GUIContent("•", "Center"), new GUIContent("→", "Middle Right"),
            new GUIContent("↙", "Bottom Left"), new GUIContent("↓", "Bottom Center"), new GUIContent("↘", "Bottom Right")
        };

        private static GUIStyle _previewLabel;

        // chữ số trắng giữa ô xem trước
        private static GUIStyle PreviewLabel => _previewLabel ??= new GUIStyle(EditorStyles.miniLabel)
        {
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };

        private readonly List<ScrollIssue> _issues = new List<ScrollIssue>();
        private readonly List<Rect> _previewRects = new List<Rect>(64);

        // dừng animation xem trước khi đóng Inspector
        private void OnDisable() => StopDemo();

        // vẽ toàn bộ Inspector
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            // chỉ kiểm tra lại ở sự kiện Layout để số control không đổi giữa chừng
            if (Event.current.type == EventType.Layout) CollectIssues();

            DrawLayoutPicker();
            DrawPreview();
            DrawStatus();

            int tab = DrawTabs();
            DrawIssues((ScrollTab)tab);

            switch ((ScrollTab)tab)
            {
                case ScrollTab.Items: DrawItemsTab(); break;
                case ScrollTab.Layout: DrawLayoutTab(); break;
                case ScrollTab.Scroll: DrawScrollTab(); break;
                case ScrollTab.Animation: DrawAnimationTab(); break;
                case ScrollTab.Advanced: DrawAdvancedTab(); break;
                default: throw new System.ArgumentOutOfRangeException(nameof(tab), tab, null);
            }

            if (serializedObject.ApplyModifiedProperties()) RebuildInPlayMode();
        }

        // tìm property theo tên field
        private SerializedProperty Prop(string name) => serializedObject.FindProperty(name);

        // vẽ property với nhãn và tooltip tùy chọn
        private void Field(string name, string label = null, string tooltip = null)
        {
            var property = Prop(name);
            if (label == null) EditorGUILayout.PropertyField(property, new GUIContent(property.displayName, tooltip ?? property.tooltip), true);
            else EditorGUILayout.PropertyField(property, new GUIContent(label, tooltip), true);
        }

        // áp thay đổi vào danh sách đang chạy
        private void RebuildInPlayMode()
        {
            if (!Application.isPlaying) return;

            foreach (var item in targets)
                if (item is LoopScroll scroll && scroll && scroll.IsInitialized) scroll.Rebuild();
        }

        // gom vấn đề của mọi object đang chọn
        private void CollectIssues()
        {
            _issues.Clear();
            foreach (var item in targets)
            {
                var found = ScrollValidator.Validate((LoopScroll)item);
                if (targets.Length > 1)
                    foreach (var issue in found) issue.Message = $"{item.name}: {issue.Message}";
                _issues.AddRange(found);
            }
        }

        // ba nút chọn List, Grid, Staggered
        private void DrawLayoutPicker()
        {
            var layout = Prop(ScrollProps.Layout);
            var rect = EditorGUILayout.GetControlRect(false, 26f);
            EditorGUI.BeginProperty(rect, GUIContent.none, layout);

            EditorGUI.BeginChangeCheck();
            int picked = GUI.Toolbar(rect, layout.hasMultipleDifferentValues ? -1 : layout.intValue, LayoutNames);
            if (EditorGUI.EndChangeCheck()) layout.intValue = picked;
            EditorGUI.EndProperty();
        }

        // sơ đồ xếp item theo cấu hình hiện tại
        private void DrawPreview()
        {
            var area = GUILayoutUtility.GetRect(10f, PreviewHeight, GUILayout.ExpandWidth(true));
            int count = SessionState.GetInt(ScrollScenePreview.CountKey, ScrollScenePreview.DefaultCount);

            if (Event.current.type == EventType.Repaint)
            {
                DrawSchematic(area, (LoopScroll)target, count);
            }

            EditorGUI.BeginChangeCheck();
            count = EditorGUILayout.IntSlider(new GUIContent("Fake item count", "Số item giả để xem trước, không lưu vào component"), count, 0, 60);
            if (EditorGUI.EndChangeCheck())
            {
                SessionState.SetInt(ScrollScenePreview.CountKey, count);
                SceneView.RepaintAll();
            }
        }

        // vẽ khung nhìn và các item nằm trong đó
        private void DrawSchematic(Rect area, LoopScroll scroll, int count)
        {
            Vector2 viewSize = ScrollPreviewGeometry.Build(scroll, count, _previewRects);
            EditorGUI.DrawRect(area, new Color(0f, 0f, 0f, 0.15f));

            float scale = Mathf.Min((area.width - 8f) / viewSize.x, (area.height - 8f) / viewSize.y);
            var view = new Rect(0f, 0f, viewSize.x * scale, viewSize.y * scale) { center = area.center };
            EditorGUI.DrawRect(view, new Color(0.12f, 0.12f, 0.12f, 1f));

            GUI.BeginClip(view);
            for (int i = 0; i < _previewRects.Count; i++)
            {
                var item = _previewRects[i];
                var box = new Rect(item.x * scale, item.y * scale, Mathf.Max(2f, item.width * scale), Mathf.Max(2f, item.height * scale));
                if (box.yMax < 0f || box.xMax < 0f || box.y > view.height || box.x > view.width) continue;

                EditorGUI.DrawRect(box, new Color(0.27f, 0.45f, 0.72f, 1f));
                EditorGUI.DrawRect(new Rect(box.x, box.y, box.width, 1f), new Color(1f, 1f, 1f, 0.35f));
                if (box.width >= 14f && box.height >= 12f) GUI.Label(box, i.ToString(), PreviewLabel);
            }

            GUI.EndClip();
        }

        // dòng tổng kết và nút Fix tất cả
        private void DrawStatus()
        {
            int fixable = 0;
            int count = 0;
            bool error = false;
            foreach (var issue in _issues)
            {
                if (issue.Fix != null && !issue.SkipInFixAll) fixable++;
                if (issue.Severity == MessageType.Error) error = true;
                if (issue.Severity != MessageType.Info) count++;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                var old = GUI.color;
                GUI.color = error ? new Color(1f, 0.45f, 0.45f) : count > 0 ? new Color(1f, 0.8f, 0.3f) : new Color(0.45f, 0.85f, 0.5f);
                GUILayout.Label("●", GUILayout.Width(16f));
                GUI.color = old;

                GUILayout.Label(count == 0 ? "Setup hợp lệ, sẵn sàng Bind" : $"{count} vấn đề cần xem", EditorStyles.wordWrappedLabel);
                if (fixable > 1 && GUILayout.Button("Fix tất cả", GUILayout.Width(80f))) FixAll();
            }
        }

        // thanh tab kèm số vấn đề, nhớ tab đang mở
        private int DrawTabs()
        {
            var names = new string[TabNames.Length];
            for (int i = 0; i < names.Length; i++)
            {
                int count = 0;
                foreach (var issue in _issues)
                    if ((int)issue.Tab == i) count++;
                names[i] = count > 0 ? $"{TabNames[i]} ({count})" : TabNames[i];
            }

            int tab = Mathf.Clamp(SessionState.GetInt(TabKey, 0), 0, TabNames.Length - 1);
            // Inspector hẹp thì xếp tab thành hai hàng để không cắt chữ
            bool narrow = EditorGUIUtility.currentViewWidth < NarrowWidth;
            var rect = EditorGUILayout.GetControlRect(false, narrow ? 44f : 22f);
            int picked = narrow ? GUI.SelectionGrid(rect, tab, names, 3) : GUI.Toolbar(rect, tab, names);
            if (picked != tab)
            {
                SessionState.SetInt(TabKey, picked);
                GUI.FocusControl(null);
                StopDemo();
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.Space(4f);
            return tab;
        }

        // hộp lỗi của tab đang mở, kèm nút Fix
        private void DrawIssues(ScrollTab tab)
        {
            foreach (var issue in _issues)
            {
                if (issue.Tab != tab) continue;

                EditorGUILayout.HelpBox(issue.Message, issue.Severity);
                if (issue.Fix == null) continue;

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button(issue.FixLabel, GUILayout.MinWidth(120f))) RunFix(issue);
                }
            }
        }

        // chạy một Fix rồi vẽ lại từ đầu
        private void RunFix(ScrollIssue issue)
        {
            serializedObject.ApplyModifiedProperties();
            issue.Fix();
            serializedObject.Update();
            RebuildInPlayMode();
            GUIUtility.ExitGUI();
        }

        // chạy lần lượt các Fix không cần hỏi, gom thành một bước Undo
        private void FixAll()
        {
            serializedObject.ApplyModifiedProperties();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();

            foreach (var item in targets)
            {
                // kiểm tra lại sau mỗi lần sửa vì một Fix có thể làm đổi danh sách lỗi
                for (int pass = 0; pass < 10; pass++)
                {
                    var next = ScrollValidator.Validate((LoopScroll)item).Find(i => i.Fix != null && !i.SkipInFixAll);
                    if (next == null) break;
                    next.Fix();
                }
            }

            Undo.CollapseUndoOperations(group);
            serializedObject.Update();
            RebuildInPlayMode();
            GUIUtility.ExitGUI();
        }

        // tab Items: danh sách prefab và ô thả nhiều prefab
        private void DrawItemsTab()
        {
            var items = Prop(ScrollProps.Items);
            var layout = Prop(ScrollProps.Layout);

            if (targets.Length > 1) EditorGUILayout.PropertyField(items, true);
            else
                for (int i = 0; i < items.arraySize; i++)
                    if (DrawItem(items, i, (ScrollLayout)layout.intValue)) break;

            DrawDropArea();

            if (GUILayout.Button(new GUIContent("Add Item", "Thêm một ô trống rồi chọn prefab"))) AddEmptyItem(items);

            EditorGUILayout.HelpBox("Nhiều prefab: chọn prefab cho từng dữ liệu bằng tham số getPrefab khi Bind.", MessageType.None);
        }

        // một phần tử item, trả true nếu vừa bị xóa
        private bool DrawItem(SerializedProperty items, int index, ScrollLayout layout)
        {
            var element = items.GetArrayElementAtIndex(index);
            var prefab = element.FindPropertyRelative(ScrollProps.ItemPrefab);
            bool removed = false;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PropertyField(prefab, new GUIContent($"Prefab {index}"));
                    if (GUILayout.Button(new GUIContent("✕", "Bỏ khỏi danh sách"), GUILayout.Width(24f))) removed = true;
                }

                if (!removed)
                {
                    EditorGUI.indentLevel++;
                    element.isExpanded = EditorGUILayout.Foldout(element.isExpanded, "Options", true);
                    if (element.isExpanded) DrawItemOptions(element, layout);
                    EditorGUI.indentLevel--;
                }
            }

            if (removed) items.DeleteArrayElementAtIndex(index);
            return removed;
        }

        // thông số riêng của một prefab, chỉ hiện cái bố cục đang dùng
        private static void DrawItemOptions(SerializedProperty element, ScrollLayout layout)
        {
            if (layout != ScrollLayout.Grid)
                EditorGUILayout.PropertyField(element.FindPropertyRelative(ScrollProps.ItemSpacing), new GUIContent("Spacing", "Khoảng hở sau item này (px)"));
            if (layout == ScrollLayout.List)
                EditorGUILayout.PropertyField(element.FindPropertyRelative(ScrollProps.ItemCrossOffset), new GUIContent("Cross Offset", "Dịch item theo trục vuông góc với hướng cuộn (px)"));

            EditorGUILayout.PropertyField(element.FindPropertyRelative(ScrollProps.ItemPreload), new GUIContent("Preload", "Số item tạo sẵn trong pool lúc khởi tạo"));
        }

        // vùng kéo thả một hoặc nhiều prefab
        private void DrawDropArea()
        {
            var area = GUILayoutUtility.GetRect(10f, 44f, GUILayout.ExpandWidth(true));
            GUI.Box(area, "Kéo thả một hoặc nhiều prefab item vào đây", new GUIStyle(EditorStyles.helpBox) { alignment = TextAnchor.MiddleCenter, wordWrap = true });

            var current = Event.current;
            if (current.type != EventType.DragUpdated && current.type != EventType.DragPerform) return;
            if (!area.Contains(current.mousePosition)) return;

            var prefabs = new List<GameObject>();
            foreach (var dragged in DragAndDrop.objectReferences)
                if (dragged is GameObject go && go.transform is RectTransform) prefabs.Add(go);

            DragAndDrop.visualMode = prefabs.Count > 0 ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            if (current.type == EventType.DragPerform && prefabs.Count > 0)
            {
                DragAndDrop.AcceptDrag();
                AddPrefabs(prefabs);
            }

            current.Use();
        }

        // thêm prefab vào mọi object đang chọn, bỏ qua cái đã có
        private void AddPrefabs(List<GameObject> prefabs)
        {
            serializedObject.ApplyModifiedProperties();

            foreach (var item in targets)
            {
                using (var so = new SerializedObject(item))
                {
                    var items = so.FindProperty(ScrollProps.Items);
                    foreach (var prefab in prefabs) AddPrefab(items, prefab);
                    so.ApplyModifiedProperties();
                }
            }

            serializedObject.Update();
            RebuildInPlayMode();
            GUIUtility.ExitGUI();
        }

        // thêm một ô trống với giá trị mặc định
        private static void AddEmptyItem(SerializedProperty items)
        {
            items.arraySize++;
            var element = items.GetArrayElementAtIndex(items.arraySize - 1);
            element.FindPropertyRelative(ScrollProps.ItemPrefab).objectReferenceValue = null;
            element.FindPropertyRelative(ScrollProps.ItemSpacing).floatValue = 8f;
            element.FindPropertyRelative(ScrollProps.ItemCrossOffset).floatValue = 0f;
            element.FindPropertyRelative(ScrollProps.ItemPreload).intValue = 0;
        }

        // lấp phần tử trống trước, hết thì thêm mới với giá trị mặc định
        private static void AddPrefab(SerializedProperty items, GameObject prefab)
        {
            int empty = -1;
            for (int i = 0; i < items.arraySize; i++)
            {
                var existing = items.GetArrayElementAtIndex(i).FindPropertyRelative(ScrollProps.ItemPrefab).objectReferenceValue;
                if (existing == prefab) return;
                if (!existing && empty < 0) empty = i;
            }

            if (empty < 0)
            {
                AddEmptyItem(items);
                empty = items.arraySize - 1;
            }

            items.GetArrayElementAtIndex(empty).FindPropertyRelative(ScrollProps.ItemPrefab).objectReferenceValue = prefab;
        }

        // tab Layout: chỉ hiện field của kiểu đang chọn
        private void DrawLayoutTab()
        {
            var layout = Prop(ScrollProps.Layout);
            if (layout.hasMultipleDifferentValues)
            {
                EditorGUILayout.HelpBox("Các object đang chọn khác Layout. Chọn một Layout ở trên để sửa chung.", MessageType.Info);
                return;
            }

            switch ((ScrollLayout)layout.intValue)
            {
                case ScrollLayout.List:
                    DrawDirection();
                    DrawEndPaddings();
                    EditorGUILayout.HelpBox("Khoảng cách giữa các item đặt riêng cho từng prefab ở tab Items.", MessageType.None);
                    break;
                case ScrollLayout.Grid:
                    DrawGrid();
                    break;
                case ScrollLayout.Staggered:
                    DrawStaggered();
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(layout), layout.intValue, null);
            }
        }

        // 4 nút mũi tên chọn hướng
        private void DrawDirection()
        {
            var direction = Prop(ScrollProps.Direction);
            var rect = EditorGUILayout.GetControlRect(false, 24f);
            var label = EditorGUI.BeginProperty(rect, new GUIContent("Direction", "Hướng xếp item, cũng là hướng cuộn"), direction);
            var area = EditorGUI.PrefixLabel(rect, label);
            area.width = Mathf.Min(area.width, 140f);

            EditorGUI.BeginChangeCheck();
            int picked = GUI.Toolbar(area, direction.hasMultipleDifferentValues ? -1 : direction.intValue, DirectionButtons);
            if (EditorGUI.EndChangeCheck()) direction.intValue = picked;
            EditorGUI.EndProperty();
        }

        // bảng 3x3 chọn góc bắt đầu của Grid
        private void DrawGridStart()
        {
            var start = Prop(ScrollProps.GridStart);
            var rect = EditorGUILayout.GetControlRect(false, 66f);
            var label = EditorGUI.BeginProperty(rect, new GUIContent("Grid Start", "Vị trí của ô đầu tiên"), start);
            var area = EditorGUI.PrefixLabel(rect, label);
            area.width = Mathf.Min(area.width, 90f);

            EditorGUI.BeginChangeCheck();
            int picked = GUI.SelectionGrid(area, start.hasMultipleDifferentValues ? -1 : start.intValue, GridStartButtons, 3);
            if (EditorGUI.EndChangeCheck()) start.intValue = picked;
            EditorGUI.EndProperty();
        }

        // lề ở đầu và cuối theo trục cuộn
        private void DrawEndPaddings()
        {
            Field(ScrollProps.StartPadding, "Start Padding", "Lề trước item đầu tiên (px)");
            Field(ScrollProps.EndPadding, "End Padding", "Lề sau item cuối cùng (px)");
        }

        // các field của Grid
        private void DrawGrid()
        {
            DrawGridStart();
            Field(ScrollProps.GridFixed, "Grid Fixed", "Columns: cố định số cột, cuộn dọc. Rows: cố định số hàng, cuộn ngang");

            var mode = Prop(ScrollProps.GridFixed);
            string count = mode.intValue == (int)GridFixed.Columns ? "Column Count" : "Row Count";
            Field(ScrollProps.LineCount, mode.hasMultipleDifferentValues ? "Line Count" : count);

            Field(ScrollProps.CellSize, "Cell Size", "Kích thước ô. (0,0) = lấy theo prefab đầu tiên");
            if (Prop(ScrollProps.CellSize).vector2Value == Vector2.zero) EditorGUILayout.HelpBox("(0,0) = lấy kích thước của prefab đầu tiên.", MessageType.None);
            Field(ScrollProps.CellSpacing, "Cell Spacing", "Khoảng hở giữa các ô");
            Field(ScrollProps.GridPadding, "Padding", "Lề quanh cả lưới");
            Field(ScrollProps.GridAlign, "Grid Align", "Căn khối ô khi lưới nhỏ hơn khung nhìn");
        }

        // các field của Staggered
        private void DrawStaggered()
        {
            DrawDirection();
            var direction = Prop(ScrollProps.Direction);
            bool vertical = ScrollPreviewGeometry.IsVertical((ScrollDirection)direction.intValue);

            Field(ScrollProps.LineCount, vertical ? "Column Count" : "Row Count");
            Field(ScrollProps.CrossItemSize, vertical ? "Item Width" : "Item Height", "0 = lấy theo prefab");
            Field(ScrollProps.CrossPaddingStart, vertical ? "Padding Left" : "Padding Top");
            Field(ScrollProps.CrossPaddingEnd, vertical ? "Padding Right" : "Padding Bottom");
            DrawEndPaddings();
        }

        // tab Scroll: snap, paging, scrollbar và thiết lập của ScrollRect
        private void DrawScrollTab()
        {
            var layout = Prop(ScrollProps.Layout);
            bool mixed = layout.hasMultipleDifferentValues;

            if (mixed || layout.intValue != (int)ScrollLayout.Staggered)
            {
                Field(ScrollProps.Snap, "Snap", "Thả tay thì item gần nhất tự hít vào vị trí");
                Field(ScrollProps.Paging, "Paging", "Mỗi lần vuốt chuyển đúng một item (List) hoặc một hàng (Grid)");

                if (Prop(ScrollProps.Snap).boolValue || Prop(ScrollProps.Paging).boolValue)
                {
                    EditorGUI.indentLevel++;
                    Field(ScrollProps.SnapItemPivot, "Item Pivot", "Điểm trên item được hít, (0,0) đến (1,1)");
                    Field(ScrollProps.SnapViewPivot, "View Pivot", "Điểm trên khung nhìn mà item hít vào");
                    Field(ScrollProps.SnapSmooth, "Smooth Time", "Thời gian hít (giây), càng nhỏ càng nhanh");
                    EditorGUI.indentLevel--;
                }
            }
            else
            {
                EditorGUILayout.HelpBox("Snap và Paging không áp dụng cho Staggered.", MessageType.None);
            }

            Field(ScrollProps.UseScrollbar, "Use Scrollbar", "Đồng bộ thanh cuộn với toàn bộ dữ liệu");
            DrawScrollRectSettings();
        }

        // sửa nhanh các thiết lập hay dùng của ScrollRect
        private void DrawScrollRectSettings()
        {
            var rects = new List<Object>();
            foreach (var item in targets)
                if (item is LoopScroll scroll && scroll.TryGetComponent<ScrollRect>(out var rect)) rects.Add(rect);
            if (rects.Count != targets.Length) return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Scroll Rect", EditorStyles.boldLabel);
            using (var so = new SerializedObject(rects.ToArray()))
            {
                if (Prop(ScrollProps.Layout).intValue == (int)ScrollLayout.Grid)
                {
                    EditorGUILayout.PropertyField(so.FindProperty("m_Horizontal"), new GUIContent("Horizontal", "Lưới được cuộn ngang"));
                    EditorGUILayout.PropertyField(so.FindProperty("m_Vertical"), new GUIContent("Vertical", "Lưới được cuộn dọc"));
                }

                var movement = so.FindProperty("m_MovementType");
                EditorGUILayout.PropertyField(movement);
                if (movement.intValue == (int)ScrollRect.MovementType.Elastic) EditorGUILayout.PropertyField(so.FindProperty("m_Elasticity"));

                var inertia = so.FindProperty("m_Inertia");
                EditorGUILayout.PropertyField(inertia);
                if (inertia.boolValue) EditorGUILayout.PropertyField(so.FindProperty("m_DecelerationRate"));

                EditorGUILayout.PropertyField(so.FindProperty("m_ScrollSensitivity"));
                so.ApplyModifiedProperties();
            }
        }

        // tab Advanced: khoảng tái sử dụng và thao tác lúc Play
        private void DrawAdvancedTab()
        {
            Field(ScrollProps.KeepDistance, "Keep Distance", "Item ra ngoài khung quá số px này thì bị thu hồi");
            Field(ScrollProps.CreateDistance, "Create Distance", "Tạo sẵn item trong khoảng này ngoài khung, phải nhỏ hơn Keep Distance");
            Field(ScrollProps.DefaultItemSize, "Default Item Size", "Kích thước ước lượng cho item chưa dựng, 0 = lấy theo prefab đầu tiên");
            Field(ScrollProps.ScrollRect, "Scroll Rect", "Tự gán trong OnValidate");

            if (!Application.isPlaying) return;

            EditorGUILayout.Space();
            if (GUILayout.Button(new GUIContent("Rebuild", "Dựng lại danh sách theo cấu hình hiện tại"))) RebuildInPlayMode();
        }
    }
}
