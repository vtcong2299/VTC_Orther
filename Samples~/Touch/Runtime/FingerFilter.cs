using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.TouchInput
{
    // chọn những ngón mà một component được dùng
    [Serializable]
    public class FingerFilter
    {
        [Tooltip("Bỏ qua ngón bắt đầu chạm trên UI")]
        [SerializeField] private bool _ignoreOverUI = true;
        [Tooltip("Chỉ chạy khi có đúng số ngón này. 0 là mấy ngón cũng được")]
        [SerializeField, Min(0)] private int _fingerCount;

        [NonSerialized] private readonly List<TouchFinger> _result = new List<TouchFinger>();

        // mọi ngón hợp lệ; list dùng lại mỗi lần gọi, không giữ lại
        public List<TouchFinger> GetAll()
        {
            var fingers = TouchManager.Fingers;
            _result.Clear();
            for (int i = 0; i < fingers.Count; i++)
            {
                if (_ignoreOverUI && fingers[i].StartedOverUI) continue;
                _result.Add(fingers[i]);
            }
            return CheckCount();
        }

        // như GetAll, nhưng rỗng khi có ngón đang giữ một vật
        public List<TouchFinger> GetWhenNothingHeld()
        {
            var fingers = TouchManager.Fingers;
            for (int i = 0; i < fingers.Count; i++)
            {
                if (!fingers[i].Target) continue;
                _result.Clear();
                return _result;
            }
            return GetAll();
        }

        // những ngón bắt đầu chạm trên vật này
        public List<TouchFinger> GetHolding(TouchSelectable target)
        {
            var fingers = TouchManager.Fingers;
            _result.Clear();
            for (int i = 0; i < fingers.Count; i++)
            {
                if (fingers[i].Target == target) _result.Add(fingers[i]);
            }
            return CheckCount();
        }

        // sai số ngón yêu cầu thì trả về list rỗng
        private List<TouchFinger> CheckCount()
        {
            if (_fingerCount > 0 && _result.Count != _fingerCount) _result.Clear();
            return _result;
        }
    }
}
