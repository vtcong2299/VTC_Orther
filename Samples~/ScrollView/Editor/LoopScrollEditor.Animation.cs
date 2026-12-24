using UnityEditor;
using UnityEngine;

namespace Vtcong.Scroll.Editor
{
    // tab Animation: bật tắt, kiểu làm sẵn, chi tiết, preset, xem thử
    internal sealed partial class LoopScrollEditor
    {
        private const float StyleButtonWidth = 104f;
        private const float StyleButtonHeight = 22f;

        // cùng thứ tự với ScrollDemoMode
        private static readonly string[] DemoNames = { "▶ Open", "▶ Scroll", "▶ Insert", "▶ Remove", "▶ Press" };

        private readonly ScrollAnimDemo _demo = new ScrollAnimDemo();
        private bool _demoRunning;

        // nội dung tab Animation
        private void DrawAnimationTab()
        {
            var preset = Prop(ScrollProps.AnimPreset);
            EditorGUILayout.PropertyField(preset, new GUIContent("Anim Preset", "Asset dùng chung cho nhiều danh sách, đè lên cấu hình bên dưới"));

            if (preset.hasMultipleDifferentValues)
            {
                EditorGUILayout.HelpBox("Các object đang chọn dùng preset khác nhau.", MessageType.Info);
                return;
            }

            var asset = preset.objectReferenceValue as ScrollAnimPreset;
            var shared = asset ? new SerializedObject(asset) : null;
            var anim = shared != null ? shared.FindProperty("settings") : Prop(ScrollProps.Anim);
            var enabled = anim.FindPropertyRelative("enabled");

            EditorGUILayout.PropertyField(enabled, new GUIContent("Enabled", "Bật animation cho danh sách"));
            DrawStyles(enabled.boolValue ? ScrollEditorData.GetAnim(serializedObject) : null);

            if (enabled.boolValue || enabled.hasMultipleDifferentValues)
            {
                if (asset) EditorGUILayout.HelpBox($"Đang dùng preset '{asset.name}'. Sửa bên dưới là sửa asset, mọi danh sách dùng nó đều đổi.", MessageType.Info);
                DrawDemo();
                DrawAnimDetails(anim);
            }

            DrawPresetButtons(asset);

            if (shared != null && shared.ApplyModifiedProperties()) RebuildInPlayMode();
            shared?.Dispose();
        }

        // lưới nút chọn nhanh một kiểu làm sẵn
        private void DrawStyles(ScrollAnimSettings current)
        {
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Styles", EditorStyles.boldLabel);

            int columns = Mathf.Max(2, Mathf.FloorToInt((EditorGUIUtility.currentViewWidth - 40f) / StyleButtonWidth));
            string now = current != null ? JsonUtility.ToJson(current) : null;
            int count = ScrollAnimStyleAdapter.Count;

            int selected = -1;
            var contents = new GUIContent[count];
            for (int i = 0; i < count; i++)
            {
                contents[i] = new GUIContent(ScrollAnimStyleAdapter.Name(i), ScrollAnimStyleAdapter.Description(i));
                if (selected < 0 && now != null && ScrollAnimStyleAdapter.Matches(i, now)) selected = i;
            }

            var area = EditorGUILayout.GetControlRect(false, (count + columns - 1) / columns * StyleButtonHeight);
            int picked = GUI.SelectionGrid(area, selected, contents, columns);
            if (picked != selected) ApplyStyle(picked);
            EditorGUILayout.HelpBox(selected < 0 ? "Bấm một kiểu để áp dụng, rồi chỉnh chi tiết bên dưới." : ScrollAnimStyleAdapter.Description(selected), MessageType.None);
        }

        // ghi kiểu làm sẵn vào component, bỏ preset nếu có
        private void ApplyStyle(int index)
        {
            Prop(ScrollProps.AnimPreset).objectReferenceValue = null;
            Prop(ScrollProps.Anim).boxedValue = ScrollAnimStyleAdapter.Create(index);
            serializedObject.ApplyModifiedProperties();
            RebuildInPlayMode();
            PlayDemo(ScrollDemoMode.Open);
            GUIUtility.ExitGUI();
        }

