using System;
using UnityEngine;

namespace Vtcong.Scroll
{
    // phần ScrollData làm việc với view: vẽ item, tải thêm, chờ hiệu ứng xóa
    public abstract partial class ScrollData<TData> : IScrollSource
    {
        private readonly Action _onRemoveDone;
        private ScrollShowReason _reason = ScrollShowReason.Open;
        private bool _isDrawing;

        private bool _isRemoving;
        // item đang bị xóa lại phải dựng: không chờ hiệu ứng nữa
        private bool _isRemoveForced;
        private int _removeWaiting;
        private int _removedCount;

        private Action _onLoadMore;
        private int _loadRemain;
        private bool _isLoadAtStart;
        private bool _hasMore = true;
        private bool _isWaitLeave;
        private int _loadCount;

        // item vừa được đổ dữ liệu, dùng cho hiệu ứng riêng; không sửa danh sách trong này
        public event Action<ScrollShowInfo> OnItemShown;

        // cuối mỗi frame, mọi item đã đúng vị trí
        public event Action OnLayout;

        // đang chờ LoadMoreDone
        public bool IsLoading { get; private set; }

        internal LoopScroll Host { get; }

        internal bool IsEndless { get; }

        private string ViewName => Host ? Host.name : "LoopScroll";

        // chỉ LoopScroll.Bind tạo ra
        private protected ScrollData(LoopScroll host, bool isEndless)
        {
            Host = host;
            IsEndless = isEndless;
            _onRemoveDone = OnRemoveDone;
        }

        #region Kiểu item cụ thể

        // tìm lỗi khai báo lúc Bind, không lỗi thì null
        internal abstract string FindError();

        // prefab cho phần tử, lỗi thì null
        private protected abstract GameObject FindPrefab(int index);

        // gọi onShow cho item, trả về script của item
        private protected abstract void Show(ScrollItem item, TData data, int index);

        #endregion

        #region Tải thêm

        // gọi onLoadMore khi còn remain item là hết danh sách, tải xong phải gọi LoadMoreDone
        public void SetLoadMore(Action onLoadMore, int remain = 3, bool atStart = false)
        {
            _onLoadMore = onLoadMore;
            _loadRemain = Mathf.Max(remain, 1);
            _isLoadAtStart = atStart;
            ResetLoadMore();
        }

        // báo tải xong: hasMore false là hết hẳn, tải lỗi thì truyền true để cuộn lại sẽ thử lại
        public void LoadMoreDone(bool hasMore)
        {
            IsLoading = false;
            _hasMore = hasMore;
        }

        // cho phép tải lại từ đầu
        private void ResetLoadMore()
        {
            IsLoading = false;
            _hasMore = true;
            _isWaitLeave = false;
        }

        // gọi tải thêm khi gần hết danh sách, mỗi lần chỉ một lượt
        private void CheckLoadMore()
        {
            if (_onLoadMore == null || IsLoading || !_hasMore || _isRemoving || IsEndless || _datas.Count == 0) return;
            bool isNear = Host.IsNearEdge(_datas.Count, _loadRemain, _isLoadAtStart);
            if (_isWaitLeave && _datas.Count == _loadCount)
            {
                // lượt trước không thêm được gì: chờ cuộn ra xa rồi mới thử lại
                _isWaitLeave = isNear;
                return;
            }
            if (!isNear) return;

            IsLoading = true;
            _isWaitLeave = true;
            _loadCount = _datas.Count;
            try
            {
                _onLoadMore();
            }
            catch (Exception exception)
            {
                // coi như tải lỗi: cuộn ra xa rồi quay lại sẽ thử lại
                IsLoading = false;
                Debug.LogException(exception, Host);
            }
        }

        #endregion

        #region Chờ hiệu ứng xóa

        // chạy hiệu ứng cho các item đang hiện sắp bị xóa, không có gì để chạy thì false
        private bool TryPlayRemoval()
        {
            if (IsEndless || _edits.Count == 0 || !Host.CanAnimateRemoval) return false;
            int removed = 0;
            for (int i = 0; i < _edits.Count; ++i)
            {
                if (_edits[i].Count > 0) return false;
                removed -= _edits[i].Count;
            }

            _isRemoving = true;
            _isRemoveForced = false;
            _removedCount = removed;
            _removeWaiting = Host.PlayRemoval(_edits, _onRemoveDone);
            if (_removeWaiting > 0) return true;
            _isRemoving = false;
            return false;
        }

