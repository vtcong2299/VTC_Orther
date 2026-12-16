using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Vtcong.Sdf.Editor
{
    [Serializable]
    internal sealed class MapTexturePainter : IMapBrush
    {
        private const string LayerFolder = SdfTerrainTools.ProjectFolder + "/Layers";

        private static readonly float[] Sizes = { 2f, 5f, 10f, 16f };
        private static readonly string[] SizeNames = { "S", "M", "L", "XL" };
        private static readonly string[] SizeSubs = { "2 m", "5 m", "10 m", "16 m" };
        private static readonly float[] Strengths = { 0.25f, 0.5f, 1f };
        private static readonly string[] StrengthNames = { "Nhẹ", "Vừa", "Đậm" };
        private static readonly string[] StrengthSubs = { "tô dần", "vừa phải", "phủ ngay" };
        private static readonly float[] Glosses = { 0f, 0.25f, 0.5f, 0.85f };
        private static readonly string[] GlossNames = { "Mờ", "Hơi bóng", "Bóng", "Ướt" };
        private static readonly string[] GlossSubs = { "0", "0.25", "0.5", "0.85" };

        [SerializeField] private int _selected = -1;
        [SerializeField] private bool _isTuneOpen;
        [NonSerialized] public SdfMapPalette Palette;
        private static readonly HashSet<Terrain> Undone = new();
        private Vector3 _last;

        public float Radius
        {
            get => Palette.TextureRadius;
            set
            {
                Palette.TextureRadius = value;
                Palette.Save(false);
            }
        }
        public bool IsReady => Layer;
        public bool IsRadiusShown => true;
        public string Hint => "Giữ chuột trái kéo: sơn texture   |   [ ]: cỡ cọ   |   Esc: tắt vẽ";
        public string NotReadyText => "Bấm chọn 1 texture trong bảng để bắt đầu sơn.";
        private TerrainLayer Layer => _selected >= 0 && _selected < Palette.Layers.Count ? Palette.Layers[_selected] : null;

        // vẽ tab texture: trạng thái terrain, bảng texture, thông số cọ
        public void DrawGui(EditorWindow window)
        {
            DrawTerrainStatus();

            MapGui.BeginCard(1, "Chọn màu đất", "Kéo ảnh, Terrain Layer hoặc cả folder vào. Chuột phải để xoá.", MapGui.TextureColor);
            var area = MapGui.GridArea(Palette.Layers.Count, 1f, out var cols, out var cell);
            for (var i = 0; i < Palette.Layers.Count; i++)
            {
                var layer = Palette.Layers[i];
                var click = MapGui.Item(MapGui.CellRect(area, i, cols, cell), layer.diffuseTexture, ShortName(layer.name), i == _selected, MapGui.TextureColor);
                if (click == 0) _selected = i;
                else if (click == 1) ShowMenu(i);
            }
            MapGui.AddSlot(MapGui.CellRect(area, Palette.Layers.Count, cols, cell), "Kéo ảnh vào");
            var dropped = MapGui.Drop(area, o => o is Texture2D || o is TerrainLayer, ToLayer, "t:Texture2D t:TerrainLayer");
            if (dropped != null) Add(dropped);
            MapGui.EndCard();

            DrawBrush();
            DrawSelected();
        }

        // dòng nhắc dưới nút vẽ
        public string FootText(bool isPaint) => !IsReady ? "Chọn 1 texture ở trên rồi bấm nút này" : isPaint ? "Giữ chuột trái kéo trong Scene để sơn · [ ] đổi cỡ cọ" : $"Sẽ sơn bằng {ShortName(Layer.name)}";

        // tên ngắn để vừa ô: bỏ tiền tố kiểu text_ / tex_
        private static string ShortName(string name)
        {
            var i = name.IndexOf('_');
            return i > 0 && i <= 4 && i < name.Length - 1 ? name.Substring(i + 1) : name;
        }

        // báo có Unity Terrain để sơn chưa, chưa có thì cho tạo
        private static void DrawTerrainStatus()
        {
            foreach (var t in SdfTerrainTools.All<SdfTerrain>())
            {
                if (t.BaseTerrain) continue;
                MapGui.BeginCard(0, "⚠ Vùng SDF chưa gắn terrain", $"'{t.name}' đang là nền phẳng nên không sơn texture được.", MapGui.WarnColor);
                if (MapGui.Button($"Gắn Unity Terrain cho '{t.name}'", MapGui.WarnColor))
                {
                    SdfTerrainTools.AttachUnityTerrain(t);
                    GUIUtility.ExitGUI();
                }
                MapGui.EndCard();
            }

            var terrains = Terrain.activeTerrains;
            if (terrains.Length == 0)
            {
                MapGui.BeginCard(0, "⚠ Chưa có Unity Terrain", "Texture được sơn lên Unity Terrain, vùng SDF lấy màu từ đó.", MapGui.WarnColor);
                if (MapGui.Button("+ Tạo Unity Terrain 128 x 128 ở tâm Scene view", MapGui.PrimaryColor)) Selection.activeGameObject = SdfTerrainTools.CreateUnityTerrain(SdfTerrainTools.SceneViewCenterPoint()).gameObject;
                MapGui.EndCard();
                return;
            }
            foreach (var t in terrains)
            {
                if (t.terrainData.terrainLayers.Length > 0) continue;
                MapGui.BeginCard(0, "Terrain chưa có texture", $"Texture sơn đầu tiên sẽ phủ kín '{t.name}' làm nền: nên chọn cỏ hoặc đất trước.", MapGui.TextureColor);
                MapGui.EndCard();
                break;
            }
        }

        // cọ sơn: chọn nhanh cỡ và độ đậm, số chính xác trong "Tinh chỉnh"
        private void DrawBrush()
        {
            MapGui.BeginCard(2, "Cọ", null, MapGui.TextureColor);
            EditorGUI.BeginChangeCheck();
            MapGui.Label("Cỡ cọ");
            var size = MapGui.Chips(MapGui.Match(Palette.TextureRadius, Sizes), SizeNames, SizeSubs, MapGui.TextureColor);
            if (size >= 0) Palette.TextureRadius = Sizes[size];
            MapGui.Label("Độ đậm");
            var strength = MapGui.Chips(MapGui.Match(Palette.TextureStrength, Strengths), StrengthNames, StrengthSubs, MapGui.TextureColor);
            if (strength >= 0) Palette.TextureStrength = Strengths[strength];

            _isTuneOpen = MapGui.Fold(_isTuneOpen, "Tinh chỉnh (số chính xác, độ mềm mép, độ lặp)");
            if (_isTuneOpen)
            {
                Palette.TextureRadius = EditorGUILayout.Slider(new GUIContent("Cỡ cọ (m)", "Bán kính cọ. Phím [ ] trong Scene view để đổi nhanh"), Palette.TextureRadius, 0.5f, 50f);
                Palette.TextureStrength = EditorGUILayout.Slider(new GUIContent("Độ đậm", "Mỗi lần quét phủ thêm bao nhiêu. Thấp: tô dần cho mịn"), Palette.TextureStrength, 0.02f, 1f);
                Palette.TextureSoftness = EditorGUILayout.Slider(new GUIContent("Độ mềm mép", "0: mép cứng, 1: mờ dần từ tâm ra mép"), Palette.TextureSoftness, 0f, 1f);
            }
            if (EditorGUI.EndChangeCheck()) Palette.Save(false);
            if (_isTuneOpen) DrawTile();
            MapGui.EndCard();
        }

        // độ lặp của texture đang chọn
        private void DrawTile()
        {
            var layer = Layer;
            if (!layer) return;
            EditorGUI.BeginChangeCheck();
            var tile = EditorGUILayout.Slider(new GUIContent("Độ lặp (m)", "Mỗi ô ảnh phủ bao nhiêu mét. Lớn: hoa văn to, ít lặp"), layer.tileSize.x, 0.5f, 50f);
            if (!EditorGUI.EndChangeCheck()) return;
            Undo.RecordObject(layer, "Đổi độ lặp texture");
            layer.tileSize = new Vector2(tile, tile);
            Apply(layer);
        }

        // độ bóng (smoothness) và độ kim loại của texture đang chọn: nút nhanh và thanh kéo
        private static void DrawGloss(TerrainLayer layer)
        {
            MapGui.Label($"Độ bóng của {ShortName(layer.name)}");
            EditorGUI.BeginChangeCheck();
            var gloss = Gloss(layer);
            var pick = MapGui.Chips(MapGui.Match(gloss, Glosses), GlossNames, GlossSubs, MapGui.TextureColor);
            if (pick >= 0) gloss = Glosses[pick];
            gloss = EditorGUILayout.Slider(new GUIContent("Smoothness", "0: mặt đất mờ, không loá. 1: bóng như ướt hoặc băng"), gloss, 0f, 1f);
            var metal = EditorGUILayout.Slider(new GUIContent("Metallic", "Độ kim loại, đất đá thường để 0"), layer.metallic, 0f, 1f);
            if (!EditorGUI.EndChangeCheck()) return;
            Undo.RecordObject(layer, "Đổi độ bóng texture");
            SetGloss(layer, gloss);
            layer.metallic = metal;
            Apply(layer);
        }

        // lưu Terrain Layer và cập nhật material vùng SDF đang dùng nó
        private static void Apply(TerrainLayer layer)
        {
            EditorUtility.SetDirty(layer);
            foreach (var t in Terrain.activeTerrains)
            {
                if (Array.IndexOf(t.terrainData.terrainLayers, layer) >= 0) SdfTerrainBaker.SyncLayers(t);
            }
        }

        // độ bóng đang dùng: lấy theo kênh alpha của ảnh thì coi như 1 (ảnh không trong suốt là bóng tối đa)
        private static float Gloss(TerrainLayer layer)
        {
#if UNITY_6000_0_OR_NEWER
            if (layer.smoothnessSource == TerrainLayerSmoothnessSource.DiffuseAlphaChannel) return 1f;
#endif
            return layer.smoothness;
        }

        // đặt độ bóng cố định, không lấy theo alpha của ảnh nữa
        private static void SetGloss(TerrainLayer layer, float gloss)
        {
#if UNITY_6000_0_OR_NEWER
            layer.smoothnessSource = TerrainLayerSmoothnessSource.Constant;
#endif
            layer.smoothness = gloss;
        }

        // nút phủ kín và cảnh báo vượt số texture vùng SDF đọc được
        private void DrawSelected()
        {
            var layer = Layer;
            if (!layer) return;
            MapGui.BeginCard(0, null, IsBeyondSdfLimit(layer) ? $"Terrain đã có hơn {SdfTerrainBaker.MaxLayers} texture: '{ShortName(layer.name)}' chỉ hiện trên Unity Terrain, vùng SDF không hiện." : null, MapGui.TextureColor);
            DrawGloss(layer);
            EditorGUILayout.Space(4f);
            if (MapGui.Button($"Phủ kín cả map bằng {ShortName(layer.name)}", MapGui.TextureColor, 36f, "Xoá hết texture đã sơn, thay bằng texture này. Dùng để đặt nền")) Fill(layer);
            MapGui.EndCard();
        }

        // texture nằm ngoài số lớp vùng SDF đọc được
        private static bool IsBeyondSdfLimit(TerrainLayer layer)
        {
            foreach (var t in Terrain.activeTerrains)
            {
                if (Array.IndexOf(t.terrainData.terrainLayers, layer) >= SdfTerrainBaker.MaxLayers && SdfTerrainBaker.HasLinked(t)) return true;
            }
            return false;
        }

        // menu chuột phải: tìm hoặc xoá texture khỏi bảng
        private void ShowMenu(int i)
        {
            var layer = Palette.Layers[i];
            MapGui.ContextMenu(() =>
            {
                Palette.Layers.Remove(layer);
                _selected = -1;
                Palette.Save(true);
            }, () => EditorGUIUtility.PingObject(layer.diffuseTexture ? layer.diffuseTexture : layer));
        }

        // thêm texture mới vào bảng, chọn cái cuối cùng
        private void Add(List<Object> items)
        {
            foreach (var o in items)
            {
                var layer = (TerrainLayer)o;
                if (!Palette.Layers.Contains(layer)) Palette.Layers.Add(layer);
                _selected = Palette.Layers.IndexOf(layer);
            }
            Palette.Save(true);
        }

        // đổi ảnh kéo vào thành Terrain Layer (tạo file trong Assets/SdfTerrain/Layers nếu cần)
        private static Object ToLayer(Object o)
        {
            if (o is TerrainLayer l)
            {
                PrepareTexture(l);
                return l;
            }
            if (o is not Texture2D tex) return null;
            PrepareTexture(tex);
            var path = $"{LayerFolder}/{tex.name}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer && layer.diffuseTexture == tex) return layer;
            if (layer) path = AssetDatabase.GenerateUniqueAssetPath(path);
            SdfTerrainTools.EnsureFolder(LayerFolder);
            layer = new TerrainLayer { diffuseTexture = tex, tileSize = new Vector2(4f, 4f) };
            SetGloss(layer, 0f);
            AssetDatabase.CreateAsset(layer, path);
            return layer;
        }

        // ảnh của texture đất phải lặp (Repeat) và có mipmap, không thì chỉ ô đầu có hoa văn, phần còn lại là màu mép kéo dài
        public static void PrepareTexture(TerrainLayer layer)
        {
            if (layer) PrepareTexture(layer.diffuseTexture);
        }

        // sửa thiết lập import của một ảnh cho dùng làm texture đất (giữ nguyên Texture Type để không hỏng sprite)
        private static void PrepareTexture(Texture2D tex)
        {
            if (!tex) return;
            if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) is not TextureImporter imp) return;
            if (imp.wrapModeU == TextureWrapMode.Repeat && imp.wrapModeV == TextureWrapMode.Repeat && imp.mipmapEnabled) return;
            imp.wrapModeU = TextureWrapMode.Repeat;
            imp.wrapModeV = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
            Debug.Log($"[Map Painter] Đổi ảnh '{tex.name}' sang Wrap Mode Repeat và bật mipmap để lặp được trên mặt đất.", tex);
        }

        // bắt đầu nét sơn
        public void Begin(Vector3 point, Vector3 normal, bool isErase)
        {
            PrepareTexture(Layer);
            Undone.Clear();
            _last = point;
            Stamp(point);
        }

        // sơn tiếp khi chuột đi đủ xa
        public void Drag(Vector3 point, Vector3 normal, bool isErase)
        {
            if ((point - _last).sqrMagnitude < Radius * Radius * 0.0625f) return;
            _last = point;
            Stamp(point);
        }

        // kết thúc nét sơn
        public void End() => Undone.Clear();

        // sơn một chấm cọ lên mọi Unity Terrain dưới cọ (vùng SDF đọc thẳng alphamap nên đổi màu theo ngay)
        private void Stamp(Vector3 c)
        {
            var layer = Layer;
            if (!layer) return;
            var r = Radius;
            var soft = Mathf.Max(Palette.TextureSoftness, 0.01f);
            foreach (var terrain in Terrain.activeTerrains)
            {
                var td = terrain.terrainData;
                var tpos = terrain.GetPosition();
                var size = td.size;
                var res = td.alphamapResolution;
                var x0 = Mathf.Clamp(Mathf.FloorToInt((c.x - r - tpos.x) / size.x * res), 0, res);
                var x1 = Mathf.Clamp(Mathf.CeilToInt((c.x + r - tpos.x) / size.x * res), 0, res);
                var z0 = Mathf.Clamp(Mathf.FloorToInt((c.z - r - tpos.z) / size.z * res), 0, res);
                var z1 = Mathf.Clamp(Mathf.CeilToInt((c.z + r - tpos.z) / size.z * res), 0, res);
                if (x1 <= x0 || z1 <= z0) continue;

                var li = EnsureLayer(terrain, layer);
                if (Undone.Add(terrain))
                {
                    SdfTerrainBaker.SyncLayers(terrain);
                    Undo.RegisterCompleteObjectUndo(td.alphamapTextures, "Sơn texture");
                }
                var map = td.GetAlphamaps(x0, z0, x1 - x0, z1 - z0);
                var count = map.GetLength(2);
                for (var z = 0; z < z1 - z0; z++)
                for (var x = 0; x < x1 - x0; x++)
                {
                    var wx = tpos.x + (x0 + x + 0.5f) / res * size.x - c.x;
                    var wz = tpos.z + (z0 + z + 0.5f) / res * size.z - c.z;
                    var d = Mathf.Sqrt(wx * wx + wz * wz) / r;
                    if (d >= 1f) continue;
                    var w = Palette.TextureStrength * Mathf.Clamp01((1f - d) / soft);
                    for (var k = 0; k < count; k++) map[z, x, k] = Mathf.Lerp(map[z, x, k], k == li ? 1f : 0f, w);
                }
                td.SetAlphamaps(x0, z0, map);
            }
        }

        // phủ kín mọi terrain bằng một texture
        private static void Fill(TerrainLayer layer)
        {
            if (!EditorUtility.DisplayDialog("Phủ kín texture", $"Thay toàn bộ texture đã sơn trên mọi Unity Terrain bằng '{layer.name}'? (Ctrl+Z để hoàn tác)", "Phủ kín", "Huỷ")) return;
            foreach (var terrain in Terrain.activeTerrains) FillTerrain(terrain, layer);
        }

        // phủ kín một terrain bằng texture
        public static void FillTerrain(Terrain terrain, TerrainLayer layer)
        {
            PrepareTexture(layer);
            var td = terrain.terrainData;
            var li = EnsureLayer(terrain, layer);
            Undo.RegisterCompleteObjectUndo(td.alphamapTextures, "Phủ texture");
            var res = td.alphamapResolution;
            var map = new float[res, res, td.alphamapLayers];
            for (var z = 0; z < res; z++)
            for (var x = 0; x < res; x++)
                map[z, x, li] = 1f;
            td.SetAlphamaps(0, 0, map);
            SdfTerrainBaker.SyncLayers(terrain);
        }

        // thứ tự của texture trên terrain, chưa có thì thêm vào cuối
        private static int EnsureLayer(Terrain terrain, TerrainLayer layer)
        {
            var td = terrain.terrainData;
            var layers = td.terrainLayers;
            var i = Array.IndexOf(layers, layer);
            if (i >= 0) return i;
            Undo.RegisterCompleteObjectUndo(td, "Thêm texture vào terrain");
            var list = new TerrainLayer[layers.Length + 1];
            layers.CopyTo(list, 0);
            list[layers.Length] = layer;
            td.terrainLayers = list;
            EditorUtility.SetDirty(td);
            SdfTerrainBaker.SyncLayers(terrain);
            return layers.Length;
        }
    }
}