        // chi tiết theo từng giai đoạn, chỉ hiện thông số mà hiệu ứng dùng tới
        private void DrawAnimDetails(SerializedProperty anim)
        {
            Header("Open");
            var intro = anim.FindPropertyRelative("intro");
            var order = anim.FindPropertyRelative("introOrder");
            bool staggered = false;
            if (DrawMotion(intro, "Intro Effect"))
            {
                EditorGUILayout.PropertyField(order, new GUIContent("Order", "Thứ tự các item hiện ra"));
                staggered = order.hasMultipleDifferentValues || order.intValue != (int)IntroOrder.AllTogether;
            }

            // chèn nhiều item cùng lúc cũng trễ theo hai thông số này
            var insertEffect = anim.FindPropertyRelative("insert").FindPropertyRelative("effect");
            if (staggered || insertEffect.hasMultipleDifferentValues || insertEffect.intValue != (int)ItemEffect.None)
            {
                Relative(anim, "introStagger", "Stagger", "Độ trễ giữa hai bậc (giây), dùng khi mở và khi chèn nhiều item");
                Relative(anim, "introMaxSteps", "Max Steps", "Số bậc trễ tối đa, item sau đó hiện cùng bậc cuối");
            }

            Header("Scroll in");
            DrawMotion(anim.FindPropertyRelative("enter"), "Enter Effect");

            Header("Insert / Remove");
            DrawMotion(anim.FindPropertyRelative("insert"), "Insert Effect");
            DrawMotion(anim.FindPropertyRelative("remove"), "Remove Effect");
            Relative(anim, "moveDuration", "Move Duration", "Thời gian các item còn lại khép chỗ (giây)");
            Relative(anim, "moveEase", "Move Ease", "Đường cong khép chỗ");

            Header("Position");
            DrawPositionFields(anim);

            Header("Press");
            var press = anim.FindPropertyRelative("pressFeedback");
            EditorGUILayout.PropertyField(press, new GUIContent("Press Feedback", "Nhấn giữ thì item thu nhỏ nhẹ"));
            if (press.boolValue || press.hasMultipleDifferentValues) Relative(anim, "pressScale", "Press Scale", "Độ lớn khi đang nhấn");
        }

