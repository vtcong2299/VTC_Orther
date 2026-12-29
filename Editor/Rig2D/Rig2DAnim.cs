using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // Một animation đã tính cho đúng bộ xương: góc lệch so với tư thế gốc (độ) và độ dời hông (pixel)
    public class Rig2DClip
    {
        public string Name;
        public float Length;
        public bool Loop;
        public readonly AnimationCurve[] Rot = new AnimationCurve[Rig2DRig.BoneCount];
        public AnimationCurve HipsX;
        public AnimationCurve HipsY;

        // clip đứng yên ở tư thế gốc
        public static Rig2DClip Still(string name)
        {
            var clip = new Rig2DClip { Name = name, Length = 1f, HipsX = AnimationCurve.Constant(0f, 1f, 0f), HipsY = AnimationCurve.Constant(0f, 1f, 0f) };
            for (int b = 0; b < clip.Rot.Length; b++) clip.Rot[b] = AnimationCurve.Constant(0f, 1f, 0f);
            return clip;
        }

        // lấy dáng tại một thời điểm
        public Vector2 Sample(float time, float[] rot)
        {
            time = Loop ? Mathf.Repeat(time, Length) : Mathf.Min(time, Length);
            for (int b = 0; b < rot.Length; b++) rot[b] = Rot[b].Evaluate(time);
            return new Vector2(HipsX.Evaluate(time), HipsY.Evaluate(time));
        }
    }

    // Sinh animation dạng người từ bảng dáng. Góc dương = đưa ra phía trước mặt, tính theo hướng nhân vật nhìn
    public static class Rig2DAnim
    {
        public static readonly string[] Names = { "Idle", "Walk", "Run", "Attack", "Hit", "Die", "Jump" };

        // cột trong bảng dáng; FootL/R là góc bàn chân so với mặt đất, Lift và Move tính theo chiều cao nhân vật
        private const int Time = 0, Hips = 1, Chest = 2, Head = 3, ArmL = 4, ElbowL = 5, ArmR = 6, ElbowR = 7;
        private const int ThighL = 8, KneeL = 9, FootL = 10, ThighR = 11, KneeR = 12, FootR = 13, Lift = 14, Move = 15, Columns = 16;
        private const int HipSteps = 4;

        // một chu kỳ của một chân: chạm gót, nhún, trụ, đẩy, rời đất, nhấc, đưa, vươn
        private static readonly float[] WalkThigh = { 25, 20, 5, -10, -22, -8, 18, 32 };
        private static readonly float[] WalkKnee = { -5, -15, -8, -5, -20, -55, -50, -20 };
        private static readonly float[] WalkFoot = { 15, 0, 0, 0, -25, -40, -10, 10 };
        private static readonly float[] RunThigh = { 35, 20, -5, -30, -35, -5, 40, 50 };
        private static readonly float[] RunKnee = { -25, -35, -25, -15, -60, -100, -95, -55 };
        private static readonly float[] RunFoot = { 5, 0, 0, -35, -60, -60, -30, 0 };

        // thêm các animation còn thiếu vào cài đặt
        public static void EnsureSettings(Rig2DRig rig)
        {
            foreach (var name in Names)
            {
                if (!rig.clips.Exists(c => c.name == name)) rig.clips.Add(new Rig2DClipSetting { name = name });
            }
        }

        // tính animation cho bộ xương theo biên độ và tốc độ đã chỉnh
        public static Rig2DClip Build(Rig2DRig rig, Rig2DClipSetting s)
        {
            if (s.source.Length > 0) return Rig2DMotion.Open(rig.motionFile).Build(rig, s);
            bool loop;
            float length;
            List<float[]> rows;
            switch (s.name)
            {
                case "Idle":
                    (rows, length, loop) = (Idle(), 2f, true);
                    break;
                case "Walk":
                    (rows, length, loop) = (Gait(WalkThigh, WalkKnee, WalkFoot, 24f, 12f, 10f, -4f, 0f), 1f, true);
                    break;
                case "Run":
                    (rows, length, loop) = (Gait(RunThigh, RunKnee, RunFoot, 45f, 85f, 12f, -14f, 0.05f), 0.6f, true);
                    break;
                case "Attack":
                    (rows, length, loop) = (Attack(rig.attackWithLeft), 0.6f, false);
                    break;
                case "Hit":
                    (rows, length, loop) = (Hit(), 0.4f, false);
                    break;
                case "Die":
                    (rows, length, loop) = (Die(), 1.1f, false);
                    var flat = LyingAngle(rig) / 90f;
                    foreach (var row in rows) row[Hips] *= flat;
                    break;
                case "Jump":
                    (rows, length, loop) = (Jump(), 0.9f, false);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(s), s.name, null);
            }
            // chết phải nằm hẳn xuống nên không nhân biên độ
            var amp = s.name == "Die" ? 1f : s.amplitude;
            return Solve(rig, s.name, rows, length / Mathf.Max(0.05f, s.speed), loop, amp);
        }

        // tạo một dòng dáng: thời điểm 0..1 rồi các cặp cột, giá trị
        private static float[] Row(float time, params float[] pairs)
        {
            var row = new float[Columns];
            row[Time] = time;
            for (int i = 0; i < pairs.Length; i += 2) row[(int)pairs[i]] = pairs[i + 1];
            return row;
        }

        // đứng thở
        private static List<float[]> Idle() => new()
        {
            Row(0f),
            Row(0.5f, Chest, -2.5f, Head, 2f, ArmL, 4f, ElbowL, 5f, ArmR, 4f, ElbowR, 5f, ThighL, 4f, KneeL, -8f, ThighR, 4f, KneeR, -8f),
            Row(1f)
        };

        // đi hoặc chạy: hai chân lệch nhau nửa chu kỳ, tay ngược chân
        private static List<float[]> Gait(float[] thigh, float[] knee, float[] foot, float swing, float elbow, float elbowSwing, float lean, float lift)
        {
            var rows = new List<float[]>();
            for (int i = 0; i <= 8; i++)
            {
                int l = i % 8, r = (i + 4) % 8;
                var phase = i / 8f * Mathf.PI * 2f;
                var arm = -Mathf.Cos(phase);
                rows.Add(Row(i / 8f, Chest, lean + Mathf.Cos(phase * 2f) * 1.5f, Head, -lean * 0.6f,
                    ArmL, arm * swing, ElbowL, elbow + arm * elbowSwing, ArmR, -arm * swing, ElbowR, elbow - arm * elbowSwing,
                    ThighL, thigh[l], KneeL, knee[l], FootL, foot[l], ThighR, thigh[r], KneeR, knee[r], FootR, foot[r],
                    Lift, lift * Mathf.Max(0f, -Mathf.Sin(phase * 2f))));
            }
            return rows;
        }

        // vung tay từ trên xuống
        private static List<float[]> Attack(bool left)
        {
            float arm = left ? ArmL : ArmR, elbow = left ? ElbowL : ElbowR, other = left ? ArmR : ArmL, otherElbow = left ? ElbowR : ElbowL;
            float front = left ? ThighR : ThighL, frontKnee = left ? KneeR : KneeL, back = left ? ThighL : ThighR, backKnee = left ? KneeL : KneeR, backFoot = left ? FootL : FootR;
            return new List<float[]>
            {
                Row(0f),
                Row(0.3f, Chest, 9f, Head, -5f, arm, 150f, elbow, 55f, other, 20f, otherElbow, 25f, front, 12f, frontKnee, -20f, back, 4f, backKnee, -14f, Move, -0.02f),
                Row(0.45f, Chest, -20f, Head, 12f, arm, 45f, elbow, 8f, other, -35f, otherElbow, 30f, front, 34f, frontKnee, -34f, back, -26f, backKnee, -10f, backFoot, -14f, Move, 0.06f),
                Row(0.62f, Chest, -22f, Head, 13f, arm, 25f, elbow, 8f, other, -38f, otherElbow, 30f, front, 35f, frontKnee, -36f, back, -27f, backKnee, -10f, backFoot, -15f, Move, 0.065f),
                Row(1f)
            };
        }

        // giật ngửa khi trúng đòn
        private static List<float[]> Hit() => new()
        {
            Row(0f),
            Row(0.25f, Chest, 16f, Head, 14f, ArmL, -28f, ElbowL, 35f, ArmR, -22f, ElbowR, 35f, ThighL, 14f, KneeL, -24f, ThighR, -4f, KneeR, -16f, Move, -0.05f),
            Row(0.5f, Chest, 11f, Head, 5f, ArmL, -18f, ElbowL, 28f, ArmR, -14f, ElbowR, 28f, ThighL, 12f, KneeL, -22f, ThighR, -2f, KneeR, -14f, Move, -0.05f),
            Row(1f)
        };

        // ngã ngửa ra sau, nảy nhẹ rồi nằm im
        private static List<float[]> Die() => new()
        {
            Row(0f),
            Row(0.2f, Hips, 6f, Chest, 14f, Head, 16f, ArmL, 30f, ElbowL, 30f, ArmR, 20f, ElbowR, 30f, ThighL, 16f, KneeL, -34f, ThighR, 10f, KneeR, -34f, Move, -0.04f),
            Row(0.6f, Hips, 88f, Chest, 4f, Head, -10f, ArmL, 60f, ElbowL, 20f, ArmR, 40f, ElbowR, 20f, ThighL, 26f, KneeL, -40f, ThighR, 14f, KneeR, -30f, Move, -0.28f),
            Row(0.72f, Hips, 84f, Chest, 2f, Head, 4f, ArmL, 30f, ElbowL, 10f, ArmR, 15f, ElbowR, 10f, ThighL, 16f, KneeL, -24f, ThighR, 10f, KneeR, -18f, Lift, 0.02f, Move, -0.3f),
            Row(0.85f, Hips, 90f, ArmL, 6f, ElbowL, 6f, ArmR, 2f, ElbowR, 4f, ThighL, 8f, KneeL, -14f, ThighR, 2f, KneeR, -6f, Move, -0.3f),
            Row(1f, Hips, 90f, ArmL, 5f, ElbowL, 6f, ArmR, 2f, ElbowR, 4f, ThighL, 8f, KneeL, -14f, ThighR, 2f, KneeR, -6f, Move, -0.3f)
        };

        // nhún, bật, lơ lửng, tiếp đất
        private static List<float[]> Jump() => new()
        {
            Row(0f),
            Row(0.2f, Chest, -18f, Head, 10f, ArmL, -40f, ElbowL, 20f, ArmR, -36f, ElbowR, 20f, ThighL, 48f, KneeL, -82f, ThighR, 42f, KneeR, -78f),
            Row(0.36f, Chest, 2f, ArmL, 100f, ElbowL, 30f, ArmR, 90f, ElbowR, 30f, ThighL, -4f, KneeL, -4f, FootL, -40f, ThighR, -10f, KneeR, -8f, FootR, -40f, Lift, 0.12f),
            Row(0.55f, Chest, -6f, ArmL, 70f, ElbowL, 40f, ArmR, 50f, ElbowR, 40f, ThighL, 45f, KneeL, -70f, FootL, -20f, ThighR, 15f, KneeR, -60f, FootR, -30f, Lift, 0.38f),
            Row(0.74f, Chest, -4f, ArmL, 60f, ElbowL, 20f, ArmR, 50f, ElbowR, 20f, ThighL, 16f, KneeL, -18f, FootL, -10f, ThighR, 6f, KneeR, -14f, FootR, -15f, Lift, 0.08f),
            Row(0.83f, Chest, -16f, Head, 10f, ArmL, 10f, ElbowL, 25f, ArmR, 5f, ElbowR, 25f, ThighL, 42f, KneeL, -72f, ThighR, 36f, KneeR, -68f),
            Row(1f)
        };

        // đổi bảng dáng thành đường cong, giữ chân chạm đất bằng cách tính lại độ cao hông
        private static Rig2DClip Solve(Rig2DRig rig, string name, List<float[]> rows, float length, bool loop, float amp)
        {
            var clip = new Rig2DClip { Name = name, Length = length, Loop = loop };
            float dir = rig.Facing, relaxL = Relax(rig, (int)Rig2DBone.UpperArmL), relaxR = Relax(rig, (int)Rig2DBone.UpperArmR);
            var followFoot = name == "Die";
            var values = new float[rows.Count];

            void Bone(Rig2DBone bone, Func<float[], float> angle)
            {
                for (int i = 0; i < rows.Count; i++) values[i] = angle(rows[i]) * dir;
                clip.Rot[(int)bone] = Curve(rows, values, length, loop);
            }

            Bone(Rig2DBone.Hips, r => r[Hips] * amp);
            Bone(Rig2DBone.Chest, r => r[Chest] * amp);
            Bone(Rig2DBone.Head, r => r[Head] * amp);
            Bone(Rig2DBone.UpperArmL, r => r[ArmL] * amp + relaxL);
            Bone(Rig2DBone.ForearmL, r => r[ElbowL] * amp);
            Bone(Rig2DBone.HandL, r => Steady(rig, name, Rig2DBone.HandL, (r[Hips] + r[Chest] + r[ArmL] + r[ElbowL]) * amp + relaxL));
            Bone(Rig2DBone.UpperArmR, r => r[ArmR] * amp + relaxR);
            Bone(Rig2DBone.ForearmR, r => r[ElbowR] * amp);
            Bone(Rig2DBone.HandR, r => Steady(rig, name, Rig2DBone.HandR, (r[Hips] + r[Chest] + r[ArmR] + r[ElbowR]) * amp + relaxR));
            Bone(Rig2DBone.ThighL, r => r[ThighL] * amp);
            Bone(Rig2DBone.ShinL, r => r[KneeL] * amp);
            Bone(Rig2DBone.FootL, r => followFoot ? 0f : (r[FootL] - r[Hips] - r[ThighL] - r[KneeL]) * amp);
            Bone(Rig2DBone.ThighR, r => r[ThighR] * amp);
            Bone(Rig2DBone.ShinR, r => r[KneeR] * amp);
            Bone(Rig2DBone.FootR, r => followFoot ? 0f : (r[FootR] - r[Hips] - r[ThighR] - r[KneeR]) * amp);

            var height = rig.Bounds().height;
            for (int i = 0; i < rows.Count; i++) values[i] = rows[i][Move] * amp * dir * height;
            clip.HipsX = Curve(rows, values, length, loop);
            for (int i = 0; i < rows.Count; i++) values[i] = rows[i][Lift] * amp * height;
            clip.HipsY = GroundHips(rig, clip, rows, Curve(rows, values, length, loop), height);
            return clip;
        }

        // góc cổ tay bù lại cho cánh tay để vũ khí đang cầm không quay theo; lúc đánh và chết thì để vung tự do
        private static float Steady(Rig2DRig rig, string clip, Rig2DBone hand, float armAngle)
        {
            if (clip is "Attack" or "Die" || !rig.parts.Exists(p => p.use && p.role == Rig2DRole.Extra && p.bone == hand)) return 0f;
            return Mathf.Clamp(-armAngle * 0.8f, -75f, 75f);
        }

        // góc ngả khi nằm: đầu to hơn thân thì người nghiêng, tựa trên cả hông và đầu
        private static float LyingAngle(Rig2DRig rig)
        {
            var head = rig.parts.Find(p => p.use && p.Tex && p.role == Rig2DRole.Head);
            var torso = rig.parts.Find(p => p.use && p.Tex && p.role == Rig2DRole.Torso);
            if (head == null || torso == null) return 90f;
            var distance = Mathf.Max(1f, head.center.y - rig.joints[0].y);
            var rise = Back(rig, head) - Back(rig, torso);
            return 90f - Mathf.Clamp(Mathf.Asin(Mathf.Clamp(rise / distance, 0f, 1f)) * Mathf.Rad2Deg, 0f, 30f);
        }

        // khoảng nhô ra sau lưng của một part so với hông
        private static float Back(Rig2DRig rig, Rig2DPart part) => part.Size.x / 2f - (part.center.x - rig.joints[0].x) * rig.Facing;

        // góc cần thêm để tay dang (T-pose) hạ xuống gần thân
        private static float Relax(Rig2DRig rig, int upperArm)
        {
            var arm = rig.joints[upperArm + 1] - rig.joints[upperArm];
            if (arm.sqrMagnitude < 1f) return 0f;
            var rest = Vector2.SignedAngle(Vector2.down, arm) * rig.Facing;
            return Mathf.Clamp(rest, -25f, 25f) - rest;
        }

        // đường độ cao hông sao cho điểm thấp nhất của cơ thể luôn chạm đất
        private static AnimationCurve GroundHips(Rig2DRig rig, Rig2DClip clip, List<float[]> rows, AnimationCurve lift, float height)
        {
            var ground = rig.GroundY();
            var times = new List<float[]>();
            for (int i = 0; i + 1 < rows.Count; i++)
            {
                for (int k = 0; k < HipSteps; k++) times.Add(Row(Mathf.Lerp(rows[i][Time], rows[i + 1][Time], k / (float)HipSteps)));
            }
            times.Add(Row(1f));
            var rot = new float[Rig2DRig.BoneCount];
            var angle = new float[Rig2DRig.BoneCount];
            var pos = new Vector2[Rig2DRig.BoneCount];
            var values = new float[times.Count];
            // lúc nằm, đầu và thân chạm đất bằng hình thật chứ không chỉ bằng khớp
            var solid = clip.Name != "Die" ? new List<(Rig2DPart part, Rig2DMesh mesh)>() : rig.parts.Where(p => p.use && p.Tex && p.role is (Rig2DRole.Head or Rig2DRole.Torso)).Select(p => (part: p, mesh: new Rig2DMesh(rig, p))).ToList();
            for (int i = 0; i < values.Length; i++)
            {
                var t = times[i][Time] * clip.Length;
                for (int b = 0; b < rot.Length; b++) rot[b] = clip.Rot[b].Evaluate(t);
                rig.Solve(rot, Vector2.zero, pos, angle);
                var low = float.MaxValue;
                for (int b = 0; b < pos.Length; b++)
                {
                    var foot = b == (int)Rig2DBone.FootL || b == (int)Rig2DBone.FootR;
                    var clearance = foot ? rig.joints[b].y - ground : Mathf.Min(0.06f * height, rig.joints[b].y - ground);
                    low = Mathf.Min(low, pos[b].y - clearance);
                    if (!foot) continue;
                    var toe = pos[b] + Rig2DRig.Rotate(rig.Tip(b) - rig.joints[b], angle[b]);
                    low = Mathf.Min(low, toe.y - clearance);
                }
                foreach (var (part, mesh) in solid)
                {
                    for (int v = 0; v < mesh.Verts.Count; v++) low = Mathf.Min(low, mesh.Skin(rig, v, part.Rect.min, pos, angle).y);
                }
                values[i] = ground - low + lift.Evaluate(t);
            }
            return Curve(times, values, clip.Length, clip.Loop);
        }

        // đường cong mượt qua các giá trị, nối vòng khi lặp, không vọt quá đỉnh
        private static AnimationCurve Curve(List<float[]> rows, float[] v, float length, bool loop)
        {
            int n = rows.Count;
            var keys = new Keyframe[n];
            for (int i = 0; i < n; i++)
            {
                float t = rows[i][Time], tangent = 0f;
                var edge = i == 0 || i == n - 1;
                if (!edge || loop)
                {
                    int prev = i == 0 ? n - 2 : i - 1, next = i == n - 1 ? 1 : i + 1;
                    var before = i == 0 ? 1f - rows[prev][Time] : t - rows[prev][Time];
                    var after = i == n - 1 ? rows[next][Time] : rows[next][Time] - t;
                    var peak = (v[i] - v[prev]) * (v[next] - v[i]) <= 0f;
                    if (!peak) tangent = (v[next] - v[prev]) / ((before + after) * length);
                }
                keys[i] = new Keyframe(t * length, v[i], tangent, tangent);
            }
            return new AnimationCurve(keys);
        }
    }
}
