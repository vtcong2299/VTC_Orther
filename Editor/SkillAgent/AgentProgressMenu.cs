using System.IO;
using UnityEditor;
using UnityEngine;
using Vtcong.Orther.Editor;

namespace SkillAgent
{
    // Bật/tắt thanh tiến độ subagent hiện trên ô chat Swttch trong Rider, phần chạy nằm ở SkillAgent/AgentProgress~
    public static class AgentProgressMenu
    {
        private const string Menu = "VTC/Skill Agent/Agent Progress (thanh tiến độ agent)";
        private const string Tag = "[AgentProgress] ";

        private static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

        // đang bật khi hook của thanh bar có trong settings.local.json
        private static bool IsOn
        {
            get
            {
                var path = Path.Combine(ProjectRoot, ".claude", "settings.local.json");
                return File.Exists(path) && File.ReadAllText(path).Contains("agent-progress/hook.js");
            }
        }

        // đảo trạng thái bật tắt
        [MenuItem(Menu, priority = -12)]
        private static void Toggle()
        {
            var turnOn = !IsOn;
            if (Run(turnOn ? "on" : "off") && turnOn)
                Debug.Log(Tag + "Đóng rồi mở lại tab chat trong Rider và mở phiên Claude mới để thấy thanh tiến độ.");
        }

        // hiện dấu tick theo trạng thái
        [MenuItem(Menu, true)]
        private static bool ToggleValidate()
        {
            UnityEditor.Menu.SetChecked(Menu, IsOn);
            return true;
        }

        // package vừa lên bản mới thì chép lại phần chạy, chỉ khi đang bật
        internal static void Refresh()
        {
            if (IsOn) Run("refresh");
        }

        // tìm Node, vì Unity mở từ Hub trên macOS thường thiếu PATH của Homebrew
        private static string NodePath()
        {
            if (Application.platform != RuntimePlatform.OSXEditor) return "node";
            foreach (var path in new[] { "/opt/homebrew/bin/node", "/usr/local/bin/node" })
                if (File.Exists(path)) return path;
            return "node";
        }

        // chạy install.js bằng Node và in kết quả ra Console
        private static bool Run(string command)
        {
            var source = SkillAgentInstaller.SourceFolder;
            if (source == null)
            {
                Debug.LogError(Tag + "Không tìm thấy thư mục SkillAgent của VTC_Orther.");
                return false;
            }
            var script = Path.Combine(source, "AgentProgress~", "install.js");
            var (exit, log) = VtcProcess.Run(NodePath(), $"\"{script}\" {command} \"{ProjectRoot}\"", ProjectRoot, 30000);
            if (exit == 0) Debug.Log(Tag + log);
            else Debug.LogError(Tag + log + "\nThanh tiến độ cần Node.js 18 trở lên (nodejs.org).");
            return exit == 0;
        }
    }
}
