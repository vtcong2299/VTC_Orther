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
        private Vector2 scrollPosition;
        private string search = string.Empty;

        [MenuItem("VTC/Scene Loader &s", priority = 10)]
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

        private void OnGUI()
        {
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

            var buildPaths = BuildScenePaths;
            DrawSection("Build Settings", buildPaths);
            DrawSection("All Scenes", AllScenePaths.Except(buildPaths));

            EditorGUILayout.EndScrollView();
        }

        private void DrawSection(string title, IEnumerable<string> paths)
        {
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            var activePath = EditorSceneManager.GetActiveScene().path;

            foreach (var path in paths)
            {
                if (search.Length > 0 && SceneName(path).IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0) continue;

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
