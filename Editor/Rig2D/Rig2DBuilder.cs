using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;
using UnityEngine.U2D.Animation;

namespace Vtcong.Orther.Editor
{
    // Xuất rig ra atlas có xương, prefab, AnimationClip và AnimatorController
    public static class Rig2DBuilder
    {
        private const int MaxAtlas = 4096;

        // xuất toàn bộ vào folder/<tên>; overwriteClips tắt thì giữ clip đã có
        public static GameObject Build(Rig2DRig rig, string name, string folder, bool overwriteClips)
        {
            var parts = rig.parts.Where(p => p.use && p.Tex).OrderBy(p => p.order).ToList();
            if (parts.Count == 0) throw new InvalidOperationException("Không có part nào để xuất.");
            var twin = parts.GroupBy(p => p.name).FirstOrDefault(g => g.Count() > 1);
            if (twin != null) throw new InvalidOperationException($"Trùng tên part '{twin.Key}'.");
            Directory.CreateDirectory(folder);

            var meshes = parts.ToDictionary(p => p, p => new Rig2DMesh(rig, p));
            var sprites = BuildAtlas(rig, parts, meshes, $"{folder}/{name}_Atlas.png");
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var s in rig.clips)
            {
                if (s.use) clips[s.name] = BuildClip(rig, s, $"{folder}/{name}_{s.name}.anim", overwriteClips);
            }
            var controller = BuildController(clips, $"{folder}/{name}.controller");
            return BuildPrefab(rig, name, parts, meshes, sprites, controller, $"{folder}/{name}.prefab");
        }

        // gộp part vào một texture rồi ghi sprite, xương, lưới, trọng số vào importer
        private static Dictionary<string, Sprite> BuildAtlas(Rig2DRig rig, List<Rig2DPart> parts, Dictionary<Rig2DPart, Rig2DMesh> meshes, string path)
        {
            var atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var uvs = atlas.PackTextures(parts.Select(p => p.Tex).ToArray(), 4, MaxAtlas);
            int w = atlas.width, h = atlas.height;
            var fits = uvs != null && !parts.Where((p, i) => Mathf.Abs(uvs[i].width * w - p.Tex.width) > 1f).Any();
            if (fits) File.WriteAllBytes(path, atlas.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(atlas);
            if (!fits) throw new InvalidOperationException($"Tổng part lớn hơn atlas {MaxAtlas}px. Thu nhỏ ảnh part rồi thử lại.");

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = rig.pixelsPerUnit;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = MaxAtlas;
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            // giữ nguyên ID sprite khi xuất lại để reference cũ không bị mất
            var old = provider.GetSpriteRects().GroupBy(r => r.name).ToDictionary(g => g.Key, g => g.First().spriteID);
            var rects = parts.Select((p, i) => new SpriteRect
            {
                name = p.name,
                spriteID = old.TryGetValue(p.name, out var id) ? id : GUID.Generate(),
                rect = new Rect(Mathf.Round(uvs[i].x * w), Mathf.Round(uvs[i].y * h), p.Tex.width, p.Tex.height),
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f)
            }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            var bones = provider.GetDataProvider<ISpriteBoneDataProvider>();
            var mesh = provider.GetDataProvider<ISpriteMeshDataProvider>();
            for (int i = 0; i < parts.Count; i++)
            {
                var m = meshes[parts[i]];
                var id = rects[i].spriteID;
                bones.SetBones(id, SpriteBones(rig, parts[i], m.Bones));
                mesh.SetVertices(id, m.Verts.Select((v, k) => new Vertex2DMetaData { position = v, boneWeight = m.Weights[k] }).ToArray());
                mesh.SetIndices(id, m.Tris.ToArray());
                mesh.SetEdges(id, m.Edges.ToArray());
            }
            provider.Apply();
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name);
        }

