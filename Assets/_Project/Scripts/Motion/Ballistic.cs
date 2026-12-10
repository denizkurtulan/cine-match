using System;

namespace Match3.Motion
{
    /// <summary>A particle's medium: linear drag (1/s) and a constant pull (cells/s², positive is up).</summary>
    public readonly struct DragParams
    {
        public readonly float Drag, Gravity;
        public DragParams(float drag, float gravity) { Drag = drag; Gravity = gravity; }
    }

    /// <summary>
    /// A body thrown through a medium with linear drag k and a constant acceleration a, solved exactly per axis:
    /// v(t) = a/k + (v0 − a/k)·e^(−kt), x(t) = x0 + (a/k)·t + (v0 − a/k)·(1 − e^(−kt))/k.
    /// A particle fades as e^(−kt), the share of its throw the drag has not yet taken, so how long it shows is a
    /// consequence of the drag, not a picked lifetime.
    /// </summary>
    public static class Ballistic
    {
        /// <summary>Below this fade a particle is gone.</summary>
        public const float Visible = 0.05f;

        public static float Position(float x0, float v0, float accel, float drag, float t)
        {
            var terminal = accel / drag;
            return x0 + terminal * t + (v0 - terminal) * (1f - (float)Math.Exp(-drag * t)) / drag;
        }

        public static float Velocity(float v0, float accel, float drag, float t)
        {
            var terminal = accel / drag;
            return terminal + (v0 - terminal) * (float)Math.Exp(-drag * t);
        }

        public static float Fade(float drag, float t) => (float)Math.Exp(-drag * t);

        /// <summary>When the fade reaches <see cref="Visible"/>: ln(1/Visible)/k.</summary>
        public static float Life(float drag) => (float)(Math.Log(1.0 / Visible) / drag);

        /// <summary>How far a body thrown at v0 with no pull travels before the drag stops it: v0/k.</summary>
        public static float Coast(float v0, float drag) => v0 / drag;
    }
}
