#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Feeder.Json.Nodes;
using Feeder.MCP.Editor.Vfx;
using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor.Vfx
{
    // bản pixel của một texture VFX: thu nhỏ theo ô, lượng tử alpha (có dither), tô palette; texture gốc giữ nguyên
    public static class VfxPixel
    {
        static readonly string[] Keys = { "name", "pixels", "steps", "dither", "palette", "cutoff" };

        static readonly float[] Bayer =
        {
            0f / 16f, 8f / 16f, 2f / 16f, 10f / 16f,
            12f / 16f, 4f / 16f, 14f / 16f, 6f / 16f,
            3f / 16f, 11f / 16f, 1f / 16f, 9f / 16f,
            15f / 16f, 7f / 16f, 13f / 16f, 5f / 16f
        };

        // tạo texture pixel từ texture nguồn, trả đường dẫn file mới
        public static string Create(string source, JsonObject o)
        {
            VfxJson.CheckKeys(o, Keys, "pixel");
            var src = VfxJson.Texture(source, "texture");
            var srcPath = AssetDatabase.GetAssetPath(src);
            var name = o.ContainsKey("name") ? VfxJson.FileName(VfxJson.Str(o["name"], "name"), "name") : Path.GetFileNameWithoutExtension(srcPath) + "_px";
            var pixels = o.ContainsKey("pixels") ? Mathf.Clamp((int)VfxJson.Num(o["pixels"], "pixels"), 4, 256) : 32;
            var steps = o.ContainsKey("steps") ? Mathf.Clamp((int)VfxJson.Num(o["steps"], "steps"), 0, 16) : 4;
            var dither = o.ContainsKey("dither") && VfxJson.Bool(o["dither"], "dither");
            var palette = o.ContainsKey("palette") ? VfxJson.Colors(o["palette"], "palette") : null;
            var cutoff = o.ContainsKey("cutoff") ? Mathf.Clamp01(VfxJson.Num(o["cutoff"], "cutoff")) : palette != null ? 0.5f / palette.Count : 0f;

            var (cols, rows) = VfxTextures.Frames(src);
            var read = Load(srcPath);
            Color[] source0;
            int srcW, srcH;
            try
            {
                source0 = read.GetPixels();
                srcW = read.width;
                srcH = read.height;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(read);
            }

            var w = pixels * cols;
            var h = Mathf.Max(rows, Mathf.RoundToInt(w * (float)srcH / srcW / rows) * rows);
            var outPx = Downscale(source0, srcW, srcH, w, h);
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var d = dither ? Bayer[(y & 3) * 4 + (x & 3)] : 0.5f;
                var i = y * w + x;
                outPx[i] = palette != null ? Paint(outPx[i], palette, cutoff, d) : Steps(outPx[i], steps, d);
            }

            var folder = srcPath.StartsWith(VfxTextures.Folder + "/") ? Path.GetDirectoryName(srcPath)!.Replace('\\', '/') : VfxTextures.Folder;
            var path = $"{folder}/{name}.png";
            Write(path, outPx, w, h);
            Import(path, srcPath);
            return $"{path} ({w}x{h}, {cols}x{rows} frames, {(palette != null ? palette.Count + " màu" : steps + " mức alpha")}{(dither ? ", dither" : "")})";
        }

        // đọc pixel gốc từ file để không phụ thuộc cờ Read/Write của importer
        static Texture2D Load(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (tex.LoadImage(File.ReadAllBytes(Path.GetFullPath(path)))) return tex;
            UnityEngine.Object.DestroyImmediate(tex);
            throw new ArgumentException($"không đọc được ảnh '{path}' (cần png/jpg)");
        }

        // thu nhỏ bằng trung bình theo vùng, màu tính theo alpha để viền không bị tối
        static Color[] Downscale(Color[] src, int sw, int sh, int w, int h)
        {
            var result = new Color[w * h];
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                int x0 = x * sw / w, x1 = Mathf.Max(x0 + 1, (x + 1) * sw / w);
                int y0 = y * sh / h, y1 = Mathf.Max(y0 + 1, (y + 1) * sh / h);
                float r = 0f, g = 0f, b = 0f, a = 0f;
                for (var sy = y0; sy < y1; sy++)
                for (var sx = x0; sx < x1; sx++)
                {
                    var c = src[sy * sw + sx];
                    r += c.r * c.a;
                    g += c.g * c.a;
                    b += c.b * c.a;
                    a += c.a;
                }
                var n = (x1 - x0) * (y1 - y0);
                result[y * w + x] = a > 0f ? new Color(r / a, g / a, b / a, a / n) : Color.clear;
            }
            return result;
        }

        // lượng tử alpha thành số mức cố định
        static Color Steps(Color c, int steps, float d)
        {
            if (steps <= 0) return c;
            c.a = Mathf.Clamp01(Mathf.Floor(c.a * steps + d) / steps);
            return c;
        }

        // tô palette theo độ sáng x alpha, alpha thành đặc hoặc trong
        static Color Paint(Color c, List<Color> palette, float cutoff, float d)
        {
            var v = (c.r * 0.299f + c.g * 0.587f + c.b * 0.114f) * c.a;
            if (v < cutoff) return Color.clear;
            var idx = Mathf.Clamp(Mathf.FloorToInt(v * palette.Count + d - 0.5f), 0, palette.Count - 1);
            var p = palette[idx];
            p.a = 1f;
            return p;
        }

        // ghi png ra đĩa
        static void Write(string path, Color[] px, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                tex.SetPixels(px);
                tex.Apply();
                VfxJson.EnsureFolder(Path.GetDirectoryName(path)!.Replace('\\', '/'));
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        // import kiểu pixel: point, không mipmap, không nén; giữ recipe gốc để vfx-apply tự bật flipbook
        static void Import(string path, string srcPath)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var srcImporter = AssetImporter.GetAtPath(srcPath) as TextureImporter;
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = srcImporter ? srcImporter!.wrapMode : TextureWrapMode.Clamp;
            if (srcImporter && srcImporter!.userData.StartsWith("{")) importer.userData = srcImporter.userData;
            importer.SaveAndReimport();
        }
    }
}
