using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // Đọc animation gốc trong Spine JSON và áp chuyển động lên bộ 15 xương của tool. Tóc, biểu cảm, biến dạng lưới, co giãn bị bỏ qua
    public class Rig2DMotion
    {
        private const float Fps = 60f;
        private const int None = -1;

        // từ khoá trong tên anim gốc ứng với clip của tool
        private static readonly (string words, string clip)[] Keywords =
        {
            ("idle stand wait", "Idle"), ("walk", "Walk"), ("run move", "Run"), ("jump", "Jump"),
            ("hit hurt damage damaged", "Hit"), ("die dead death", "Die"), ("attack atk skill", "Attack")
        };
        private static readonly Dictionary<string, (DateTime time, Rig2DMotion motion)> Cache = new();

        private readonly Dictionary<string, object> _json;
        private readonly Dictionary<string, object> _animations;
        private readonly Rig2DSpine.Bone[] _setup;
        // xương Spine ứng với từng xương của tool, không có thì None
        private readonly int[] _map = Enumerable.Repeat(None, Rig2DRig.BoneCount).ToArray();
        private readonly bool _absolute;
        private readonly bool _nearLeft;
        private readonly int _weapon = None;

        public string[] Names => _animations.Keys.ToArray();

        // mở file, giữ lại trong bộ nhớ tới khi file đổi
        public static Rig2DMotion Open(string path)
        {
            if (!File.Exists(path)) throw new InvalidOperationException("Không thấy file anim gốc: " + path);
            var time = File.GetLastWriteTimeUtc(path);
            if (Cache.TryGetValue(path, out var hit) && hit.time == time) return hit.motion;
            var motion = new Rig2DMotion(path);
            Cache[path] = (time, motion);
            return motion;
        }

        // đọc skeleton và đoán xương nào là tay, chân, đầu theo tên slot
        private Rig2DMotion(string path)
        {
            _json = Rig2DJson.Parse(File.ReadAllText(path)) as Dictionary<string, object>;
            if (_json == null || !_json.ContainsKey("bones") || !_json.ContainsKey("slots")) throw new InvalidOperationException("File JSON không phải skeleton của Spine.");
            _animations = Rig2DJson.Obj(_json, "animations") ?? new Dictionary<string, object>();
            _absolute = (Rig2DJson.Str(Rig2DJson.Obj(_json, "skeleton") ?? new(), "spine") ?? "").StartsWith("4");
            _setup = Rig2DSpine.ReadBones(_json);

            var rig = ScriptableObject.CreateInstance<Rig2DRig>();
            var bones = new Dictionary<Rig2DPart, int>();
            foreach (var slot in Rig2DJson.List(_json, "slots").Cast<Dictionary<string, object>>())
            {
                var part = new Rig2DPart { name = Rig2DJson.Str(slot, "name"), order = rig.parts.Count };
                rig.parts.Add(part);
                bones[part] = Array.FindIndex(_setup, b => b.Name == Rig2DJson.Str(slot, "bone"));
            }
            // xếp theo tên giống lúc nạp part, để hai bên trái phải nhận ra như nhau
            rig.parts = rig.parts.OrderBy(p => p.name, StringComparer.OrdinalIgnoreCase).ToList();
            Rig2DSource.GuessAll(rig);
            foreach (var part in rig.parts)
            {
                var bone = bones[part];
                if (part.role == Rig2DRole.Extra && part.bone is Rig2DBone.HandL or Rig2DBone.HandR && _weapon == None) _weapon = bone;
                // mesh gắn thẳng vào xương gốc không nói lên khớp nào
                if (part.role == Rig2DRole.Extra || _setup[bone].Parent < 0) continue;
                var main = part.role == Rig2DRole.Torso ? Rig2DBone.Chest : Rig2DRig.Chain(part)[0];
                if (_map[(int)main] == None || Depth(bone) < Depth(_map[(int)main])) _map[(int)main] = bone;
            }
            if (_map[(int)Rig2DBone.Chest] != None) _map[0] = _setup[_map[(int)Rig2DBone.Chest]].Parent;
            int Order(Rig2DRole a, Rig2DRole b) => rig.parts.Where(p => p.role == a || p.role == b).Select(p => p.order).DefaultIfEmpty(0).Max();
            _nearLeft = Order(Rig2DRole.UpperArmL, Rig2DRole.ArmL) >= Order(Rig2DRole.UpperArmR, Rig2DRole.ArmR);
            UnityEngine.Object.DestroyImmediate(rig);
            if (_map[(int)Rig2DBone.Chest] == None) throw new InvalidOperationException("Không nhận ra thân nhân vật trong file Spine (cần slot tên body, torso hoặc chest).");
        }

        // số cấp cha của xương
        private int Depth(int bone)
        {
            var depth = 0;
            for (int b = _setup[bone].Parent; b >= 0; b = _setup[b].Parent) depth++;
            return depth;
        }

        // gán anim gốc cho các clip của rig theo tên, anim lạ thành clip mới; trả số anim
        public int AssignTo(Rig2DRig rig)
        {
            var free = Names.ToList();
            foreach (var (words, clip) in Keywords)
            {
                var name = free.OrderBy(n => n.Length).FirstOrDefault(n => words.Split(' ').Any(w => n.ToLowerInvariant().TrimEnd("0123456789_- ".ToCharArray()) == w));
                name ??= free.OrderBy(n => n.Length).FirstOrDefault(n => words.Split(' ').Any(w => n.ToLowerInvariant().Split('_', '-', ' ').Contains(w)));
                if (name == null) continue;
                free.Remove(name);
                Use(rig, clip, name);
            }
            foreach (var name in free) Use(rig, SafeName(name), name);
            // chỉ có một anim di chuyển thì đi bộ dùng lại, chậm hơn
            var walk = rig.clips.Find(c => c.name == "Walk");
            var run = rig.clips.Find(c => c.name == "Run");
            if (walk.source.Length == 0 && run.source.Length > 0) (walk.source, walk.loop, walk.speed, walk.amplitude) = (run.source, true, 0.6f, 1f);
            return Names.Length;
        }

        // đặt nguồn chuyển động cho một clip, chưa có clip thì thêm
        private static void Use(Rig2DRig rig, string clip, string source)
        {
            var setting = rig.clips.Find(c => c.name == clip);
            if (setting == null) rig.clips.Add(setting = new Rig2DClipSetting { name = clip });
            (setting.source, setting.amplitude, setting.speed) = (source, 1f, 1f);
            setting.loop = clip is "Idle" or "Walk" or "Run" || source.ToLowerInvariant().Contains("loop");
        }

        // tên clip dùng được làm tên file, viết hoa chữ đầu
        private static string SafeName(string name)
        {
            name = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            return char.ToUpperInvariant(name[0]) + name[1..];
        }

        // áp một anim gốc lên bộ xương của rig
        public Rig2DClip Build(Rig2DRig rig, Rig2DClipSetting s)
        {
            if (Rig2DJson.Obj(_animations, s.source) is not { } animation) throw new InvalidOperationException($"File anim gốc không có '{s.source}'.");
            var tracks = Rig2DJson.Obj(animation, "bones") ?? new Dictionary<string, object>();
            var length = Mathf.Max(1f / Fps, Duration(tracks));
            var count = Mathf.Max(2, Mathf.CeilToInt(length * Fps) + 1);
            var speed = Mathf.Max(0.05f, s.speed);

            // bên gần người xem của file gốc áp vào bên gần của rig
            var swap = NearLeft(rig) != _nearLeft;
            var map = Enumerable.Range(0, Rig2DRig.BoneCount).Select(b => _map[swap ? Opposite(b) : b]).ToArray();
            // file của chính nhân vật thì cùng hướng nhìn; file khác coi như nhìn sang phải theo thói quen của Spine
            var flip = rig.motionFile != rig.spineFile && !rig.facingRight ? -1f : 1f;
            var scale = Height(rig) / Mathf.Max(1f, Height(map));
            var weaponHand = _weapon == None ? null : rig.parts.Find(p => p.use && p.role == Rig2DRole.Extra && p.bone is Rig2DBone.HandL or Rig2DBone.HandR);

            var rest = Fix(rig, map, flip);
            var world = new float[Rig2DRig.BoneCount];
            var local = new float[Rig2DRig.BoneCount][];
            for (int b = 0; b < local.Length; b++) local[b] = new float[count];
            Vector2[] hips = new Vector2[count], pos = new Vector2[Rig2DRig.BoneCount];
            var angle = new float[Rig2DRig.BoneCount];
            var rot = new float[Rig2DRig.BoneCount];
            for (int i = 0; i < count; i++)
            {
                var t = Mathf.Min(length, i / Fps);
                var pose = Rig2DSpine.ReadBones(_json, name => Pose(tracks, name, t));
                for (int b = 0; b < world.Length; b++)
                {
                    var from = weaponHand != null && b == (int)weaponHand.bone ? _weapon : map[b];
                    // khớp không có trong file gốc thì đi theo xương cha
                    world[b] = from == None ? b == 0 ? 0f : world[Rig2DRig.Parent(b)] : Turn(pose[from], _setup[from]) * flip + rest[b];
                }
                // neo theo ngực: nhiều file Spine dời thân và chân mà không dời xương hông
                int chest = map[(int)Rig2DBone.Chest];
                Vector2 Moved(int bone) => Vector2.Scale(pose[bone].At - _setup[bone].At, new Vector2(flip, 1f)) * scale;
                hips[i] = Moved(chest) + (rig.joints[1] - rig.joints[0]) - Rig2DRig.Rotate(rig.joints[1] - rig.joints[0], world[0]);
                foreach (var thigh in new[] { (int)Rig2DBone.ThighL, (int)Rig2DBone.ThighR })
                {
                    // chân liền một mảnh trong Spine co lại bằng cách dời xương; ở đây đổi thành gập gối
                    if (map[thigh] == None || map[thigh + 1] != None || map[thigh + 2] == None) continue;
                    var root = rig.joints[0] + hips[i] + Rig2DRig.Rotate(rig.joints[thigh] - rig.joints[0], world[0]);
                    Bend(rig, thigh, root, rig.joints[thigh + 2] + Moved(map[thigh + 2]), world);
                }
                for (int b = 0; b < world.Length; b++)
                {
                    var value = b == 0 ? world[0] : world[b] - world[Rig2DRig.Parent(b)];
                    // giữ góc liền mạch qua mốc 180 độ
                    local[b][i] = i == 0 ? Mathf.DeltaAngle(0f, value) : local[b][i - 1] + Mathf.DeltaAngle(local[b][i - 1], value);
                }
            }

            // biên độ phóng to phần chuyển động, giữ nguyên dáng đầu clip
            var amp = s.name == "Die" ? 1f : s.amplitude;
            var clip = new Rig2DClip { Name = s.name, Length = length / speed, Loop = s.loop };
            AnimationCurve Curve(Func<int, float> value, float tolerance) => Reduce(Enumerable.Range(0, count).Select(i => new Vector2(Mathf.Min(length, i / Fps) / speed, value(0) + (value(i) - value(0)) * amp)).ToArray(), tolerance);
            for (int b = 0; b < local.Length; b++)
            {
                var values = local[b];
                clip.Rot[b] = Curve(i => values[i], 0.4f);
            }
            var pixel = rig.Bounds().height * 0.001f;
            clip.HipsX = Curve(i => hips[i].x, pixel);
            clip.HipsY = Curve(i => hips[i].y, pixel);
            return clip;
        }

        // tay trái có nằm bên gần người xem không, xét theo thứ tự vẽ
        private static bool NearLeft(Rig2DRig rig)
        {
            int Order(Rig2DRole a, Rig2DRole b) => rig.parts.Where(p => p.use && (p.role == a || p.role == b)).Select(p => p.order).DefaultIfEmpty(0).Max();
            return Order(Rig2DRole.UpperArmL, Rig2DRole.ArmL) >= Order(Rig2DRole.UpperArmR, Rig2DRole.ArmR);
        }

        // xương cùng loại ở bên kia
        private static int Opposite(int bone) => (Rig2DBone)bone switch
        {
            >= Rig2DBone.UpperArmL and <= Rig2DBone.HandL or >= Rig2DBone.ThighL and <= Rig2DBone.FootL => bone + 3,
            >= Rig2DBone.UpperArmR and <= Rig2DBone.HandR or >= Rig2DBone.ThighR and <= Rig2DBone.FootR => bone - 3,
            _ => bone
        };

        // chiều cao từ cổ chân (không có thì hông) tới cổ của rig
        private static float Height(Rig2DRig rig) => rig.joints[(int)Rig2DBone.Head].y - Mathf.Min(rig.joints[(int)Rig2DBone.FootL].y, rig.joints[(int)Rig2DBone.FootR].y);

        // chiều cao tương ứng trong file gốc
        private float Height(int[] map)
        {
            var head = map[(int)Rig2DBone.Head] == None ? map[(int)Rig2DBone.Chest] : map[(int)Rig2DBone.Head];
            var feet = new[] { map[(int)Rig2DBone.FootL], map[(int)Rig2DBone.FootR] }.Where(b => b != None).DefaultIfEmpty(map[0]).Min(b => _setup[b].At.y);
            return _setup[head].At.y - feet;
        }

        // góc bù khi dáng gốc của hai nhân vật khác nhau (T-pose, tay buông); bàn tay và bàn chân theo khúc trước nó
        private float[] Fix(Rig2DRig rig, int[] map, float flip)
        {
            var fix = new float[Rig2DRig.BoneCount];
            foreach (var first in new[] { (int)Rig2DBone.UpperArmL, (int)Rig2DBone.UpperArmR, (int)Rig2DBone.ThighL, (int)Rig2DBone.ThighR })
            {
                var arm = first is (int)Rig2DBone.UpperArmL or (int)Rig2DBone.UpperArmR;
                for (int b = first; b < first + 2; b++)
                {
                    // chi liền một mảnh trong file gốc: so từ gốc tới ngọn
                    var end = map[b + 1] != None ? b + 1 : b + 2;
                    if (map[b] == None || end > first + 2 || map[end] == None) continue;
                    var from = Vector2.Scale(_setup[map[end]].At - _setup[map[b]].At, new Vector2(flip, 1f));
                    fix[b] = Vector2.SignedAngle(rig.joints[end] - rig.joints[b], from);
                }
                if (arm) fix[first + 2] = map[first + 1] != None ? fix[first + 1] : fix[first];
            }
            return fix;
        }

        // góc xương đã quay so với tư thế gốc
        private static float Turn(Rig2DSpine.Bone now, Rig2DSpine.Bone setup) => Mathf.DeltaAngle(Mathf.Atan2(setup.C, setup.A) * Mathf.Rad2Deg, Mathf.Atan2(now.C, now.A) * Mathf.Rad2Deg);

        // gập đùi và cẳng chân để cổ chân tới đúng chỗ, gối đưa ra trước mặt
        private static void Bend(Rig2DRig rig, int thigh, Vector2 root, Vector2 ankle, float[] world)
        {
            Vector2 upper = rig.joints[thigh + 1] - rig.joints[thigh], lower = rig.joints[thigh + 2] - rig.joints[thigh + 1];
            float a = upper.magnitude, b = lower.magnitude;
            var to = ankle - root;
            if (a < 1f || b < 1f || to.sqrMagnitude < 1f) return;
            var d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, a + b);
            var open = Mathf.Acos(Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f)) * Mathf.Rad2Deg * rig.Facing;
            var knee = Rig2DRig.Rotate(to.normalized * a, open);
            world[thigh] = Vector2.SignedAngle(upper, knee);
            world[thigh + 1] = Vector2.SignedAngle(lower, to.normalized * d - knee);
        }

        // thời điểm key cuối của các xương
        private static float Duration(Dictionary<string, object> tracks) => tracks.Values.OfType<Dictionary<string, object>>().SelectMany(t => t.Values).OfType<List<object>>().SelectMany(k => k).OfType<Dictionary<string, object>>().Select(k => Rig2DJson.Num(k, "time")).DefaultIfEmpty(0f).Max();

        // độ lệch của xương so với tư thế gốc tại thời điểm t
        private (float turn, Vector2 move, Vector2 scale) Pose(Dictionary<string, object> tracks, string bone, float t)
        {
            if (Rig2DJson.Obj(tracks, bone) is not { } track) return (0f, Vector2.zero, Vector2.one);
            var move = new Vector2(Value(track, "translate", "x", t, 0f, 0), Value(track, "translate", "y", t, 0f, 1));
            move += new Vector2(Value(track, "translatex", "value", t, 0f, 0), Value(track, "translatey", "value", t, 0f, 0));
            var scale = new Vector2(Value(track, "scale", "x", t, 1f, 0), Value(track, "scale", "y", t, 1f, 1));
            return (Value(track, "rotate", _absolute ? "value" : "angle", t, 0f, 0), move, scale);
        }

        // nội suy một thành phần của track; index là thứ tự thành phần trong đường cong 4.x
        private float Value(Dictionary<string, object> track, string kind, string field, float t, float missing, int index)
        {
            var keys = Rig2DJson.List(track, kind);
            if (keys.Count == 0) return missing;
            var i = keys.Count - 1;
            while (i > 0 && Rig2DJson.Num((Dictionary<string, object>)keys[i], "time") > t) i--;
            var key = (Dictionary<string, object>)keys[i];
            float start = Rig2DJson.Num(key, "time"), from = Rig2DJson.Num(key, field, missing);
            // trước key đầu, Spine giữ tư thế gốc
            if (t < start) return missing;
            if (i == keys.Count - 1) return from;
            var next = (Dictionary<string, object>)keys[i + 1];
            float end = Rig2DJson.Num(next, "time"), to = Rig2DJson.Num(next, field, missing);
            // Spine 3.x xoay theo đường ngắn nhất
            var change = field == "angle" ? Mathf.DeltaAngle(from, to) : to - from;
            var x = end > start ? (t - start) / (end - start) : 1f;
            key.TryGetValue("curve", out var curve);
            if (curve is string) return from;
            if (curve is double c1) return from + change * Bezier(x, (float)c1, Rig2DJson.Num(key, "c2"), Rig2DJson.Num(key, "c3", 1f), Rig2DJson.Num(key, "c4", 1f));
            if (curve is not List<object> list || list.Count < 4) return from + change * x;
            var o = list.Count >= index * 4 + 4 ? index * 4 : 0;
            float P(int n) => (float)(double)list[o + n];
            if (!_absolute) return from + change * Bezier(x, P(0), P(1), P(2), P(3));
            // 4.x ghi điểm điều khiển theo thời gian và giá trị thật
            if (Mathf.Abs(change) < 1e-4f || end <= start) return from;
            return from + change * Bezier(x, (P(0) - start) / (end - start), (P(1) - from) / change, (P(2) - start) / (end - start), (P(3) - from) / change);
        }

        // y của đường cong Bezier (0,0) tới (1,1) tại x
        private static float Bezier(float x, float x1, float y1, float x2, float y2)
        {
            float low = 0f, high = 1f;
            float At(float a, float b, float s) => 3f * (1f - s) * (1f - s) * s * a + 3f * (1f - s) * s * s * b + s * s * s;
            for (int i = 0; i < 16; i++)
            {
                var mid = (low + high) / 2f;
                if (At(x1, x2, mid) < x) low = mid;
                else high = mid;
            }
            return At(y1, y2, (low + high) / 2f);
        }

        // bỏ bớt key thẳng hàng trong sai số cho phép
        private static AnimationCurve Reduce(Vector2[] points, float tolerance)
        {
            var keep = new SortedSet<int> { 0, points.Length - 1 };
            var stack = new Stack<(int a, int b)>();
            stack.Push((0, points.Length - 1));
            while (stack.Count > 0)
            {
                var (a, b) = stack.Pop();
                var worst = tolerance;
                var at = None;
                for (int i = a + 1; i < b; i++)
                {
                    var line = Mathf.Lerp(points[a].y, points[b].y, Mathf.InverseLerp(points[a].x, points[b].x, points[i].x));
                    if (Mathf.Abs(points[i].y - line) <= worst) continue;
                    worst = Mathf.Abs(points[i].y - line);
                    at = i;
                }
                if (at == None) continue;
                keep.Add(at);
                stack.Push((a, at));
                stack.Push((at, b));
            }
            var curve = new AnimationCurve(keep.Select(i => new Keyframe(points[i].x, points[i].y)).ToArray());
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }
            return curve;
        }
    }
}
