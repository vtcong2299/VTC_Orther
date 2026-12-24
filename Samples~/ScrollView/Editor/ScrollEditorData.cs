using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Editor
{
    // tên field serialize của LoopScroll, theo CONTRACT
    internal static class ScrollProps
    {
        public const string ScrollRect = "_scrollRect";
        public const string Layout = "_layout";
        public const string Items = "_items";
        public const string Direction = "_direction";
        public const string StartPadding = "_startPadding";
        public const string EndPadding = "_endPadding";
        public const string GridStart = "_gridStart";
        public const string GridFixed = "_gridFixed";
        public const string LineCount = "_lineCount";
        public const string CellSize = "_cellSize";
        public const string CellSpacing = "_cellSpacing";
        public const string GridPadding = "_gridPadding";
        public const string GridAlign = "_gridAlign";
        public const string CrossItemSize = "_crossItemSize";
        public const string CrossPaddingStart = "_crossPaddingStart";
        public const string CrossPaddingEnd = "_crossPaddingEnd";
        public const string Snap = "_snap";
        public const string Paging = "_paging";
        public const string SnapItemPivot = "_snapItemPivot";
        public const string SnapViewPivot = "_snapViewPivot";
        public const string SnapSmooth = "_snapSmooth";
        public const string UseScrollbar = "_useScrollbar";
        public const string KeepDistance = "_keepDistance";
        public const string CreateDistance = "_createDistance";
        public const string DefaultItemSize = "_defaultItemSize";
        public const string Anim = "_anim";
        public const string AnimPreset = "_animPreset";

        public const string ItemPrefab = "prefab";
        public const string ItemSpacing = "spacing";
        public const string ItemCrossOffset = "crossOffset";
        public const string ItemPreload = "preload";
    }

    // đọc cấu hình của LoopScroll qua SerializedObject
    internal static class ScrollEditorData
    {
        // ScrollRect đã gán, chưa gán thì lấy trên cùng object
        public static ScrollRect GetScrollRect(SerializedObject so)
        {
            var assigned = so.FindProperty(ScrollProps.ScrollRect)?.objectReferenceValue as ScrollRect;
            if (assigned) return assigned;

            var owner = so.targetObject as Component;
            return owner ? owner.GetComponent<ScrollRect>() : null;
        }

        // khung nhìn mà item được xếp vào
        public static RectTransform GetViewport(ScrollRect scrollRect)
        {
            if (!scrollRect) return null;
            return scrollRect.viewport ? scrollRect.viewport : (RectTransform)scrollRect.transform;
        }

        // phần tử đầu tiên đã gán prefab
        public static SerializedProperty FindFirstItem(SerializedObject so)
        {
            var items = so.FindProperty(ScrollProps.Items);
            if (items == null) return null;

            for (int i = 0; i < items.arraySize; i++)
            {
                var element = items.GetArrayElementAtIndex(i);
                if (element.FindPropertyRelative(ScrollProps.ItemPrefab).objectReferenceValue) return element;
            }

            return null;
        }

        // kích thước lấy từ prefab, trả false nếu không suy ra được
        public static bool TryGetPrefabSize(GameObject prefab, out Vector2 size)
        {
            size = Vector2.zero;
            if (!prefab || !(prefab.transform is RectTransform rect)) return false;

            // prefab kéo giãn không có cha nên rect không đáng tin
            bool stretched = rect.anchorMin != rect.anchorMax;
            size = stretched ? rect.sizeDelta : rect.rect.size;
            return size.x > 0f && size.y > 0f;
        }

        // lựa chọn animation đang có hiệu lực (preset đè lên)
        public static ScrollAnimSettings GetAnim(SerializedObject so)
        {
            var preset = so.FindProperty(ScrollProps.AnimPreset)?.objectReferenceValue as ScrollAnimPreset;
            if (preset) return preset.settings;
            return so.FindProperty(ScrollProps.Anim)?.boxedValue as ScrollAnimSettings;
        }
    }
}
