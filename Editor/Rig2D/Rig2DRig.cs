using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // thứ tự enum luôn là cha trước con
    public enum Rig2DBone { Hips, Chest, Head, UpperArmL, ForearmL, HandL, UpperArmR, ForearmR, HandR, ThighL, ShinL, FootL, ThighR, ShinR, FootR }

    // ArmL, LegL... là part liền cả cánh tay, cả chân: tự uốn ở khuỷu và gối
    public enum Rig2DRole { Extra, Head, Torso, ArmL, UpperArmL, ForearmL, HandL, ArmR, UpperArmR, ForearmR, HandR, LegL, ThighL, ShinL, FootL, LegR, ThighR, ShinR, FootR }

    [Serializable]
    public class Rig2DPart
    {
        public string name;
        public string file;
        public bool use = true;
        public Rig2DRole role;
        [Tooltip("Chỉ dùng cho role Extra: part gắn cứng vào xương này")] public Rig2DBone bone = Rig2DBone.Chest;
        public int order;
        [Tooltip("Tâm part trên khung ghép, đơn vị pixel, y hướng lên")] public Vector2 center;
        [NonSerialized] public Texture2D Tex;

        public Vector2 Size => Tex ? new Vector2(Tex.width, Tex.height) : Vector2.one;
        public Rect Rect => new(center - Size / 2f, Size);
    }

    [Serializable]
    public class Rig2DClipSetting
    {
        public string name;
        public bool use = true;
        public float amplitude = 1f;
        public float speed = 1f;
        [Tooltip("Tên anim trong motionFile; trống = tool tự sinh")] public string source = "";
        [Tooltip("Lặp lại, chỉ dùng khi có source")] public bool loop;
    }

    // Toàn bộ dữ liệu một nhân vật: part, vị trí ghép, khớp, thông số anim; lưu thành .asset để mở lại sửa tiếp
    public class Rig2DRig : ScriptableObject
    {
        public const int BoneCount = 15;
        private static readonly int[] Parents = { -1, 0, 1, 1, 3, 4, 1, 6, 7, 0, 9, 10, 0, 12, 13 };

        public string sourceFolder = "";
        public string referenceImage = "";
        public string spineFile = "";
        [Tooltip("Spine JSON lấy anim gốc làm mẫu, có thể của nhân vật khác")] public string motionFile = "";
        [Tooltip("Một ảnh chứa nhiều part, được cắt ra sourceFolder")] public string sheetFile = "";
        [Tooltip("Các PNG được chọn riêng; trống = lấy cả sourceFolder")] public List<string> sourceFiles = new();
        [Tooltip("Cho AI dời vị trí part")] public bool looseParts;
        public float pixelsPerUnit = 100f;
        public bool facingRight = true;
        public bool attackWithLeft = true;
        public List<Rig2DPart> parts = new();
        public Vector2[] joints = new Vector2[BoneCount];
        public List<Rig2DClipSetting> clips = new();

        public float Facing => facingRight ? 1f : -1f;

        // xương cha, -1 là gốc
        public static int Parent(int bone) => Parents[bone];

        // chuỗi xương ảnh hưởng tới một part, từ gốc ra ngọn
        public static Rig2DBone[] Chain(Rig2DPart part) => part.role switch
        {
            Rig2DRole.Extra => new[] { part.bone },
            Rig2DRole.Head => new[] { Rig2DBone.Head },
            Rig2DRole.Torso => new[] { Rig2DBone.Hips, Rig2DBone.Chest },
            Rig2DRole.ArmL => new[] { Rig2DBone.UpperArmL, Rig2DBone.ForearmL, Rig2DBone.HandL },
            Rig2DRole.UpperArmL => new[] { Rig2DBone.UpperArmL },
            Rig2DRole.ForearmL => new[] { Rig2DBone.ForearmL },
            Rig2DRole.HandL => new[] { Rig2DBone.HandL },
            Rig2DRole.ArmR => new[] { Rig2DBone.UpperArmR, Rig2DBone.ForearmR, Rig2DBone.HandR },
            Rig2DRole.UpperArmR => new[] { Rig2DBone.UpperArmR },
            Rig2DRole.ForearmR => new[] { Rig2DBone.ForearmR },
            Rig2DRole.HandR => new[] { Rig2DBone.HandR },
            Rig2DRole.LegL => new[] { Rig2DBone.ThighL, Rig2DBone.ShinL, Rig2DBone.FootL },
            Rig2DRole.ThighL => new[] { Rig2DBone.ThighL },
            Rig2DRole.ShinL => new[] { Rig2DBone.ShinL },
            Rig2DRole.FootL => new[] { Rig2DBone.FootL },
            Rig2DRole.LegR => new[] { Rig2DBone.ThighR, Rig2DBone.ShinR, Rig2DBone.FootR },
            Rig2DRole.ThighR => new[] { Rig2DBone.ThighR },
            Rig2DRole.ShinR => new[] { Rig2DBone.ShinR },
            Rig2DRole.FootR => new[] { Rig2DBone.FootR },
            _ => throw new ArgumentOutOfRangeException(nameof(part), part.role, null)
        };

        // khung bao mọi part đang dùng
        public Rect Bounds()
        {
            Rect? all = null;
            foreach (var p in parts)
            {
                if (!p.use || !p.Tex) continue;
                var r = p.Rect;
                all = all is { } a ? Rect.MinMaxRect(Mathf.Min(a.xMin, r.xMin), Mathf.Min(a.yMin, r.yMin), Mathf.Max(a.xMax, r.xMax), Mathf.Max(a.yMax, r.yMax)) : r;
            }
            return all ?? new Rect(0, 0, 1, 1);
        }

        // độ cao mặt đất: đáy chân, không có chân thì đáy cả hình
        public float GroundY()
        {
            var y = float.MaxValue;
            foreach (var p in parts)
            {
                if (p.use && p.Tex && p.role >= Rig2DRole.LegL) y = Mathf.Min(y, p.Rect.yMin);
            }
            return y < float.MaxValue ? y : Bounds().yMin;
        }

        // đầu ngọn của xương, dùng để biết hướng và độ dài
        public Vector2 Tip(int bone)
        {
            var height = Bounds().height;
            var at = joints[bone];
            Vector2 tip;
            switch ((Rig2DBone)bone)
            {
                case Rig2DBone.Hips:
                case Rig2DBone.Chest:
                    tip = joints[bone + 1];
                    break;
                case Rig2DBone.Head:
                    tip = at + Vector2.up * (height * 0.15f);
                    break;
                case Rig2DBone.HandL:
                case Rig2DBone.HandR:
                    tip = at + (at - joints[bone - 1]).normalized * (height * 0.06f);
                    break;
                case Rig2DBone.FootL:
                case Rig2DBone.FootR:
                    tip = at + Vector2.right * (Facing * height * 0.08f);
                    break;
                default:
                    tip = joints[bone + 1];
                    break;
            }
            return (tip - at).sqrMagnitude > 1f ? tip : at + Vector2.up;
        }

        // góc thế giới của xương ở tư thế gốc
        public float RestAngle(int bone)
        {
            var d = Tip(bone) - joints[bone];
            return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        }

        // xoay vector quanh gốc
        public static Vector2 Rotate(Vector2 v, float degrees)
        {
            var r = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        // tính vị trí và góc lệch của mọi xương từ góc xoay cục bộ
        public void Solve(float[] rot, Vector2 hipsOffset, Vector2[] pos, float[] angle)
        {
            pos[0] = joints[0] + hipsOffset;
            angle[0] = rot[0];
            for (int b = 1; b < BoneCount; b++)
            {
                var p = Parents[b];
                angle[b] = angle[p] + rot[b];
                pos[b] = pos[p] + Rotate(joints[b] - joints[p], angle[p]);
            }
        }
    }
}
