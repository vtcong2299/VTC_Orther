using UnityEngine;
using UnityEngine.Events;

namespace Vtcong.TouchInput
{
    // vật chọn được bằng ngón tay, cần Collider hoặc Collider2D ở vật này hay vật con
    [DisallowMultipleComponent]
    [AddComponentMenu("VTC/Touch/Touch Selectable")]
    public class TouchSelectable : MonoBehaviour
    {
        [SerializeField] private UnityEvent _onSelected = new UnityEvent();
        [SerializeField] private UnityEvent _onDeselected = new UnityEvent();

        public bool IsSelected { get; private set; }
        public UnityEvent OnSelected => _onSelected;
        public UnityEvent OnDeselected => _onDeselected;

        // TouchSelector chọn vật này
        internal void Select()
        {
            if (IsSelected) return;
            IsSelected = true;
            _onSelected.Invoke();
        }

        // TouchSelector bỏ chọn vật này
        internal void Deselect()
        {
            if (!IsSelected) return;
            IsSelected = false;
            _onDeselected.Invoke();
        }

        // vật tắt đi thì không còn được chọn
        private void OnDisable() => Deselect();
    }
}