        // chuỗi xương của một sprite: gốc tính theo pixel trong sprite, con tính theo cha
        private static List<SpriteBone> SpriteBones(Rig2DRig rig, Rig2DPart part, Rig2DBone[] chain)
        {
            var result = new List<SpriteBone>();
            for (int i = 0; i < chain.Length; i++)
            {
                int bone = (int)chain[i];
                var at = rig.joints[bone] - part.Rect.min;
                var angle = rig.RestAngle(bone);
                if (i > 0) (at, angle) = Local(rig, bone, (int)chain[i - 1]);
                result.Add(new SpriteBone
                {
                    name = chain[i].ToString(),
                    parentId = i - 1,
                    position = at,
                    rotation = Quaternion.Euler(0f, 0f, angle),
                    length = (rig.Tip(bone) - rig.joints[bone]).magnitude
                });
            }
            return result;
        }

        // vị trí (pixel) và góc của xương trong hệ trục xương cha
        private static (Vector2 position, float angle) Local(Rig2DRig rig, int bone, int parent)
        {
            var parentAngle = rig.RestAngle(parent);
            return (Rig2DRig.Rotate(rig.joints[bone] - rig.joints[parent], -parentAngle), Mathf.DeltaAngle(parentAngle, rig.RestAngle(bone)));
        }

        // đường dẫn transform của xương trong prefab
        private static string BonePath(int bone)
        {
            var path = ((Rig2DBone)bone).ToString();
            for (int p = Rig2DRig.Parent(bone); p >= 0; p = Rig2DRig.Parent(p)) path = (Rig2DBone)p + "/" + path;
            return "Bones/" + path;
        }

        // vị trí hông so với gốc prefab (giữa hai chân, trên mặt đất), đơn vị pixel
        private static Vector2 HipsRest(Rig2DRig rig) => new(0f, rig.joints[0].y - rig.GroundY());

