using System;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using Vtcong.Core;
#if VTC_UI
using UiTween = Vtcong.Core.Tweening.DOTweenModuleUI;
#else
using UiTween = NabaGame.UI.DOTweenModuleUI;
#endif

namespace NabaGame.UI
{
    // Anim dạt nút/icon ra biên màn hình khi panel ẩn và dạt vào chỗ cũ khi panel hiện. Gắn lên panel (hoặc
    // con của panel), tự tìm BaseUI cha và nghe OnInAnimationsStart / OnOutAnimationsStart của UIPanel.
    // Mỗi nhóm là 1 hướng dạt: top -> lên, bot -> xuống, left -> trái, right -> phải. Trong
    // nhóm dạt LẦN LƯỢT theo thứ tự list (mỗi phần tử trễ thêm stagger), các nhóm chạy song song; lúc hiện
    // thì đảo thứ tự cho nhìn như anim chạy ngược.
    // Lưu ý: UIPanel tắt Canvas sau outAnimations.TotalDuration, anim dạt dài hơn thì bị cắt. Panel muốn dạt
    // đủ thì Close bằng HidePanel() (dạt xong mới Hide) thay vì Hide() trực tiếp.
    public class EdgeSlide : MonoBehaviour
    {
        private const float Margin = 40f;

        [BoxGroup("Groups"), SerializeField] private List<RectTransform> top = new List<RectTransform>();
        [BoxGroup("Groups"), SerializeField] private List<RectTransform> bot = new List<RectTransform>();
        [BoxGroup("Groups"), SerializeField] private List<RectTransform> left = new List<RectTransform>();
        [BoxGroup("Groups"), SerializeField] private List<RectTransform> right = new List<RectTransform>();

        [BoxGroup("Anim"), SerializeField] private float duration = 0.25f;
        [BoxGroup("Anim"), SerializeField] private float stagger = 0.05f;
        [BoxGroup("Anim"), SerializeField] private Ease inEase = Ease.OutBack;
        [BoxGroup("Anim"), SerializeField] private Ease outEase = Ease.InQuad;

        [SerializeField, ReadOnly] private BaseUI owner;

        private readonly List<Item> _items = new List<Item>(24);
        private UIPanel _panel;
        private Sequence _seq;
        private Action _onHidden;
        private bool _built;
        private bool _shown = true;
        private bool _stateKnown;

        // Home = anchoredPosition designer đặt, Order = thứ tự dạt ra trong nhóm, ReverseOrder = thứ tự dạt vào.
        private class Item
        {
            public RectTransform Target;
            public Vector2 Home;
            public Vector2 Dir;
            public int Order;
            public int ReverseOrder;
        }

        public bool IsShown => _shown;

        private void OnValidate()
        {
            if (owner == null) owner = GetComponentInParent<BaseUI>(true);
        }

        #region API

        public void Initialize()
        {
            Build();
            BindPanel();
        }

        public void Show(bool instant = false)
        {
            Initialize();
            if (_shown && _stateKnown && !instant) return;

            bool restingHidden = _stateKnown && !_shown && _seq == null;
            _stateKnown = true;
            _shown = true;
            _onHidden = null;
            // lúc ẩn LayoutGroup có thể đã đổi (padding, bật/tắt nút): lấy lại Home theo layout hiện tại
            if (restingHidden) CaptureHomes(true);
            // LayoutGroup có thể đã kéo nút về chỗ cũ trong lúc ẩn: đặt lại ra biên để vẫn có anim dạt vào
            if (restingHidden && !instant) Play(false, true);
            Play(true, instant);
        }

        public void Hide(bool instant = false, Action onHidden = null)
        {
            Initialize();
            if (!_shown && _seq != null && !instant)
            {
                _onHidden += onHidden;
                return;
            }

            bool alreadyHidden = _stateKnown && !_shown;
            if (_shown && _seq == null) CaptureHomes();
            _stateKnown = true;
            _shown = false;
            _onHidden = onHidden;
            Play(false, instant || alreadyHidden);
        }

        public void HidePanel(bool instant = false)
        {
            if (owner == null) owner = GetComponentInParent<BaseUI>(true);
            Hide(instant, owner != null ? owner.Hide : null);
        }

        #endregion

        #region Logic

        private void Start() => Initialize();

        private void Build()
        {
            if (_built) return;
            _built = true;

            AddGroup(top, Vector2.up);
            AddGroup(bot, Vector2.down);
            AddGroup(left, Vector2.left);
            AddGroup(right, Vector2.right);
        }

        private void AddGroup(List<RectTransform> group, Vector2 dir)
        {
            if (group == null) return;

            int total = 0;
            foreach (RectTransform t in group)
                if (t != null)
                    total++;

            int order = 0;
            foreach (RectTransform t in group)
            {
                if (t == null) continue;
                _items.Add(new Item
                {
                    Target = t, Home = t.anchoredPosition, Dir = dir, Order = order, ReverseOrder = total - 1 - order
                });
                order++;
            }
        }

