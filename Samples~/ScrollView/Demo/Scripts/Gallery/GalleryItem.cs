using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // một tấm ảnh
    public class GalleryData
    {
        public string Title;
        public float Height;
        public Color Color;
    }

    // ô ảnh trong lưới so le
    public class GalleryItem : MonoBehaviour
    {
        [SerializeField] private RectTransform _rect;
        [SerializeField] private Image _photo;
        [SerializeField] private Text _txtTitle;

        // đặt chiều cao theo ảnh, bề ngang do LoopScroll chia
        public void SetInfo(GalleryData data)
        {
            _photo.color = data.Color;
            _txtTitle.text = data.Title;
            _rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, data.Height);
        }
    }
}
