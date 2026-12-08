using System.IO;
using UnityEditor;
using UnityEngine;

namespace SkillAgent
{
    [InitializeOnLoad]
    public static class SkillAgentInstaller
    {
        // guid of the VTC_Orther/SkillAgent folder: works whether the pack is a git package or sits under Assets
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
            // git package nằm trong Library/PackageCache: GetFullPath đổi đường dẫn ảo Packages/... ra thư mục thật
            var sourceFull = Path.GetFullPath(sourceRoot);
            var skillsSrc = Path.Combine(sourceFull, "skills");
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
            var template = Path.Combine(sourceFull, "CLAUDE.template.md");
            if (!File.Exists(claudeMd) && File.Exists(template))
            {
                File.Copy(template, claudeMd);
                copied++;
            }

            if (copied > 0) Debug.Log($"[SkillAgent] Installed {copied} file(s) into {projectRoot}");
        }
    }
}
