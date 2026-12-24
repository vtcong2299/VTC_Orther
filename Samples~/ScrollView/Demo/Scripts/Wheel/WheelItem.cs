using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // một số trên con lăn
    public class WheelItem : MonoBehaviour
    {
        [SerializeField] private Text _txtValue;

        // hiện số có hai chữ số
        public void SetInfo(int value) => _txtValue.text = value.ToString("00");
    }
}
