using UnityEngine;

namespace Vtcong.TouchInput
{
    public enum SwipeDirection { None, Up, Down, Left, Right }

    // dữ liệu của một lần chạm, từ lúc đặt ngón tới lúc nhấc ngón
    public class TouchFinger
    {
        internal bool Seen;

        // chuột trái là -1, ngón thứ hai giả lập là -2
        public int Id { get; }
        public Vector2 StartPosition { get; }
        public Vector2 Position { get; internal set; }
        public Vector2 LastPosition { get; private set; }
        public float StartTime { get; }
        public bool StartedOverUI { get; }

        public bool IsDown { get; private set; } = true;
        public bool IsUp { get; internal set; }
        // bị ngắt giữa chừng (khoá input, mất focus, hệ điều hành huỷ): không tính tap, swipe
        public bool IsCanceled { get; internal set; }
        // đã đi xa hơn Tap Max Move, không còn là tap hay hold
        public bool HasMoved { get; private set; }
        public bool HasHeld { get; internal set; }
        // đã có lúc chạm cùng ngón khác, không tính swipe để khỏi nhầm với pinch
        public bool WasMultiTouch { get; internal set; }

        // 1 là tap đơn, 2 là double tap; 0 khi chưa phải tap
        public int TapCount { get; internal set; }
        // khác None khi lần chạm này là swipe
        public SwipeDirection Swipe { get; internal set; }
        // vật đang được ngón này giữ, do TouchSelector gán
        public TouchSelectable Target { get; internal set; }

        public Vector2 Delta => Position - LastPosition;
        // độ dời đã quy về cùng một DPI, mọi máy cho cảm giác như nhau
        public Vector2 ScaledDelta => Delta * TouchManager.DpiScale;
        public Vector2 TotalDelta => Position - StartPosition;
        public float Age => Time.unscaledTime - StartTime;
        public bool IsOverUI => TouchManager.IsOverUI(Position);

        // tạo ngón mới tại chỗ chạm
        internal TouchFinger(int id, Vector2 position)
        {
            Id = id;
            StartPosition = position;
            Position = position;
            LastPosition = position;
            StartTime = Time.unscaledTime;
            StartedOverUI = TouchManager.IsOverUI(position);
            Seen = true;
        }

        // chuyển sang frame mới, chờ đọc lại vị trí
        internal void NextFrame()
        {
            LastPosition = Position;
            IsDown = false;
            Seen = false;
        }

        // ghi nhớ khi ngón đi quá giới hạn của tap
        internal void CheckMoved(float maxMove)
        {
            if (TotalDelta.magnitude * TouchManager.DpiScale > maxMove) HasMoved = true;
        }

        // điểm trong world dưới ngón tay, cách camera một khoảng
        public Vector3 GetWorldPosition(Camera camera, float distance) => camera.ScreenToWorldPoint(new Vector3(Position.x, Position.y, distance));
    }
}
