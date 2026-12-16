using System.Collections.Generic;

namespace Vtcong.Sdf.Editor
{
    internal static class SdfPresetLibrary
    {
        // tên tiếng Việt của nhóm và preset có sẵn
        public static readonly Dictionary<string, string> Labels = new()
        {
            { "Add", "Đắp đất" }, { "Cut", "Khoét" }, { "Combo", "Combo" },
            { "MoundSmall", "Ụ nhỏ" }, { "MoundRound", "Ụ tròn" }, { "MoundLong", "Ụ dài" }, { "Hill", "Đồi" },
            { "Plateau", "Bệ vuông" }, { "Rock", "Tảng đá" }, { "Pillar", "Cột tròn" },
            { "TunnelRound", "Hầm tròn" }, { "TunnelSlope", "Hầm tròn dốc" }, { "TunnelBox", "Hầm vuông" },
            { "TunnelBoxSlope", "Hầm vuông dốc" }, { "TunnelBoxCorner", "Hầm góc L" }, { "Pit", "Hố tròn" },
            { "Crater", "Hố nông" }, { "Chamber", "Buồng ngầm" }, { "Shaft", "Giếng đứng" },
            { "AntNest", "Tổ kiến" }, { "MoundTunnel", "Ụ có hầm xuyên" }, { "BlockTunnel", "Khối có hầm vuông" },
            { "Ridge", "Sống núi" }, { "Spike", "Chóp nhọn" }, { "Terrace", "Bậc thang" }, { "Butte", "Núi bàn" },
            { "RockCluster", "Cụm đá góc" }, { "Ramp", "Dốc thẳng" }, { "CliffWall", "Vách đá" },
            { "Trench", "Rãnh vuông" }, { "SquarePit", "Hố vuông" }, { "Canyon", "Hẻm núi" },
        };
    }
}
