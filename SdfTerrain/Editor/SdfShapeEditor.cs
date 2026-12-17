using UnityEditor;
using UnityEngine;

namespace Vtcong.Sdf.Editor
{
    [CustomEditor(typeof(SdfShape)), CanEditMultipleObjects]
    internal sealed class SdfShapeEditor : UnityEditor.Editor
    {
        private static readonly string[] OpLabels = { "Đắp đất", "Khoét" };
        private static readonly string[] TypeLabels = { "Cầu / ellipsoid", "Capsule", "Hộp", "Trụ" };
        private static readonly Color AddColor = new(0.3f, 1f, 0.3f);
        private static readonly Color CutColor = new(1f, 0.35f, 0.25f);
        private static readonly Color OutsideColor = new(1f, 0.9f, 0.1f);

        private SerializedProperty _type;
        private SerializedProperty _isSubtract;
        private SerializedProperty _smooth;
        private SerializedProperty _roundness;

        // lấy các field cần vẽ
        private void OnEnable()
        {
            _type = serializedObject.FindProperty("_type");
            _isSubtract = serializedObject.FindProperty("_isSubtract");
            _smooth = serializedObject.FindProperty("_smooth");
            _roundness = serializedObject.FindProperty("_roundness");
        }

        // inspector gọn: đắp/khoét, hình, kích thước theo mét, độ mềm
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var shape = (SdfShape)target;

            EditorGUI.showMixedValue = _isSubtract.hasMultipleDifferentValues;
            var op = GUILayout.Toolbar(_isSubtract.boolValue ? 1 : 0, OpLabels, GUILayout.Height(26));
            if (op != (_isSubtract.boolValue ? 1 : 0)) _isSubtract.boolValue = op == 1;

            EditorGUI.showMixedValue = _type.hasMultipleDifferentValues;
            var type = EditorGUILayout.Popup("Hình", _type.enumValueIndex, TypeLabels);
            if (type != _type.enumValueIndex) _type.enumValueIndex = type;
            EditorGUI.showMixedValue = false;

            EditorGUILayout.PropertyField(_smooth, new GUIContent("Độ mềm (m)", "Bán kính hoà vào đất. 0 = cạnh sắc."));
            if ((SdfShapeType)_type.enumValueIndex == SdfShapeType.Box) EditorGUILayout.PropertyField(_roundness, new GUIContent("Bo góc (m)"));
            serializedObject.ApplyModifiedProperties();

            if (targets.Length == 1) DrawSize(shape);

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Về mặt đất gốc")) SnapDown();
            if (GUILayout.Button("Mở bảng shape")) SdfPaletteWindow.Open();
            EditorGUILayout.EndHorizontal();

            if (!SdfTerrainTools.FindTerrain(shape))
            {
                EditorGUILayout.HelpBox("Shape nằm ngoài mọi SDF Terrain nên không có tác dụng.", MessageType.Warning);
                if (GUILayout.Button("Nới terrain gần nhất để chứa shape")) SdfTerrainTools.FitShapes(shape.gameObject);
            }
        }

        // ô nhập kích thước theo mét, ghi vào localScale
        private static void DrawSize(SdfShape shape)
        {
            var tr = shape.transform;
            var s = tr.localScale;
            EditorGUI.BeginChangeCheck();
            switch (shape.Type)
            {
                case SdfShapeType.Capsule:
                case SdfShapeType.Cylinder:
                    var diameter = EditorGUILayout.FloatField("Đường kính (m)", s.x);
                    var length = EditorGUILayout.FloatField("Chiều dài (m)", s.y);
                    s = new Vector3(diameter, length, diameter);
                    break;
                default:
                    s = EditorGUILayout.Vector3Field("Kích thước (m)", s);
                    break;
            }
            if (!EditorGUI.EndChangeCheck()) return;
            Undo.RecordObject(tr, "Resize Shape");
            tr.localScale = new Vector3(Mathf.Max(0.1f, s.x), Mathf.Max(0.1f, s.y), Mathf.Max(0.1f, s.z));
        }

        // đưa tâm shape về độ cao mặt đất gốc của terrain
        private void SnapDown()
        {
            foreach (var o in targets)
            {
                var shape = (SdfShape)o;
                var tr = shape.transform;
                var terrain = SdfTerrainTools.FindTerrain(shape);
                if (!terrain) terrain = SdfTerrainTools.NearestTerrain(tr.position);
                if (!terrain) continue;
                Undo.RecordObject(tr, "Snap Shape");
                tr.position = new Vector3(tr.position.x, terrain.transform.position.y + terrain.GroundHeight, tr.position.z);
            }
        }

        // vẽ khung shape: xanh đắp, đỏ khoét, vàng là nằm ngoài terrain
        [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.Pickable)]
        private static void DrawShapeGizmo(SdfShape shape, GizmoType gizmoType)
        {
            var isSelected = (gizmoType & GizmoType.Selected) != 0;
            var color = !SdfTerrainTools.FindTerrain(shape, true) ? OutsideColor : shape.IsSubtract ? CutColor : AddColor;
            color.a = isSelected ? 1f : 0.4f;
            Gizmos.color = color;

            var t = shape.transform;
            var s = t.lossyScale;
            s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            switch (shape.Type)
            {
                case SdfShapeType.Sphere:
                    Gizmos.matrix = Matrix4x4.TRS(t.position, t.rotation, s);
                    Gizmos.DrawWireSphere(Vector3.zero, 0.5f);
                    break;
                case SdfShapeType.Box:
                    Gizmos.matrix = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
                    Gizmos.DrawWireCube(Vector3.zero, s);
                    break;
                default:
                    Gizmos.matrix = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
                    DrawRound(s, shape.Type == SdfShapeType.Capsule);
                    break;
            }
            Gizmos.matrix = Matrix4x4.identity;
        }

        // vẽ khung capsule hoặc trụ dọc trục Y
        private static void DrawRound(Vector3 s, bool isCapsule)
        {
            var r = s.x * 0.5f;
            var h = isCapsule ? Mathf.Max(s.y * 0.5f - r, 0f) : s.y * 0.5f;
            var top = Vector3.up * h;
            if (isCapsule)
            {
                Gizmos.DrawWireSphere(top, r);
                Gizmos.DrawWireSphere(-top, r);
            }
            const int Seg = 16;
            for (var i = 0; i < Seg; i++)
            {
                var a0 = i * Mathf.PI * 2f / Seg;
                var a1 = (i + 1) * Mathf.PI * 2f / Seg;
                var p0 = new Vector3(Mathf.Cos(a0) * r, 0f, Mathf.Sin(a0) * r);
                var p1 = new Vector3(Mathf.Cos(a1) * r, 0f, Mathf.Sin(a1) * r);
                Gizmos.DrawLine(p0 + top, p1 + top);
                Gizmos.DrawLine(p0 - top, p1 - top);
                if (i % 4 == 0) Gizmos.DrawLine(p0 + top, p0 - top);
            }
        }
    }
}
