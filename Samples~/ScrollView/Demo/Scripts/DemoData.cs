using UnityEngine;

namespace Vtcong.Scroll.Demo
{
    // tên và màu giả dùng chung cho các ví dụ
    public static class DemoData
    {
        private static readonly string[] ItemNames = { "Kiếm gỗ", "Khiên đồng", "Thuốc hồi máu", "Giày nhanh nhẹn", "Áo choàng lửa", "Nhẫn băng giá", "Cung thợ săn", "Sách phép cổ", "Mũ hiệp sĩ", "Ngọc lục bảo" };
        private static readonly string[] PlayerNames = { "Ánh Dương", "Bảo Ngọc", "Quốc Huy", "Thảo Vy", "Đức Mạnh", "Khánh Linh", "Tuấn Kiệt", "Mỹ Duyên", "Hữu Phước", "Yến Nhi" };
        private static readonly Color[] Colors =
        {
            new Color32(255, 107, 107, 255), new Color32(255, 169, 77, 255), new Color32(255, 212, 59, 255), new Color32(81, 207, 102, 255),
            new Color32(32, 201, 151, 255), new Color32(51, 154, 240, 255), new Color32(132, 94, 247, 255), new Color32(240, 101, 149, 255)
        };

        // tên món đồ thứ index
        public static string GetItemName(int index) => ItemNames[index % ItemNames.Length];

        // tên người chơi thứ index
        public static string GetPlayerName(int index) => PlayerNames[index % PlayerNames.Length];

        // màu thứ index
        public static Color GetColor(int index) => Colors[index % Colors.Length];
    }
}
