using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Scroll.Demo
{
    // ví dụ 3: hai loại prefab cao thấp khác nhau, kéo lên đầu thì tải tin cũ
    public class PanelChat : DemoPanel
    {
        private const int PageSize = 15;
        private const int MaxOldPage = 4;

        private static readonly string[] Texts =
        {
            "Chào cả nhà!",
            "Tối nay 8 giờ mình đi phó bản nhé, ai rảnh thì điểm danh giúp mình với.",
            "Ok bạn ơi",
            "Mình vừa mở được rương huyền thoại, bên trong có chiếc nhẫn băng giá mà mình săn suốt ba tuần nay. Đúng là kiên trì sẽ được đền đáp!",
            "Đỉnh quá",
            "Cho mình xin công thức nâng cấp khiên đồng với, mình thử mấy lần đều bị thất bại."
        };

        [SerializeField] private ChatItem _otherPrefab;
        [SerializeField] private ChatItem _mePrefab;

        private ScrollData<ChatData> _chat;
        private int _oldPage;
        private int _sentCount;

        // getPrefab chọn prefab cho từng tin, cả hai prefab đều nằm trong Items của LoopScroll
        public override void StartClass()
        {
            _chat = _scroll.Bind<ChatItem, ChatData>(CreatePage(0), (item, data, index) => item.SetInfo(data), (data, index) => data.IsMe ? _mePrefab : _otherPrefab);
            _chat.SetLoadMore(OnLoadOld, atStart: true);
            _chat.ScrollToEnd();
        }

        // gần tới tin đầu tiên thì tải thêm tin cũ
        private void OnLoadOld() => StartCoroutine(LoadOld());

        // giả lập chờ mạng, keepView giữ tin đang đọc đứng yên
        private IEnumerator LoadOld()
        {
            yield return new WaitForSecondsRealtime(0.6f);
            ++_oldPage;
            _chat.InsertRange(0, CreatePage(_oldPage), keepView: true);
            _chat.LoadMoreDone(_oldPage < MaxOldPage);
        }

        // gửi tin mới rồi cuộn xuống cuối, gán vào onClick của nút Gửi
        public void OnClickSend()
        {
            _chat.Add(new ChatData { Sender = "Tôi", Text = Texts[_sentCount % Texts.Length], IsMe = true });
            _chat.ScrollToEnd(0.25f);
            ++_sentCount;
        }

        // một trang tin nhắn giả
        private static List<ChatData> CreatePage(int page)
        {
            var datas = new List<ChatData>();
            for (int i = 0; i < PageSize; ++i)
            {
                bool isMe = i % 3 == 2;
                string sender = isMe ? "Tôi" : DemoData.GetPlayerName(i + page);
                datas.Add(new ChatData { Sender = page == 0 ? sender : $"{sender} (cũ {page})", Text = Texts[(i * 5 + page) % Texts.Length], IsMe = isMe });
            }
            return datas;
        }

        // coroutine dừng khi panel tắt nên phải báo lại, nếu không danh sách chờ mãi
        void OnDisable()
        {
            if (_chat == null || !_chat.IsLoading) return;
            _chat.LoadMoreDone(true);
        }
    }
}
