using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Vtcong.Sdf.Editor
{
    [Serializable]
    internal sealed class MapObjectPainter : IMapBrush
    {
        private const string RootName = "MapObjects";
        private const float TinySize = 0.25f;
        private static readonly string[] ModeNames = { "Từng cái", "Rải" };
        private static readonly string[] ModeSubs = { "click để đặt", "giữ chuột kéo" };
        private static readonly float[] Sizes = { 2f, 5f, 10f, 16f };
        private static readonly string[] SizeNames = { "S", "M", "L", "XL" };
        private static readonly string[] SizeSubs = { "2 m", "5 m", "10 m", "16 m" };
        private static readonly float[] Counts = { 1f, 3f, 6f };
        private static readonly string[] CountNames = { "Thưa", "Vừa", "Dày" };
        private static readonly string[] CountSubs = { "1 / lần", "3 / lần", "6 / lần" };
        private static readonly Vector2[] Scales = { new(0.4f, 0.7f), new(0.9f, 1.1f), new(1.5f, 2.2f), new(3f, 4.5f) };
        private static readonly string[] ScaleNames = { "Nhỏ", "Vừa", "To", "Khổng lồ" };
        private static readonly string[] ScaleSubs = { "×0.4-0.7", "×0.9-1.1", "×1.5-2.2", "×3-4.5" };
        private static readonly Dictionary<GameObject, Vector3> SizeCache = new();

        [SerializeField] private List<int> _selected = new();
        [SerializeField] private bool _isTuneOpen;
        [SerializeField] private Transform _parent;
        [NonSerialized] public SdfMapPalette Palette;
        private Vector3 _last;
        private int _undoGroup;

        public float Radius
        {
            get => Palette.ObjectRadius;
            set
            {
                Palette.ObjectRadius = value;
                Palette.Save(false);
            }
        }
        public bool IsReady => _selected.Count > 0;
        public bool IsRadiusShown => Palette.IsScatter;
        public string Hint => Palette.IsScatter
            ? "Giữ chuột trái kéo: rải object   |   Shift + kéo: xoá   |   [ ]: cỡ cọ   |   Esc: tắt vẽ"
            : "Click: đặt 1 object   |   Shift + click: xoá   |   Esc: tắt vẽ";
        public string NotReadyText => "Bấm chọn 1 object trong bảng (Ctrl + click để chọn nhiều) để bắt đầu vẽ.";

        // vẽ tab object: bảng object, chế độ vẽ, thông số object đang chọn
        public void DrawGui(EditorWindow window)
        {
            _selected.RemoveAll(i => i < 0 || i >= Palette.Objects.Count);

            MapGui.BeginCard(1, "Chọn object", "Kéo prefab, model (FBX) hoặc cả folder vào. Ctrl + click chọn nhiều để rải lẫn, chuột phải để xoá.", MapGui.ObjectColor);
            var area = MapGui.GridArea(Palette.Objects.Count, 1f, out var cols, out var cell);
            var isLoading = false;
            for (var i = 0; i < Palette.Objects.Count; i++)
            {
                var prefab = Palette.Objects[i].Prefab;
                var thumb = AssetPreview.GetAssetPreview(prefab);
                if (!thumb)
                {
                    isLoading = true;
                    thumb = AssetPreview.GetMiniThumbnail(prefab);
                }
                var click = MapGui.Item(MapGui.CellRect(area, i, cols, cell), thumb, prefab.name, _selected.Contains(i), MapGui.ObjectColor, ScaleMode.ScaleToFit);
                if (click == 0) Select(i, Event.current.control || Event.current.command);
                else if (click == 1) ShowMenu(i);
            }
            if (isLoading) window.Repaint();
            MapGui.AddSlot(MapGui.CellRect(area, Palette.Objects.Count, cols, cell), "Kéo model vào");
            var dropped = MapGui.Drop(area, o => ToPrefab(o), ToPrefab, "t:GameObject");
            if (dropped != null) Add(dropped);
            MapGui.EndCard();

            DrawBrush();
            if (_selected.Count > 0)
            {
                var main = Palette.Objects[_selected[_selected.Count - 1]];
                MapGui.BeginCard(3, _selected.Count == 1 ? main.Prefab.name : $"{_selected.Count} object đang chọn", _selected.Count == 1 ? null : "Sửa thông số là áp cho tất cả object đang chọn.", MapGui.ObjectColor);
                DrawSelected(main);
                MapGui.EndCard();
            }

            var root = FindRoot(false);
            if (!root) return;
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(12f);
            if (MapGui.Link($"Chọn nhóm '{root.name}' trong Hierarchy ({ObjectCount(root)} object)")) Selection.activeTransform = root;
            EditorGUILayout.EndHorizontal();
        }

        // dòng nhắc dưới nút vẽ
        public string FootText(bool isPaint) => !IsReady ? "Chọn 1 object ở trên rồi bấm nút này"
            : !isPaint ? $"Sẽ {(Palette.IsScatter ? "rải" : "đặt")} {(_selected.Count == 1 ? Palette.Objects[_selected[0]].Prefab.name : _selected.Count + " loại object")}"
            : Palette.IsScatter ? "Giữ chuột trái kéo trong Scene để rải · Shift xoá · [ ] đổi cỡ" : "Click trong Scene để đặt · Shift + click xoá";

        // cách đặt: từng cái hoặc rải, vùng rải và độ dày
        private void DrawBrush()
        {
            MapGui.BeginCard(2, "Cách đặt", null, MapGui.ObjectColor);
            EditorGUI.BeginChangeCheck();
            Palette.IsScatter = MapGui.Chips(Palette.IsScatter ? 1 : 0, ModeNames, ModeSubs, MapGui.ObjectColor) == 1;
            if (Palette.IsScatter)
            {
                MapGui.Label("Vùng rải");
                var size = MapGui.Chips(MapGui.Match(Palette.ObjectRadius, Sizes), SizeNames, SizeSubs, MapGui.ObjectColor);
                if (size >= 0) Palette.ObjectRadius = Sizes[size];
                MapGui.Label("Độ dày");
                var count = MapGui.Chips(MapGui.Match(Palette.ObjectCount, Counts), CountNames, CountSubs, MapGui.ObjectColor);
                if (count >= 0) Palette.ObjectCount = (int)Counts[count];
            }
            if (EditorGUI.EndChangeCheck()) Palette.Save(false);
            DrawParent();
            MapGui.EndCard();
        }

        // chọn object cha chứa các object vẽ ra (mỗi loại một nhóm con theo tên prefab)
        private void DrawParent()
        {
            MapGui.Label("Đặt vào (object cha)");
            EditorGUILayout.BeginHorizontal();
            var parent = (Transform)EditorGUILayout.ObjectField(_parent, typeof(Transform), true);
            if (parent && EditorUtility.IsPersistent(parent)) parent = _parent;
            _parent = parent;
            if (GUILayout.Button(new GUIContent("Đang chọn", "Dùng object đang chọn trong Hierarchy làm cha"), GUILayout.Width(80f)) && Selection.activeTransform && !EditorUtility.IsPersistent(Selection.activeTransform)) _parent = Selection.activeTransform;
            EditorGUILayout.EndHorizontal();
            MapGui.Note(_parent ? $"Object vẽ ra nằm trong '{_parent.name}/<tên prefab>'." : $"Để trống: object nằm trong '{RootName}/<tên prefab>' ở gốc scene.");
        }

        // thông số của object đang chọn, sửa thì áp cho mọi object đang chọn
        private void DrawSelected(MapObjectEntry main)
        {
            var dim = ModelSize(main.Prefab) * main.Size;
            MapGui.Note($"Cỡ gốc khi đặt: {dim.x:0.##} × {dim.y:0.##} × {dim.z:0.##} m");
            EditorGUI.BeginChangeCheck();
            MapGui.Label("To nhỏ (ngẫu nhiên trong khoảng)");
            var pick = MapGui.Chips(ScaleIndex(main.Scale), ScaleNames, ScaleSubs, MapGui.ObjectColor);
            var min = pick >= 0 ? Scales[pick].x : main.Scale.x;
            var max = pick >= 0 ? Scales[pick].y : main.Scale.y;
            var size = main.Size;
            var spacing = main.Spacing;
            var isYaw = main.IsRandomYaw;
            var isAlign = main.IsAlignNormal;
            var sink = main.Sink;
            _isTuneOpen = MapGui.Fold(_isTuneOpen, "Tinh chỉnh (phóng to, khoảng cách, xoay, nghiêng, lún)");
            if (_isTuneOpen)
            {
                size = Mathf.Max(0.001f, EditorGUILayout.FloatField(new GUIContent("Phóng to (lần)", "Nhân kích thước gốc của model. Model xuất từ phần mềm khác hay bị quá nhỏ hoặc quá to"), main.Size));
                spacing = EditorGUILayout.Slider(new GUIContent("Khoảng cách tối thiểu (m)", "Hai object cùng loại không đứng gần nhau hơn khoảng này khi rải. Cỏ ~0.3, cây ~3"), main.Spacing, 0f, 20f);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PrefixLabel(new GUIContent("Tỉ lệ ngẫu nhiên", "Mỗi object có kích thước ngẫu nhiên trong khoảng này"));
                min = EditorGUILayout.FloatField(min, GUILayout.Width(40f));
                EditorGUILayout.MinMaxSlider(ref min, ref max, 0.1f, 5f);
                max = EditorGUILayout.FloatField(max, GUILayout.Width(40f));
                EditorGUILayout.EndHorizontal();
                isYaw = EditorGUILayout.Toggle(new GUIContent("Xoay ngẫu nhiên", "Xoay quanh trục đứng ngẫu nhiên"), main.IsRandomYaw);
                isAlign = EditorGUILayout.Toggle(new GUIContent("Nghiêng theo dốc", "Object nghiêng theo mặt đất. Tắt: luôn đứng thẳng"), main.IsAlignNormal);
                sink = EditorGUILayout.Slider(new GUIContent("Lún xuống đất (m)", "Hạ object xuống để chân không lơ lửng trên dốc"), main.Sink, 0f, 2f);
            }
            if (!EditorGUI.EndChangeCheck()) return;

            min = Mathf.Clamp(min, 0.05f, max);
            var isSizeChanged = !Mathf.Approximately(size, main.Size);
            foreach (var i in _selected)
            {
                var o = Palette.Objects[i];
                if (isSizeChanged) o.Size = size;
                o.Spacing = spacing;
                o.Scale = new Vector2(min, Mathf.Max(min, max));
                o.IsRandomYaw = isYaw;
                o.IsAlignNormal = isAlign;
                o.Sink = sink;
            }
            Palette.Save(true);
        }

        // chip to nhỏ khớp với khoảng tỉ lệ, -1 nếu là khoảng tự chỉnh
        private static int ScaleIndex(Vector2 scale)
        {
            for (var i = 0; i < Scales.Length; i++)
            {
                if (Mathf.Approximately(scale.x, Scales[i].x) && Mathf.Approximately(scale.y, Scales[i].y)) return i;
            }
            return -1;
        }

        // chọn một object; isAdd thì bật/tắt thêm vào nhóm đang chọn
        private void Select(int i, bool isAdd)
        {
            if (!isAdd) _selected.Clear();
            if (isAdd && _selected.Remove(i)) return;
            _selected.Add(i);
        }

        // menu chuột phải: tìm hoặc xoá object khỏi bảng
        private void ShowMenu(int i)
        {
            var entry = Palette.Objects[i];
            MapGui.ContextMenu(() =>
            {
                Palette.Objects.Remove(entry);
                _selected.Clear();
                Palette.Save(true);
            }, () => EditorGUIUtility.PingObject(entry.Prefab));
        }

        // thêm prefab mới vào bảng và chọn chúng
        private void Add(List<Object> items)
        {
            _selected.Clear();
            foreach (var o in items)
            {
                var prefab = (GameObject)o;
                var i = Palette.Objects.FindIndex(e => e.Prefab == prefab);
                if (i < 0)
                {
                    var dim = ModelSize(prefab);
                    var longest = Mathf.Max(dim.x, dim.y, dim.z);
                    var fit = longest > 0.001f && longest < TinySize ? Mathf.Round(1f / longest) : 1f;
                    Palette.Objects.Add(new MapObjectEntry { Prefab = prefab, Size = fit });
                    i = Palette.Objects.Count - 1;
                }
                _selected.Add(i);
            }
            Palette.Save(true);
        }

        // kích thước hộp bao mọi renderer của prefab (mét)
        private static Vector3 ModelSize(GameObject prefab)
        {
            if (SizeCache.TryGetValue(prefab, out var cached)) return cached;
            var b = new Bounds();
            var hasAny = false;
            foreach (var r in prefab.GetComponentsInChildren<Renderer>())
            {
                if (!hasAny) b = r.bounds;
                else b.Encapsulate(r.bounds);
                hasAny = true;
            }
            SizeCache[prefab] = b.size;
            return b.size;
        }

        // prefab hoặc model gốc của thứ kéo vào, null nếu không dùng được
        private static Object ToPrefab(Object o)
        {
            if (o is not GameObject go) return null;
            if (!EditorUtility.IsPersistent(go)) go = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
            return go && EditorUtility.IsPersistent(go) && !go.transform.parent ? go : null;
        }

        // bắt đầu nét vẽ, gom thành 1 bước Undo
        public void Begin(Vector3 point, Vector3 normal, bool isErase)
        {
            Undo.IncrementCurrentGroup();
            _undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(isErase ? "Xoá object" : "Vẽ object");
            _last = point;
            Stamp(point, normal, isErase);
        }

        // rải hoặc xoá tiếp khi chuột đi đủ xa
        public void Drag(Vector3 point, Vector3 normal, bool isErase)
        {
            if (!Palette.IsScatter && !isErase) return;
            var step = Step();
            if ((point - _last).sqrMagnitude < step * step) return;
            _last = point;
            Stamp(point, normal, isErase);
        }

        // gộp mọi thay đổi của nét vẽ vào 1 lần Ctrl+Z
        public void End() => Undo.CollapseUndoOperations(_undoGroup);

        // quãng chuột phải đi trước khi chấm cọ tiếp
        private float Step()
        {
            if (!Palette.IsScatter) return 0.5f;
            var spacing = 0f;
            foreach (var i in _selected) spacing = Mathf.Max(spacing, Palette.Objects[i].Spacing);
            return Mathf.Max(0.2f, Radius * 0.5f, spacing);
        }

        // một lần chấm cọ: đặt 1 cái, rải nhiều cái hoặc xoá
        private void Stamp(Vector3 point, Vector3 normal, bool isErase)
        {
            if (isErase)
            {
                Erase(point, Palette.IsScatter ? Radius : 1f);
                return;
            }
            if (!Palette.IsScatter)
            {
                Place(Pick(), point, normal);
                return;
            }
            for (var i = 0; i < Palette.ObjectCount; i++)
            {
                var entry = Pick();
                var offset = Random.insideUnitCircle * Radius;
                var origin = new Vector3(point.x + offset.x, point.y + Radius + 50f, point.z + offset.y);
                if (!SdfTerrainTools.GroundHit(new Ray(origin, Vector3.down), out var p, out var n))
                {
                    p = new Vector3(origin.x, point.y, origin.z);
                    n = Vector3.up;
                }
                if (!IsCrowded(entry, p)) Place(entry, p, n);
            }
        }

        // chọn ngẫu nhiên một object trong nhóm đang chọn
        private MapObjectEntry Pick() => Palette.Objects[_selected[Random.Range(0, _selected.Count)]];

        // đã có object cùng loại gần điểm hơn khoảng cách tối thiểu
        private bool IsCrowded(MapObjectEntry entry, Vector3 p)
        {
            if (entry.Spacing <= 0f) return false;
            var group = FindGroup(entry.Prefab, false);
            if (!group) return false;
            var limit = entry.Spacing * entry.Spacing;
            foreach (Transform c in group)
            {
                var d = c.position - p;
                if (d.x * d.x + d.z * d.z < limit) return true;
            }
            return false;
        }

        // tạo một object tại điểm với xoay, tỉ lệ, độ lún theo thông số
        private void Place(MapObjectEntry entry, Vector3 point, Vector3 normal)
        {
            var group = FindGroup(entry.Prefab, true);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(entry.Prefab, group);
            var rot = entry.IsAlignNormal ? Quaternion.FromToRotation(Vector3.up, normal) : Quaternion.identity;
            if (entry.IsRandomYaw) rot *= Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var src = entry.Prefab.transform;
            var tr = go.transform;
            tr.SetPositionAndRotation(point + rot * Vector3.down * entry.Sink, rot * src.rotation);
            tr.localScale = src.localScale * (entry.Size * Random.Range(entry.Scale.x, entry.Scale.y));
            Undo.RegisterCreatedObjectUndo(go, "Vẽ object");
        }

        // xoá object thuộc loại đang chọn trong bán kính
        private void Erase(Vector3 point, float radius)
        {
            var limit = radius * radius;
            foreach (var i in _selected)
            {
                var group = FindGroup(Palette.Objects[i].Prefab, false);
                if (!group) continue;
                for (var k = group.childCount - 1; k >= 0; k--)
                {
                    var c = group.GetChild(k);
                    var d = c.position - point;
                    if (d.x * d.x + d.z * d.z < limit) Undo.DestroyObjectImmediate(c.gameObject);
                }
            }
        }

        // cha chứa object: object cha đã chọn, không có thì nhóm MapObjects ở gốc scene đang mở
        private Transform FindRoot(bool isCreate)
        {
            if (_parent) return _parent;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name == RootName) return go.transform;
            }
            if (!isCreate) return null;
            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Tạo nhóm object");
            return root.transform;
        }

        // nhóm con theo tên prefab dưới MapObjects
        private Transform FindGroup(GameObject prefab, bool isCreate)
        {
            var root = FindRoot(isCreate);
            if (!root) return null;
            var group = root.Find(prefab.name);
            if (group || !isCreate) return group;
            group = new GameObject(prefab.name).transform;
            group.SetParent(root, false);
            Undo.RegisterCreatedObjectUndo(group.gameObject, "Tạo nhóm object");
            return group;
        }

        // tổng số object đã vẽ
        private static int ObjectCount(Transform root)
        {
            var n = 0;
            foreach (Transform g in root) n += g.childCount;
            return n;
        }
    }
}
