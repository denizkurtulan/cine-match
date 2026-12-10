using Match3.Motion;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// The settings card: sound, music, voice, haptics and reduced motion, each kept on the device. Every row is one
    /// button (the whole row answers) with its icon, its name and a switch on the right that shows the state. The same
    /// card opens over the home screen and, from the top bar's gear, over a level: there it also offers "Leave level".
    /// </summary>
    public sealed class SettingsView : MonoBehaviour
    {
        public SpringPanel panel;
        public Button soundToggle;
        public Button hapticsToggle;
        public Button musicToggle;
        public Button voiceToggle;
        public Button motionToggle;
        public Button done;
        public Button close;
        /// <summary>Only on the in-level card: quits the take (which asks first, since it costs a life).</summary>
        public Button leave;

        private AppFlow flow;
        private System.Action closed;

        public bool IsOpen => panel != null && panel.IsOpen;

        public void Open(AppFlow appFlow, System.Action onClosed = null)
        {
            flow = appFlow;
            closed = onClosed;
            Wire(soundToggle, () => flow.SetSound(!Sfx.SoundOn));
            Wire(hapticsToggle, () => flow.SetHaptics(!Sfx.HapticsOn));
            if (musicToggle != null) Wire(musicToggle, () => flow.SetMusic(!Music.On));
            if (voiceToggle != null) Wire(voiceToggle, () => flow.SetVoice(!Voice.On));
            Wire(motionToggle, () => flow.SetReducedMotion(!MotionSettings.ReducedMotion));
            done.onClick.RemoveAllListeners();
            done.onClick.AddListener(Close);
            if (close != null)
            {
                close.onClick.RemoveAllListeners();
                close.onClick.AddListener(Close);
            }
            if (leave != null)
            {
                leave.onClick.RemoveAllListeners();
                leave.onClick.AddListener(() =>
                {
                    Close(); // gives the board back first, so "Keep playing" on the leave card returns to a live board

                    flow.AskLeave();
                });
            }
            Refresh(false);
            panel.Open();
            Sfx.Play(SoundId.PanelOpen);
        }

        public void Close()
        {
            if (panel != null) panel.Close();
            var then = closed;
            closed = null;
            then?.Invoke();
        }

        private void Wire(Button b, System.Action change)
        {
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() =>
            {
                change();
                Refresh(true);
            });
        }

        /// <summary>The state each row's switch shows.</summary>
        public bool Shows(Button row) => row != null && row.GetComponentInChildren<SpringToggle>() is SpringToggle t && t.On;

        private void Refresh(bool animate)
        {
            Show(soundToggle, Sfx.SoundOn, animate);
            Show(hapticsToggle, Sfx.HapticsOn, animate);
            Show(musicToggle, Music.On, animate);
            Show(voiceToggle, Voice.On, animate);
            Show(motionToggle, MotionSettings.ReducedMotion, animate);
        }

        private static void Show(Button row, bool on, bool animate)
        {
            if (row == null) return;
            var toggle = row.GetComponentInChildren<SpringToggle>();
            if (toggle != null) toggle.Set(on, animate);
        }
    }
}
