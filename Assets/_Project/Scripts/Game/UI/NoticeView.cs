using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>A band across the board ("No moves left — shuffling") that opens and closes on the panel spring.</summary>
    public sealed class NoticeView : MonoBehaviour
    {
        public SpringPanel panel;
        public Text label;

        public bool IsOpen => panel != null && panel.IsOpen;
        public bool Settled => panel == null || panel.Settled;

        public void Show(string text)
        {
            label.text = text;
            panel.Open();
        }

        public void Hide()
        {
            if (panel != null && panel.IsOpen) panel.Close();
        }
    }
}