        // tiêu đề một nhóm
        private static void Header(string title)
        {
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        // vẽ một field con kèm tooltip
        private static void Relative(SerializedProperty parent, string name, string label, string tooltip) => EditorGUILayout.PropertyField(parent.FindPropertyRelative(name), new GUIContent(label, tooltip));

        // vẽ một chuyển động, trả true nếu có hiệu ứng
        private static bool DrawMotion(SerializedProperty motion, string label)
        {
            var effect = motion.FindPropertyRelative("effect");
            EditorGUILayout.PropertyField(effect, new GUIContent(label, "None = không chạy"));
            bool mixed = effect.hasMultipleDifferentValues;
            if (!mixed && effect.intValue == (int)ItemEffect.None) return false;

            EditorGUI.indentLevel++;
            Relative(motion, "duration", "Duration", "Thời lượng (giây)");
            Relative(motion, "ease", "Ease", "Đường cong chuyển động");
            if (mixed || ScrollAnimStyleAdapter.UsesDistance((ItemEffect)effect.intValue)) Relative(motion, "distance", "Distance", "Quãng dịch chuyển (px)");
            EditorGUI.indentLevel--;
            return true;
        }

        // hiệu ứng theo vị trí và các thông số nó dùng
        private static void DrawPositionFields(SerializedProperty anim)
        {
            var position = anim.FindPropertyRelative("position");
            EditorGUILayout.PropertyField(position, new GUIContent("Position Effect", "Biến đổi item theo vị trí trong khung nhìn"));
            bool mixed = position.hasMultipleDifferentValues;
            var effect = (PositionEffect)position.intValue;
            if (!mixed && effect == PositionEffect.None) return;

            EditorGUI.indentLevel++;
            if (mixed || ScrollAnimStyleAdapter.UsesScale(effect)) Relative(anim, "positionScale", "Edge Scale", "Độ lớn của item ở mép khung");
            if (mixed || ScrollAnimStyleAdapter.UsesAlpha(effect)) Relative(anim, "positionAlpha", "Edge Alpha", "Độ rõ của item ở mép khung");
            if (mixed || ScrollAnimStyleAdapter.UsesOffset(effect)) Relative(anim, "positionOffset", "Offset", "Độ lệch (px)");
            EditorGUI.indentLevel--;
        }

        // khung xem thử kèm nút phát từng giai đoạn
        private void DrawDemo()
        {
            EditorGUILayout.Space(6f);
            var settings = ScrollEditorData.GetAnim(serializedObject);

            // Inspector hẹp thì xếp nút thành hai hàng
            bool narrow = EditorGUIUtility.currentViewWidth < NarrowWidth;
            var buttons = EditorGUILayout.GetControlRect(false, narrow ? 44f : 22f);
            int clicked = GUI.SelectionGrid(buttons, -1, DemoNames, narrow ? 3 : DemoNames.Length);
            if (clicked >= 0) PlayDemo((ScrollDemoMode)clicked);

            var area = GUILayoutUtility.GetRect(10f, 170f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint && settings != null) _demo.Draw(area, settings);

            if (Application.isPlaying && GUILayout.Button(new GUIContent("Play Intro", "Chạy lại hiệu ứng mở trên danh sách đang chạy")))
                foreach (var item in targets)
                    if (item is LoopScroll scroll && scroll.IsInitialized) scroll.PlayIntro();
        }

        // bắt đầu xem thử, chỉ Repaint liên tục trong lúc đang phát
        private void PlayDemo(ScrollDemoMode mode)
        {
            _demo.Play(mode);
            if (_demoRunning) return;
            _demoRunning = true;
            EditorApplication.update += TickDemo;
        }

        // vẽ lại mỗi frame editor, hết giờ thì dừng
        private void TickDemo()
        {
            var settings = serializedObject.targetObject ? ScrollEditorData.GetAnim(serializedObject) : null;
            if (settings == null || _demo.IsFinished(settings)) StopDemo();
            Repaint();
        }

        // ngừng phát
        private void StopDemo()
        {
            _demo.Stop();
            if (!_demoRunning) return;
            _demoRunning = false;
            EditorApplication.update -= TickDemo;
        }

        // lưu thành preset hoặc chép preset về component
        private void DrawPresetButtons(ScrollAnimPreset asset)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Save as preset", "Lưu cấu hình đang dùng thành asset"))) SavePreset();
                if (asset && GUILayout.Button(new GUIContent("Unlink preset", "Chép preset vào component rồi bỏ gán"))) UnlinkPreset(asset);
            }
        }

        // tạo asset preset từ cấu hình đang dùng và gán vào
        private void SavePreset()
        {
            var current = ScrollEditorData.GetAnim(serializedObject);
            string path = EditorUtility.SaveFilePanelInProject("Lưu preset animation", "ScrollAnimPreset", "asset", "Chọn nơi lưu preset");
            if (!string.IsNullOrEmpty(path)) SavePresetTo(path, current);
            GUIUtility.ExitGUI();
        }

        // ghi cấu hình ra asset, đã có thì ghi đè, rồi gán vào component
        private void SavePresetTo(string path, ScrollAnimSettings current)
        {
            var preset = AssetDatabase.LoadAssetAtPath<ScrollAnimPreset>(path);
            bool isNew = !preset;
            if (isNew) preset = CreateInstance<ScrollAnimPreset>();
            else Undo.RecordObject(preset, "Save Anim Preset");

            preset.settings = Copy(current);
            if (isNew) AssetDatabase.CreateAsset(preset, path);
            else EditorUtility.SetDirty(preset);
            AssetDatabase.SaveAssetIfDirty(preset);

            Prop(ScrollProps.AnimPreset).objectReferenceValue = preset;
            serializedObject.ApplyModifiedProperties();
            RebuildInPlayMode();
        }

        // chép cấu hình preset về component rồi bỏ gán
        private void UnlinkPreset(ScrollAnimPreset asset)
        {
            Prop(ScrollProps.Anim).boxedValue = Copy(asset.settings);
            Prop(ScrollProps.AnimPreset).objectReferenceValue = null;
            serializedObject.ApplyModifiedProperties();
            RebuildInPlayMode();
            GUIUtility.ExitGUI();
        }

        // bản sao độc lập của cấu hình
        private static ScrollAnimSettings Copy(ScrollAnimSettings source) => JsonUtility.FromJson<ScrollAnimSettings>(JsonUtility.ToJson(source));
    }
}
