using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Vtcong.Sdf.Editor
{
    internal static class SdfTerrainTools
    {
        public const string PresetFolder = "Packages/com.vtcong.orther/SdfTerrain/Presets";
        public const string ProjectFolder = "Assets/SdfTerrain";
        public const string ProjectPresetFolder = ProjectFolder + "/Presets";
        private const string PackageMaterialPath = "Packages/com.vtcong.orther/SdfTerrain/Art/SdfTerrain.mat";
        private const string MaterialPath = ProjectFolder + "/SdfTerrain.mat";

        private const float GrowLimit = 32f;
        public static Terrain DefaultBase;
        public static Transform DefaultParent;

        // mọi object loại T trong các scene đang mở
        public static T[] All<T>() where T : Object
        {
#if UNITY_6000_4_OR_NEWER
            return Object.FindObjectsByType<T>();
#else
            return Object.FindObjectsByType<T>(FindObjectsSortMode.None);
#endif
        }

        // material mặc định của project, chưa có thì chép từ package ra để sửa được
        public static Material DefaultMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat) return mat;
            EnsureFolder(ProjectFolder);
            AssetDatabase.CopyAsset(PackageMaterialPath, MaterialPath);
            return AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        }

        // tạo folder lồng nhau nếu chưa có
        public static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = System.IO.Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }

        // terrain có vùng chứa shape, null nếu không có
        public static SdfTerrain FindTerrain(SdfShape shape)
        {
            foreach (var t in SdfTerrainTools.All<SdfTerrain>())
            {
                if (t.gameObject.scene != shape.gameObject.scene) continue;
                var d = SdfField.ToLocal(t, shape, 0f);
                if (SdfField.Overlaps(in d, t.Size * 0.5f)) return t;
            }
            return null;
        }

        // terrain gần điểm nhất
        public static SdfTerrain NearestTerrain(Vector3 point)
        {
            SdfTerrain best = null;
            var bestDist = float.MaxValue;
            foreach (var t in SdfTerrainTools.All<SdfTerrain>())
            {
                var dist = (t.transform.position - point).sqrMagnitude;
                if (dist >= bestDist) continue;
                bestDist = dist;
                best = t;
            }
            return best;
        }

        // nới kích thước terrain để chứa trọn shape
        public static void GrowToFit(SdfTerrain t, SdfShape shape)
        {
            var d = SdfField.ToLocal(t, shape, t.VoxelSize * 2f);
            var chunk = t.VoxelSize * t.ChunkCells;
            var size = t.Size;
            for (var i = 0; i < 3; i++)
            {
                var need = 2f * Mathf.Max(Mathf.Abs(d.BMin[i]), Mathf.Abs(d.BMax[i]));
                if (need > size[i]) size[i] = Mathf.Ceil(need / chunk) * chunk;
            }
            var so = new SerializedObject(t);
            so.FindProperty("_size").vector3Value = size;
            so.ApplyModifiedProperties();
        }

        // điểm trên mặt đất dưới tia: ưu tiên mesh SDF, rồi collider khác, cuối cùng mặt phẳng đất của terrain
        public static Vector3 SurfacePoint(Ray ray)
        {
            var best = float.MaxValue;
            foreach (var t in SdfTerrainTools.All<SdfTerrain>())
            {
                foreach (var col in t.GetComponentsInChildren<MeshCollider>())
                {
                    if (col.Raycast(ray, out var hit, 2000f) && hit.distance < best) best = hit.distance;
                }
            }
            if (best < float.MaxValue) return ray.GetPoint(best);
            if (Physics.Raycast(ray, out var any, 2000f)) return any.point;

            var nearest = NearestTerrain(ray.origin);
            var y = nearest ? nearest.transform.position.y + nearest.GroundHeight : 0f;
            var plane = new Plane(Vector3.up, new Vector3(0f, y, 0f));
            return plane.Raycast(ray, out var enter) ? ray.GetPoint(enter) : ray.origin + ray.direction * 20f;
        }

        // điểm mặt đất ở tâm Scene view
        public static Vector3 SceneViewCenterPoint()
        {
            var view = SceneView.lastActiveSceneView;
            if (!view) return Vector3.zero;
            var cam = view.camera.transform;
            return SurfacePoint(new Ray(cam.position, cam.forward));
        }

        // tạo terrain mới tại điểm; gắn vào DefaultBase hoặc Unity Terrain bên dưới, làm con DefaultParent
        public static SdfTerrain CreateTerrain(Vector3 groundPoint)
        {
            var baseTerrain = DefaultBase ? DefaultBase : UnityTerrainAt(groundPoint);
            if (baseTerrain && UnityTerrainAt(groundPoint) != baseTerrain) groundPoint = baseTerrain.GetPosition() + baseTerrain.terrainData.size * 0.5f;

            var go = new GameObject("SdfTerrain");
            if (DefaultParent) go.transform.SetParent(DefaultParent, false);
            go.transform.position = groundPoint;
            var t = go.AddComponent<SdfTerrain>();
            var mat = DefaultMaterial();
            if (mat)
            {
                var so = new SerializedObject(t);
                so.FindProperty("_material").objectReferenceValue = mat;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Undo.RegisterCreatedObjectUndo(go, "Create SDF Terrain");
            if (baseTerrain) SdfTerrainBaker.Link(t, baseTerrain);
            else SdfTerrainBaker.Refresh(t, true);
            return t;
        }

        // Unity Terrain có vùng xz chứa điểm, null nếu không có
        public static Terrain UnityTerrainAt(Vector3 point)
        {
            foreach (var terrain in Terrain.activeTerrains)
            {
                var p = terrain.GetPosition();
                var s = terrain.terrainData.size;
                if (point.x >= p.x && point.x <= p.x + s.x && point.z >= p.z && point.z <= p.z + s.z) return terrain;
            }
            return null;
        }

        // đặt preset tại điểm, gom vào nhóm Shapes của terrain gần nhất, tự tạo hoặc nới terrain
        public static GameObject PlacePreset(GameObject prefab, Vector3 point)
        {
            var terrain = NearestTerrain(point);
            if (!terrain || DistanceOutside(terrain, point) > GrowLimit) terrain = CreateTerrain(point);

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, terrain.gameObject.scene);
            go.transform.position = point;
            go.transform.SetParent(ShapeRoot(terrain), true);
            Undo.RegisterCreatedObjectUndo(go, "Place " + prefab.name);
            FitShapes(go);

            var single = go.GetComponentsInChildren<SdfShape>();
            Selection.activeGameObject = single.Length == 1 ? single[0].gameObject : go;
            return go;
        }

        // khoảng cách ngang từ điểm tới mép vùng terrain, 0 nếu ở trong
        private static float DistanceOutside(SdfTerrain t, Vector3 point)
        {
            var local = Quaternion.Inverse(t.transform.rotation) * (point - t.transform.position);
            var half = t.Size * 0.5f;
            var dx = Mathf.Max(Mathf.Abs(local.x) - half.x, 0f);
            var dz = Mathf.Max(Mathf.Abs(local.z) - half.z, 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // nới terrain cho mọi shape của object nằm ngoài vùng
        public static void FitShapes(GameObject go)
        {
            foreach (var s in go.GetComponentsInChildren<SdfShape>())
            {
                if (FindTerrain(s)) continue;
                var t = NearestTerrain(s.transform.position);
                if (!t) continue;
                Undo.RecordObject(t, "Grow SDF Terrain");
                GrowToFit(t, s);
            }
        }

        // nhóm chứa shape dưới terrain (EditorOnly, không vào build)
        public static Transform ShapeRoot(SdfTerrain t)
        {
            var root = t.transform.Find("Shapes");
            if (root) return root;
            root = new GameObject("Shapes") { tag = "EditorOnly" }.transform;
            root.SetParent(t.transform, false);
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Create Shapes");
            EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
            return root;
        }
    }
}
