using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Vtcong.Scroll
{
    // phần chạy bên trong: nối dữ liệu, pool, kiểu sắp xếp và hiệu ứng
    public sealed partial class LoopScroll : IScrollView, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float MinDeltaTime = 0.0001f;

        // một item vừa vẽ, chờ báo khi cả lượt vẽ đã xong
        private readonly struct DrawnItem
        {
            public readonly ScrollItem Item;
            public readonly int ShowId;
            public readonly ScrollShowReason Reason;

            // nhớ lượt vẽ của item
            public DrawnItem(ScrollItem item, ScrollShowReason reason)
            {
                Item = item;
                ShowId = item.ShowId;
                Reason = reason;
            }

            // item đã được vẽ lại hoặc thu hồi thì không báo nữa
            public bool IsCurrent => Item.ShowId == ShowId && Item.Index != ItemPool.NoIndex;
        }

        private readonly List<DrawnItem> _drawn = new List<DrawnItem>();
        // item vẽ ngay trong Bind, báo ở frame kế tiếp để người gọi kịp đăng ký OnItemShown
        private readonly List<DrawnItem> _openDrawn = new List<DrawnItem>();
        private readonly List<ScrollbarPressWatcher> _watchers = new List<ScrollbarPressWatcher>();

        private IScrollSource _source;
        private ScrollEngine _engine;
        private ItemPoolSet _pools;
        private IScrollEffects _effects;
        private ScrollAnimSettings _effectSettings;
        private GameObject _firstPrefab;
        private PointerEventData _dragData;
        private Vector2 _lastContentPosition;
        private int _showId;
        private int _lastSnapIndex = -1;

        #region Cấu hình cho engine

        internal RectTransform Viewport => ScrollRect.viewport ? ScrollRect.viewport : (RectTransform)ScrollRect.transform;
        internal List<ScrollItemPrefab> Items => _items;
        internal ScrollDirection Direction => _direction;
        internal float StartPadding => _startPadding;
        internal float EndPadding => _endPadding;
        internal GridStart GridStart => _gridStart;
        internal GridFixed GridFixed => _gridFixed;
        internal GridAlign GridAlign => _gridAlign;
        internal Vector2 CellSize => _cellSize;
        internal Vector2 CellSpacing => _cellSpacing;
        internal RectOffset GridPadding => _gridPadding ??= new RectOffset();
        internal float CrossItemSize => _crossItemSize;
        internal float CrossPaddingStart => _crossPaddingStart;
        internal float CrossPaddingEnd => _crossPaddingEnd;
        internal bool IsSnapEnabled => _snap || _paging;
        internal bool IsPaging => _paging;
        internal Vector2 SnapItemPivot => _snapItemPivot;
        internal Vector2 SnapViewPivot => _snapViewPivot;
        internal float SnapSmooth => _snapSmooth;
        internal bool IsUseScrollbar => _useScrollbar;
        internal float KeepDistance => _keepDistance;
        internal float CreateDistance => _createDistance;
        internal float DefaultItemSize => _defaultItemSize;
        internal bool IsEndless => _source != null && _source.IsEndless;

        // khoảng cách của prefab đầu tiên, prefab chưa khai cũng dùng số này
        internal float FirstSpacing => _items.Count == 0 ? 0f : _items[0].spacing;

        // prefab dùng để ước lượng cỡ item, chưa biết thì null
        internal RectTransform FirstPrefab => _firstPrefab ? _firstPrefab.transform as RectTransform : null;

        // người chơi đang giữ thanh cuộn
        internal bool IsScrollbarPressed
        {
            get
            {
                for (int i = 0; i < _watchers.Count; ++i)
                {
                    if (_watchers[i] && _watchers[i].IsPressed) return true;
                }
                return false;
            }
        }

        // prefab đầu tiên khai trong Inspector
        internal GameObject GetFirstPrefab()
        {
            for (int i = 0; i < _items.Count; ++i)
            {
                if (_items[i].prefab) return _items[i].prefab;
            }
            return null;
        }

        #endregion

        #region Mở và mở lại

        // gắn dữ liệu vào view, sai setup thì chỉ báo lỗi
        private ScrollData<TData> Open<TData>(ScrollData<TData> data, IEnumerable<TData> datas)
        {
            data.Fill(datas);
            if (IsBusy()) return data;
            string error = ScrollSetupCheck.FindError(this) ?? data.FindError();
            if (error != null)
            {
                Debug.LogError(error, this);
                return data;
            }

            PrepareScrollRect();
            _source?.Detach();
            _effects?.FinishAll();
            _engine?.RecycleAll();
            _source = data;
            _lastSnapIndex = -1;
            StartEngine(0);
            FinishDraw(_openDrawn);
            return data;
        }

        // tạo lại engine theo cấu hình hiện tại, isNewPool true thì nhân bản lại mọi item
        private void Reopen(bool isNewPool)
        {
            if (_engine == null || IsBusy()) return;
            _source.FinishRemoval();
            string error = ScrollSetupCheck.FindError(this);
            if (error != null)
            {
                Debug.LogError(error, this);
                return;
            }

            int index = _engine.FirstVisibleIndex;
            _effects?.FinishAll();
            _engine.RecycleAll();
            if (isNewPool)
            {
                PrepareScrollRect();
                _pools.DestroyAll();
                _pools = null;
            }
            StartEngine(index == ScrollEngine.NoIndex || IsEndless ? 0 : index);
            FinishDraw(null);
        }

        // dựng engine, pool, hiệu ứng rồi hiện từ item cho trước
        private void StartEngine(int index)
        {
            _firstPrefab = GetFirstPrefab();
            if (!_firstPrefab)
            {
                _firstPrefab = _source.GetSamplePrefab();
            }
            _engine = CreateEngine();
            _pools ??= new ItemPoolSet(_items, ScrollRect.content, SetupNewItem, OnItemReleased);
            SetupEffects();
            _engine.SetupSnap();
            _engine.Open(_source.ViewCount, index);
            RestartDrag();
            _lastContentPosition = ScrollRect.content.anchoredPosition;
        }

        // tạo phần sắp xếp theo layout
        private ScrollEngine CreateEngine()
        {
            switch (_layout)
            {
                case ScrollLayout.List: return new ListEngine(this);
                case ScrollLayout.Grid: return new GridEngine(this);
                case ScrollLayout.Staggered: return new StaggeredEngine(this);
                default: throw new ArgumentOutOfRangeException(nameof(_layout), _layout, null);
            }
        }

        // tạo phần hiệu ứng khi animation bật hoặc đổi preset
        private void SetupEffects()
        {
            ScrollAnimSettings settings = Anim;
            bool isNeeded = settings != null && settings.enabled;
            if (_effects != null && isNeeded && settings == _effectSettings) return;
            if (_effects != null)
            {
                // trả mọi item về dáng gốc trước khi bỏ
                _pools.Flush();
            }
            _effects = isNeeded ? new ScrollEffects(this, settings) : null;
            _effectSettings = settings;
        }

        // chỉnh ScrollRect cho hợp và theo dõi thanh cuộn
        private void PrepareScrollRect()
        {
            string warning = ScrollSetupCheck.FindWarning(this);
            if (warning != null)
            {
                Debug.LogWarning(warning, this);
            }

            ScrollRect rect = ScrollRect;
            if (ScrollSetupCheck.IsExpandViewport(rect))
            {
                rect.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
                rect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
            if (_layout != ScrollLayout.Grid)
            {
                // lưới được phép cuộn hai trục nên giữ như Inspector
                bool isVertical = new ScrollAxis(_direction).IsVertical;
                rect.vertical = isVertical;
                rect.horizontal = !isVertical;
            }
            _watchers.Clear();
            Watch(rect.horizontalScrollbar);
            Watch(rect.verticalScrollbar);
        }

        // gắn bộ theo dõi vào thanh cuộn
        private void Watch(Scrollbar scrollbar)
        {
            if (!scrollbar) return;
            if (!scrollbar.TryGetComponent(out ScrollbarPressWatcher watcher))
            {
                watcher = scrollbar.gameObject.AddComponent<ScrollbarPressWatcher>();
            }
            _watchers.Add(watcher);
        }

        // BindLoop chỉ chạy được với List
        private bool CanLoop()
        {
            if (_layout == ScrollLayout.List) return true;
            Debug.LogError($"{name}: BindLoop chỉ dùng cho layout List, đang hiện như Bind thường. Đổi Layout sang List.", this);
            return false;
        }

        // không cho mở lại view từ bên trong onShow
        private bool IsBusy()
        {
            if (_source == null || !_source.IsDrawing) return false;
            Debug.LogError($"{name}: không được Bind, Rebuild hoặc điều khiển danh sách bên trong onShow hay OnItemShown. Gọi từ nút bấm hoặc sự kiện khác.", this);
            return true;
        }

        // view sẵn sàng nhận lệnh cuộn
        private bool CanControl()
        {
            if (_engine == null)
            {
                Debug.LogWarning($"{name}: chưa Bind nên chưa cuộn được.", this);
                return false;
            }
            if (IsBusy()) return false;
            _source.FinishRemoval();
            return true;
        }

        #endregion

        #region ScrollData gọi

        internal bool CanAnimateRemoval => _effects != null && _effectSettings.enabled && isActiveAndEnabled;

        // danh sách này có đang được hiện không
        internal bool IsShowing(object source) => _engine != null && ReferenceEquals(_source, source);

        // nhận bộ dữ liệu mới
        internal void ResetData(int count, bool isResetPosition)
        {
            _effects?.FinishAll();
            if (IsPrefabUnknown())
            {
                StartEngine(0);
            }
            else
            {
                _engine.Reset(count, isResetPosition);
                RestartDrag();
            }
            FinishDraw(null);
        }

        // nhận các lần sửa, vẽ tối đa một lượt
        internal void ApplyEdits(List<ScrollEdit> edits, int count, bool isRedraw)
        {
            if (IsPrefabUnknown())
            {
                StartEngine(0);
                FinishDraw(null);
                return;
            }
            bool isAnimated = _effects != null && !IsEndless;
            if (isAnimated)
            {
                _effects.OnBeforeChange(edits);
            }
            _engine.ApplyEdits(edits, count, isRedraw);
            FinishDraw(null);
            if (isAnimated)
            {
                _effects.OnAfterChange();
            }
        }

        // vẽ lại các item đang hiện
        internal void RedrawAll()
        {
            _engine.RedrawAll();
            FinishDraw(null);
        }

        // vẽ lại item, danh sách vòng có thể đang hiện nhiều bản
        internal void RedrawAt(int index)
        {
            for (int i = 0; i < _engine.Shown.Count; ++i)
            {
                int viewIndex = _engine.Shown[i].Index;
                if (_source.ToDataIndex(viewIndex) != index) continue;
                _engine.RedrawAt(viewIndex);
                if (!IsEndless) break;
            }
            FinishDraw(null);
        }

        // cuộn tới phần tử
        internal void ScrollToData(int index, ScrollAlign align, float duration, ScrollEase ease)
        {
            _engine.ScrollTo(ToViewIndex(index), align, duration, ease);
            RestartDrag();
            FinishDraw(null);
        }

        // chạy hiệu ứng cho từng đoạn item đang hiện sắp bị xóa, trả về số đoạn phải chờ
        internal int PlayRemoval(List<ScrollEdit> edits, Action onDone)
        {
            List<ScrollItem> shown = _engine.Shown;
            int waiting = 0;
            int i = 0;
            while (i < shown.Count)
            {
                int start = shown[i].Index;
                if (ScrollEdit.MapForward(edits, start) >= 0)
                {
                    ++i;
                    continue;
                }
                int count = 1;
                ++i;
                while (i < shown.Count && shown[i].Index == start + count && ScrollEdit.MapForward(edits, start + count) < 0)
                {
                    ++count;
                    ++i;
                }
                if (!_effects.PlayRemove(start, count, onDone)) continue;
                ++waiting;
            }
            return waiting;
        }

        // kết thúc ngay mọi hiệu ứng
        internal void FinishEffects() => _effects?.FinishAll();

        // một trong các item sát mép danh sách đang được dựng
        internal bool IsNearEdge(int count, int remain, bool isStart)
        {
            List<ScrollItem> shown = _engine.Shown;
            if (shown.Count == 0) return false;
            return isStart ? shown[0].Index < remain : shown[shown.Count - 1].Index >= count - remain;
        }

        // vị trí dữ liệu đổi sang số thứ tự trong view, danh sách vòng lấy bản gần chỗ đang xem nhất
        private int ToViewIndex(int index)
        {
            if (!IsEndless) return index;
            int current = _engine.FirstVisibleIndex;
            int count = _source.ViewCount;
            if (current == ScrollEngine.NoIndex || count == 0) return index;
            int offset = index - _source.ToDataIndex(current);
            if (offset > count / 2)
            {
                offset -= count;
            }
            else if (offset < -count / 2)
            {
                offset += count;
            }
            return current + offset;
        }

        // lúc Bind danh sách trống và chưa biết prefab, giờ đã có dữ liệu thì phải tính lại cỡ
        private bool IsPrefabUnknown() => !_firstPrefab && _source.ViewCount > 0;

        #endregion

        #region Engine gọi

        // lấy item từ pool và đổ dữ liệu, lỗi thì null
        internal ScrollItem CreateItem(int viewIndex)
        {
            GameObject prefab = _source.GetPrefab(viewIndex);
            if (!prefab) return null;
            ItemPool pool = _pools.Get(prefab);
            if (pool == null) return null;

            ScrollItem item = pool.Take(viewIndex);
            item.Index = viewIndex;
            item.Slot = viewIndex;
            ++_showId;
            item.ShowId = _showId;
            _engine.PrepareItem(item.Rect);
            ScrollShowReason reason = _source.Draw(item, viewIndex);
            if (item.IsAutoSize)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(item.Rect);
            }
            _drawn.Add(new DrawnItem(item, reason));
            return item;
        }

        // dời content mà người xem không thấy nhảy, đang kéo tay thì kéo tiếp từ chỗ mới
        internal void ShiftContent(Vector2 delta)
        {
            if (delta == Vector2.zero) return;
            Vector2 velocity = ScrollRect.velocity;
            ScrollRect.content.anchoredPosition += delta;
            _lastContentPosition += delta;
            RestartDrag();
            // để ScrollRect không tính quãng dời này thành vận tốc
            ScrollRect.Rebuild(CanvasUpdate.PostLayout);
            ScrollRect.velocity = velocity;
        }

        // ScrollRect nhớ chỗ bắt đầu kéo, content bị dời thì phải nhớ lại
        private void RestartDrag()
        {
            if (!IsDragging || _dragData == null) return;
            ScrollRect.OnBeginDrag(_dragData);
        }

        // đặt neo cho item vừa nhân bản
        private void SetupNewItem(RectTransform rect) => _engine.SetupItem(rect);

        // item sắp dùng cho dữ liệu khác hoặc sắp tắt
        private void OnItemReleased(ScrollItem item) => _effects?.OnReleased(item.Rect);

        #endregion

        #region Mỗi frame

        // chạy sau ScrollRect: xếp item, hiệu ứng, xóa, snap, tải thêm
        void LateUpdate() => RunFrame(Mathf.Max(Time.unscaledDeltaTime, MinDeltaTime));

        // việc của một frame dài deltaTime giây
        private void RunFrame(float deltaTime)
        {
            if (_engine == null) return;
            RaiseOpenDrawn();
            RestoreDestroyed();
            _engine.Tick(deltaTime);
            FinishDraw(null);
            if (_effects != null)
            {
                _effects.Tick(deltaTime, GetSpeed(deltaTime));
            }
            _lastContentPosition = ScrollRect.content.anchoredPosition;
            _source.CheckRemoval();
            RaiseSnapEvents();
            if (!this || _engine == null) return;
            _source.Tick();
        }

        // item đang hiện bị code khác Destroy thì dựng lại
        private void RestoreDestroyed()
        {
            List<ScrollItem> shown = _engine.Shown;
            for (int i = 0; i < shown.Count; ++i)
            {
                if (shown[i].GameObject) continue;
                Debug.LogWarning($"{name}: item {shown[i].Index} bị Destroy từ bên ngoài, đang dựng lại. Muốn bỏ item thì gọi RemoveAt của ScrollData.", this);
                _source.Refresh();
                return;
            }
        }

        // tốc độ cuộn trên trục chính, không tính phần content bị dời
        private float GetSpeed(float deltaTime)
        {
            Vector2 moved = ScrollRect.content.anchoredPosition - _lastContentPosition;
            return Vector2.Dot(moved, _engine.Forward) / deltaTime;
        }

        // kết thúc một lượt vẽ: tắt item thừa rồi báo các item vừa vẽ, later khác null thì để dành phần báo người dùng
        private void FinishDraw(List<DrawnItem> later)
        {
            _pools.Flush();
            for (int i = 0; i < _drawn.Count; ++i)
            {
                DrawnItem drawn = _drawn[i];
                if (!drawn.IsCurrent) continue;
                _effects?.OnShown(drawn.Item.Rect, GetEffectIndex(drawn.Item), drawn.Reason);
                if (later == null)
                {
                    _source.RaiseShown(drawn.Item, drawn.Reason);
                    continue;
                }
                later.Add(drawn);
            }
            _drawn.Clear();
        }

        // báo các item đã vẽ trong Bind
        private void RaiseOpenDrawn()
        {
            if (_openDrawn.Count == 0) return;
            for (int i = 0; i < _openDrawn.Count; ++i)
            {
                if (!_openDrawn[i].IsCurrent) continue;
                _source.RaiseShown(_openDrawn[i].Item, _openDrawn[i].Reason);
            }
            _openDrawn.Clear();
        }

        // báo snap đổi item hoặc vừa đứng yên
        private void RaiseSnapEvents()
        {
            if (_source.IsRemoving) return;
            int index = _source.ToDataIndex(_engine.SnapIndex);
            bool isFinished = _engine.TryTakeSnapFinished(out int finishedView);
            int finished = isFinished ? _source.ToDataIndex(finishedView) : -1;
            if (index >= 0 && index < _source.ViewCount && index != _lastSnapIndex)
            {
                _lastSnapIndex = index;
                OnSnapChanged?.Invoke(index);
            }
            if (finished < 0) return;
            OnSnapFinished?.Invoke(finished);
        }

        #endregion

        #region Hiệu ứng đọc

        bool IScrollView.IsVertical => _engine != null && _engine.IsVertical;

        RectTransform IScrollView.Viewport => Viewport;

        int IScrollView.ShownCount => _engine == null ? 0 : _engine.Shown.Count;

        // item đang hiện thứ i
        void IScrollView.GetShown(int i, out RectTransform root, out int index)
        {
            ScrollItem item = _engine.Shown[i];
            root = item.Rect;
            index = GetEffectIndex(item);
        }

        // chỉ số cho phần hiệu ứng: đang chờ xóa thì vẫn đếm cả item sắp mất
        private int GetEffectIndex(ScrollItem item) => IsEndless ? _source.ToDataIndex(item.Index) : item.Index;

        #endregion

        #region Kéo

        // ngón tay vừa chạm: hiệu ứng mở chạy nhanh cho xong, item bị nhấn thu nhỏ
        void IInitializePotentialDragHandler.OnInitializePotentialDrag(PointerEventData eventData) => _effects?.OnPressStart(eventData);

        // bắt đầu kéo
        void IBeginDragHandler.OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            _dragData = eventData;
            IsDragging = true;
            _engine?.OnDragStarted();
            OnDragStarted?.Invoke();
        }

        // đang kéo
        void IDragHandler.OnDrag(PointerEventData eventData)
        {
            if (!IsDragging || eventData.button != PointerEventData.InputButton.Left) return;
            OnDragging?.Invoke();
        }

        // nhả tay
        void IEndDragHandler.OnEndDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            EndDrag();
        }

        // kết thúc kéo và tính trang kế tiếp
        private void EndDrag()
        {
            if (!IsDragging) return;
            IsDragging = false;
            _dragData = null;
            _engine?.OnDragReleased(ScrollRect.velocity);
            OnDragEnded?.Invoke();
        }

        // object tắt sẽ không nhận OnEndDrag; hiệu ứng dở phải xong ngay để lần bật sau không kẹt
        void OnDisable()
        {
            _effects?.FinishAll();
            // cả object đang tắt thì Unity cấm bật tắt con, việc xếp lại để tới frame đầu tiên sau khi bật
            if (_engine != null && gameObject.activeInHierarchy)
            {
                _source.FinishRemoval();
            }
            EndDrag();
            _engine?.RequestSnapCheck();
        }

        #endregion
    }
}
