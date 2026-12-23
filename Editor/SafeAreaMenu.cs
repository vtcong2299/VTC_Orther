using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    internal static class SafeAreaMenu
    {
        private const string MenuPath = "VTC/Safe Area: Only Notch Side";
        private const string Define = "VTC_SAFEAREA_NOTCH_SIDE";
        private static readonly NamedBuildTarget[] Targets = { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.Standalone };

        private static bool Enabled => Targets.All(t => Defines(t).Contains(Define));

        // bật/tắt chỉ né bên có tai thỏ cho mọi SafeAreaFitter trong project
        [MenuItem(MenuPath, priority = 24)]
        private static void Toggle()
        {
            var on = !Enabled;
            foreach (var target in Targets)
            {
                var defines = Defines(target).Where(d => d != Define);
                if (on) defines = defines.Append(Define);
                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines));
            }
            AssetDatabase.SaveAssets();
            Debug.Log(on
                ? "[VTC] Safe Area: BẬT chỉ né bên có tai thỏ khi màn ngang. Đợi Unity biên dịch xong."
                : "[VTC] Safe Area: TẮT, né mọi lề hệ thống báo. Đợi Unity biên dịch xong.");
        }

        // hiện dấu tích, khoá lúc Play vì đổi xong phải biên dịch lại
        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        // danh sách define của một nền tảng
        private static string[] Defines(NamedBuildTarget target) => PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(d => d.Length > 0).ToArray();
    }
}
