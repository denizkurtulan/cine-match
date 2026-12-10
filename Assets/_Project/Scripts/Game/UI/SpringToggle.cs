using Match3.Motion;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// An on/off switch: a knob on the "snappy" spring (FeelPresets.Toggle) inside a rounded track. The knob's place is the
    /// state, 0 off (left) to 1 on (right); the track's tone follows the knob, not a clock. The track's ends are walls: the
    /// knob is clamped to them, so the spring's small overshoot lands as a firm stop. Under reduced motion it jumps.
    /// </summary>
    public sealed class SpringToggle : MonoBehaviour
    {
        public Image track;
        public RectTransform knob;

        /// <summary>The track's tone when off and when on: a tone step on the cream card, and the ink.</summary>
        public static readonly Color OffTone = new Color(0.82f, 0.82f, 0.80f);

        private Body place;
        private Body Place => place ?? (place = new Body(FeelPresets.Toggle, 0f)); // never depends on Awake having run

        public bool On { get; private set; }
        /// <summary>Where the knob is: 0 at the off end, 1 at the on end (walls included).</summary>
        public float Knob => Mathf.Clamp01(Place.Value);

        /// <summary>Sets the state; with <paramref name="animate"/> the knob travels there, otherwise it is put there.</summary>
        public void Set(bool on, bool animate)
        {
            On = on;
            if (animate) Place.To(on ? 1f : 0f);
            else Place.Snap(on ? 1f : 0f);
            Apply();
        }

        private void Update()
        {
            Place.Step(Time.deltaTime);
            Apply();
        }

        private void Apply()
        {
            var x = Knob;
            if (knob != null)
            {
                knob.anchorMin = new Vector2(x, 0.5f);
                knob.anchorMax = new Vector2(x, 0.5f);
                knob.pivot = new Vector2(x, 0.5f); // the knob's edge meets the track's end at 0 and at 1
            }
            if (track != null) track.color = Color.Lerp(OffTone, PlaceholderArt.Ink, x);
        }
    }
}
