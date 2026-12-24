using UnityEngine;
using UnityEngine.EventSystems;

namespace Vtcong.Scroll.Demo
{
    // tạo EventSystem lúc chạy vì project dùng Input Manager cũ và Input System mới cần hai module khác nhau
    public static class DemoInput
    {
        // scene đã có EventSystem thì dùng luôn
        public static void CreateEventSystem()
        {
            if (EventSystem.current) return;
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && VTC_SCROLL_HAS_INPUT_SYSTEM
            var module = eventSystem.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            module.AssignDefaultActions();
#else
            eventSystem.AddComponent<StandaloneInputModule>();
#endif
        }
    }
}
