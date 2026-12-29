using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    internal class AabSplitBinary : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        // bật Split khi build AAB, tắt khi build APK
        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android) return;

            bool isAab = EditorUserBuildSettings.buildAppBundle;
            if (Split == isAab) return;

            Split = isAab;
            AssetDatabase.SaveAssets();
            Debug.Log($"[VTC] Build {(isAab ? "AAB: đã bật" : "APK: đã tắt")} Split Application Binary (Player Settings > Android > Publishing Settings).");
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
