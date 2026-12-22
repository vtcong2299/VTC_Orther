using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    internal class PlatformVersionWindow : EditorWindow
    {
        private static readonly string[] IosVersions = { "15.0", "16.0", "17.0", "18.0", "26.0" };

        private int[] minLevels, targetLevels;
        private string[] minNames, targetNames;

        [MenuItem("VTC/Build Target Version", priority = 4)]
        private static void Open() => GetWindow<PlatformVersionWindow>("Build Target Version").minSize = new Vector2(400, 270);

        // dựng danh sách mức API cho 2 ô chọn Android
        private void OnEnable()
        {
            minLevels = PlatformVersionSettings.AndroidLevels();
            minNames = minLevels.Select(v => "API " + v).ToArray();
            targetLevels = minLevels.Where(v => v >= 33).Prepend(0).ToArray();
            targetNames = targetLevels.Select(v => v == 0 ? "Tự động (bản cao nhất đã cài)" : "API " + v).ToArray();
        }

        // vẽ bảng chọn, đổi ô nào là lưu và áp dụng ngay
        private void OnGUI()
        {
            var settings = PlatformVersionSettings.instance;

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.LabelField("Android", EditorStyles.boldLabel);
            var min = EditorGUILayout.IntPopup("Minimum API", settings.androidMin, minNames, minLevels);
            var target = EditorGUILayout.IntPopup("Target API", settings.androidTarget, targetNames, targetLevels);
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("iOS", EditorStyles.boldLabel);
            var iosIndex = EditorGUILayout.Popup("Minimum iOS", Array.IndexOf(IosVersions, settings.iosMin), IosVersions);
            if (EditorGUI.EndChangeCheck()) SetValues(min, target, iosIndex < 0 ? settings.iosMin : IosVersions[iosIndex]);

            EditorGUILayout.Space(8);
            DrawStatus(settings);
            if (GUILayout.Button("Về mặc định (API 26 / API 36 / iOS 15)", GUILayout.Height(24)))
                SetValues(PlatformVersionSettings.DefaultAndroidMin, PlatformVersionSettings.DefaultAndroidTarget, PlatformVersionSettings.DefaultIos);
        }

        // báo đã lưu chưa và có lệch với Player Settings không
        private static void DrawStatus(PlatformVersionSettings settings)
        {
            if (settings.configured && settings.AndroidMatches && settings.IosMatches)
            {
                EditorGUILayout.HelpBox("Đã lưu cho project này (ProjectSettings/VtcPlatformVersion.asset) và áp dụng vào Player Settings.", MessageType.Info);
                return;
            }

            EditorGUILayout.HelpBox(settings.configured
                ? "Player Settings đang khác bảng này. Lúc build tool sẽ đặt lại theo bảng."
                : "Project này chưa lưu lựa chọn, tool chưa đổi gì. Bấm nút dưới hoặc đổi một ô bất kỳ để lưu.", MessageType.Warning);
            if (GUILayout.Button("Lưu và áp dụng", GUILayout.Height(28))) settings.SaveAndApply();
        }

        // ghi giá trị mới, target luôn không thấp hơn min
        private static void SetValues(int min, int target, string ios)
        {
            var settings = PlatformVersionSettings.instance;
            settings.androidMin = min;
            settings.androidTarget = target == 0 ? 0 : Mathf.Max(min, target);
            settings.iosMin = ios;
            settings.SaveAndApply();
        }
    }
}
