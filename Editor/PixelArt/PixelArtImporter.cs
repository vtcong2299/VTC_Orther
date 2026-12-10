using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Animation;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.U2D.Animation;
using Object = UnityEngine.Object;

namespace Vtcong.Orther.Editor
{
    // Đưa sheet vào project: loại tĩnh ra 1 sprite; loại có animation ra Sprite Library cho slot, prefab paper doll và AnimationClip
    public static class PixelArtImporter
    {
        // nhập JSON lưới pixel do agent viết ra file (dùng từ skill pixel-art qua script-execute)
        public static Object ImportGridFile(string jsonPath, string kindName, string asset, string slot = null, string variant = null)
        {
            var kind = PixelArtSettings.instance.GetKind(kindName);
            var sheet = PixelArtSheet.FromGrid(File.ReadAllText(jsonPath), kind);
            try
            {
                return Import(sheet, kind, asset, slot, variant);
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
        }

        // ghi PNG rồi dựng asset theo loại, trả asset chính để ping
        public static Object Import(Texture2D sheet, PixelArtKind kind, string asset, string slot, string variant)
        {
            var s = PixelArtSettings.instance;
            asset = Clean(asset, kind.name);
            if (!kind.animated)
            {
                var folder = $"{s.outputFolder.TrimEnd('/')}/{kind.name}";
                var png = WritePng(sheet, folder, asset);
                var sprites = Slice(png, kind, new[] { new SpriteCell(asset, 0, 0) });
                Debug.Log($"[PixelArt] Đã nhập {png}");
                return sprites.Length > 0 ? sprites[0] : AssetDatabase.LoadAssetAtPath<Texture2D>(png);
            }

            slot = Clean(slot, s.BaseSlot);
            variant = Clean(variant, slot);
            var root = $"{s.outputFolder.TrimEnd('/')}/{kind.name}/{asset}";
            var slotFolder = $"{root}/{slot}";
            var layout = PixelArtSheet.Layout(kind);
            var cells = new List<SpriteCell>();
            for (int r = 0; r < layout.Count; r++)
            for (int f = 0; f < layout[r].frames; f++) cells.Add(new SpriteCell($"{variant}_{layout[r].name}_{f}", r, f));
            var slotPng = WritePng(sheet, slotFolder, variant);
            var frames = Slice(slotPng, kind, cells);

            var library = ScriptableObject.CreateInstance<SpriteLibraryAsset>();
            int index = 0;
            foreach (var anim in layout)
                for (int f = 0; f < anim.frames; f++) library.AddCategoryLabel(frames[index++], anim.name, f.ToString());
            var libraryPath = library.SaveAsSourceAsset($"{slotFolder}/{variant}.spriteLib");
            Object.DestroyImmediate(library);
            AssetDatabase.ImportAsset(libraryPath, ImportAssetOptions.ForceUpdate);
            var prefab = BuildDoll(root, asset, slot, AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(libraryPath), layout);
            Debug.Log($"[PixelArt] Đã nhập {slot}/{variant} cho {asset}: {frames.Length} frame -> {libraryPath}");
            return prefab;
        }

        // đường dẫn sheet của slot gốc để làm mẫu khi vẽ trang bị
        public static string BaseSheetPath(PixelArtKind kind, string asset)
        {
            var s = PixelArtSettings.instance;
            var folder = $"{s.outputFolder.TrimEnd('/')}/{kind.name}/{Clean(asset, kind.name)}/{s.BaseSlot}";
            if (!Directory.Exists(folder)) return null;
            return Directory.GetFiles(folder, "*.png").FirstOrDefault();
        }

        // các animation có trong Sprite Library của thân gốc, theo thứ tự hàng trong sheet
        public static string BaseRows(string basePng)
        {
            if (string.IsNullOrEmpty(basePng)) return null;
            var library = AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(Path.ChangeExtension(basePng, ".spriteLib"));
            return library ? string.Join(", ", library.GetCategoryNames()) : null;
        }

        // tên các biến thể đã có của một slot
        public static string[] Variants(PixelArtKind kind, string asset, string slot)
        {
            var folder = $"{PixelArtSettings.instance.outputFolder.TrimEnd('/')}/{kind.name}/{Clean(asset, kind.name)}/{slot}";
            return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.spriteLib").Select(Path.GetFileNameWithoutExtension).ToArray() : Array.Empty<string>();
        }

        private readonly struct SpriteCell
        {
            public readonly string Name;
            public readonly int Row;
            public readonly int Col;

            // một ô trong lưới sheet
            public SpriteCell(string name, int row, int col)
            {
                Name = name;
                Row = row;
                Col = col;
            }
        }

        // ghi texture ra PNG trong Assets và import
        private static string WritePng(Texture2D sheet, string folder, string name)
        {
            Directory.CreateDirectory(folder);
            var png = $"{folder}/{name}.png";
            File.WriteAllBytes(png, sheet.EncodeToPNG());
            AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
            return png;
        }

        // cắt sprite theo ô, filter Point, không nén, pivot theo loại; trả sprite đúng thứ tự cells
        private static Sprite[] Slice(string png, PixelArtKind kind, IList<SpriteCell> cells)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(png);
            var height = PixelArtSheet.Size(kind).y;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.spritePixelsPerUnit = PixelArtSettings.instance.pixelsPerUnit;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var old = provider.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
            var rects = cells.Select(c => new SpriteRect
            {
                name = c.Name,
                spriteID = old.TryGetValue(c.Name, out var id) ? id : GUID.Generate(),
                rect = new Rect(c.Col * kind.width, height - (c.Row + 1) * kind.height, kind.width, kind.height),
                alignment = SpriteAlignment.Custom,
                pivot = kind.pivot
            }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();

            var byName = AssetDatabase.LoadAllAssetsAtPath(png).OfType<Sprite>().ToDictionary(sp => sp.name);
            return cells.Select(c => byName.TryGetValue(c.Name, out var sp) ? sp : null).Where(sp => sp).ToArray();
        }

        // tạo/cập nhật prefab: mỗi slot một con có SpriteLibrary + SpriteResolver, Animator chạy clip đổi label đồng loạt
        private static GameObject BuildDoll(string root, string asset, string slot, SpriteLibraryAsset library, List<PixelArtAnim> layout)
        {
            var s = PixelArtSettings.instance;
            var prefabPath = $"{root}/{asset}.prefab";
            var exists = File.Exists(prefabPath);
            var go = exists ? PrefabUtility.LoadPrefabContents(prefabPath) : new GameObject(asset);
            try
            {
                var child = go.transform.Find(slot);
                if (!child)
                {
                    child = new GameObject(slot).transform;
                    child.SetParent(go.transform, false);
                    child.gameObject.AddComponent<SpriteRenderer>();
                    child.gameObject.AddComponent<SpriteLibrary>();
                    child.gameObject.AddComponent<SpriteResolver>();
                }
                child.GetComponent<SpriteLibrary>().spriteLibraryAsset = library;
                var paths = new List<string>();
                foreach (Transform t in go.transform)
                {
                    if (!t.GetComponent<SpriteResolver>()) continue;
                    var order = s.slots.IndexOf(t.name);
                    t.GetComponent<SpriteRenderer>().sortingOrder = order < 0 ? s.slots.Count : order;
                    t.SetSiblingIndex(Mathf.Clamp(order < 0 ? go.transform.childCount - 1 : order, 0, go.transform.childCount - 1));
                    paths.Add(t.name);
                }
                child.GetComponent<SpriteResolver>().SetCategoryAndLabel(layout[0].name, "0");

                var controllerPath = $"{root}/{asset}.controller";
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
                if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                var machine = controller.layers[0].stateMachine;
                foreach (var anim in s.animations)
                {
                    var clipPath = $"{root}/{asset}_{anim.name}.anim";
                    if (!layout.Contains(anim) && !File.Exists(clipPath)) continue;
                    var clip = WriteClip(clipPath, anim, paths);
                    if (machine.states.All(st => st.state.motion != clip)) controller.AddMotion(clip);
                }
                var animator = go.GetComponent<Animator>();
                if (!animator) animator = go.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                AssetDatabase.SaveAssets();
                return prefab;
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(go);
                else Object.DestroyImmediate(go);
            }
        }

        // clip key m_SpriteHash của SpriteResolver trên mọi slot; giá trị int ghi dạng bitcast sang float
        private static AnimationClip WriteClip(string path, PixelArtAnim anim, List<string> slotPaths)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (!clip)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.ClearCurves();
            clip.frameRate = anim.fps;
            var keys = new Keyframe[anim.frames + 1];
            for (int f = 0; f <= anim.frames; f++) keys[f] = new Keyframe((float)f / anim.fps, BitConverter.Int32BitsToSingle(LabelHash(anim.name, Mathf.Min(f, anim.frames - 1))));
            foreach (var slotPath in slotPaths)
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.DiscreteCurve(slotPath, typeof(SpriteResolver), "m_SpriteHash"), new AnimationCurve(keys));
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = anim.loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        // hash category+label đúng như SpriteResolver tính (API nội bộ nên lấy qua component tạm)
        private static int LabelHash(string category, int frame)
        {
            var temp = new GameObject("PixelArtHash") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                temp.AddComponent<SpriteRenderer>();
                var resolver = temp.AddComponent<SpriteResolver>();
                resolver.SetCategoryAndLabel(category, frame.ToString());
                return new SerializedObject(resolver).FindProperty("m_SpriteHash").intValue;
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }

        // bỏ ký tự không hợp lệ cho tên file, trống thì dùng tên mặc định
        private static string Clean(string name, string fallback)
        {
            if (string.IsNullOrWhiteSpace(name)) return fallback;
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c.ToString(), "");
            name = name.Replace(" ", "");
            return name.Length == 0 ? fallback : name;
        }
    }
}
