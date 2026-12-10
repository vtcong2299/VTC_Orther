#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Feeder.Json.Nodes;
using Feeder.MCP.Editor.Vfx;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor.Vfx
{
    // đọc recipe JSON và tìm asset cho các builder VFX
    public static class VfxJson
    {
        // parse chuỗi JSON thành object, rỗng thì trả object trống
        public static JsonObject Parse(string? json, string name)
        {
            if (string.IsNullOrWhiteSpace(json)) return new JsonObject();
            try
            {
                return JsonNode.Parse(json!) as JsonObject ?? throw new ArgumentException($"'{name}' phải là JSON object, ví dụ {{\"shape\":\"arc\"}}");
            }
            catch (Exception e) when (e is not ArgumentException)
            {
                throw new ArgumentException($"'{name}' không phải JSON hợp lệ: {e.Message}");
            }
        }

        // báo lỗi khi recipe có key lạ
        public static void CheckKeys(JsonObject o, string[] valid, string name)
        {
            foreach (var kv in o)
                if (!valid.Contains(kv.Key)) throw new ArgumentException($"{name}: key lạ '{kv.Key}'. Hợp lệ: {string.Join(",", valid)}");
        }

        // đọc số
        public static float Num(JsonNode? n, string key) => VfxCodec.ToFloat(n, key);

        // đọc chuỗi
        public static string Str(JsonNode? n, string key) => n is JsonValue v && v.TryGetValue<string>(out var s) && s != null ? s : throw new ArgumentException($"'{key}' phải là chuỗi");

        // đọc bool, chấp nhận cả số 0/1
        public static bool Bool(JsonNode? n, string key)
        {
            if (n is JsonValue v && v.TryGetValue<bool>(out var b)) return b;
            return Num(n, key) != 0f;
        }

        // đọc [x,y] hoặc một số dùng cho cả hai
        public static Vector2 Vec2(JsonNode? n, string key)
        {
            if (n is JsonArray a && a.Count == 2) return new Vector2(Num(a[0], key), Num(a[1], key));
            if (n is JsonValue) return Vector2.one * Num(n, key);
            throw new ArgumentException($"'{key}' phải là [x,y]");
        }

        // đọc màu "#rgb", "#rrggbbaa", "#hex*2" (HDR)
        public static Color Color(JsonNode? n, string key)
        {
            try
            {
                return VfxCodec.DecodeColor(Str(n, key), key);
            }
            catch (FormatException e)
            {
                throw new ArgumentException(e.Message);
            }
        }

        // đọc danh sách màu từ mảng hoặc chuỗi "#102,#43a,#fff"
        public static List<Color> Colors(JsonNode? n, string key)
        {
            var items = n is JsonArray a ? a.Select(x => Str(x, key)) : Str(n, key).Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var list = items.Select(s => VfxCodec.DecodeColor(s, key)).ToList();
            if (list.Count < 2) throw new ArgumentException($"'{key}' cần ít nhất 2 màu");
            return list;
        }

        // tìm texture theo tên trong Assets/VFX/_Textures hoặc theo đường dẫn Assets/, Packages/
        public static Texture2D Texture(string nameOrPath, string key)
        {
            if (nameOrPath == VfxMaterials.DefaultTexture) VfxTextures.EnsureDefault(nameOrPath);
            var tex = nameOrPath.StartsWith("Packages/") ? AssetDatabase.LoadAssetAtPath<Texture2D>(nameOrPath) : VfxTextures.Find(nameOrPath);
            if (tex) return tex!;
            throw new ArgumentException($"'{key}': không thấy texture '{nameOrPath}'. Tạo bằng vfx-texture trước (xem vfx-texture action=list) hoặc truyền đường dẫn Assets/...png");
        }

        // tạo texture noise mặc định cho dissolve/distort nếu chưa có
        public static Texture2D DefaultNoise()
        {
            const string name = "vfx_noise";
            if (!VfxTextures.Find(name)) VfxTextures.Create(name, new JsonObject { ["shape"] = "noise", ["size"] = 256, ["scale"] = 4, ["octaves"] = 4 });
            return VfxTextures.Find(name)!;
        }

        // kiểm tra tên file hợp lệ
        public static string FileName(string? name, string key)
        {
            if (string.IsNullOrWhiteSpace(name) || name!.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Contains('/'))
                throw new ArgumentException($"'{key}' không hợp lệ: '{name}'. Dùng tên file không có '/', ví dụ fire_slash");
            return name;
        }

        // tạo folder trong Assets nếu chưa có
        public static void EnsureFolder(string folder)
        {
            var current = "Assets";
            foreach (var part in folder.Split('/').Skip(1))
            {
                var next = current + "/" + part;
                if (!AssetDatabase.IsValidFolder(next))
                {
                    if (Directory.Exists(next)) AssetDatabase.ImportAsset(next);
                    else AssetDatabase.CreateFolder(current, part);
                }
                current = next;
            }
        }

        // ghi recipe vào userData của importer để đọc lại sau
        public static void SaveRecipe(string path, JsonObject recipe)
        {
            var importer = AssetImporter.GetAtPath(path);
            if (!importer) return;
            importer.userData = recipe.ToJsonString();
            importer.SaveAndReimport();
        }

        // đọc recipe đã lưu của asset
        public static string RecipeOf(string path)
        {
            var importer = AssetImporter.GetAtPath(path);
            return importer && importer.userData.StartsWith("{") ? importer.userData : "(no recipe)";
        }
    }
}
