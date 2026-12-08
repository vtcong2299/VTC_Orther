using System.IO;
using UnityEditor;
using UnityEngine;

namespace SkillAgent
{
    [InitializeOnLoad]
    public static class SkillAgentInstaller
    {
        // guid of the VTC_Orther/SkillAgent folder: the pack may sit at Assets/VTC_Orther or anywhere else
        const string SourceGuid = "3cb851f20ad3d56ee8eeb2bf27ed05c5";

        static SkillAgentInstaller() => EditorApplication.delayCall += () => Install(false);

        [MenuItem("VTC/Skill Agent/Install Skills (overwrite)", priority = 70)]
        static void InstallOverwrite() => Install(true);

        // Copy skill và CLAUDE.md template từ VTC_Orther/SkillAgent ra thư mục gốc project
        static void Install(bool overwrite)
        {
            var sourceRoot = AssetDatabase.GUIDToAssetPath(SourceGuid);
            if (string.IsNullOrEmpty(sourceRoot)) return;
            var projectRoot = Path.GetDirectoryName(Application.dataPath);
            var skillsSrc = Path.Combine(projectRoot, sourceRoot, "skills");
            if (!Directory.Exists(skillsSrc)) return;

            var skillsDst = Path.Combine(projectRoot, ".claude", "skills");
            var copied = 0;
            foreach (var file in Directory.GetFiles(skillsSrc, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta")) continue;
                var dst = Path.Combine(skillsDst, file.Substring(skillsSrc.Length + 1));
                if (File.Exists(dst) && !overwrite) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.Copy(file, dst, true);
                copied++;
            }

            var claudeMd = Path.Combine(projectRoot, "CLAUDE.md");
            var template = Path.Combine(projectRoot, sourceRoot, "CLAUDE.template.md");
            if (!File.Exists(claudeMd) && File.Exists(template))
            {
                File.Copy(template, claudeMd);
                copied++;
            }

            if (copied > 0) Debug.Log($"[SkillAgent] Installed {copied} file(s) into {projectRoot}");
        }
    }
}
