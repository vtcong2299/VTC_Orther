using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Vtcong.Sdf.Editor
{
    [InitializeOnLoad]
    internal static class SdfTerrainBaker
    {
        private const string ChunkRootName = "Chunks";
        private const double CheckInterval = 0.12;

        private sealed class State
        {
            public int SettingsHash;
            public SdfShapeData[] Shapes;
            public bool IsUnsaved;
        }

        private static readonly Dictionary<SdfTerrain, State> States = new();
        private static double _nextCheck;

        private static int _heightVersion;

        // gắn vòng kiểm tra live preview, tự lưu khi save scene, theo dõi sculpt Unity Terrain
        static SdfTerrainBaker()
        {
            EditorApplication.update += OnUpdate;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            TerrainCallbacks.heightmapChanged += (_, _, _) => _heightVersion++;
        }

        // gắn terrain SDF vào Unity Terrain: nền theo độ cao terrain, height > 0 thì nới phần trên cho đủ cao
        public static void Link(SdfTerrain t, Terrain baseTerrain, float height = 0f)
        {
            Undo.RecordObjects(new Object[] { t, t.transform }, "Link SDF Terrain");
            t.transform.rotation = Quaternion.identity;
            var p = t.transform.position;
            HeightRange(baseTerrain, p, t.Size * 0.5f, out var min, out var max);
            var h = Mathf.Max(Mathf.Ceil(max - min + 20f), height);
            t.transform.position = new Vector3(p.x, min - 10f + h * 0.5f, p.z);

            var so = new SerializedObject(t);
            so.FindProperty("_baseTerrain").objectReferenceValue = baseTerrain;
            so.FindProperty("_size").vector3Value = new Vector3(t.Size.x, h, t.Size.z);
            var mat = LayerMaterial(t, baseTerrain);
            if (mat) so.FindProperty("_material").objectReferenceValue = mat;
            so.ApplyModifiedProperties();
            Refresh(t, true);
        }

        // độ cao thấp nhất, cao nhất (world) của heightmap trong vùng tâm p, nửa cạnh half
        private static void HeightRange(Terrain bt, Vector3 p, Vector3 half, out float min, out float max)
        {
            var td = bt.terrainData;
            var res = td.heightmapResolution;
            var tpos = bt.GetPosition();
            var x0 = Mathf.Clamp(Mathf.FloorToInt((p.x - half.x - tpos.x) / td.size.x * (res - 1)), 0, res - 1);
            var x1 = Mathf.Clamp(Mathf.CeilToInt((p.x + half.x - tpos.x) / td.size.x * (res - 1)), 0, res - 1);
            var z0 = Mathf.Clamp(Mathf.FloorToInt((p.z - half.z - tpos.z) / td.size.z * (res - 1)), 0, res - 1);
            var z1 = Mathf.Clamp(Mathf.CeilToInt((p.z + half.z - tpos.z) / td.size.z * (res - 1)), 0, res - 1);
            min = float.MaxValue;
            max = float.MinValue;
            foreach (var h in td.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1))
            {
                min = Mathf.Min(min, h);
                max = Mathf.Max(max, h);
            }
            min = min * td.size.y + tpos.y;
            max = max * td.size.y + tpos.y;
        }

        // phủ SDF lên toàn bộ Unity Terrain: gộp các vùng SDF cũ của terrain đó thành một rồi bake
        public static SdfTerrain CoverWhole(Terrain bt, Transform parent)
        {
            SdfTerrain keep = null;
            foreach (var t in SdfTerrainTools.All<SdfTerrain>())
            {
                if (t.BaseTerrain != bt) continue;
                if (!keep)
                {
                    keep = t;
                    continue;
                }
                MergeShapes(t, keep);
                Unlink(t);
                Undo.DestroyObjectImmediate(t.gameObject);
            }

            var size = bt.terrainData.size;
            var center = bt.GetPosition() + new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
            if (!keep)
            {
                keep = new GameObject("SdfTerrain").AddComponent<SdfTerrain>();
                Undo.RegisterCreatedObjectUndo(keep.gameObject, "Cover Terrain");
                var mat = SdfTerrainTools.DefaultMaterial();
                if (mat)
                {
                    var mso = new SerializedObject(keep);
                    mso.FindProperty("_material").objectReferenceValue = mat;
                    mso.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            if (parent) Undo.SetTransformParent(keep.transform, parent, "Cover Terrain");

            Undo.RecordObjects(new Object[] { keep, keep.transform }, "Cover Terrain");
            keep.transform.position = center;
            var so = new SerializedObject(keep);
            so.FindProperty("_size").vector3Value = new Vector3(size.x, keep.Size.y, size.z);
            if (size.x * size.z > 128f * 128f && keep.VoxelSize < 1f) so.FindProperty("_voxelSize").floatValue = 1f;
            so.ApplyModifiedProperties();

            try
            {
                EditorUtility.DisplayProgressBar("SDF Terrain", $"Đang phủ SDF lên {bt.name}...", 0.5f);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Link(keep, bt);
                Save(keep);
                Debug.Log($"[SdfTerrain] Phủ {bt.name}: {ChunkCounts(keep)} chunk, {watch.ElapsedMilliseconds} ms", keep);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            return keep;
        }

        // chuyển shape con của vùng from sang nhóm Shapes của vùng to
        private static void MergeShapes(SdfTerrain from, SdfTerrain to)
        {
            var src = from.transform.Find("Shapes");
            if (!src) return;
            var dst = SdfTerrainTools.ShapeRoot(to);
            for (var i = src.childCount - 1; i >= 0; i--) Undo.SetTransformParent(src.GetChild(i), dst, "Merge Shapes");
        }

        public const int MaxLayers = 8;
        private const string SplatKeyword = "_SPLAT_MAP";
        private static readonly int[] LayerIds = { Shader.PropertyToID("_Layer0"), Shader.PropertyToID("_Layer1"), Shader.PropertyToID("_Layer2"), Shader.PropertyToID("_Layer3"), Shader.PropertyToID("_Layer4"), Shader.PropertyToID("_Layer5"), Shader.PropertyToID("_Layer6"), Shader.PropertyToID("_Layer7") };
        private static readonly int[] LayerScaleIds = { Shader.PropertyToID("_LayerScale"), Shader.PropertyToID("_LayerScale2") };
        private static readonly int[] LayerOffsetIds = { Shader.PropertyToID("_LayerOffset"), Shader.PropertyToID("_LayerOffset2") };
        private static readonly int[] LayerSmoothIds = { Shader.PropertyToID("_LayerSmooth"), Shader.PropertyToID("_LayerSmooth2") };
        private static readonly int[] LayerMetalIds = { Shader.PropertyToID("_LayerMetal"), Shader.PropertyToID("_LayerMetal2") };
        private static readonly int[] SplatIds = { Shader.PropertyToID("_Splat0"), Shader.PropertyToID("_Splat1") };
        private static readonly int SplatOriginId = Shader.PropertyToID("_SplatOrigin");
        private static readonly int SplatSizeId = Shader.PropertyToID("_SplatSize");
        private static readonly int SplatMapId = Shader.PropertyToID("_SplatMap");
        private static readonly int AmbientMinId = Shader.PropertyToID("_AmbientMin");

        // tạo material riêng mang 8 lớp sơn, alphamap và độ lặp của Unity Terrain
        private static Material LayerMaterial(SdfTerrain t, Terrain bt)
        {
            if (!t.Material || !t.Material.HasProperty(LayerScaleIds[0])) return null;
            SdfTerrainTools.EnsureFolder(t.BakeFolder);
            var path = $"{t.BakeFolder}/{SceneName(t)}_{t.name}_{bt.name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(t.Material);
                AssetDatabase.CreateAsset(mat, path);
            }

            var td = bt.terrainData;
            var layers = td.terrainLayers;
            for (var g = 0; g < 2; g++)
            {
                var scale = Vector4.zero;
                var offset = Vector4.zero;
                var smooth = Vector4.zero;
                var metal = Vector4.zero;
                for (var k = 0; k < 4; k++)
                {
                    var i = g * 4 + k;
                    var layer = i < layers.Length ? layers[i] : null;
                    if (mat.HasProperty(LayerIds[i])) mat.SetTexture(LayerIds[i], layer ? layer.diffuseTexture : null);
                    if (!layer) continue;
                    var tile = Mathf.Max(0.01f, layer.tileSize.x);
                    scale[k] = 1f / tile;
                    offset[k] = layer.tileOffset.x / tile;
                    smooth[k] = layer.smoothness;
                    metal[k] = layer.metallic;
                }
                mat.SetVector(LayerScaleIds[g], scale);
                mat.SetVector(LayerOffsetIds[g], offset);
                mat.SetVector(LayerSmoothIds[g], smooth);
                mat.SetVector(LayerMetalIds[g], metal);
            }

            var splats = td.alphamapTextures;
            for (var g = 0; g < 2; g++) mat.SetTexture(SplatIds[g], g < splats.Length ? splats[g] : null);
            var hasSplat = splats.Length > 0 && mat.HasProperty(SplatMapId);
            mat.SetFloat(SplatMapId, hasSplat ? 1f : 0f);
            if (hasSplat) mat.EnableKeyword(SplatKeyword);
            else mat.DisableKeyword(SplatKeyword);
            mat.SetColor(AmbientMinId, Color.black);
            mat.SetVector(SplatOriginId, bt.GetPosition());
            mat.SetVector(SplatSizeId, td.size);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // gỡ khỏi Unity Terrain, lấp lại lỗ đã đục
        public static void Unlink(SdfTerrain t)
        {
            var so = new SerializedObject(t);
            so.FindProperty("_baseTerrain").objectReferenceValue = null;
            so.ApplyModifiedProperties();
            if (t.Material && t.Material.IsKeywordEnabled(SplatKeyword))
            {
                t.Material.DisableKeyword(SplatKeyword);
                t.Material.SetFloat(SplatMapId, 0f);
                EditorUtility.SetDirty(t.Material);
            }
            Refresh(t, true);
        }

        // đục lỗ Unity Terrain đúng vùng SDF, lấp lỗ cũ nếu vùng đổi
        private static void SyncHoles(SdfTerrain t)
        {
            var so = new SerializedObject(t);
            var holeTerrain = so.FindProperty("_holeTerrain");
            var holeRect = so.FindProperty("_holeRect");
            var old = holeRect.rectIntValue;
            var oldTerrain = (Terrain)holeTerrain.objectReferenceValue;
            if (oldTerrain && old.width > 0 && old.height > 0) SetHoles(oldTerrain, old, true);

            var rect = new RectInt();
            var bt = t.BaseTerrain;
            if (bt)
            {
                var td = bt.terrainData;
                var res = td.holesResolution;
                var cellX = td.size.x / res;
                var cellZ = td.size.z / res;
                var tpos = bt.GetPosition();
                var p = t.transform.position;
                var half = t.Size * 0.5f;
                var v = t.VoxelSize;
                var x0 = Mathf.Clamp(Mathf.CeilToInt((p.x - half.x + v - tpos.x) / cellX), 0, res);
                var x1 = Mathf.Clamp(Mathf.FloorToInt((p.x + half.x - 2f * v - tpos.x) / cellX), 0, res);
                var z0 = Mathf.Clamp(Mathf.CeilToInt((p.z - half.z + v - tpos.z) / cellZ), 0, res);
                var z1 = Mathf.Clamp(Mathf.FloorToInt((p.z + half.z - 2f * v - tpos.z) / cellZ), 0, res);
                if (x1 > x0 && z1 > z0) rect = new RectInt(x0, z0, x1 - x0, z1 - z0);
                if (rect.width > 0) SetHoles(bt, rect, false);
            }

            holeTerrain.objectReferenceValue = bt;
            holeRect.rectIntValue = rect;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // lấp (isSurface) hoặc đục một vùng ô lỗ của terrain
        private static void SetHoles(Terrain terrain, RectInt r, bool isSurface)
        {
            var td = terrain.terrainData;
            var map = new bool[r.height, r.width];
            if (isSurface)
            {
                for (var z = 0; z < r.height; z++)
                for (var x = 0; x < r.width; x++)
                    map[z, x] = true;
            }
            td.SetHoles(r.x, r.y, map);
            EditorUtility.SetDirty(td);
        }

        // kiểm tra định kỳ các terrain bật live preview
        private static void OnUpdate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < _nextCheck) return;
            _nextCheck = EditorApplication.timeSinceStartup + CheckInterval;
            var terrains = SdfTerrainTools.All<SdfTerrain>();
            if (terrains.Length == 0) return;
            var shapes = SdfTerrainTools.All<SdfShape>();
            foreach (var t in terrains)
            {
                if (t.IsLivePreview) Refresh(t, false, shapes);
            }
        }

        // ghi mesh xuống asset trước khi scene được lưu
        private static void OnSceneSaving(Scene scene, string path)
        {
            foreach (var t in SdfTerrainTools.All<SdfTerrain>())
            {
                if (t.gameObject.scene == scene && States.TryGetValue(t, out var s) && s.IsUnsaved) Save(t);
            }
        }

        // dựng lại toàn bộ rồi lưu asset
        public static void Bake(SdfTerrain t)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var count = Refresh(t, true);
            Save(t);
            Debug.Log($"[SdfTerrain] Bake {t.name}: {count} chunk, {watch.ElapsedMilliseconds} ms", t);
        }

        // dựng lại các chunk bị ảnh hưởng, trả về số chunk đã dựng
        public static int Refresh(SdfTerrain t, bool isForce, SdfShape[] shapes = null)
        {
            var voxel = t.VoxelSize;
            var n = t.ChunkCells;
            if (t.BaseTerrain && t.transform.rotation != Quaternion.identity) t.transform.rotation = Quaternion.identity;
            var hash = SettingsHash(t);
            var hasState = States.TryGetValue(t, out var state);
            if (!hasState)
            {
                state = new State();
                States[t] = state;
            }

            var isSettingsChanged = hasState && state.SettingsHash != hash;
            if (!isForce && isSettingsChanged && GUIUtility.hotControl != 0) return 0;
            var isAll = isForce || isSettingsChanged;
            if (isAll || t.HoleTerrain != t.BaseTerrain) SyncHoles(t);
            var field = SdfField.From(t, voxel * 2f, shapes ?? SdfTerrainTools.All<SdfShape>(), false);
            var counts = ChunkCounts(t);
            var gridMin = -t.Size * 0.5f;
            var dirty = new HashSet<Vector3Int>();
            if (isAll)
            {
                for (var z = 0; z < counts.z; z++)
                for (var y = 0; y < counts.y; y++)
                for (var x = 0; x < counts.x; x++)
                    dirty.Add(new Vector3Int(x, y, z));
            }
            else if (hasState)
            {
                Diff(state.Shapes, field.Shapes, gridMin, voxel * n, counts, dirty);
                Diff(field.Shapes, state.Shapes, gridMin, voxel * n, counts, dirty);
            }
            state.SettingsHash = hash;
            state.Shapes = field.Shapes;
            if (dirty.Count == 0) return 0;
            if (t.BaseTerrain) field.LoadHeights(t, voxel * 2f);
            Rebuild(t, field, dirty, isAll);
            return dirty.Count;
        }

        // dựng mesh các chunk trong danh sách rồi gán vào scene
        private static void Rebuild(SdfTerrain t, SdfField field, HashSet<Vector3Int> dirty, bool isAll)
        {
            var voxel = t.VoxelSize;
            var n = t.ChunkCells;
            var gridMin = -t.Size * 0.5f;
            var coords = new List<Vector3Int>(dirty);
            var results = new SdfChunkMesh[coords.Count];
            Parallel.For(0, coords.Count, i => results[i] = SdfMesher.Build(field, coords[i], n, voxel, gridMin));

            var root = ChunkRoot(t);
            var chunks = new Dictionary<string, Transform>();
            foreach (Transform c in root) chunks[c.name] = c;
            if (isAll) RemoveOutside(chunks, ChunkCounts(t));
            var assetPath = AssetPath(t);
            foreach (var r in results) Apply(t, root, chunks, r, assetPath);

            if (States.TryGetValue(t, out var state)) state.IsUnsaved = true;
            EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
        }

        // cập nhật material SDF theo danh sách texture mới của Unity Terrain
        public static void SyncLayers(Terrain bt)
        {
            foreach (var t in SdfTerrainTools.All<SdfTerrain>())
            {
                if (t.BaseTerrain != bt) continue;
                var mat = LayerMaterial(t, bt);
                if (!mat || t.Material == mat) continue;
                var so = new SerializedObject(t);
                so.FindProperty("_material").objectReferenceValue = mat;
                so.ApplyModifiedProperties();
            }
        }

        // có vùng SDF nào đang lấy màu từ Unity Terrain này không
        public static bool HasLinked(Terrain bt)
        {
            foreach (var t in SdfTerrainTools.All<SdfTerrain>())
            {
                if (t.BaseTerrain == bt) return true;
            }
            return false;
        }

        // đánh dấu chunk chạm vào shape có trong a mà không còn y nguyên trong b
        private static void Diff(SdfShapeData[] a, SdfShapeData[] b, Vector3 gridMin, float chunkSize, Vector3Int counts, HashSet<Vector3Int> dirty)
        {
            if (a == null) return;
            foreach (var s in a)
            {
                var isSame = false;
                if (b != null)
                {
                    foreach (var o in b)
                    {
                        if (!s.SameAs(in o)) continue;
                        isSame = true;
                        break;
                    }
                }
                if (isSame) continue;

                var min = Vector3Int.FloorToInt((s.BMin - gridMin) / chunkSize);
                var max = Vector3Int.FloorToInt((s.BMax - gridMin) / chunkSize);
                min = Vector3Int.Max(min, Vector3Int.zero);
                max = Vector3Int.Min(max, counts - Vector3Int.one);
                for (var z = min.z; z <= max.z; z++)
                for (var y = min.y; y <= max.y; y++)
                for (var x = min.x; x <= max.x; x++)
                    dirty.Add(new Vector3Int(x, y, z));
            }
        }

        // gán kết quả mesh vào GameObject chunk
        private static void Apply(SdfTerrain t, Transform root, Dictionary<string, Transform> chunks, SdfChunkMesh r, string assetPath)
        {
            var name = $"Chunk_{r.Coord.x}_{r.Coord.y}_{r.Coord.z}";
            chunks.TryGetValue(name, out var chunk);
            if (r.Tris.Count == 0)
            {
                if (chunk) DestroyChunk(chunk);
                return;
            }

            if (!chunk)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                go.layer = t.gameObject.layer;
                chunk = go.transform;
                chunk.SetParent(root, false);
                chunks[name] = chunk;
            }

            var filter = chunk.GetComponent<MeshFilter>();
            var mesh = filter.sharedMesh;
            if (!mesh || (AssetDatabase.Contains(mesh) && AssetDatabase.GetAssetPath(mesh) != assetPath)) mesh = new Mesh { name = name };
            mesh.Clear();
            mesh.indexFormat = r.Verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(r.Verts);
            mesh.SetNormals(r.Normals);
            mesh.SetColors(r.Colors);
            mesh.SetTriangles(r.Tris, 0);
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;

            var renderer = chunk.GetComponent<MeshRenderer>();
            if (renderer.sharedMaterial != t.Material) renderer.sharedMaterial = t.Material;
            var col = chunk.GetComponent<MeshCollider>();
            col.sharedMesh = null;
            col.sharedMesh = mesh;
        }

        // xoá chunk nằm ngoài lưới mới
        private static void RemoveOutside(Dictionary<string, Transform> chunks, Vector3Int counts)
        {
            var remove = new List<string>();
            foreach (var kv in chunks)
            {
                var parts = kv.Key.Split('_');
                var isValid = parts.Length == 4 && int.TryParse(parts[1], out var x) && int.TryParse(parts[2], out var y) && int.TryParse(parts[3], out var z) && x < counts.x && y < counts.y && z < counts.z;
                if (!isValid) remove.Add(kv.Key);
            }
            foreach (var k in remove)
            {
                DestroyChunk(chunks[k]);
                chunks.Remove(k);
            }
        }

        // xoá chunk cùng mesh của nó
        private static void DestroyChunk(Transform chunk)
        {
            var mesh = chunk.GetComponent<MeshFilter>() ? chunk.GetComponent<MeshFilter>().sharedMesh : null;
            if (mesh && !AssetDatabase.Contains(mesh)) Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(chunk.gameObject);
        }

        // ghi mọi mesh chunk vào một file asset, dọn mesh thừa
        public static void Save(SdfTerrain t)
        {
            var path = AssetPath(t);
            SdfTerrainTools.EnsureFolder(t.BakeFolder);
            if (!AssetDatabase.LoadMainAssetAtPath(path)) AssetDatabase.CreateAsset(new Mesh { name = "SdfTerrainRoot" }, path);

            var used = new HashSet<Mesh>();
            foreach (Transform c in ChunkRoot(t))
            {
                var mesh = c.GetComponent<MeshFilter>().sharedMesh;
                if (!mesh) continue;
                if (!AssetDatabase.Contains(mesh)) AssetDatabase.AddObjectToAsset(mesh, path);
                EditorUtility.SetDirty(mesh);
                used.Add(mesh);
            }
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (o is Mesh m && !AssetDatabase.IsMainAsset(m) && !used.Contains(m)) Object.DestroyImmediate(m, true);
            }
            AssetDatabase.SaveAssets();
            if (States.TryGetValue(t, out var s)) s.IsUnsaved = false;
        }

        // xoá toàn bộ chunk đã dựng
        public static void Clear(SdfTerrain t)
        {
            var root = ChunkRoot(t);
            for (var i = root.childCount - 1; i >= 0; i--) DestroyChunk(root.GetChild(i));
            States.Remove(t);
            EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
        }

        // số chunk theo từng trục
        public static Vector3Int ChunkCounts(SdfTerrain t)
        {
            var cells = t.Size / (t.VoxelSize * t.ChunkCells);
            return new Vector3Int(Mathf.Max(1, Mathf.CeilToInt(cells.x)), Mathf.Max(1, Mathf.CeilToInt(cells.y)), Mathf.Max(1, Mathf.CeilToInt(cells.z)));
        }

        // lấy hoặc tạo object chứa chunk
        private static Transform ChunkRoot(SdfTerrain t)
        {
            var root = t.transform.Find(ChunkRootName);
            if (root) return root;
            root = new GameObject(ChunkRootName).transform;
            root.SetParent(t.transform, false);
            return root;
        }

        // đường dẫn file asset chứa mesh của terrain
        private static string AssetPath(SdfTerrain t) => $"{t.BakeFolder}/{SceneName(t)}_{t.name}.asset";

        // tên scene chứa terrain, Untitled nếu chưa lưu
        private static string SceneName(SdfTerrain t) => string.IsNullOrEmpty(t.gameObject.scene.name) ? "Untitled" : t.gameObject.scene.name;

        // hash các thông số terrain làm đổi toàn bộ mesh
        private static int SettingsHash(SdfTerrain t)
        {
            var h = t.Size.GetHashCode();
            h = h * 31 + t.transform.position.GetHashCode();
            h = h * 31 + t.transform.rotation.GetHashCode();
            h = h * 31 + (t.BaseTerrain ? t.BaseTerrain.GetHashCode() + _heightVersion : 0);
            h = h * 31 + t.VoxelSize.GetHashCode();
            h = h * 31 + t.ChunkCells;
            h = h * 31 + t.HasGround.GetHashCode();
            h = h * 31 + t.GroundHeight.GetHashCode();
            h = h * 31 + t.NoiseHeight.GetHashCode();
            h = h * 31 + t.NoiseScale.GetHashCode();
            h = h * 31 + t.IsCloseEdges.GetHashCode();
            h = h * 31 + (t.Material ? t.Material.GetHashCode() : 0);
            return h;
        }
    }
}
