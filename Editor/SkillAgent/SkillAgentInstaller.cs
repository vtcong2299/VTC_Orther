using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Vtcong.Orther.Editor;

namespace SkillAgent
{
    [InitializeOnLoad]
    public static class SkillAgentInstaller
    {
        // guid of the VTC_Orther/SkillAgent folder: works whether the pack is a git package or sits under Assets
        const string SourceGuid = "3cb851f20ad3d56ee8eeb2bf27ed05c5";

        // version của pack đã cài vào project trên máy này
        const string StampPath = "Library/VtcSkillAgent.version";

        // thư mục SkillAgent thật trên đĩa, null nếu không thấy
        internal static string SourceFolder
        {
            get
            {
                var path = AssetDatabase.GUIDToAssetPath(SourceGuid);
                return string.IsNullOrEmpty(path) ? null : Path.GetFullPath(path);
            }
        }

        static SkillAgentInstaller() => EditorApplication.delayCall += () => Install(false);

        [MenuItem("VTC/Skill Agent/Install Skills (overwrite)", priority = -14)]
        static void InstallOverwrite() => Install(true);

        // Copy skill và CLAUDE.md template ra thư mục gốc project; pack vừa đổi version thì ghi đè skill cũ và luật graphify
        static void Install(bool overwrite)
        {
            var sourceRoot = AssetDatabase.GUIDToAssetPath(SourceGuid);
            if (string.IsNullOrEmpty(sourceRoot)) return;
            var projectRoot = Path.GetDirectoryName(Application.dataPath);
            // git package nằm trong Library/PackageCache: GetFullPath đổi đường dẫn ảo Packages/... ra thư mục thật
            var sourceFull = Path.GetFullPath(sourceRoot);
            var skillsSrc = Path.Combine(sourceFull, "skills");
            if (!Directory.Exists(skillsSrc)) return;

            var version = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(sourceRoot)?.version ?? "";
            var stamp = Path.Combine(projectRoot, StampPath);
            var updated = version != "" && (!File.Exists(stamp) || File.ReadAllText(stamp) != version);
            overwrite |= updated;
            var backupRoot = Path.Combine(projectRoot, "Library", "SkillAgentBackup", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            var backedUp = false;

            // chép bản cũ vào Library/SkillAgentBackup trước khi ghi đè, file sửa nhiều lần thì giữ bản đầu tiên
            void Backup(string file)
            {
                var dst = Path.Combine(backupRoot, file.Substring(projectRoot.Length + 1));
                backedUp = true;
                if (File.Exists(dst)) return;
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.Copy(file, dst);
            }

            var skillsDst = Path.Combine(projectRoot, ".claude", "skills");
            var copied = 0;
            foreach (var file in Directory.GetFiles(skillsSrc, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta")) continue;
                var dst = Path.Combine(skillsDst, InstalledPath(file.Substring(skillsSrc.Length + 1)));
                if (File.Exists(dst))
                {
                    if (!overwrite || SameContent(file, dst)) continue;
                    Backup(dst);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.Copy(file, dst, true);
                copied++;
            }

            if (overwrite) copied += RemoveOldSkills(skillsDst, Backup);

            var claudeMd = Path.Combine(projectRoot, "CLAUDE.md");
            var template = Path.Combine(sourceFull, "CLAUDE.template.md");
            if (!File.Exists(claudeMd) && File.Exists(template))
            {
                File.Copy(template, claudeMd);
                copied++;
            }
            else if (File.Exists(claudeMd) && File.Exists(template))
            {
                if (overwrite) copied += UpdateSkillTable(claudeMd, template, Backup);
                if (overwrite) copied += UpdateManagerSection(claudeMd, template, Backup);
                if (overwrite) copied += AddPreview3D(claudeMd, template, Backup);
                copied += SharedSections.Count(s => AppendSection(claudeMd, template, s));
            }

            if (overwrite) copied += GraphifySetup.ApplyRules(projectRoot, Backup);
            if (overwrite) AgentProgressMenu.Refresh();
            if (updated) File.WriteAllText(stamp, version);

            if (copied > 0) Debug.Log($"[SkillAgent] Installed {copied} file(s) into {projectRoot}" + (backedUp ? $", bản cũ ở {backupRoot}" : ""));
        }

        // Skill có file .js để trong folder "<tên>~" cho Unity khỏi import, chép ra project thì bỏ dấu ~
        static string InstalledPath(string relative) => Regex.Replace(relative, @"~(?=[\\/])", "");

        // So nội dung 2 file, bỏ qua khác biệt CRLF/LF do git
        static bool SameContent(string a, string b)
            => File.ReadAllBytes(a).Where(x => x != '\r').SequenceEqual(File.ReadAllBytes(b).Where(x => x != '\r'));

        // skill đã bỏ, gộp vào agent, và SHA256 của SKILL.md bản cuối: agent-1, 2, 3 (1.37.0), agent-n (1.38.0, 1.39.0)
        static readonly (string name, string hash)[] OldSkills =
        {
            ("agent-1", "781f6c954fdcb078c8685edc20609b060fd30626abb8f4e7e591e612487fc9e4"),
            ("agent-2", "84ea2af73fd234b31a1110ad44deea441311893080ccaa424b9cd3c0f9cb0ba8"),
            ("agent-3", "b83b9a2b46f915dafe028630928fc83acbe6279ffd76d7329aecc64ebda6ad98"),
            ("agent-n", "c239c9cc8856776d87de329412e73006fbda60050567d52a0aba39e7e8a143b1"),
        };

        // Xoá skill đã bỏ khỏi project sau khi sao lưu, skill đã sửa tay thì giữ nguyên và báo; trả về số skill đã xoá
        static int RemoveOldSkills(string skillsDst, Action<string> backup)
        {
            var removed = 0;
            foreach (var (name, hash) in OldSkills)
            {
                var folder = Path.Combine(skillsDst, name);
                var file = Path.Combine(folder, "SKILL.md");
                if (!File.Exists(file)) continue;
                if (Directory.GetFileSystemEntries(folder).Length > 1 || Sha256(File.ReadAllText(file).Replace("\r\n", "\n").TrimEnd()) != hash)
                {
                    Debug.LogWarning($"[SkillAgent] Skill {name} đã bỏ, thay bằng lệnh /agent <số>, nhưng {folder} đã sửa tay nên giữ nguyên.");
                    continue;
                }
                backup(file);
                Directory.Delete(folder, true);
                removed++;
            }
            return removed;
        }

        const string SkillSection = @"^## Skill của project[^\n]*\n.*?(?=^## |\z)";
        const string LayoutFile = "reference/ui-layout.md";

        // dòng của bảng skill bản 1.29.0, tách thành 2 dòng từ 1.29.1
        const string OldRow = "| Tạo, đổi tên script, prefab, folder; dựng layout UI, UI từ ảnh | `prefab-naming` |";

        // mọi dòng của mục skill dạng danh sách trước 1.29.0: mục chỉ gồm các dòng này là chưa ai sửa tay
        static readonly string[] OldLines =
        {
            "## Skill của project (ưu tiên hơn skill global)",
            "- `startclass-flow`: khởi tạo và luồng chạy (GameController, StartClass, SetInfo, Awake, OnValidate).",
            "- `game-coding`: code tối ưu, hệ thống có sẵn, kiểu viết.",
            "- `prefab-naming`: tên, folder, cách tạo prefab.",
            "- `ui-preview`: chụp UI thật, dựng 4 phương án hiệu ứng trong 1 file HTML để chọn trước khi code.",
            "Khi prompt có \"ui-preview\", \"dùng preview\" hoặc \"preview trước\", hoặc khi làm hiệu ứng/animation UI mà chưa chốt kiểu:",
            "gọi skill `ui-preview` trước, chỉ viết code Unity sau khi người dùng chọn phương án.",
            "Các skill này **ghi đè** `unity-coding`, `unity-ui-panel` và `unity-core:*` ở những điểm trùng:",
            "Các skill này **ghi đè** `unity-core:*` và `unity-ui:*` ở những điểm trùng:",
            "- Hàm khởi tạo là `StartClass()`, không phải `Initialize()`. Chuỗi khởi tạo bắt đầu từ",
            "`GameController.Start()`.",
            "- `SetInfo(...)` là hàm set chính của object spawn lúc runtime, được phép dùng.",
            "- Phần nào các skill global nói mà skill project không nhắc tới thì vẫn áp dụng skill global.",
        };

        // Đưa bảng skill mới vào CLAUDE.md đã có, mục đã sửa tay thì giữ nguyên và báo; trả về số file đã đổi
        static int UpdateSkillTable(string claudeMd, string template, Action<string> backup)
        {
            const RegexOptions options = RegexOptions.Multiline | RegexOptions.Singleline;
            var raw = File.ReadAllText(claudeMd);
            var current = raw.Replace("\r\n", "\n");
            var latest = Regex.Match(File.ReadAllText(template).Replace("\r\n", "\n"), SkillSection, options).Value.TrimEnd();
            if (latest == "" || current.Contains(LayoutFile)) return 0;

            var section = Regex.Match(current, SkillSection, options);
            string text;
            if (current.Contains(OldRow))
                text = current.Replace(OldRow, string.Join("\n", latest.Split('\n').Where(l => l.StartsWith("|") && l.Contains("`prefab-naming`"))));
            else if (section.Success && section.Value.Split('\n').Select(l => l.Trim()).All(l => l == "" || OldLines.Contains(l)))
                text = current.Remove(section.Index, section.Length).Insert(section.Index, latest + (section.Index + section.Length == current.Length ? "\n" : "\n\n"));
            else if (!section.Success && !Regex.IsMatch(current, @"^(\|.*|- )`prefab-naming`", RegexOptions.Multiline))
                text = current.TrimEnd() + "\n\n" + latest + "\n";
            else
            {
                Debug.LogWarning($"[SkillAgent] Bảng skill trong CLAUDE.md đã sửa tay nên giữ nguyên. Chép thêm dòng layout UI từ {template} nếu cần.");
                return 0;
            }

            backup(claudeMd);
            File.WriteAllText(claudeMd, raw.Contains("\r\n") ? text.Replace("\n", "\r\n") : text);
            return 1;
        }

        // dòng VFX của bảng skill trước 1.42.0, thay bằng 2 dòng có 3d-preview
        const string OldVfxRow = "| Particle, VFX | `matrix-vfx` + `vtc-vfx`. Dựng nháp, user duyệt preview rồi mới tạo thật |";

        // Thêm skill 3d-preview vào bảng skill và danh sách skill của package trong CLAUDE.md đã có; trả về số file đã đổi
        static int AddPreview3D(string claudeMd, string template, Action<string> backup)
        {
            var raw = File.ReadAllText(claudeMd);
            var current = raw.Replace("\r\n", "\n");
            var rows = File.ReadAllText(template).Replace("\r\n", "\n").Split('\n').Where(l => l.StartsWith("|") && l.Contains("`3d-preview`"));
            var text = current.Replace(OldVfxRow, string.Join("\n", rows)).Replace("`vtc-vfx`,\n  `agent`)", "`vtc-vfx`,\n  `3d-preview`, `agent`)");
            if (!text.Contains("`3d-preview`")) Debug.LogWarning($"[SkillAgent] Bảng skill trong CLAUDE.md đã sửa tay nên giữ nguyên. Chép thêm dòng 3d-preview từ {template} nếu cần.");
            if (text == current) return 0;

            backup(claudeMd);
            File.WriteAllText(claudeMd, raw.Contains("\r\n") ? text.Replace("\n", "\r\n") : text);
            return 1;
        }

        const string ManagerSection = @"^## Manager và subagent[^\n]*\n.*?(?=^##? |\z)";

        // câu chỉ có trong luật cũ: "tự cử agent cho mọi việc" (1.35.0, 1.36.0), lệnh agent-1, 2, 3 (1.37.0), lệnh agent-<số> (1.38.0, 1.39.0)
        static readonly string[] OldManagerRules = { "áp dụng cho mọi việc được giao, user không cần nhắc lại", "| `/agent-2`, `/agent-3` |", "| `<việc> /agent-<số>` |" };

        // SHA256 của mục manager bản 1.35.0 + 1.36.0, 1.37.0 và 1.38.0 + 1.39.0 (xuống dòng LF, bỏ khoảng trắng cuối): trùng là chưa ai sửa tay
        static readonly string[] OldManagerHashes =
        {
            "28d911f5d45555424fd455c74d531dbaabc60908fe45dbfeef8f1b36c9593989",
            "088e3cac9fc32aa66ca264e1c9d5b012bd31baad8cc11a73cf410e0e7d1c73f6",
            "91f9240b7623947c98655b72228fa7cf1d120566173e4dc7fa0e2bf8a5242102",
        };

        // danh sách skill agent trong mục Viết skill mới: các bản cũ và bản mới
        static readonly string[] OldSkillLists = { "`agent`, `agent-1`, `agent-2`, `agent-3`)", "`agent`, `agent-n`)" };
        const string NewSkillList = "`agent`)";

        // Thay luật manager cũ bằng luật gọi agent theo lệnh, mục đã sửa tay thì giữ nguyên và báo; trả về số file đã đổi
        static int UpdateManagerSection(string claudeMd, string template, Action<string> backup)
        {
            const RegexOptions options = RegexOptions.Multiline | RegexOptions.Singleline;
            var raw = File.ReadAllText(claudeMd);
            var current = raw.Replace("\r\n", "\n");
            var section = Regex.Match(current, ManagerSection, options);
            var old = section.Value.TrimEnd();
            if (!OldManagerRules.Any(old.Contains)) return 0;

            var latest = Regex.Match(File.ReadAllText(template).Replace("\r\n", "\n"), ManagerSection, options).Value.TrimEnd();
            if (latest == "") return 0;
            if (!OldManagerHashes.Contains(Sha256(old)))
            {
                Debug.LogWarning($"[SkillAgent] Mục Manager và subagent trong CLAUDE.md đã sửa tay nên giữ nguyên. Chép luật mới từ {template} nếu cần.");
                return 0;
            }

            backup(claudeMd);
            var text = current.Remove(section.Index, old.Length).Insert(section.Index, latest);
            foreach (var list in OldSkillLists) text = text.Replace(list, NewSkillList);
            File.WriteAllText(claudeMd, raw.Contains("\r\n") ? text.Replace("\n", "\r\n") : text);
            return 1;
        }

        // Mã SHA256 dạng hex chữ thường của chuỗi UTF-8
        static string Sha256(string text)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
        }

        // các mục của template tự chèn vào CLAUDE.md đã có
        static readonly string[] SharedSections = { "## Manager và subagent", "## Viết skill mới", "## Cách trả lời" };

        // Chèn mục heading từ template vào cuối CLAUDE.md đã có nếu project chưa có mục đó
        static bool AppendSection(string claudeMd, string template, string heading)
        {
            var current = File.ReadAllText(claudeMd);
            if (current.Contains(heading)) return false;
            var source = File.ReadAllText(template);
            var start = source.IndexOf(heading);
            if (start < 0) return false;
            var end = source.IndexOf("\n## ", start + heading.Length);
            var section = (end < 0 ? source.Substring(start) : source.Substring(start, end - start)).TrimEnd();
            File.WriteAllText(claudeMd, current.TrimEnd() + "\n\n" + section + "\n");
            return true;
        }
    }
}
