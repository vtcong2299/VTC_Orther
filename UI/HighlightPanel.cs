using System;
using Sirenix.OdinInspector;
using UnityEngine;
#if !VTC_UI
using NabaGame.UI;
#endif

namespace Vtcong.Core
{
    // chạy sau ScrollRect và script di chuyển UI để lỗ không trễ 1 frame
    [DefaultExecutionOrder(1000)]
    public class HighlightPanel : BaseUI
    {
        private const float ScreenCoverScale = 1.2f;
        private const float MinParentScale = 0.0001f;

        private static readonly Vector3[] WorldCorners = new Vector3[4];
        private static readonly Vector2[] LocalCorners = new Vector2[4];

        [SerializeField] private RectTransform highlightMask;
        [Tooltip("Phần nới thêm, tính tổng hai phía (10 = mỗi bên 5)")]
        [SerializeField] private float padding = 10f;
        [SerializeField] private BackGroundsMask overlayBackgrounds;
        [Tooltip("Cho click xuyên lỗ, để trống nếu không dùng")]
        [SerializeField] private RaycastHole raycastHole;
        [SerializeField] private float morphDuration = 0.4f;
        [Tooltip("Lỗ xoay theo target; tắt thì lỗ luôn thẳng và bao trọn target")]
        [SerializeField] private bool followRotation = true;
        [Tooltip("Lúc vừa mở, lỗ thu từ cả màn hình về target thay vì từ vị trí cũ")]
        [SerializeField] private bool shrinkFromScreen;
        [Tooltip("Chặn click vào lỗ khi lỗ còn đang chạy tới target")]
        [SerializeField] private bool blockClickWhileMorphing = true;
        [Tooltip("Tự đóng khi target bị huỷ hoặc bị tắt, tránh kẹt màn hình")]
        [SerializeField] private bool closeWhenTargetLost = true;

        private RectTransform target;
        private Canvas targetCanvas;
        private Camera mainCamera;
        private bool isOpen;
        private bool isTracking;
        private bool isFocused;
        private float morphTime;
        private Vector2 startCenter;
        private Vector2 startSize;
        private float startAngle;

        // gọi khi lỗ đã tới target
        public event Action Focused;

        // gọi khi target bị huỷ hoặc bị tắt
        public event Action TargetLost;

        public RectTransform Target => target;
        public bool IsFocused => isFocused;

        public float Padding
        {
            get => padding;
            set => padding = value;
        }

        // gán reference có sẵn trên prefab
        private void OnValidate()
        {
            uiPanel = GetComponent<UIPanel>();
            if (!raycastHole && overlayBackgrounds) raycastHole = overlayBackgrounds.GetComponent<RaycastHole>();
        }

#if !VTC_UI
        // UIPanel của NabaGame không tự gọi OnOutAnimationFinish như VTC UI, phải tự nghe event
        private void Awake() => uiPanel.OnOutAnimationsFinish.AddListener(OnOutAnimationFinish);

        // gỡ listener đã gắn ở Awake
        private void OnDestroy()
        {
            if (uiPanel) uiPanel.OnOutAnimationsFinish.RemoveListener(OnOutAnimationFinish);
        }
#endif

        // bám target sau khi mọi UI đã di chuyển
        private void LateUpdate()
        {
            if (!isTracking) return;
            if (!target || !target.gameObject.activeInHierarchy)
            {
                HandleTargetLost();
                return;
            }
            UpdateHole();
        }

        #region API

        // mở panel, giữ target đang có
        public void OpenPanel()
        {
            if (!this) return;
            bool justOpened = !isOpen;
            isOpen = true;
            if (overlayBackgrounds) overlayBackgrounds.gameObject.SetActive(true);
            uiPanel.CanvasGroup.blocksRaycasts = true;
            Show();
            if (justOpened && target) BeginMorph(shrinkFromScreen);
        }

        // đóng panel, lớp tối tắt sau khi chạy xong hiệu ứng ẩn
        [Button, DisableInEditorMode]
        public void ClosePanel()
        {
            if (!this) return;
            isOpen = false;
            isTracking = false;
            isFocused = false;
            uiPanel.CanvasGroup.blocksRaycasts = false;
            bool hasOutAnimation = gameObject.activeInHierarchy && uiPanel.OutAnimationsEnabled && uiPanel.isVisible;
            if (hasOutAnimation)
            {
                Hide();
                return;
            }
            HideOverlay();
        }

        // mở panel và cho lỗ chạy tới target
        [Button, DisableInEditorMode]
        public void SetTarget(RectTransform newTarget)
        {
            if (!this) return;
            if (!AssignTarget(newTarget)) return;
            bool justOpened = !isOpen;
            OpenPanel();
            if (!justOpened) BeginMorph(false);
        }

        // mở panel và đặt lỗ vào target ngay lập tức
        [Button, DisableInEditorMode]
        public void SnapToTarget(RectTransform newTarget)
        {
            if (!this) return;
            if (!AssignTarget(newTarget)) return;
            OpenPanel();
            BeginMorph(false);
            morphTime = morphDuration;
            UpdateHole();
        }

        // chạy lại hiệu ứng tới target hiện tại
        [Button, DisableInEditorMode]
        public void MorphToTarget()
        {
            if (!this) return;
            if (!highlightMask || !target)
            {
                Debug.LogWarning("HighlightPanel: highlightMask or target is null", this);
                return;
            }
            BeginMorph(false);
        }

        #endregion

        #region Logic

