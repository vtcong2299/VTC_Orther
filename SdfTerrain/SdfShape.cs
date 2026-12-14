using UnityEngine;

namespace Vtcong.Sdf
{
    public enum SdfShapeType { Sphere, Capsule, Box, Cylinder }

    public class SdfShape : MonoBehaviour
    {
        [SerializeField] private SdfShapeType _type = SdfShapeType.Sphere;
        [SerializeField] private bool _isSubtract;
        [SerializeField, Min(0f)] private float _smooth = 1f;
        [SerializeField, Min(0f)] private float _roundness;

        public SdfShapeType Type => _type;
        public bool IsSubtract => _isSubtract;
        public float Smooth => _smooth;
        public float Roundness => _roundness;

        // gán thông số khi tạo shape từ tool
        public void SetInfo(SdfShapeType type, bool isSubtract, float smooth, float roundness)
        {
            _type = type;
            _isSubtract = isSubtract;
            _smooth = smooth;
            _roundness = roundness;
        }
    }
}
