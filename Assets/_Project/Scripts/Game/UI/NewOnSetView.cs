using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// The "New on set" card: what is new (an icon, a title, one line), "Got it" closes it and play begins. Opens on the
    /// "solid" panel spring like the other cards; the icon gives one playful hop. The director introduces it with his
    /// voice from his monitor; there is no full-body figure during a level.
    /// </summary>
    public sealed class NewOnSetView : MonoBehaviour
    {
        public SpringPanel panel;
        public Text title;
        public Text body;
        public Image icon;
        public Button gotIt;

        public bool IsOpen => panel != null && panel.IsOpen;
        public SetFeature Showing { get; private set; }

        public void Open(SetFeature feature, System.Action closed)
        {
            Showing = feature;
            title.text = feature.Title;
            body.text = feature.Body;
            icon.sprite = NewOnSet.Icon(feature);
            icon.preserveAspect = true;
            if (icon.TryGetComponent<SpringPulse>(out var hop)) hop.Pulse();
            gotIt.onClick.RemoveAllListeners();
            gotIt.onClick.AddListener(() =>
            {
                Tutorial.MarkSeen(feature.Key);
                Close();
                closed?.Invoke();
            });
            panel.Open();
            Sfx.Play(SoundId.NewOnSet);
            DirectorCut.Main.Raise(DirectorEvent.NewOnSet);
        }

        public void Close()
        {
            Showing = null;
            if (panel != null) panel.Close();
        }
    }
}
