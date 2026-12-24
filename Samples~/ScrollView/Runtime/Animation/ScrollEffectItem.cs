using System;
using UnityEngine;

namespace Vtcong.Scroll
{
    // đồng hồ của một lần hiện hoặc biến mất
    internal struct ScrollTrack
    {
        public ItemEffect effect;
        public ScrollEase ease;
        public float distance;
        public float duration;
        public float time;
        public float rate;
        public bool running;

        // bắt đầu chuyển động, trễ một khoảng tính bằng giây
        internal static ScrollTrack Begin(ItemMotion motion, float delay)
        {
            return new ScrollTrack
            {
                effect = motion.effect,
                ease = motion.ease,
                distance = motion.distance,
                duration = Mathf.Max(0f, motion.duration),
                time = -Mathf.Max(0f, delay),
                rate = 1f,
                running = true
            };
        }

        // tiến độ thời gian 0..1, đang trễ thì là 0
        internal float Progress
        {
            get
            {
                if (time < 0f) return 0f;
                return duration <= 0f ? 1f : Mathf.Clamp01(time / duration);
            }
        }

        internal bool IsOver => time >= duration;

        // cộng thêm thời gian, chưa kiểm tra xong hay chưa
        internal void Advance(float dt) => time += dt * rate;

        // bỏ trễ và chạy nhanh lên để xong trong khoảng cho trước
        internal void Rush(float maxTime)
        {
            if (!running) return;
            if (time < 0f) time = 0f;
            float left = duration - time;
            if (left > maxTime * rate) rate = left / maxTime;
        }
    }

    // các item đang chạy hiệu ứng xóa của cùng một lệnh, đủ hết mới gọi onDone
    internal sealed class ScrollRemoveGroup
    {
        public Action onDone;
        public int waiting;
        public bool queued;
        public bool fired;
    }

    // một node bị hiệu ứng tác động, nhớ trạng thái gốc để trả lại đúng tuyệt đối
    internal sealed class ScrollEffectNode
    {
        readonly RectTransform _node;
        readonly bool _fadeOnly;
        readonly Vector2 _position;
        readonly Vector3 _scale;
        readonly Quaternion _rotation;
        CanvasGroup _group;
        float _alpha = 1f;
        bool _moved;
        ScrollPose _last = ScrollPose.Identity;

        // nhớ trạng thái gốc, fadeOnly dùng cho root vì vị trí root thuộc về lõi
        internal ScrollEffectNode(RectTransform node, bool fadeOnly)
        {
            _node = node;
            _fadeOnly = fadeOnly;
            _position = node.anchoredPosition;
            _scale = node.localScale;
            _rotation = node.localRotation;
            if (node.TryGetComponent(out _group)) _alpha = _group.alpha;
        }

        // ghi độ lệch xuống node, giống lần trước thì bỏ qua
        internal void Write(in ScrollPose pose)
        {
            if (!_node) return;
            if (!_fadeOnly && !ScrollPose.SameTransform(pose, _last)) WriteTransform(pose);
            if (pose.alpha != _last.alpha) WriteAlpha(pose.alpha);
            _last = pose;
        }

        // đặt vị trí, scale, góc; về đúng chỗ thì trả lại số gốc
        void WriteTransform(in ScrollPose pose)
        {
            if (pose.IsStill)
            {
                if (!_moved) return;
                _moved = false;
                _node.anchoredPosition = _position;
                _node.localScale = _scale;
                _node.localRotation = _rotation;
                return;
            }

            _moved = true;
            _node.anchoredPosition = _position + pose.offset;
            // scale âm sẽ lật ngược hình khi đường cong vượt đà
            _node.localScale = new Vector3(_scale.x * Mathf.Max(0f, pose.scale.x), _scale.y * Mathf.Max(0f, pose.scale.y), _scale.z);
            _node.localRotation = pose.euler == Vector3.zero ? _rotation : _rotation * Quaternion.Euler(pose.euler);
        }

        // đặt độ mờ, chỉ thêm CanvasGroup khi thật sự cần
        void WriteAlpha(float alpha)
        {
            if (!_group && !_node.TryGetComponent(out _group)) _group = _node.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = alpha >= 1f ? _alpha : _alpha * alpha;
        }
    }

    // trạng thái hiệu ứng của một root, giữ lại suốt đời root để không phải tìm node con lần nữa
    internal sealed class ScrollEffectItem
    {
        const float PressDownTime = 0.08f;
        const float PressUpTime = 0.14f;

        public readonly RectTransform root;
        public int index;
        public int liveSlot = -1;

        // hiện ra: mở danh sách, cuộn tới hoặc được chèn; chỉ có một cái tại một thời điểm
        public ScrollTrack appear;
        public bool waitingIntro;

