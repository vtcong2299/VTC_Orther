using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Vtcong.UiPreview
{
    // chụp UI thật thành các lớp PNG (nền, phần tử cần làm hiệu ứng, từng con nếu cần) rồi nhúng vào file HTML của skill ui-preview
    // làm trên bản sao trong preview scene: scene và prefab gốc không bị sửa, không bị đánh dấu dirty
    public static class UiCapture
    {
        // target: đường dẫn trong Hierarchy ("Canvas/ShopPanel/Board") hoặc prefab ("Assets/.../ShopPanel.prefab::Board")
        // htmlPath: file HTML đã chép từ template, dòng `const SHOT = null;` sẽ được thay bằng dữ liệu ảnh
        // splitChildren: tách thêm từng con trực tiếp của target thành lớp riêng (để làm hiệu ứng lần lượt)
        // imageScale: tỉ lệ ảnh so với độ phân giải chuẩn, 0.5 cho file nhẹ
        public static string Run(string target, string htmlPath, bool splitChildren = false, float imageScale = 0.5f)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try { return Capture(scene, target, htmlPath, splitChildren, Mathf.Clamp(imageScale, 0.1f, 1f)); }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static string Capture(Scene scene, string target, string htmlPath, bool splitChildren, float imageScale)
        {
            var holder = new GameObject("UiCaptureHolder");
            SceneManager.MoveGameObjectToScene(holder, scene);

            GameObject root; string relPath;
            if (target.StartsWith("Assets/") || target.StartsWith("Packages/"))
            {
                var parts = target.Split(new[] { "::" }, 2, StringSplitOptions.None);
                root = AssetDatabase.LoadAssetAtPath<GameObject>(parts[0]);
                if (!root) throw new ArgumentException("Không tìm thấy prefab " + parts[0]);
                relPath = parts.Length > 1 ? parts[1] : "";
            }
            else
            {
                var src = FindInScenes(target) ?? throw new ArgumentException("Không tìm thấy trong Hierarchy: " + target);
                root = src.transform.root.gameObject;
                relPath = RelativePath(root.transform, src.transform);
            }

            var clone = (GameObject)Object.Instantiate(root, holder.transform);
            clone.name = root.name;
            var tgt = string.IsNullOrEmpty(relPath) ? clone.transform : clone.transform.Find(relPath);
            if (!tgt) throw new ArgumentException("Không tìm thấy con: " + relPath);

            var refRes = new Vector2(1080, 1920);
            var canvas = tgt.GetComponentInParent<Canvas>(true);
            if (canvas) canvas = RootCanvas(canvas);
            if (!canvas)
            {
                var sceneScaler = Object.FindFirstObjectByType<CanvasScaler>();
                if (sceneScaler && sceneScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize) refRes = sceneScaler.referenceResolution;
                var cgo = new GameObject("UiCaptureCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                cgo.transform.SetParent(holder.transform, false);
                canvas = cgo.GetComponent<Canvas>();
                var sc = cgo.GetComponent<CanvasScaler>();
                sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = refRes;
                sc.matchWidthOrHeight = sceneScaler ? sceneScaler.matchWidthOrHeight : 0.5f;
                clone.transform.SetParent(cgo.transform, false);
            }
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize) refRes = scaler.referenceResolution;

            // panel đang ẩn (UIElement tắt Canvas, alpha 0) vẫn phải hiện để chụp
            for (var t = tgt; t; t = t.parent)
            {
                t.gameObject.SetActive(true);
                if (t.TryGetComponent<CanvasGroup>(out var cg)) cg.alpha = 1;
                if (t.TryGetComponent<Canvas>(out var c)) c.enabled = true;
            }

            int W = Mathf.RoundToInt(refRes.x * imageScale), H = Mathf.RoundToInt(refRes.y * imageScale);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var camGo = new GameObject("UiCaptureCamera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.GetComponent<Camera>();
            cam.scene = scene; cam.targetTexture = rt; cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.nearClipPlane = 0.01f; cam.farClipPlane = 1000f; cam.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 100f;

            var handle = typeof(CanvasScaler).GetMethod("Handle", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var s in clone.GetComponentsInChildren<CanvasScaler>(true)) handle?.Invoke(s, null);
            if (scaler) handle?.Invoke(scaler, null);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
            // TextMeshPro không tự dựng mesh trong preview scene; gọi qua reflection để không phụ thuộc package TMP
            foreach (var g in canvas.GetComponentsInChildren<Graphic>(true))
                g.GetType().GetMethod("ForceMeshUpdate", new[] { typeof(bool), typeof(bool) })?.Invoke(g, new object[] { true, true });

            var all = canvas.GetComponentsInChildren<Graphic>(true);
            var wasOn = new Dictionary<Graphic, bool>();
            foreach (var g in all) wasOn[g] = g.enabled;

            var layers = new List<Layer>();
            var full = Render(cam, rt, all, wasOn, g => true);
            var bg = Render(cam, rt, all, wasOn, g => !g.transform.IsChildOf(tgt));
            layers.Add(MakeLayer("bg", bg, new RectInt(0, 0, W, H), new Vector2(0.5f, 0.5f), imageScale));
            AddLayer(layers, "target", cam, rt, all, wasOn, tgt, g => g.transform.IsChildOf(tgt), imageScale);
            if (splitChildren)
            {
                AddLayer(layers, "self", cam, rt, all, wasOn, tgt, g => g.transform == tgt, imageScale);
                var used = new HashSet<string>();
                foreach (Transform child in tgt)
                {
                    if (!child.gameObject.activeInHierarchy) continue;
                    var name = Sanitize(child.name);
                    while (!used.Add(name)) name += "_";
                    AddLayer(layers, name, cam, rt, all, wasOn, child, g => g.transform.IsChildOf(child), imageScale);
                }
            }

            var shotPath = Path.ChangeExtension(htmlPath, null) + "-full.png";
            File.WriteAllBytes(shotPath, full.EncodeToPNG());
            Object.DestroyImmediate(full); Object.DestroyImmediate(bg); rt.Release(); Object.DestroyImmediate(rt);

            var json = new StringBuilder();
            json.Append($"{{\"w\":{refRes.x},\"h\":{refRes.y},\"layers\":{{");
            var summary = new StringBuilder($"Độ phân giải chuẩn {refRes.x}x{refRes.y}, ảnh đầy đủ: {shotPath}\nLớp (đơn vị chuẩn, gốc trên-trái):\n");
            for (int i = 0; i < layers.Count; i++)
            {
                var l = layers[i];
                if (i > 0) json.Append(',');
                json.Append($"\"{l.name}\":{{\"x\":{F(l.x)},\"y\":{F(l.y)},\"w\":{F(l.w)},\"h\":{F(l.h)},\"ox\":{F(l.ox)},\"oy\":{F(l.oy)},\"src\":\"data:image/png;base64,{l.base64}\"}}");
                summary.Append($"- {l.name}: x={F(l.x)} y={F(l.y)} w={F(l.w)} h={F(l.h)} pivot=({F(l.ox)},{F(l.oy)})\n");
            }
            json.Append("}}");

            var html = File.ReadAllText(htmlPath);
            const string marker = "const SHOT = null;";
            int at = html.IndexOf(marker, StringComparison.Ordinal);
            if (at < 0) throw new InvalidOperationException("HTML không có dòng `" + marker + "` (đã chụp rồi thì chép lại template)");
            File.WriteAllText(htmlPath, html.Substring(0, at) + "const SHOT = " + json + ";" + html.Substring(at + marker.Length));
            return summary.ToString();
        }

        class Layer { public string name, base64; public float x, y, w, h, ox, oy; }

        static void AddLayer(List<Layer> layers, string name, Camera cam, RenderTexture rt, Graphic[] all, Dictionary<Graphic, bool> wasOn,
            Transform pivotOf, Func<Graphic, bool> show, float scale)
        {
            var tex = Render(cam, rt, all, wasOn, show);
            var rect = Bounds(cam, rt, all, wasOn, show);
            if (rect.width <= 0 || rect.height <= 0) { Object.DestroyImmediate(tex); return; }
            var p = RectTransformUtility.WorldToScreenPoint(cam, pivotOf.position);
            var pivot = new Vector2((p.x - rect.x) / rect.width, 1f - (p.y - rect.y) / rect.height);
            layers.Add(MakeLayer(name, tex, rect, pivot, scale));
            Object.DestroyImmediate(tex);
        }

        static Layer MakeLayer(string name, Texture2D tex, RectInt r, Vector2 pivot, float scale)
        {
            var crop = new Texture2D(r.width, r.height, TextureFormat.RGBA32, false);
            crop.SetPixels(tex.GetPixels(r.x, r.y, r.width, r.height)); crop.Apply();
            var b64 = Convert.ToBase64String(crop.EncodeToPNG());
            Object.DestroyImmediate(crop);
            // y của Unity tính từ dưới lên, HTML tính từ trên xuống
            return new Layer { name = name, base64 = b64, x = r.x / scale, y = (tex.height - r.y - r.height) / scale,
                w = r.width / scale, h = r.height / scale, ox = pivot.x, oy = pivot.y };
        }

        static Texture2D Render(Camera cam, RenderTexture rt, Graphic[] all, Dictionary<Graphic, bool> wasOn, Func<Graphic, bool> show)
        {
            foreach (var g in all) g.enabled = wasOn[g] && show(g);
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            foreach (var g in all) g.enabled = wasOn[g];
            return tex;
        }

        static RectInt Bounds(Camera cam, RenderTexture rt, Graphic[] all, Dictionary<Graphic, bool> wasOn, Func<Graphic, bool> show)
        {
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            var corners = new Vector3[4];
            foreach (var g in all)
            {
                if (!wasOn[g] || !show(g) || !g.gameObject.activeInHierarchy) continue;
                g.rectTransform.GetWorldCorners(corners);
                foreach (var c in corners)
                {
                    var s = RectTransformUtility.WorldToScreenPoint(cam, c);
                    xMin = Mathf.Min(xMin, s.x); yMin = Mathf.Min(yMin, s.y); xMax = Mathf.Max(xMax, s.x); yMax = Mathf.Max(yMax, s.y);
                }
            }
            if (xMin > xMax) return new RectInt();
            const int pad = 4;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(xMin) - pad, 0, rt.width), y0 = Mathf.Clamp(Mathf.FloorToInt(yMin) - pad, 0, rt.height);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(xMax) + pad, 0, rt.width), y1 = Mathf.Clamp(Mathf.CeilToInt(yMax) + pad, 0, rt.height);
            return new RectInt(x0, y0, x1 - x0, y1 - y0);
        }

        static Canvas RootCanvas(Canvas c)
        {
            var top = c;
            for (var t = c.transform.parent; t; t = t.parent)
                if (t.TryGetComponent<Canvas>(out var p)) top = p;
            return top;
        }

        static GameObject FindInScenes(string path)
        {
            var first = path.Split('/')[0];
            var rest = path.Length > first.Length ? path.Substring(first.Length + 1) : "";
            for (int i = 0; i < SceneManager.sceneCount; i++)
                foreach (var r in SceneManager.GetSceneAt(i).GetRootGameObjects())
                {
                    if (r.name != first) continue;
                    if (rest == "") return r;
                    var t = r.transform.Find(rest);
                    if (t) return t.gameObject;
                }
            return null;
        }

        static string RelativePath(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (; t && t != root; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        static string Sanitize(string s)
        {
            var sb = new StringBuilder();
            foreach (var ch in s) sb.Append(char.IsLetterOrDigit(ch) ? ch : '_');
            return sb.Length == 0 ? "child" : sb.ToString();
        }

        static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    }
}
