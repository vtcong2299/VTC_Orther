using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // Lưới tam giác bám vùng có hình của một part, kèm trọng số theo chuỗi xương
    public class Rig2DMesh
    {
        private const byte AlphaCut = 8;

        // toạ độ pixel tính từ góc dưới-trái của part
        public readonly List<Vector2> Verts = new();
        public readonly List<int> Tris = new();
        public readonly List<Vector2Int> Edges = new();
        public readonly List<BoneWeight> Weights = new();
        public readonly Rig2DBone[] Bones;

        // dựng lưới ô vuông rồi chia trọng số
        public Rig2DMesh(Rig2DRig rig, Rig2DPart part)
        {
            Bones = Rig2DRig.Chain(part);
            int w = part.Tex.width, h = part.Tex.height;
            var px = part.Tex.GetPixels32();
            var step = Mathf.Max(4f, Mathf.Max(w, h) / (Bones.Length > 1 ? 16f : 6f));
            int nx = Mathf.Max(1, Mathf.CeilToInt(w / step)), ny = Mathf.Max(1, Mathf.CeilToInt(h / step));
            var ids = new Dictionary<Vector2Int, int>();
            var edges = new Dictionary<Vector2Int, int>();
            for (int y = 0; y < ny; y++)
            {
                for (int x = 0; x < nx; x++)
                {
                    if (!HasPixel(px, w, x * w / nx, (x + 1) * w / nx, y * h / ny, (y + 1) * h / ny)) continue;
                    int a = Vertex(ids, x, y, nx, ny, w, h), b = Vertex(ids, x, y + 1, nx, ny, w, h);
                    int c = Vertex(ids, x + 1, y + 1, nx, ny, w, h), d = Vertex(ids, x + 1, y, nx, ny, w, h);
                    Tris.AddRange(new[] { a, b, c, a, c, d });
                    Count(edges, a, b);
                    Count(edges, b, c);
                    Count(edges, c, d);
                    Count(edges, d, a);
                }
            }
            foreach (var e in edges)
            {
                if (e.Value == 1) Edges.Add(e.Key);
            }
            var min = part.Rect.min;
            foreach (var v in Verts) Weights.Add(Weight(rig, min + v));
        }

        // vị trí đỉnh sau khi xương biến dạng; min = góc dưới-trái của part
        public Vector2 Skin(Rig2DRig rig, int i, Vector2 min, Vector2[] pos, float[] angle)
        {
            var w = Weights[i];
            var rest = min + Verts[i];
            var result = Vector2.zero;
            Add((int)Bones[w.boneIndex0], w.weight0);
            Add((int)Bones[w.boneIndex1], w.weight1);
            Add((int)Bones[w.boneIndex2], w.weight2);
            return result;

            void Add(int bone, float weight)
            {
                if (weight > 0f) result += (pos[bone] + Rig2DRig.Rotate(rest - rig.joints[bone], angle[bone])) * weight;
            }
        }

        // ô có pixel nhìn thấy được không
        private static bool HasPixel(Color32[] px, int w, int x0, int x1, int y0, int y1)
        {
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    if (px[y * w + x].a > AlphaCut) return true;
                }
            }
            return false;
        }

        // lấy đỉnh ở nút lưới, chưa có thì tạo
        private int Vertex(Dictionary<Vector2Int, int> ids, int x, int y, int nx, int ny, int w, int h)
        {
            var key = new Vector2Int(x, y);
            if (ids.TryGetValue(key, out var id)) return id;
            ids[key] = id = Verts.Count;
            Verts.Add(new Vector2(x * w / nx, y * h / ny));
            return id;
        }

        // đếm số ô dùng chung cạnh, cạnh đếm 1 là viền
        private static void Count(Dictionary<Vector2Int, int> edges, int a, int b)
        {
            var key = new Vector2Int(Mathf.Min(a, b), Mathf.Max(a, b));
            edges.TryGetValue(key, out var n);
            edges[key] = n + 1;
        }

        // chia trọng số mượt qua từng khớp dọc chuỗi xương
        private BoneWeight Weight(Rig2DRig rig, Vector2 p)
        {
            var w = new float[3];
            var rest = 1f;
            for (int i = 0; i < Bones.Length; i++)
            {
                if (i == Bones.Length - 1)
                {
                    w[i] = rest;
                    break;
                }
                int cur = (int)Bones[i], next = (int)Bones[i + 1];
                Vector2 a = rig.joints[next] - rig.joints[cur], b = rig.Tip(next) - rig.joints[next];
                var dir = (a.normalized + b.normalized).normalized;
                if (dir == Vector2.zero) dir = a.normalized;
                var radius = Mathf.Max(1f, 0.35f * Mathf.Min(a.magnitude, b.magnitude));
                var t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-radius, radius, Vector2.Dot(p - rig.joints[next], dir)));
                w[i] = rest * (1f - t);
                rest *= t;
            }
            return new BoneWeight { boneIndex0 = 0, weight0 = w[0], boneIndex1 = Bones.Length > 1 ? 1 : 0, weight1 = w[1], boneIndex2 = Bones.Length > 2 ? 2 : 0, weight2 = w[2] };
        }
    }
}
