using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // item đơn giản để nhìn rõ hiệu ứng
    public class AnimItem : MonoBehaviour
    {
        [SerializeField] private Image _background;
        [SerializeField] private Text _txtId;

        // hiện số và màu
        public void SetInfo(int id)
        {
            _background.color = DemoData.GetColor(id);
            _txtId.text = id.ToString();
        }
    }
}