        // biến mất, chỉ có khi group khác null
        public ScrollTrack remove;
        public ScrollRemoveGroup group;
        public int ticksAfterFired;

        Vector2 _moveFrom;
        float _moveTime;
        float _moveDuration;
        ScrollEase _moveEase;

        float _pressFrom = 1f;
        float _pressTo = 1f;
        float _pressTime;
        float _pressDuration;

        readonly ScrollEffectNode _fx;
        readonly ScrollEffectNode _content;
        readonly ScrollEffectNode _rootFade;

        // tìm node con Fx và Content, không có cả hai thì chỉ làm mờ root
        internal ScrollEffectItem(RectTransform root)
        {
            this.root = root;
            RectTransform fx = root.Find("Fx") as RectTransform;
            RectTransform content = (fx ? fx.Find("Content") : root.Find("Content")) as RectTransform;
            if (fx) _fx = new ScrollEffectNode(fx, false);
            if (content) _content = new ScrollEffectNode(content, false);
            if (!fx && !content) _rootFade = new ScrollEffectNode(root, true);
        }

        internal bool IsMoving => _moveDuration > 0f;

        // độ lệch hiện tại của kênh khép chỗ
        internal Vector2 MoveOffset
        {
            get
            {
                if (_moveDuration <= 0f) return Vector2.zero;
                return _moveFrom * (1f - ScrollEasing.Evaluate(_moveEase, _moveTime / _moveDuration));
            }
        }

        // trượt từ độ lệch cho trước về đúng chỗ
        internal void BeginMove(Vector2 from, float duration, ScrollEase ease)
        {
            _moveFrom = from;
            _moveTime = 0f;
            _moveDuration = duration;
            _moveEase = ease;
        }

        // dừng khép chỗ, coi như đã tới nơi
        internal void StopMove() => _moveDuration = 0f;

        // bỏ hiệu ứng hiện ra, item hiện đầy đủ
        internal void StopAppear()
        {
            appear = default;
            waitingIntro = false;
        }

        // nhấn xuống hoặc nhả ra, đi tiếp từ độ lớn đang có
        internal void SetPress(float scale)
        {
            _pressFrom = PressScale();
            _pressTo = scale;
            _pressTime = 0f;
            _pressDuration = scale < 1f ? PressDownTime : PressUpTime;
        }

        // bỏ trạng thái nhấn ngay lập tức
        internal void StopPress()
        {
            _pressFrom = 1f;
            _pressTo = 1f;
            _pressDuration = 0f;
        }

        // độ lớn hiện tại của kênh nhấn, nhả ra thì nảy nhẹ
        float PressScale()
        {
            if (_pressDuration <= 0f) return _pressTo;
            ScrollEase ease = _pressTo < 1f ? ScrollEase.OutQuad : ScrollEase.OutBack;
            return Mathf.LerpUnclamped(_pressFrom, _pressTo, ScrollEasing.Evaluate(ease, _pressTime / _pressDuration));
        }

        // chạy tới các kênh hiện ra, khép chỗ và nhấn; kênh xóa do ScrollEffects quản lý
        internal void Advance(float dt)
        {
            if (appear.running && !waitingIntro)
            {
                appear.Advance(dt);
                if (appear.IsOver) StopAppear();
            }
            if (_moveDuration > 0f)
            {
                _moveTime += dt;
                if (_moveTime >= _moveDuration) StopMove();
            }
            if (_pressDuration > 0f)
            {
                _pressTime += dt;
                if (_pressTime >= _pressDuration) _pressDuration = 0f;
            }
        }

        // gộp mọi kênh rồi ghi xuống node con
        internal void Apply(in ScrollPose position, bool vertical)
        {
            ScrollPose pose = ScrollPose.Identity;
            bool odd = (index & 1) != 0;
            if (appear.running) pose = ScrollPoseMath.Item(appear.effect, appear.ease, appear.distance, appear.Progress, false, odd, vertical);
            if (group != null) pose = ScrollPose.Combine(pose, ScrollPoseMath.Item(remove.effect, remove.ease, remove.distance, remove.Progress, true, odd, vertical));
            pose.offset += MoveOffset;
            pose.scale *= PressScale();

            if (_rootFade != null)
            {
                pose.alpha *= position.alpha;
                _rootFade.Write(pose);
            }
            else if (_fx == null) _content.Write(ScrollPose.Combine(pose, position));
            else if (_content == null) _fx.Write(ScrollPose.Combine(pose, position));
            else
            {
                _fx.Write(position);
                _content.Write(pose);
            }
        }

        // trả node con về trạng thái gốc và quên mọi kênh, nhóm xóa phải được gỡ trước
        internal void ResetAll()
        {
            StopAppear();
            StopMove();
            StopPress();
            Apply(ScrollPose.Identity, true);
        }
    }
}
