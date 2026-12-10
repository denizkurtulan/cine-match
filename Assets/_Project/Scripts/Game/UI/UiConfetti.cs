using System.Collections.Generic;
using Match3.Motion;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    /// <summary>
    /// Confetti over the UI: two cannons at the bottom corners throw ribbons up and inwards; the "fluttery" medium
    /// (Match3.Motion.Ballistic) slows them high on the screen and lets them drift down, fading as their drag dies down. Each ribbon turns with its flight. One board
    /// cell is <see cref="Cell"/> canvas units. Nothing under reduced motion.
    /// </summary>
    public sealed class UiConfetti : MonoBehaviour
    {
        private const float Cell = 120f;
        private const float RibbonHeading = Mathf.PI / 2f; // the ribbon art stands upright

        private struct Bit
        {
            public RectTransform rt;
            public Image image;
            public Vector2 from, v;
            public float tilt;
        }

        private readonly List<Bit> bits = new List<Bit>();
        private float t;

        public int Count => bits.Count;

        public void Burst(int seed)
        {
            Clear();
            if (MotionSettings.ReducedMotion) return;
            var area = ((RectTransform)transform).rect;
            var rng = new System.Random(seed);
            float Next() => (float)rng.NextDouble();
            var colors = new[] { PlaceholderArt.Accent, PlaceholderArt.ColorOf(Match3.Core.PieceColor.Yellow), PlaceholderArt.ColorOf(Match3.Core.PieceColor.Purple) };
            var sprite = PlaceholderArt.Fx("fx_confetti");
            for (var i = 0; i < 60; i++)
            {
                var rt = UiFactory.Rect("bit", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                var size = (0.34f + 0.18f * Next()) * Cell;
                rt.sizeDelta = new Vector2(size, size);
                var image = rt.gameObject.AddComponent<Image>();
                image.sprite = sprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
                image.color = colors[i % colors.Length];
                var left = i % 2 == 0;
                var angle = (left ? 1.15f : Mathf.PI - 1.15f) + (Next() * 2f - 1f) * 0.35f; // up and inwards, fanned out
                // Reach ≈ v/k: 26–36 cells/s against the fluttery drag carries a ribbon 1300–1800 units up a 2340-unit
                // screen, so the burst fills the upper half before it drifts down.
                var speed = (26f + 10f * Next()) * Cell * FeelPresets.Tempo;
                bits.Add(new Bit
                {
                    rt = rt,
                    image = image,
                    from = new Vector2((left ? -0.5f : 0.5f) * area.width, -area.height * 0.5f),
                    v = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                    tilt = (Next() * 2f - 1f) * 0.6f,
                });
            }
            t = 0f;
            Apply();
        }

        public void Clear()
        {
            foreach (var b in bits)
                if (b.rt != null) Destroy(b.rt.gameObject);
            bits.Clear();
        }

        private void Update()
        {
            if (bits.Count == 0) return;
            t += Time.deltaTime;
            Apply();
            if (Ballistic.Fade(FeelPresets.Confetti.Drag, t) < Ballistic.Visible || MotionSettings.ReducedMotion) Clear();
        }

        private void Apply()
        {
            var k = FeelPresets.Confetti.Drag;
            var pull = FeelPresets.Confetti.Gravity * Cell;
            var fade = Ballistic.Fade(k, t);
            foreach (var b in bits)
            {
                b.rt.anchoredPosition = b.from + new Vector2(Ballistic.Position(0f, b.v.x, 0f, k, t), Ballistic.Position(0f, b.v.y, pull, k, t));
                var vx = Ballistic.Velocity(b.v.x, 0f, k, t);
                var vy = Ballistic.Velocity(b.v.y, pull, k, t);
                b.rt.localRotation = Quaternion.Euler(0f, 0f, (Mathf.Atan2(vy, vx) - RibbonHeading + b.tilt) * Mathf.Rad2Deg);
                var c = b.image.color;
                c.a = Mathf.Clamp01(fade * 6f); // solid while it flies and drifts, thinning only in its last moments
                b.image.color = c;
            }
        }
    }
}
