using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Vtcong.Orther.Editor
{
    // Chép Core, UI, Joystick, ScrollView, Touch từ Samples~ của package sang Assets/VTC_Orther để từng project sửa được, giữ nguyên GUID
    [InitializeOnLoad]
    internal static class EditableParts
    {
        private const string PackageName = "com.vtcong.orther";
        private const string TargetRoot = "Assets/VTC_Orther";
        private const string MenuRoot = "VTC/Orther Parts/";
        // SkillAgentInstaller ghi version đã cài vào file này
        private const string StampPath = "Library/VtcSkillAgent.version";
        // từ bản này Core, UI, Joystick nằm trong Samples~
        private static readonly Version SplitVersion = new Version(1, 27, 0);
        // chỉ các phần từng nằm trong package mới tự chép khi update; ScrollView, Touch chưa từng nên không thêm vào đây
        private static readonly string[] SplitParts = { "Core", "UI", "Joystick" };

        // nghe lúc update package, và bắt cả project nhảy thẳng từ bản cũ lên bản tách
        static EditableParts()
        {
            Events.registeredPackages += OnRegistered;
            // đọc ngay: SkillAgentInstaller sẽ ghi version mới đè lên trong delayCall
            if (File.Exists(StampPath) && IsBeforeSplit(File.ReadAllText(StampPath))) EditorApplication.delayCall += ImportAll;
        }

        // code của bản cũ còn chạy ở đây, kể cả khi game đang lỗi biên dịch vì thiếu các phần này
        private static void OnRegistered(PackageRegistrationEventArgs args)
        {
            var old = args.changedFrom.FirstOrDefault(p => p.name == PackageName);
            if (old != null && IsBeforeSplit(old.version)) ImportAll();
        }

        // version cũ hơn bản tách
        private static bool IsBeforeSplit(string version) => Version.TryParse(version.Trim().Split('-')[0], out var v) && v < SplitVersion;

        // chép Core vào Assets để sửa được
        [MenuItem(MenuRoot + "Import Core", priority = 25)]
        private static void ImportCore() => ImportFromMenu("Core");

        // chép UI vào Assets để sửa được
        [MenuItem(MenuRoot + "Import UI", priority = 26)]
        private static void ImportUI() => ImportFromMenu("UI");

        // chép Joystick vào Assets để sửa được
        [MenuItem(MenuRoot + "Import Joystick", priority = 27)]
        private static void ImportJoystick() => ImportFromMenu("Joystick");

        // chép ScrollView vào Assets để sửa được, chỉ theo lệnh người dùng
        [MenuItem(MenuRoot + "Import ScrollView", priority = 28)]
        private static void ImportScrollView() => ImportFromMenu("ScrollView");

        // chép Touch vào Assets để sửa được, chỉ theo lệnh người dùng
        [MenuItem(MenuRoot + "Import Touch", priority = 29)]
        private static void ImportTouch() => ImportFromMenu("Touch");

        // khoá menu khi project đã có phần đó
        [MenuItem(MenuRoot + "Import Core", true)]
        private static bool CanImportCore() => CanImport("Core");

        // khoá menu khi project đã có phần đó
        [MenuItem(MenuRoot + "Import UI", true)]
        private static bool CanImportUI() => CanImport("UI");

        // khoá menu khi project đã có phần đó
        [MenuItem(MenuRoot + "Import Joystick", true)]
        private static bool CanImportJoystick() => CanImport("Joystick");

        // khoá menu khi project đã có phần đó
        [MenuItem(MenuRoot + "Import ScrollView", true)]
        private static bool CanImportScrollView() => CanImport("ScrollView");

        // khoá menu khi project đã có phần đó
        [MenuItem(MenuRoot + "Import Touch", true)]
        private static bool CanImportTouch() => CanImport("Touch");

        // chép một phần theo lệnh của người dùng
        private static void ImportFromMenu(string part)
        {
            if (!Import(part)) return;
            AssetDatabase.Refresh();
            Debug.Log($"[VTC] VTC Orther: đã chép {part} vào {TargetRoot}/{part}, sửa thoải mái ở đó.");
        }

        // còn nguồn trong Samples~ và project chưa có
        private static bool CanImport(string part)
        {
            var source = SourceOf(part);
            return !EditorApplication.isPlayingOrWillChangePlaymode && source != null && Directory.Exists(source) && !IsImported(part, source);
        }

        // chép các phần đã tách còn thiếu; package chưa tách thì không làm gì
        private static void ImportAll()
        {
            var imported = SplitParts.Where(Import).ToArray();
            if (imported.Length == 0) return;
            AssetDatabase.Refresh();
            Debug.LogWarning($"[VTC] VTC Orther: đã chuyển {string.Join(", ", imported)} sang {TargetRoot}, reference giữ nguyên. Hãy commit thư mục này vào git của game.");
        }

        // chép một phần kèm .meta, bỏ qua nếu project đã có
        private static bool Import(string part)
        {
            var source = SourceOf(part);
            if (source == null || !Directory.Exists(source) || IsImported(part, source)) return false;
            var target = $"{TargetRoot}/{part}";
            // chép ra Temp rồi mới chuyển vào Assets, lỗi giữa chừng không để lại thư mục thiếu file
            var temp = $"Temp/VtcOrther_{part}_{Guid.NewGuid():N}";
            try
            {
                foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories)) CopyFile(file, temp + file.Substring(source.Length));
                Directory.CreateDirectory(TargetRoot);
                if (File.Exists(source + ".meta")) CopyFile(source + ".meta", target + ".meta");
                if (Directory.Exists(target)) Directory.Delete(target);
                Directory.Move(temp, target);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[VTC] VTC Orther: không chép được {part} sang {target}. Vào Package Manager > VTC Orther > Samples bấm Import.\n{e}");
                return false;
            }
        }

        // chép một file, bỏ cờ chỉ đọc của PackageCache
        private static void CopyFile(string from, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.Copy(from, to, true);
            File.SetAttributes(to, FileAttributes.Normal);
        }

        // thư mục nguồn trong Samples~ của bản đang cài
        private static string SourceOf(string part)
        {
            var package = PackageInfo.GetAllRegisteredPackages().FirstOrDefault(p => p.name == PackageName);
            return package == null ? null : Path.Combine(package.resolvedPath, "Samples~", part);
        }

        // đã có ở Assets/VTC_Orther, hoặc đã import bằng Package Manager vào chỗ khác trong Assets
        private static bool IsImported(string part, string source)
        {
            var target = $"{TargetRoot}/{part}";
            if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any()) return true;
            return Directory.GetFiles(source, "*.asmdef.meta", SearchOption.AllDirectories).Any(meta =>
            {
                var guid = File.ReadLines(meta).First(l => l.StartsWith("guid:")).Substring(5).Trim();
                var path = AssetDatabase.GUIDToAssetPath(guid);
                return path.StartsWith("Assets/") && File.Exists(path);
            });
        }
    }
}
