using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    internal class PlatformVersionBuild : IPreprocessBuildWithReport
    {
        // giữ nguyên marker của script IOSPodsDeploymentTargetFix cũ để 2 bên không chèn trùng post_install
        private const string Marker = "# [IOSPodsDeploymentTargetFix]";

        public int callbackOrder => -100;

        // đặt lại Player Settings theo lựa chọn đã lưu trước khi build
        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android && report.summary.platform != BuildTarget.iOS) return;
            if (!PlatformVersionSettings.instance.configured) return;

            var changes = PlatformVersionSettings.instance.Apply();
            if (changes.Count > 0) Debug.Log("[VTC] Build Target Version: đã đặt lại " + string.Join("; ", changes) + ".");
        }

        // chèn post_install vào Podfile; External Dependency Manager tạo Podfile ở bước 40, chạy pod install ở bước 50
        [PostProcessBuild(45)]
        public static void PatchPodfile(BuildTarget target, string buildPath)
        {
            var podfile = Path.Combine(buildPath, "Podfile");
            if (target != BuildTarget.iOS || !PlatformVersionSettings.instance.configured || !File.Exists(podfile)) return;

            var min = PlatformVersionSettings.instance.iosMin;
            var text = Regex.Replace(File.ReadAllText(podfile), Regex.Escape(Marker) + @".*?^end[ \t]*\r?$\n?", "", RegexOptions.Singleline | RegexOptions.Multiline);
            if (Regex.IsMatch(text, @"^\s*post_install\b", RegexOptions.Multiline))
            {
                Debug.LogWarning("[VTC] Podfile đã có post_install riêng, bỏ qua bước sửa Podfile (bước sửa Pods.xcodeproj vẫn chạy).");
                return;
            }

            text = text.TrimEnd() + "\n\n" + Marker + "\n" +
                   "post_install do |installer|\n" +
                   "  installer.pods_project.targets.each do |t|\n" +
                   "    t.build_configurations.each do |c|\n" +
                   "      if c.build_settings['IPHONEOS_DEPLOYMENT_TARGET'].to_f < " + min + "\n" +
                   "        c.build_settings['IPHONEOS_DEPLOYMENT_TARGET'] = '" + min + "'\n" +
                   "      end\n" +
                   "    end\n" +
                   "  end\n" +
                   "end\n";
            File.WriteAllText(podfile, text);
            Debug.Log($"[VTC] Đã thêm post_install vào Podfile (iOS {min}).");
        }

        // dự phòng khi pod install đã chạy: nâng thẳng trong Pods.xcodeproj
        [PostProcessBuild(100)]
        public static void PatchPodsProject(BuildTarget target, string buildPath)
        {
            var pbx = Path.Combine(buildPath, "Pods/Pods.xcodeproj/project.pbxproj");
            if (target != BuildTarget.iOS || !PlatformVersionSettings.instance.configured || !File.Exists(pbx)) return;

            var min = PlatformVersionSettings.instance.iosMin;
            var count = 0;
            var text = Regex.Replace(File.ReadAllText(pbx), @"IPHONEOS_DEPLOYMENT_TARGET = ([0-9.]+);", m =>
            {
                if (ParseVersion(m.Groups[1].Value) >= ParseVersion(min)) return m.Value;
                count++;
                return "IPHONEOS_DEPLOYMENT_TARGET = " + min + ";";
            });
            if (count == 0) return;

            File.WriteAllText(pbx, text);
            Debug.Log($"[VTC] Đã nâng {count} cấu hình trong Pods.xcodeproj lên iOS {min}.");
        }

        // đọc số phiên bản, chấp nhận cả dạng "12"
        private static Version ParseVersion(string value) => Version.TryParse(value.Contains(".") ? value : value + ".0", out var version) ? version : new Version(0, 0);
    }
}