        // ghi AnimationClip, cập nhật tại chỗ để giữ GUID
        private static AnimationClip BuildClip(Rig2DRig rig, Rig2DClipSetting setting, string path, bool overwrite)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip && !overwrite) return clip;
            var data = Rig2DAnim.Build(rig, setting);
            var isNew = !clip;
            if (isNew) clip = new AnimationClip();
            clip.ClearCurves();
            clip.frameRate = 60f;
            for (int b = 0; b < Rig2DRig.BoneCount; b++)
            {
                var rest = b == 0 ? rig.RestAngle(0) : Local(rig, b, Rig2DRig.Parent(b)).angle;
                Set(clip, BonePath(b), "localEulerAnglesRaw.x", Constant(0f, data.Length));
                Set(clip, BonePath(b), "localEulerAnglesRaw.y", Constant(0f, data.Length));
                Set(clip, BonePath(b), "localEulerAnglesRaw.z", Transformed(data.Rot[b], 1f, rest));
            }
            var hips = HipsRest(rig);
            Set(clip, BonePath(0), "m_LocalPosition.x", Transformed(data.HipsX, 1f / rig.pixelsPerUnit, hips.x / rig.pixelsPerUnit));
            Set(clip, BonePath(0), "m_LocalPosition.y", Transformed(data.HipsY, 1f / rig.pixelsPerUnit, hips.y / rig.pixelsPerUnit));
            Set(clip, BonePath(0), "m_LocalPosition.z", Constant(0f, data.Length));
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = data.Loop;
            settings.stopTime = data.Length;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (isNew) AssetDatabase.CreateAsset(clip, path);
            else EditorUtility.SetDirty(clip);
            return clip;
        }

        // gán một đường cong vào transform
        private static void Set(AnimationClip clip, string path, string property, AnimationCurve curve) => AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), property), curve);

        // đường cong không đổi
        private static AnimationCurve Constant(float value, float length) => AnimationCurve.Constant(0f, length, value);

        // nhân và cộng thêm cho cả đường cong
        private static AnimationCurve Transformed(AnimationCurve curve, float scale, float add)
        {
            var keys = curve.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i].value = keys[i].value * scale + add;
                keys[i].inTangent *= scale;
                keys[i].outTangent *= scale;
            }
            return new AnimationCurve(keys);
        }

        // tạo controller lần đầu; đã có thì chỉ thêm state còn thiếu, không đụng phần người dùng sửa
        private static AnimatorController BuildController(Dictionary<string, AnimationClip> clips, string path)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = controller.layers[0].stateMachine;
            AnimatorState Find(string state) => machine.states.FirstOrDefault(s => s.state.name == state).state;
            var added = new HashSet<string>();
            foreach (var pair in clips)
            {
                if (Find(pair.Key)) continue;
                machine.AddState(pair.Key).motion = pair.Value;
                added.Add(pair.Key);
            }
            if (added.Count == 0) return controller;

            if (added.Contains("Idle")) machine.defaultState = Find("Idle");
            Locomotion(controller, Find("Idle"), Find("Walk"), 0.1f, added);
            Locomotion(controller, Find("Walk") ? Find("Walk") : Find("Idle"), Find("Run"), 0.6f, added);
            // mọi clip không phải di chuyển đều gọi bằng trigger cùng tên
            foreach (var name in clips.Keys)
            {
                if (!added.Contains(name) || name is "Idle" or "Walk" or "Run") continue;
                AddParameter(controller, name, AnimatorControllerParameterType.Trigger);
                var enter = machine.AddAnyStateTransition(Find(name));
                enter.AddCondition(AnimatorConditionMode.If, 0f, name);
                enter.duration = 0.05f;
                if (name == "Die" || !Find("Idle")) continue;
                var exit = Find(name).AddTransition(Find("Idle"));
                exit.hasExitTime = true;
                exit.exitTime = 0.95f;
                exit.duration = 0.08f;
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // nối 2 state di chuyển theo tham số Speed
        private static void Locomotion(AnimatorController controller, AnimatorState slow, AnimatorState fast, float speed, HashSet<string> added)
        {
            if (!slow || !fast || !added.Contains(slow.name) && !added.Contains(fast.name)) return;
            AddParameter(controller, "Speed", AnimatorControllerParameterType.Float);
            var up = slow.AddTransition(fast);
            up.AddCondition(AnimatorConditionMode.Greater, speed, "Speed");
            var down = fast.AddTransition(slow);
            down.AddCondition(AnimatorConditionMode.Less, speed, "Speed");
            foreach (var t in new[] { up, down })
            {
                t.hasExitTime = false;
                t.duration = 0.12f;
            }
        }

        // thêm tham số nếu chưa có
        private static void AddParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
        {
            if (controller.parameters.All(p => p.name != name)) controller.AddParameter(name, type);
        }

        // dựng cây xương, gắn sprite và lưu prefab
        private static GameObject BuildPrefab(Rig2DRig rig, string name, List<Rig2DPart> parts, Dictionary<Rig2DPart, Rig2DMesh> meshes, Dictionary<string, Sprite> sprites, AnimatorController controller, string path)
        {
            // dựng trong scene ẩn để scene đang mở không bị đánh dấu đã sửa
            var scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject(name);
            try
            {
                SceneManager.MoveGameObjectToScene(root, scene);
                root.AddComponent<SortingGroup>();
                root.AddComponent<Animator>().runtimeAnimatorController = controller;
                var ppu = rig.pixelsPerUnit;
                var origin = rig.joints[0] - HipsRest(rig);
                var holder = Child("Bones", root.transform);
                var bones = new Transform[Rig2DRig.BoneCount];
                for (int b = 0; b < bones.Length; b++)
                {
                    var parent = Rig2DRig.Parent(b);
                    var (at, angle) = b == 0 ? (HipsRest(rig), rig.RestAngle(0)) : Local(rig, b, parent);
                    bones[b] = Child(((Rig2DBone)b).ToString(), b == 0 ? holder : bones[parent]);
                    bones[b].localPosition = at / ppu;
                    bones[b].localEulerAngles = new Vector3(0f, 0f, angle);
                }
                var body = Child("Sprites", root.transform);
                foreach (var part in parts)
                {
                    var view = Child(part.name, body);
                    view.localPosition = (part.center - origin) / ppu;
                    var renderer = view.gameObject.AddComponent<SpriteRenderer>();
                    renderer.sprite = sprites[part.name];
                    renderer.sortingOrder = part.order;
                    var skin = view.gameObject.AddComponent<SpriteSkin>();
                    var chain = meshes[part].Bones.Select(b => bones[(int)b]).ToArray();
                    skin.SetRootBone(chain[0]);
                    skin.SetBoneTransforms(chain);
                }
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // tạo object con
        private static Transform Child(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }
    }
}
