using System;
using System.IO;
using System.Linq;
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

        // Phạm vi bản đồ: danh sách cho phép, nên folder lạ ở gốc project không lọt vào
        private const string IgnoreScope = @"# Graphify: chỉ lập bản đồ code trong Assets và Packages.
# Phạm vi đặt ở đây thay vì cờ --no-gitignore: cờ đó chỉ lưu trong graphify-out, mất thư mục là mất luôn Packages/VTC_*.
/*
!/Assets/
!/Packages/
!/Packages/*/

# Không phải code
*.json
*.md
*.yml
*.yaml
*.csproj
*.sln
**/.git/
";

        // Bỏ qua thêm: plugin bên thứ ba và package không cần tra code
        private const string Ignore = IgnoreScope + @"
Assets/Plugins/
Assets/TextMesh Pro/
Assets/StompyRobot/
Assets/BuildReport/
Assets/NiceVibrations/
Assets/Ultimate Joystick/
Packages/VTC_MCP/
";

        // Plugin bên thứ ba thêm vào .graphifyignore của project đã setup từ bản cũ
        private static readonly string[] IgnoredPlugins = { "Assets/StompyRobot/", "Assets/BuildReport/", "Assets/NiceVibrations/", "Assets/Ultimate Joystick/" };

        // Luật tra code của studio, thay cho mục mặc định mà lệnh graphify claude install ghi ra
        private const string Rules = @"## graphify

Bản đồ code của project nằm ở `graphify-out/`, chỉ chứa code. Mỗi câu hỏi dùng đúng một công cụ:

| Cần biết / làm | Dùng |
|---|---|
| Đã biết tên class, hàm hoặc file | grep / đọc thẳng file |
| Chưa biết class nào, chỉ có mô tả tính năng hoặc hành vi | `graphify query ""<câu hỏi>""` bằng tiếng Anh, kèm từ khóa có thể có trong tên class, rồi đọc file tìm được |
| Class nối với gì, sửa nó ảnh hưởng file nào | `graphify explain ""X""`, `graphify affected ""X""`, `graphify path ""A"" ""B""` |
| Scene, prefab, component, giá trị Inspector, `.asset`, GUID | Unity MCP `rql-query` (sửa bằng `rql-mutate`, đang tắt sẵn), không grep YAML |
| Kiểm tra biên dịch sau khi sửa `.cs` | `assets-refresh`, rồi `console-get-logs` |
| Chạy thử luồng game | `playtest`, đang tắt sẵn (flow trong `Docs/Playtest.md`, chưa có thì viết theo skill `matrix-playmode`) |

- Tool Unity MCP đang tắt thì bật bằng `tool-set-enabled-state` trước khi gọi; tìm tên tool bằng `unity-tool-list`.
- Trước khi refactor, đổi tên hoặc xóa: luôn grep lại, vì kết quả graphify có thể thiếu file.
- Sửa `.cs` bằng Edit/Write thì hook tự update graph. Sửa bằng Bash, PowerShell hoặc script: chạy `graphify update .` một lần
  khi xong. Build lại toàn bộ: `graphify extract . --code-only --force --allow-dedup-shrink`; phạm vi chỉnh trong `.graphifyignore`.
- Unity không biên dịch khi cửa sổ Editor mất focus: `isCompiling` treo thì nhờ user bấm vào Unity. Sửa code liên tục thì tắt
  VTC > Auto Reload Domain, bấm Ctrl+R khi cần biên dịch.
