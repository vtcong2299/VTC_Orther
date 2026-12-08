using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SceneSwitcher
{
    [InitializeOnLoad]
    public static class SceneSwitcherRecent
    {
        private const int MaxCount = 8;
        private static readonly string PrefsKey = "SceneSwitcher.Recent." + Application.dataPath.GetHashCode();

        static SceneSwitcherRecent()
        {
            EditorSceneManager.sceneOpened += (scene, mode) => Add(scene.path);
            EditorApplication.delayCall += () => Add(EditorSceneManager.GetActiveScene().path);
        }

        public static List<string> Paths =>
            EditorPrefs.GetString(PrefsKey, string.Empty)
                .Split('|')
                .Where(path => !string.IsNullOrEmpty(path) && AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                .ToList();

        private static void Add(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            var paths = Paths;
            paths.Remove(path);
            paths.Insert(0, path);
            EditorPrefs.SetString(PrefsKey, string.Join("|", paths.Take(MaxCount)));
        }
    }
}
