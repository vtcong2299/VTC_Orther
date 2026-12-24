using UnityEngine;

namespace Vtcong.Scroll
{
    // bộ animation dùng chung cho nhiều danh sách
    [CreateAssetMenu(fileName = "ScrollAnimPreset", menuName = "VTC/Scroll Animation Preset")]
    public class ScrollAnimPreset : ScriptableObject
    {
        [Tooltip("Animation áp dụng cho mọi danh sách đang dùng preset này")]
        public ScrollAnimSettings settings = new ScrollAnimSettings { enabled = true };
    }
}
