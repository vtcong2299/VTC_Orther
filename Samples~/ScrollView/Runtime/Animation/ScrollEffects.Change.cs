using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Scroll
{
    // khép chỗ khi chèn hoặc xóa: nhớ chỗ cũ, để lõi xếp lại, rồi trượt từ chỗ cũ về chỗ mới
    internal sealed partial class ScrollEffects
    {
        // một item trước khi thay đổi; giữ cả hiệu ứng đang chạy vì root có thể bị thu hồi rồi dựng lại
        struct Snapshot
        {
            public int index;
            public Vector2 position;
            public ScrollTrack appear;
            public bool waitingIntro;
            public ScrollTrack remove;
            public ScrollRemoveGroup group;
            public bool used;
        }

        readonly List<Snapshot> _snapshots = new List<Snapshot>();
        // các đoạn sửa của lượt này, rỗng khi chỉ có một đoạn liền nhau
        readonly List<ScrollEdit> _changeEdits = new List<ScrollEdit>();
        bool _changing;
        int _changeIndex;
        int _removedCount;
        int _insertedCount;

        // nhớ vị trí đang thấy của các item, đo theo khung nhìn vì content có thể bị dịch
        public void OnBeforeChange(int index, int removedCount, int insertedCount)
        {
            DropSnapshots();
            _changeEdits.Clear();
            _changing = true;
            _changeIndex = index;
            _removedCount = Mathf.Max(0, removedCount);
            _insertedCount = Mathf.Max(0, insertedCount);
            if (!_settings.enabled || _finishing) return;

            int shown = _view.ShownCount;
            for (int i = 0; i < shown; i++)
            {
                if (!TryGetShown(i, out ScrollEffectItem item)) continue;
                Snapshot snapshot = new Snapshot
                {
                    index = item.index,
                    position = RootPosition(item) + item.MoveOffset,
                    appear = item.appear,
                    waitingIntro = item.waitingIntro
                };
                if (item.group != null && !item.group.fired)
                {
                    snapshot.group = item.group;
                    snapshot.remove = item.remove;
                    // giữ chỗ trong nhóm để việc thu hồi root không làm nhóm báo xong sớm
                    if (item.remove.running) item.group.waiting++;
                }
                _snapshots.Add(snapshot);
            }
        }

        // nhiều đoạn sửa rời nhau: nhớ từng đoạn để đổi chỉ số cũ mới cho đúng
        public void OnBeforeChange(List<ScrollEdit> edits)
        {
            int first = int.MaxValue;
            int removed = 0;
            int inserted = 0;
            for (int i = 0; i < edits.Count; i++)
            {
                first = Mathf.Min(first, edits[i].Index);
                removed += Mathf.Max(0, -edits[i].Count);
                inserted += Mathf.Max(0, edits[i].Count);
            }
            OnBeforeChange(first, removed, inserted);
            if (edits.Count > 1) _changeEdits.AddRange(edits);
        }

        // đã xếp lại: item cũ trượt về chỗ mới, item mới chạy hiệu ứng chèn
        public void OnAfterChange()
        {
            if (!_changing) return;
            _changing = false;

            if (_settings.enabled && !_finishing)
            {
                int inserted = 0;
                int shown = _view.ShownCount;
                for (int i = 0; i < shown; i++)
                {
                    if (!TryGetShown(i, out ScrollEffectItem item)) continue;
                    if (IsInserted(item.index))
                    {
                        BeginInsert(item, inserted);
                        inserted++;
                    }
                    else Continue(item);
                }
                for (int i = 0; i < shown; i++)
                {
                    if (TryGetShown(i, out ScrollEffectItem item)) FollowNeighbour(item, i, shown);
                }
            }

            DropSnapshots();
            ApplyAll();
        }

        // chỉ số mới này có thuộc đoạn vừa chèn không
        bool IsInserted(int index) => _changeEdits.Count > 0 ? ScrollEdit.IsInserted(_changeEdits, index) : index >= _changeIndex && index < _changeIndex + _insertedCount;

        // chỉ số trước khi thay đổi của một item không phải item mới chèn
        int OldIndex(int index) => _changeEdits.Count > 0 ? ScrollEdit.MapBack(_changeEdits, index) : index < _changeIndex ? index : index - _insertedCount + _removedCount;

        // item mới chèn, nhiều item thì lần lượt; item đang chờ hiệu ứng mở thì giữ nguyên
        void BeginInsert(ScrollEffectItem item, int order)
        {
            item.StopMove();
            if (item.waitingIntro) return;
            item.StopAppear();
            if (!HasMotion(_settings.insert)) return;
            int step = Mathf.Min(order, Mathf.Max(1, _settings.introMaxSteps));
            item.appear = ScrollTrack.Begin(_settings.insert, step * Mathf.Max(0f, _settings.introStagger));
        }

        // nối tiếp hiệu ứng đang dở của item cũ và trượt nó về chỗ mới
        void Continue(ScrollEffectItem item)
        {
            Vector2 now = RootPosition(item);
            int found = FindSnapshot(OldIndex(item.index), now);
            if (found < 0) return;

            Snapshot snapshot = _snapshots[found];
            snapshot.used = true;
            _snapshots[found] = snapshot;

            if (!item.waitingIntro)
            {
                item.appear = snapshot.appear;
                item.waitingIntro = snapshot.waitingIntro;
            }
            if (item.group == null && snapshot.group != null) JoinGroup(item, snapshot.group, snapshot.remove);
            Slide(item, snapshot.position - now);
        }

        // tìm item cũ theo chỉ số; danh sách vòng lặp có thể trùng chỉ số nên lấy cái gần nhất
        int FindSnapshot(int oldIndex, Vector2 now)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < _snapshots.Count; i++)
            {
                if (_snapshots[i].used || _snapshots[i].index != oldIndex) continue;
                float distance = (_snapshots[i].position - now).sqrMagnitude;
                if (distance >= bestDistance) continue;
                best = i;
                bestDistance = distance;
            }
            return best;
        }

        // item này có đang hiện trước khi thay đổi không
        bool WasShown(int index)
        {
            int oldIndex = OldIndex(index);
            for (int i = 0; i < _snapshots.Count; i++)
            {
                if (_snapshots[i].index == oldIndex) return true;
            }
            return false;
        }

        // item vừa lộ ra do khép chỗ: List thì trượt cùng item bên cạnh, Grid thì hiện dần
        void FollowNeighbour(ScrollEffectItem item, int i, int shown)
        {
            if (_snapshots.Count == 0 || _settings.moveDuration <= 0f || item.appear.running || item.group != null) return;
            if (IsInserted(item.index) || WasShown(item.index)) return;

            // chỉ hỏi item cũ gần nhất nằm cùng phía với chỗ thay đổi
            bool after = item.index >= _changeIndex;
            bool found = false;
            Vector2 offset = Vector2.zero;
            for (int n = i - 1; n >= 0 && !found; n--) found = TryGetSlide(n, after, out offset);
            for (int n = i + 1; n < shown && !found; n++) found = TryGetSlide(n, after, out offset);

            if (found && offset == Vector2.zero) return;
            float cross = _view.IsVertical ? offset.x : offset.y;
            if (found && Mathf.Abs(cross) < 1f) Slide(item, offset);
            else item.appear = ScrollTrack.Begin(new ItemMotion(ItemEffect.Fade, _settings.moveDuration, ScrollEase.OutCubic, 0f), 0f);
        }

        // độ trượt của item thứ n nếu nó là item cũ nằm cùng phía với chỗ thay đổi
        bool TryGetSlide(int n, bool after, out Vector2 offset)
        {
            offset = Vector2.zero;
            if (!TryGetShown(n, out ScrollEffectItem item)) return false;
            if (IsInserted(item.index) || item.index >= _changeIndex != after || !WasShown(item.index)) return false;
            offset = item.MoveOffset;
            return true;
        }

        // trượt về chỗ mới, bỏ qua khi quá gần hoặc xa hơn cả khung nhìn
        void Slide(ScrollEffectItem item, Vector2 offset)
        {
            item.StopMove();
            if (_settings.moveDuration <= 0f || offset.sqrMagnitude < 0.25f) return;
            Vector2 view = _view.Viewport.rect.size;
            if (view.x > 0f && view.y > 0f && (Mathf.Abs(offset.x) > view.x * 1.5f || Mathf.Abs(offset.y) > view.y * 1.5f)) return;
            item.BeginMove(offset, _settings.moveDuration, _settings.moveEase);
        }

        // vị trí root trong khung nhìn
        Vector2 RootPosition(ScrollEffectItem item) => _view.Viewport.InverseTransformPoint(item.root.position);

        // bỏ ảnh chụp và trả lại các chỗ đang giữ trong nhóm xóa
        void DropSnapshots()
        {
            _changing = false;
            for (int i = 0; i < _snapshots.Count; i++)
            {
                if (_snapshots[i].group != null && _snapshots[i].remove.running) ReleaseGroup(_snapshots[i].group);
            }
            _snapshots.Clear();
        }
    }
}
