using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Sdf.Editor
{
    internal sealed class SdfPaletteWindow : EditorWindow
    {
        private const string DragKey = "SdfPreset";
        private const float CellWidth = 110f;
        private const float CellHeight = 50f;

        private readonly List<(string Folder, List<GameObject> Prefabs)> _groups = new();
        private readonly Dictionary<GameObject, Bounds> _baseBounds = new();
        private Vector2 _scroll;
        private GameObject _pressed;
        private bool _isDragging;
        private Vector3 _dragPoint;
        [SerializeField] private Terrain _baseRef;
        [SerializeField] private Transform _parentRef;
        [SerializeField] private List<string> _sizeKeys = new();
        [SerializeField] private List<Vector3> _sizeValues = new();
        [SerializeField] private bool _isRandomYaw;
        private bool _isBrush;
        private GameObject _selected;
        private bool _hasBrushPoint;
        private Vector3 _brushPoint;
        private GUIStyle _cellStyle;

        // mở bảng shape
        [MenuItem("VTC/SDF Terrain Painter %#t", priority = 22)]
        public static void Open() => GetWindow<SdfPaletteWindow>("SDF Shapes").Show();

        // tạo nhanh terrain từ menu GameObject
        [MenuItem("GameObject/VTC/SDF Terrain", false, 10)]
        private static void CreateTerrainMenu()
        {
            Selection.activeGameObject = SdfTerrainTools.CreateTerrain(SdfTerrainTools.SceneViewCenterPoint()).gameObject;
            Open();
        }

        // nạp preset và nghe sự kiện kéo thả trong Scene view
        private void OnEnable()
        {
            Reload();
            SceneView.duringSceneGui += OnSceneGui;
        }

        // bỏ nghe Scene view
        private void OnDisable() => SceneView.duringSceneGui -= OnSceneGui;

        // nạp lại khi project đổi (thêm/xoá prefab preset)
        private void OnProjectChange()
        {
            Reload();
            Repaint();
        }

        // nạp preset có sẵn trong package và preset riêng của project
        private void Reload()
        {
            _groups.Clear();
            _baseBounds.Clear();
            Scan(SdfTerrainTools.PresetFolder);
            Scan(SdfTerrainTools.ProjectPresetFolder);
        }

        // quét folder preset, mỗi folder con là một nhóm, trùng tên nhóm thì gộp
        private void Scan(string root)
        {
            if (!AssetDatabase.IsValidFolder(root)) return;
            foreach (var folder in AssetDatabase.GetSubFolders(root))
            {
                var key = System.IO.Path.GetFileName(folder);
                var list = _groups.Find(g => g.Folder == key).Prefabs;
                var isNew = list == null;
                list ??= new List<GameObject>();
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
                {
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    if (go && go.GetComponentInChildren<SdfShape>(true)) list.Add(go);
                }
                if (isNew && list.Count > 0) _groups.Add((key, list));
            }
        }

        // vẽ bảng: terrain nền, chế độ vẽ, kích thước shape đang chọn, các nhóm preset
        private void OnGUI()
        {
            _baseRef = (Terrain)EditorGUILayout.ObjectField(new GUIContent("Unity Terrain nền", "Terrain có sẵn để vẽ lên. Để trống: tự lấy terrain dưới điểm đặt, không có thì nền phẳng."), _baseRef, typeof(Terrain), true);
            _parentRef = (Transform)EditorGUILayout.ObjectField(new GUIContent("Parent", "Object cha của SDF Terrain mới tạo"), _parentRef, typeof(Transform), true);
            SdfTerrainTools.DefaultBase = _baseRef;
            SdfTerrainTools.DefaultParent = _parentRef;
            using (new EditorGUI.DisabledScope(!_baseRef))
            {
                var label = _baseRef ? $"Phủ SDF toàn bộ '{_baseRef.name}' + Bake" : "Phủ SDF toàn bộ terrain (kéo terrain vào ô trên)";
                if (GUILayout.Button(new GUIContent(label, "Gắn một SDF Terrain phủ hết Unity Terrain nền, gộp các vùng SDF cũ của terrain đó, đục lỗ và bake toàn bộ chunk"), GUILayout.Height(24)))
                {
                    Selection.activeGameObject = SdfTerrainBaker.CoverWhole(_baseRef, _parentRef).gameObject;
                    GUIUtility.ExitGUI();
                }
            }
            EditorGUILayout.Space(2);

            var prevBg = GUI.backgroundColor;
            GUI.backgroundColor = _isBrush ? new Color(0.3f, 0.9f, 0.3f) : new Color(0.95f, 0.35f, 0.3f);
            _isBrush = GUILayout.Toggle(_isBrush, _isBrush ? "✎ ĐANG VẼ: chọn shape rồi click lên terrain (Esc tắt)" : "✎ CHẾ ĐỘ VẼ: TẮT (bấm để bật)", GUI.skin.button, GUILayout.Height(30));
            GUI.backgroundColor = prevBg;
            if (!_isBrush) EditorGUILayout.HelpBox("Kéo shape vào Scene view. Bấm 1 lần để chọn và chỉnh X Y Z, bấm lần nữa để đặt ở tâm màn hình.", MessageType.None);
            DrawSelectedSize();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("+ Tạo vùng SDF", "Tạo SDF Terrain ở tâm Scene view, gắn vào Unity Terrain nền và Parent ở trên"))) Selection.activeGameObject = SdfTerrainTools.CreateTerrain(SdfTerrainTools.SceneViewCenterPoint()).gameObject;
            if (GUILayout.Button(new GUIContent("Bake tất cả", "Dựng lại toàn bộ chunk của mọi SDF Terrain trong scene rồi ghi mesh xuống asset. Chỉ cần khi tắt Live Preview hoặc mesh bị lệch.")))
            {
                foreach (var t in SdfTerrainTools.All<SdfTerrain>()) SdfTerrainBaker.Bake(t);
            }
            EditorGUILayout.EndHorizontal();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (_groups.Count == 0) EditorGUILayout.HelpBox("Không thấy preset trong package VTC Orther.", MessageType.Info);
            var cols = Mathf.Max(1, Mathf.FloorToInt((position.width - 12f) / CellWidth));
            foreach (var (folder, prefabs) in _groups)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField(Label(folder), EditorStyles.boldLabel);
                for (var i = 0; i < prefabs.Count; i += cols)
                {
                    EditorGUILayout.BeginHorizontal();
                    for (var j = i; j < Mathf.Min(i + cols, prefabs.Count); j++) DrawCell(prefabs[j], folder);
                    GUILayout.FlexibleSpace();
                    EditorGUILayout.EndHorizontal();
                }
            }
            EditorGUILayout.EndScrollView();

            if (GUILayout.Button(new GUIContent("Mở folder preset của project", "Prefab có SdfShape đặt trong folder con Add / Cut / Combo sẽ hiện trong bảng")))
            {
                foreach (var group in new[] { "Add", "Cut", "Combo" }) SdfTerrainTools.EnsureFolder($"{SdfTerrainTools.ProjectPresetFolder}/{group}");
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(SdfTerrainTools.ProjectPresetFolder));
            }
        }

        // khung kích thước XYZ (mét) của shape đang chọn, dùng cho mọi cách đặt
        private void DrawSelectedSize()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!_selected)
                {
                    EditorGUILayout.LabelField("Bấm một shape bên dưới để chọn và chỉnh kích thước X Y Z.", EditorStyles.wordWrappedMiniLabel);
                    return;
                }
                EditorGUILayout.LabelField($"Shape đang chọn: {Label(_selected.name)}", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                var size = EditorGUILayout.Vector3Field("Kích thước X Y Z (m)", GetSize(_selected));
                if (EditorGUI.EndChangeCheck()) SetSize(_selected, Vector3.Max(size, Vector3.one * 0.2f));
                EditorGUILayout.BeginHorizontal();
                _isRandomYaw = EditorGUILayout.ToggleLeft("Xoay ngẫu nhiên", _isRandomYaw);
                if (GUILayout.Button("Về mặc định", GUILayout.Width(100))) SetSize(_selected, BaseBounds(_selected).size);
                EditorGUILayout.EndHorizontal();
            }
        }

        // vẽ một ô preset: bấm để chọn (và đặt ở tâm khi không vẽ), kéo để thả vào Scene
        private void DrawCell(GameObject prefab, string folder)
        {
            var rect = GUILayoutUtility.GetRect(CellWidth - 4f, CellHeight, GUILayout.Width(CellWidth - 4f));
            var color = folder == "Add" ? new Color(0.35f, 0.75f, 0.35f) : folder == "Cut" ? new Color(0.85f, 0.4f, 0.3f) : new Color(0.85f, 0.65f, 0.25f);
            var prev = GUI.backgroundColor;
            GUI.backgroundColor = color;
            GUI.Box(rect, GUIContent.none, GUI.skin.button);
            GUI.backgroundColor = prev;
            _cellStyle ??= new GUIStyle(EditorStyles.wordWrappedMiniLabel) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            var s = GetSize(prefab);
            GUI.Label(rect, new GUIContent($"{Label(prefab.name)}\n{s.x:0.#}×{s.y:0.#}×{s.z:0.#}", prefab.name), _cellStyle);
            if (_selected == prefab) EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 4f, rect.width, 4f), Color.white);

            var e = Event.current;
            if (!rect.Contains(e.mousePosition)) return;
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                _pressed = prefab;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && _pressed == prefab)
            {
                _selected = prefab;
                DragAndDrop.PrepareStartDrag();
                DragAndDrop.SetGenericData(DragKey, prefab);
                DragAndDrop.objectReferences = new Object[0];
                DragAndDrop.StartDrag(prefab.name);
                _pressed = null;
                e.Use();
            }
            else if (e.type == EventType.MouseUp && _pressed == prefab)
            {
                var isAgain = _selected == prefab;
                _selected = prefab;
                if (!_isBrush && isAgain) Place(prefab, SdfTerrainTools.SceneViewCenterPoint());
                _pressed = null;
                e.Use();
            }
        }

        // đặt preset với kích thước XYZ đã chỉnh và xoay ngẫu nhiên nếu bật
        private void Place(GameObject prefab, Vector3 point)
        {
            var go = SdfTerrainTools.PlacePreset(prefab, point);
            var factor = Factor(prefab);
            go.transform.localScale = Vector3.Scale(prefab.transform.localScale, factor);
            if (_isRandomYaw) go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            SdfTerrainTools.FitShapes(go);
        }

        // chế độ vẽ: click chuột trái lên mặt đất để đặt shape đang chọn
        private void HandleBrush(SceneView view, Event e)
        {
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                _isBrush = false;
                Repaint();
                e.Use();
                return;
            }
            if (e.alt) return;

            var id = GUIUtility.GetControlID(FocusType.Passive);
            switch (e.type)
            {
                case EventType.Layout:
                    HandleUtility.AddDefaultControl(id);
                    break;
                case EventType.MouseMove:
                    _brushPoint = SdfTerrainTools.SurfacePoint(HandleUtility.GUIPointToWorldRay(e.mousePosition));
                    _hasBrushPoint = true;
                    view.Repaint();
                    break;
                case EventType.MouseDown when e.button == 0:
                    Place(_selected, SdfTerrainTools.SurfacePoint(HandleUtility.GUIPointToWorldRay(e.mousePosition)));
                    GUIUtility.hotControl = id;
                    e.Use();
                    break;
                case EventType.MouseUp when e.button == 0 && GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;
                case EventType.Repaint when _hasBrushPoint:
                    DrawPreview(_selected, _brushPoint);
                    break;
            }
        }

        // vẽ khung XYZ tại điểm sẽ đặt, xanh là đắp, đỏ là khoét
        private void DrawPreview(GameObject prefab, Vector3 point)
        {
            var b = BaseBounds(prefab);
            var factor = Factor(prefab);
            var isCut = prefab.GetComponentInChildren<SdfShape>().IsSubtract;
            Handles.color = isCut ? new Color(1f, 0.4f, 0.3f) : new Color(0.4f, 1f, 0.4f);
            Handles.DrawWireCube(point + Vector3.Scale(b.center, factor), Vector3.Scale(b.size, factor));
            Handles.DrawLine(point, point + Vector3.up * 3f);
        }

        // hệ số co giãn từng trục từ kích thước gốc sang kích thước đã chỉnh
        private Vector3 Factor(GameObject prefab)
        {
            var b = BaseBounds(prefab).size;
            var s = GetSize(prefab);
            return new Vector3(s.x / Mathf.Max(b.x, 0.01f), s.y / Mathf.Max(b.y, 0.01f), s.z / Mathf.Max(b.z, 0.01f));
        }

        // hộp bao (toạ độ local của root) của mọi shape trong preset
        private Bounds BaseBounds(GameObject prefab)
        {
            if (_baseBounds.TryGetValue(prefab, out var cached)) return cached;
            var root = prefab.transform;
            var shapes = prefab.GetComponentsInChildren<SdfShape>();
            var b = new Bounds();
            var hasAny = false;
            foreach (var s in shapes)
            {
                for (var k = 0; k < 8; k++)
                {
                    var corner = new Vector3((k & 1) - 0.5f, ((k >> 1) & 1) - 0.5f, ((k >> 2) & 1) - 0.5f);
                    var p = s.transform == root ? Vector3.Scale(corner, root.localScale) : root.InverseTransformPoint(s.transform.TransformPoint(corner));
                    if (!hasAny) b = new Bounds(p, Vector3.zero);
                    else b.Encapsulate(p);
                    hasAny = true;
                }
            }
            _baseBounds[prefab] = b;
            return b;
        }

        // kích thước XYZ đã lưu của preset, mặc định là kích thước gốc
        private Vector3 GetSize(GameObject prefab)
        {
            var i = _sizeKeys.IndexOf(prefab.name);
            return i >= 0 ? _sizeValues[i] : BaseBounds(prefab).size;
        }

        // lưu kích thước XYZ cho preset
        private void SetSize(GameObject prefab, Vector3 size)
        {
            var i = _sizeKeys.IndexOf(prefab.name);
            if (i >= 0)
            {
                _sizeValues[i] = size;
                return;
            }
            _sizeKeys.Add(prefab.name);
            _sizeValues.Add(size);
        }

        // nhận preset kéo vào Scene view, vẽ khung chỗ sẽ đặt; xử lý chế độ vẽ
        private void OnSceneGui(SceneView view)
        {
            var e = Event.current;
            if (_isBrush && _selected) HandleBrush(view, e);
            if (DragAndDrop.GetGenericData(DragKey) is not GameObject prefab) return;

            switch (e.type)
            {
                case EventType.DragUpdated:
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    _dragPoint = SdfTerrainTools.SurfacePoint(HandleUtility.GUIPointToWorldRay(e.mousePosition));
                    _isDragging = true;
                    view.Repaint();
                    e.Use();
                    break;
                case EventType.DragPerform:
                    DragAndDrop.AcceptDrag();
                    Place(prefab, SdfTerrainTools.SurfacePoint(HandleUtility.GUIPointToWorldRay(e.mousePosition)));
                    DragAndDrop.SetGenericData(DragKey, null);
                    _isDragging = false;
                    e.Use();
                    break;
                case EventType.DragExited:
                    _isDragging = false;
                    break;
                case EventType.Repaint when _isDragging:
                    DrawPreview(prefab, _dragPoint);
                    break;
            }
        }

        // tên tiếng Việt của preset hoặc nhóm
        private static string Label(string key) => SdfPresetLibrary.Labels.TryGetValue(key, out var v) ? v : key;
    }
}
