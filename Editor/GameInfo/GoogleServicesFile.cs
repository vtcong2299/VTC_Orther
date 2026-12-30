using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // một file cấu hình Firebase: google-services.json (Android) hoặc GoogleService-Info.plist (iOS)
    internal class GoogleServicesFile
    {
        public const string AndroidName = "google-services.json";
        public const string IosName = "GoogleService-Info.plist";

        public string path;
        public string fileName;
        public string projectId;
        public string[] packageIds;

        [Serializable] private class Root { public ProjectInfo project_info; public Client[] client; }
        [Serializable] private class ProjectInfo { public string project_id; }
        [Serializable] private class Client { public ClientInfo client_info; }
        [Serializable] private class ClientInfo { public AndroidInfo android_client_info; }
        [Serializable] private class AndroidInfo { public string package_name; }

        // đọc file, nhận loại theo nội dung, sai loại thì trả về null
        public static GoogleServicesFile Read(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            var extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension == ".json") return ReadJson(path);
            if (extension == ".plist") return ReadPlist(path);
            return null;
        }

        // đọc google-services.json
        private static GoogleServicesFile ReadJson(string path)
        {
            Root root;
            try
            {
                root = JsonUtility.FromJson<Root>(File.ReadAllText(path));
            }
            catch (ArgumentException)
            {
                return null;
            }
            if (string.IsNullOrEmpty(root?.project_info?.project_id) || root.client == null) return null;

            return new GoogleServicesFile
            {
                path = path,
                fileName = AndroidName,
                projectId = root.project_info.project_id,
                packageIds = root.client.Select(c => c.client_info?.android_client_info?.package_name)
                    .Where(id => !string.IsNullOrEmpty(id)).Distinct().ToArray()
            };
        }

        // đọc GoogleService-Info.plist
        private static GoogleServicesFile ReadPlist(string path)
        {
            var text = File.ReadAllText(path);
            var projectId = PlistValue(text, "PROJECT_ID");
            var bundleId = PlistValue(text, "BUNDLE_ID");
            if (projectId == null || bundleId == null) return null;
            return new GoogleServicesFile { path = path, fileName = IosName, projectId = projectId, packageIds = new[] { bundleId } };
        }

        // lấy giá trị chuỗi của một key trong plist
        private static string PlistValue(string text, string key)
        {
            var match = Regex.Match(text, $@"<key>{key}</key>\s*<string>([^<]+)</string>");
            return match.Success ? match.Groups[1].Value.Trim() : null;
        }

        // tìm mọi file cùng tên trong Assets, file nằm ngoài cùng đứng đầu
        public static string[] FindInProject(string fileName) =>
            AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(fileName), new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileName(p) == fileName)
                .Distinct().OrderBy(p => p.Count(c => c == '/')).ThenBy(p => p).ToArray();

        // ghi đè nội dung lên file đích, giữ .meta nên GUID không đổi, trả về đường dẫn bản sao lưu
        public string CopyTo(string target)
        {
            string backup = null;
            if (File.Exists(target))
            {
                backup = $"Library/VtcGoogleServicesBackup/{DateTime.Now:yyyyMMddHHmmssfff}-{fileName}";
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                File.Copy(target, backup);
            }
            File.WriteAllBytes(target, File.ReadAllBytes(path));
            AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceUpdate);
            return backup;
        }
    }
}
