using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Sdf.Editor
{
    internal struct SdfShapeData
    {
        public SdfShapeType Type;
        public bool IsSubtract;
        public Vector3 Pos;
        public Quaternion InvRot;
        public Vector3 Size;
        public float Smooth;
        public float Round;
        public Vector3 BMin;
        public Vector3 BMax;

        // so sánh đủ mọi thông số ảnh hưởng tới mesh
        public bool SameAs(in SdfShapeData o) => Type == o.Type && IsSubtract == o.IsSubtract && Pos == o.Pos && InvRot == o.InvRot && Size == o.Size && Smooth == o.Smooth && Round == o.Round;
    }

    internal sealed class SdfField
    {
        private const float Far = 1e6f;

        public SdfShapeData[] Shapes;
        public bool HasGround;
        public float GroundY;
        public float NoiseHeight;
        public float NoiseScale;
        public bool IsCloseEdges;
        public Vector3 CloseHalf;

        private const float BandDrop = 0.2f;
        private const float BandRamp = 1.5f;
        public float[,,] Splat;
        public float SX0;
        public float SZ0;
        public float SStepX;
        public float SStepZ;
        public float[,] Heights;
        public float HX0;
        public float HZ0;
        public float HStepX;
        public float HStepZ;
        public Vector4 HoleLocal;

        // lấy mọi shape trong scene chạm vùng terrain, quy về local của terrain, shape đắp đứng trước
        public static SdfField From(SdfTerrain terrain, float margin, SdfShape[] all, bool isLoadBase = true)
        {
            var half = terrain.Size * 0.5f;
            var list = new List<SdfShapeData>(all.Length);
            for (var pass = 0; pass < 2; pass++)
            {
                foreach (var c in all)
                {
                    if (!c || !c.isActiveAndEnabled || c.IsSubtract != (pass == 1) || c.gameObject.scene != terrain.gameObject.scene) continue;
                    var d = ToLocal(terrain, c, margin);
                    if (!Overlaps(in d, half)) continue;
                    list.Add(d);
                }
            }

            var field = new SdfField
            {
                Shapes = list.ToArray(),
                HasGround = terrain.HasGround,
                GroundY = terrain.GroundHeight,
                NoiseHeight = terrain.NoiseHeight,
                NoiseScale = terrain.NoiseScale,
                IsCloseEdges = terrain.IsCloseEdges,
                CloseHalf = new Vector3(terrain.Size.x * 0.5f - terrain.VoxelSize * 1.01f, Far, terrain.Size.z * 0.5f - terrain.VoxelSize * 1.01f),
            };
            if (isLoadBase && terrain.BaseTerrain) field.LoadHeights(terrain, margin);
            return field;
        }

        // chép độ cao Unity Terrain quanh vùng SDF (toạ độ local), tắt tường bao
        public void LoadHeights(SdfTerrain terrain, float margin)
        {
            var bt = terrain.BaseTerrain;
            var td = bt.terrainData;
            var res = td.heightmapResolution;
            var size = td.size;
            var tpos = bt.GetPosition();
            var origin = terrain.transform.position;
            var half = terrain.Size * 0.5f + Vector3.one * margin;
            var stepX = size.x / (res - 1);
            var stepZ = size.z / (res - 1);

            var x0 = Mathf.Clamp(Mathf.FloorToInt((origin.x - half.x - tpos.x) / stepX), 0, res - 1);
            var x1 = Mathf.Clamp(Mathf.CeilToInt((origin.x + half.x - tpos.x) / stepX), 0, res - 1);
            var z0 = Mathf.Clamp(Mathf.FloorToInt((origin.z - half.z - tpos.z) / stepZ), 0, res - 1);
            var z1 = Mathf.Clamp(Mathf.CeilToInt((origin.z + half.z - tpos.z) / stepZ), 0, res - 1);
            if (x1 <= x0 || z1 <= z0) return;

            var raw = td.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
            var h = raw.GetLength(0);
            var w = raw.GetLength(1);
            Heights = new float[h, w];
            for (var z = 0; z < h; z++)
            for (var x = 0; x < w; x++)
                Heights[z, x] = raw[z, x] * size.y + tpos.y - origin.y;

            HX0 = tpos.x + x0 * stepX - origin.x;
            HZ0 = tpos.z + z0 * stepZ - origin.z;
            HStepX = stepX;
            HStepZ = stepZ;
            HasGround = true;
            IsCloseEdges = false;

            LoadSplat(terrain, new Rect(-half.x, -half.z, half.x * 2f, half.z * 2f));

            var r = terrain.HoleRect;
            var cellX = size.x / td.holesResolution;
            var cellZ = size.z / td.holesResolution;
            HoleLocal = new Vector4(tpos.x + r.xMin * cellX - origin.x, tpos.z + r.yMin * cellZ - origin.z, tpos.x + r.xMax * cellX - origin.x, tpos.z + r.yMax * cellZ - origin.z);
        }

        // chép lớp sơn Unity Terrain trong vùng xz local của terrain SDF
        private void LoadSplat(SdfTerrain terrain, Rect local)
        {
            var bt = terrain.BaseTerrain;
            var td = bt.terrainData;
            var size = td.size;
            var tpos = bt.GetPosition();
            var origin = terrain.transform.position;
            var ares = td.alphamapResolution;
            var asx = size.x / (ares - 1);
            var asz = size.z / (ares - 1);
            var ax0 = Mathf.Clamp(Mathf.FloorToInt((origin.x + local.xMin - tpos.x) / asx), 0, ares - 1);
            var ax1 = Mathf.Clamp(Mathf.CeilToInt((origin.x + local.xMax - tpos.x) / asx), 0, ares - 1);
            var az0 = Mathf.Clamp(Mathf.FloorToInt((origin.z + local.yMin - tpos.z) / asz), 0, ares - 1);
            var az1 = Mathf.Clamp(Mathf.CeilToInt((origin.z + local.yMax - tpos.z) / asz), 0, ares - 1);
            if (td.alphamapLayers == 0 || ax1 <= ax0 || az1 <= az0) return;
            Splat = td.GetAlphamaps(ax0, az0, ax1 - ax0 + 1, az1 - az0 + 1);
            SX0 = tpos.x + ax0 * asx - origin.x;
            SZ0 = tpos.z + az0 * asz - origin.z;
            SStepX = asx;
            SStepZ = asz;
        }

        // tỉ lệ 4 lớp sơn của Unity Terrain tại (x, z) local, không gắn terrain thì toàn lớp 0
        public Color SplatAt(float x, float z)
        {
            if (Splat == null) return new Color(1f, 0f, 0f, 0f);
            var h = Splat.GetLength(0);
            var w = Splat.GetLength(1);
            var layers = Mathf.Min(4, Splat.GetLength(2));
            var fx = Mathf.Clamp((x - SX0) / SStepX, 0f, w - 1.001f);
            var fz = Mathf.Clamp((z - SZ0) / SStepZ, 0f, h - 1.001f);
            var ix = (int)fx;
            var iz = (int)fz;
            var tx = fx - ix;
            var tz = fz - iz;
            var c = new Color(0f, 0f, 0f, 0f);
            for (var l = 0; l < layers; l++)
            {
                var a = Mathf.Lerp(Splat[iz, ix, l], Splat[iz, ix + 1, l], tx);
                var b = Mathf.Lerp(Splat[iz + 1, ix, l], Splat[iz + 1, ix + 1, l], tx);
                c[l] = Mathf.Lerp(a, b, tz);
            }
            return c;
        }

        // độ cao nền Unity Terrain tại (x, z) local, hạ mượt dần ngoài vùng lỗ để terrain che chỗ chồng mép
        private float BaseHeight(float x, float z)
        {
            var w = Heights.GetLength(1);
            var h = Heights.GetLength(0);
            var fx = Mathf.Clamp((x - HX0) / HStepX, 0f, w - 1.001f);
            var fz = Mathf.Clamp((z - HZ0) / HStepZ, 0f, h - 1.001f);
            var ix = (int)fx;
            var iz = (int)fz;
            var tx = fx - ix;
            var tz = fz - iz;
            var a = Mathf.Lerp(Heights[iz, ix], Heights[iz, ix + 1], tx);
            var b = Mathf.Lerp(Heights[iz + 1, ix], Heights[iz + 1, ix + 1], tx);
            var y = Mathf.Lerp(a, b, tz);
            var dx = Mathf.Max(HoleLocal.x - x, 0f, x - HoleLocal.z);
            var dz = Mathf.Max(HoleLocal.y - z, 0f, z - HoleLocal.w);
            var k = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) / BandRamp);
            return y - BandDrop * k * k * (3f - 2f * k);
        }

        // đổi một shape sang không gian local của terrain
        public static SdfShapeData ToLocal(SdfTerrain terrain, SdfShape c, float margin)
        {
            var t = terrain.transform;
            var invRot = Quaternion.Inverse(t.rotation);
            var ct = c.transform;
            var s = ct.lossyScale;
            var d = new SdfShapeData
            {
                Type = c.Type,
                IsSubtract = c.IsSubtract,
                Pos = invRot * (ct.position - t.position),
                InvRot = Quaternion.Inverse(invRot * ct.rotation),
                Size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)),
                Smooth = c.Smooth,
                Round = c.Roundness,
            };
            SetBounds(ref d, margin);
            return d;
        }

        // shape có chạm hộp terrain nửa cạnh half không
        public static bool Overlaps(in SdfShapeData d, Vector3 half) => d.BMax.x > -half.x && d.BMin.x < half.x && d.BMax.y > -half.y && d.BMin.y < half.y && d.BMax.z > -half.z && d.BMin.z < half.z;

        // tính AABB local của shape, nới thêm vùng hoà trộn
        private static void SetBounds(ref SdfShapeData d, float margin)
        {
            var half = d.Type is SdfShapeType.Capsule or SdfShapeType.Cylinder ? new Vector3(d.Size.x, d.Size.y, d.Size.x) * 0.5f : d.Size * 0.5f;
            var rot = Quaternion.Inverse(d.InvRot);
            var ext = Vector3.zero;
            for (var i = 0; i < 3; i++)
            {
                var axis = rot * new Vector3(i == 0 ? half.x : 0f, i == 1 ? half.y : 0f, i == 2 ? half.z : 0f);
                ext += new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z));
            }
            ext += Vector3.one * (d.Smooth + margin);
            d.BMin = d.Pos - ext;
            d.BMax = d.Pos + ext;
        }

        // lấy danh sách shape chạm vùng [min, max], giữ thứ tự đắp trước khoét sau
        public void Collect(Vector3 min, Vector3 max, List<int> ids)
        {
            ids.Clear();
            for (var i = 0; i < Shapes.Length; i++)
            {
                ref var s = ref Shapes[i];
                if (s.BMax.x < min.x || s.BMin.x > max.x || s.BMax.y < min.y || s.BMin.y > max.y || s.BMax.z < min.z || s.BMin.z > max.z) continue;
                ids.Add(i);
            }
        }

        // khoảng cách có dấu tại p, âm là trong đất
        public float Eval(Vector3 p, List<int> ids)
        {
            var d = Heights != null ? p.y - BaseHeight(p.x, p.z) : HasGround ? p.y - GroundY - Noise(p.x * NoiseScale, p.z * NoiseScale) * NoiseHeight : Far;
            for (var i = 0; i < ids.Count; i++)
            {
                ref var s = ref Shapes[ids[i]];
                var sd = Shape(in s, p);
                d = s.IsSubtract ? -SMin(-d, sd, s.Smooth) : SMin(d, sd, s.Smooth);
            }
            if (IsCloseEdges) d = Mathf.Max(d, Box(p, CloseHalf, 0f));
            return d;
        }

        // pháp tuyến bằng sai phân trung tâm
        public Vector3 Gradient(Vector3 p, List<int> ids, float e)
        {
            var g = new Vector3(
                Eval(new Vector3(p.x + e, p.y, p.z), ids) - Eval(new Vector3(p.x - e, p.y, p.z), ids),
                Eval(new Vector3(p.x, p.y + e, p.z), ids) - Eval(new Vector3(p.x, p.y - e, p.z), ids),
                Eval(new Vector3(p.x, p.y, p.z + e), ids) - Eval(new Vector3(p.x, p.y, p.z - e), ids));
            var m = g.magnitude;
            return m > 1e-6f ? g / m : Vector3.up;
        }

        // khoảng cách tới một shape
        private static float Shape(in SdfShapeData s, Vector3 world)
        {
            var p = s.InvRot * (world - s.Pos);
            switch (s.Type)
            {
                case SdfShapeType.Sphere:
                {
                    var r = s.Size * 0.5f;
                    var k0 = new Vector3(p.x / r.x, p.y / r.y, p.z / r.z).magnitude;
                    var k1 = new Vector3(p.x / (r.x * r.x), p.y / (r.y * r.y), p.z / (r.z * r.z)).magnitude;
                    return k1 > 1e-6f ? k0 * (k0 - 1f) / k1 : -Mathf.Min(r.x, Mathf.Min(r.y, r.z));
                }
                case SdfShapeType.Box:
                    return Box(p, s.Size * 0.5f, s.Round);
                case SdfShapeType.Capsule:
                {
                    var r = s.Size.x * 0.5f;
                    var h = Mathf.Max(s.Size.y * 0.5f - r, 0f);
                    p.y -= Mathf.Clamp(p.y, -h, h);
                    return p.magnitude - r;
                }
                default:
                {
                    var dx = new Vector2(p.x, p.z).magnitude - s.Size.x * 0.5f;
                    var dy = Mathf.Abs(p.y) - s.Size.y * 0.5f;
                    return Mathf.Min(Mathf.Max(dx, dy), 0f) + new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude;
                }
            }
        }

        // khoảng cách tới hộp bo góc
        private static float Box(Vector3 p, Vector3 half, float round)
        {
            round = Mathf.Min(round, Mathf.Min(half.x, Mathf.Min(half.y, half.z)));
            var qx = Mathf.Abs(p.x) - half.x + round;
            var qy = Mathf.Abs(p.y) - half.y + round;
            var qz = Mathf.Abs(p.z) - half.z + round;
            var outside = new Vector3(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f), Mathf.Max(qz, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, Mathf.Max(qy, qz)), 0f) - round;
        }

        // hợp mềm hai khoảng cách với bán kính hoà k
        private static float SMin(float a, float b, float k)
        {
            if (k <= 0f) return Mathf.Min(a, b);
            var h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k;
            return Mathf.Min(a, b) - h * h * k * 0.25f;
        }

        // value noise 2D trong khoảng -1..1
        private static float Noise(float x, float y)
        {
            var ix = Mathf.FloorToInt(x);
            var iy = Mathf.FloorToInt(y);
            var fx = x - ix;
            var fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            var a = Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx);
            var b = Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx);
            return Mathf.Lerp(a, b, fy);
        }

        // số giả ngẫu nhiên -1..1 theo toạ độ lưới
        private static float Hash(int x, int y)
        {
            var h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xffff) / 32767.5f - 1f;
        }
    }
}
