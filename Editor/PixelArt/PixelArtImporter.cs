using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Animation;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D.Animation;
using Object = UnityEngine.Object;

namespace Vtcong.Orther.Editor
{
    // Đưa sheet vào project: loại tĩnh ra 1 sprite; loại có animation ra Sprite Library cho slot, prefab paper doll và AnimationClip
    public static class PixelArtImporter
    {
        // đánh dấu trong userData của PNG: danh sách frame do người/model vẽ; frame còn lại là tool tự dựng (lặp frame trước, hoặc dời theo thân)
        private const string DrawnTag = "PixelArtDrawn:";

        private static string BaseSlot => Clean(PixelArtSettings.instance.BaseSlot, "Body");

        // nhập JSON lưới pixel do agent viết ra file (dùng từ skill pixel-art qua script-execute)
        public static Object ImportGridFile(string jsonPath, string kindName, string asset, string slot = null, string variant = null)
        {
            var kind = PixelArtSettings.instance.GetKind(kindName);
            var ctx = Context(kind, asset, slot, variant);
            var sheet = PixelArtSheet.FromGrid(File.ReadAllText(jsonPath), kind, ctx);
            try
            {
                return Import(sheet, kind, asset, slot, variant, ctx);
            }
            finally
            {
                Object.DestroyImmediate(sheet);
            }
        }

        // frame đã vẽ của biến thể và frame thân gốc (với slot trang bị), đọc từ PNG trong project
        public static PixelArtContext Context(PixelArtKind kind, string asset, string slot, string variant)
        {
            var ctx = new PixelArtContext();
            if (!kind.animated) return ctx;
            ctx.IsSlot = Clean(slot, BaseSlot) != BaseSlot;
            ctx.Stored = StoredFrames(SheetPath(kind, asset, slot, variant), kind, true);
            if (ctx.IsSlot) ctx.Body = StoredFrames(BaseSheetPath(kind, asset), kind, false);
            return ctx;
        }

        // ghi PNG rồi dựng asset theo loại, trả asset chính để ping; sheet phải đủ mọi animation (PixelArtSheet.Size)
        public static Object Import(Texture2D sheet, PixelArtKind kind, string asset, string slot, string variant, PixelArtContext ctx = null)
        {
            var s = PixelArtSettings.instance;
            asset = Clean(asset, kind.name);
            if (!kind.animated)
            {
                var issues = ctx?.Issues ?? new List<string>();
                var anchor = PixelArtSheet.FootAnchor(sheet, kind, issues);
                var png = WritePng(sheet, $"{s.outputFolder.TrimEnd('/')}/{kind.name}", asset);
                var sprites = Slice(png, kind, new[] { new SpriteCell(asset, 0, 0) }, sheet, anchor, null);
                Report(issues, $"Đã nhập {png}, pivot ({anchor.x}, {anchor.y}) px");
                return sprites[0] ? sprites[0] : (Object)AssetDatabase.LoadAssetAtPath<Texture2D>(png);
            }

            slot = Clean(slot, BaseSlot);
            variant = Clean(variant, slot);
            var library = WriteSlot(sheet, kind, asset, slot, variant, ctx);
            var prefab = BuildDoll(Root(kind, asset), asset, slot, library, PixelArtSheet.All(kind));
            if (SheetPath(kind, asset, slot, variant) == BaseSheetPath(kind, asset)) Refollow(kind, asset);
            return prefab;
        }

        // đường dẫn PNG của một biến thể slot
        public static string SheetPath(PixelArtKind kind, string asset, string slot, string variant)
        {
            slot = Clean(slot, BaseSlot);
            return $"{Root(kind, asset)}/{slot}/{Clean(variant, slot)}.png";
        }

        // đường dẫn sheet thân gốc: mẫu để vẽ trang bị và nguồn pivot của cả nhân vật, ưu tiên biến thể trùng tên slot
        public static string BaseSheetPath(PixelArtKind kind, string asset)
        {
            var folder = $"{Root(kind, asset)}/{BaseSlot}";
            if (!Directory.Exists(folder)) return null;
            var preferred = $"{folder}/{BaseSlot}.png";
            return File.Exists(preferred) ? preferred : Directory.GetFiles(folder, "*.png").FirstOrDefault()?.Replace('\\', '/');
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
            var folder = $"{Root(kind, asset)}/{Clean(slot, BaseSlot)}";
            return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.spriteLib").Select(Path.GetFileNameWithoutExtension).ToArray() : Array.Empty<string>();
        }

