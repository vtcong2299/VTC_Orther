using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll
{
    // một bản sao prefab đang dùng hoặc nằm trong pool
    internal sealed class ScrollItem
    {
        public readonly GameObject GameObject;
        public readonly RectTransform Rect;
        public readonly ItemPool Pool;

        // gốc item có ContentSizeFitter, phải tính layout ngay sau khi đổ dữ liệu
        public readonly bool IsAutoSize;

        // script của người dùng trên object gốc, tìm một lần rồi nhớ
        public Component Script;

        // số thứ tự trong view, danh sách vòng có thể âm
        public int Index = ItemPool.NoIndex;

        // đổi mỗi lần item được đổ dữ liệu
        public int ShowId;

        // số thứ tự trong cột (Staggered), các kiểu khác bằng Index
        public int Slot;

        // khoảng cách từ đầu danh sách và chiều dài trên trục cuộn
        public float Position;
        public float Size;

        public float End => Position + Size;

        // gom object và pool chủ quản
        public ScrollItem(GameObject gameObject, ItemPool pool)
        {
            GameObject = gameObject;
            Rect = (RectTransform)gameObject.transform;
            Pool = pool;
            IsAutoSize = gameObject.TryGetComponent(out ContentSizeFitter _);
        }
    }
}
