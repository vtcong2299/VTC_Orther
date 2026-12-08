using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Common
{
    public class TouchField : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
#if !ENABLE_LEGACY_INPUT_MANAGER
        , IDragHandler
#endif
    {
        // set by the owning UI manager; true while a popup should swallow camera drags
        public Func<bool> IsBlocked;
        [HideInInspector] public Vector2 TouchDist;
        [HideInInspector] public Vector2 PointerOld;
        [HideInInspector] protected int PointerId;
        [HideInInspector] public bool Pressed;
#if !ENABLE_LEGACY_INPUT_MANAGER
        // project chỉ bật Input System: lấy vị trí từ sự kiện kéo thay cho lớp Input cũ
        private Vector2 dragPosition;
#endif

        public void Update()
        {
            if (Pressed)
            {
                Vector2 currentPointerPosition;
#if ENABLE_LEGACY_INPUT_MANAGER
                if (Application.isMobilePlatform)
                {
                    if (!TryGetTouchPosition(PointerId, out currentPointerPosition))
                    {
                        ResetTouch();
                        return;
                    }
                }
                else
                {
                    currentPointerPosition = Input.mousePosition;
                }
#else
                currentPointerPosition = dragPosition;
#endif

                TouchDist = currentPointerPosition - PointerOld;
                TouchDist.y = -TouchDist.y;
                PointerOld = currentPointerPosition;
            }
            else
            {
                TouchDist = Vector2.zero;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (IsBlocked != null && IsBlocked()) return;
            Pressed = true;
            PointerId = eventData.pointerId;
            PointerOld = eventData.position;
#if !ENABLE_LEGACY_INPUT_MANAGER
            dragPosition = eventData.position;
#endif
        }

#if !ENABLE_LEGACY_INPUT_MANAGER
        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == PointerId) dragPosition = eventData.position;
        }
#endif

        public void OnPointerUp(PointerEventData eventData)
        {
            ResetTouch();
        }

        public void ResetTouch()
        {
            Pressed = false;
        }
#if ENABLE_LEGACY_INPUT_MANAGER
        private bool TryGetTouchPosition(int fingerId, out Vector2 position)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.fingerId == fingerId)
                {
                    position = touch.position;
                    return true;
                }
            }

            position = default;
            return false;
        }
#endif
    }
}
