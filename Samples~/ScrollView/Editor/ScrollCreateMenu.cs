using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Vtcong.Scroll.Editor
{
    // tạo sẵn Scroll View đã nối dây chỉ bằng một lần bấm
    internal static class ScrollCreateMenu
    {
        private const string HierarchyRoot = "GameObject/VTC/Scroll View/";
        private const string MenuRoot = "VTC/Scroll View/";
        private const string UndoName = "Create Loop Scroll";
        private const float BarSize = 14f;
        private const float ItemSpacing = 8f;

        private enum Kind { ListVertical, ListHorizontal, Grid, Staggered }

        // chặn tạo trùng khi Hierarchy gọi menu một lần cho mỗi object đang chọn
        private static bool _created;

        // menu chuột phải: list dọc
        [MenuItem(HierarchyRoot + "List Vertical", false, 10)]
        private static void HierarchyListVertical() => Create(Kind.ListVertical);

        // menu chuột phải: list ngang
        [MenuItem(HierarchyRoot + "List Horizontal", false, 11)]
        private static void HierarchyListHorizontal() => Create(Kind.ListHorizontal);

        // menu chuột phải: lưới
        [MenuItem(HierarchyRoot + "Grid", false, 12)]
        private static void HierarchyGrid() => Create(Kind.Grid);

        // menu chuột phải: so le
        [MenuItem(HierarchyRoot + "Staggered", false, 13)]
        private static void HierarchyStaggered() => Create(Kind.Staggered);

        // menu VTC: list dọc
        [MenuItem(MenuRoot + "List Vertical", false, 100)]
        private static void MenuListVertical() => Create(Kind.ListVertical);

        // menu VTC: list ngang
        [MenuItem(MenuRoot + "List Horizontal", false, 101)]
        private static void MenuListHorizontal() => Create(Kind.ListHorizontal);

        // menu VTC: lưới
        [MenuItem(MenuRoot + "Grid", false, 102)]
        private static void MenuGrid() => Create(Kind.Grid);

        // menu VTC: so le
        [MenuItem(MenuRoot + "Staggered", false, 103)]
        private static void MenuStaggered() => Create(Kind.Staggered);

        // tạo EventSystem với module hợp với Input đang bật
        public static void CreateEventSystem()
        {
            var go = new GameObject("EventSystem", typeof(EventSystem));
            StageUtility.PlaceGameObjectInCurrentStage(go);

            Type module = null;
#if ENABLE_INPUT_SYSTEM
            module = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
#endif
            if (module == null)
            {
#if !ENABLE_LEGACY_INPUT_MANAGER
                Debug.LogWarning("[LoopScroll] Project chỉ bật Input System mới nhưng không tìm thấy InputSystemUIInputModule. Hãy cài package Input System.", go);
#endif
                go.AddComponent<StandaloneInputModule>();
            }
            else
            {
                var added = go.AddComponent(module);
                module.GetMethod("AssignDefaultActions", Type.EmptyTypes)?.Invoke(added, null);
            }

            Undo.RegisterCreatedObjectUndo(go, UndoName);
        }

        // thêm item mẫu cho LoopScroll chưa có prefab nào
        public static void AddSampleItem(LoopScroll scroll)
        {
            using (var so = new SerializedObject(scroll))
            {
                var viewport = ScrollEditorData.GetViewport(ScrollEditorData.GetScrollRect(so));
                float width = viewport && viewport.rect.width > 40f ? viewport.rect.width - 20f : 560f;

                var item = BuildSampleItem(scroll.transform, new Vector2(width, 120f));
                Undo.RegisterCreatedObjectUndo(item, UndoName);
                SetSingleItem(so, item);
                so.ApplyModifiedProperties();
            }
        }

        // dựng toàn bộ hierarchy trong một bước Undo
        private static void Create(Kind kind)
        {
            if (_created) return;
            _created = true;
            EditorApplication.delayCall += () => _created = false;

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            int group = Undo.GetCurrentGroup();

            var parent = ResolveParent(Selection.activeGameObject);
            var root = BuildHierarchy(kind, parent);
            EnsureEventSystem();

            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        // chọn cha: giữ object đang chọn, thiếu Canvas thì tạo
        private static Transform ResolveParent(GameObject selected)
        {
            if (selected && EditorUtility.IsPersistent(selected)) selected = null;

            var prefabStage = PrefabStageUtility.GetCurrentPrefabStage();
            if (prefabStage != null) return selected ? selected.transform : prefabStage.prefabContentsRoot.transform;

            if (selected) return selected.GetComponentInParent<Canvas>(true) ? selected.transform : CreateCanvas(selected.transform);

            foreach (var canvas in StageUtility.GetCurrentStageHandle().FindComponentsOfType<Canvas>())
                if (canvas.isRootCanvas && canvas.isActiveAndEnabled && canvas.renderMode != RenderMode.WorldSpace) return canvas.transform;

            return CreateCanvas(null);
        }

        // tạo Canvas co giãn theo màn hình
        private static Transform CreateCanvas(Transform parent)
        {
            var go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = LayerMask.NameToLayer("UI");
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            if (parent) GameObjectUtility.SetParentAndAlign(go, parent.gameObject);
            else StageUtility.PlaceGameObjectInCurrentStage(go);

            Undo.RegisterCreatedObjectUndo(go, UndoName);
            return go.transform;
        }

        // tạo EventSystem nếu scene chưa có
        private static void EnsureEventSystem()
        {
            if (PrefabStageUtility.GetCurrentPrefabStage() != null) return;
            if (StageUtility.GetCurrentStageHandle().FindComponentsOfType<EventSystem>().Length > 0) return;
            CreateEventSystem();
        }

        // ghi item duy nhất vào danh sách
        private static void SetSingleItem(SerializedObject so, GameObject item)
        {
            var items = so.FindProperty(ScrollProps.Items);
            items.arraySize = 1;
            var element = items.GetArrayElementAtIndex(0);
            element.FindPropertyRelative(ScrollProps.ItemPrefab).objectReferenceValue = item;
            element.FindPropertyRelative(ScrollProps.ItemSpacing).floatValue = ItemSpacing;
            element.FindPropertyRelative(ScrollProps.ItemCrossOffset).floatValue = 0f;
            element.FindPropertyRelative(ScrollProps.ItemPreload).intValue = 0;
        }

        // dựng ScrollRect, Viewport, Content, scrollbar, item mẫu rồi nối vào LoopScroll
        private static GameObject BuildHierarchy(Kind kind, Transform parent)
        {
            bool horizontal = kind == Kind.ListHorizontal;
            Vector2 size = horizontal ? new Vector2(900f, 320f) : new Vector2(700f, 1000f);
            string name = kind == Kind.Grid ? "LoopGrid" : kind == Kind.Staggered ? "LoopStaggered" : horizontal ? "LoopListHorizontal" : "LoopList";

            var root = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            if (parent) GameObjectUtility.SetParentAndAlign(root, parent.gameObject);
            else StageUtility.PlaceGameObjectInCurrentStage(root);
            GameObjectUtility.EnsureUniqueNameForSibling(root);

            var rootRect = (RectTransform)root.transform;
            rootRect.sizeDelta = size;
            root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);

            // Viewport chừa chỗ cho thanh cuộn, ảnh trong suốt để kéo được ở khoảng trống
            var viewport = ScrollPrefabWrapper.CreateStretched("Viewport", rootRect, false);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            if (horizontal) viewport.offsetMin = new Vector2(0f, BarSize);
            else viewport.offsetMax = new Vector2(-BarSize, 0f);

            var content = ScrollPrefabWrapper.CreateStretched("Content", viewport, false);
            content.anchorMin = horizontal ? Vector2.zero : new Vector2(0f, 1f);
            content.anchorMax = horizontal ? new Vector2(0f, 1f) : Vector2.one;
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;

            var bar = BuildScrollbar(rootRect, horizontal);
            var scrollRect = root.GetComponent<ScrollRect>();
            WireScrollRect(scrollRect, viewport, content, bar, horizontal);

            float viewWidth = horizontal ? size.x : size.x - BarSize;
            var item = BuildSampleItem(rootRect, SampleSize(kind, viewWidth));
            var scroll = root.AddComponent<LoopScroll>();
            Undo.RegisterCreatedObjectUndo(root, UndoName);

            using (var so = new SerializedObject(scroll))
            {
                so.FindProperty(ScrollProps.ScrollRect).objectReferenceValue = scrollRect;
                ApplyKind(so, kind);
                SetSingleItem(so, item);
                so.ApplyModifiedProperties();
            }

            return root;
        }

        // nối ScrollRect theo trục cuộn
        private static void WireScrollRect(ScrollRect scrollRect, RectTransform viewport, RectTransform content, Scrollbar bar, bool horizontal)
        {
            scrollRect.viewport = viewport;
            scrollRect.content = content;
            scrollRect.horizontal = horizontal;
            scrollRect.vertical = !horizontal;
            scrollRect.scrollSensitivity = 30f;

            if (horizontal)
            {
                scrollRect.horizontalScrollbar = bar;
                scrollRect.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
            else
            {
                scrollRect.verticalScrollbar = bar;
                scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
        }

        // kích thước item mẫu theo từng kiểu
        private static Vector2 SampleSize(Kind kind, float viewWidth)
        {
            switch (kind)
            {
                case Kind.ListVertical: return new Vector2(viewWidth - 20f, 120f);
                case Kind.ListHorizontal: return new Vector2(220f, 280f);
                case Kind.Grid: return new Vector2(200f, 200f);
                case Kind.Staggered: return new Vector2(Mathf.Floor((viewWidth - 40f) / 3f), 180f);
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        // ghi bố cục mặc định theo kiểu
        private static void ApplyKind(SerializedObject so, Kind kind)
        {
            var layout = kind == Kind.Grid ? ScrollLayout.Grid : kind == Kind.Staggered ? ScrollLayout.Staggered : ScrollLayout.List;
            so.FindProperty(ScrollProps.Layout).intValue = (int)layout;
            so.FindProperty(ScrollProps.Direction).intValue = (int)(kind == Kind.ListHorizontal ? ScrollDirection.LeftToRight : ScrollDirection.TopToBottom);

            if (kind == Kind.Grid)
            {
                so.FindProperty(ScrollProps.LineCount).intValue = 3;
                so.FindProperty(ScrollProps.CellSpacing).vector2Value = new Vector2(ItemSpacing, ItemSpacing);
                so.FindProperty(ScrollProps.GridStart).intValue = (int)GridStart.TopLeft;
                so.FindProperty(ScrollProps.GridAlign).intValue = (int)GridAlign.TopCenter;
            }
            else if (kind == Kind.Staggered)
            {
                so.FindProperty(ScrollProps.LineCount).intValue = 3;
                so.FindProperty(ScrollProps.CrossPaddingStart).floatValue = 10f;
                so.FindProperty(ScrollProps.CrossPaddingEnd).floatValue = 10f;
            }
        }

        // thanh cuộn mảnh bám cạnh phải hoặc cạnh dưới
        private static Scrollbar BuildScrollbar(RectTransform parent, bool horizontal)
        {
            var go = DefaultControls.CreateScrollbar(new DefaultControls.Resources());
            go.name = horizontal ? "ScrollbarHorizontal" : "ScrollbarVertical";
            SetLayer(go.transform, parent.gameObject.layer);

            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = horizontal ? Vector2.zero : new Vector2(1f, 0f);
            rect.anchorMax = horizontal ? new Vector2(1f, 0f) : Vector2.one;
            rect.pivot = horizontal ? Vector2.zero : Vector2.one;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = horizontal ? new Vector2(0f, BarSize) : new Vector2(BarSize, 0f);
            go.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.12f);

            var bar = go.GetComponent<Scrollbar>();
            bar.direction = horizontal ? Scrollbar.Direction.LeftToRight : Scrollbar.Direction.BottomToTop;
            if (bar.targetGraphic) bar.targetGraphic.color = new Color(1f, 1f, 1f, 0.6f);
            return bar;
        }

        // item mẫu đang tắt, có sẵn Fx > Content
        private static GameObject BuildSampleItem(Transform parent, Vector2 size)
        {
            var item = new GameObject("ItemSample", typeof(RectTransform));
            item.layer = parent.gameObject.layer;
            var rect = (RectTransform)item.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;

            var fx = ScrollPrefabWrapper.CreateStretched(ScrollPrefabWrapper.FxName, rect, false);
            var content = ScrollPrefabWrapper.CreateStretched(ScrollPrefabWrapper.ContentName, fx, false);
            content.gameObject.AddComponent<Image>().color = new Color(0.27f, 0.45f, 0.72f, 1f);

            var label = ScrollPrefabWrapper.CreateStretched("TxtTitle", content, false).gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = "Item";
            label.fontSize = 32;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;

            item.SetActive(false);
            return item;
        }

        // gán layer cho cả cây
        private static void SetLayer(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++) SetLayer(root.GetChild(i), layer);
        }
    }
}
