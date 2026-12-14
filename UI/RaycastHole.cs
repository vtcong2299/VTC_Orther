using UnityEngine;

namespace Vtcong.Core
{
    public class RaycastHole : MonoBehaviour, ICanvasRaycastFilter
    {
        [SerializeField] private RectTransform hole;

        // false thì vùng lỗ cũng chặn click
        public bool Passthrough { get; set; } = true;

        // trả false trong vùng lỗ để click xuyên xuống dưới
        public bool IsRaycastLocationValid(Vector2 sp, Camera eventCamera)
        {
            if (!Passthrough || !hole || !hole.gameObject.activeInHierarchy) return true;
            return !RectTransformUtility.RectangleContainsScreenPoint(hole, sp, eventCamera);
        }
    }
}
