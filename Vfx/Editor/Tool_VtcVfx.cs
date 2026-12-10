#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Feeder.Json.Nodes;
using Feeder.MCP.Editor;
using Feeder.MCP.Editor.Vfx;
using Feeder.ToolHost;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor.Vfx
{
    // MCP tool bổ sung cho vfx-apply: material uber, mesh VFX, texture pixel, nhập hiệu ứng pixelfx
    [AiToolType]
    public class Tool_VtcVfx : MxProjectTool
    {
        public const string ToolId = "vtc-vfx";

        static readonly string[] Actions = { "uber", "streams", "mesh", "pixel", "pixelfx", "list" };
        static readonly string[] StreamKeys = { "dissolve", "offset" };

        static readonly List<ParticleSystemVertexStream> UberStreams = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.Custom1XY
        };

        // xuất prefab từ pixelfx (id, palette, thư mục, additive); assembly cầu nối gán khi có com.unity.2d.sprite
        public static Func<string, string, string, bool, string>? PixelFxExport;

        // liệt kê hiệu ứng pixelfx theo từ khoá
        public static Func<string, List<string>>? PixelFxList;

        [AiTool(ToolId, Title = TitlePrefix + "VTC VFX", Enabled = false)]
        [Description("Extra VFX building blocks for vfx-apply (assets are referenced by path in the spec). " +
                     "uber: material 'VTC/VFX/Uber' from recipe JSON {texture,blend:add|alpha|premul|mul,color:'#hex*hdr',intensity,tiling,scroll:[u,v],polar,ramp:'#c1,#c2,...',mask,maskTiling,noise,noiseTiling,noiseScroll,distort:0..1,dissolve:0..1|{amount,soft,edge,edgeColor},fresnel:power(mesh only),soft:distance,pixel:true|{grid,steps},cull,ztest,zwrite} -> Assets/VFX/_Materials/Uber/<name>.mat, use as emitter material. " +
                     "streams: after vfx-apply, set vertex streams on uber emitters of prefab 'path' and turn on custom data; optional recipe {dissolve:curve,offset:curve} over particle life (curve syntax as vfx-apply: 0.5 | [a,b] | \"0:0,0.6:0.1,1:1\"), dissolve adds to the material amount, offset shifts base U. " +
                     "mesh: {shape:arc|ring|disc|cone|cylinder|dome|sphere,plane:xy|xz,axis:x|y|z,segments,rings,radius,inner,angle,height,top,fade,taper,twist,uv:radial|planar} -> Assets/VFX/_Meshes/<name>.asset, use as renderer {renderMode:Mesh,mesh:path}; uv.x runs along the sweep, uv.y inner->outer/bottom->top. " +
                     "pixel: pixel-art copy of texture 'path' (name or Assets path), recipe {name,pixels:per-frame px,steps,dither,palette,cutoff}, point filter. " +
                     "pixelfx: import pixelfx effect 'name' (id like fire/torch) as particle prefab with a pixel uber material; palette, blend add|alpha, path = output folder. " +
                     "list: uber materials, meshes, or pixelfx effects matching 'name'.")]
        public string Vfx
        (
            [Description("uber | streams | mesh | pixel | pixelfx | list")] string action,
            [Description("uber/mesh: asset name. pixelfx: effect id (category/name). list: 'uber', 'mesh' or pixelfx search words.")] string? name = null,
            [Description("Recipe JSON for uber, streams, mesh or pixel. Only keys you need.")] string? recipe = null,
            [Description("streams: prefab path. pixel: source texture (name in Assets/VFX/_Textures or Assets/... path). pixelfx: output folder, default Assets/VFX/PixelFX.")] string? path = null,
            [Description("pixelfx: palette dark to bright, e.g. #102,#43a,#8cf,#fff. Empty = effect default.")] string? palette = null,
            [Description("pixelfx: add (glowing: fire, magic, lightning) or alpha (solid: smoke, dust, debris).")] string blend = "add"
        )
        {
            action = MxGuard.OneOf(action, Actions, nameof(action));
            return Run(() =>
            {
                switch (action)
                {
                    case "uber":
                    {
                        var mat = VfxUber.Create(MxGuard.NotEmpty(name, nameof(name), "fire_slash"), VfxJson.Parse(recipe, nameof(recipe)));
                        return $"{mat}\nuse in vfx-apply: \"material\":\"{mat}\". Dissolve/scroll per particle: run vtc-vfx action=streams on the prefab, then animate customData.";
                    }
                    case "streams":
                        return Streams(MxGuard.NotEmpty(path, nameof(path), "Assets/VFX/Slash.prefab"), VfxJson.Parse(recipe, nameof(recipe)));
                    case "mesh":
                    {
                        var mesh = VfxMeshes.Create(MxGuard.NotEmpty(name, nameof(name), "slash_arc"), VfxJson.Parse(recipe, nameof(recipe)));
                        return $"{mesh}\nuse in vfx-apply: \"renderer\":{{\"renderMode\":\"Mesh\",\"mesh\":\"{VfxMeshes.PathOf(name!)}\"}}";
                    }
                    case "pixel":
                        return VfxPixel.Create(MxGuard.NotEmpty(path, nameof(path), "vfx_glow"), VfxJson.Parse(recipe, nameof(recipe)));
                    case "pixelfx":
                    {
                        if (PixelFxExport == null) throw new ArgumentException("pixelfx cần com.unity.2d.sprite và pixelfx đã cài (VTC > Add Package > PixelFX)");
                        var id = MxGuard.NotEmpty(name, nameof(name), "fire/torch");
                        var additive = MxGuard.OneOf(blend, new[] { "add", "alpha" }, nameof(blend)) == "add";
                        var prefab = PixelFxExport(id, palette ?? "", string.IsNullOrWhiteSpace(path) ? "Assets/VFX/PixelFX" : path!, additive);
                        return $"{prefab}\npreview with vfx-preview path={prefab}; patch with vfx-apply (emitter is the root).";
                    }
                    default:
                        return List(name ?? "");
                }
            });
        }

        // gán vertex stream cho mọi emitter dùng material uber trong prefab, đặt curve Custom1 (dissolve, offset U) và bật đọc custom data trên material
        static string Streams(string prefabPath, JsonObject recipe)
        {
            VfxJson.CheckKeys(recipe, StreamKeys, "streams");
            var dissolve = recipe.ContainsKey("dissolve") ? Curve(recipe["dissolve"], "dissolve") : (ParticleSystem.MinMaxCurve?)null;
            var offset = recipe.ContainsKey("offset") ? Curve(recipe["offset"], "offset") : (ParticleSystem.MinMaxCurve?)null;
            var changed = new List<string>();
            var materials = new HashSet<Material>();
            Mx.EditPrefab(prefabPath, root =>
            {
                foreach (var renderer in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
                {
                    if (!IsUber(renderer.sharedMaterial) && !IsUber(renderer.trailMaterial)) continue;
                    renderer.SetActiveVertexStreams(UberStreams);
                    if (dissolve.HasValue || offset.HasValue) SetCustom(renderer.GetComponent<ParticleSystem>(), dissolve, offset);
                    if (IsUber(renderer.sharedMaterial)) materials.Add(renderer.sharedMaterial);
                    if (IsUber(renderer.trailMaterial)) materials.Add(renderer.trailMaterial);
                    changed.Add(renderer.name);
                }
            });
            foreach (var mat in materials) VfxUber.UseCustomData(mat);
            return changed.Count == 0 ? $"{prefabPath}: không có emitter nào dùng VTC/VFX/Uber" : $"{prefabPath}: streams Position,Normal,Color,UV,Custom1.xy -> {string.Join(", ", changed)}";
        }

        // ghi curve vào Custom1.x (dissolve) và Custom1.y (offset U), giữ thành phần không truyền
        static void SetCustom(ParticleSystem ps, ParticleSystem.MinMaxCurve? dissolve, ParticleSystem.MinMaxCurve? offset)
        {
            var custom = ps.customData;
            custom.enabled = true;
            custom.SetMode(ParticleSystemCustomData.Custom1, ParticleSystemCustomDataMode.Vector);
            custom.SetVectorComponentCount(ParticleSystemCustomData.Custom1, 2);
            if (dissolve.HasValue) custom.SetVector(ParticleSystemCustomData.Custom1, 0, dissolve.Value);
            if (offset.HasValue) custom.SetVector(ParticleSystemCustomData.Custom1, 1, offset.Value);
        }

        // đọc curve theo cú pháp của vfx-apply: số, [min,max], "t:v,t:v" hoặc {c,m}
        static ParticleSystem.MinMaxCurve Curve(JsonNode? n, string key)
        {
            try
            {
                return VfxCodec.DecodeMinMax(n, key);
            }
            catch (FormatException e)
            {
                throw new ArgumentException(e.Message);
            }
        }

        // material có dùng shader uber không
        static bool IsUber(Material material) => material && material.shader && material.shader.name == VfxUber.ShaderName;

        // liệt kê material uber, mesh VFX hoặc hiệu ứng pixelfx
        static string List(string what)
        {
            if (what == "uber") return Lines(VfxUber.List(), "chưa có material uber");
            if (what == "mesh") return Lines(VfxMeshes.List(), "chưa có mesh VFX");
            if (PixelFxList == null) return "pixelfx chưa sẵn sàng (cần com.unity.2d.sprite). Dùng name=uber hoặc name=mesh";
            var found = PixelFxList(what);
            return found.Count == 0 ? $"không có hiệu ứng pixelfx khớp '{what}'" : $"{found.Count} hiệu ứng:\n" + string.Join("\n", found.Take(120));
        }

        // nối danh sách thành text, rỗng thì trả thông báo
        static string Lines(List<string> items, string empty) => items.Count == 0 ? empty : string.Join("\n", items);
    }
}