        // một nhóm chạy xong hiệu ứng, việc xóa thật để tới CheckRemoval
        private void OnRemoveDone() => --_removeWaiting;

        // xóa thật khỏi view
        private void ApplyRemoval()
        {
            _isRemoving = false;
            ScrollShowReason oldReason = _reason;
            _reason = ScrollShowReason.Refresh;
            try
            {
                Host.ApplyEdits(_edits, _datas.Count, _isRedrawPending);
            }
            finally
            {
                ClearPending();
                _reason = oldReason;
            }
        }

        // xóa thật ngay, không chờ hiệu ứng
        private void FinishRemoval()
        {
            if (!_isRemoving) return;
            if (!Host || !Host.IsShowing(this))
            {
                _isRemoving = false;
                ClearPending();
                return;
            }
            Host.FinishEffects();
            if (!_isRemoving) return;
            ApplyRemoval();
        }

        #endregion

        #region LoopScroll gọi

        int IScrollSource.ViewCount => _isRemoving ? _datas.Count + _removedCount : _datas.Count;

        bool IScrollSource.IsEndless => IsEndless;

        bool IScrollSource.IsDrawing => _isDrawing;

        bool IScrollSource.IsRemoving => _isRemoving;

        // đổi số thứ tự trong view sang vị trí dữ liệu
        private int ToDataIndex(int viewIndex)
        {
            if (viewIndex == ItemPool.NoIndex || viewIndex == ItemPool.RemovedIndex || _datas.Count == 0) return -1;
            if (IsEndless)
            {
                int index = viewIndex % _datas.Count;
                return index < 0 ? index + _datas.Count : index;
            }
            return _isRemoving ? ScrollEdit.MapForward(_edits, viewIndex) : viewIndex;
        }

        // đổi số thứ tự trong view sang vị trí dữ liệu
        int IScrollSource.ToDataIndex(int viewIndex) => ToDataIndex(viewIndex);

        // prefab của item
        GameObject IScrollSource.GetPrefab(int viewIndex)
        {
            int index = ToDataIndex(viewIndex);
            if (index < 0)
            {
                _isRemoveForced = true;
                return null;
            }
            return SafeFindPrefab(index);
        }

        // prefab của phần tử đầu tiên
        GameObject IScrollSource.GetSamplePrefab() => _datas.Count == 0 ? null : SafeFindPrefab(0);

        // đổ dữ liệu, lỗi trong onShow không được làm hỏng bố cục
        ScrollShowReason IScrollSource.Draw(ScrollItem item, int viewIndex)
        {
            int index = ToDataIndex(viewIndex);
            _isDrawing = true;
            try
            {
                Show(item, _datas[index], index);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, item.GameObject);
            }
            finally
            {
                _isDrawing = false;
            }
            bool isInserted = !_isRemoving && _edits.Count > 0 && ScrollEdit.IsInserted(_edits, index);
            return isInserted ? ScrollShowReason.Insert : _reason;
        }

        // báo người dùng item vừa hiện
        void IScrollSource.RaiseShown(ScrollItem item, ScrollShowReason reason)
        {
            if (OnItemShown == null || !item.Script) return;
            int index = ToDataIndex(item.Index);
            if (index < 0) return;
            _isDrawing = true;
            try
            {
                OnItemShown(new ScrollShowInfo(item.Script, item.Rect, index, reason));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, item.GameObject);
            }
            finally
            {
                _isDrawing = false;
            }
        }

        // view chuyển sang danh sách khác
        void IScrollSource.Detach()
        {
            _isRemoving = false;
            ClearPending();
        }

        // hiệu ứng xóa xong hoặc phải dừng sớm thì xóa thật
        void IScrollSource.CheckRemoval()
        {
            if (!_isRemoving) return;
            if (_isRemoveForced)
            {
                FinishRemoval();
                return;
            }
            if (_removeWaiting > 0) return;
            ApplyRemoval();
        }

        // xóa thật ngay
        void IScrollSource.FinishRemoval() => FinishRemoval();

        // việc cuối frame: kiểm tra tải thêm rồi báo phần hiệu ứng riêng
        void IScrollSource.Tick()
        {
            _reason = ScrollShowReason.Scroll;
            CheckLoadMore();
            OnLayout?.Invoke();
        }

        // gọi getPrefab của người dùng, lỗi thì báo và coi như không có prefab
        private GameObject SafeFindPrefab(int index)
        {
            _isDrawing = true;
            try
            {
                return FindPrefab(index);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, Host);
                return null;
            }
            finally
            {
                _isDrawing = false;
            }
        }

        #endregion
    }
}