        // neo pivot dùng khi nhập: sheet thân gốc và loại tĩnh đo trên hình, mọi biến thể khác lấy đúng pivot của thân gốc
        public static Vector2Int Anchor(Texture2D sheet, PixelArtKind kind, string asset, string slot, string variant, List<string> issues = null)
        {
            if (!kind.animated) return PixelArtSheet.FootAnchor(sheet, kind, issues);
            var isBody = Clean(slot, BaseSlot) == BaseSlot;
            var basePng = BaseSheetPath(kind, asset);
            if (isBody && (basePng == null || basePng == SheetPath(kind, asset, slot, variant))) return PixelArtSheet.FootAnchor(sheet, kind, issues);
            var body = basePng == null ? null : AssetDatabase.LoadAllAssetsAtPath(basePng).OfType<Sprite>().FirstOrDefault();
            if (!body) return isBody ? PixelArtSheet.FootAnchor(sheet, kind, issues) : kind.PivotPx();
            if ((int)body.rect.width != kind.width || (int)body.rect.height != kind.height || !Mathf.Approximately(body.pixelsPerUnit, PixelArtSettings.instance.pixelsPerUnit))
                throw new InvalidOperationException($"'{slot}' khác khung hoặc PPU với thân gốc ({body.rect.width}x{body.rect.height} @ {body.pixelsPerUnit} PPU). Vẽ lại thân gốc hoặc trả cài đặt như cũ.");
            return Vector2Int.RoundToInt(body.pivot);
        }

