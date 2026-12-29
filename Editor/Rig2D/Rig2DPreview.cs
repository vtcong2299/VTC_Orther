using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // Vẽ nhân vật (tư thế gốc hoặc một thời điểm của anim) vào RenderTexture
    public static class Rig2DPreview
    {
        private static Material _mat;

        // vẽ vùng view (toạ độ khung ghép); clip null thì vẽ tư thế gốc
        public static void Render(Rig2DRig rig, Dictionary<Rig2DPart, Rig2DMesh> meshes, Rig2DClip clip, float time, RenderTexture target, Rect view, Color background)
        {
            if (!_mat) _mat = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
            var rot = new float[Rig2DRig.BoneCount];
            var angle = new float[Rig2DRig.BoneCount];
            var pos = new Vector2[Rig2DRig.BoneCount];
            var offset = clip?.Sample(time, rot) ?? Vector2.zero;
            rig.Solve(rot, offset, pos, angle);

            var previous = RenderTexture.active;
            RenderTexture.active = target;
            GL.Clear(true, true, background);
            GL.PushMatrix();
            GL.LoadPixelMatrix(view.xMin, view.xMax, view.yMin, view.yMax);
            foreach (var part in rig.parts.OrderBy(p => p.order))
            {
                if (!part.use || !part.Tex) continue;
                if (!meshes.TryGetValue(part, out var mesh)) meshes[part] = mesh = new Rig2DMesh(rig, part);
                _mat.mainTexture = part.Tex;
                _mat.SetPass(0);
                GL.Begin(GL.TRIANGLES);
                GL.Color(Color.white);
                foreach (var i in mesh.Tris)
                {
                    var v = mesh.Verts[i];
                    GL.TexCoord2(v.x / part.Tex.width, v.y / part.Tex.height);
                    var p = mesh.Skin(rig, i, part.Rect.min, pos, angle);
                    GL.Vertex3(p.x, p.y, 0f);
                }
                GL.End();
            }
            GL.PopMatrix();
            RenderTexture.active = previous;
        }

        // vẽ tư thế gốc ra ảnh PNG, cạnh dài tối đa maxSize; trả tỉ lệ pixel ảnh trên pixel khung ghép
        public static byte[] ToPng(Rig2DRig rig, Rect view, int maxSize, Rig2DClip clip, float time, out float scale)
        {
            scale = Mathf.Min(1f, maxSize / Mathf.Max(view.width, view.height));
            var target = new RenderTexture(Mathf.CeilToInt(view.width * scale), Mathf.CeilToInt(view.height * scale), 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Render(rig, new Dictionary<Rig2DPart, Rig2DMesh>(), clip, time, target, view, Color.white);
            var png = Encode(target);
            target.Release();
            Object.DestroyImmediate(target);
            return png;
        }

        // vẽ bảng part đánh theo hàng, cột để AI nhận diện từng part
        public static byte[] SheetPng(Rig2DRig rig, int columns, int cell)
        {
            var rows = Mathf.CeilToInt(rig.parts.Count / (float)columns);
            var target = new RenderTexture(columns * cell, rows * cell, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            GL.Clear(true, true, Color.white);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, target.width, target.height, 0);
            for (int i = 0; i < rig.parts.Count; i++)
            {
                var box = new Rect(i % columns * cell, i / columns * cell, cell, cell);
                Graphics.DrawTexture(box, (i % columns + i / columns) % 2 == 0 ? Texture2D.whiteTexture : Texture2D.linearGrayTexture);
                var size = rig.parts[i].Size;
                size *= (cell - 16) / Mathf.Max(size.x, size.y);
                if (rig.parts[i].Tex) Graphics.DrawTexture(new Rect(box.center - size / 2f, size), rig.parts[i].Tex);
            }
            GL.PopMatrix();
            RenderTexture.active = previous;
            var png = Encode(target);
            target.Release();
            Object.DestroyImmediate(target);
            return png;
        }

        // đọc RenderTexture ra PNG
        private static byte[] Encode(RenderTexture target)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var tex = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = previous;
            var png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            return png;
        }
    }
}