        // lưu target và canvas chứa nó
        private bool AssignTarget(RectTransform newTarget)
        {
            if (!highlightMask || !newTarget)
            {
                Debug.LogWarning("HighlightPanel: highlightMask or target is null", this);
                return false;
            }
            target = newTarget;
            Canvas canvas = newTarget.GetComponentInParent<Canvas>(true);
            targetCanvas = canvas ? canvas.rootCanvas : null;
            mainCamera = Camera.main;
            return true;
        }

        // ghi lại vị trí lỗ hiện tại làm điểm xuất phát
        private void BeginMorph(bool fromScreen)
        {
            if (!highlightMask) return;
            morphTime = 0f;
            isFocused = false;
            isTracking = true;
            SetHoleClickable(!blockClickWhileMorphing);
            RectTransform parent = highlightMask.parent as RectTransform;
            if (fromScreen && parent)
            {
                startCenter = parent.rect.center;
                startSize = parent.rect.size * ScreenCoverScale;
                startAngle = 0f;
                ApplyHole(startCenter, startSize, startAngle);
                return;
            }
            Vector3 centerOffset = highlightMask.localRotation * highlightMask.rect.center;
            startCenter = highlightMask.localPosition + centerOffset;
            startSize = highlightMask.rect.size;
            startAngle = highlightMask.localEulerAngles.z;
        }

        // xử lý target mất để không kẹt lớp chặn
        private void HandleTargetLost()
        {
            bool destroyed = !target;
            if (!closeWhenTargetLost && !destroyed) return;
            isTracking = false;
            SetHoleClickable(false);
            if (closeWhenTargetLost) ClosePanel();
            TargetLost?.Invoke();
        }

        // tính tâm, cỡ, góc của target trong hệ toạ độ cha của lỗ
        private bool TryGetTargetPose(out Vector2 center, out Vector2 size, out float angle)
        {
            center = Vector2.zero;
            size = Vector2.zero;
            angle = 0f;
            RectTransform parent = highlightMask.parent as RectTransform;
            if (!parent) return false;
            Vector3 scale = parent.lossyScale;
            if (Mathf.Abs(scale.x) < MinParentScale || Mathf.Abs(scale.y) < MinParentScale) return false;

            Camera targetCamera = GetCanvasCamera(targetCanvas);
            Camera panelCamera = GetCanvasCamera(uiPanel.Canvas.rootCanvas);
            target.GetWorldCorners(WorldCorners);
            for (int i = 0; i < 4; i++)
            {
                Vector3 screenPoint = WorldCorners[i];
                if (targetCamera)
                {
                    screenPoint = targetCamera.WorldToScreenPoint(WorldCorners[i]);
                    if (screenPoint.z <= 0f) return false;
                }
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPoint, panelCamera, out LocalCorners[i])) return false;
            }

            center = (LocalCorners[0] + LocalCorners[2]) * 0.5f;
            if (followRotation)
            {
                Vector2 right = LocalCorners[3] - LocalCorners[0];
                Vector2 up = LocalCorners[1] - LocalCorners[0];
                size = new Vector2(right.magnitude, up.magnitude);
                angle = Mathf.Atan2(right.y, right.x) * Mathf.Rad2Deg;
            }
            else
            {
                Vector2 min = Vector2.Min(Vector2.Min(LocalCorners[0], LocalCorners[1]), Vector2.Min(LocalCorners[2], LocalCorners[3]));
                Vector2 max = Vector2.Max(Vector2.Max(LocalCorners[0], LocalCorners[1]), Vector2.Max(LocalCorners[2], LocalCorners[3]));
                size = max - min;
            }
            size.x = Mathf.Max(0f, size.x + padding);
            size.y = Mathf.Max(0f, size.y + padding);
            return true;
        }

        // lấy camera của canvas, null nếu là overlay
        private Camera GetCanvasCamera(Canvas canvas)
        {
            if (!canvas) return mainCamera;
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
            if (canvas.worldCamera) return canvas.worldCamera;
            return canvas.renderMode == RenderMode.WorldSpace ? mainCamera : null;
        }

        #endregion

        #region UI

        // đưa lỗ tới target, sau đó bám sát từng frame
        private void UpdateHole()
        {
            if (!highlightMask) return;
            if (!TryGetTargetPose(out Vector2 center, out Vector2 size, out float angle)) return;
            if (isFocused)
            {
                ApplyHole(center, size, angle);
                return;
            }

            morphTime += Time.unscaledDeltaTime;
            if (morphTime < morphDuration)
            {
                float t = Mathf.SmoothStep(0f, 1f, morphTime / morphDuration);
                ApplyHole(Vector2.Lerp(startCenter, center, t), Vector2.Lerp(startSize, size, t), Mathf.LerpAngle(startAngle, angle, t));
                return;
            }

            ApplyHole(center, size, angle);
            isFocused = true;
            SetHoleClickable(true);
            Focused?.Invoke();
        }

        // đặt lỗ theo tâm, đúng với mọi anchor và pivot
        private void ApplyHole(Vector2 center, Vector2 size, float angle)
        {
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
            highlightMask.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
            highlightMask.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
            highlightMask.localRotation = rotation;
            highlightMask.localPosition = (Vector3)center - rotation * highlightMask.rect.center;
        }

        // bật hoặc tắt click xuyên lỗ
        private void SetHoleClickable(bool clickable)
        {
            if (raycastHole) raycastHole.Passthrough = clickable;
        }

        // tắt lớp tối
        private void HideOverlay()
        {
            if (overlayBackgrounds) overlayBackgrounds.gameObject.SetActive(false);
        }

        // ẩn xong thì tắt lớp tối
        public override void OnOutAnimationFinish()
        {
            if (!isOpen) HideOverlay();
        }

        #endregion
    }
}
