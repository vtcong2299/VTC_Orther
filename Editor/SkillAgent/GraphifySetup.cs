using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // Setup graphify cho project: bản đồ code để Claude Code tra cứu thay cho grep, tự cập nhật theo Edit/Write và git
    internal static class GraphifySetup
    {
        private const string Tag = "[Graphify] ";
        private const string Menu = "VTC/Skill Agent/Setup Graphify (bản đồ code)";

        private const string PostToolUse = @"""PostToolUse"": [
      {
        ""matcher"": ""Edit|Write"",
        ""hooks"": [
          {
            ""type"": ""command"",
            ""command"": ""(cd \""$CLAUDE_PROJECT_DIR\"" && graphify update . > /dev/null 2>&1 &)"",
            ""timeout"": 5
          }
        ]
      }
    ],";

        private const string Ignore = @"# Graphify: chỉ lập bản đồ code của project và các package VTC
Library/
Temp/
Logs/
obj/
UserSettings/
Build/
Builds/
.idea/
.vs/
.claude/
.git/
graphify-out/
Assets/Plugins/
Assets/TextMesh Pro/
Packages/VTC_MCP/
**/.git/
*.csproj
*.sln
";

        private static bool _running;

        // Chạy toàn bộ các bước setup ở luồng nền rồi in kết quả ra Console
        [MenuItem(Menu, priority = -13)]
        private static async void Setup()
        {
            _running = true;
            Debug.Log(Tag + "Đang setup, dựng graph lần đầu có thể mất vài phút ...");
            var root = Path.GetDirectoryName(Application.dataPath);
            var (ok, log) = await Task.Run(() => Run(root));
            _running = false;
            if (ok) Debug.Log(Tag + "Setup xong. Mở session Claude Code mới để nạp hook.\n" + log);
            else Debug.LogError(Tag + "Setup dừng giữa chừng.\n" + log);
        }

        [MenuItem(Menu, true)]
        private static bool SetupValidate() => !_running;

        // Các bước: kiểm tra CLI, .graphifyignore, CLAUDE.md + hook Claude, dựng graph, git hook
        private static (bool ok, string log) Run(string root)
        {
            var log = new StringBuilder();
            if (VtcProcess.Run("graphify", "--version", root, 15000).exit != 0)
                return (false, "Chưa có graphify. Cài bằng: uv tool install graphifyy (cần uv: astral.sh/uv), rồi mở lại Unity.");

            var ignore = Path.Combine(root, ".graphifyignore");
            if (!File.Exists(ignore))
            {
                File.WriteAllText(ignore, Ignore);
                log.AppendLine("✔ Tạo .graphifyignore");
            }
            else log.AppendLine("✔ Giữ .graphifyignore đã có");

            if (!Step(log, "CLAUDE.md + hook nhắc dùng graph", "claude install", root, 60000)) return (false, log.ToString());
            log.AppendLine(AddUpdateHook(root));
            if (!Step(log, "Dựng graph", "extract . --code-only --no-gitignore --allow-dedup-shrink", root, 900000)) return (false, log.ToString());
            if (!Step(log, "Báo cáo GRAPH_REPORT.md", "cluster-only . --no-label", root, 300000)) return (false, log.ToString());

            if (Directory.Exists(Path.Combine(root, ".git")) || File.Exists(Path.Combine(root, ".git")))
                Step(log, "Git hook (commit, pull, đổi nhánh)", "hook install", root, 60000);
            else log.AppendLine("– Bỏ qua git hook: project chưa có git. Sau khi git init, chạy lại menu này.");
            return (true, log.ToString());
        }

        // Chạy một lệnh graphify, ghi dòng kết quả vào log, trả về true nếu thành công
        private static bool Step(StringBuilder log, string label, string args, string root, int timeoutMs)
        {
            var (exit, output) = VtcProcess.Run("graphify", args, root, timeoutMs);
            if (exit == 0)
            {
                log.AppendLine("✔ " + label);
                return true;
            }
            log.AppendLine($"✘ {label} (graphify {args}, exit {exit}):\n{output}");
            return false;
        }

        // Đổi đường dẫn graphify tuyệt đối của máy này về tên lệnh, rồi thêm hook PostToolUse chạy graphify update sau mỗi Edit/Write
        private static string AddUpdateHook(string root)
        {
            var path = Path.Combine(root, ".claude", "settings.json");
            if (!File.Exists(path)) return "✘ Không thấy .claude/settings.json, thêm tay hook PostToolUse.";
            var json = Regex.Replace(File.ReadAllText(path), "\"[^\"]*graphify(\\.exe)? hook-guard", "\"graphify hook-guard", RegexOptions.IgnoreCase);
            if (json.Contains("graphify update"))
            {
                File.WriteAllText(path, json.TrimEnd() + "\n");
                return "✔ Giữ hook tự update đã có";
            }
            var key = json.IndexOf("\"hooks\"");
            var brace = key < 0 ? -1 : json.IndexOf('{', key);
            if (brace < 0) return "✘ .claude/settings.json không có \"hooks\", thêm tay hook PostToolUse.";
            File.WriteAllText(path, json.Insert(brace + 1, "\n    " + PostToolUse).TrimEnd() + "\n");
            return "✔ Thêm hook tự update graph sau mỗi Edit/Write";
        }
    }
}
