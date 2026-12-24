using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll
{
    // gắn cạnh ScrollRect rồi gọi Bind: chỉ dựng các item trong khung nhìn, cuộn tới đâu dùng lại tới đó
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ScrollRect))]
    [AddComponentMenu("VTC/Loop Scroll")]
    // chạy sau ScrollRect để dùng vị trí content mới nhất của frame
    [DefaultExecutionOrder(100)]
    public sealed partial class LoopScroll : MonoBehaviour
    {
        [SerializeField] private ScrollRect _scrollRect;
        [SerializeField] private ScrollLayout _layout;
        [SerializeField] private List<ScrollItemPrefab> _items = new List<ScrollItemPrefab>();

        // List, Staggered
        [SerializeField] private ScrollDirection _direction;
        [SerializeField] private float _startPadding;
        [SerializeField] private float _endPadding;

        // Grid
        [SerializeField] private GridStart _gridStart;
        [SerializeField] private GridFixed _gridFixed;
        [SerializeField, Min(1)] private int _lineCount = 3;
        [SerializeField] private Vector2 _cellSize;
        [SerializeField] private Vector2 _cellSpacing;
        [SerializeField] private RectOffset _gridPadding;
        [SerializeField] private GridAlign _gridAlign;

        // Staggered
        [SerializeField, Min(0)] private float _crossItemSize;
        [SerializeField] private float _crossPaddingStart;
        [SerializeField] private float _crossPaddingEnd;

        // Cuộn
        [SerializeField] private bool _snap;
        [SerializeField] private bool _paging;
        [SerializeField] private Vector2 _snapItemPivot = new Vector2(0.5f, 0.5f);
        [SerializeField] private Vector2 _snapViewPivot = new Vector2(0.5f, 0.5f);
        [SerializeField, Min(0)] private float _snapSmooth = 0.15f;
        [SerializeField] private bool _useScrollbar = true;

        // Nâng cao
        [SerializeField, Min(0)] private float _keepDistance = 300f;
        [SerializeField, Min(0)] private float _createDistance = 200f;
        [SerializeField, Min(0)] private float _defaultItemSize;

        // Animation
        [SerializeField] private ScrollAnimSettings _anim = new ScrollAnimSettings();
        [SerializeField] private ScrollAnimPreset _animPreset;

        public event Action OnDragStarted;
        public event Action OnDragging;
        public event Action OnDragEnded;

        // item gần điểm snap nhất vừa đổi
        public event Action<int> OnSnapChanged;

        // item đã vào đúng điểm snap
        public event Action<int> OnSnapFinished;

        public ScrollLayout Layout => _layout;

        // đã Bind thành công
        public bool IsInitialized => _engine != null;

        public bool IsDragging { get; private set; }

        public int ItemCount => _source == null ? 0 : _source.ViewCount;

        // cấu hình animation đang dùng, preset được ưu tiên
        public ScrollAnimSettings Anim => _animPreset ? _animPreset.settings : _anim;

        public ScrollRect ScrollRect
        {
            get
            {
                if (!_scrollRect)
                {
                    TryGetComponent(out _scrollRect);
                }
                return _scrollRect;
            }
        }

        // số cột hoặc hàng của Grid và Staggered, đổi được lúc đang chạy (xoay màn hình)
        public int LineCount
        {
            get => _lineCount;
            set
            {
                value = Mathf.Max(value, 1);
                if (value == _lineCount) return;
                _lineCount = value;
                Reopen(false);
            }
        }

        // quãng đã cuộn từ đầu danh sách (px), âm khi đang kéo quá mép đầu
        public float ScrollOffset => _engine == null ? 0f : Vector2.Dot(ScrollRect.content.anchoredPosition, _engine.Forward);

        #region Dữ liệu

        // hiện danh sách, onShow đổ dữ liệu vào item; getPrefab chọn prefab khi có nhiều loại
        public ScrollData<TData> Bind<TItem, TData>(IEnumerable<TData> datas, Action<TItem, TData, int> onShow, Func<TData, int, Component> getPrefab = null) where TItem : Component => Open(new BoundScrollData<TItem, TData>(this, onShow, null, getPrefab, false), datas);

        // như trên, onShow nhận thêm isSelected của ScrollData.Select
        public ScrollData<TData> Bind<TItem, TData>(IEnumerable<TData> datas, Action<TItem, TData, int, bool> onShow, Func<TData, int, Component> getPrefab = null) where TItem : Component => Open(new BoundScrollData<TItem, TData>(this, null, onShow, getPrefab, false), datas);

        // cuộn vòng vô tận, chỉ dùng cho layout List
        public ScrollData<TData> BindLoop<TItem, TData>(IEnumerable<TData> datas, Action<TItem, TData, int> onShow, Func<TData, int, Component> getPrefab = null) where TItem : Component => Open(new BoundScrollData<TItem, TData>(this, onShow, null, getPrefab, CanLoop()), datas);

        // cuộn vòng vô tận, onShow nhận thêm isSelected
        public ScrollData<TData> BindLoop<TItem, TData>(IEnumerable<TData> datas, Action<TItem, TData, int, bool> onShow, Func<TData, int, Component> getPrefab = null) where TItem : Component => Open(new BoundScrollData<TItem, TData>(this, null, onShow, getPrefab, CanLoop()), datas);

        // thay dữ liệu khi không giữ ScrollData, phải đúng kiểu đã Bind
        public void SetData<TData>(IEnumerable<TData> datas, bool resetPos = true)
        {
            if (_source is ScrollData<TData> data)
            {
                data.SetData(datas, resetPos);
                return;
            }
            Debug.LogError($"{name}: chưa Bind với kiểu dữ liệu {typeof(TData).Name}. Gọi Bind trước rồi mới SetData.", this);
        }

        #endregion

        #region Điều khiển

        // chuyển sang chế độ lật trang, mỗi lần vuốt đi một item
        public void UsePaging()
        {
            _snap = true;
            _paging = true;
            _snapItemPivot = new Vector2(0.5f, 0.5f);
            _snapViewPivot = new Vector2(0.5f, 0.5f);
            _engine?.SetupSnap();
        }

        // cuộn để item vào đúng điểm snap
        public void SnapTo(int index)
        {
            if (!CanControl()) return;
            if (index < 0 || index >= _source.ViewCount)
            {
                Debug.LogWarning($"{name}: SnapTo({index}) nằm ngoài danh sách có {_source.ViewCount} phần tử, bỏ qua.", this);
                return;
            }
            _engine.SnapTo(ToViewIndex(index));
        }

        // chạy lại hiệu ứng mở cho các item đang hiện
        public void PlayIntro() => _effects?.PlayIntro();

        // áp dụng cấu hình vừa đổi lúc đang chạy, giữ item đang xem
        public void Rebuild() => Reopen(true);

        // object của item nếu đang được dựng, không thì null
        public RectTransform GetShownItem(int index)
        {
            if (_engine == null) return null;
            List<ScrollItem> shown = _engine.Shown;
            for (int i = 0; i < shown.Count; ++i)
            {
                if (_source.ToDataIndex(shown[i].Index) == index) return shown[i].Rect;
            }
            return null;
        }

        #endregion

#if UNITY_EDITOR
        // tự gán ScrollRect trên cùng object
        void OnValidate()
        {
            if (!_scrollRect) TryGetComponent(out _scrollRect);
        }
#endif
    }
}
