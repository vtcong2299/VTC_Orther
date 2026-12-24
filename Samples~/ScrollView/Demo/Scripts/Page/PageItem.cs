using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // nội dung một trang
    public class PageData
    {
        public string Title;
        public string Note;
        public Color Color;
    }

    // một trang lật ngang
    public class PageItem : MonoBehaviour
    {
        [SerializeField] private Image _photo;
        [SerializeField] private Text _txtTitle;
        [SerializeField] private Text _txtNote;

        // hiển thị một trang
        public void SetInfo(PageData data)
        {
            _photo.color = data.Color;
            _txtTitle.text = data.Title;
            _txtNote.text = data.Note;
        }
    }
}
