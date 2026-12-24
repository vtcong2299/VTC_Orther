using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // một tin nhắn
    public class ChatData
    {
        public string Sender;
        public string Text;
        public bool IsMe;
    }

    // bong bóng chat, tự đổi chiều cao theo nội dung
    public class ChatItem : MonoBehaviour
    {
        private const float MaxTextWidth = 640f;
        private const float BubblePaddingX = 56f;
        // chữ rộng hẹp khác nhau vài % theo độ phân giải, chừa dư để không bị xuống dòng
        private const float TextSlack = 1.06f;
        private const float ItemPaddingY = 96f;

        [SerializeField] private RectTransform _rect;
        [SerializeField] private RectTransform _bubble;
        [SerializeField] private Text _txtSender;
        [SerializeField] private Text _txtMessage;

        // đặt chữ trước rồi tính cỡ, LoopScroll đo lại chiều cao ngay sau hàm này
        public void SetInfo(ChatData data)
        {
            _txtSender.text = data.Sender;
            _txtMessage.text = data.Text;
            float width = Mathf.Min(Mathf.Max(_txtMessage.preferredWidth, _txtSender.preferredWidth), MaxTextWidth);
            _bubble.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Ceil(width * TextSlack) + BubblePaddingX);
            _rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _txtMessage.preferredHeight + ItemPaddingY);
        }
    }
}
