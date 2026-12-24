using UnityEngine;

namespace Vtcong.Scroll
{
    // hút item gần nhất vào điểm snap khi danh sách đi chậm lại, và lật trang
    internal sealed class ScrollSnap
    {
        private const float FinishDistance = 0.01f;
        private const float MaxVelocity = 145f;
        private const float PageVelocity = 50f;
        private const float FarSpeed = 3400f;
        private const float EdgeTolerance = 3f;

        private enum State { Idle, Moving, Finished }

        private readonly ScrollEngine _engine;
        private readonly LoopScroll _host;
        private readonly float _smooth;
        private readonly bool _isPaging;

        private State _state;
        private int _target = ScrollEngine.NoIndex;
        // đích do SnapTo chỉ định, không đổi theo item gần nhất
        private bool _isForced;
        // đích chưa dựng: chạy đều tới gần rồi mới hãm
        private bool _isFar;
        private Vector2 _direction;
        private float _distance;
        private float _moved;
        private float _speed;
        private int _lastFinished = ScrollEngine.NoIndex;
        private int _finishedIndex = ScrollEngine.NoIndex;

        public int Nearest { get; private set; } = ScrollEngine.NoIndex;

        // đọc cấu hình snap
        public ScrollSnap(ScrollEngine engine, LoopScroll host)
        {
            _engine = engine;
            _host = host;
            _smooth = Mathf.Max(host.SnapSmooth, 0.0001f);
            _isPaging = host.IsPaging;
        }

        // bỏ đích đang chạy
        public void Clear()
        {
            _state = State.Idle;
            _target = ScrollEngine.NoIndex;
            _lastFinished = ScrollEngine.NoIndex;
            _isForced = false;
            _isFar = false;
            _distance = 0f;
            _moved = 0f;
        }

        // chạy tới item chỉ định từ frame kế tiếp
        public void SnapTo(int index)
        {
            Clear();
            _target = index;
            _isForced = true;
        }

        // đích đi theo dữ liệu khi chèn hoặc xóa
        public void Shift(ScrollEdit edit)
        {
            if (_target != ScrollEngine.NoIndex)
            {
                _target = edit.Shift(_target);
            }
            if (_lastFinished != ScrollEngine.NoIndex)
            {
                _lastFinished = edit.Shift(_lastFinished);
            }
            _state = State.Idle;
        }

        // đang đứng yên thì kiểm tra lại chỗ đứng
        public void RequestCheck()
        {
            if (_state != State.Finished) return;
            _state = State.Idle;
        }

        // nhả tay khi lật trang: vuốt theo chiều nào thì sang trang chiều đó
        public void OnReleased(Vector2 velocity)
        {
            if (!_isPaging) return;
            int nearest = _engine.FindNearestSnap();
            if (nearest == ScrollEngine.NoIndex) return;

            float speed = Vector2.Dot(velocity, _engine.Forward);
            float offset = Vector2.Dot(_engine.GetSnapOffset(nearest, out bool _), _engine.Forward);
            int step = 0;
            if (speed > PageVelocity && offset <= 0f)
            {
                step = 1;
            }
            else if (speed < -PageVelocity && offset >= 0f)
            {
                step = -1;
            }
            _host.ScrollRect.StopMovement();
            SnapTo(_engine.GetNextSnap(nearest, step));
        }

        // lấy item vừa snap xong, chỉ báo một lần
        public bool TryTakeFinished(out int index)
        {
            index = _finishedIndex;
            _finishedIndex = ScrollEngine.NoIndex;
            return index != ScrollEngine.NoIndex;
        }

        // việc mỗi frame: tìm item gần nhất, chọn đích rồi đi tiếp
        public void Tick(float deltaTime)
        {
            Nearest = _engine.FindNearestSnap();
            if (!CanSnap())
            {
                Clear();
                return;
            }
            PickTarget();
            if (_state != State.Moving) return;
            Move(deltaTime);
        }

        // đang kéo, đang trôi nhanh hoặc ngoài giới hạn thì chưa snap
        private bool CanSnap()
        {
            if (Nearest == ScrollEngine.NoIndex || _host.IsDragging || _engine.IsTweening || _host.IsScrollbarPressed || !_engine.CanScroll) return false;
            Vector2 velocity = _host.ScrollRect.velocity;
            float limit = _isPaging ? float.PositiveInfinity : MaxVelocity;
            if (Mathf.Abs(velocity.x) > limit || Mathf.Abs(velocity.y) > limit) return false;
            return _engine.IsInside(EdgeTolerance);
        }

        // chọn item để đi tới
        private void PickTarget()
        {
            if (_state == State.Finished)
            {
                if (_target == Nearest) return;
                _state = State.Idle;
            }
            if (_state == State.Moving)
            {
                if (_isFar)
                {
                    Aim();
                    return;
                }
                if (_isForced || _target == Nearest) return;
            }

            if (!_isForced)
            {
                _target = Nearest;
            }
            Aim();
            // đã đứng đúng chỗ từ trước thì không báo lại
            if (_distance >= FinishDistance || _target != _lastFinished) return;
            _state = State.Finished;
        }

        // đo quãng còn phải đi tới đích
        private void Aim()
        {
            Vector2 offset = _engine.GetSnapOffset(_target, out bool isExact);
            _isFar = !isExact;
            _distance = offset.magnitude;
            Vector2 direction = _distance > 0f ? offset / _distance : Vector2.zero;
            // đổi chiều thì bỏ đà cũ
            if (Vector2.Dot(direction, _direction) < 0f)
            {
                _speed = 0f;
            }
            _direction = direction;
            _moved = 0f;
            _state = State.Moving;
        }

        // đi tiếp quãng của frame này
        private void Move(float deltaTime)
        {
            _host.ScrollRect.StopMovement();
            float old = _moved;
            if (_isFar)
            {
                _speed = FarSpeed;
                _moved = Mathf.MoveTowards(_moved, _distance, FarSpeed * deltaTime);
            }
            else
            {
                _moved = Mathf.SmoothDamp(_moved, _distance, ref _speed, _smooth, Mathf.Infinity, deltaTime);
            }

            if (Mathf.Abs(_distance - _moved) >= FinishDistance || (_isFar && _distance >= FinishDistance))
            {
                _engine.MoveContent((_moved - old) * _direction);
                return;
            }

            _engine.MoveContent((_distance - old) * _direction);
            _state = State.Finished;
            _speed = 0f;
            _finishedIndex = _target;
            _lastFinished = _target;
            // item ở mép không vào được điểm snap: coi như đứng yên tại đây
            _target = _engine.FindNearestSnap();
            _isForced = false;
        }
    }
}
