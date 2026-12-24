using System.Collections.Generic;

namespace Vtcong.Scroll.Demo
{
    // ví dụ 5: lưới so le, ảnh cao thấp khác nhau tự lấp vào cột ngắn nhất
    public class PanelGallery : DemoPanel
    {
        // số cột và lề đặt trong Inspector, ở đây chỉ đưa dữ liệu
        public override void StartClass()
        {
            var datas = new List<GalleryData>();
            for (int i = 0; i < 80; ++i)
            {
                datas.Add(new GalleryData { Title = $"Ảnh số {i + 1}", Height = 240f + i * 7 % 5 * 70f, Color = DemoData.GetColor(i * 3) });
            }
            _scroll.Bind<GalleryItem, GalleryData>(datas, (item, data, index) => item.SetInfo(data));
        }
    }
}
