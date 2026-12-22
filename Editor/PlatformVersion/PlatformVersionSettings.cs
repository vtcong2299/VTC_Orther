using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    [UnityEditor.FilePath("ProjectSettings/VtcPlatformVersion.asset", UnityEditor.FilePathAttribute.Location.ProjectFolder)]
    internal class PlatformVersionSettings : ScriptableSingleton<PlatformVersionSettings>
    {
        public const int DefaultAndroidMin = 26;
        public const int DefaultAndroidTarget = 36;
        public const string DefaultIos = "15.0";

        // chưa lưu lần nào thì tool không đụng vào Player Settings của project
        public bool configured;
        public int androidMin = DefaultAndroidMin;
        public int androidTarget = DefaultAndroidTarget;
        public string iosMin = DefaultIos;

        public bool AndroidMatches => (int)PlayerSettings.Android.minSdkVersion == androidMin && (int)PlayerSettings.Android.targetSdkVersion == androidTarget;
        public bool IosMatches => PlayerSettings.iOS.targetOSVersionString == iosMin;

        // các mức API bản Unity này hỗ trợ, thêm sẵn những mức mới mà enum cũ chưa có
        public static int[] AndroidLevels() => typeof(AndroidSdkVersions).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => !f.IsDefined(typeof(ObsoleteAttribute), false))
            .Select(f => (int)f.GetRawConstantValue())
            .Where(v => v > 0)
            .Union(new[] { DefaultAndroidMin, 33, 34, 35, DefaultAndroidTarget })
            .OrderBy(v => v).ToArray();

        // lưu lựa chọn vào ProjectSettings rồi gán vào Player Settings
        public void SaveAndApply()
        {
            configured = true;
            Save(true);
            Apply();
        }

        // gán vào Player Settings, trả về danh sách mục đã đổi
        public List<string> Apply()
        {
            var changes = new List<string>();
            if (!AndroidMatches)
            {
                PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)androidMin;
                PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)androidTarget;
                changes.Add($"Android min API {androidMin}, target {(androidTarget == 0 ? "tự động" : "API " + androidTarget)}");
            }
            if (!IosMatches)
            {
                PlayerSettings.iOS.targetOSVersionString = iosMin;
                changes.Add("iOS tối thiểu " + iosMin);
            }
            if (changes.Count > 0) AssetDatabase.SaveAssets();
            return changes;
        }
    }
}
