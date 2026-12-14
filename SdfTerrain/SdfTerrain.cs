using UnityEngine;

namespace Vtcong.Sdf
{
    public class SdfTerrain : MonoBehaviour
    {
        [SerializeField, Tooltip("Để trống: nền phẳng. Gán Unity Terrain: nền lấy theo độ cao terrain, vùng này được đục lỗ trên terrain.")]
        private Terrain _baseTerrain;
        [SerializeField, HideInInspector] private Terrain _holeTerrain;
        [SerializeField, HideInInspector] private RectInt _holeRect;
        [SerializeField] private Vector3 _size = new(64f, 24f, 64f);
        [SerializeField, Min(0.1f)] private float _voxelSize = 0.5f;
        [SerializeField, Range(8, 64)] private int _chunkCells = 32;
        [SerializeField] private bool _hasGround = true;
        [SerializeField] private float _groundHeight;
        [SerializeField, Min(0f)] private float _noiseHeight = 0.6f;
        [SerializeField, Min(0.001f)] private float _noiseScale = 0.08f;
        [SerializeField] private bool _isCloseEdges = true;
        [SerializeField] private Material _material;
        [SerializeField] private bool _isLivePreview = true;
        [SerializeField] private string _bakeFolder = "Assets/SdfTerrain";

        public Terrain BaseTerrain => _baseTerrain;
        public Terrain HoleTerrain => _holeTerrain;
        public RectInt HoleRect => _holeRect;
        public Vector3 Size => _size;
        public float VoxelSize => _voxelSize;
        public int ChunkCells => _chunkCells;
        public bool HasGround => _hasGround;
        public float GroundHeight => _groundHeight;
        public float NoiseHeight => _noiseHeight;
        public float NoiseScale => _noiseScale;
        public bool IsCloseEdges => _isCloseEdges;
        public Material Material => _material;
        public bool IsLivePreview => _isLivePreview;
        public string BakeFolder => _bakeFolder;

#if UNITY_EDITOR
        // vẽ khung vùng terrain được bake
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.6f);
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, _size);
            Gizmos.matrix = Matrix4x4.identity;
        }
#endif
    }
}
