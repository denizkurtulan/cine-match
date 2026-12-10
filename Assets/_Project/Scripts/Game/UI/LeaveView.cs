using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// "Leave this take?" before quitting a level from the top bar: leaving costs a life, like giving up after a loss.
    /// Keep playing is the red action; the board takes no input while the card is up. Opens on the "solid" panel spring.
    /// </summary>
    public sealed class LeaveView : MonoBehaviour
    {
        public SpringPanel panel;
        public Button stay;
        public Button leave;

        public bool IsOpen => panel != null && panel.IsOpen;

        public void Open(AppFlow flow)
        {
            var input = flow.controller.input;
            var wasEnabled = input.Enabled;
            input.Enabled = false;
            stay.onClick.RemoveAllListeners();
            stay.onClick.AddListener(() =>
            {
                panel.Close();
                input.Enabled = wasEnabled;
            });
            leave.onClick.RemoveAllListeners();
            leave.onClick.AddListener(() =>
            {
                panel.Close();
                flow.GiveUp();
            });
            panel.Open();
            Sfx.Play(SoundId.PanelOpen);
        }

        public void Close()
        {
            if (panel != null && panel.IsOpen) panel.Close();
        }
    }
}
