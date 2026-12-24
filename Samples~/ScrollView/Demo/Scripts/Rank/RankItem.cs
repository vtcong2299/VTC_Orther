using UnityEngine;
using UnityEngine.UI;

namespace Vtcong.Scroll.Demo
{
    // một người chơi trên bảng xếp hạng
    public class RankData
    {
        public int Rank;
        public string Name;
        public int Score;
        public bool IsMe;
    }

    // một dòng xếp hạng
    public class RankItem : MonoBehaviour
    {
        [SerializeField] private Image _background;
        [SerializeField] private Image _medal;
        [SerializeField] private Text _txtRank;
        [SerializeField] private Text _txtName;
        [SerializeField] private Text _txtScore;
        [SerializeField] private Color _normalColor;
        [SerializeField] private Color _meColor;
        [SerializeField] private Color _normalMedalColor;
        [SerializeField] private Color[] _topMedalColors;

        // hiển thị hạng, dòng của mình có màu riêng
        public void SetInfo(RankData data)
        {
            _background.color = data.IsMe ? _meColor : _normalColor;
            _medal.color = data.Rank <= _topMedalColors.Length ? _topMedalColors[data.Rank - 1] : _normalMedalColor;
            _txtRank.text = data.Rank.ToString();
            _txtName.text = data.Name;
            _txtScore.text = $"{data.Score} điểm";
        }
    }
}
