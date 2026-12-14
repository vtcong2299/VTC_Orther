using UnityEditor;
using UnityEngine;

namespace Vtcong.Sdf.Editor
{
    [CustomEditor(typeof(SdfTerrain))]
    internal sealed class SdfTerrainEditor : UnityEditor.Editor
    {
        // vẽ thông số, cảnh báo shape ngoài vùng và các nút thao tác
        public override void OnInspectorGUI()
        {
            var t = (SdfTerrain)target;
            if (GUILayout.Button("Mở bảng shape (Ctrl+Shift+T)", GUILayout.Height(30))) SdfPaletteWindow.Open();

            var outside = 0;
            foreach (var s in SdfTerrainTools.All<SdfShape>())
            {
                if (s.gameObject.scene == t.gameObject.scene && !SdfTerrainTools.FindTerrain(s)) outside++;
            }
            if (outside > 0)
            {
                EditorGUILayout.HelpBox($"{outside} shape nằm ngoài vùng terrain (khung vàng), không có tác dụng.", MessageType.Warning);
                if (GUILayout.Button("Nới vùng terrain bao hết shape")) GrowAll(t);
            }

            EditorGUILayout.Space();
            if (t.BaseTerrain)
            {
                EditorGUILayout.HelpBox($"Nền lấy từ '{t.BaseTerrain.name}', vùng này đã được đục lỗ trên terrain. Gỡ trước khi xoá object này để lấp lại lỗ.", MessageType.Info);
                if (GUILayout.Button("Gỡ khỏi Unity Terrain (lấp lại lỗ)")) SdfTerrainBaker.Unlink(t);
            }
            else
            {
                var under = SdfTerrainTools.UnityTerrainAt(t.transform.position);
                if (under && GUILayout.Button($"Vẽ tiếp trên Unity Terrain '{under.name}'")) SdfTerrainBaker.Link(t, under);
            }

            EditorGUILayout.Space();
            DrawDefaultInspector();

            EditorGUILayout.Space();
            var counts = SdfTerrainBaker.ChunkCounts(t);
            EditorGUILayout.HelpBox($"Lưới {counts.x}x{counts.y}x{counts.z} chunk. Mặt đất nằm ở độ cao của object này (+ Ground Height).", MessageType.None);
            if (GUILayout.Button("Dời terrain tới tâm Scene view"))
            {
                Undo.RecordObject(t.transform, "Move SDF Terrain");
                t.transform.position = SdfTerrainTools.SceneViewCenterPoint();
            }
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Bake", GUILayout.Height(28))) SdfTerrainBaker.Bake(t);
            if (GUILayout.Button("Clear", GUILayout.Height(28), GUILayout.Width(70))) SdfTerrainBaker.Clear(t);
            EditorGUILayout.EndHorizontal();
        }

        // nới terrain cho mọi shape đang nằm ngoài
        private static void GrowAll(SdfTerrain t)
        {
            Undo.RecordObject(t, "Grow SDF Terrain");
            foreach (var s in SdfTerrainTools.All<SdfShape>())
            {
                if (s.gameObject.scene == t.gameObject.scene && !SdfTerrainTools.FindTerrain(s)) SdfTerrainTools.GrowToFit(t, s);
            }
        }
    }
}
