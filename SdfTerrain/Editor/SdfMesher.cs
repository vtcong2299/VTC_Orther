using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Sdf.Editor
{
    internal sealed class SdfChunkMesh
    {
        public Vector3Int Coord;
        public List<Vector3> Verts = new();
        public List<Vector3> Normals = new();
        public List<Color> Colors = new();
        public List<int> Tris = new();
    }

    internal static class SdfMesher
    {
        private static readonly int[] EdgeA = new int[12];
        private static readonly int[] EdgeB = new int[12];

        // dựng bảng 12 cạnh của một ô lập phương
        static SdfMesher()
        {
            var e = 0;
            for (var i = 0; i < 8; i++)
            {
                for (var bit = 1; bit < 8; bit <<= 1)
                {
                    if ((i & bit) != 0) continue;
                    EdgeA[e] = i;
                    EdgeB[e] = i | bit;
                    e++;
                }
            }
        }

        // dựng mesh một chunk bằng surface nets, toạ độ local của terrain
        public static SdfChunkMesh Build(SdfField field, Vector3Int coord, int n, float voxel, Vector3 gridMin)
        {
            var result = new SdfChunkMesh { Coord = coord };
            var start = gridMin + ((Vector3)(coord * n) - Vector3.one) * voxel;
            var ids = new List<int>();
            var margin = Vector3.one * voxel * 2f;
            field.Collect(start - margin, start + Vector3.one * ((n + 1) * voxel) + margin, ids);

            var p = n + 2;
            var pp = p * p;
            var sdf = new float[p * pp];
            var hasIn = false;
            var hasOut = false;
            for (var z = 0; z < p; z++)
            for (var y = 0; y < p; y++)
            for (var x = 0; x < p; x++)
            {
                var d = field.Eval(start + new Vector3(x, y, z) * voxel, ids);
                sdf[x + y * p + z * pp] = d;
                if (d < 0f) hasIn = true;
                else hasOut = true;
            }
            if (!hasIn || !hasOut) return result;

            var c = n + 1;
            var cc = c * c;
            var cellVert = new int[c * cc];
            var corner = new float[8];
            for (var z = 0; z < c; z++)
            for (var y = 0; y < c; y++)
            for (var x = 0; x < c; x++)
            {
                var ci = x + y * c + z * cc;
                cellVert[ci] = -1;
                var mask = 0;
                for (var k = 0; k < 8; k++)
                {
                    var v = sdf[(x + (k & 1)) + (y + ((k >> 1) & 1)) * p + (z + ((k >> 2) & 1)) * pp];
                    corner[k] = v;
                    if (v < 0f) mask |= 1 << k;
                }
                if (mask == 0 || mask == 255) continue;

                var sum = Vector3.zero;
                var count = 0;
                for (var e = 0; e < 12; e++)
                {
                    var a = corner[EdgeA[e]];
                    var b = corner[EdgeB[e]];
                    if (a < 0f == b < 0f) continue;
                    var t = a / (a - b);
                    sum += Vector3.Lerp(Offset(EdgeA[e]), Offset(EdgeB[e]), t);
                    count++;
                }
                var cellMin = start + new Vector3(x, y, z) * voxel;
                var pos = cellMin + sum / count * voxel;
                var g = field.Gradient(pos, ids, voxel * 0.25f);
                pos -= g * field.Eval(pos, ids);
                pos = Vector3.Max(cellMin, Vector3.Min(cellMin + Vector3.one * voxel, pos));

                cellVert[ci] = result.Verts.Count;
                result.Verts.Add(pos);
                result.Normals.Add(field.Gradient(pos, ids, voxel * 0.25f));
                result.Colors.Add(field.SplatAt(pos.x, pos.z));
            }

            for (var z = 1; z <= n; z++)
            for (var y = 1; y <= n; y++)
            for (var x = 1; x <= n; x++)
            {
                var s0 = sdf[x + y * p + z * pp];
                for (var axis = 0; axis < 3; axis++)
                {
                    var s1 = axis == 0 ? sdf[x + 1 + y * p + z * pp] : axis == 1 ? sdf[x + (y + 1) * p + z * pp] : sdf[x + y * p + (z + 1) * pp];
                    if (s0 < 0f == s1 < 0f) continue;
                    int a, b, d, e;
                    if (axis == 0)
                    {
                        a = Cell(x, y - 1, z - 1);
                        b = Cell(x, y, z - 1);
                        d = Cell(x, y, z);
                        e = Cell(x, y - 1, z);
                    }
                    else if (axis == 1)
                    {
                        a = Cell(x - 1, y, z - 1);
                        b = Cell(x, y, z - 1);
                        d = Cell(x, y, z);
                        e = Cell(x - 1, y, z);
                    }
                    else
                    {
                        a = Cell(x - 1, y - 1, z);
                        b = Cell(x, y - 1, z);
                        d = Cell(x, y, z);
                        e = Cell(x - 1, y, z);
                    }
                    if (a < 0 || b < 0 || d < 0 || e < 0) continue;

                    var want = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
                    if (s0 >= 0f) want = -want;
                    AddTri(result, a, b, d, want);
                    AddTri(result, a, d, e, want);
                }
            }
            return result;

            int Cell(int cx, int cy, int cz) => cellVert[cx + cy * c + cz * cc];
        }

        // vị trí góc k của ô đơn vị
        private static Vector3 Offset(int k) => new(k & 1, (k >> 1) & 1, (k >> 2) & 1);

        // thêm một tam giác, tự đảo chiều để mặt trước quay ra ngoài đất
        private static void AddTri(SdfChunkMesh m, int a, int b, int c, Vector3 want)
        {
            var va = m.Verts[a];
            var n = Vector3.Cross(m.Verts[b] - va, m.Verts[c] - va);
            if (n.sqrMagnitude < 1e-12f) return;
            var smooth = m.Normals[a] + m.Normals[b] + m.Normals[c];
            var isFlip = Vector3.Dot(n, smooth.sqrMagnitude > 1e-6f ? smooth : want) < 0f;
            m.Tris.Add(a);
            m.Tris.Add(isFlip ? c : b);
            m.Tris.Add(isFlip ? b : c);
        }
    }
}
