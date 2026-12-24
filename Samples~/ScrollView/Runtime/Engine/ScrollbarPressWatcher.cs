using UnityEngine;
using UnityEngine.EventSystems;

namespace Vtcong.Scroll
{
    // tự gắn vào Scrollbar để biết người chơi đang giữ thanh cuộn, lúc đó không snap
    [AddComponentMenu("")]
    internal sealed class ScrollbarPressWatcher : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public bool IsPressed { get; private set; }

        // bắt đầu giữ thanh cuộn
        public void OnPointerDown(PointerEventData eventData) => IsPressed = true;

        // nhả thanh cuộn
        public void OnPointerUp(PointerEventData eventData) => IsPressed = false;

        // object tắt thì không nhận được lúc nhả
        void OnDisable() => IsPressed = false;
    }
}
