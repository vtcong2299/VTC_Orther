using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // Kho ảnh ref VFX dùng chung cho mọi project trên máy, skill vtc-vfx tra ở đây
    internal static class VfxRefImages
    {
        private const string Tag = "[VFX Ref] ";
        private const string Menu = "VTC/VFX Ref Images (tải / cập nhật)";
        private const string Repo = "https://github.com/vtcong2299/VTC_Ref_VFXImage.git";
        private const int TimeoutMs = 900000;

        private static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".vtc");
        private static readonly string RepoPath = Path.Combine(Root, "VTC_Ref_VFXImage");
        private static bool _running;

        // tải kho về máy lần đầu, đã có thì cập nhật
        [MenuItem(Menu, priority = 48)]
        private static async void Sync()
        {
            _running = true;
            Debug.Log($"{Tag}Đang đồng bộ kho ảnh vào {RepoPath} (lần đầu khoảng 35 MB) ...");
            try
            {
                var (exit, log) = await Task.Run(Run);
                if (exit == 0) Debug.Log($"{Tag}Xong. Mọi project trên máy dùng chung kho ở {RepoPath}\n{log}");
                else Debug.LogError($"{Tag}Không đồng bộ được:\n{log}");
            }
            catch (Exception e)
            {
                Debug.LogError(Tag + "Không đồng bộ được: " + e.Message);
            }
            finally
            {
                _running = false;
            }
        }

        // khoá menu khi đang tải
        [MenuItem(Menu, true)]
        private static bool SyncValidate() => !_running;

        // clone vào thư mục tạm rồi mới đổi tên, tải dở không để lại kho hỏng
        private static (int exit, string log) Run()
        {
            if (Directory.Exists(RepoPath)) return VtcProcess.Run("git", "pull --ff-only", RepoPath, TimeoutMs);

            Directory.CreateDirectory(Root);
            var temp = RepoPath + ".tmp";
            DeleteFolder(temp);
            var result = VtcProcess.Run("git", $"clone --depth 1 -c core.longpaths=true {Repo} \"{temp}\"", Root, TimeoutMs);
            if (result.exit == 0) Directory.Move(temp, RepoPath);
            return result;
        }

        // xoá thư mục clone dở, bỏ cờ read-only git đặt trên Windows
        private static void DeleteFolder(string path)
        {
            if (!Directory.Exists(path)) return;
            foreach (var file in Directory.GetFiles(path, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(path, true);
        }
    }
}
