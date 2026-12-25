using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SceneSwitcher
{
    public class SceneSwitcherWindow : EditorWindow
    {
        private static readonly string CollapsedKey = "SceneSwitcher.Collapsed." + Application.dataPath.GetHashCode() + ".";

        private Vector2 scrollPosition;
        private string search = string.Empty;

        [MenuItem("VTC/Scene Loader &s", priority = 2)]
        public static void Open()
        {
            var window = GetWindow<SceneSwitcherWindow>("Scene Loader");
            window.minSize = new Vector2(300, 400);
        }

        public static void OpenScene(string path, OpenSceneMode mode = OpenSceneMode.Single)
        {
            if (EditorApplication.isPlaying) return;
            if (mode == OpenSceneMode.Single && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(path, mode);
        }

        public static List<string> BuildScenePaths =>
            EditorBuildSettings.scenes
                .Select(scene => scene.path)
                .Where(path => AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                .Distinct()
                .ToList();

        public static List<string> AllScenePaths =>
            AssetDatabase.FindAssets("t:Scene", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(Path.GetFileNameWithoutExtension)
                .ToList();

        public static string SceneName(string path) => Path.GetFileNameWithoutExtension(path);

        // lấy đường dẫn folder chứa scene, bỏ phần Assets/ ở đầu
        public static string FolderName(string path)
        {
            var folder = Path.GetDirectoryName(path).Replace('\\', '/');
            return folder.StartsWith("Assets/") ? folder.Substring("Assets/".Length) : folder;
        }

        // gom scene theo folder, xếp folder theo tên
        public static IEnumerable<IGrouping<string, string>> GroupByFolder(IEnumerable<string> paths) =>
            paths.GroupBy(FolderName).OrderBy(group => group.Key, System.StringComparer.OrdinalIgnoreCase);

        private void OnGUI()
        {
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

            var buildPaths = BuildScenePaths;
            DrawSection("Build Settings", buildPaths);
            DrawFolders("All Scenes", AllScenePaths.Except(buildPaths));

            EditorGUILayout.EndScrollView();
        }

        private void DrawSection(string title, IEnumerable<string> paths)
        {
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            DrawScenes(paths.Where(MatchSearch));
        }

        // vẽ scene chia theo folder, mỗi folder thu gọn được
        private void DrawFolders(string title, IEnumerable<string> paths)
        {
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);

            foreach (var group in GroupByFolder(paths.Where(MatchSearch)))
            {
                if (!DrawFolderHeader(group.Key, group.Count())) continue;

                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(14);
                EditorGUILayout.BeginVertical();
                DrawScenes(group);
                EditorGUILayout.EndVertical();
                EditorGUILayout.EndHorizontal();
            }
        }

        // vẽ tên folder, trả về true nếu đang mở
        private bool DrawFolderHeader(string folder, int count)
        {
            var label = new GUIContent($"{folder} ({count})", $"Assets/{folder}");

            // đang tìm kiếm thì luôn mở, không đổi trạng thái đã lưu
            if (search.Length > 0)
            {
                EditorGUILayout.Foldout(true, label, true);
                return true;
            }

            var key = CollapsedKey + folder;
            var wasOpen = !EditorPrefs.HasKey(key);
            var isOpen = EditorGUILayout.Foldout(wasOpen, label, true);
            if (isOpen == wasOpen) return isOpen;

            if (isOpen) EditorPrefs.DeleteKey(key);
            else EditorPrefs.SetBool(key, true);
            return isOpen;
        }

        // kiểm tra tên scene có khớp ô tìm kiếm
        private bool MatchSearch(string path) =>
            search.Length == 0 || SceneName(path).IndexOf(search, System.StringComparison.OrdinalIgnoreCase) >= 0;

        // vẽ nút mở và nút additive cho từng scene
        private void DrawScenes(IEnumerable<string> paths)
        {
            var activePath = EditorSceneManager.GetActiveScene().path;

            foreach (var path in paths)
            {
                EditorGUILayout.BeginHorizontal();
                GUI.enabled = path != activePath;
                if (GUILayout.Button(new GUIContent(SceneName(path), path), EditorStyles.miniButtonLeft))
                    OpenScene(path);
                if (GUILayout.Button(new GUIContent("+", "Add Additive"), EditorStyles.miniButtonRight, GUILayout.Width(24)))
                    OpenScene(path, OpenSceneMode.Additive);
                GUI.enabled = true;
                EditorGUILayout.EndHorizontal();
            }
        }
    }
}
