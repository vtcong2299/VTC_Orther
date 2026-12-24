using System;
using UnityEngine;

namespace Vtcong.Scroll
{
    // một prefab item khai trong Inspector
    [Serializable]
    public class ScrollItemPrefab
    {
        public GameObject prefab;

        // khoảng cách tới item kế tiếp, Grid dùng Cell Spacing
        public float spacing;

        // dịch item theo chiều ngang của danh sách, chỉ dùng cho List
        public float crossOffset;

        // số bản tạo sẵn khi Bind lần đầu
        [Min(0)] public int preload;
    }
}
