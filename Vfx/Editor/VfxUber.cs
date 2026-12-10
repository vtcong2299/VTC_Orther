#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Feeder.Json.Nodes;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vtcong.Orther.Editor.Vfx
{
    // material VTC/VFX/Uber dựng từ recipe JSON, lưu ở Assets/VFX/_Materials/Uber/<name>.mat
    public static class VfxUber
    {
        public const string ShaderName = "VTC/VFX/Uber";
        public const string Folder = "Assets/VFX/_Materials/Uber";
        public const string RampFolder = "Assets/VFX/_Textures/Ramps";

        public static readonly string[] Keys =
        {
            "texture", "blend", "color", "intensity", "tiling", "scroll", "polar", "ramp", "mask", "maskTiling", "noise", "noiseTiling",
            "noiseScroll", "distort", "dissolve", "fresnel", "soft", "pixel", "custom", "cull", "ztest", "zwrite"
        };

        static readonly string[] DissolveKeys = { "amount", "soft", "edge", "edgeColor" };
        static readonly string[] PixelKeys = { "grid", "steps" };
        static readonly string[] Blends = { "add", "alpha", "premul", "mul" };

        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Intensity = Shader.PropertyToID("_Intensity");
        static readonly int BaseScroll = Shader.PropertyToID("_BaseScroll");
        static readonly int RampMap = Shader.PropertyToID("_RampMap");
        static readonly int MaskMap = Shader.PropertyToID("_MaskMap");
        static readonly int NoiseMap = Shader.PropertyToID("_NoiseMap");
        static readonly int NoiseScroll = Shader.PropertyToID("_NoiseScroll");
        static readonly int DistortStrength = Shader.PropertyToID("_DistortStrength");
        static readonly int Dissolve = Shader.PropertyToID("_Dissolve");
        static readonly int DissolveSoft = Shader.PropertyToID("_DissolveSoft");
        static readonly int EdgeWidth = Shader.PropertyToID("_EdgeWidth");
        static readonly int EdgeColor = Shader.PropertyToID("_EdgeColor");
        static readonly int FresnelPower = Shader.PropertyToID("_FresnelPower");
        static readonly int SoftDistance = Shader.PropertyToID("_SoftDistance");
        static readonly int PixelSize = Shader.PropertyToID("_PixelSize");
        static readonly int AlphaSteps = Shader.PropertyToID("_AlphaSteps");
        static readonly int Output = Shader.PropertyToID("_Output");
        static readonly int SrcBlend = Shader.PropertyToID("_SrcBlend");
        static readonly int DstBlend = Shader.PropertyToID("_DstBlend");
        static readonly int ZWrite = Shader.PropertyToID("_ZWrite");
        static readonly int Cull = Shader.PropertyToID("_Cull");
        static readonly int ZTest = Shader.PropertyToID("_ZTest");

        public static string PathOf(string name) => $"{Folder}/{name}.mat";

        // tạo hoặc cập nhật material uber theo recipe, giữ GUID cũ để prefab không mất tham chiếu
        public static string Create(string name, JsonObject recipe)
        {
            VfxJson.FileName(name, "name");
            VfxJson.CheckKeys(recipe, Keys, "uber");
            var fresh = new Material(FindShader()) { name = name };
            try
            {
                Apply(fresh, name, recipe);
                return Save(fresh, PathOf(name), recipe);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fresh);
            }
        }

        // tạo material uber ở đường dẫn bất kỳ cho texture có sẵn (dùng cho pixelfx)
        public static Material CreateAt(string path, Texture texture, string blend, bool pixel)
        {
            var recipe = new JsonObject { ["blend"] = blend };
            if (pixel) recipe["pixel"] = true;
            var fresh = new Material(FindShader()) { name = Path.GetFileNameWithoutExtension(path) };
            try
            {
                Apply(fresh, fresh.name, recipe);
                fresh.SetTexture(BaseMap, texture);
                Save(fresh, path, recipe);
                return AssetDatabase.LoadAssetAtPath<Material>(path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fresh);
            }
        }

        // texture clamp mà cuộn uv sẽ trượt ra ngoài ảnh và mất hình
        static void WarnClamp(Texture tex, string key)
        {
            if (!tex || tex.wrapMode != TextureWrapMode.Clamp) return;
            throw new ArgumentException($"'{key}' cuộn texture {tex.name} đang wrap Clamp: hình sẽ trượt mất. Dùng texture lặp được (vfx_noise, streak, trail...) hoặc đặt Wrap Mode = Repeat cho nó");
        }

        // bật đọc Custom1.xy của particle trên material và ghi vào recipe để lần tạo lại không mất
        public static void UseCustomData(Material mat)
        {
            Toggle(mat, "_UseCustom", "_CUSTOMDATA", true);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            var path = AssetDatabase.GetAssetPath(mat);
            var recipe = VfxJson.RecipeOf(path);
            if (!recipe.StartsWith("{")) return;
            var o = VfxJson.Parse(recipe, "recipe");
            if (o.ContainsKey("custom")) return;
            o["custom"] = true;
            VfxJson.SaveRecipe(path, o);
        }

        // danh sách material uber kèm recipe
        public static List<string> List()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) return new List<string>();
            return AssetDatabase.FindAssets("t:Material", new[] { Folder }).Select(AssetDatabase.GUIDToAssetPath).Select(p => $"{p} {VfxJson.RecipeOf(p)}").ToList();
        }

        // tìm shader uber, báo lỗi rõ nếu chưa import
        static Shader FindShader()
        {
            var shader = Shader.Find(ShaderName);
            if (!shader) throw new InvalidOperationException($"không thấy shader '{ShaderName}' (VTC_Orther/Vfx/Shaders). Chạy assets-refresh rồi thử lại");
            return shader;
        }

        // lưu material mới hoặc chép sang material đã có
        static string Save(Material fresh, string path, JsonObject recipe)
        {
            VfxJson.EnsureFolder(Path.GetDirectoryName(path)!.Replace('\\', '/'));
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing)
            {
                existing.shader = fresh.shader;
                existing.CopyPropertiesFromMaterial(fresh);
                existing.shaderKeywords = fresh.shaderKeywords;
                existing.renderQueue = fresh.renderQueue;
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssetIfDirty(existing);
            }
            else AssetDatabase.CreateAsset(new Material(fresh) { name = fresh.name }, path);
            VfxJson.SaveRecipe(path, recipe);
            return path;
        }

        // đổ toàn bộ recipe vào material
        static void Apply(Material mat, string name, JsonObject r)
        {
            mat.shaderKeywords = Array.Empty<string>();
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetTexture(BaseMap, VfxJson.Texture(r.ContainsKey("texture") ? VfxJson.Str(r["texture"], "texture") : "vfx_glow", "texture"));
            SetBlend(mat, r.ContainsKey("blend") ? VfxJson.Str(r["blend"], "blend") : "add");
            if (r.ContainsKey("color")) mat.SetColor(BaseColor, VfxJson.Color(r["color"], "color"));
            if (r.ContainsKey("intensity")) mat.SetFloat(Intensity, VfxJson.Num(r["intensity"], "intensity"));
            if (r.ContainsKey("tiling")) mat.SetTextureScale(BaseMap, VfxJson.Vec2(r["tiling"], "tiling"));
            if (r.ContainsKey("scroll")) mat.SetVector(BaseScroll, VfxJson.Vec2(r["scroll"], "scroll"));
            if (r.ContainsKey("scroll")) WarnClamp(mat.GetTexture(BaseMap), "scroll");
            Toggle(mat, "_Polar", "_POLAR", r.ContainsKey("polar") && VfxJson.Bool(r["polar"], "polar"));
            if (r.ContainsKey("ramp")) mat.SetTexture(RampMap, Ramp(name, r["ramp"]));
            Toggle(mat, "_UseRamp", "_RAMP", r.ContainsKey("ramp"));
            if (r.ContainsKey("mask")) mat.SetTexture(MaskMap, VfxJson.Texture(VfxJson.Str(r["mask"], "mask"), "mask"));
            if (r.ContainsKey("maskTiling")) mat.SetTextureScale(MaskMap, VfxJson.Vec2(r["maskTiling"], "maskTiling"));
            Toggle(mat, "_UseMask", "_MASK", r.ContainsKey("mask"));
            ApplyNoise(mat, r);
            ApplyDissolve(mat, r);
            if (r.ContainsKey("fresnel")) mat.SetFloat(FresnelPower, VfxJson.Num(r["fresnel"], "fresnel"));
            Toggle(mat, "_UseFresnel", "_FRESNEL", r.ContainsKey("fresnel"));
            if (r.ContainsKey("soft")) mat.SetFloat(SoftDistance, VfxJson.Num(r["soft"], "soft"));
            Toggle(mat, "_UseSoft", "_SOFTPARTICLES", r.ContainsKey("soft"));
            ApplyPixel(mat, r);
            Toggle(mat, "_UseCustom", "_CUSTOMDATA", r.ContainsKey("custom") && VfxJson.Bool(r["custom"], "custom"));
            if (r.ContainsKey("cull")) mat.SetFloat(Cull, (float)Parse<CullMode>(r["cull"], "cull"));
            if (r.ContainsKey("ztest")) mat.SetFloat(ZTest, (float)Parse<CompareFunction>(r["ztest"], "ztest"));
            if (r.ContainsKey("zwrite")) mat.SetFloat(ZWrite, VfxJson.Bool(r["zwrite"], "zwrite") ? 1f : 0f);
        }

        // đặt blend và keyword đầu ra tương ứng
        static void SetBlend(Material mat, string blend)
        {
            if (!Blends.Contains(blend)) throw new ArgumentException($"blend '{blend}' không hợp lệ. Hợp lệ: {string.Join("|", Blends)}");
            var (src, dst, output) = blend switch
            {
                "alpha" => (BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, 0),
                "premul" => (BlendMode.One, BlendMode.OneMinusSrcAlpha, 1),
                "mul" => (BlendMode.DstColor, BlendMode.Zero, 2),
                _ => (BlendMode.SrcAlpha, BlendMode.One, 0)
            };
            mat.SetFloat(SrcBlend, (float)src);
            mat.SetFloat(DstBlend, (float)dst);
            mat.SetFloat(Output, output);
            mat.DisableKeyword("_OUTPUT_NORMAL");
            mat.DisableKeyword("_OUTPUT_PREMUL");
            mat.DisableKeyword("_OUTPUT_MUL");
            mat.EnableKeyword(output switch { 1 => "_OUTPUT_PREMUL", 2 => "_OUTPUT_MUL", _ => "_OUTPUT_NORMAL" });
        }

        // noise dùng chung cho dissolve và distort
        static void ApplyNoise(Material mat, JsonObject r)
        {
            var needs = r.ContainsKey("distort") || r.ContainsKey("dissolve");
            if (r.ContainsKey("noise")) mat.SetTexture(NoiseMap, VfxJson.Texture(VfxJson.Str(r["noise"], "noise"), "noise"));
            else if (needs) mat.SetTexture(NoiseMap, VfxJson.DefaultNoise());
            if (r.ContainsKey("noiseTiling")) mat.SetTextureScale(NoiseMap, VfxJson.Vec2(r["noiseTiling"], "noiseTiling"));
            if (r.ContainsKey("noiseScroll")) mat.SetVector(NoiseScroll, VfxJson.Vec2(r["noiseScroll"], "noiseScroll"));
            if (r.ContainsKey("noiseScroll")) WarnClamp(mat.GetTexture(NoiseMap), "noiseScroll");
            if (r.ContainsKey("distort")) mat.SetFloat(DistortStrength, VfxJson.Num(r["distort"], "distort"));
            Toggle(mat, "_UseDistort", "_DISTORT", r.ContainsKey("distort"));
        }

        // dissolve: số = lượng tan, object = {amount, soft, edge, edgeColor}
        static void ApplyDissolve(Material mat, JsonObject r)
        {
            Toggle(mat, "_UseDissolve", "_DISSOLVE", r.ContainsKey("dissolve"));
            if (!r.ContainsKey("dissolve")) return;
            if (r["dissolve"] is not JsonObject d)
            {
                mat.SetFloat(Dissolve, VfxJson.Num(r["dissolve"], "dissolve"));
                return;
            }
            VfxJson.CheckKeys(d, DissolveKeys, "dissolve");
            if (d.ContainsKey("amount")) mat.SetFloat(Dissolve, VfxJson.Num(d["amount"], "dissolve.amount"));
            if (d.ContainsKey("soft")) mat.SetFloat(DissolveSoft, VfxJson.Num(d["soft"], "dissolve.soft"));
            if (d.ContainsKey("edge")) mat.SetFloat(EdgeWidth, VfxJson.Num(d["edge"], "dissolve.edge"));
            if (d.ContainsKey("edgeColor")) mat.SetColor(EdgeColor, VfxJson.Color(d["edgeColor"], "dissolve.edgeColor"));
        }

        // pixel: true hoặc {grid, steps}; grid 0 = theo kích thước texture
        static void ApplyPixel(Material mat, JsonObject r)
        {
            var on = r.ContainsKey("pixel") && (r["pixel"] is JsonObject || VfxJson.Bool(r["pixel"], "pixel"));
            Toggle(mat, "_UsePixel", "_PIXEL", on);
            if (r.ContainsKey("pixel") && r["pixel"] is JsonObject p)
            {
                VfxJson.CheckKeys(p, PixelKeys, "pixel");
                if (p.ContainsKey("grid")) mat.SetFloat(PixelSize, VfxJson.Num(p["grid"], "pixel.grid"));
                if (p.ContainsKey("steps")) mat.SetFloat(AlphaSteps, VfxJson.Num(p["steps"], "pixel.steps"));
            }
            if (!on) return;
            var tex = mat.GetTexture(BaseMap);
            if (tex && tex.filterMode != FilterMode.Point) Debug.LogWarning($"[VTC VFX] texture {tex.name} chưa để Point filter: dùng vtc-vfx action=pixel để có bản pixel sắc nét");
        }

        // ramp: danh sách màu sinh texture ngang, hoặc tên/đường dẫn texture có sẵn
        static Texture2D Ramp(string name, JsonNode? n)
        {
            var s = n is JsonValue ? VfxJson.Str(n, "ramp") : null;
            if (s != null && !s.Contains('#')) return VfxJson.Texture(s, "ramp");
            var colors = VfxJson.Colors(n, "ramp");
            const int width = 256;
            var tex = new Texture2D(width, 1, TextureFormat.RGBA32, false);
            var path = $"{RampFolder}/{name}_ramp.png";
            try
            {
                for (var x = 0; x < width; x++)
                {
                    var t = x / (width - 1f) * (colors.Count - 1);
                    var i = Mathf.Min((int)t, colors.Count - 2);
                    tex.SetPixel(x, 0, UnityEngine.Color.Lerp(colors[i], colors[i + 1], t - i));
                }
                tex.Apply();
                VfxJson.EnsureFolder(RampFolder);
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // bật/tắt một tính năng: float của toggle và keyword đi cùng
        static void Toggle(Material mat, string property, string keyword, bool on)
        {
            mat.SetFloat(property, on ? 1f : 0f);
            if (on) mat.EnableKeyword(keyword);
            else mat.DisableKeyword(keyword);
        }

        // đọc enum theo tên, không phân biệt hoa thường
        static T Parse<T>(JsonNode? n, string key) where T : struct, Enum
        {
            var s = VfxJson.Str(n, key);
            if (Enum.TryParse<T>(s, true, out var v)) return v;
            throw new ArgumentException($"'{key}' không hợp lệ: '{s}'. Hợp lệ: {string.Join("|", Enum.GetNames(typeof(T)))}");
        }
    }
}
