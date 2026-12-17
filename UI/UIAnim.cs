using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using Vtcong.Core;
#if VTC_UI
using Vtcong.Core.Tweening;
#endif
using Random = UnityEngine.Random;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace NabaGame.UI
{
    // giá trị số được serialize trong prefab: chỉ thêm mới, không đánh lại số, không dùng lại số đã bỏ
    public enum UIAnimType
    {
        Scale = 0,
        Pulse = 1,
        Bounce = 2,
        PunchScale = 3,
        Shake = 4,
        ShakeRotation = 5,
        Wobble = 6,
        Swing = 7,
        Float = 8,
        Breathing = 9,
        Heartbeat = 10,
        Jelly = 11,
        SquashStretch = 12,
        Squeeze = 14,
        JellyBounce = 15,
        Pop = 16,
        Boing = 17,
        Impact = 18,
        Attention = 19,
        Rotate = 20,
        Spin = 21,
        Move = 22,
        Flame = 25,
        FlameFlicker = 26,
        FadeIn = 27,
        SlideIn = 28,
        Drop = 29,
        Tada = 30,
        Flip = 31,
        Blink = 32
    }

    public enum UIAnimDirection
    {
        Up,
        Down,
        Left,
        Right
    }

    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class UIAnim : MonoBehaviour
    {
        [BoxGroup("Anim")]
        [SerializeField, ValueDropdown("AnimTypeOptions", DropdownTitle = "UI Anim")]
        [InfoBox("$AnimDescription")]
        [OnValueChanged("ApplyRecommendedSettings")]
        private UIAnimType animType = UIAnimType.PunchScale;

        [BoxGroup("Anim")]
        [SerializeField, MinValue(0.05f), SuffixLabel("s", true)]
        private float duration = 0.5f;

        [BoxGroup("Anim")]
        [SerializeField, PropertyRange(0f, 3f), ShowIf(nameof(UsesStrength))]
        private float strength = 1f;

        [BoxGroup("Anim")]
        [SerializeField, MinValue(0f), SuffixLabel("px", true), ShowIf(nameof(UsesDistance))]
        private float distance = 200f;

        [BoxGroup("Anim")]
        [SerializeField, EnumToggleButtons, ShowIf(nameof(UsesDirection))]
        private UIAnimDirection direction = UIAnimDirection.Up;

        [BoxGroup("Anim")]
        [SerializeField, ShowIf(nameof(UsesEase))]
        private Ease ease = Ease.OutQuad;

        [BoxGroup("Anim")]
        [SerializeField, ShowIf(nameof(UsesAlpha))]
        [InfoBox("Anim này cần CanvasGroup để đổi alpha.", InfoMessageType.Warning, nameof(IsMissingRequiredCanvasGroup))]
        private CanvasGroup canvasGroup;

        [BoxGroup("Playback")]
        [SerializeField]
        private bool playOnEnable = true;

        [BoxGroup("Playback")]
        [SerializeField, MinValue(0f), SuffixLabel("s", true)]
        private float delay;

        [BoxGroup("Playback")]
        [SerializeField]
        private bool loop;

        [BoxGroup("Playback")]
        [SerializeField, MinValue(0f), SuffixLabel("s", true), ShowIf(nameof(loop)), Indent]
        private float loopInterval;

        [BoxGroup("Playback")]
        [SerializeField, ShowIf(nameof(loop)), Indent]
        private bool desyncLoop;

        [BoxGroup("Playback")]
        [SerializeField]
        private bool useUnscaledTime = true;

        [BoxGroup("Playback")]
        [SerializeField, PropertyRange(0f, 0.5f), ShowIf(nameof(UsesStrength))]
        private float randomStrength;

#if UNITY_EDITOR
        [BoxGroup("Playback")]
        [SerializeField]
        private bool livePreview;
#endif

        private RectTransform _rect;
        private Sequence _root;
        private bool _ownsPose;
        private UIAnimType _ownedType;
        private Vector2 _restPosition;
        private Vector3 _restScale;
        private Quaternion _restRotation;
        private float _restAlpha;

        public bool IsPlaying => _root != null && _root.IsActive() && _root.IsPlaying();

        private bool HasCanvasGroup => canvasGroup != null;

        private RectTransform Rect
        {
            get
            {
                if (_rect == null)
                    _rect = transform as RectTransform;
                return _rect;
            }
        }

        private void OnEnable()
        {
            if (Application.isPlaying && playOnEnable)
                Play();
        }

        private void OnDisable()
        {
            // Kill() dừng tween tại chỗ, transform bị bỏ lại ở trạng thái biến dạng dở dang.
            // Nghiêm trọng nhất với Pop (bắt đầu từ scale 0): panel bị tắt trong ~0.3s đầu
            // sẽ khiến phần tử vô hình vĩnh viễn ở lần mở sau.
            Stop();
        }

        private void OnDestroy() => Kill();

        #region API

        [ButtonGroup("Controls"), Button("▶ Play", ButtonSizes.Large), GUIColor(0.25f, 0.85f, 0.35f)]
        public void Play()
        {
            if (Rect == null)
                return;

            if (_ownsPose)
            {
                Kill();
                RestorePose();
            }

            CapturePose();
            _ownsPose = true;
            _ownedType = animType;
            Build();
        }

        [ButtonGroup("Controls"), Button("■ Stop", ButtonSizes.Large), GUIColor(0.9f, 0.3f, 0.3f)]
        public void Stop()
        {
            Kill();

            if (!_ownsPose)
                return;

            RestorePose();
            _ownsPose = false;
        }

        #endregion

        #region Logic

        private void CapturePose()
        {
            _restPosition = Rect.anchoredPosition;
            _restScale = Rect.localScale;
            _restRotation = Rect.localRotation;
            _restAlpha = HasCanvasGroup ? canvasGroup.alpha : 1f;
        }

        private void RestorePose()
        {
            if (Rect == null)
                return;

            if (MovesPosition(_ownedType))
                Rect.anchoredPosition = _restPosition;

            Rect.localScale = _restScale;
            Rect.localRotation = _restRotation;

            if (HasCanvasGroup)
                canvasGroup.alpha = _restAlpha;
        }

        private void Kill()
        {
#if UNITY_EDITOR
            StopEditorTicker();
#endif
            _root?.Kill();
            _root = null;
        }

        private void Build()
        {
            if (UsesAlpha && IsMissingRequiredCanvasGroup)
                Debug.LogWarning($"{nameof(UIAnim)} {animType} cần CanvasGroup trên '{name}', bỏ qua phần alpha.", this);

            Tween cycle = CreateCycle(RollStrength());
            bool oneWay = IsOneWay(animType);

            // anim một chiều buộc phải yoyo khi lặp, nếu không sẽ nhảy giật về gốc mỗi vòng
            if (loop && oneWay)
                cycle.SetLoops(2, LoopType.Yoyo);

            _root = DOTween.Sequence().Append(cycle).SetEase(Ease.Linear);

            if (loop)
            {
                if (loopInterval > 0f)
                    _root.AppendInterval(loopInterval);
                _root.SetLoops(-1, LoopType.Restart);
            }
            else if (!oneWay)
            {
                _root.OnComplete(ReleasePose);
            }

            float startDelay = delay;
            if (loop && desyncLoop)
                startDelay += Random.Range(0f, _root.Duration(false));
            if (startDelay > 0f)
                _root.SetDelay(startDelay);

            if (Application.isPlaying)
            {
                _root.SetUpdate(UpdateType.Normal, useUnscaledTime);
                return;
            }

#if UNITY_EDITOR
            _root.SetUpdate(UpdateType.Manual);
            StartEditorTicker();
#endif
        }

        private void ReleasePose() => _ownsPose = false;

        private float RollStrength() =>
            randomStrength > 0f
                ? strength * (1f + Random.Range(-randomStrength, randomStrength))
                : strength;

        private Tween CreateCycle(float p)
        {
            switch (animType)
            {
                case UIAnimType.Pop: return Pop(p);
                case UIAnimType.FadeIn: return FadeIn(p);
                case UIAnimType.SlideIn: return SlideIn();
                case UIAnimType.Drop: return Drop(p);

                case UIAnimType.PunchScale: return PunchScale(p);
                case UIAnimType.Boing: return Boing(p);
                case UIAnimType.Jelly: return Jelly(p);
                case UIAnimType.SquashStretch: return SquashStretch(p);
                case UIAnimType.Squeeze: return Squeeze(p);
                case UIAnimType.Impact: return Impact(p);
                case UIAnimType.Tada: return Tada(p);
                case UIAnimType.Attention: return Attention(p);
                case UIAnimType.Wobble: return Wobble(p);
                case UIAnimType.Shake: return Shake(p);
                case UIAnimType.ShakeRotation: return ShakeRotation(p);
                case UIAnimType.Bounce: return Bounce(p);
                case UIAnimType.JellyBounce: return JellyBounce(p);
                case UIAnimType.Flip: return Flip();

                case UIAnimType.Pulse: return Pulse(p);
                case UIAnimType.Breathing: return Breathing(p);
                case UIAnimType.Heartbeat: return Heartbeat(p);
                case UIAnimType.Float: return Float(p);
                case UIAnimType.Swing: return Swing(p);
                case UIAnimType.Spin: return Spin(p);
                case UIAnimType.Flame: return Flame(p);
                case UIAnimType.FlameFlicker: return Flame(p * 0.7f);
                case UIAnimType.Blink: return Blink(p);

                case UIAnimType.Scale: return ScaleTo(Scale(1f + 0.15f * p), 1f, ease);
                case UIAnimType.Rotate: return AngleTo(30f * p, 1f, ease);
                case UIAnimType.Move: return MoveTo(DirectionVector * distance, 1f, ease);

                default:
                    throw new System.ArgumentOutOfRangeException(nameof(animType), animType, null);
            }
        }

        private Tween Pop(float p)
        {
            Rect.localScale = Vector3.zero;
            return ScaleTo(_restScale, 1f, Ease.OutBack, 1.70158f * p);
        }

        private Tween FadeIn(float p)
        {
            Rect.localScale = Scale(1f - 0.08f * p);
            Sequence s = DOTween.Sequence().Append(ScaleTo(_restScale, 1f, ease));
            JoinFadeIn(s, 1f, ease);
            return s;
        }

        private Tween SlideIn()
        {
            Rect.anchoredPosition = _restPosition + DirectionVector * distance;
            Sequence s = DOTween.Sequence().Append(MoveTo(Vector2.zero, 1f, ease));
            JoinFadeIn(s, 0.6f, Ease.OutQuad);
            return s;
        }

        private Tween Drop(float p)
        {
            Rect.anchoredPosition = _restPosition + Vector2.up * distance;
            Sequence s = DOTween.Sequence().Append(MoveTo(Vector2.zero, 0.45f, Ease.InQuad));
            JoinFadeIn(s, 0.3f, Ease.OutQuad);
            return s
                .Append(ScaleTo(Scale(1f + 0.2f * p, 1f - 0.18f * p), 0.12f, Ease.OutQuad))
                .Append(ElasticTo(_restScale, 0.43f));
        }

        private Tween PunchScale(float p) =>
            Rect.DOPunchScale(Flat(_restScale) * (0.2f * p), duration, 6, 0.6f);

        private Tween Boing(float p) =>
            DOTween.Sequence()
                .Append(ScaleTo(Scale(1f + 0.2f * p), 0.2f, Ease.OutQuad))
                .Append(ElasticTo(_restScale, 0.8f));

        private Tween Jelly(float p) =>
            Rect.DOPunchScale(new Vector3(_restScale.x * 0.22f * p, -_restScale.y * 0.16f * p, 0f), duration, 5, 0.5f);

        private Tween SquashStretch(float p) =>
            DOTween.Sequence()
                .Append(ScaleTo(Scale(1f + 0.25f * p, 1f - 0.2f * p), 0.2f, Ease.OutQuad))
                .Append(ScaleTo(Scale(1f - 0.12f * p, 1f + 0.18f * p), 0.2f, Ease.InOutSine))
                .Append(ElasticTo(_restScale, 0.6f));

        private Tween Squeeze(float p) =>
            Rect.DOPunchScale(new Vector3(-_restScale.x * 0.2f * p, _restScale.y * 0.2f * p, 0f), duration, 4, 0.5f);

        private Tween Impact(float p) =>
            DOTween.Sequence()
                .Append(ScaleTo(Scale(1f + 0.3f * p, 1f - 0.25f * p), 0.12f, Ease.OutQuad))
                .Append(ElasticTo(_restScale, 0.88f))
                .Join(Rect.DOPunchRotation(new Vector3(0f, 0f, 8f * p), duration * 0.5f, 8, 0.5f));

        private Tween Tada(float p)
        {
            float a = 4f * p;
            Sequence s = DOTween.Sequence()
                .Append(ScaleTo(Scale(1f - 0.1f * p), 0.1f, Ease.OutQuad))
                .Join(AngleTo(-a, 0.1f, Ease.OutQuad))
                .Append(ScaleTo(Scale(1f + 0.1f * p), 0.1f, Ease.OutQuad));

            for (int i = 0; i < 6; i++)
            {
                if (i == 0)
                    s.Join(AngleTo(a, 0.1f, Ease.InOutSine));
                else
                    s.Append(AngleTo(i % 2 == 0 ? a : -a, 0.1f, Ease.InOutSine));
            }

            return s
                .Append(ScaleTo(_restScale, 0.3f, Ease.OutQuad))
                .Join(AngleTo(0f, 0.3f, Ease.OutQuad));
        }

        private Tween Attention(float p)
        {
            float a = 7f * p;
            return DOTween.Sequence()
                .Append(AngleTo(a, 0.15f, Ease.OutSine))
                .Append(AngleTo(-a, 0.3f, Ease.InOutSine))
                .Append(AngleTo(0f, 0.15f, Ease.InSine))
                .Append(Rect.DOPunchScale(Flat(_restScale) * (0.12f * p), duration * 0.4f, 5, 0.7f));
        }

        private Tween Wobble(float p)
        {
            float a = 10f * p;
            return DOTween.Sequence()
                .Append(AngleTo(a, 0.2f, Ease.OutSine))
                .Append(AngleTo(-a * 0.6f, 0.3f, Ease.InOutSine))
                .Append(AngleTo(a * 0.3f, 0.25f, Ease.InOutSine))
                .Append(AngleTo(0f, 0.25f, Ease.InOutSine));
        }

        private Tween Shake(float p) =>
            Rect.DOShakeAnchorPos(duration, 12f * p, 18, 90f, false, true, ShakeRandomnessMode.Harmonic);

        private Tween ShakeRotation(float p) =>
            Rect.DOShakeRotation(duration, new Vector3(0f, 0f, 12f * p), 18, 90f, true, ShakeRandomnessMode.Harmonic);

        private Tween Bounce(float p) =>
            DOTween.Sequence()
                .Append(MoveTo(Vector2.up * (30f * p), 0.35f, Ease.OutQuad))
                .Append(MoveTo(Vector2.zero, 0.3f, Ease.InQuad))
                .Append(ScaleTo(Scale(1f + 0.12f * p, 1f - 0.12f * p), 0.1f, Ease.OutQuad))
                .Append(ScaleTo(_restScale, 0.25f, Ease.OutBack));

        private Tween JellyBounce(float p) =>
            DOTween.Sequence()
                .Append(ScaleTo(Scale(1f + 0.25f * p, 1f - 0.2f * p), 0.15f, Ease.OutQuad))
                .Append(MoveTo(Vector2.up * (30f * p), 0.3f, Ease.OutQuad))
                .Join(ScaleTo(Scale(1f - 0.12f * p, 1f + 0.2f * p), 0.2f, Ease.OutQuad))
                .Append(MoveTo(Vector2.zero, 0.25f, Ease.InQuad))
                .Join(ScaleTo(_restScale, 0.25f, Ease.InOutSine))
                .Append(ScaleTo(Scale(1f + 0.2f * p, 1f - 0.15f * p), 0.1f, Ease.OutQuad))
                .Append(ElasticTo(_restScale, 0.2f));

        private Tween Flip() =>
            Rect.DOLocalRotate(new Vector3(0f, 360f, 0f), duration, RotateMode.LocalAxisAdd)
                .SetEase(Ease.InOutSine);

        private Tween Pulse(float p) =>
            DOTween.Sequence()
                .Append(ScaleTo(Scale(1f + 0.08f * p), 0.5f, Ease.InOutSine))
                .Append(ScaleTo(_restScale, 0.5f, Ease.InOutSine));

        private Tween Breathing(float p) =>
            DOTween.Sequence()
                .Append(ScaleTo(Scale(1f + 0.05f * p, 1f - 0.03f * p), 0.5f, Ease.InOutSine))
                .Append(ScaleTo(_restScale, 0.5f, Ease.InOutSine));

        private Tween Heartbeat(float p) =>
            DOTween.Sequence()
                .Append(ScaleTo(Scale(1f + 0.12f * p), 0.15f, Ease.OutSine))
                .Append(ScaleTo(_restScale, 0.12f, Ease.InSine))
                .AppendInterval(duration * 0.06f)
                .Append(ScaleTo(Scale(1f + 0.08f * p), 0.13f, Ease.OutSine))
                .Append(ScaleTo(_restScale, 0.14f, Ease.InSine))
                .AppendInterval(duration * 0.4f);

        private Tween Float(float p) =>
            DOTween.Sequence()
                .Append(MoveTo(Vector2.up * (15f * p), 0.5f, Ease.InOutSine))
                .Append(MoveTo(Vector2.zero, 0.5f, Ease.InOutSine));

        private Tween Swing(float p)
        {
            float a = 12f * p;
            return DOTween.Sequence()
                .Append(AngleTo(a, 0.25f, Ease.OutSine))
                .Append(AngleTo(-a, 0.5f, Ease.InOutSine))
                .Append(AngleTo(0f, 0.25f, Ease.InSine));
        }

        private Tween Spin(float p) =>
            Rect.DOLocalRotate(new Vector3(0f, 0f, -360f * Mathf.Max(1f, Mathf.Round(p))), duration, RotateMode.LocalAxisAdd)
                .SetEase(loop ? Ease.Linear : ease);

        private Tween Flame(float p)
        {
            float s = 0.1f * p;
            float r = 7f * p;
            Vector2 up = Vector2.up * (5f * p);
            const float t1 = 0.3f;
            const float t2 = 0.35f;
            const float t3 = 0.35f;

            return DOTween.Sequence()
                .Append(ScaleTo(Scale(1f - s, 1f + s * 1.6f), t1, Ease.InOutSine))
                .Join(AngleTo(r, t1, Ease.InOutSine))
                .Join(MoveTo(up, t1, Ease.InOutSine))
                .Append(ScaleTo(Scale(1f + s, 1f - s), t2, Ease.InOutSine))
                .Join(AngleTo(-r, t2, Ease.InOutSine))
                .Join(MoveTo(-up * 0.3f, t2, Ease.InOutSine))
                .Append(ScaleTo(_restScale, t3, Ease.InOutSine))
                .Join(AngleTo(0f, t3, Ease.InOutSine))
                .Join(MoveTo(Vector2.zero, t3, Ease.InOutSine));
        }

        private Tween Blink(float p)
        {
            if (!HasCanvasGroup)
                return DOTween.Sequence().AppendInterval(duration);

            float low = _restAlpha * Mathf.Clamp01(1f - 0.6f * p);
            return DOTween.Sequence()
                .Append(canvasGroup.DOFade(low, duration * 0.5f).SetEase(Ease.InOutSine))
                .Append(canvasGroup.DOFade(_restAlpha, duration * 0.5f).SetEase(Ease.InOutSine));
        }

        private void JoinFadeIn(Sequence s, float t, Ease e)
        {
            if (!HasCanvasGroup)
                return;

            canvasGroup.alpha = 0f;
            s.Join(canvasGroup.DOFade(_restAlpha, duration * t).SetEase(e));
        }

        private Tween ScaleTo(Vector3 target, float t, Ease e, float overshoot = 1.70158f) =>
            Rect.DOScale(target, duration * t).SetEase(e, overshoot);

        private Tween ElasticTo(Vector3 target, float t) =>
            Rect.DOScale(target, duration * t).SetEase(Ease.OutElastic, 1f, duration * t * 0.45f);

        private Tween AngleTo(float z, float t, Ease e) =>
            Rect.DOLocalRotateQuaternion(_restRotation * Quaternion.Euler(0f, 0f, z), duration * t).SetEase(e);

        private Tween MoveTo(Vector2 offset, float t, Ease e) =>
            Rect.DOAnchorPos(_restPosition + offset, duration * t).SetEase(e);

        private Vector3 Scale(float uniform) => Scale(uniform, uniform);

        private Vector3 Scale(float x, float y) =>
            new Vector3(_restScale.x * x, _restScale.y * y, _restScale.z);

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, v.y, 0f);

        private Vector2 DirectionVector
        {
            get
            {
                switch (direction)
                {
                    case UIAnimDirection.Up: return Vector2.up;
                    case UIAnimDirection.Down: return Vector2.down;
                    case UIAnimDirection.Left: return Vector2.left;
                    case UIAnimDirection.Right: return Vector2.right;
                    default: throw new System.ArgumentOutOfRangeException(nameof(direction), direction, null);
                }
            }
        }

        private static bool IsOneWay(UIAnimType type) =>
            type == UIAnimType.Scale || type == UIAnimType.Rotate || type == UIAnimType.Move;

        private static bool MovesPosition(UIAnimType type) =>
            type == UIAnimType.Move || type == UIAnimType.SlideIn || type == UIAnimType.Drop ||
            type == UIAnimType.Bounce || type == UIAnimType.JellyBounce || type == UIAnimType.Float ||
            type == UIAnimType.Shake || type == UIAnimType.Flame || type == UIAnimType.FlameFlicker;

        private bool UsesStrength =>
            animType != UIAnimType.Move && animType != UIAnimType.SlideIn && animType != UIAnimType.Flip;

        private bool UsesDistance =>
            animType == UIAnimType.Move || animType == UIAnimType.SlideIn || animType == UIAnimType.Drop;

        private bool UsesDirection =>
            animType == UIAnimType.Move || animType == UIAnimType.SlideIn;

        private bool UsesEase =>
            animType == UIAnimType.Scale || animType == UIAnimType.Rotate || animType == UIAnimType.Move ||
            animType == UIAnimType.Spin || animType == UIAnimType.FadeIn || animType == UIAnimType.SlideIn;

        private bool UsesAlpha =>
            animType == UIAnimType.FadeIn || animType == UIAnimType.Blink ||
            animType == UIAnimType.SlideIn || animType == UIAnimType.Drop;

        private bool IsMissingRequiredCanvasGroup =>
            (animType == UIAnimType.FadeIn || animType == UIAnimType.Blink) && !HasCanvasGroup;

        #endregion

        #region Editor

#if UNITY_EDITOR
        private double _lastTickTime;
        private bool _refreshQueued;

        private void OnValidate()
        {
            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();

            if (Application.isPlaying ? !IsPlaying : !livePreview)
                return;

            if (_refreshQueued)
                return;

            _refreshQueued = true;
            EditorApplication.delayCall += RefreshAfterValidate;
        }

        private void RefreshAfterValidate()
        {
            _refreshQueued = false;

            if (this == null || !isActiveAndEnabled)
                return;

            Play();
        }

        private void StartEditorTicker()
        {
            _lastTickTime = EditorApplication.timeSinceStartup;
            EditorApplication.update -= EditorTick;
            EditorApplication.update += EditorTick;
        }

        private void StopEditorTicker() => EditorApplication.update -= EditorTick;

        private void EditorTick()
        {
            if (this == null || _root == null || !_root.IsActive())
            {
                StopEditorTicker();
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            float dt = (float)(now - _lastTickTime);
            _lastTickTime = now;

            _root.ManualUpdate(dt, dt);
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private void ApplyRecommendedSettings()
        {
            switch (animType)
            {
                case UIAnimType.Pop: Recommend(0.4f, false, ease); break;
                case UIAnimType.FadeIn: Recommend(0.35f, false, Ease.OutQuad); break;
                case UIAnimType.SlideIn: Recommend(0.45f, false, Ease.OutBack); break;
                case UIAnimType.Drop: Recommend(0.6f, false, ease); break;

                case UIAnimType.Pulse: Recommend(1.2f, true, ease); break;
                case UIAnimType.Breathing: Recommend(2f, true, ease); break;
                case UIAnimType.Heartbeat: Recommend(1.2f, true, ease); break;
                case UIAnimType.Float: Recommend(2f, true, ease); break;
                case UIAnimType.Swing: Recommend(1.6f, true, ease); break;
                case UIAnimType.Spin: Recommend(2f, true, Ease.Linear); break;
                case UIAnimType.Flame: Recommend(0.9f, true, ease); break;
                case UIAnimType.FlameFlicker: Recommend(0.45f, true, ease); break;
                case UIAnimType.Blink: Recommend(1f, true, ease); break;

                case UIAnimType.Scale:
                case UIAnimType.Rotate:
                case UIAnimType.Move: Recommend(0.4f, false, Ease.InOutSine); break;

                case UIAnimType.Tada:
                case UIAnimType.Impact:
                case UIAnimType.SquashStretch:
                case UIAnimType.JellyBounce: Recommend(0.8f, false, ease); break;

                default: Recommend(0.5f, false, ease); break;
            }
        }

        private void Recommend(float recommendedDuration, bool recommendedLoop, Ease recommendedEase)
        {
            duration = recommendedDuration;
            loop = recommendedLoop;
            ease = recommendedEase;
        }

        private static IEnumerable<ValueDropdownItem<UIAnimType>> AnimTypeOptions() => new ValueDropdownList<UIAnimType>
        {
            { "Xuất hiện/Pop", UIAnimType.Pop },
            { "Xuất hiện/Fade In", UIAnimType.FadeIn },
            { "Xuất hiện/Slide In", UIAnimType.SlideIn },
            { "Xuất hiện/Drop", UIAnimType.Drop },

            { "Nhấn mạnh/Punch Scale", UIAnimType.PunchScale },
            { "Nhấn mạnh/Boing", UIAnimType.Boing },
            { "Nhấn mạnh/Jelly", UIAnimType.Jelly },
            { "Nhấn mạnh/Squash Stretch", UIAnimType.SquashStretch },
            { "Nhấn mạnh/Squeeze", UIAnimType.Squeeze },
            { "Nhấn mạnh/Impact", UIAnimType.Impact },
            { "Nhấn mạnh/Tada", UIAnimType.Tada },
            { "Nhấn mạnh/Attention", UIAnimType.Attention },
            { "Nhấn mạnh/Wobble", UIAnimType.Wobble },
            { "Nhấn mạnh/Shake", UIAnimType.Shake },
            { "Nhấn mạnh/Shake Rotation", UIAnimType.ShakeRotation },
            { "Nhấn mạnh/Bounce", UIAnimType.Bounce },
            { "Nhấn mạnh/Jelly Bounce", UIAnimType.JellyBounce },
            { "Nhấn mạnh/Flip", UIAnimType.Flip },

            { "Lặp idle/Pulse", UIAnimType.Pulse },
            { "Lặp idle/Breathing", UIAnimType.Breathing },
            { "Lặp idle/Heartbeat", UIAnimType.Heartbeat },
            { "Lặp idle/Float", UIAnimType.Float },
            { "Lặp idle/Swing", UIAnimType.Swing },
            { "Lặp idle/Spin", UIAnimType.Spin },
            { "Lặp idle/Flame", UIAnimType.Flame },
            { "Lặp idle/Flame Flicker", UIAnimType.FlameFlicker },
            { "Lặp idle/Blink", UIAnimType.Blink },

            { "Biến đổi/Scale", UIAnimType.Scale },
            { "Biến đổi/Rotate", UIAnimType.Rotate },
            { "Biến đổi/Move", UIAnimType.Move },
        };

        private string AnimDescription
        {
            get
            {
                switch (animType)
                {
                    case UIAnimType.Pop: return "Phóng từ 0 lên kích thước gốc, nảy nhẹ. Strength = độ nảy.";
                    case UIAnimType.FadeIn: return "Hiện dần alpha 0 → gốc kèm phóng nhẹ. Cần CanvasGroup.";
                    case UIAnimType.SlideIn: return "Trượt vào từ hướng đã chọn, cách Distance px. Có CanvasGroup thì fade kèm.";
                    case UIAnimType.Drop: return "Rơi từ trên xuống (Distance px), chạm đất bẹp rồi nảy về.";
                    case UIAnimType.PunchScale: return "Phồng lên rồi rung về, dùng cho click/nhận thưởng.";
                    case UIAnimType.Boing: return "Phồng nhanh rồi đàn hồi về.";
                    case UIAnimType.Jelly: return "Rung kiểu thạch: bè ngang ↔ dài dọc, tắt dần.";
                    case UIAnimType.SquashStretch: return "Bẹp → giãn → đàn hồi về.";
                    case UIAnimType.Squeeze: return "Bóp hẹp ngang, dài dọc rồi rung về.";
                    case UIAnimType.Impact: return "Bị đập: bẹp mạnh kèm lắc xoay rồi đàn hồi.";
                    case UIAnimType.Tada: return "Thu nhỏ, phóng to và lắc trái phải (kiểu 'Tada!').";
                    case UIAnimType.Attention: return "Lắc trái phải rồi phồng nhẹ, gợi ý bấm.";
                    case UIAnimType.Wobble: return "Lắc xoay tắt dần.";
                    case UIAnimType.Shake: return "Rung vị trí, tắt dần. Dùng cho lỗi/không đủ tiền.";
                    case UIAnimType.ShakeRotation: return "Rung góc xoay quanh trục Z, tắt dần.";
                    case UIAnimType.Bounce: return "Nhảy lên, rơi xuống, bẹp khi chạm đất.";
                    case UIAnimType.JellyBounce: return "Lấy đà bẹp, nhảy lên giãn dài, chạm đất bẹp rồi đàn hồi.";
                    case UIAnimType.Flip: return "Lật một vòng quanh trục Y như đồng xu.";
                    case UIAnimType.Pulse: return "Phóng to/thu nhỏ đều, mượt. Nên bật Loop.";
                    case UIAnimType.Breathing: return "Thở: bè ngang nhẹ rồi về. Nên bật Loop.";
                    case UIAnimType.Heartbeat: return "Nhịp tim 2 nhịp rồi nghỉ. Nên bật Loop.";
                    case UIAnimType.Float: return "Lơ lửng lên xuống. Nên bật Loop.";
                    case UIAnimType.Swing: return "Đung đưa như con lắc. Nên bật Loop.";
                    case UIAnimType.Spin: return "Quay tròn theo chiều kim đồng hồ. Strength = số vòng mỗi chu kỳ.";
                    case UIAnimType.Flame: return "Ngọn lửa: giãn, lệch, nhấp nhô. Nên bật Loop.";
                    case UIAnimType.FlameFlicker: return "Lửa lập loè nhanh, nhỏ hơn Flame. Nên bật Loop.";
                    case UIAnimType.Blink: return "Nhấp nháy alpha. Cần CanvasGroup. Nên bật Loop.";
                    case UIAnimType.Scale: return "Phóng tới kích thước mới và giữ. Bật Loop để đi về.";
                    case UIAnimType.Rotate: return "Xoay tới góc mới và giữ. Bật Loop để đi về.";
                    case UIAnimType.Move: return "Dời Distance px theo hướng và giữ. Bật Loop để đi về.";
                    default: return animType.ToString();
                }
            }
        }
#endif

        #endregion
    }
}
