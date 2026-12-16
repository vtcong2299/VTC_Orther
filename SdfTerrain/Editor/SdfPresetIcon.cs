using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Sdf.Editor
{
    // ảnh nhỏ 3D của preset địa hình, dựng bằng raymarch chính trường SDF của preset trên một miếng đất
    internal static class SdfPresetIcon
    {
        private const int Width = 128;
        private const int Height = 96;
        private const int Steps = 80;
        private static readonly Dictionary<GameObject, Texture2D> Cache = new();
        private static readonly Vector3 ViewDir = new Vector3(-0.62f, -0.62f, 1f).normalized;
        private static readonly Vector3 LightDir = new Vector3(0.9f, 0.75f, 0.1f).normalized;
        private static readonly Color TopColor = new(0.36f, 0.64f, 0.27f);
        private static readonly Color HighColor = new(0.72f, 0.88f, 0.42f);
        private static readonly Color SideColor = new(0.6f, 0.43f, 0.29f);
        private static readonly Color DeepColor = new(0.33f, 0.23f, 0.16f);

        // ảnh của preset, dựng 1 lần rồi giữ lại
        public static Texture2D Get(GameObject prefab)
        {
            if (Cache.TryGetValue(prefab, out var tex) && tex) return tex;
            tex = Render(prefab);
            Cache[prefab] = tex;
            return tex;
        }

        // xoá ảnh đã dựng (khi preset đổi)
        public static void Clear()
        {
            foreach (var t in Cache.Values)
            {
                if (t) Object.DestroyImmediate(t);
            }
            Cache.Clear();
        }

        // dựng ảnh: miếng đất vuông có shape đắp/khoét, nhìn chéo từ trên xuống
        private static Texture2D Render(GameObject prefab)
        {
            var field = BuildField(prefab, out var half, out var top);
            var ids = new List<int>(field.Shapes.Length);
            for (var i = 0; i < field.Shapes.Length; i++) ids.Add(i);
            var depth = Mathf.Max(half * 0.22f, 0.4f);

            var right = Vector3.Cross(Vector3.up, ViewDir).normalized;
            var up = Vector3.Cross(ViewDir, right);
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (var k = 0; k < 8; k++)
            {
                var p = new Vector3((k & 1) == 0 ? -half : half, (k & 2) == 0 ? -depth : top, (k & 4) == 0 ? -half : half);
                var s = new Vector2(Vector3.Dot(p, right), Vector3.Dot(p, up));
                min = Vector2.Min(min, s);
                max = Vector2.Max(max, s);
            }
            var center = (min + max) * 0.5f;
            var scale = Mathf.Max((max.x - min.x) / (Width - 8f), (max.y - min.y) / (Height - 8f));
            var far = half * 6f + top;
            var hitEps = half * 0.004f;

            var pixels = new Color[Width * Height];
            for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var o = right * (center.x + (x - Width * 0.5f) * scale) + up * (center.y + (y - Height * 0.5f) * scale) - ViewDir * far;
                pixels[y * Width + x] = March(field, ids, o, far * 2f, hitEps, depth, half, top);
            }
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        // một tia: đi theo khoảng cách SDF tới khi chạm đất, tô màu theo hướng mặt và độ khuất
        private static Color March(SdfField field, List<int> ids, Vector3 o, float maxT, float eps, float depth, float half, float top)
        {
            var t = 0f;
            for (var i = 0; i < Steps && t < maxT; i++)
            {
                var p = o + ViewDir * t;
                var d = Dist(field, ids, p, depth);
                if (d < eps)
                {
                    var n = field.Gradient(p, ids, eps * 4f);
                    if (p.y < -depth + eps * 4f) n = Vector3.down;
                    var light = 0.3f + 0.85f * Mathf.Max(0f, Vector3.Dot(n, LightDir));
                    var ao = Occlusion(field, ids, p, n, depth, half * 0.06f);
                    var c = n.y > 0.55f ? Color.Lerp(TopColor, HighColor, Mathf.Clamp01(p.y / top)) : p.y < -depth * 0.5f ? DeepColor : SideColor;
                    c *= light * ao;
                    c.a = 1f;
                    return c;
                }
                t += Mathf.Max(d * 0.9f, eps);
            }
            return Color.clear;
        }

        // khoảng cách tới miếng đất có đáy ở độ sâu depth
        private static float Dist(SdfField field, List<int> ids, Vector3 p, float depth) => Mathf.Max(field.Eval(p, ids), -(p.y + depth));

        // tối dần ở chỗ hõm (lòng hang, chân đồi)
        private static float Occlusion(SdfField field, List<int> ids, Vector3 p, Vector3 n, float depth, float step)
        {
            var occ = 0f;
            for (var k = 1; k <= 3; k++)
            {
                var h = step * k;
                occ += (h - Dist(field, ids, p + n * h, depth)) / (h * k);
            }
            return Mathf.Clamp(1f - occ * 0.35f, 0.35f, 1f);
        }

        // gom shape của preset thành trường SDF có mặt đất y = 0, cắt thành miếng vuông nửa cạnh half
        private static SdfField BuildField(GameObject prefab, out float half, out float top)
        {
            var root = prefab.transform;
            var list = new List<SdfShapeData>();
            var bmin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var bmax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (var pass = 0; pass < 2; pass++)
            {
                foreach (var c in prefab.GetComponentsInChildren<SdfShape>(true))
                {
                    if (c.IsSubtract != (pass == 1)) continue;
                    var ct = c.transform;
                    var s = ct.lossyScale;
                    list.Add(new SdfShapeData
                    {
                        Type = c.Type,
                        IsSubtract = c.IsSubtract,
                        Pos = ct.position - root.position,
                        InvRot = Quaternion.Inverse(ct.rotation),
                        Size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)),
                        Smooth = c.Smooth,
                        Round = c.Roundness,
                    });
                    for (var k = 0; k < 8; k++)
                    {
                        var p = ct.TransformPoint(new Vector3((k & 1) - 0.5f, ((k >> 1) & 1) - 0.5f, ((k >> 2) & 1) - 0.5f)) - root.position;
                        bmin = Vector3.Min(bmin, p);
                        bmax = Vector3.Max(bmax, p);
                    }
                }
            }
            if (list.Count == 0)
            {
                bmin = -Vector3.one;
                bmax = Vector3.one;
            }

            var shift = new Vector3((bmin.x + bmax.x) * 0.5f, 0f, (bmin.z + bmax.z) * 0.5f);
            var shapes = list.ToArray();
            for (var i = 0; i < shapes.Length; i++) shapes[i].Pos -= shift;
            half = Mathf.Max(bmax.x - bmin.x, bmax.z - bmin.z) * 0.5f + Mathf.Max(1f, (bmax.x - bmin.x) * 0.12f);
            top = Mathf.Max(bmax.y, 0.5f);
            return new SdfField
            {
                Shapes = shapes,
                HasGround = true,
                GroundY = 0f,
                NoiseHeight = 0f,
                NoiseScale = 1f,
                IsCloseEdges = true,
                CloseHalf = new Vector3(half, 1e5f, half),
            };
        }

        // dựng lại ảnh khi project đổi (sửa preset)
        [InitializeOnLoadMethod]
        private static void Hook() => EditorApplication.projectChanged += Clear;
    }
}
