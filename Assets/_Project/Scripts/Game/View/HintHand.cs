using Match3.Motion;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// The tutorial hand on the board: it rests on a piece, then drags it toward its swap partner on the calm "hint"
    /// spring, lets go, and starts again from the piece, so the gesture repeats until the player moves. Fades in and
    /// out on the panel spring. Under reduced motion it simply points at the piece without moving.
    /// </summary>
    public sealed class HintHand : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Body x, y, alpha;
        private Vector2 from, to;
        private bool showing;
        private float size; // drawn width in world units, whatever the art's resolution

        public bool Showing => showing;

        /// <summary>The spring the hand drags on.</summary>
        public static SpringParams Motion => FeelPresets.Hint;

        public static HintHand Create(Transform parent, float cellSize)
        {
            var go = new GameObject("hint hand");
            go.transform.SetParent(parent, false);
            var h = go.AddComponent<HintHand>();
            h.sr = go.AddComponent<SpriteRenderer>();
            h.sr.sprite = PlaceholderArt.Hand();
            h.sr.sortingOrder = 50;
            h.size = cellSize * 1.1f;
            go.transform.localScale = Vector3.one * (h.size / Mathf.Max(h.sr.sprite.bounds.size.x, 1e-4f));
            h.x = new Body(Motion, 0f);
            h.y = new Body(Motion, 0f);
            h.alpha = new Body(FeelPresets.Panel, 0f);
            h.sr.color = new Color(1f, 1f, 1f, 0f);
            return h;
        }

        /// <summary>Points at <paramref name="a"/> and shows the drag toward <paramref name="b"/> (world positions).</summary>
        public void Show(Vector2 a, Vector2 b)
        {
            from = a;
            to = b;
            showing = true;
            x.Snap(a.x);
            y.Snap(a.y);
            alpha.To(1f);
            Drag();
        }

        public void Hide()
        {
            showing = false;
            alpha.To(0f);
        }

        private void Drag()
        {
            if (MotionSettings.ReducedMotion) return;
            x.To(to.x);
            y.To(to.y);
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            x.Step(dt);
            y.Step(dt);
            alpha.Step(dt);
            if (showing && x.Settled && y.Settled && !MotionSettings.ReducedMotion)
            {
                // Lift off at the partner and press down on the piece again: the gesture repeats.
                x.Snap(from.x);
                y.Snap(from.y);
                Drag();
            }
            // The fingertip (top left of the sprite) touches the point; the hand trails below right.
            transform.localPosition = new Vector3(x.Value + size * 0.28f, y.Value - size * 0.32f, 0f);
            sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha.Value));
            sr.enabled = alpha.Value > 0.01f;
        }
    }
}
