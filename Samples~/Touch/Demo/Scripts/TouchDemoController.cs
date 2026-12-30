using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Vtcong.TouchInput.Demo
{
    // điểm vào của scene demo: nơi duy nhất có Start, chuyển giữa các ví dụ bằng hàng tab
    public class TouchDemoController : MonoBehaviour
    {
        private const int CameraTab = 2;

        [SerializeField] private GameObject[] _pages;
        [SerializeField] private Image[] _tabs;
        [SerializeField, TextArea] private string[] _notes;
        [SerializeField] private Text _txtNote;
        [SerializeField] private RectTransform _safeArea;
        [SerializeField] private Camera _camera;
        [SerializeField] private TouchCamera _touchCamera;
        [SerializeField] private TouchDemoLog _log;
        [SerializeField] private TouchDemoMarkers _markers;
        [SerializeField] private Color _tabColor;
        [SerializeField] private Color _tabSelectedColor;

        private Vector3 _cameraPosition;
        private float _cameraSize;

        // khởi tạo các phần rồi mở ví dụ đầu
        private void Start()
        {
            CreateEventSystem();
            FitSafeArea();
            _cameraPosition = _camera.transform.position;
            _cameraSize = _camera.orthographicSize;
            _log.StartClass();
            _markers.StartClass();
            OnClickTab(0);
        }

        // đổi ví dụ, gán vào onClick của từng tab
        public void OnClickTab(int index)
        {
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].SetActive(i == index);
                _tabs[i].color = i == index ? _tabSelectedColor : _tabColor;
            }
            _txtNote.text = _notes[index];
            _touchCamera.enabled = index == CameraTab;
            _camera.transform.position = _cameraPosition;
            _camera.orthographicSize = _cameraSize;
        }

        // Input Manager cũ và Input System cần hai module khác nhau nên tạo lúc chạy
        private static void CreateEventSystem()
        {
            if (EventSystem.current) return;
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && VTC_TOUCH_HAS_INPUT_SYSTEM
            eventSystem.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
#else
            eventSystem.AddComponent<StandaloneInputModule>();
#endif
        }

        // chừa tai thỏ và thanh điều hướng
        private void FitSafeArea()
        {
            Rect safe = Screen.safeArea;
            _safeArea.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            _safeArea.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        }
    }
}