        // đọc các frame của một sheet theo tên sprite; drawnOnly thì chỉ lấy frame được vẽ (bỏ frame tool tự dựng), sheet chưa đánh dấu thì coi mọi frame có hình là được vẽ
        public static Dictionary<string, Color32[]> StoredFrames(string png, PixelArtKind kind, bool drawnOnly)
        {
            if (string.IsNullOrEmpty(png) || !File.Exists(png)) return null;
            var importer = AssetImporter.GetAtPath(png);
            var userData = (importer ? importer.userData : null) ?? "";
            var drawn = drawnOnly && userData.StartsWith(DrawnTag) ? new HashSet<string>(userData.Substring(DrawnTag.Length).Split(','), StringComparer.OrdinalIgnoreCase) : null;
            var prefix = Path.GetFileNameWithoutExtension(png) + "_";
            var frames = new Dictionary<string, Color32[]>(StringComparer.OrdinalIgnoreCase);
            var tex = new Texture2D(2, 2);
            try
            {
                tex.LoadImage(File.ReadAllBytes(png));
                var pixels = tex.GetPixels32();
                foreach (var sprite in AssetDatabase.LoadAllAssetsAtPath(png).OfType<Sprite>())
                {
                    var rect = sprite.rect;
                    int cut = sprite.name.LastIndexOf('_');
                    if (!sprite.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || cut < prefix.Length) continue;
                    if ((int)rect.width != kind.width || (int)rect.height != kind.height || rect.xMax > tex.width || rect.yMax > tex.height) continue;
                    var key = sprite.name.Substring(prefix.Length, cut - prefix.Length) + ":" + sprite.name.Substring(cut + 1);
                    if (drawn != null && !drawn.Contains(key)) continue;
                    var cell = PixelArtSheet.Cut(pixels, tex.width, new RectInt((int)rect.x, (int)rect.y, kind.width, kind.height));
                    if (drawn != null || Array.Exists(cell, c => c.a != 0)) frames[key] = cell;
                }
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
            return frames;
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

        // thư mục gốc của một asset có animation
        private static string Root(PixelArtKind kind, string asset) => $"{PixelArtSettings.instance.outputFolder.TrimEnd('/')}/{kind.name}/{Clean(asset, kind.name)}";

        // ghi sheet của một biến thể: PNG, sprite đã cắt với pivot của thân gốc, Sprite Library đủ mọi animation
        private static SpriteLibraryAsset WriteSlot(Texture2D sheet, PixelArtKind kind, string asset, string slot, string variant, PixelArtContext ctx)
        {
            var issues = ctx?.Issues ?? new List<string>();
            var slotFolder = $"{Root(kind, asset)}/{slot}";
            var all = PixelArtSheet.All(kind);
            var anchor = Anchor(sheet, kind, asset, slot, variant, issues);
            var cells = new List<SpriteCell>();
            for (int r = 0; r < all.Count; r++)
            for (int f = 0; f < all[r].frames; f++) cells.Add(new SpriteCell($"{variant}_{all[r].name}_{f}", r, f));
            var png = WritePng(sheet, slotFolder, variant);
            var frames = Slice(png, kind, cells, sheet, anchor, ctx?.Drawn);

            var library = ScriptableObject.CreateInstance<SpriteLibraryAsset>();
            int index = 0;
            foreach (var anim in all)
                for (int f = 0; f < anim.frames; f++) library.AddCategoryLabel(frames[index++], anim.name, f.ToString());
            var libraryPath = library.SaveAsSourceAsset($"{slotFolder}/{variant}.spriteLib");
            Object.DestroyImmediate(library);
            AssetDatabase.ImportAsset(libraryPath, ImportAssetOptions.ForceUpdate);
            Report(issues, $"Đã nhập {slot}/{variant} cho {asset}: {frames.Length} frame, pivot ({anchor.x}, {anchor.y}) px -> {libraryPath}");
            return AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(libraryPath);
        }

        // thân gốc vừa đổi: dựng lại mọi biến thể khác của nhân vật để frame tự dời và pivot khớp thân mới; biến thể không đọc được frame nào thì giữ nguyên
        private static void Refollow(PixelArtKind kind, string asset)
        {
            var basePng = BaseSheetPath(kind, asset);
            foreach (var folder in Directory.GetDirectories(Root(kind, asset)))
            {
                var slot = Path.GetFileName(folder);
                foreach (var variant in Variants(kind, asset, slot))
                {
                    if (SheetPath(kind, asset, slot, variant) == basePng) continue;
                    var ctx = Context(kind, asset, slot, variant);
                    if (ctx.Stored == null || ctx.Stored.Count == 0)
                    {
                        Debug.LogWarning($"[PixelArt] Bỏ qua {slot}/{variant}: không đọc được frame nào ở khung {kind.width}x{kind.height}, giữ nguyên PNG cũ. Vẽ lại biến thể này cho khớp thân mới.");
                        continue;
                    }
                    var sheet = PixelArtSheet.Follow(kind, ctx);
                    try
                    {
                        WriteSlot(sheet, kind, asset, slot, variant, ctx);
                    }
                    finally
                    {
                        Object.DestroyImmediate(sheet);
                    }
                }
            }
        }

        // ghi kết quả ra Console, kèm cảnh báo soát lỗi nếu có
        private static void Report(List<string> issues, string message)
        {
            Debug.Log("[PixelArt] " + message);
            if (issues.Count > 0) Debug.LogWarning($"[PixelArt] {issues.Count} cảnh báo:\n- " + string.Join("\n- ", issues));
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

        // cắt sprite theo ô, filter Point, không nén, pivot đặt tại neo (pixel), ghi danh sách frame được vẽ vào userData; trả sprite đúng thứ tự cells
        private static Sprite[] Slice(string png, PixelArtKind kind, IList<SpriteCell> cells, Texture2D sheet, Vector2Int anchor, ICollection<string> drawn)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(png);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, Mathf.NextPowerOfTwo(Mathf.Max(sheet.width, sheet.height)));
            importer.spritePixelsPerUnit = PixelArtSettings.instance.pixelsPerUnit;
            importer.userData = drawn == null ? "" : DrawnTag + string.Join(",", drawn);

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var old = provider.GetSpriteRects().GroupBy(r => r.name).ToDictionary(g => g.Key, g => g.First().spriteID);
            var pivot = new Vector2((float)anchor.x / kind.width, (float)anchor.y / kind.height);
            var rects = cells.Select(c => new SpriteRect
            {
                name = c.Name,
                spriteID = old.TryGetValue(c.Name, out var id) ? id : GUID.Generate(),
                rect = new Rect(c.Col * kind.width, sheet.height - (c.Row + 1) * kind.height, kind.width, kind.height),
                alignment = SpriteAlignment.Custom,
                pivot = pivot
            }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();

            var byName = AssetDatabase.LoadAllAssetsAtPath(png).OfType<Sprite>().ToDictionary(sp => sp.name);
            return cells.Select(c => byName.TryGetValue(c.Name, out var sp) ? sp : null).ToArray();
        }

        // tạo/cập nhật prefab: mỗi slot một con có SpriteLibrary + SpriteResolver, Animator có một state cho mỗi animation
        private static GameObject BuildDoll(string root, string asset, string slot, SpriteLibraryAsset library, List<PixelArtAnim> layout)
        {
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
                child.GetComponent<SpriteResolver>().SetCategoryAndLabel(layout[0].name, "0");
                var children = go.transform.Cast<Transform>().Where(t => t.GetComponent<SpriteResolver>()).OrderBy(t => Order(t.name)).ToList();
                for (int i = 0; i < children.Count; i++)
                {
                    children[i].SetSiblingIndex(i);
                    children[i].GetComponent<SpriteRenderer>().sortingOrder = Order(children[i].name);
                }
                var paths = children.Select(t => t.name).ToList();
                if (!go.GetComponent<SortingGroup>()) go.AddComponent<SortingGroup>();

                var controllerPath = $"{root}/{asset}.controller";
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
                if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                var machine = controller.layers[0].stateMachine;
                foreach (var anim in layout)
                {
                    var clip = WriteClip($"{root}/{asset}_{anim.name}.anim", anim, paths);
                    var state = machine.states.Select(st => st.state).FirstOrDefault(st => st.motion == clip);
                    if (!state) state = controller.AddMotion(clip);
                    state.name = anim.name;
                    if (anim == layout[0]) machine.defaultState = state;
                }
                EditorUtility.SetDirty(controller);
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

        // thứ tự vẽ của slot theo cài đặt (so tên đã bỏ ký tự cấm như tên thư mục), slot lạ xếp sau cùng
        private static int Order(string slot)
        {
            var slots = PixelArtSettings.instance.slots;
            var order = slots.FindIndex(name => Clean(name, name) == slot);
            return order < 0 ? slots.Count : order;
        }

        // clip key m_SpriteHash của SpriteResolver trên mọi slot theo nhịp giữ của từng frame; giá trị int ghi dạng bitcast sang float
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
            var ticks = anim.Ticks();
            var keys = new Keyframe[anim.frames + 1];
            for (int f = 0; f <= anim.frames; f++) keys[f] = new Keyframe((float)ticks[f] / anim.fps, BitConverter.Int32BitsToSingle(LabelHash(anim.name, Mathf.Min(f, anim.frames - 1))));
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
