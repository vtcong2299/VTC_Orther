using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Scroll.Demo
{
    // ví dụ 4: bảng xếp hạng, gần hết danh sách thì tải trang kế
    public class PanelRank : DemoPanel
    {
        private const int PageSize = 20;
        private const int MaxCount = 100;
        private const int MyRank = 13;

        [SerializeField] private GameObject _loading;

        private ScrollData<RankData> _rank;

        // còn 3 item là hết thì gọi OnLoadMore
        public override void StartClass()
        {
            _rank = _scroll.Bind<RankItem, RankData>(CreatePage(1), (item, data, index) => item.SetInfo(data));
            _rank.SetLoadMore(OnLoadMore, 3);
            _loading.SetActive(false);
        }

        // bắt đầu tải trang kế
        private void OnLoadMore() => StartCoroutine(LoadMore());

        // giả lập chờ mạng, xong phải gọi LoadMoreDone
        private IEnumerator LoadMore()
        {
            _loading.SetActive(true);
            yield return new WaitForSecondsRealtime(0.8f);
            _loading.SetActive(false);
            _rank.AddRange(CreatePage(_rank.Count + 1));
            _rank.LoadMoreDone(_rank.Count < MaxCount);
        }

        // về hạng 1
        public void OnClickTop() => _rank.ScrollTo(0, ScrollAlign.Start, 0.4f);

        // cuộn mượt cho hạng của mình vào giữa khung
        public void OnClickMe() => _rank.ScrollTo(MyRank - 1, ScrollAlign.Center, 0.4f);

        // một trang xếp hạng giả bắt đầu từ hạng cho trước
        private static List<RankData> CreatePage(int firstRank)
        {
            var datas = new List<RankData>();
            for (int rank = firstRank; rank < firstRank + PageSize; ++rank)
            {
                bool isMe = rank == MyRank;
                datas.Add(new RankData { Rank = rank, Name = isMe ? "Tôi" : DemoData.GetPlayerName(rank * 3), Score = 100000 - rank * 730, IsMe = isMe });
            }
            return datas;
        }

        // coroutine dừng khi panel tắt nên phải báo lại, nếu không danh sách chờ mãi
        void OnDisable()
        {
            _loading.SetActive(false);
            if (_rank == null || !_rank.IsLoading) return;
            _rank.LoadMoreDone(true);
        }
    }
}
