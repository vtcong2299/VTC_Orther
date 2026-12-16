using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Sdf.Editor
{
    // nặn độ cao Unity Terrain bằng cọ tròn: nâng, hạ, làm mịn, san phẳng
    [Serializable]
    internal sealed class MapSculptPainter : IMapBrush
    {
        private const int Raise = 0;
        private const int Lower = 1;
        private const int Smooth = 2;
        private const int Flatten = 3;
        private static readonly string[] ModeNames = { "Nâng", "Hạ", "Làm mịn", "San phẳng" };
        private static readonly string[] ModeSubs = { "Shift: hạ", "Shift: nâng", "bớt gồ ghề", "theo điểm bấm" };
        private static readonly float[] Sizes = { 4f, 8f, 16f, 32f };
        private static readonly string[] SizeNames = { "S", "M", "L", "XL" };
        private static readonly string[] SizeSubs = { "4 m", "8 m", "16 m", "32 m" };
        private static readonly float[] Strengths = { 0.05f, 0.15f, 0.4f };
        private static readonly string[] StrengthNames = { "Nhẹ", "Vừa", "Mạnh" };
        private static readonly string[] StrengthSubs = { "5 cm / lần", "15 cm / lần", "40 cm / lần" };
        private static readonly HashSet<Terrain> Touched = new();

        [SerializeField] private bool _isTuneOpen;
        [NonSerialized] public SdfMapPalette Palette;
        private Vector3 _last;
        private float _target;

        public float Radius
        {
            get => Palette.SculptRadius;
            set
            {
                Palette.SculptRadius = value;
                Palette.Save(false);
            }
        }
        public bool IsReady => Terrain.activeTerrains.Length > 0;
        public bool IsRadiusShown => true;
        public float Softness => Palette.SculptSoftness;
        public string Hint => "Giữ chuột trái kéo: nặn đất   |   Shift: làm ngược (nâng ↔ hạ)   |   [ ]: cỡ cọ   |   Esc: tắt vẽ";
        public string NotReadyText => "Scene chưa có Unity Terrain để nặn.";

        // vẽ tab nặn đất: trạng thái terrain, kiểu nặn, cọ
        public void DrawGui(EditorWindow window)
        {
            if (Terrain.activeTerrains.Length == 0)
            {
                MapGui.BeginCard(0, "⚠ Chưa có Unity Terrain", "Nặn đất làm trên Unity Terrain; vùng SDF bên trên lấy nền theo độ cao đó.", MapGui.WarnColor);
                if (MapGui.Button("+ Tạo Unity Terrain 128 x 128 ở tâm Scene view", MapGui.PrimaryColor)) Selection.activeGameObject = SdfTerrainTools.CreateUnityTerrain(SdfTerrainTools.SceneViewCenterPoint()).gameObject;
                MapGui.EndCard();
                return;
            }

            EditorGUI.BeginChangeCheck();
            MapGui.BeginCard(1, "Kiểu nặn", null, MapGui.SculptColor);
            Palette.SculptMode = Mathf.Max(0, MapGui.Chips(Palette.SculptMode, ModeNames, ModeSubs, MapGui.SculptColor));
            MapGui.EndCard();

            MapGui.BeginCard(2, "Cọ", null, MapGui.SculptColor);
            MapGui.Label("Cỡ cọ");
            var size = MapGui.Chips(MapGui.Match(Palette.SculptRadius, Sizes), SizeNames, SizeSubs, MapGui.SculptColor);
            if (size >= 0) Palette.SculptRadius = Sizes[size];
            MapGui.Label(Palette.SculptMode == Smooth || Palette.SculptMode == Flatten ? "Độ mạnh" : "Mỗi lần quét nâng / hạ");
            var strength = MapGui.Chips(MapGui.Match(Palette.SculptStrength, Strengths), StrengthNames, StrengthSubs, MapGui.SculptColor);
            if (strength >= 0) Palette.SculptStrength = Strengths[strength];
            _isTuneOpen = MapGui.Fold(_isTuneOpen, "Tinh chỉnh (số chính xác, độ mềm mép)");
            if (_isTuneOpen)
            {
                Palette.SculptRadius = EditorGUILayout.Slider(new GUIContent("Cỡ cọ (m)", "Bán kính cọ. Phím [ ] trong Scene view để đổi nhanh"), Palette.SculptRadius, 0.5f, 60f);
                Palette.SculptStrength = EditorGUILayout.Slider(new GUIContent("Độ mạnh (m)", "Nâng / hạ bao nhiêu mét ở tâm cọ mỗi lần quét"), Palette.SculptStrength, 0.01f, 2f);
                Palette.SculptSoftness = EditorGUILayout.Slider(new GUIContent("Độ mềm mép", "0: mép dựng đứng, 1: thoải dần từ tâm ra mép"), Palette.SculptSoftness, 0f, 1f);
            }
            MapGui.EndCard();
            if (EditorGUI.EndChangeCheck()) Palette.Save(false);
        }

        // dòng nhắc dưới nút vẽ
        public string FootText(bool isPaint) => !IsReady ? "Tạo Unity Terrain ở trên trước"
            : isPaint ? "Giữ chuột trái kéo trong Scene để nặn · Shift làm ngược · [ ] đổi cỡ"
            : $"Sẽ {ModeNames[Palette.SculptMode].ToLowerInvariant()} đất";

        // bắt đầu nét: nhớ độ cao để san phẳng, chấm cọ đầu tiên
        public void Begin(Vector3 point, Vector3 normal, bool isErase)
        {
            Touched.Clear();
            Undo.IncrementCurrentGroup();
            _last = point;
            var t = SdfTerrainTools.UnityTerrainAt(point);
            _target = t ? t.SampleHeight(point) + t.GetPosition().y : point.y;
            Stamp(point, isErase);
        }

        // nặn tiếp khi chuột đi đủ xa
        public void Drag(Vector3 point, Vector3 normal, bool isErase)
        {
            if ((point - _last).sqrMagnitude < Radius * Radius * 0.04f) return;
            _last = point;
            Stamp(point, isErase);
        }

        // kết thúc nét: cập nhật LOD, collider và vùng SDF theo độ cao mới
        public void End()
        {
            foreach (var t in Touched)
            {
                if (t) t.terrainData.SyncHeightmap();
            }
            Touched.Clear();
        }

        // một chấm cọ lên mọi Unity Terrain dưới cọ
        private void Stamp(Vector3 c, bool isInvert)
        {
            var mode = Palette.SculptMode;
            if (isInvert && mode == Raise) mode = Lower;
            else if (isInvert && mode == Lower) mode = Raise;
            var r = Radius;
            var soft = Mathf.Max(Palette.SculptSoftness, 0.01f);
            foreach (var terrain in Terrain.activeTerrains)
            {
                var td = terrain.terrainData;
                var tpos = terrain.GetPosition();
                var size = td.size;
                var res = td.heightmapResolution;
                var x0 = Mathf.Clamp(Mathf.FloorToInt((c.x - r - tpos.x) / size.x * (res - 1)) - 1, 0, res - 1);
                var x1 = Mathf.Clamp(Mathf.CeilToInt((c.x + r - tpos.x) / size.x * (res - 1)) + 1, 0, res - 1);
                var z0 = Mathf.Clamp(Mathf.FloorToInt((c.z - r - tpos.z) / size.z * (res - 1)) - 1, 0, res - 1);
                var z1 = Mathf.Clamp(Mathf.CeilToInt((c.z + r - tpos.z) / size.z * (res - 1)) + 1, 0, res - 1);
                if (x1 <= x0 || z1 <= z0) continue;
                if (Touched.Add(terrain)) Undo.RegisterCompleteObjectUndo(td, "Nặn đất");

                var w = x1 - x0 + 1;
                var h = z1 - z0 + 1;
                var src = td.GetHeights(x0, z0, w, h);
                var dst = (float[,])src.Clone();
                var step = Palette.SculptStrength / size.y;
                var target = (_target - tpos.y) / size.y;
                for (var z = 0; z < h; z++)
                for (var x = 0; x < w; x++)
                {
                    var wx = tpos.x + (x0 + x) / (float)(res - 1) * size.x - c.x;
                    var wz = tpos.z + (z0 + z) / (float)(res - 1) * size.z - c.z;
                    var d = Mathf.Sqrt(wx * wx + wz * wz) / r;
                    if (d >= 1f) continue;
                    var k = Mathf.Clamp01((1f - d) / soft);
                    k = k * k * (3f - 2f * k);
                    var v = src[z, x];
                    dst[z, x] = mode switch
                    {
                        Raise => v + step * k,
                        Lower => v - step * k,
                        Smooth => Mathf.Lerp(v, Average(src, x, z, w, h), k * Mathf.Clamp01(Palette.SculptStrength * 4f)),
                        _ => Mathf.Lerp(v, target, k * Mathf.Clamp01(Palette.SculptStrength * 3f)),
                    };
                    dst[z, x] = Mathf.Clamp01(dst[z, x]);
                }
                td.SetHeightsDelayLOD(x0, z0, dst);
            }
        }

        // trung bình 3x3 quanh điểm, dùng để làm mịn
        private static float Average(float[,] map, int x, int z, int w, int h)
        {
            var sum = 0f;
            var n = 0;
            for (var dz = -1; dz <= 1; dz++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var xx = x + dx;
                var zz = z + dz;
                if (xx < 0 || zz < 0 || xx >= w || zz >= h) continue;
                sum += map[zz, xx];
                n++;
            }
            return sum / n;
        }
    }
}
