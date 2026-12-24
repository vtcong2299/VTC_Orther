using UnityEngine;

namespace Vtcong.Scroll
{
    // phần chung của List và Staggered: cuộn trên một trục, vị trí tính bằng khoảng cách từ đầu danh sách
    internal abstract class LinearEngine : ScrollEngine
    {
        private const float ClampTolerance = 0.01f;
        private const int MaxClamp = 32;

        public readonly ScrollAxis Axis;
        public readonly float KeepDistance;
        public readonly float CreateDistance;

        public override bool IsVertical => Axis.IsVertical;

        public override Vector2 Forward => Axis.Make(-Axis.Sign, 0f);

        public override bool CanScroll => Axis.SizeOf(Content) > ViewSize;

        // chiều dài khung nhìn trên trục cuộn
        public float ViewSize => Axis.SizeOf(Viewport);

        // quãng đã cuộn tính từ đầu danh sách
        public float Scroll
        {
            get => ToScroll(Content.anchoredPosition);
            set => Content.anchoredPosition = ToContent(value);
        }

        // danh sách vòng vô tận
        public virtual bool IsEndless => false;

        // đang kéo tay thì không thu hồi item, kể cả item đang bị giữ
        public bool IsHoldingItems => Host.IsDragging;

        // chuẩn bị content và trục cuộn
        protected LinearEngine(LoopScroll host) : base(host)
        {
            Axis = new ScrollAxis(host.Direction);
            CreateDistance = Mathf.Max(host.CreateDistance, 0f);
            KeepDistance = Mathf.Max(host.KeepDistance, CreateDistance);
            Axis.AnchorMain(Content);
        }

        // kích thước ước lượng của item chưa đo, gồm cả khoảng cách
        protected float GetEstimatedSize()
        {
            float size = Host.DefaultItemSize;
            if (size <= 0f && Host.FirstPrefab)
            {
                size = Axis.SizeOf(Host.FirstPrefab);
            }
            return Mathf.Max(size, 1f) + Host.FirstSpacing;
        }

        // đặt neo cho item mới
        public override void SetupItem(RectTransform rect) => Axis.AnchorMain(rect);

        // dựng item và đổ dữ liệu, lỗi thì null
        public ScrollItem CreateItem(int index) => Host.CreateItem(index);

        // một cột vừa đo lại item
        public virtual void OnMeasured(int index, float size, float spacing)
        {
        }

        // các item đang hiện của một cột bị đẩy đi một quãng
        public virtual void OnShifted(float delta)
        {
        }

        // danh sách item đang hiện của một cột vừa đổi
        public virtual void OnShownChanged()
        {
        }

        // kẹp quãng cuộn trong giới hạn
        public override Vector2 ClampPosition(Vector2 position)
        {
            float scroll = Mathf.Clamp(ToScroll(position), 0f, MaxScroll);
            return Axis.Make(-Axis.Sign * scroll, Axis.Cross(position));
        }

        // quãng cuộn tối đa
        protected float MaxScroll => Mathf.Max(Axis.SizeOf(Content) - ViewSize, 0f);

        // vị trí content ứng với quãng cuộn
        protected Vector2 ToContent(float scroll) => Axis.Make(-Axis.Sign * scroll, Axis.Cross(Content.anchoredPosition));

        // đặt chiều dài content khi có thay đổi
        protected void SetContentSize(float size)
        {
            size = Mathf.Max(size, 0f);
            if (Mathf.Approximately(Axis.SizeOf(Content), size)) return;
            Axis.SetMainSize(Content, size);
        }

        // cuộn quá giới hạn thì kéo về rồi dựng lại, đang kéo tay thì để ScrollRect tự lo
        protected void ClampAndLayout(bool isAllowPull)
        {
            Layout();
            if (Host.IsDragging) return;
            // không có bảng kích thước thì mỗi lần kéo về lại dựng thêm item phía trước, lặp tới khi đứng yên
            for (int i = 0; i < MaxClamp; ++i)
            {
                float scroll = Scroll;
                float clamped = Mathf.Clamp(scroll, isAllowPull ? Mathf.Min(scroll, 0f) : 0f, MaxScroll);
                if (Mathf.Abs(clamped - scroll) < ClampTolerance) return;
                Scroll = clamped;
                Layout();
            }
        }

        // khoảng từ mép đầu khung nhìn tới item theo cách căn
        protected float GetAlignGap(int index, float size, ScrollAlign align)
        {
            bool isFirst = index == 0 && !IsEndless;
            bool isLast = index == Count - 1 && !IsEndless;
            float space = ViewSize - size;
            float startGap = isFirst ? Host.StartPadding : 0f;
            switch (align)
            {
                case ScrollAlign.Start: return startGap;
                // item dài hơn khung nhìn thì ưu tiên thấy đầu item
                case ScrollAlign.Center: return Mathf.Max(space * 0.5f, startGap);
                case ScrollAlign.End: return Mathf.Max(isLast ? space - Host.EndPadding : space, startGap);
                default: throw new System.ArgumentOutOfRangeException(nameof(align), align, null);
            }
        }

        // quãng cuộn ứng với vị trí content
        private float ToScroll(Vector2 position) => -Axis.Sign * Axis.Main(position);
    }
}
