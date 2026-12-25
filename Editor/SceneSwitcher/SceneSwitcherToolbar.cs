#if UNITY_6000_3_OR_NEWER
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Toolbars;
using UnityEngine;

namespace SceneSwitcher
{
    [InitializeOnLoad]
    public static class SceneSwitcherToolbar
    {
        private const string ButtonPath = "SceneSwitcher/Scenes";
        private const string MenuPath = "SceneSwitcher/Scenes Menu";
        private static readonly string ShownKey = "SceneSwitcher.Shown." + Application.dataPath.GetHashCode();

        static SceneSwitcherToolbar()
        {
            EditorApplication.delayCall += ShowOnce;
        }

        private static void ShowOnce()
        {
            if (EditorPrefs.GetBool(ShownKey)) return;
            var setDisplayed = typeof(MainToolbar).GetMethod("SetDisplayedAll",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (setDisplayed == null) return;
            setDisplayed.Invoke(null, new object[] { ButtonPath, true });
            setDisplayed.Invoke(null, new object[] { MenuPath, true });
            EditorPrefs.SetBool(ShownKey, true);
        }

        [MainToolbarElement(ButtonPath, defaultDockPosition = MainToolbarDockPosition.Middle, defaultDockIndex = 100)]
        public static MainToolbarElement CreateScenesButton()
        {
            var icon = EditorGUIUtility.IconContent("SceneAsset Icon").image as Texture2D;
            var content = new MainToolbarContent("Scenes", icon, "Open Scene Loader (Alt+S)");
            return new MainToolbarButton(content, SceneSwitcherWindow.Open);
        }

        [MainToolbarElement(MenuPath,defaultDockPosition = MainToolbarDockPosition.Middle, defaultDockIndex = 101)]
        public static MainToolbarElement CreateScenesDropdown()
        {
            return new MainToolbarDropdown(new MainToolbarContent(string.Empty, "Recent scenes"), ShowMenu);
        }

        private static void ShowMenu(Rect dropdownRect)
        {
            var menu = new GenericMenu();
            var activePath = EditorSceneManager.GetActiveScene().path;
            var loadedPaths = Enumerable.Range(0, EditorSceneManager.sceneCount)
                .Select(i => EditorSceneManager.GetSceneAt(i).path)
                .ToList();

            var buildPaths = SceneSwitcherWindow.BuildScenePaths;
            AddSection(menu, "Build Settings", buildPaths, activePath);
            AddSection(menu, "Recent", SceneSwitcherRecent.Paths.Except(buildPaths).ToList(), activePath);

            foreach (var path in buildPaths.Except(loadedPaths))
                AddAdditive(menu, string.Empty, path);

            var otherPaths = SceneSwitcherWindow.AllScenePaths.Except(buildPaths).Except(loadedPaths);
            foreach (var group in SceneSwitcherWindow.GroupByFolder(otherPaths))
                foreach (var path in group)
                    AddAdditive(menu, group.Key + "/", path);

            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent("Open Scene Loader (Alt+S)"), false, SceneSwitcherWindow.Open);
            menu.DropDown(dropdownRect);
        }

        // thêm mục mở additive, folder thành menu con
        private static void AddAdditive(GenericMenu menu, string folder, string path) =>
            menu.AddItem(new GUIContent("Add Additive/" + folder + SceneSwitcherWindow.SceneName(path)), false,
                () => SceneSwitcherWindow.OpenScene(path, OpenSceneMode.Additive));

        private static void AddSection(GenericMenu menu, string title, List<string> paths, string activePath)
        {
            if (paths.Count == 0) return;
            menu.AddDisabledItem(new GUIContent(title));
            foreach (var path in paths)
                menu.AddItem(new GUIContent(SceneSwitcherWindow.SceneName(path)), path == activePath,
                    () => SceneSwitcherWindow.OpenScene(path));
            menu.AddSeparator(string.Empty);
        }
    }
}
#endif
