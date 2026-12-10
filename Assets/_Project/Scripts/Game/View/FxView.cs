using System.Collections.Generic;
using Match3.Motion;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// A handful of particles thrown from one point through a medium (Match3.Motion.Ballistic: drag and a pull, solved
    /// exactly). Each fades as its drag dies down, so the burst is gone when the model says so; nothing here picks a
    /// lifetime. Skipped entirely under reduced motion.
    /// </summary>
    public sealed class FxView : MonoBehaviour
    {
        private struct Particle
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector2 v;
            public float size;
            public float alpha;
        }

        private readonly List<Particle> particles = new List<Particle>();
        private DragParams medium;
        private float cell, t;
        private bool grows;
        private float heading = float.NaN; // the sprite's own direction of travel (radians), if it should turn with its flight

        /// <summary>
        /// Throws <paramref name="count"/> particles from <paramref name="at"/> in directions within ±<paramref name="spread"/>
        /// radians of <paramref name="direction"/>, at speeds in cells/s; sizes in cells. Returns null under reduced motion.
        /// </summary>
        public static FxView Throw(Transform parent, Vector2 at, int count, Sprite sprite, Color color, DragParams medium,
            float cell, float minSpeed, float maxSpeed, float size, float direction, float spread, int seed, bool grows = false,
            float heading = float.NaN)
        {
            if (MotionSettings.ReducedMotion || count <= 0) return null;
            var go = new GameObject("fx");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var fx = go.AddComponent<FxView>();
            fx.medium = medium;
            fx.cell = cell;
            fx.grows = grows;
            fx.heading = heading;
            var rng = new System.Random(seed);
            float Next() => (float)rng.NextDouble();
            for (var i = 0; i < count; i++)
            {
                var angle = direction + (Next() * 2f - 1f) * spread;
                var speed = (minSpeed + (maxSpeed - minSpeed) * Next()) * cell * FeelPresets.Tempo; // with the drag, keeps the reach
                var child = new GameObject("p");
                child.transform.SetParent(go.transform, false);
                var sr = child.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = color;
                sr.sortingOrder = 6;
                fx.particles.Add(new Particle
                {
                    tr = child.transform,
                    sr = sr,
                    v = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                    size = size * cell * (0.7f + 0.6f * Next()) / Mathf.Max(sprite.bounds.size.x, 1e-4f),
                    alpha = color.a,
                });
            }
            fx.Apply();
            return fx;
        }

        private void Update()
        {
            t += Time.deltaTime;
            Apply();
            if (Ballistic.Fade(medium.Drag, t) < Ballistic.Visible || MotionSettings.ReducedMotion) Destroy(gameObject);
        }

        private void Apply()
        {
            var fade = Ballistic.Fade(medium.Drag, t);
            var k = medium.Drag;
            var pull = medium.Gravity * cell;
            foreach (var p in particles)
            {
                p.tr.localPosition = new Vector3(Ballistic.Position(0f, p.v.x, 0f, k, t), Ballistic.Position(0f, p.v.y, pull, k, t), 0f);
                if (!float.IsNaN(heading))
                {
                    // A streak points where it is going: turn it to its current velocity, which bends as gravity takes over.
                    var vx = Ballistic.Velocity(p.v.x, 0f, k, t);
                    var vy = Ballistic.Velocity(p.v.y, pull, k, t);
                    p.tr.localRotation = Quaternion.Euler(0f, 0f, (Mathf.Atan2(vy, vx) - heading) * Mathf.Rad2Deg);
                }
                p.tr.localScale = Vector3.one * p.size * (grows ? 2f - fade : Mathf.Sqrt(fade));
                var c = p.sr.color;
                c.a = p.alpha * fade;
                p.sr.color = c;
            }
        }
    }
}
