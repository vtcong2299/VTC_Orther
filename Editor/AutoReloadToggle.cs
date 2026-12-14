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

        // Preferences > Asset Pipeline > Auto Refresh (chung cả máy, 0 = Disabled), Setup của Unity MCP đặt nó về 0
        private const string UnityAutoRefreshKey = "kAutoRefreshMode";

        private static string PrefKey => "vtcong.autoreload." + Application.dataPath;

        private static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        private static bool UnityAutoRefresh => EditorPrefs.GetInt(UnityAutoRefreshKey, 1) != 0;

        static AutoReloadToggle()
        {
            Apply();
        }

        [MenuItem(MenuPath, priority = 0)]
        private static void Toggle()
        {
            Enabled = !(Enabled && UnityAutoRefresh);
            if (Enabled && !UnityAutoRefresh)
            {
                EditorPrefs.SetInt(UnityAutoRefreshKey, 1);
                Debug.Log("[VTC] Đã bật lại Preferences > Asset Pipeline > Auto Refresh (áp dụng cho mọi project trên máy).");
            }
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
            Menu.SetChecked(MenuPath, Enabled && UnityAutoRefresh);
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
