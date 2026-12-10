using System.Collections.Generic;
using Match3.Motion;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// The studio area itself, painted once: each built task's element is a layer on the painting's canvas, fitted to the
    /// screen exactly as the empty painting behind it, so it stands on its spot on any phone. The element built just now
    /// settles into place with dust and gold sparks, and on a tall phone the view glides sideways to it.
    /// </summary>
    public sealed class StudioScene : MonoBehaviour
    {
        private readonly List<(RectTransform rt, Body drop)> shown = new List<(RectTransform, Body)>();
        private readonly List<(Image img, Body fade)> fades = new List<(Image, Body)>();
        private bool layered;
        private Body pan;          // how far the painting has slid sideways, in this rect's units ("smooth glide")
        private float panRange;    // the most it can slide either way: half of what the cover fit crops off
        private RectTransform moteRoot;

        /// <summary>
        /// The painting slid sideways, as a share of how far it can go (-1 … 1); the view keeps the backdrop behind in step.
        /// A tall phone crops the sides of a 2:3 painting, so the view glides to the element just built.
        /// </summary>
        public System.Action<float> Panned;
        public float PanShare => panRange > 0f && pan != null ? pan.Value / panRange : 0f;

        public int Count => shown.Count;

        /// <summary>Dust and sparkle particles still in the air (the build effect).</summary>
        public int Particles => motes.Count;

        // The build effect, thrown through the same drag model as the board's effects ("lazy" dust, "fizzy" sparks), so
        // how long it lasts follows from the drag rather than a picked lifetime.
        private sealed class Mote
        {
            public RectTransform rt;
            public Image img;
            public Vector2 v;
            public DragParams medium;
            public float size, alpha;
            public bool grows;
            public Vector2 offset; // how far it has travelled from where it was thrown
        }

        private readonly List<Mote> motes = new List<Mote>();
        private float moteTime;
        private static readonly Color Dust = new Color(1f, 0.95f, 0.86f, 0.6f); // warm sunset dust
        private static readonly Color Gold = new Color(1f, 0.82f, 0.38f);

        /// <summary>Shows the layers of the first <paramref name="built"/> tasks of an area; <paramref name="justBuilt"/> drops in.</summary>
        public void Show(StudioArea area, int built, int justBuilt)
        {
            foreach (Transform child in transform) Destroy(child.gameObject);
            transform.DetachChildren();
            motes.Clear(); // their objects went with the children
            shown.Clear();
            fades.Clear();
            var canvas = (RectTransform)transform;
            var view = canvas.rect.size;
            layered = area.Tasks.Count > 0 && PlaceholderArt.AreaLayer(area, area.Tasks[0]) != null;
            if (layered) ShowLayers(area, built, justBuilt, view);
            // An area without its painting (one still to come) shows no props.
        }

        /// <summary>
        /// The area painted as one picture: each built task's element is its own layer on the same canvas, scaled to cover
        /// the screen exactly as the empty painting behind it is, so it lands on its spot. The one built just now settles
        /// down into place on the "playful" pop spring while it fades in on the panel spring.
        /// </summary>
        private void ShowLayers(StudioArea area, int built, int justBuilt, Vector2 view)
        {
            ClearMotes();
            var painting = PlaceholderArt.AreaLayer(area, area.Tasks[0]).rect.size;
            var fit = Backdrop.CoverScale(painting, view);
            panRange = Mathf.Max(0f, (painting.x * fit - view.x) * 0.5f);
            // Glide to what was just built; on opening, stand in front of what is built next.
            var focus = justBuilt >= 0 ? justBuilt : Mathf.Min(built, area.Tasks.Count - 1);
            var target = PanTo(area.Tasks[focus].At.x, painting, view);
            if (pan == null) pan = new Body(FeelPresets.Panel, target);
            if (justBuilt < 0 || MotionSettings.ReducedMotion) pan.Snap(target);
            pan.To(target);
            moteRoot = UiFactory.Rect("motes", transform, Vector2.zero, Vector2.zero);
            for (var i = 0; i < built && i < area.Tasks.Count; i++)
            {
                var layer = PlaceholderArt.AreaLayer(area, area.Tasks[i]);
                if (layer == null) continue;
                var size = layer.rect.size * Backdrop.CoverScale(layer.rect.size, view);
                var rt = UiFactory.Rect(area.Tasks[i].Art, transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                rt.sizeDelta = size;
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = layer;
                img.raycastTarget = false;
                var fresh = i == justBuilt;
                var drop = new Body(FeelPresets.Pop, fresh ? 1f : 0f); // here: how far above its place, in 40-unit steps
                drop.To(0f);
                var fade = new Body(FeelPresets.Panel, fresh ? 0f : 1f);
                fade.To(1f);
                shown.Add((rt, drop));
                fades.Add((img, fade));
                if (fresh) Burst(area.Tasks[i], layer.rect.size, view, i);
            }
        }

        /// <summary>How far the painting slides (this rect's units) to bring <paramref name="x"/> (painting pixels) to the middle
        /// of the view, no further than the cover fit crops off; 0 when nothing is cropped.</summary>
        public static float PanTo(float x, Vector2 painting, Vector2 view)
        {
            var fit = Backdrop.CoverScale(painting, view);
            var range = Mathf.Max(0f, (painting.x * fit - view.x) * 0.5f);
            return Mathf.Clamp(-(x - painting.x * 0.5f) * fit, -range, range);
        }

        /// <summary>A soft puff of dust rolls out around the element and gold sparkles shoot up from it.</summary>
        private void Burst(StudioTask task, Vector2 image, Vector2 view, int seed)
        {
            if (MotionSettings.ReducedMotion) return;
            // The task's spot in painting pixels (y from the top) → this rect's units (y from the bottom), as the layer is fitted.
            var scale = Backdrop.CoverScale(image, view);
            var crop = (image * scale - view) * 0.5f;
            var at = new Vector2(task.At.x * scale - crop.x, view.y - (task.At.y * scale - crop.y));
            var cell = view.x * 0.1f;
            var rng = new System.Random(seed + 1);
            moteTime = 0f;
            Throw(at, 12, PlaceholderArt.Fx("fx_smoke"), Dust, FeelPresets.Smoke, cell, 0.6f, 1.8f, 1.5f, 0f, Mathf.PI, true, rng);
            Throw(at, 20, PlaceholderArt.Fx("fx_sparkle"), Gold, FeelPresets.Sparks, cell, 3f, 7f, 0.4f, Mathf.PI / 2f, 1.1f, false, rng);
        }

        private void Throw(Vector2 at, int count, Sprite sprite, Color color, DragParams medium, float cell, float minSpeed,
            float maxSpeed, float size, float direction, float spread, bool grows, System.Random rng)
        {
            float Next() => (float)rng.NextDouble();
            for (var i = 0; i < count; i++)
            {
                var angle = direction + (Next() * 2f - 1f) * spread;
                var speed = (minSpeed + (maxSpeed - minSpeed) * Next()) * cell * FeelPresets.Tempo;
                var rt = UiFactory.Rect("mote", moteRoot, Vector2.zero, Vector2.zero);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = at;
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = sprite;
                img.color = color;
                img.raycastTarget = false;
                var side = size * cell * (0.7f + 0.6f * Next());
                rt.sizeDelta = new Vector2(side, side);
                motes.Add(new Mote { rt = rt, img = img, v = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed, medium = medium,
                    size = 1f, alpha = color.a, grows = grows });
            }
            moteRoot.SetAsLastSibling(); // over the layers
        }

        private void StepMotes(float dt)
        {
            if (motes.Count == 0) return;
            moteTime += dt;
            var cell = ((RectTransform)transform).rect.width * 0.1f;
            var gone = true;
            foreach (var m in motes)
            {
                var k = m.medium.Drag;
                var fade = Ballistic.Fade(k, moteTime);
                if (fade >= Ballistic.Visible) gone = false;
                var start = m.rt.anchoredPosition - m.offset;
                m.offset = new Vector2(Ballistic.Position(0f, m.v.x, 0f, k, moteTime), Ballistic.Position(0f, m.v.y, m.medium.Gravity * cell, k, moteTime));
                m.rt.anchoredPosition = start + m.offset;
                m.rt.localScale = Vector3.one * (m.grows ? 2f - fade : Mathf.Sqrt(fade));
                var c = m.img.color;
                c.a = m.alpha * fade;
                m.img.color = c;
            }
            if (gone || MotionSettings.ReducedMotion) ClearMotes();
        }

        private void ClearMotes()
        {
            foreach (var m in motes)
                if (m.rt != null) Destroy(m.rt.gameObject);
            motes.Clear();
        }

        private void Update()
        {
            StepMotes(Time.deltaTime);
            if (!layered) return;
            var x = 0f;
            if (pan != null)
            {
                pan.Step(Time.deltaTime);
                x = pan.Value;
                Panned?.Invoke(PanShare);
            }
            foreach (var (rt, drop) in shown)
            {
                drop.Step(Time.deltaTime);
                rt.anchoredPosition = new Vector2(x, 40f * drop.Value);
            }
            if (moteRoot != null) moteRoot.anchoredPosition = new Vector2(x, 0f);
            foreach (var (img, fade) in fades)
            {
                fade.Step(Time.deltaTime);
                img.color = new Color(1f, 1f, 1f, Mathf.Clamp01(fade.Value));
            }
        }
    }
}
