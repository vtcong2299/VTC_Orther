using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    [InitializeOnLoad]
    public static class VibrationSetup
    {
        private const string Define = "VTC_NICEVIBRATIONS";
        private const string DataType = "Vtcong.Vibration.VibrationData, vtcong.orther.vibration";
        private const string AssetPath = "Assets/Resources/VibrationData.asset";
        private static readonly NamedBuildTarget[] Targets = { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.Standalone };

        private static bool HasNiceVibrations => AssetDatabase.FindAssets("MoreMountains.NiceVibrations t:AssemblyDefinitionAsset").Length > 0;

        static VibrationSetup() => EditorApplication.delayCall += SyncDefine;

        // Bật VTC_NICEVIBRATIONS khi project có Nice Vibrations, tắt khi không có
        private static void SyncDefine()
        {
            var has = HasNiceVibrations;
            foreach (var target in Targets)
            {
                var defines = PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(d => d.Length > 0).ToList();
                if (defines.Contains(Define) == has) continue;
                if (has) defines.Add(Define);
                else defines.Remove(Define);
                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines));
            }
        }

        // Tìm VibrationData (chuyển vào Resources nếu đang nằm chỗ khác), chưa có thì tạo với giá trị mặc định
        [MenuItem("VTC/Vibration Data", priority = 23)]
        private static void Open()
        {
            if (!HasNiceVibrations)
            {
                EditorUtility.DisplayDialog("Vibration", "Cần import Nice Vibrations (Asset Store) trước.", "OK");
                return;
            }
            var type = Type.GetType(DataType);
            if (type == null)
            {
                SyncDefine();
                EditorUtility.DisplayDialog("Vibration", $"Đang bật {Define}. Đợi Unity biên dịch xong rồi bấm lại.", "OK");
                return;
            }

            var asset = AssetDatabase.FindAssets("t:VibrationData")
                .Select(g => AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault(a => a && a.GetType() == type);
            if (!asset) asset = Create(type);
            else if (AssetDatabase.GetAssetPath(asset) != AssetPath && !AssetDatabase.LoadMainAssetAtPath(AssetPath))
            {
                EnsureResourcesFolder();
                AssetDatabase.MoveAsset(AssetDatabase.GetAssetPath(asset), AssetPath);
            }
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        private static ScriptableObject Create(Type type)
        {
            EnsureResourcesFolder();
            var asset = ScriptableObject.CreateInstance(type);
            AssetDatabase.CreateAsset(asset, AssetPath);
            var so = new SerializedObject(asset);
            var units = so.FindProperty("units");
            units.arraySize = 3;
            SetUnit(units.GetArrayElementAtIndex(0), 0, 0.1f, 0.1f, 0.1f, 8, 5);
            SetUnit(units.GetArrayElementAtIndex(1), 1, 1f, 1f, 0.5f, 5, 6);
            SetUnit(units.GetArrayElementAtIndex(2), 2, 0.015f, 0.015f, 0.015f, 8, 4);
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return asset;
        }

        private static void SetUnit(SerializedProperty unit, int type, float intensity, float sharpness, float duration, int fallback, int ios)
        {
            unit.FindPropertyRelative("type").enumValueIndex = type;
            unit.FindPropertyRelative("intensity").floatValue = intensity;
            unit.FindPropertyRelative("sharpness").floatValue = sharpness;
            unit.FindPropertyRelative("duration").floatValue = duration;
            unit.FindPropertyRelative("fallbackHaptic").enumValueIndex = fallback;
            unit.FindPropertyRelative("iosHaptic").enumValueIndex = ios;
        }

        private static void EnsureResourcesFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        }
    }
}
