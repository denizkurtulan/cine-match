using Match3.Motion;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// A short-lived flash: a beam along a row/column, a burst disc, or the popcorn machine's heat over an area.
    /// Grows on a spring ("snappy", or "playful" for the swelling heat), then shrinks away. A shaft is a beam whose head
    /// runs out from where it starts ("quick", no overshoot) and thins away once it has reached its end.
    /// </summary>
    public sealed class EffectView : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Body grow;
        private Vector2 fullSize;
        private Vector2 unit = Vector2.one; // the sprite's own size, so any texture fills fullSize
        private bool shrinking;
        private bool horizontal = true;
        private bool uniform;
        private float peakAlpha = 0.85f;
        private Body reach;          // a shaft's head, world units from its start
        private Vector2 start, dir;
        private float thickness;
        private bool spread; // a ring keeps its size while it fades

        public bool Settled { get; private set; }
        public string Shape { get; private set; } = "";
        /// <summary>Has grown to full and begun to fade.</summary>
        public bool Peaked => shrinking;
        /// <summary>How far a shaft's head has run from its start, world units.</summary>
        public float Front => reach != null ? reach.Value : 0f;
        /// <summary>A burst's current radius, world units.</summary>
        public float Radius => (spread && shrinking ? 1f : Mathf.Max(grow.Value, 0f)) * fullSize.x * 0.5f;

        /// <summary>
        /// A beam from <paramref name="from"/> to <paramref name="to"/> whose head runs out along it; the art (bright at the
        /// lamp, fading away from it) stretches with the head. Once the head is there it thins away.
        /// </summary>
        public static EffectView Shaft(Transform parent, Vector2 from, Vector2 to, float thickness, Color color, Sprite sprite = null)
        {
            var e = Create(parent, sprite != null ? sprite : PlaceholderArt.Square(), color, from);
            e.Shape = "beam"; // a beam, one that runs out from its start
            e.start = from;
            var d = to - from;
            e.dir = d.sqrMagnitude > 1e-8f ? d.normalized : Vector2.right;
            e.thickness = thickness;
            e.fullSize = new Vector2(d.magnitude, thickness);
            e.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(e.dir.y, e.dir.x) * Mathf.Rad2Deg);
            e.reach = new Body(FeelPresets.Beam, 0f);
            e.reach.To(d.magnitude);
            e.Apply();
            return e;
        }

        public static EffectView Beam(Transform parent, Vector2 from, Vector2 to, float thickness, Color color, Sprite sprite = null)
        {
            var e = Create(parent, sprite != null ? sprite : PlaceholderArt.Square(), color, (from + to) * 0.5f);
            e.Shape = "beam";
            var horizontal = Mathf.Abs(to.x - from.x) >= Mathf.Abs(to.y - from.y);
            var length = (to - from).magnitude + thickness;
            if (sprite != null)
            {
                // Beam art lies down (it fades across its height): turn it to point from → to instead of stretching it.
                var dir = to - from;
                e.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                horizontal = true;
                e.fullSize = new Vector2(length, thickness);
            }
            else e.fullSize = horizontal ? new Vector2(length, thickness) : new Vector2(thickness, length);
            e.horizontal = horizontal;
            return e;
        }

        /// <summary>A disc that grows to <paramref name="diameter"/> ("snappy", or <paramref name="growth"/>: "playful" for a billowing fireball).</summary>
        public static EffectView Burst(Transform parent, Vector2 at, float diameter, Color color, Sprite sprite = null, SpringParams? growth = null)
        {
            var e = Create(parent, sprite != null ? sprite : PlaceholderArt.Disc(), color, at);
            e.Shape = "burst";
            e.uniform = true; // a disc grows from its centre (it used to open from a line)
            e.fullSize = new Vector2(diameter, diameter);
            if (growth.HasValue) e.grow.Params = growth.Value;
            e.Apply();
            return e;
        }

        /// <summary>Draws over the particles (smoke, sparks): a flame in front of the smoke it makes.</summary>
        public EffectView OverParticles()
        {
            sr.sortingOrder = 7;
            return this;
        }

        /// <summary>A ring that runs out to <paramref name="diameter"/> and fades where it got to, instead of shrinking back.</summary>
        public static EffectView Ring(Transform parent, Vector2 at, float diameter, Color color, Sprite sprite)
        {
            var e = Burst(parent, at, diameter, color, sprite);
            e.Shape = "ring";
            e.spread = true;
            e.peakAlpha = 0.45f; // a faint edge of heat, not a target drawn on the board
            return e;
        }

        /// <summary>A warm, see-through square over the heated cells that swells with a small overshoot, then fades.</summary>
        public static EffectView Heat(Transform parent, Rect area, Color color)
        {
            var e = Create(parent, PlaceholderArt.Square(), color, area.center);
            e.Shape = "heat";
            e.uniform = true;
            e.peakAlpha = 0.5f; // the pieces must still show through the heat as they pop
            e.fullSize = area.size;
            e.grow = new Body(FeelPresets.Pop, 0f);
            e.grow.To(1f);
            e.Apply();
            return e;
        }

        private static EffectView Create(Transform parent, Sprite sprite, Color color, Vector2 at)
        {
            var go = new GameObject("effect");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var e = go.AddComponent<EffectView>();
            e.sr = go.AddComponent<SpriteRenderer>();
            e.sr.sprite = sprite;
            e.sr.color = color;
            e.sr.sortingOrder = 5;
            e.unit = Vector2.Max(sprite.bounds.size, Vector2.one * 1e-4f);
            e.grow = new Body(FeelPresets.Swap, 0f);
            e.grow.To(1f);
            e.Apply();
            return e;
        }

        private void Update()
        {
            grow.Step(Time.deltaTime);
            if (reach != null)
            {
                reach.Step(Time.deltaTime);
                // A shaft holds at full width until its head has reached the end, then thins away.
                if (!shrinking && (reach.Settled || reach.Value >= 0.98f * reach.Target))
                {
                    shrinking = true;
                    grow.To(0f, FeelPresets.Clear);
                }
            }
            else if (!shrinking && (grow.Settled || grow.Value >= 0.98f))
            {
                shrinking = true;
                grow.To(0f, FeelPresets.Clear);
            }
            Apply();
            if (shrinking && (grow.Value <= 0.02f || MotionSettings.ReducedMotion))
            {
                Settled = true;
                Destroy(gameObject);
            }
        }

        private void Apply()
        {
            var g = Mathf.Max(grow.Value, 0f);
            if (reach != null)
            {
                // The head is at start + dir·reach; the beam spans from its start to there, at full length when it fades.
                var len = Mathf.Max(reach.Value, 1e-3f);
                transform.localPosition = start + dir * (len * 0.5f);
                transform.localScale = new Vector3(len / unit.x, thickness * Mathf.Min(g, 1.05f) / unit.y, 1f);
                var a = sr.color;
                a.a = Mathf.Clamp01(g) * peakAlpha;
                sr.color = a;
                return;
            }
            var size = spread && shrinking ? 1f : g;
            var s = uniform ? new Vector2(fullSize.x * size, fullSize.y * size)
                : horizontal ? new Vector2(fullSize.x, fullSize.y * g) : new Vector2(fullSize.x * g, fullSize.y);
            transform.localScale = new Vector3(s.x / unit.x, s.y / unit.y, 1f);
            var c = sr.color;
            c.a = Mathf.Clamp01(g) * peakAlpha;
            sr.color = c;
        }
    }
}
