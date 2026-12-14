using UnityEditor;
using UnityEngine;

namespace Vtcong.Orther.Editor
{
    // mở trang tải chính thức của các app làm asset chạy ngoài Unity
    internal static class ExternalToolsMenu
    {
        private const string Root = "VTC/External Tools/";

        // vẽ pixel art và animation từng frame
        [MenuItem(Root + "Aseprite (pixel art, trả phí)", priority = 50)] private static void Aseprite() => Application.OpenURL("https://www.aseprite.org/");

        // vẽ map 2D, đưa vào Unity bằng SuperTiled2Unity
        [MenuItem(Root + "Tiled (tilemap, free)", priority = 51)] private static void Tiled() => Application.OpenURL("https://www.mapeditor.org/");

        // vẽ tilemap trên web, xuất package Unity
        [MenuItem(Root + "Sprite Fusion (tilemap web, free)", priority = 52)] private static void SpriteFusion() => Application.OpenURL("https://www.spritefusion.com/");

        // tạo vật liệu PBR bằng node
        [MenuItem(Root + "Material Maker (vật liệu PBR, free)", priority = 53)] private static void MaterialMaker() => Application.OpenURL("https://www.materialmaker.org/");

        // sửa ảnh và vẽ vector
        [MenuItem(Root + "Affinity (ảnh và vector, free)", priority = 54)] private static void Affinity() => Application.OpenURL("https://www.affinity.studio/");

        // đóng gói atlas
        [MenuItem(Root + "TexturePacker (atlas, trả phí)", priority = 55)] private static void TexturePacker() => Application.OpenURL("https://www.codeandweb.com/texturepacker");

        // animation xương 2D
        [MenuItem(Root + "Spine (animation xương, trả phí)", priority = 56)] private static void Spine() => Application.OpenURL("https://esotericsoftware.com/");
    }
}