        // chụp lại Home vì LayoutGroup có thể đã xếp lại (bật/tắt nút anh em, đổi padding);
        // layoutOnly: nút đang ẩn ngoài biên, chỉ lấy lại nút do LayoutGroup xếp (nút khác giữ Home cũ)
        private void CaptureHomes(bool layoutOnly = false)
        {
            foreach (Item item in _items)
            {
                if (item.Target == null) continue;
                bool inLayout = item.Target.parent is RectTransform parent && parent.GetComponent<UnityEngine.UI.LayoutGroup>() != null;
                if (inLayout) UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)item.Target.parent);
                else if (layoutOnly) continue;
                item.Home = item.Target.anchoredPosition;
            }
        }

        private void BindPanel()
        {
            if (_panel != null) return;

            if (owner == null) owner = GetComponentInParent<BaseUI>(true);
            _panel = owner != null ? owner.UiElement : null;
            if (_panel == null) return;

            _panel.OnInAnimationsStart.RemoveListener(OnPanelIn);
            _panel.OnInAnimationsStart.AddListener(OnPanelIn);
            _panel.OnOutAnimationsStart.RemoveListener(OnPanelOut);
            _panel.OnOutAnimationsStart.AddListener(OnPanelOut);
        }

        // Lần hiện đầu tiên nút vẫn đang ở chỗ designer đặt: kéo ra biên trước rồi mới dạt vào.
        private void OnPanelIn()
        {
            if (!_stateKnown) Hide(true);
            Show();
        }

        private void OnPanelOut() => Hide();

        // SetUpdate(true) vì popup/quảng cáo có thể đang set timeScale = 0; SetLink để tween tự chết theo panel.
        private void Play(bool show, bool instant)
        {
            _seq?.Kill();
            _seq = null;

            float time = instant ? 0f : duration;
            float step = instant ? 0f : Mathf.Max(0f, stagger);
            Sequence seq = null;

            foreach (Item item in _items)
            {
                if (item.Target == null) continue;

                Vector2 target = show ? item.Home : item.Home + HiddenOffset(item);
                if (time <= 0f)
                {
                    item.Target.anchoredPosition = target;
                    continue;
                }

                seq ??= DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
                // gọi thẳng bản DOTweenModuleUI của package: project có module DOTween gốc thì dạng
                // extension có thể bị CS0121 ambiguous
                seq.Insert(step * (show ? item.ReverseOrder : item.Order),
                    UiTween.DOAnchorPos(item.Target, target, time)
                        .SetEase(show ? inEase : outEase));
            }

            if (seq == null)
            {
                if (!show) InvokeHidden();
                return;
            }

            _seq = seq;
            seq.OnComplete(() =>
            {
                _seq = null;
                if (!show) InvokeHidden();
            });
        }

        private void InvokeHidden()
        {
            Action callback = _onHidden;
            _onHidden = null;
            callback?.Invoke();
        }

        // Khoảng dạt = từ mép xa của nút (ở Home) tới mép màn hình + lề, đo trong không gian của parent nên đúng
        // cả khi nút có scale/pivot lệch hoặc nằm lồng trong group; nút gần biên dạt ít, xa biên dạt nhiều.
        private Vector2 HiddenOffset(Item item)
        {
            RectTransform parent = item.Target.parent as RectTransform;
            RectTransform area = ScreenArea();
            if (parent == null || area == null) return item.Dir * Margin;

            BoundsIn(item.Target, parent, out Vector2 min, out Vector2 max);
            Vector2 shift = item.Home - item.Target.anchoredPosition;
            min += shift;
            max += shift;
            BoundsIn(area, parent, out Vector2 screenMin, out Vector2 screenMax);

            if (item.Dir.x > 0f) return new Vector2(screenMax.x - min.x + Margin, 0f);
            if (item.Dir.x < 0f) return new Vector2(screenMin.x - max.x - Margin, 0f);
            if (item.Dir.y > 0f) return new Vector2(0f, screenMax.y - min.y + Margin);
            return new Vector2(0f, screenMin.y - max.y - Margin);
        }

        private RectTransform ScreenArea()
        {
            Canvas canvas = GetComponentInParent<Canvas>(true);
            if (canvas != null) return canvas.rootCanvas.transform as RectTransform;
            return owner != null ? owner.transform as RectTransform : transform as RectTransform;
        }

        private static readonly Vector3[] Corners = new Vector3[4];

        private static void BoundsIn(RectTransform rect, Transform space, out Vector2 min, out Vector2 max)
        {
            rect.GetWorldCorners(Corners);
            min = new Vector2(float.MaxValue, float.MaxValue);
            max = new Vector2(float.MinValue, float.MinValue);
            foreach (Vector3 corner in Corners)
            {
                Vector2 p = space.InverseTransformPoint(corner);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
        }

        private void OnDestroy()
        {
            _seq?.Kill();
            _seq = null;
            if (_panel == null) return;
            _panel.OnInAnimationsStart.RemoveListener(OnPanelIn);
            _panel.OnOutAnimationsStart.RemoveListener(OnPanelOut);
        }

        #endregion

        #region Debug

        [Button, DisableInEditorMode]
        private void PreviewToggle()
        {
            if (_shown) Hide();
            else Show();
        }

        #endregion
    }
}
