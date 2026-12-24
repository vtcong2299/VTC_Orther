using System.Collections.Generic;
using UnityEngine;

namespace Vtcong.Scroll.Demo
{
    // điểm vào của Scn_SwordDemo, nơi duy nhất có Start; giữ danh sách kiếm và truyền cho panel
    public class SwordDemoController : MonoBehaviour
    {
        [SerializeField] private RawSwordData _config;
        [SerializeField] private PanelSword _panelSword;
        [SerializeField] private RectTransform _safeArea;

        private List<OwnedSword> _ownedSwords;

        // khởi tạo input, vùng an toàn, panel rồi truyền dữ liệu
        void Start()
        {
            DemoInput.CreateEventSystem();
            FitSafeArea();
            _ownedSwords = CreateOwned();
            _panelSword.StartClass();
            _panelSword.SetInfo(_ownedSwords);
        }

        // nhận một thanh kiếm ngẫu nhiên, gán vào onClick của BtnAdd
        public void OnClickAdd()
        {
            RawSword sword = _config.rawSwords[Random.Range(0, _config.rawSwords.Count)];
            OwnedSword owned = _ownedSwords.Find(data => data.Sword == sword);
            if (owned != null) ++owned.Count;
            else _ownedSwords.Insert(0, new OwnedSword { Sword = sword, Count = 1 });

            // danh sách gốc đổi thì đưa lại cho panel
            _panelSword.SetInfo(_ownedSwords);
        }

        // giả lập dữ liệu save: cứ 3 loại trong config thì có 2 loại
        private List<OwnedSword> CreateOwned()
        {
            var owned = new List<OwnedSword>();
            for (int i = 0; i < _config.rawSwords.Count; ++i)
            {
                if (i % 3 == 2) continue;
                owned.Add(new OwnedSword { Sword = _config.rawSwords[i], Count = 1 + i % 3 });
            }
            return owned;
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
