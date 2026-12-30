using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.TouchInput
{
    // tính cử chỉ nhiều ngón trong frame hiện tại
    public static class TouchGesture
    {
        // các ngón gần nhau hơn mức này (pixel) thì tỉ lệ và góc không đáng tin
        private const float MinRadius = 5f;

        // tâm của các ngón
        public static Vector2 GetCenter(IReadOnlyList<TouchFinger> fingers)
        {
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < fingers.Count; i++) sum += fingers[i].Position;
            return fingers.Count > 0 ? sum / fingers.Count : sum;
        }

        // tâm của các ngón ở frame trước
        public static Vector2 GetLastCenter(IReadOnlyList<TouchFinger> fingers)
        {
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < fingers.Count; i++) sum += fingers[i].LastPosition;
            return fingers.Count > 0 ? sum / fingers.Count : sum;
        }

        // độ dời chung của các ngón, tính bằng pixel
        public static Vector2 GetDelta(IReadOnlyList<TouchFinger> fingers) => GetCenter(fingers) - GetLastCenter(fingers);

        // tỉ lệ pinch: lớn hơn 1 là mở ra, nhỏ hơn 1 là chụm lại, dưới 2 ngón luôn là 1
        public static float GetPinch(IReadOnlyList<TouchFinger> fingers)
        {
            if (fingers.Count < 2) return 1f;
            Vector2 center = GetCenter(fingers);
            Vector2 lastCenter = GetLastCenter(fingers);
            float radius = 0f;
            float lastRadius = 0f;
            for (int i = 0; i < fingers.Count; i++)
            {
                radius += (fingers[i].Position - center).magnitude;
                lastRadius += (fingers[i].LastPosition - lastCenter).magnitude;
            }

            float min = MinRadius * fingers.Count;
            return radius < min || lastRadius < min ? 1f : radius / lastRadius;
        }

        // góc xoay tính bằng độ, dương là ngược chiều kim đồng hồ, dưới 2 ngón luôn là 0
        public static float GetTwist(IReadOnlyList<TouchFinger> fingers)
        {
            if (fingers.Count < 2) return 0f;
            Vector2 center = GetCenter(fingers);
            Vector2 lastCenter = GetLastCenter(fingers);
            float sum = 0f;
            for (int i = 0; i < fingers.Count; i++)
            {
                Vector2 arm = fingers[i].Position - center;
                Vector2 lastArm = fingers[i].LastPosition - lastCenter;
                if (arm.magnitude < MinRadius || lastArm.magnitude < MinRadius) continue;
                sum += Vector2.SignedAngle(lastArm, arm);
            }
            return sum / fingers.Count;
        }
    }
}
