using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Vtcong.Orther.Editor
{
    internal static class ScultaMenu
    {
        private const string Root = "VTC/Sculta/";
        private const string Gltfast = "com.unity.cloud.gltfast";
        private const string NpmPackage = "sculta-3d";
        private const string Sample = "part = box(1, 1, 1)\n  | bevel(\"all\", 0.08)\n  | mat(\"plastic\", color=(0.95, 0.55, 0.2), roughness=0.6)\n";

        private static AddRequest _gltfRequest;
        private static readonly List<(Process process, string script, string output, System.Threading.Tasks.Task<string> log)> Running = new();

        // Đăng ký Sculta MCP vào .mcp.json của project và cài glTFast để Unity import được .glb
        [MenuItem(Root + "Setup (MCP + glTFast)", priority = 80)]
        private static void Setup()
        {
            if (!HasNode())
            {
                Debug.LogError("[Sculta] Chưa có Node.js. Cài Node 18+ từ nodejs.org rồi chạy lại.");
                return;
            }
            AddMcpServer();
            if (_gltfRequest == null && !IsInstalled(Gltfast))
            {
                _gltfRequest = Client.Add(Gltfast);
                EditorApplication.update += PollGltf;
                Debug.Log("[Sculta] Đang cài glTFast ...");
            }
        }

        // Tạo file .sculta mẫu trong folder đang chọn ở Project
        [MenuItem(Root + "New Script", priority = 81)]
        private static void NewScript()
        {
            var folder = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (string.IsNullOrEmpty(folder)) folder = "Assets";
            else if (!AssetDatabase.IsValidFolder(folder)) folder = Path.GetDirectoryName(folder).Replace('\\', '/');
            var path = AssetDatabase.GenerateUniqueAssetPath(folder + "/NewPart.sculta");
            File.WriteAllText(path, Sample);
            AssetDatabase.ImportAsset(path);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<Object>(path);
        }

        // Dựng các file .sculta đang chọn thành .glb cùng tên, cùng folder
        [MenuItem(Root + "Build Selected .sculta", priority = 82)]
        private static void BuildSelected()
        {
            foreach (var script in SelectedScripts())
            {
                var output = Path.ChangeExtension(script, ".glb");
                var process = StartNpx($"-y {NpmPackage} eval --strict --out \"{Path.GetFullPath(output)}\" \"{Path.GetFullPath(script)}\"");
                if (process == null) return;
                var err = process.StandardError.ReadToEndAsync();
                var log = process.StandardOutput.ReadToEndAsync().ContinueWith(o => o.Result + err.Result);
                Running.Add((process, script, output, log));
                Debug.Log($"[Sculta] Đang dựng {script} ...");
            }
            if (Running.Count > 0)
            {
                EditorApplication.update -= PollBuild;
                EditorApplication.update += PollBuild;
            }
        }

        [MenuItem(Root + "Build Selected .sculta", true)]
        private static bool BuildSelectedValidate() => Running.Count == 0 && SelectedScripts().Any();

        private static IEnumerable<string> SelectedScripts() =>
            Selection.assetGUIDs.Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".sculta"));

        // Chờ các lần dựng xong rồi import .glb và báo lỗi của Sculta nếu có
        private static void PollBuild()
        {
            for (int i = Running.Count - 1; i >= 0; i--)
            {
                var (process, script, output, task) = Running[i];
                if (!process.HasExited || !task.IsCompleted) continue;
                Running.RemoveAt(i);
                var log = task.Result.Trim();
                if (process.ExitCode == 0 && File.Exists(output))
                {
                    AssetDatabase.ImportAsset(output);
                    Debug.Log($"[Sculta] Đã dựng {output}\n{log}");
                }
                else Debug.LogError($"[Sculta] Dựng {script} lỗi (exit {process.ExitCode}):\n{log}");
                process.Dispose();
            }
            if (Running.Count == 0) EditorApplication.update -= PollBuild;
        }

        // Thêm mục "sculta" vào mcpServers của .mcp.json, giữ nguyên các server khác
        private static void AddMcpServer()
        {
            var path = Path.Combine(Path.GetDirectoryName(Application.dataPath), ".mcp.json");
            var entry = Application.platform == RuntimePlatform.WindowsEditor
                ? "\"sculta\": { \"command\": \"cmd\", \"args\": [\"/c\", \"npx\", \"-y\", \"-p\", \"" + NpmPackage + "\", \"sculta-mcp\"] }"
                : "\"sculta\": { \"command\": \"npx\", \"args\": [\"-y\", \"-p\", \"" + NpmPackage + "\", \"sculta-mcp\"] }";

            if (!File.Exists(path))
            {
                File.WriteAllText(path, "{\n  \"mcpServers\": {\n    " + entry + "\n  }\n}\n");
                Debug.Log("[Sculta] Đã tạo .mcp.json với server sculta. Mở lại session Claude Code để nạp.");
                return;
            }
            var json = File.ReadAllText(path);
            if (json.Contains("\"sculta\""))
            {
                Debug.Log("[Sculta] .mcp.json đã có server sculta.");
                return;
            }
            var key = json.IndexOf("\"mcpServers\"");
            var brace = key < 0 ? -1 : json.IndexOf('{', key);
            if (brace < 0)
            {
                Debug.LogError("[Sculta] .mcp.json không có \"mcpServers\", thêm tay: " + entry);
                return;
            }
            var hasOthers = json.IndexOf('"', brace) < json.IndexOf('}', brace);
            File.WriteAllText(path, json.Insert(brace + 1, "\n    " + entry + (hasOthers ? "," : "")));
            Debug.Log("[Sculta] Đã thêm server sculta vào .mcp.json. Mở lại session Claude Code để nạp.");
        }

        private static void PollGltf()
        {
            if (_gltfRequest == null || !_gltfRequest.IsCompleted) return;
            EditorApplication.update -= PollGltf;
            if (_gltfRequest.Status == StatusCode.Success) Debug.Log($"[Sculta] Đã cài {_gltfRequest.Result.displayName} {_gltfRequest.Result.version}.");
            else Debug.LogError($"[Sculta] Không cài được glTFast: {_gltfRequest.Error?.message}");
            _gltfRequest = null;
        }

        private static bool IsInstalled(string name) =>
            UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Any(p => p.name == name);

        private static bool HasNode()
        {
            var process = Start("node", "-v");
            if (process == null) return false;
            process.WaitForExit(5000);
            return process.HasExited && process.ExitCode == 0;
        }

        private static Process StartNpx(string args)
        {
            var process = Application.platform == RuntimePlatform.WindowsEditor ? Start("cmd", "/c npx " + args) : Start("npx", args);
            if (process == null) Debug.LogError("[Sculta] Không chạy được npx. Cài Node.js rồi mở lại Unity.");
            return process;
        }

        private static Process Start(string file, string args)
        {
            try
            {
                return Process.Start(new ProcessStartInfo(file, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(Application.dataPath)
                });
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return null;
            }
        }
    }
}
