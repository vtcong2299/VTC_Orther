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
        private static readonly string[] ShapeNames = { "Tròn", "Vuông", "Chóp nhọn", "Sao", "Đá", "Vòng", "Sọc", "Đốm" };
        private static readonly Texture2D[] Icons = new Texture2D[ShapeNames.Length];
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

            DrawShapes();

            MapGui.BeginCard(3, "Cọ", null, MapGui.SculptColor);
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

        // lưới hình cọ có ảnh xem trước, và tuỳ chọn xoay ngẫu nhiên mỗi chấm
        private void DrawShapes()
        {
            MapGui.BeginCard(2, "Hình cọ", "Như cọ của Unity Terrain: hình quyết định chỗ nào được nâng / hạ nhiều.", MapGui.SculptColor);
            var width = EditorGUIUtility.currentViewWidth - 60f;
            const int cols = 4;
            var w = (width - (cols - 1) * MapGui.Gap) / cols;
            var cell = new Vector2(w, w * 0.9f);
            var rows = Mathf.CeilToInt(ShapeNames.Length / (float)cols);
            var area = GUILayoutUtility.GetRect(width, rows * (cell.y + MapGui.Gap), GUILayout.ExpandWidth(true));
            for (var i = 0; i < ShapeNames.Length; i++)
            {
                if (MapGui.Item(MapGui.CellRect(area, i, cols, cell), ShapeIcon(i), ShapeNames[i], i == Palette.SculptShape, MapGui.SculptColor, ScaleMode.ScaleToFit) != 0) continue;
                Palette.SculptShape = i;
                GUI.changed = true;
            }
            Palette.IsSculptSpin = EditorGUILayout.ToggleLeft(new GUIContent("Xoay ngẫu nhiên mỗi chấm", "Hình sao, đá, sọc... trông tự nhiên hơn khi mỗi chấm xoay một hướng"), Palette.IsSculptSpin);
            MapGui.EndCard();
        }

        // ảnh xem trước của hình cọ (trắng, độ trong theo độ mạnh)
        private static Texture2D ShapeIcon(int shape)
        {
            if (Icons[shape]) return Icons[shape];
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var k = Mask(shape, (x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f, 0.7f, 3.7f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(k) * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            Icons[shape] = tex;
            return tex;
        }

        // độ mạnh của cọ tại điểm (u, v) trong [-1, 1]; soft là độ mềm mép, seed đổi hoa văn nhiễu
        private static float Mask(int shape, float u, float v, float soft, float seed)
        {
            var d = Mathf.Sqrt(u * u + v * v);
            switch (shape)
            {
                case 1:
                    return Falloff(Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)), soft);
                case 2:
                    return d >= 1f ? 0f : Mathf.Pow(1f - d, 2.2f);
                case 3:
                {
                    var a = Mathf.Atan2(v, u);
                    var r = 0.35f + 0.65f * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(5f * a), 1.6f);
                    return Falloff(d / r, soft);
                }
                case 4:
                    return Falloff(d, soft) * Mathf.Clamp01(0.15f + 1.3f * Fbm(u * 2.2f + seed, v * 2.2f - seed));
                case 5:
                    return d >= 1f ? 0f : Ease(Mathf.Clamp01((1f - Mathf.Abs(d - 0.62f) / 0.38f) / Mathf.Max(soft, 0.01f)));
                case 6:
                    return Falloff(d, soft) * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(u * 9.5f), 1.5f);
                case 7:
                    return Falloff(d, soft) * Ease(Mathf.InverseLerp(0.45f, 0.68f, Mathf.PerlinNoise(u * 3.2f + seed, v * 3.2f + seed * 0.7f)));
                default:
                    return Falloff(d, soft);
            }
        }

        // giảm dần từ tâm (d = 0) ra mép (d = 1) theo độ mềm
        private static float Falloff(float d, float soft) => d >= 1f ? 0f : Ease(Mathf.Clamp01((1f - d) / Mathf.Max(soft, 0.01f)));

        // đường cong smoothstep
        private static float Ease(float k) => k * k * (3f - 2f * k);

        // nhiễu Perlin 3 tầng, giá trị khoảng 0..1
        private static float Fbm(float x, float y) => Mathf.PerlinNoise(x, y) * 0.55f + Mathf.PerlinNoise(x * 2.1f + 5.3f, y * 2.1f + 1.7f) * 0.3f + Mathf.PerlinNoise(x * 4.3f + 9.1f, y * 4.3f + 3.4f) * 0.15f;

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
            var shape = Mathf.Clamp(Palette.SculptShape, 0, ShapeNames.Length - 1);
            var angle = Palette.IsSculptSpin ? UnityEngine.Random.Range(0f, Mathf.PI * 2f) : 0f;
            var cos = Mathf.Cos(angle);
            var sin = Mathf.Sin(angle);
            var seed = Palette.IsSculptSpin ? UnityEngine.Random.Range(0f, 100f) : 3.7f;
            var reach = r * 1.42f;
            foreach (var terrain in Terrain.activeTerrains)
            {
                var td = terrain.terrainData;
                var tpos = terrain.GetPosition();
                var size = td.size;
                var res = td.heightmapResolution;
                var x0 = Mathf.Clamp(Mathf.FloorToInt((c.x - reach - tpos.x) / size.x * (res - 1)) - 1, 0, res - 1);
                var x1 = Mathf.Clamp(Mathf.CeilToInt((c.x + reach - tpos.x) / size.x * (res - 1)) + 1, 0, res - 1);
                var z0 = Mathf.Clamp(Mathf.FloorToInt((c.z - reach - tpos.z) / size.z * (res - 1)) - 1, 0, res - 1);
                var z1 = Mathf.Clamp(Mathf.CeilToInt((c.z + reach - tpos.z) / size.z * (res - 1)) + 1, 0, res - 1);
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
                    var u = (wx * cos - wz * sin) / r;
                    var t = (wx * sin + wz * cos) / r;
                    if (Mathf.Abs(u) >= 1f || Mathf.Abs(t) >= 1f) continue;
                    var k = Mask(shape, u, t, soft, seed);
                    if (k <= 0f) continue;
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