- Tra code thì chạy thẳng các lệnh trên, không mở skill `graphify` (rất dài, chỉ dùng khi user gõ `/graphify`).
- Khi giao subagent khám phá code, đưa các luật này vào prompt của nó.
- Không `git add -f` thư mục `graphify-out/`.";

        // Một mục hook nhắc chạy graphify query trước khi grep / đọc file (không khớp hook-guard compact)
        private const string NudgeHook = @"\{\s*""matcher""\s*:\s*""[^""]*""\s*,\s*""hooks""\s*:\s*\[\s*\{[^{}]*graphify[^{}]*hook-guard (search|read)\b[^{}]*\}\s*\]\s*\}";

        // Thư mục graph được dựng lại liên tục, không đưa lên git
        private const string GraphFolder = "graphify-out/";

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
            ApplyRules(root, null);
            log.AppendLine("✔ Luật graphify của studio trong CLAUDE.md, gỡ hook nhắc query");
            if (!Step(log, "Dựng graph", "extract . --code-only --force --allow-dedup-shrink", root, 900000)) return (false, log.ToString());
            if (!Step(log, "Báo cáo GRAPH_REPORT.md", "cluster-only . --no-label", root, 300000)) return (false, log.ToString());

            if (Directory.Exists(Path.Combine(root, ".git")) || File.Exists(Path.Combine(root, ".git")))
                Step(log, "Git hook (commit, pull, đổi nhánh)", "hook install", root, 60000);
            else log.AppendLine("– Bỏ qua git hook: project chưa có git. Sau khi git init, chạy lại menu này.");
            return (true, log.ToString());
        }

        // Cập nhật mục ## graphify trong CLAUDE.md, .graphifyignore và gỡ hook nhắc query, trả về số file đã đổi
        internal static int ApplyRules(string root, System.Action<string> backup)
        {
            var claudeMd = Path.Combine(root, "CLAUDE.md");
            if (!File.Exists(claudeMd)) return 0;
            var current = File.ReadAllText(claudeMd);
            var section = Regex.Match(current, @"^## graphify[ \t]*\r?\n.*?(?=^## |\z)", RegexOptions.Multiline | RegexOptions.Singleline);
            if (!section.Success) return 0;
            IgnoreGraphInGit(root);

            var isLast = section.Index + section.Length == current.Length;
            var rules = Rules.Replace("\r\n", "\n") + (isLast ? "\n" : "\n\n");
            if (current.Contains("\r\n")) rules = rules.Replace("\n", "\r\n");
            var changed = WriteIfChanged(claudeMd, current, current.Remove(section.Index, section.Length).Insert(section.Index, rules), backup);

            changed += AddIgnoredPlugins(Path.Combine(root, ".graphifyignore"), backup);

            var settings = Path.Combine(root, ".claude", "settings.json");
            if (!File.Exists(settings)) return changed;
            var json = File.ReadAllText(settings);
            var cleaned = RemoveJsonItem(json, NudgeHook);
            if (cleaned != json) cleaned = RemoveJsonItem(cleaned, @"""PreToolUse""\s*:\s*\[\s*\]");
            return changed + WriteIfChanged(settings, json, cleaned, backup);
        }

        // Thêm graphify-out/ vào gitignore global của máy để mọi project tự bỏ qua, nhắc nếu project đã lỡ commit
        private static void IgnoreGraphInGit(string root)
        {
            var (exit, configured) = VtcProcess.Run("git", "config --global --type=path --get core.excludesFile", root, 15000);
            if (exit == -1) return;

            var path = exit == 0 && configured != "" ? configured : DefaultGitIgnore();
            var text = File.Exists(path) ? File.ReadAllText(path) : "";
            if (!text.Split('\n').Any(l => l.Trim().Trim('/') == GraphFolder.TrimEnd('/')))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.AppendAllText(path, (text == "" || text.EndsWith("\n") ? "" : "\n") + GraphFolder + "\n");
                Debug.Log($"{Tag}Đã thêm {GraphFolder} vào gitignore global: {path}");
            }

            var (listExit, tracked) = VtcProcess.Run("git", "ls-files " + GraphFolder, root, 15000);
            if (listExit == 0 && tracked != "")
                Debug.LogWarning($"{Tag}{GraphFolder} đã được commit từ trước nên git vẫn theo dõi. Gỡ bằng: git rm -r -q --cached graphify-out rồi commit.");
        }

        // Đường dẫn gitignore global git tự đọc khi chưa cấu hình core.excludesFile
        private static string DefaultGitIgnore()
        {
            var config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (!string.IsNullOrEmpty(config)) return Path.Combine(config, "git", "ignore");
            var home = Environment.GetEnvironmentVariable("HOME");
            if (string.IsNullOrEmpty(home)) home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(home, ".config", "git", "ignore");
        }

        // Thêm luật phạm vi vào đầu và plugin còn thiếu vào cuối .graphifyignore đã có, giữ nguyên dòng cũ
        private static int AddIgnoredPlugins(string path, System.Action<string> backup)
        {
            if (!File.Exists(path)) return 0;
            var text = File.ReadAllText(path);
            var newLine = text.Contains("\r\n") ? "\r\n" : "\n";
            var lines = text.Split('\n').Select(l => l.Trim()).ToList();
            var added = "";
            // luật phạm vi phải đứng đầu file: dòng sau thắng dòng trước
            if (!lines.Contains("/*")) added = IgnoreScope.Replace("\r\n", "\n").Replace("\n", newLine) + newLine;
            var missing = IgnoredPlugins.Where(p => !lines.Contains(p)).ToList();
            if (missing.Count == 0 && added == "") return 0;
            return WriteIfChanged(path, text, added + text.TrimEnd() + newLine + string.Concat(missing.Select(m => m + newLine)), backup);
        }

        // Xóa các phần tử khớp pattern kèm đúng một dấu phẩy liền kề để JSON vẫn hợp lệ
        private static string RemoveJsonItem(string json, string pattern)
            => Regex.Replace(Regex.Replace(json, @",\s*" + pattern, ""), pattern + @"\s*,?\s*", "");

        // Ghi file khi nội dung khác bản cũ, sao lưu bản cũ trước, trả về 1 nếu có ghi
        private static int WriteIfChanged(string path, string old, string text, System.Action<string> backup)
        {
            if (text == old) return 0;
            backup?.Invoke(path);
            File.WriteAllText(path, text);
            return 1;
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
