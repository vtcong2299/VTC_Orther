using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    [InitializeOnLoad]
    internal static class AutoReloadToggle
    {
        private const string MenuPath = "VTC/Auto Reload Domain";
        // DisallowAutoRefresh là bộ đếm sống hết phiên Editor, cờ này chặn gọi lặp sau mỗi lần reload domain
        private const string AppliedKey = "vtcong.autoreload.applied";

        private static string PrefKey => "vtcong.autoreload." + Application.dataPath;

        private static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        static AutoReloadToggle()
        {
            Apply();
        }

        [MenuItem(MenuPath, priority = 0)]
        private static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
            if (Enabled)
            {
                Debug.Log("[VTC] Auto Reload Domain: BẬT. Unity tự import và biên dịch khi code thay đổi.");
                AssetDatabase.Refresh();
            }
            else
            {
                Debug.Log("[VTC] Auto Reload Domain: TẮT. Sửa code xong bấm Ctrl+R để biên dịch và reload domain.");
            }
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        private static void Apply()
        {
            bool applied = SessionState.GetBool(AppliedKey, false);
            if (!Enabled && !applied)
            {
                AssetDatabase.DisallowAutoRefresh();
                SessionState.SetBool(AppliedKey, true);
            }
            else if (Enabled && applied)
            {
                AssetDatabase.AllowAutoRefresh();
                SessionState.SetBool(AppliedKey, false);
            }
        }
    }
}
