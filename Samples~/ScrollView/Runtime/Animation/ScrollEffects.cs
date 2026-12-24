using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Vtcong.Scroll
{
    // chạy mọi hiệu ứng của một danh sách: mở, cuộn tới, chèn, xóa, khép chỗ, theo vị trí và nhấn
    internal sealed partial class ScrollEffects : IScrollEffects
    {
        const float MaxDelta = 1f / 30f;
        const float FastSpeed = 1400f;
        const float RushTime = 0.08f;
        const int TicksBeforeRestore = 2;

        readonly IScrollView _view;
        readonly ScrollAnimSettings _settings;
        readonly Dictionary<RectTransform, ScrollEffectItem> _items = new Dictionary<RectTransform, ScrollEffectItem>();
        readonly List<ScrollEffectItem> _live = new List<ScrollEffectItem>();
        readonly List<ScrollRemoveGroup> _ready = new List<ScrollRemoveGroup>();
        readonly List<RectTransform> _dead = new List<RectTransform>();

        float _speed;
        bool _introPending;
        bool _finishing;
        uint _seed = 2463534242u;
        int _sweepAt = 64;
        ScrollEffectItem _pressed;
        PointerEventData _pressData;

        // nối với danh sách và cấu hình; cấu hình được đọc trực tiếp nên chỉnh lúc đang chạy vẫn có tác dụng
        internal ScrollEffects(IScrollView view, ScrollAnimSettings settings)
        {
            _view = view;
            _settings = settings;
        }

        // item vừa hiện: chọn hiệu ứng theo lý do và đặt dáng đầu tiên ngay để không bị nháy
        public void OnShown(RectTransform root, int index, ScrollShowReason reason)
        {
            if (!root) return;
            ScrollEffectItem item = GetItem(root);
            if (item.liveSlot < 0)
            {
                item.liveSlot = _live.Count;
                _live.Add(item);
            }
            else if (_changing || item.index != index || (item.group != null && item.group.fired))
            {
                // root đổi sang dữ liệu khác mà chưa qua OnReleased
                LeaveGroup(item);
                item.ResetAll();
            }
            item.index = index;

            if (_settings.enabled && !_finishing && item.group == null) BeginShow(item, reason);
            Apply(item);
        }

        // chọn hiệu ứng hiện ra theo lý do
        void BeginShow(ScrollEffectItem item, ScrollShowReason reason)
        {
            switch (reason)
            {
                case ScrollShowReason.Open:
                    BeginIntro(item);
                    break;
                case ScrollShowReason.Scroll:
                    // cuộn nhanh mà vẫn làm hiệu ứng thì chỉ thấy ô trống
                    if (!_changing && Mathf.Abs(_speed) <= FastSpeed && HasMotion(_settings.enter)) item.appear = ScrollTrack.Begin(_settings.enter, 0f);
                    break;
                case ScrollShowReason.Insert:
                    // đang trong lần chèn thì OnAfterChange lo, vì lúc đó mới biết hết các item
                    if (!_changing && HasMotion(_settings.insert)) item.appear = ScrollTrack.Begin(_settings.insert, 0f);
                    break;
                case ScrollShowReason.Refresh:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(reason), reason, null);
            }
        }

        // item bị thu hồi: trả node con về gốc ngay vì root có thể được dùng lại trong cùng frame
        public void OnReleased(RectTransform root)
        {
            if (ReferenceEquals(root, null) || !_items.TryGetValue(root, out ScrollEffectItem item) || item.liveSlot < 0) return;
            LeaveGroup(item);
            item.ResetAll();
            RemoveLive(item);
        }

        // mỗi frame: chạy các kênh, ghi xuống node con, rồi mới báo các lệnh xóa đã xong
        public void Tick(float unscaledDeltaTime, float speed)
        {
            _speed = speed;
            float dt = Mathf.Clamp(unscaledDeltaTime, 0f, MaxDelta);
            CheckRelease();

            for (int i = _live.Count - 1; i >= 0; i--)
            {
                ScrollEffectItem item = _live[i];
                if (!item.root)
                {
                    LeaveGroup(item);
                    RemoveLive(item);
                    _items.Remove(item.root);
                    continue;
                }
                item.Advance(dt);
                AdvanceRemove(item, dt);
            }

            if (_introPending) ResolveIntro();
            ApplyAll();
            FireReady();
        }

        // chạy lại hiệu ứng mở cho các item đang hiện, item đang bị xóa thì bỏ qua
        public void PlayIntro()
        {
            if (!_settings.enabled) return;
            for (int i = 0; i < _live.Count; i++)
            {
                if (_live[i].group != null) continue;
                _live[i].StopAppear();
                BeginIntro(_live[i]);
            }
            ApplyAll();
        }

        // kết thúc ngay mọi hiệu ứng; các lệnh sửa phát sinh trong onDone cũng không mở hiệu ứng mới
        public void FinishAll()
        {
            bool wasFinishing = _finishing;
            _finishing = true;
            try
            {
                DropSnapshots();
                _introPending = false;
                _pressed = null;
                _pressData = null;
                for (int i = 0; i < _live.Count; i++)
                {
                    ScrollEffectItem item = _live[i];
                    item.StopAppear();
                    item.StopMove();
                    item.StopPress();
                    if (item.group != null && item.remove.running) CompleteRemove(item);
                }
                FireReady();
            }
            finally
            {
                _finishing = wasFinishing;
                // lõi không thu hồi item đã xóa thì vẫn phải hiện lại, không để item tàng hình
                for (int i = 0; i < _live.Count; i++)
                {
                    if (_live[i].group != null && _live[i].group.fired) ClearRemove(_live[i]);
                }
                ApplyAll();
            }
        }

        // ---- mở danh sách ----

        // đặt item ở dáng ban đầu và chờ tới Tick mới biết thứ tự chạy
        void BeginIntro(ScrollEffectItem item)
        {
            if (_finishing || !HasMotion(_settings.intro)) return;
            item.appear = ScrollTrack.Begin(_settings.intro, 0f);
            item.waitingIntro = true;
            _introPending = true;
        }

        // tính độ trễ của từng item theo thứ tự đã chọn, chỉ tính item nằm trong khung nhìn
        void ResolveIntro()
        {
            _introPending = false;
            bool vertical = _view.IsVertical;
            Vector2 view = _view.Viewport.rect.size;
            float half = (vertical ? view.y : view.x) * 0.5f;

            int count = 0;
            Vector2 total = Vector2.zero;
            Vector2 first = Vector2.zero;
            int shown = _view.ShownCount;
            for (int i = 0; i < shown; i++)
            {
                if (!TryGetWaiting(i, out ScrollEffectItem item)) continue;
                Measure(item, out Vector2 center, out Vector2 size);
                if (!IsInside(vertical ? center.y : center.x, vertical ? size.y : size.x, half))
                {
                    item.StopAppear();
                    continue;
                }
                if (count == 0) first = center;
                total += size;
                count++;
            }

            Vector2 step = count > 0 ? total / count : Vector2.one;
            step = new Vector2(Mathf.Max(1f, step.x), Mathf.Max(1f, step.y));
            int k = 0;
            for (int i = 0; i < shown; i++)
            {
                if (!TryGetWaiting(i, out ScrollEffectItem item)) continue;
                Measure(item, out Vector2 center, out _);
                int column = Mathf.RoundToInt(Mathf.Abs(center.x - first.x) / step.x);
                int row = Mathf.RoundToInt(Mathf.Abs(center.y - first.y) / step.y);
                int fromCenter = Mathf.RoundToInt(vertical ? Mathf.Abs(center.y) / step.y : Mathf.Abs(center.x) / step.x);
                int delay = ScrollPoseMath.IntroStep(_settings.introOrder, k, count, vertical ? row : column, vertical ? column : row, fromCenter, _settings.introMaxSteps, ref _seed);
                item.appear.time = -delay * Mathf.Max(0f, _settings.introStagger);
                item.waitingIntro = false;
                k++;
            }

            // item không còn trong danh sách đang hiện thì không được kẹt ở dáng ban đầu
            for (int i = 0; i < _live.Count; i++)
            {
                if (_live[i].waitingIntro) _live[i].StopAppear();
            }
        }

        // lấy item đang hiện thứ i nếu nó đang chờ hiệu ứng mở
        bool TryGetWaiting(int i, out ScrollEffectItem item) => TryGetShown(i, out item) && item.waitingIntro;

        // ---- xóa ----

        // chạy hiệu ứng xóa; trả false thì lõi tự xóa ngay và onDone không bao giờ được gọi
        public bool PlayRemove(int index, int count, Action onDone)
        {
            if (!_settings.enabled || _finishing || count <= 0 || !HasMotion(_settings.remove) || !AnyVisible(index, count)) return false;

            ScrollRemoveGroup group = new ScrollRemoveGroup { onDone = onDone };
            for (int i = 0; i < _live.Count; i++)
            {
                ScrollEffectItem item = _live[i];
                if (!item.root || item.group != null || item.index < index || item.index >= index + count) continue;
                if (item == _pressed) ReleasePress();
                item.appear.Rush(RushTime);
                JoinGroup(item, group, ScrollTrack.Begin(_settings.remove, 0f));
            }

            // thời lượng 0 vẫn báo xong ở Tick kế tiếp, chỉ sau khi cả nhóm đã vào đủ
            for (int i = 0; i < _live.Count; i++)
            {
                ScrollEffectItem item = _live[i];
                if (item.group != group) continue;
                if (item.remove.IsOver) CompleteRemove(item);
                Apply(item);
            }
            return true;
        }

        // có item nào trong đoạn đang nằm trong khung nhìn và chưa bị xóa
        bool AnyVisible(int index, int count)
        {
            bool vertical = _view.IsVertical;
            Vector2 view = _view.Viewport.rect.size;
            float half = (vertical ? view.y : view.x) * 0.5f;
            for (int i = 0; i < _live.Count; i++)
            {
                ScrollEffectItem item = _live[i];
                if (!item.root || item.group != null || item.index < index || item.index >= index + count) continue;
                Measure(item, out Vector2 center, out Vector2 size);
                if (IsInside(vertical ? center.y : center.x, vertical ? size.y : size.x, half)) return true;
            }
            return false;
        }

        // chạy tới kênh xóa; đã báo xong mà lõi không thu hồi thì cho item hiện lại
        void AdvanceRemove(ScrollEffectItem item, float dt)
        {
            if (item.group == null) return;
            if (item.remove.running)
            {
                item.remove.Advance(dt);
                if (item.remove.IsOver) CompleteRemove(item);
                return;
            }
            if (item.group.fired && ++item.ticksAfterFired >= TicksBeforeRestore) ClearRemove(item);
        }

        // item chạy xong hiệu ứng xóa: giữ dáng cuối tới khi lõi thu hồi và báo cho nhóm
        void CompleteRemove(ScrollEffectItem item)
        {
            item.remove.time = Mathf.Max(item.remove.time, item.remove.duration);
            item.remove.running = false;
            ReleaseGroup(item.group);
        }

        // gắn item vào nhóm xóa
        static void JoinGroup(ScrollEffectItem item, ScrollRemoveGroup group, in ScrollTrack track)
        {
            item.group = group;
            item.remove = track;
            item.ticksAfterFired = 0;
            if (track.running) group.waiting++;
        }

        // rút item khỏi nhóm xóa, nhóm không còn chờ ai thì tới lượt báo xong
        void LeaveGroup(ScrollEffectItem item)
        {
            if (item.group == null) return;
            if (item.remove.running) ReleaseGroup(item.group);
            ClearRemove(item);
        }

        // bỏ kênh xóa khỏi item
        static void ClearRemove(ScrollEffectItem item)
        {
            item.group = null;
            item.remove = default;
            item.ticksAfterFired = 0;
        }

        // nhóm bớt một chỗ chờ; hết chỗ thì xếp hàng, không gọi onDone tại đây vì lõi có thể đang xếp item
        void ReleaseGroup(ScrollRemoveGroup group)
        {
            group.waiting--;
            if (group.waiting > 0 || group.queued) return;
            group.queued = true;
            _ready.Add(group);
        }

        // gọi onDone của các nhóm đã xong; lấy ra trước khi gọi nên gọi lồng nhau vẫn đúng một lần
        void FireReady()
        {
            while (_ready.Count > 0)
            {
                ScrollRemoveGroup group = _ready[0];
                _ready.RemoveAt(0);
                Action onDone = group.onDone;
                group.onDone = null;
                group.fired = true;
                onDone?.Invoke();
            }
        }

        // ---- nhấn ----

        // ngón tay chạm vào danh sách: cho hiệu ứng hiện ra xong nhanh, rồi thu nhỏ item bị nhấn
        public void OnPressStart(PointerEventData eventData)
        {
            if (_introPending) ResolveIntro();
            for (int i = 0; i < _live.Count; i++) _live[i].appear.Rush(RushTime);

            ReleasePress();
            if (!_settings.enabled || !_settings.pressFeedback || eventData == null || eventData.button != PointerEventData.InputButton.Left) return;
            GameObject target = eventData.pointerPressRaycast.gameObject;
            if (!target) return;

            Transform hit = target.transform;
            for (int i = 0; i < _live.Count; i++)
            {
                ScrollEffectItem item = _live[i];
                if (item.group != null || !item.root || !hit.IsChildOf(item.root)) continue;
                _pressed = item;
                _pressData = eventData;
                item.SetPress(Mathf.Min(1f, _settings.pressScale));
                return;
            }
        }

        // nhấc tay hoặc bắt đầu kéo thì EventSystem tắt eligibleForClick, đúng với cả Input cũ và Input System
        void CheckRelease()
        {
            if (_pressed == null) return;
            if (!_pressData.eligibleForClick || !EventSystem.current) ReleasePress();
        }

        // thả item đang nhấn về cỡ cũ
        void ReleasePress()
        {
            if (_pressed != null) _pressed.SetPress(1f);
            _pressed = null;
            _pressData = null;
        }

        // ---- dùng chung ----

        // có gì để chạy hay không
        static bool HasMotion(ItemMotion motion) => motion != null && motion.effect != ItemEffect.None;

        // lấy trạng thái của root, chưa có thì tạo và nhớ luôn
        ScrollEffectItem GetItem(RectTransform root)
        {
            if (_items.TryGetValue(root, out ScrollEffectItem item)) return item;
            if (_items.Count >= _sweepAt) SweepDead();
            item = new ScrollEffectItem(root);
            _items.Add(root, item);
            return item;
        }

        // quên các root đã bị Destroy
        void SweepDead()
        {
            foreach (KeyValuePair<RectTransform, ScrollEffectItem> pair in _items)
            {
                if (!pair.Key && pair.Value.liveSlot < 0) _dead.Add(pair.Key);
            }
            for (int i = 0; i < _dead.Count; i++) _items.Remove(_dead[i]);
            _dead.Clear();
            _sweepAt = Mathf.Max(64, _items.Count * 2);
        }

        // gỡ khỏi danh sách đang hiện bằng cách đổi chỗ với phần tử cuối
        void RemoveLive(ScrollEffectItem item)
        {
            int last = _live.Count - 1;
            ScrollEffectItem moved = _live[last];
            _live[item.liveSlot] = moved;
            moved.liveSlot = item.liveSlot;
            _live.RemoveAt(last);
            item.liveSlot = -1;
            if (item != _pressed) return;
            _pressed = null;
            _pressData = null;
        }

        // lấy trạng thái của item đang hiện thứ i
        bool TryGetShown(int i, out ScrollEffectItem item)
        {
            _view.GetShown(i, out RectTransform root, out int index);
            item = null;
            if (!root || !_items.TryGetValue(root, out item) || item.liveSlot < 0) return false;
            item.index = index;
            return true;
        }

        // tâm item so với tâm khung nhìn và kích thước, chưa tính hiệu ứng
        void Measure(ScrollEffectItem item, out Vector2 center, out Vector2 size)
        {
            Rect rect = item.root.rect;
            RectTransform viewport = _view.Viewport;
            Vector2 local = viewport.InverseTransformPoint(item.root.TransformPoint(rect.center));
            center = local - viewport.rect.center;
            size = rect.size;
        }

        // item có chạm vào khung nhìn không, khung chưa có kích thước thì coi như có
        static bool IsInside(float main, float size, float half) => half <= 0f || Mathf.Abs(main) < half + size * 0.5f;

        // ghi dáng của mọi item đang hiện
        void ApplyAll()
        {
            for (int i = 0; i < _live.Count; i++) Apply(_live[i]);
        }

        // tính dáng theo vị trí rồi gộp với các kênh còn lại
        void Apply(ScrollEffectItem item)
        {
            if (!item.root) return;
            bool vertical = _view.IsVertical;
            ScrollPose position = ScrollPose.Identity;
            if (_settings.enabled && _settings.position != PositionEffect.None)
            {
                Measure(item, out Vector2 center, out Vector2 size);
                // đang khép chỗ thì tính theo chỗ mắt nhìn thấy để không bị giật
                center += item.MoveOffset;
                position = ScrollPoseMath.Position(_settings.position, _settings.positionScale, _settings.positionAlpha, _settings.positionOffset, center, size, _view.Viewport.rect.size, vertical);
            }
            item.Apply(position, vertical);
        }
    }
}
