using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Sdf.Editor
{
    internal sealed class SdfPaletteWindow : EditorWindow
    {
        private const string DragKey = "SdfPreset";
        private const float PulseInterval = 0.05f;
        private const float ScaleStep = 1.1f;
        private const float YawStep = 15f;
        private const int ShapeTab = 0;
        private const int SculptTab = 1;
        private const int TextureTab = 2;
        private static readonly Color[] TabColors = { MapGui.ShapeColor, MapGui.SculptColor, MapGui.TextureColor, MapGui.ObjectColor };
        private static readonly float[] AreaSizes = { 32f, 64f, 96f, 128f };
        private static readonly string[] AreaNames = { "Nhỏ", "Vừa", "Lớn", "Rất lớn" };
        private static readonly string[] AreaSubs = { "32 m", "64 m", "96 m", "128 m" };
        private static readonly float[] AreaHeights = { 24f, 48f, 80f, 128f };
        private static readonly string[] HeightNames = { "Thấp", "Vừa", "Cao", "Rất cao" };
        private static readonly string[] HeightSubs = { "24 m", "48 m", "80 m", "128 m" };
        private static readonly Color EraseColor = new(1f, 0.35f, 0.3f);
        private static readonly Color BrushColor = new(0.35f, 0.8f, 1f);
        private static GUIContent[] _tabs;

        private readonly List<(string Folder, List<GameObject> Prefabs)> _groups = new();
        private readonly Dictionary<GameObject, Bounds> _baseBounds = new();
        private Vector2 _scroll;
        private GameObject _pressed;
        private bool _isDragging;
        private Vector3 _dragPoint;
        [SerializeField] private int _tab;
        [SerializeField] private bool _isPaint;
        [SerializeField] private bool _isSetupOpen;
        [SerializeField] private bool _isSizeOpen;
        [SerializeField] private bool _isAreaOpen;
        [SerializeField] private Vector3 _newSize = new(64f, 24f, 64f);
        [SerializeField] private Terrain _baseRef;
        [SerializeField] private Transform _parentRef;
        [SerializeField] private List<string> _sizeKeys = new();
        [SerializeField] private List<Vector3> _sizeValues = new();
        [SerializeField] private bool _isRandomYaw;
        [SerializeField] private float _yaw;
        [SerializeField] private MapSculptPainter _sculpt = new();
        [SerializeField] private MapTexturePainter _texture = new();
        [SerializeField] private MapObjectPainter _objects = new();
        private SdfMapPalette _palette;
        private GameObject _selected;
        private bool _hasBrushPoint;
        private Vector3 _brushPoint;
        private Vector3 _brushNormal = Vector3.up;
        private bool _isShift;
        private double _lastPulse;
        private GUIStyle _hintStyle;

        // mở cửa sổ vẽ map
        [MenuItem("VTC/SDF Terrain Painter %#t", priority = 22)]
        public static void Open() => GetWindow<SdfPaletteWindow>("Map Painter").Show();

        // tạo nhanh terrain từ menu GameObject
        [MenuItem("GameObject/VTC/SDF Terrain", false, 10)]
        private static void CreateTerrainMenu()
        {
            Selection.activeGameObject = SdfTerrainTools.CreateTerrain(SdfTerrainTools.SceneViewCenterPoint()).gameObject;
            Open();
        }

        // nạp preset, bảng texture/object và nghe sự kiện Scene view
        private void OnEnable()
        {
            titleContent = new GUIContent("Map Painter", EditorGUIUtility.IconContent("Terrain Icon").image);
            wantsMouseMove = true;
            minSize = new Vector2(340f, 460f);
            Reload();
            SceneView.duringSceneGui += OnSceneGui;
            EditorApplication.update += Pulse;
        }

        // bỏ nghe Scene view
        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGui;
            EditorApplication.update -= Pulse;
        }

        // vẽ lại ~20 lần/giây khi đang vẽ để nút DỪNG VẼ nhấp nháy
        private void Pulse()
        {
            if (!_isPaint || EditorApplication.timeSinceStartup - _lastPulse < PulseInterval) return;
            _lastPulse = EditorApplication.timeSinceStartup;
            Repaint();
        }

        // vẽ lại khi đổi chọn trong Hierarchy (cỡ vùng đang chọn)
        private void OnSelectionChange() => Repaint();

        // nạp lại khi project đổi (thêm/xoá prefab preset, texture)
        private void OnProjectChange()
        {
            Reload();
            Repaint();
        }

        // nạp preset có sẵn trong package, preset riêng của project và bảng vẽ map
        private void Reload()
        {
            _groups.Clear();
            _baseBounds.Clear();
            Scan(SdfTerrainTools.PresetFolder);
            Scan(SdfTerrainTools.ProjectPresetFolder);
            if (!_palette || !AssetDatabase.Contains(_palette)) _palette = SdfMapPalette.Load();
            _palette.Clean();
            foreach (var layer in _palette.Layers) MapTexturePainter.PrepareTexture(layer);
            _sculpt.Palette = _palette;
            _texture.Palette = _palette;
            _objects.Palette = _palette;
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

        // cọ đang dùng của tab texture / object
        private IMapBrush Brush => _tab == SculptTab ? _sculpt : _tab == TextureTab ? _texture : _objects;

        // vẽ cửa sổ: tab, nút bật vẽ, nội dung tab
        private void OnGUI()
        {
            if (!_palette) Reload();
            _tabs ??= new[]
            {
                new GUIContent(" Địa hình", EditorGUIUtility.IconContent("Terrain Icon").image, "Đắp ụ, khoét hang hầm bằng shape SDF"),
                new GUIContent(" Nặn đất", EditorGUIUtility.IconContent("TerrainInspector.TerrainToolRaise").image, "Nâng, hạ, làm mịn, san phẳng Unity Terrain"),
                new GUIContent(" Texture", EditorGUIUtility.IconContent("Texture Icon").image, "Sơn texture lên mặt đất"),
                new GUIContent(" Object", EditorGUIUtility.IconContent("Prefab Icon").image, "Đặt và rải cây, cỏ, hoa, đá..."),
            };
            var tab = MapGui.Pills(_tab, _tabs, TabColors);
            if (tab != _tab)
            {
                _tab = tab;
                GUI.FocusControl(null);
                SceneView.RepaintAll();
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            if (_tab == ShapeTab) DrawShapeTab();
            else if (_tab == SculptTab) _sculpt.DrawGui(this);
            else if (_tab == TextureTab) _texture.DrawGui(this);
            else _objects.DrawGui(this);
            EditorGUILayout.Space(4);
            EditorGUILayout.EndScrollView();
            DrawFooter();
        }

        // chân cửa sổ: nút vẽ lớn và dòng nhắc việc cần làm
        private void DrawFooter()
        {
            MapGui.BeginFooter();
            var pulse = 0.5f + 0.5f * Mathf.Sin((float)EditorApplication.timeSinceStartup * 4.5f);
            var isPaint = MapGui.Go(_isPaint, pulse);
            if (isPaint != _isPaint) SetPaint(isPaint);
            var isReady = _tab == ShapeTab ? _selected : Brush.IsReady;
            var text = _tab == ShapeTab ? !_selected ? "Chọn 1 hình ở trên rồi bấm nút này" : _isPaint ? "Lăn chuột: to nhỏ · Ctrl + lăn: xoay · Click lên đất để đặt" : $"Sẽ đặt {Label(_selected.name)}"
                : _tab == SculptTab ? _sculpt.FootText(_isPaint) : _tab == TextureTab ? _texture.FootText(_isPaint) : _objects.FootText(_isPaint);
            MapGui.FootHint(text, _isPaint && !isReady);
            MapGui.EndFooter();
        }

        // bật/tắt chế độ vẽ
        private void SetPaint(bool isPaint)
        {
            _isPaint = isPaint;
            _hasBrushPoint = false;
            Repaint();
            SceneView.RepaintAll();
        }

        // tab địa hình: thiết lập vùng SDF, kích thước shape, các nhóm preset
        private void DrawShapeTab()
        {
            DrawSetup();
            MapGui.BeginCard(2, "Chọn hình rồi click lên đất", "Bấm lần nữa để đặt ở tâm màn hình, hoặc kéo thả thẳng vào Scene view.", MapGui.ShapeColor);
            DrawSelectedSize();
            MapGui.EndCard();

            if (_groups.Count == 0) MapGui.Note("Không thấy preset trong package VTC Orther.");
            foreach (var (folder, prefabs) in _groups)
            {
                MapGui.BeginCard(0, Label(folder), null, FolderColor(folder));
                var area = MapGui.GridArea(prefabs.Count - 1, 0.86f, out var cols, out var cell);
                for (var i = 0; i < prefabs.Count; i++) DrawCell(MapGui.CellRect(area, i, cols, cell), prefabs[i], folder);
                MapGui.EndCard();
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(12f);
            if (MapGui.Link("Mở folder preset riêng của project", "Prefab có SdfShape đặt trong folder con Add / Cut / Combo sẽ hiện trong bảng"))
            {
                foreach (var group in new[] { "Add", "Cut", "Combo" }) SdfTerrainTools.EnsureFolder($"{SdfTerrainTools.ProjectPresetFolder}/{group}");
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(SdfTerrainTools.ProjectPresetFolder));
            }
            EditorGUILayout.EndHorizontal();
        }

        // màu nhóm preset: xanh đắp, đỏ khoét, cam combo
        private static Color FolderColor(string folder) => folder == "Add" ? MapGui.ShapeColor : folder == "Cut" ? MapGui.WarnColor : MapGui.TextureColor;

        // thẻ vùng SDF: tạo vùng, bake, thiết lập nâng cao
        private void DrawSetup()
        {
            MapGui.BeginCard(1, "Vùng SDF", null, MapGui.ShapeColor);
            DrawAreaSize();
            if (MapGui.Button($"+ Tạo vùng SDF mới  ({_newSize.x:0} × {_newSize.z:0}, cao {_newSize.y:0} m)", MapGui.ShapeColor, 36f, "Tạo SDF Terrain ở tâm Scene view, gắn vào Unity Terrain nền và Parent bên dưới")) Selection.activeGameObject = SdfTerrainTools.CreateTerrain(SdfTerrainTools.SceneViewCenterPoint(), _newSize).gameObject;
            EditorGUILayout.BeginHorizontal();
            MapGui.Note($"Đã có {SdfTerrainTools.All<SdfTerrain>().Length} vùng.");
            if (MapGui.Link("Bake tất cả", "Dựng lại toàn bộ chunk của mọi SDF Terrain rồi ghi mesh xuống asset. Chỉ cần khi tắt Live Preview hoặc mesh bị lệch."))
            {
                foreach (var t in SdfTerrainTools.All<SdfTerrain>()) SdfTerrainBaker.Bake(t);
            }
            GUILayout.Space(6f);
            if (MapGui.Link(_isSetupOpen ? "Ẩn nâng cao" : "Nâng cao")) _isSetupOpen = !_isSetupOpen;
            EditorGUILayout.EndHorizontal();
            if (_isSetupOpen)
            {
                _baseRef = (Terrain)EditorGUILayout.ObjectField(new GUIContent("Unity Terrain nền", "Terrain có sẵn để vẽ lên. Để trống: tự lấy terrain dưới điểm đặt, không có thì nền phẳng."), _baseRef, typeof(Terrain), true);
                _parentRef = (Transform)EditorGUILayout.ObjectField(new GUIContent("Parent", "Object cha của SDF Terrain mới tạo"), _parentRef, typeof(Transform), true);
                using (new EditorGUI.DisabledScope(!_baseRef))
                {
                    var label = _baseRef ? $"Phủ SDF toàn bộ '{_baseRef.name}' + Bake" : "Phủ SDF toàn bộ terrain (kéo terrain vào ô trên)";
                    if (MapGui.Button(label, MapGui.PrimaryColor, 24f, "Gắn một SDF Terrain phủ hết Unity Terrain nền, gộp các vùng SDF cũ của terrain đó, đục lỗ và bake toàn bộ chunk"))
                    {
                        Selection.activeGameObject = SdfTerrainBaker.CoverWhole(_baseRef, _parentRef).gameObject;
                        GUIUtility.ExitGUI();
                    }
                }
            }
            SdfTerrainTools.DefaultBase = _baseRef;
            SdfTerrainTools.DefaultParent = _parentRef;
            MapGui.EndCard();
        }

        // cỡ vùng: đang chọn 1 vùng SDF trong Hierarchy thì đổi cỡ vùng đó, không thì đặt cỡ cho vùng sắp tạo
        private void DrawAreaSize()
        {
            var area = Selection.activeGameObject ? Selection.activeGameObject.GetComponentInParent<SdfTerrain>() : null;
            var size = area ? area.Size : _newSize;
            MapGui.Label(area ? $"Cỡ vùng đang chọn '{area.name}'  ({size.x:0} × {size.z:0}, cao {size.y:0} m)" : "Cỡ vùng mới (ngang × dọc)");
            var pick = MapGui.Chips(AreaIndex(size), AreaNames, AreaSubs, MapGui.ShapeColor);
            var next = pick >= 0 ? new Vector3(AreaSizes[pick], size.y, AreaSizes[pick]) : size;
            MapGui.Label("Chiều cao (trục Y)");
            var high = MapGui.Chips(MapGui.Match(size.y, AreaHeights), HeightNames, HeightSubs, MapGui.ShapeColor);
            if (high >= 0) next.y = AreaHeights[high];
            _isAreaOpen = MapGui.Fold(_isAreaOpen, "Tinh chỉnh cỡ (số chính xác)");
            if (_isAreaOpen)
            {
                var labelWidth = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = 52f;
                EditorGUILayout.BeginHorizontal();
                next.x = Mathf.Max(4f, EditorGUILayout.DelayedFloatField("X (m)", next.x));
                next.y = Mathf.Max(4f, EditorGUILayout.DelayedFloatField("Cao Y", next.y));
                next.z = Mathf.Max(4f, EditorGUILayout.DelayedFloatField("Z (m)", next.z));
                EditorGUILayout.EndHorizontal();
                EditorGUIUtility.labelWidth = labelWidth;
                MapGui.Note("Vùng gắn Unity Terrain luôn cao hơn độ chênh của đất bên dưới 20 m. Phần cao thêm nằm phía trên, để đắp núi cao.");
            }
            if (next == size) return;
            if (!area)
            {
                _newSize = next;
                return;
            }
            SdfTerrainTools.ResizeTerrain(area, next);
            SceneView.RepaintAll();
        }

        // chip cỡ vùng khớp với cỡ vuông đang có, -1 nếu không khớp
        private static int AreaIndex(Vector3 size) => Mathf.Approximately(size.x, size.z) ? MapGui.Match(size.x, AreaSizes) : -1;

        // dòng hình đang chọn, xoay ngẫu nhiên và kích thước XYZ (mét) trong "Tinh chỉnh"
        private void DrawSelectedSize()
        {
            if (!_selected) return;
            var s = GetSize(_selected);
            MapGui.Label($"Đang chọn: {Label(_selected.name)}   ({s.x:0.#} × {s.y:0.#} × {s.z:0.#} m)");
            _isRandomYaw = EditorGUILayout.ToggleLeft("Xoay ngẫu nhiên mỗi lần đặt", _isRandomYaw);
            _isSizeOpen = MapGui.Fold(_isSizeOpen, "Tinh chỉnh kích thước");
            if (!_isSizeOpen) return;
            EditorGUI.BeginChangeCheck();
            var size = EditorGUILayout.Vector3Field("Kích thước X Y Z (m)", s);
            if (EditorGUI.EndChangeCheck()) SetSize(_selected, Vector3.Max(size, Vector3.one * 0.2f));
            if (GUILayout.Button("Về kích thước gốc")) SetSize(_selected, BaseBounds(_selected).size);
        }

        // vẽ một ô preset có ảnh 3D: bấm để chọn (và đặt ở tâm khi không vẽ), kéo để thả vào Scene
        private void DrawCell(Rect rect, GameObject prefab, string folder)
        {
            var e = Event.current;
            MapGui.DrawItem(rect, SdfPresetIcon.Get(prefab), Label(prefab.name), _selected == prefab, FolderColor(folder), ScaleMode.ScaleToFit);
            EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);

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
                if (!_isPaint && isAgain) Place(prefab, SdfTerrainTools.SceneViewCenterPoint());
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
            var yaw = _isRandomYaw ? Random.Range(0f, 360f) : _yaw;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation;
            SdfTerrainTools.FitShapes(go);
        }

        // tab địa hình: lăn chuột đổi cỡ, Ctrl + lăn xoay, click chuột trái lên mặt đất để đặt shape đang chọn
        private void HandleShapeBrush(SceneView view, Event e)
        {
            if (e.alt) return;
            var id = GUIUtility.GetControlID(FocusType.Passive);
            switch (e.type)
            {
                case EventType.Layout:
                    HandleUtility.AddDefaultControl(id);
                    break;
                case EventType.ScrollWheel:
                    var step = e.delta.y > 0f ? -1f : 1f;
                    if (e.control || e.command) _yaw = Mathf.Repeat(_yaw + step * YawStep, 360f);
                    else SetSize(_selected, Vector3.Max(GetSize(_selected) * (step > 0f ? ScaleStep : 1f / ScaleStep), Vector3.one * 0.5f));
                    Repaint();
                    view.Repaint();
                    e.Use();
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
                    var s = GetSize(_selected);
                    DrawHint(view, $"{Label(_selected.name)}  {s.x:0.#} × {s.y:0.#} × {s.z:0.#} m{(_isRandomYaw ? "" : $"  xoay {_yaw:0}°")}   |   Lăn chuột: to nhỏ   |   Ctrl + lăn: xoay   |   Click: đặt   |   Esc: tắt");
                    break;
            }
        }

        // tab texture / object: cọ tròn bám mặt đất, giữ chuột để vẽ, Shift để xoá
        private void HandleMapBrush(SceneView view, Event e, IMapBrush brush)
        {
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.LeftBracket || e.keyCode == KeyCode.RightBracket))
            {
                brush.Radius = Mathf.Clamp(brush.Radius * (e.keyCode == KeyCode.RightBracket ? 1.15f : 1f / 1.15f), 0.5f, 50f);
                Repaint();
                view.Repaint();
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
                    UpdateBrushPoint(e);
                    view.Repaint();
                    break;
                case EventType.MouseDown when e.button == 0 && brush.IsReady:
                    UpdateBrushPoint(e);
                    GUIUtility.hotControl = id;
                    if (_hasBrushPoint) brush.Begin(_brushPoint, _brushNormal, e.shift);
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    UpdateBrushPoint(e);
                    if (_hasBrushPoint) brush.Drag(_brushPoint, _brushNormal, e.shift);
                    view.Repaint();
                    e.Use();
                    break;
                case EventType.MouseUp when e.button == 0 && GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    brush.End();
                    e.Use();
                    break;
                case EventType.Repaint:
                    if (_hasBrushPoint) DrawBrush(brush);
                    DrawHint(view, !brush.IsReady ? "Chọn texture / object trong cửa sổ Map Painter trước"
                        : (_tab == TextureTab || _tab == SculptTab) && _hasBrushPoint && !SdfTerrainTools.UnityTerrainAt(_brushPoint) ? "⚠ Dưới cọ không có Unity Terrain nên không vẽ được"
                        : brush.Hint);
                    break;
            }
        }

        // tìm điểm cọ trên mặt đất dưới chuột, không có đất thì lấy mặt phẳng y = 0
        private void UpdateBrushPoint(Event e)
        {
            _isShift = e.shift;
            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            _hasBrushPoint = SdfTerrainTools.GroundHit(ray, out _brushPoint, out _brushNormal);
            if (_hasBrushPoint || !new Plane(Vector3.up, Vector3.zero).Raycast(ray, out var enter)) return;
            _brushPoint = ray.GetPoint(enter);
            _brushNormal = Vector3.up;
            _hasBrushPoint = true;
        }

        // vẽ vòng cọ: xanh khi vẽ, đỏ khi giữ Shift để xoá
        private void DrawBrush(IMapBrush brush)
        {
            var isErase = _isShift && _tab != TextureTab;
            var color = isErase ? EraseColor : BrushColor;
            var radius = brush.IsRadiusShown ? brush.Radius : isErase ? 1f : 0.3f;
            Handles.color = color;
            Handles.DrawWireDisc(_brushPoint, _brushNormal, radius, 2f);
            var soft = _tab == TextureTab ? _palette.TextureSoftness : _tab == SculptTab ? _palette.SculptSoftness : -1f;
            if (soft >= 0f) Handles.DrawWireDisc(_brushPoint, _brushNormal, radius * (1f - soft), 1f);
            color.a = 0.12f;
            Handles.color = color;
            Handles.DrawSolidDisc(_brushPoint, _brushNormal, radius);
            Handles.color = Color.white;
            Handles.DrawLine(_brushPoint, _brushPoint + _brushNormal * Mathf.Max(1f, radius * 0.5f));
        }

        // dòng hướng dẫn phím tắt ở đầu Scene view
        private void DrawHint(SceneView view, string text)
        {
            _hintStyle ??= new GUIStyle(EditorStyles.helpBox) { fontSize = 11, alignment = TextAnchor.MiddleCenter };
            Handles.BeginGUI();
            var w = Mathf.Min(view.position.width - 220f, 560f);
            GUI.Label(new Rect((view.position.width - w) * 0.5f, 34f, w, 24f), text, _hintStyle);
            Handles.EndGUI();
        }

        // vẽ khung XYZ tại điểm sẽ đặt, xanh là đắp, đỏ là khoét
        private void DrawPreview(GameObject prefab, Vector3 point)
        {
            var b = BaseBounds(prefab);
            var factor = Factor(prefab);
            var isCut = prefab.GetComponentInChildren<SdfShape>().IsSubtract;
            var color = isCut ? new Color(1f, 0.4f, 0.3f) : new Color(0.4f, 1f, 0.4f);
            var size = Vector3.Scale(b.size, factor);
            var prev = Handles.matrix;
            Handles.matrix = Matrix4x4.TRS(point, Quaternion.Euler(0f, _isRandomYaw ? 0f : _yaw, 0f) * prefab.transform.rotation, Vector3.one);
            Handles.color = color;
            Handles.DrawWireCube(Vector3.Scale(b.center, factor), size);
            Handles.DrawLine(Vector3.zero, Vector3.forward * Mathf.Max(1f, size.z * 0.6f), 3f);
            color.a = 0.12f;
            Handles.color = color;
            Handles.DrawSolidDisc(Vector3.zero, Vector3.up, Mathf.Max(size.x, size.z) * 0.5f);
            Handles.matrix = prev;
            Handles.color = Color.white;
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

        // chế độ vẽ của tab đang mở, Esc để tắt; nhận preset kéo vào Scene view
        private void OnSceneGui(SceneView view)
        {
            var e = Event.current;
            if (_isPaint && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                SetPaint(false);
                e.Use();
                return;
            }
            if (_isPaint && _tab == ShapeTab && _selected) HandleShapeBrush(view, e);
            else if (_isPaint && _tab != ShapeTab && _palette) HandleMapBrush(view, e, Brush);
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
