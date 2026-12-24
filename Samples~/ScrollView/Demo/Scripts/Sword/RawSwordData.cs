using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Scroll.Demo
{
    // chỉ số gốc của một thanh kiếm, tên field phải khớp với RawSwordData.asset
    [Serializable]
    public class RawSword
    {
        public int SwordType;
        public int RarityType;
        public int DamageBase;
        public int DamageBonus;
        public int Price;
        public string Name;
        public int EquipmentType;
        public int Mutiplier;
        public int Exp;
        public List<int> SkillTier;
    }

    // config mọi thanh kiếm trong game, chỉ đọc
    public class RawSwordData : ScriptableObject
    {
        public List<RawSword> rawSwords;
    }
}
