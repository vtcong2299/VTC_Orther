using UnityEditor;

namespace Vtcong.Orther.Editor.Vfx
{
    // nối pixelfx với tool vtc-vfx: export qua MCP và material uber pixel cho cả cửa sổ VTC > PixelFX
    [InitializeOnLoad]
    public static class VfxPixelFxBridge
    {
        // đăng ký hook khi Editor nạp lại domain
        static VfxPixelFxBridge()
        {
            Tool_VtcVfx.PixelFxList = query => PixelFxExporter.List(query);
            Tool_VtcVfx.PixelFxExport = (id, palette, output, additive) => PixelFxExporter.ExportParticle(id, palette, output, false, additive);
            PixelFxExporter.MaterialFactory = (path, texture, additive) => VfxUber.CreateAt(path, texture, additive ? "add" : "alpha", true);
        }
    }
}
