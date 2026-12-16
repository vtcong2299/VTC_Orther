using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Vtcong.Sdf.Editor
{
    // cọ vẽ trong Scene view của Map Painter (texture, object)
    internal interface IMapBrush
    {
        float Radius { get; set; }
        bool IsReady { get; }
        bool IsRadiusShown { get; }
        string Hint { get; }
        string NotReadyText { get; }
        void Begin(Vector3 point, Vector3 normal, bool isErase);
        void Drag(Vector3 point, Vector3 normal, bool isErase);
        void End();
    }

    // các khối giao diện bo tròn của Map Painter: tab viên thuốc, thẻ đánh số, ô ảnh, nút chọn nhanh, nút vẽ lớn
    internal static class MapGui
    {
        public const float Gap = 8f;
        private const float CellRadius = 12f;
        public static readonly Color ShapeColor = new(0.3f, 0.69f, 0.31f);
        public static readonly Color SculptColor = new(0.55f, 0.42f, 0.85f);
        public static readonly Color TextureColor = new(0.93f, 0.55f, 0.2f);
        public static readonly Color ObjectColor = new(0.18f, 0.7f, 0.76f);
        public static readonly Color PrimaryColor = new(0.24f, 0.55f, 0.99f);
        public static readonly Color WarnColor = new(0.88f, 0.38f, 0.24f);
        public static readonly Color GoColor = new(0.18f, 0.7f, 0.35f);
        public static readonly Color StopColor = new(0.9f, 0.28f, 0.3f);
        public static readonly Color OffColor = new(0.34f, 0.34f, 0.37f);
        private static readonly Color CardDark = new(0.185f, 0.185f, 0.2f);
        private static readonly Color CardLight = new(0.84f, 0.84f, 0.86f);
        private static readonly Color IdleDark = new(0.27f, 0.27f, 0.29f);
        private static readonly Color IdleLight = new(0.72f, 0.72f, 0.75f);
        private static readonly Color FootDark = new(0.17f, 0.17f, 0.18f);
        private static readonly Color FootLight = new(0.78f, 0.78f, 0.8f);
        private static readonly Color NameBar = new(0f, 0f, 0f, 0.62f);
        private static GUIStyle _pillStyle;
        private static GUIStyle _cardStyle;
        private static GUIStyle _titleStyle;
        private static GUIStyle _numStyle;
        private static GUIStyle _buttonStyle;
        private static GUIStyle _goStyle;
        private static GUIStyle _chipStyle;
        private static GUIStyle _chipSubStyle;
        private static GUIStyle _nameStyle;
        private static GUIStyle _addStyle;
        private static GUIStyle _labelStyle;
        private static GUIStyle _noteStyle;
        private static GUIStyle _linkStyle;
        private static GUIStyle _hintStyle;
        private static GUIStyle _footStyle;

        private static bool IsDark => EditorGUIUtility.isProSkin;
        private static Color CardColor => IsDark ? CardDark : CardLight;
        public static Color IdleColor => IsDark ? IdleDark : IdleLight;
        private static Color TextColor => IsDark ? Color.white : new Color(0.1f, 0.1f, 0.12f);
        private static bool IsRepaint => Event.current.type == EventType.Repaint;

        // tô hình chữ nhật bo góc
        public static void Fill(Rect r, Color c, float radius) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);

        // viền hình chữ nhật bo góc
        private static void Outline(Rect r, Color c, float width, float radius) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, width, radius);

        // khối nổi: mép dưới tối hơn như phím bấm
        private static void Raised(Rect r, Color c, float radius, float shade)
        {
            Fill(r, Color.Lerp(c, Color.black, 0.38f), radius);
            Fill(new Rect(r.x, r.y, r.width, r.height - shade), c, radius);
        }

        // màu sáng lên khi rê chuột
        private static Color Hover(Rect r, Color c) => r.Contains(Event.current.mousePosition) ? Color.Lerp(c, Color.white, 0.14f) : c;

        // vùng bấm được: con trỏ bàn tay, trả về true khi bấm chuột trái
        private static bool Click(Rect r)
        {
            EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        // hàng tab hình viên thuốc, mỗi tab một màu; trả về tab đang chọn
        public static int Pills(int current, GUIContent[] items, Color[] colors)
        {
            var area = GUILayoutUtility.GetRect(10f, 58f, GUILayout.ExpandWidth(true));
            var inner = new Rect(area.x + Gap, area.y + Gap, area.width - Gap * 2f, 46f);
            var w = (inner.width - (items.Length - 1) * 6f) / items.Length;
            _pillStyle ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 13, imagePosition = ImagePosition.ImageLeft };
            var iconSize = EditorGUIUtility.GetIconSize();
            EditorGUIUtility.SetIconSize(new Vector2(18f, 18f));
            for (var i = 0; i < items.Length; i++)
            {
                var r = new Rect(inner.x + i * (w + 6f), inner.y, w, inner.height);
                var isOn = i == current;
                if (IsRepaint) Raised(r, isOn ? colors[i] : Hover(r, IdleColor), 12f, 3f);
                _pillStyle.normal.textColor = isOn || IsDark ? Color.white : TextColor;
                var prev = GUI.color;
                GUI.color = isOn ? Color.white : new Color(1f, 1f, 1f, 0.75f);
                GUI.Label(new Rect(r.x, r.y, r.width, r.height - 3f), items[i], _pillStyle);
                GUI.color = prev;
                if (Click(r)) current = i;
            }
            EditorGUIUtility.SetIconSize(iconSize);
            return current;
        }

        // mở một thẻ bo tròn; number > 0 vẽ vòng số bước, number = 0 tô tiêu đề bằng màu nhấn
        public static void BeginCard(int number, string title, string note, Color accent)
        {
            _cardStyle ??= new GUIStyle { padding = new RectOffset(12, 12, 10, 12), margin = new RectOffset(8, 8, 0, 8) };
            var r = EditorGUILayout.BeginVertical(_cardStyle);
            if (IsRepaint) Fill(r, CardColor, 12f);
            if (!string.IsNullOrEmpty(title)) Title(number, title, accent);
            if (!string.IsNullOrEmpty(note)) Note(note);
            if (!string.IsNullOrEmpty(title) || !string.IsNullOrEmpty(note)) EditorGUILayout.Space(4);
        }

        // đóng thẻ
        public static void EndCard() => EditorGUILayout.EndVertical();

        // dòng tiêu đề của thẻ
        private static void Title(int number, string title, Color accent)
        {
            _titleStyle ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, clipping = TextClipping.Clip };
            _numStyle ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 11, normal = { textColor = Color.white } };
            var r = GUILayoutUtility.GetRect(10f, 22f, GUILayout.ExpandWidth(true));
            var x = r.x;
            if (number > 0)
            {
                var c = new Rect(r.x, r.y + 1f, 20f, 20f);
                if (IsRepaint) Fill(c, accent, 10f);
                GUI.Label(c, number.ToString(), _numStyle);
                x += 28f;
            }
            _titleStyle.normal.textColor = number > 0 ? TextColor : accent;
            GUI.Label(new Rect(x, r.y, r.xMax - x, r.height), title, _titleStyle);
        }

        // nhãn nhỏ màu xám phía trên một nhóm lựa chọn
        public static void Label(string text)
        {
            _labelStyle ??= new GUIStyle(EditorStyles.miniLabel) { fontSize = 11, padding = new RectOffset(2, 0, 2, 0) };
            EditorGUILayout.LabelField(text, _labelStyle);
        }

        // dòng ghi chú nhỏ tự xuống dòng
        public static void Note(string text)
        {
            _noteStyle ??= new GUIStyle(EditorStyles.wordWrappedMiniLabel) { fontSize = 10, padding = new RectOffset(2, 2, 0, 0) };
            EditorGUILayout.LabelField(text, _noteStyle);
        }

        // chữ gạch chân bấm được
        public static bool Link(string text, string tooltip = null)
        {
            _linkStyle ??= new GUIStyle(EditorStyles.miniLabel) { fontSize = 11, normal = { textColor = new Color(0.45f, 0.7f, 1f) }, hover = { textColor = new Color(0.65f, 0.82f, 1f) } };
            var content = new GUIContent(text, tooltip);
            var r = GUILayoutUtility.GetRect(content, _linkStyle, GUILayout.ExpandWidth(false));
            if (IsRepaint) EditorGUI.DrawRect(new Rect(r.x + 2f, r.yMax - 2f, r.width - 4f, 1f), _linkStyle.normal.textColor * 0.8f);
            GUI.Label(r, content, _linkStyle);
            return Click(r);
        }

        // mục thu gọn "Tinh chỉnh"
        public static bool Fold(bool isOpen, string text) => EditorGUILayout.Foldout(isOpen, text, true);

        // nút bo tròn màu đặc, chữ trắng đậm
        public static bool Button(string text, Color color, float height = 36f, string tooltip = null)
        {
            _buttonStyle ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 12, clipping = TextClipping.Clip, normal = { textColor = Color.white } };
            var r = GUILayoutUtility.GetRect(10f, height, GUILayout.ExpandWidth(true));
            if (IsRepaint) Raised(r, Hover(r, color), 10f, 3f);
            GUI.Label(new Rect(r.x, r.y, r.width, r.height - 3f), new GUIContent(text, tooltip), _buttonStyle);
            return Click(r);
        }

        // hàng nút chọn nhanh (chip), trả về chip vừa bấm hoặc current; current = -1 khi giá trị không khớp chip nào
        public static int Chips(int current, string[] main, string[] sub, Color accent)
        {
            _chipStyle ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 12, clipping = TextClipping.Clip };
            _chipSubStyle ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 9, clipping = TextClipping.Clip };
            var area = GUILayoutUtility.GetRect(10f, sub != null ? 38f : 32f, GUILayout.ExpandWidth(true));
            var w = (area.width - (main.Length - 1) * 6f) / main.Length;
            for (var i = 0; i < main.Length; i++)
            {
                var r = new Rect(area.x + i * (w + 6f), area.y + 2f, w, area.height - 4f);
                var isOn = i == current;
                if (IsRepaint) Fill(r, isOn ? accent : Hover(r, IdleColor), 9f);
                _chipStyle.normal.textColor = isOn ? Color.white : TextColor;
                _chipSubStyle.normal.textColor = isOn ? new Color(1f, 1f, 1f, 0.85f) : IsDark ? new Color(0.68f, 0.68f, 0.7f) : new Color(0.3f, 0.3f, 0.32f);
                if (sub == null) GUI.Label(r, main[i], _chipStyle);
                else
                {
                    GUI.Label(new Rect(r.x, r.y + 2f, r.width, 18f), main[i], _chipStyle);
                    GUI.Label(new Rect(r.x, r.y + 17f, r.width, 14f), sub[i], _chipSubStyle);
                }
                if (!Click(r)) continue;
                current = i;
                GUI.changed = true;
            }
            return current;
        }

        // vị trí chip có giá trị bằng value, -1 nếu không có
        public static int Match(float value, float[] values)
        {
            for (var i = 0; i < values.Length; i++)
            {
                if (Mathf.Abs(value - values[i]) <= values[i] * 0.01f) return i;
            }
            return -1;
        }

        // mở vùng chân cửa sổ (nền tối, ghim dưới đáy)
        public static void BeginFooter()
        {
            _footStyle ??= new GUIStyle { padding = new RectOffset(10, 10, 8, 8) };
            var r = EditorGUILayout.BeginVertical(_footStyle);
            if (!IsRepaint) return;
            EditorGUI.DrawRect(r, IsDark ? FootDark : FootLight);
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1f), new Color(0f, 0f, 0f, 0.35f));
        }

        // đóng vùng chân cửa sổ
        public static void EndFooter() => EditorGUILayout.EndVertical();

        // nút vẽ lớn: xanh "BẮT ĐẦU VẼ", đỏ nhấp nháy "DỪNG VẼ" khi đang vẽ; trả về trạng thái mới
        public static bool Go(bool isOn, float pulse)
        {
            _goStyle ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 16, normal = { textColor = Color.white } };
            var r = GUILayoutUtility.GetRect(10f, 52f, GUILayout.ExpandWidth(true));
            var color = isOn ? Color.Lerp(StopColor, Color.white, 0.16f * pulse) : GoColor;
            if (IsRepaint) Raised(r, Hover(r, color), 14f, 4f);
            GUI.Label(new Rect(r.x, r.y, r.width, r.height - 4f), isOn ? "■  DỪNG VẼ   (Esc)" : "✎  BẮT ĐẦU VẼ", _goStyle);
            return Click(r) ? !isOn : isOn;
        }

        // dòng nhắc dưới nút vẽ
        public static void FootHint(string text, bool isWarn)
        {
            _hintStyle ??= new GUIStyle(EditorStyles.wordWrappedMiniLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 10 };
            _hintStyle.normal.textColor = isWarn ? new Color(1f, 0.72f, 0.35f) : IsDark ? new Color(0.62f, 0.62f, 0.65f) : new Color(0.3f, 0.3f, 0.32f);
            EditorGUILayout.LabelField(text, _hintStyle);
        }

        // giữ vùng lưới cho count ô và 1 ô thêm; 3 cột khi cửa sổ hẹp, rộng hơn thì thêm cột
        public static Rect GridArea(int count, float aspect, out int cols, out Vector2 cell)
        {
            var width = EditorGUIUtility.currentViewWidth - 60f;
            cols = Mathf.Max(3, Mathf.FloorToInt((width + Gap) / (130f + Gap)));
            var w = (width - (cols - 1) * Gap) / cols;
            cell = new Vector2(w, w * aspect);
            var rows = Mathf.CeilToInt((count + 1) / (float)cols);
            return GUILayoutUtility.GetRect(width, rows * (cell.y + Gap), GUILayout.ExpandWidth(true));
        }

        // vị trí ô thứ i trong lưới
        public static Rect CellRect(Rect area, int i, int cols, Vector2 cell) => new(area.x + i % cols * (cell.x + Gap), area.y + i / cols * (cell.y + Gap), cell.x, cell.y);

        // vẽ ô ảnh bo tròn có tên; ô đang chọn có viền trắng, vòng màu nhấn và dấu ✓
        public static void DrawItem(Rect r, Texture tex, string label, bool isSelected, Color accent, ScaleMode mode)
        {
            if (!IsRepaint) return;
            var inner = r;
            if (isSelected)
            {
                Fill(r, accent, CellRadius + 2f);
                Fill(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f), Color.white, CellRadius);
                inner = new Rect(r.x + 5f, r.y + 5f, r.width - 10f, r.height - 10f);
            }
            Fill(inner, Hover(r, IdleColor), CellRadius - 2f);
            if (tex)
            {
                var pad = mode == ScaleMode.ScaleAndCrop ? 0f : 4f;
                GUI.DrawTexture(new Rect(inner.x + pad, inner.y + pad, inner.width - pad * 2f, inner.height - pad * 2f - (mode == ScaleMode.ScaleAndCrop ? 0f : 14f)), tex, mode, true, 0f, Color.white, 0f, mode == ScaleMode.ScaleAndCrop ? CellRadius - 2f : 0f);
            }
            var bar = new Rect(inner.x, inner.yMax - 20f, inner.width, 20f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, NameBar, Vector4.zero, new Vector4(0f, 0f, CellRadius - 2f, CellRadius - 2f));
            _nameStyle ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 11, clipping = TextClipping.Clip, normal = { textColor = Color.white } };
            GUI.Label(bar, label, _nameStyle);
            if (!isSelected) return;
            var tick = new Rect(inner.xMax - 24f, inner.y + 4f, 20f, 20f);
            Fill(tick, accent, 10f);
            GUI.Label(tick, "✓", _nameStyle);
        }

        // vẽ ô ảnh và nhận chuột; trả về nút chuột vừa bấm, -1 nếu không bấm
        public static int Item(Rect r, Texture tex, string label, bool isSelected, Color accent, ScaleMode mode = ScaleMode.ScaleAndCrop)
        {
            DrawItem(r, tex, label, isSelected, accent, mode);
            var e = Event.current;
            EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
            if (e.type != EventType.MouseDown || !r.Contains(e.mousePosition)) return -1;
            e.Use();
            return e.button;
        }

        // ô viền nét đứt "+" nhắc kéo asset vào
        public static void AddSlot(Rect r, string text)
        {
            if (!IsRepaint) return;
            _addStyle ??= new GUIStyle(EditorStyles.wordWrappedMiniLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 11 };
            Fill(r, new Color(0f, 0f, 0f, IsDark ? 0.18f : 0.06f), CellRadius);
            Outline(r, new Color(0.5f, 0.5f, 0.52f), 2f, CellRadius);
            GUI.Label(r, "+\n" + text, _addStyle);
        }

        // nhận asset (hoặc folder) kéo vào vùng: lúc rê chỉ kiểm tra bằng canUse, lúc thả mới convert; trả về danh sách lúc thả, null khi chưa thả
        public static List<Object> Drop(Rect area, Func<Object, bool> canUse, Func<Object, Object> convert, string folderFilter)
        {
            var e = Event.current;
            if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform) || !area.Contains(e.mousePosition)) return null;
            var isPerform = e.type == EventType.DragPerform;
            var sources = new List<Object>();
            foreach (var o in DragAndDrop.objectReferences)
            {
                var path = AssetDatabase.GetAssetPath(o);
                if (!string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path))
                {
                    foreach (var guid in AssetDatabase.FindAssets(folderFilter, new[] { path }))
                    {
                        var c = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                        if (canUse(c)) sources.Add(c);
                    }
                    continue;
                }
                if (canUse(o)) sources.Add(o);
            }
            DragAndDrop.visualMode = sources.Count > 0 ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            e.Use();
            if (!isPerform || sources.Count == 0) return null;
            DragAndDrop.AcceptDrag();
            var list = new List<Object>();
            foreach (var o in sources)
            {
                var c = convert(o);
                if (c && !list.Contains(c)) list.Add(c);
            }
            return list;
        }

        // menu chuột phải của một ô
        public static void ContextMenu(Action onRemove, Action onPing)
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Tìm trong Project"), false, () => onPing());
            menu.AddItem(new GUIContent("Xoá khỏi bảng"), false, () => onRemove());
            menu.ShowAsContext();
        }
    }
}
