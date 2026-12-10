#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Feeder.Json.Nodes;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor.Vfx
{
    // mesh VFX sinh bằng code (cung chém, vòng, đĩa, nón, trụ, vòm, cầu), lưu ở Assets/VFX/_Meshes/<name>.asset
    // uv: u chạy theo chiều quét/vòng quanh, v từ trong ra ngoài (phẳng) hoặc từ dưới lên (khối); alpha đỉnh mờ dần theo fade
    public static class VfxMeshes
    {
        public const string Folder = "Assets/VFX/_Meshes";

        public static readonly string[] Shapes = { "arc", "ring", "disc", "cone", "cylinder", "dome", "sphere" };

        static readonly string[] Keys = { "shape", "plane", "axis", "segments", "rings", "radius", "inner", "angle", "height", "top", "fade", "taper", "twist", "uv" };

        sealed class Recipe
        {
            public string Shape = "arc";
            public string Plane = "xy";
            public string Axis = "y";
            public string Uv = "radial";
            public int Segments = 32;
            public int Rings = 1;
            public float Radius = 1f;
            public float Inner = 0.6f;
            public float Angle = 160f;
            public float Height = 1f;
            public float Top = 1f;
            public float Fade;
            public float Taper;
            public float Twist;
        }

        sealed class Builder
        {
            public readonly List<Vector3> Vertices = new();
            public readonly List<Vector3> Normals = new();
            public readonly List<Vector2> Uvs = new();
            public readonly List<Color32> Colors = new();
            public readonly List<int> Triangles = new();
        }

        public static string PathOf(string name) => $"{Folder}/{name}.asset";

        // sinh mesh theo recipe, ghi đè mesh cùng tên mà vẫn giữ GUID
        public static string Create(string name, JsonObject recipe)
        {
            VfxJson.FileName(name, "name");
            VfxJson.CheckKeys(recipe, Keys, "mesh");
            var r = Parse(recipe);
            var b = new Builder();
            if (r.Shape is "arc" or "ring" or "disc") BuildFlat(r, b);
            else BuildRevolve(r, b);

            var path = PathOf(name);
            VfxJson.EnsureFolder(Folder);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var isNew = !existing;
            var mesh = isNew ? new Mesh() : existing!;
            mesh.Clear();
            mesh.name = name;
            mesh.SetVertices(b.Vertices);
            mesh.SetNormals(b.Normals);
            mesh.SetUVs(0, b.Uvs);
            mesh.SetColors(b.Colors);
            mesh.SetTriangles(b.Triangles, 0);
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            else
            {
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(mesh);
            }
            VfxJson.SaveRecipe(path, recipe);
            return $"{path} ({b.Vertices.Count} vertices, {b.Triangles.Count / 3} tris)";
        }

        // danh sách mesh VFX kèm recipe
        public static List<string> List()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) return new List<string>();
            return AssetDatabase.FindAssets("t:Mesh", new[] { Folder }).Select(AssetDatabase.GUIDToAssetPath).Select(p => $"{p} {VfxJson.RecipeOf(p)}").ToList();
        }

        // đặt mặc định theo hình rồi đọc các key người dùng truyền
        static Recipe Parse(JsonObject o)
        {
            var r = new Recipe();
            if (!o.ContainsKey("shape")) throw new ArgumentException($"mesh cần 'shape': {string.Join("|", Shapes)}");
            r.Shape = VfxJson.Str(o["shape"], "shape").ToLowerInvariant();
            if (!Shapes.Contains(r.Shape)) throw new ArgumentException($"shape '{r.Shape}' không hợp lệ. Hợp lệ: {string.Join("|", Shapes)}");
            Defaults(r);
            foreach (var kv in o)
            {
                var v = kv.Value;
                switch (kv.Key)
                {
                    case "plane": r.Plane = OneOf(VfxJson.Str(v, "plane"), "plane", "xy", "xz"); break;
                    case "axis": r.Axis = OneOf(VfxJson.Str(v, "axis"), "axis", "x", "y", "z"); break;
                    case "uv": r.Uv = OneOf(VfxJson.Str(v, "uv"), "uv", "radial", "planar"); break;
                    case "segments": r.Segments = Mathf.Clamp((int)VfxJson.Num(v, "segments"), 3, 256); break;
                    case "rings": r.Rings = Mathf.Clamp((int)VfxJson.Num(v, "rings"), 1, 64); break;
                    case "radius": r.Radius = Mathf.Max(0.001f, VfxJson.Num(v, "radius")); break;
                    case "inner": r.Inner = Mathf.Max(0f, VfxJson.Num(v, "inner")); break;
                    case "angle": r.Angle = Mathf.Clamp(VfxJson.Num(v, "angle"), 1f, 360f); break;
                    case "height": r.Height = Mathf.Max(0.001f, VfxJson.Num(v, "height")); break;
                    case "top": r.Top = Mathf.Max(0f, VfxJson.Num(v, "top")); break;
                    case "fade": r.Fade = Mathf.Clamp(VfxJson.Num(v, "fade"), 0f, 0.5f); break;
                    case "taper": r.Taper = Mathf.Clamp01(VfxJson.Num(v, "taper")); break;
                    case "twist": r.Twist = VfxJson.Num(v, "twist"); break;
                }
            }
            r.Inner = Mathf.Min(r.Inner, r.Radius);
            return r;
        }

        // mặc định hợp lý cho từng hình
        static void Defaults(Recipe r)
        {
            switch (r.Shape)
            {
                case "arc":
                    r.Inner = 0.6f;
                    r.Angle = 160f;
                    r.Taper = 0.7f;
                    r.Fade = 0.15f;
                    break;
                case "ring":
                    r.Inner = 0.8f;
                    r.Angle = 360f;
                    r.Segments = 48;
                    break;
                case "disc":
                    r.Inner = 0f;
                    r.Angle = 360f;
                    r.Segments = 48;
                    break;
                case "cone":
                    r.Top = 0f;
                    r.Angle = 360f;
                    break;
                case "cylinder":
                    r.Angle = 360f;
                    break;
                case "dome":
                    r.Angle = 360f;
                    r.Rings = 8;
                    break;
                case "sphere":
                    r.Angle = 360f;
                    r.Rings = 12;
                    break;
            }
        }

        // hình phẳng: cung, vòng, đĩa; xy hướng sang +X và quay mặt về camera 2D, xz nằm trên mặt đất hướng +Z
        static void BuildFlat(Recipe r, Builder b)
        {
            var isXz = r.Plane == "xz";
            var normal = isXz ? Vector3.up : Vector3.back;
            var center = isXz ? 90f : 0f;
            var width = r.Radius - r.Inner;
            for (var i = 0; i <= r.Segments; i++)
            {
                var t = (float)i / r.Segments;
                var a = (center - r.Angle * 0.5f + t * r.Angle) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var inner = r.Radius - width * Mathf.Lerp(1f, Mathf.Sin(Mathf.PI * t), r.Taper);
                var alpha = EndFade(t, r.Fade, r.Angle < 360f);
                for (var k = 0; k <= r.Rings; k++)
                {
                    var s = (float)k / r.Rings;
                    var p = dir * Mathf.Lerp(inner, r.Radius, s);
                    b.Vertices.Add(isXz ? new Vector3(p.x, 0f, p.y) : new Vector3(p.x, p.y, 0f));
                    b.Normals.Add(normal);
                    b.Uvs.Add(r.Uv == "planar" ? new Vector2(p.x / (2f * r.Radius) + 0.5f, p.y / (2f * r.Radius) + 0.5f) : new Vector2(t, s));
                    b.Colors.Add(new Color(1f, 1f, 1f, alpha));
                }
            }
            Grid(b, r.Segments, r.Rings, isXz);
        }

        // khối tròn xoay: nón, trụ, vòm, cầu quanh trục y rồi xoay theo axis
        static void BuildRevolve(Recipe r, Builder b)
        {
            var rot = r.Axis switch { "z" => Quaternion.Euler(90f, 0f, 0f), "x" => Quaternion.Euler(0f, 0f, -90f), _ => Quaternion.identity };
            var slope = (r.Radius - r.Radius * r.Top) / r.Height;
            for (var i = 0; i <= r.Segments; i++)
            {
                var u = (float)i / r.Segments;
                for (var k = 0; k <= r.Rings; k++)
                {
                    var v = (float)k / r.Rings;
                    var a = (u * r.Angle + r.Twist * v) * Mathf.Deg2Rad;
                    var (radius, y, ny) = Profile(r, v, slope);
                    var p = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
                    var n = r.Shape is "dome" or "sphere" ? p.normalized : new Vector3(Mathf.Cos(a), ny, Mathf.Sin(a)).normalized;
                    b.Vertices.Add(rot * p);
                    b.Normals.Add(rot * n);
                    b.Uvs.Add(new Vector2(u, v));
                    b.Colors.Add(new Color(1f, 1f, 1f, EndFade(v, r.Fade, true)));
                }
            }
            Grid(b, r.Segments, r.Rings, false);
        }

        // bán kính, độ cao và độ dốc pháp tuyến tại v (0 = đáy, 1 = đỉnh)
        static (float radius, float y, float ny) Profile(Recipe r, float v, float slope)
        {
            switch (r.Shape)
            {
                case "dome":
                {
                    var lat = v * Mathf.PI * 0.5f;
                    return (r.Radius * Mathf.Cos(lat), r.Radius * Mathf.Sin(lat), 0f);
                }
                case "sphere":
                {
                    var lat = (v - 0.5f) * Mathf.PI;
                    return (r.Radius * Mathf.Cos(lat), r.Radius * Mathf.Sin(lat), 0f);
                }
                default:
                    return (r.Radius * Mathf.Lerp(1f, r.Top, v), r.Height * v, slope);
            }
        }

        // alpha mờ dần ở hai đầu
        static float EndFade(float t, float fade, bool apply)
        {
            if (!apply || fade <= 0f) return 1f;
            return Mathf.SmoothStep(0f, 1f, t / fade) * Mathf.SmoothStep(0f, 1f, (1f - t) / fade);
        }

        // nối lưới (segments+1) x (rings+1) đỉnh thành tam giác
        static void Grid(Builder b, int segments, int rings, bool flip)
        {
            var stride = rings + 1;
            for (var i = 0; i < segments; i++)
            for (var k = 0; k < rings; k++)
            {
                var a = i * stride + k;
                var c = a + stride;
                if (flip) AddQuad(b, a, a + 1, c + 1, c);
                else AddQuad(b, a, c, c + 1, a + 1);
            }
        }

        // thêm hai tam giác của một ô
        static void AddQuad(Builder b, int p0, int p1, int p2, int p3)
        {
            b.Triangles.Add(p0);
            b.Triangles.Add(p1);
            b.Triangles.Add(p2);
            b.Triangles.Add(p0);
            b.Triangles.Add(p2);
            b.Triangles.Add(p3);
        }

        // kiểm tra giá trị nằm trong danh sách cho phép
        static string OneOf(string value, string key, params string[] valid)
        {
            value = value.ToLowerInvariant();
            if (valid.Contains(value)) return value;
            throw new ArgumentException($"'{key}' không hợp lệ: '{value}'. Hợp lệ: {string.Join("|", valid)}");
        }
    }
}
