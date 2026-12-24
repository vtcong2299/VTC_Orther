using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Scroll
{
    // phần chung của ba kiểu sắp xếp: item đang hiện, cuộn mượt, snap, kẹp vị trí content
    internal abstract class ScrollEngine
    {
        public const int NoIndex = ItemPool.NoIndex;
        private const float SettleDistance = 0.5f;
        private const int MaxSettle = 3;
        // phần khung nhìn được phép lộ ra ngoài mép khi nảy
        private const float MaxOvershoot = 0.1f;

        protected readonly LoopScroll Host;
        protected readonly RectTransform Content;
        protected readonly RectTransform Viewport;
        protected readonly ScrollTween Tween = new ScrollTween();
        private Vector2 _lastViewSize;

        // null khi không bật snap hoặc kiểu sắp xếp không có snap
        protected ScrollSnap Snap { get; private set; }

        public int Count { get; protected set; }

        public abstract bool IsVertical { get; }

        // chiều content chạy khi cuộn về cuối danh sách
        public abstract Vector2 Forward { get; }

        // item đang hiện, xếp theo số thứ tự
        public abstract List<ScrollItem> Shown { get; }

        // item đầu tiên còn nhìn thấy, chưa có thì NoIndex
        public abstract int FirstVisibleIndex { get; }

        // content lớn hơn khung nhìn
        public abstract bool CanScroll { get; }

        // item đang nằm gần điểm snap nhất
        public int SnapIndex => Snap == null ? NoIndex : Snap.Nearest;

        // cuộn mượt đang chạy hay không
        public bool IsTweening => Tween.IsRunning;

        // nhớ các object của view
        protected ScrollEngine(LoopScroll host)
        {
            Host = host;
            Content = host.ScrollRect.content;
            Viewport = host.Viewport;
            _lastViewSize = Viewport.rect.size;
        }

        #region Kiểu sắp xếp tự viết

        // đặt neo và cỡ cho item vừa nhân bản
        public abstract void SetupItem(RectTransform rect);

        // đặt cỡ item trước mỗi lần đổ dữ liệu
        public virtual void PrepareItem(RectTransform rect)
        {
        }

        // thu hồi mọi item đang hiện
        public abstract void RecycleAll();

        // xóa mọi kích thước đã nhớ rồi nhận số lượng mới
        protected abstract void Restart(int count);

        // đổi số lượng và vẽ lại, giữ chỗ đang cuộn
        protected abstract void ResetInPlace(int count);

        // áp các lần sửa rồi vẽ tối đa một lượt
        protected abstract void OnEdits(List<ScrollEdit> edits, int newCount, bool isRedraw);

        // vẽ lại các item đang hiện, giữ chỗ đang cuộn
        public abstract void RedrawAll();

        // vẽ lại một item đang hiện
        public abstract void RedrawAt(int index);

        // nhảy tới item ngay trong lượt này
        protected abstract void JumpTo(int index, ScrollAlign align);

        // chỗ đứng khi vừa mở danh sách
        protected virtual void OpenAt(int index) => JumpTo(index, ScrollAlign.Start);

        // vị trí content khi item nằm đúng chỗ căn
        protected abstract Vector2 GetTargetPosition(int index, ScrollAlign align);

        // kẹp vị trí content trong giới hạn cuộn
        public abstract Vector2 ClampPosition(Vector2 position);

        // thu hồi item ra xa, dựng item vào gần
        protected abstract void Layout();

        // khung nhìn vừa đổi kích thước
        protected virtual void OnViewportResized()
        {
        }

        // chuẩn bị trước khi cuộn mượt tới item
        protected virtual void PrepareScroll(int index)
        {
        }

        // kiểu nảy được đi quá mép một chút, quá xa thì chỉ thấy khoảng trống
        protected virtual Vector2 LimitStep(Vector2 current, Vector2 next)
        {
            Vector2 inside = ClampPosition(next);
            Vector2 view = Viewport.rect.size;
            return inside + Vector2.ClampMagnitude(next - inside, (IsVertical ? view.y : view.x) * MaxOvershoot);
        }

        // item gần điểm snap nhất, không có thì NoIndex
        public virtual int FindNearestSnap() => NoIndex;

        // quãng content phải đi để item tới điểm snap; isExact false khi item chưa dựng
        public virtual Vector2 GetSnapOffset(int index, out bool isExact)
        {
            isExact = true;
            return Vector2.zero;
        }

        // item hoặc hàng kế tiếp khi lật trang
        public virtual int GetNextSnap(int index, int step) => index;

        #endregion

        #region LoopScroll gọi

        // hiện lần đầu, bắt đầu từ item cho trước
        public void Open(int count, int index)
        {
            Host.ScrollRect.StopMovement();
            Restart(count);
            if (count == 0) return;
            OpenAt(index);
        }

        // thay toàn bộ dữ liệu
        public void Reset(int count, bool isResetPosition)
        {
            Tween.Stop();
            Snap?.Clear();
            if (isResetPosition)
            {
                RecycleAll();
                Open(count, 0);
                return;
            }
            ResetInPlace(count);
        }

        // nhận các lần sửa, đích đang cuộn tới và đích snap đi theo dữ liệu
        public void ApplyEdits(List<ScrollEdit> edits, int newCount, bool isRedraw)
        {
            for (int i = 0; i < edits.Count; ++i)
            {
                Tween.Target = edits[i].Shift(Tween.Target);
                Snap?.Shift(edits[i]);
            }
            Tween.Target = Mathf.Clamp(Tween.Target, 0, Mathf.Max(newCount - 1, 0));
            OnEdits(edits, newCount, isRedraw);
        }

        // cuộn tới item, duration 0 là nhảy ngay
        public void ScrollTo(int index, ScrollAlign align, float duration, ScrollEase ease)
        {
            Host.ScrollRect.StopMovement();
            Snap?.Clear();
            if (duration <= 0f)
            {
                Tween.Stop();
                JumpTo(index, align);
                return;
            }
            PrepareScroll(index);
            Tween.Start(index, align, duration, ease);
        }

        // cuộn để item nằm đúng điểm snap, không bật snap thì đưa vào giữa
        public void SnapTo(int index)
        {
            if (Snap == null)
            {
                ScrollTo(index, ScrollAlign.Center, 0.25f, ScrollEase.OutCubic);
                return;
            }
            Tween.Stop();
            Host.ScrollRect.StopMovement();
            Snap.SnapTo(index);
        }

        // việc mỗi frame
        public void Tick(float deltaTime)
        {
            CheckViewport();
            if (Count == 0)
            {
                Tween.Stop();
                return;
            }

            Snap?.Tick(deltaTime);
            bool isTweening = Tween.IsRunning;
            if (isTweening)
            {
                // kiểu nảy ra ngoài mép làm ScrollRect sinh vận tốc kéo về, giữ lại sẽ trôi khỏi đích
                Host.ScrollRect.StopMovement();
                Vector2 current = Content.anchoredPosition;
                Vector2 next = Tween.Step(current, GetTargetPosition(Tween.Target, Tween.Align), deltaTime);
                Content.anchoredPosition = LimitStep(current, next);
            }
            Layout();
            if (isTweening && !Tween.IsRunning)
            {
                Settle();
            }
        }

        // ngón tay bắt đầu kéo: bỏ mọi chuyển động tự động
        public void OnDragStarted()
        {
            Tween.Stop();
            Snap?.Clear();
        }

        // ngón tay nhả ra
        public void OnDragReleased(Vector2 velocity) => Snap?.OnReleased(velocity);

        // snap lại nếu chỗ đứng đã đổi
        public void RequestSnapCheck() => Snap?.RequestCheck();

        // lấy item vừa snap xong, chỉ báo một lần
        public bool TryTakeSnapFinished(out int index)
        {
            index = NoIndex;
            return Snap != null && Snap.TryTakeFinished(out index);
        }

        // tạo lại phần snap theo cấu hình hiện tại
        public void SetupSnap() => Snap = Host.IsSnapEnabled && Host.Layout != ScrollLayout.Staggered ? new ScrollSnap(this, Host) : null;

        // tìm item đang hiện, không có thì null
        public ScrollItem FindShown(int index)
        {
            List<ScrollItem> shown = Shown;
            for (int i = 0; i < shown.Count; ++i)
            {
                if (shown[i].Index == index) return shown[i];
            }
            return null;
        }

        // dời content thêm một quãng, không ra khỏi giới hạn
        public virtual void MoveContent(Vector2 delta) => Content.anchoredPosition = ClampPosition(Content.anchoredPosition + delta);

        // content đang nằm trong giới hạn cuộn, cho lệch vài px
        public bool IsInside(float tolerance)
        {
            Vector2 position = Content.anchoredPosition;
            Vector2 offset = position - ClampPosition(position);
            return Mathf.Abs(offset.x) <= tolerance && Mathf.Abs(offset.y) <= tolerance;
        }

        #endregion

        // đổi số thứ tự của các item đang hiện theo lần sửa để pool trả lại đúng item cũ
        protected static void ShiftShown(List<ScrollItem> shown, List<ScrollEdit> edits)
        {
            for (int i = 0; i < shown.Count; ++i)
            {
                int index = ScrollEdit.MapForward(edits, shown[i].Index);
                shown[i].Index = index < 0 ? ItemPool.RemovedIndex : index;
            }
        }

        // cuộn mượt vừa xong: item quanh đích giờ đã có kích thước thật nên chỉnh lại cho khớp
        private void Settle()
        {
            if (FindShown(Tween.Target) == null)
            {
                JumpTo(Tween.Target, Tween.Align);
                return;
            }
            for (int i = 0; i < MaxSettle; ++i)
            {
                Vector2 target = GetTargetPosition(Tween.Target, Tween.Align);
                if ((target - Content.anchoredPosition).sqrMagnitude < SettleDistance * SettleDistance) return;
                Content.anchoredPosition = target;
                Layout();
            }
        }

        // phát hiện khung nhìn đổi kích thước
        private void CheckViewport()
        {
            Vector2 size = Viewport.rect.size;
            if (size == _lastViewSize) return;
            _lastViewSize = size;
            OnViewportResized();
            Snap?.RequestCheck();
        }
    }
}
