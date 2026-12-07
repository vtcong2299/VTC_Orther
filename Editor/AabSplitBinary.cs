using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    internal class AabSplitBinary : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android) return;

            if (EditorUserBuildSettings.buildAppBundle)
            {
                if (Split) return;
                Split = true;
                AssetDatabase.SaveAssets();
                Debug.Log("[VTC] Build AAB: đã bật Split Application Binary (Player Settings > Android > Publishing Settings).");
            }
            else if (Split)
            {
                Debug.LogWarning("[VTC] Build APK đang bật Split Application Binary: Unity sẽ tách dữ liệu ra file .obb, " +
                                 "cài riêng file APK sẽ thiếu dữ liệu. Tắt ở Player Settings > Android > Publishing Settings nếu không cần.");
            }
        }

        private static bool Split
        {
#if UNITY_2023_1_OR_NEWER
            get => PlayerSettings.Android.splitApplicationBinary;
            set => PlayerSettings.Android.splitApplicationBinary = value;
#else
            get => PlayerSettings.Android.useAPKExpansionFiles;
            set => PlayerSettings.Android.useAPKExpansionFiles = value;
#endif
        }
    }
}
