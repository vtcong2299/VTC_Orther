#if UNITY_6000_3_OR_NEWER
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEditor;
using UnityEditor.Toolbars;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // chỉnh Time.timeScale trên thanh công cụ, bên trái cụm nút Play
    [InitializeOnLoad]
    internal static class TimeScaleToolbar
    {
        private const string ElementPath = "VTC/Time Scale";
        private static readonly float[] Steps = { 0f, 0.1f, 0.25f, 0.5f, 0.75f, 1f, 1.5f, 2f, 3f, 5f, 10f, 20f };
        private static readonly string ShownKey = "vtcong.timescale.shown." + Application.dataPath.GetHashCode();

        private static float shownScale = 1f;

        // đăng ký theo dõi play mode và giá trị timeScale
        static TimeScaleToolbar()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += RefreshIfChanged;
            EditorApplication.delayCall += ShowOnce;
        }

        // Unity ẩn nút mới theo mặc định, tự bật một lần cho mỗi project
        private static void ShowOnce()
        {
            if (EditorPrefs.GetBool(ShownKey)) return;
            var setDisplayed = typeof(MainToolbar).GetMethod("SetDisplayedAll", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (setDisplayed == null) return;
            setDisplayed.Invoke(null, new object[] { ElementPath, true });
            EditorPrefs.SetBool(ShownKey, true);
        }

        // tạo 3 ô: giảm, giá trị, tăng
        [MainToolbarElement(ElementPath, defaultDockPosition = MainToolbarDockPosition.Middle, defaultDockIndex = -100)]
        public static IEnumerable<MainToolbarElement> Create()
        {
            var playing = EditorApplication.isPlaying;
            shownScale = Time.timeScale;
            yield return new MainToolbarButton(new MainToolbarContent("−", "Giảm tốc độ game"), Decrease) { enabled = playing };
            yield return new MainToolbarDropdown(new MainToolbarContent("x" + Format(shownScale), "Time Scale: bấm để chọn hoặc nhập giá trị (chỉ khi đang Play)"), OpenPopup) { enabled = playing };
            yield return new MainToolbarButton(new MainToolbarContent("+", "Tăng tốc độ game"), Increase) { enabled = playing };
        }

        // số gọn, tối đa 2 chữ số lẻ
        private static string Format(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        // về mức thấp hơn gần nhất
        private static void Decrease() => SetScale(StepDown(Time.timeScale));

        // lên mức cao hơn gần nhất
        private static void Increase() => SetScale(StepUp(Time.timeScale));

        // mức ngay dưới giá trị hiện tại
        internal static float StepDown(float value)
        {
            for (int i = Steps.Length - 1; i >= 0; i--)
                if (Steps[i] < value - 0.001f) return Steps[i];
            return Steps[0];
        }

        // mức ngay trên giá trị hiện tại, quá mức cuối thì giữ nguyên
        internal static float StepUp(float value)
        {
            foreach (var step in Steps)
                if (step > value + 0.001f) return step;
            return value;
        }

        // gán timeScale, Unity chỉ nhận từ 0 đến 100
        private static void SetScale(float value)
        {
            if (EditorApplication.isPlaying) Time.timeScale = Mathf.Clamp(value, 0f, 100f);
        }

        // mở ô chọn mức và nhập số
        private static void OpenPopup(Rect rect) => PopupWindow.Show(rect, new ScalePopup());

        // về 1 ngay trước khi play và sau khi tắt play
        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            var isEdit = state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.EnteredEditMode;
            if (isEdit && !Mathf.Approximately(Time.timeScale, 1f)) Time.timeScale = 1f;
            // bật hoặc khoá nút theo play mode
            MainToolbar.Refresh(ElementPath);
        }

        // game tự đổi timeScale thì số trên thanh công cụ đổi theo
        private static void RefreshIfChanged()
        {
            if (Mathf.Approximately(shownScale, Time.timeScale)) return;
            shownScale = Time.timeScale;
            MainToolbar.Refresh(ElementPath);
        }

        private class ScalePopup : PopupWindowContent
        {
            private const int Columns = 4;

            // cỡ khung vừa ô nhập và các nút
            public override Vector2 GetWindowSize() => new Vector2(208, 32 + Mathf.CeilToInt(Steps.Length / (float)Columns) * 22);

            // ô nhập số và các mức có sẵn
            public override void OnGUI(Rect rect)
            {
                EditorGUIUtility.labelWidth = 80;
                EditorGUI.BeginChangeCheck();
                var value = EditorGUILayout.DelayedFloatField("Time Scale", Time.timeScale);
                if (EditorGUI.EndChangeCheck()) SetScale(value);

                for (int i = 0; i < Steps.Length; i += Columns)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        for (int j = i; j < i + Columns && j < Steps.Length; j++)
                        {
                            if (!GUILayout.Button("x" + Format(Steps[j]), GUILayout.Width(46))) continue;
                            SetScale(Steps[j]);
                            editorWindow.Close();
                        }
                    }
                }
            }
        }
    }
}
#endif
