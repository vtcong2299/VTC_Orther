using UnityEngine;

namespace Vtcong.Scroll.Demo
{
    // khung chung của các panel ví dụ
    public abstract class DemoPanel : MonoBehaviour
    {
        [SerializeField] private string _title;
        [SerializeField, TextArea] private string _note;
        [SerializeField] protected LoopScroll _scroll;

        public string Title => _title;
        public string Note => _note;

        // gọi đúng một lần từ DemoController, Bind danh sách ở đây
        public abstract void StartClass();

        // mở panel và chạy lại hiệu ứng mở
        public virtual void Show()
        {
            gameObject.SetActive(true);
            _scroll.PlayIntro();
        }

        // tắt panel, danh sách giữ nguyên chỗ đang cuộn
        public void Hide() => gameObject.SetActive(false);
    }
}
