using System;
using System.Collections.Generic;
using MoreMountains.NiceVibrations;
using UnityEngine;

namespace Vtcong.Vibration
{
    public class VibrationData : ScriptableObject
    {
        public const string ResourcePath = "VibrationData";

        public static bool IsOn = true;

        private static VibrationData instance;
        public static VibrationData Instance => instance ? instance : instance = Resources.Load<VibrationData>(ResourcePath);

        public List<VibraUnit> units = new List<VibraUnit>();

        // Rung theo loại bằng asset trong Resources, không cần giữ tham chiếu
        public static void Play(VibraType type)
        {
            if (IsOn && Instance) Instance.SetVibra(type);
        }

        // Rung theo loại: iOS dùng kiểu rung có sẵn của Apple, Android dùng cường độ + thời gian
        public void SetVibra(VibraType type)
        {
            if (!IsOn) return;
            for (var i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit.type != type) continue;
#if UNITY_IOS
                MMVibrationManager.Haptic(unit.iosHaptic);
#else
                MMVibrationManager.ContinuousHaptic(unit.intensity, unit.sharpness, unit.duration, unit.fallbackHaptic, null, true);
#endif
                return;
            }
        }
    }

    public enum VibraType
    {
        mild = 0,
        strong = 1,
        move = 2,
    }

    [Serializable]
    public class VibraUnit
    {
        public VibraType type;
        [Range(0f, 1f)] public float intensity;
        [Range(0f, 1f)] public float sharpness;
        public float duration;
        public HapticTypes fallbackHaptic;
        public HapticTypes iosHaptic;
    }
}
