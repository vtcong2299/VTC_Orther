using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    public static class PixelFxSetup
    {
        public const string Folder = "PixelFX~";
        private const string Repo = "https://github.com/patch-gg/pixelfx.git";
        private const string SpritePackage = "com.unity.2d.sprite";

        public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        public static string RepoPath => Path.Combine(ProjectRoot, Folder);
        public static bool IsInstalled => Directory.Exists(Path.Combine(RepoPath, "src", "fx"));

        // Clone pixelfx vào PixelFX~ ở gốc project, chép skill cho Claude Code, cài com.unity.2d.sprite để cắt sprite
        public static void Install()
        {
            if (IsInstalled) return;
            if (VtcProcess.Run("node", "-v", ProjectRoot, 5000).exit != 0)
            {
                Debug.LogError("[PixelFX] Chưa có Node.js 18+. Cài từ nodejs.org rồi chạy lại.");
                return;
            }
            EditorUtility.DisplayProgressBar("PixelFX", "Đang tải pixelfx từ GitHub ...", 0.3f);
            var (exit, log) = VtcProcess.Run("git", $"clone --depth 1 {Repo} \"{RepoPath}\"", ProjectRoot, 300000);
            EditorUtility.ClearProgressBar();
            if (exit != 0)
            {
                Debug.LogError("[PixelFX] Không clone được pixelfx:\n" + log);
                return;
            }

            CopySkill();
            IgnoreInGit();
            if (!UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Any(p => p.name == SpritePackage)) Client.Add(SpritePackage);
            Debug.Log("[PixelFX] Đã cài vào " + RepoPath + ". Đợi Unity cài xong com.unity.2d.sprite rồi mở VTC > PixelFX. " +
                      "Mở lại session Claude Code để dùng skill pixelfx.");
        }

        // Cập nhật pixelfx lên bản mới nhất trên GitHub
        public static void Update()
        {
            var (exit, log) = VtcProcess.Run("git", "pull --ff-only", RepoPath);
            if (exit == 0)
            {
                CopySkill();
                Debug.Log("[PixelFX] " + log);
            }
            else Debug.LogError("[PixelFX] Không cập nhật được:\n" + log);
        }

        private static void CopySkill()
        {
            var src = Path.Combine(RepoPath, "skills", "pixelfx");
            if (!Directory.Exists(src)) return;
            var dst = Path.Combine(ProjectRoot, ".claude", "skills", "pixelfx");
            foreach (var file in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(dst, file.Substring(src.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(file, target, true);
            }
        }

        private static void IgnoreInGit()
        {
            var path = Path.Combine(ProjectRoot, ".gitignore");
            if (!File.Exists(path)) return;
            var text = File.ReadAllText(path);
            if (text.Contains("/" + Folder)) return;
            File.AppendAllText(path, (text.EndsWith("\n") ? "" : "\n") + "/" + Folder + "/\n");
        }
    }
}
