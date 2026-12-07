using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Vtcong.Orther.Editor
{
    [InitializeOnLoad]
    internal class KeystoreCreator : EditorWindow
    {
        private const string DefaultPassword = "123456";
        private const int ValidityDays = 365 * 50;

        private string keystoreName;
        private string alias;
        private string password = DefaultPassword;

        private static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        private static string PassKey => "vtcong.keystore.pass." + Application.dataPath;

        // unity không lưu mật khẩu keystore, mỗi lần mở editor phải điền lại
        static KeystoreCreator()
        {
            if (!PlayerSettings.Android.useCustomKeystore) return;
            var pass = EditorPrefs.GetString(PassKey, DefaultPassword);
            if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass)) PlayerSettings.Android.keystorePass = pass;
            if (string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass)) PlayerSettings.Android.keyaliasPass = pass;
        }

        [MenuItem("VTC/Create KeyStore", priority = 50)]
        private static void Open()
        {
            var window = GetWindow<KeystoreCreator>(true, "Create KeyStore");
            var name = GameName();
            window.keystoreName = name;
            window.alias = name;
            window.minSize = window.maxSize = new Vector2(380, 190);
        }

        [MenuItem("VTC/Create KeyStore", true)]
        private static bool OpenValidate()
        {
            Menu.SetChecked("VTC/Create KeyStore", CurrentKeystore() != null);
            return true;
        }

        private void OnGUI()
        {
            var current = CurrentKeystore();
            if (current != null)
                EditorGUILayout.HelpBox($"Project đã có KeyStore: {Path.GetFileName(current)} (alias {PlayerSettings.Android.keyaliasName}).", MessageType.Info);

            keystoreName = EditorGUILayout.TextField("KeyStore", keystoreName);
            alias = EditorGUILayout.TextField("Alias", alias);
            password = EditorGUILayout.TextField("Password", password);
            EditorGUILayout.HelpBox($"Tạo {keystoreName}.keystore ở thư mục gốc project và gán vào Publishing Settings.", MessageType.None);

            bool valid = !string.IsNullOrWhiteSpace(keystoreName) && !string.IsNullOrWhiteSpace(alias) && password != null && password.Length >= 6;
            if (password != null && password.Length < 6) EditorGUILayout.HelpBox("Password cần ít nhất 6 ký tự.", MessageType.Warning);
            using (new EditorGUI.DisabledScope(!valid))
            {
                if (GUILayout.Button("Create")) Create();
            }
        }

        private void Create()
        {
            var path = Path.Combine(ProjectRoot, keystoreName.Trim() + ".keystore");
            var existing = File.Exists(path) ? path : CurrentKeystore();
            if (existing != null)
            {
                int choice = EditorUtility.DisplayDialogComplex("Create KeyStore",
                    $"Project đã có {Path.GetFileName(existing)}.\n\n" +
                    $"Ghi đè: tạo lại {Path.GetFileName(existing)}, file cũ được đổi tên thành .bak.\n" +
                    "Tạo mới: tạo file khác tên, file cũ giữ nguyên.\n\n" +
                    "Game đã lên Google Play phải dùng đúng KeyStore cũ, đổi KeyStore là không cập nhật được app.",
                    "Ghi đè", "Thoát", "Tạo mới");
                if (choice == 1) return;
                if (choice == 0)
                {
                    path = existing;
                    var backup = $"{path}.bak-{DateTime.Now:yyyyMMddHHmmss}";
                    File.Move(path, backup);
                    if (!RunKeytool(path))
                    {
                        File.Move(backup, path);
                        return;
                    }
                    Debug.Log($"[VTC] KeyStore cũ được giữ ở {backup}");
                }
                else
                {
                    path = FreePath(path);
                    if (!RunKeytool(path)) return;
                }
            }
            else if (!RunKeytool(path)) return;

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = path;
            PlayerSettings.Android.keystorePass = password;
            PlayerSettings.Android.keyaliasName = alias.Trim();
            PlayerSettings.Android.keyaliasPass = password;
            EditorPrefs.SetString(PassKey, password);
            AssetDatabase.SaveAssets();
            Debug.Log($"[VTC] KeyStore: {path}, alias {alias.Trim()}. Đã gán vào Player Settings > Android > Publishing Settings.");
            Close();
        }

        // keystore project đang dùng, null nếu chưa bật Custom Keystore hoặc file không còn
        private static string CurrentKeystore()
        {
            if (!PlayerSettings.Android.useCustomKeystore) return null;
            var name = PlayerSettings.Android.keystoreName;
            if (string.IsNullOrEmpty(name)) return null;
            const string inProject = "{inproject}:";
            if (name.StartsWith(inProject, StringComparison.Ordinal)) name = name.Substring(inProject.Length).Trim();
            var path = Path.IsPathRooted(name) ? name : Path.Combine(ProjectRoot, name);
            return File.Exists(path) ? Path.GetFullPath(path) : null;
        }

        // PullASword.keystore -> PullASword_2.keystore, PullASword_3.keystore...
        private static string FreePath(string path)
        {
            if (!File.Exists(path)) return path;
            var dir = Path.GetDirectoryName(path);
            var name = Path.GetFileNameWithoutExtension(path);
            for (int i = 2; ; i++)
            {
                var candidate = Path.Combine(dir, $"{name}_{i}.keystore");
                if (!File.Exists(candidate)) return candidate;
            }
        }

        private bool RunKeytool(string path)
        {
            var keytool = Path.Combine(JdkPath(), "bin", Application.platform == RuntimePlatform.WindowsEditor ? "keytool.exe" : "keytool");
            if (!File.Exists(keytool))
            {
                Debug.LogError($"[VTC] Không tìm thấy keytool: {keytool}. Cài Android Build Support kèm OpenJDK trong Unity Hub.");
                return false;
            }

            var info = new ProcessStartInfo(keytool,
                $"-genkeypair -keystore \"{path}\" -alias \"{alias.Trim()}\" -keyalg RSA -keysize 2048 -validity {ValidityDays} " +
                $"-storepass \"{password}\" -keypass \"{password}\" -dname \"CN={alias.Trim()}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var process = Process.Start(info);
            var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode == 0 && File.Exists(path)) return true;

            Debug.LogError($"[VTC] keytool lỗi (exit {process.ExitCode}):\n{output}");
            return false;
        }

        private static string JdkPath()
        {
            var settings = Type.GetType("UnityEditor.Android.AndroidExternalToolsSettings, UnityEditor.Android.Extensions");
            var path = settings?.GetProperty("jdkRootPath")?.GetValue(null) as string;
            return string.IsNullOrEmpty(path)
                ? Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer", "OpenJDK")
                : path;
        }

        // "Pull a Sword!" -> "PullASword"
        private static string GameName()
        {
            var words = PlayerSettings.productName.Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
            var name = new StringBuilder();
            foreach (var word in words)
            {
                var clean = new string(word.Where(c => c < 128 && char.IsLetterOrDigit(c)).ToArray());
                if (clean.Length > 0) name.Append(char.ToUpperInvariant(clean[0])).Append(clean.Substring(1));
            }
            return name.Length > 0 ? name.ToString() : "Game";
        }
    }
}
