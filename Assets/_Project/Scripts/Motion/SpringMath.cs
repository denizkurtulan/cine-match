using System;

namespace Match3.Motion
{
    /// <summary>The spring's exact solution. Stepping uses it too, so any frame rate gives the same path.</summary>
    public static class SpringMath
    {
        public static SpringState Step(SpringParams p, SpringState s, float target, float dt) => Exact(p, s.X, s.V, target, dt);

        public static SpringState Exact(SpringParams p, float x0, float v0, float target, float t)
        {
            double w = p.NaturalFrequency, z = p.DampingRatio, d = x0 - target, v = v0, x, vel;
            if (Math.Abs(z - 1) < 1e-4)
            {
                var e = Math.Exp(-w * t);
                var b = v + w * d;
                x = (d + b * t) * e;
                vel = (b - w * (d + b * t)) * e;
            }
            else if (z < 1)
            {
                var wd = w * Math.Sqrt(1 - z * z);
                var e = Math.Exp(-z * w * t);
                var b = (v + z * w * d) / wd;
                var cos = Math.Cos(wd * t);
                var sin = Math.Sin(wd * t);
                x = e * (d * cos + b * sin);
                vel = e * ((b * wd - z * w * d) * cos - (d * wd + z * w * b) * sin);
            }
            else
            {
                var s = Math.Sqrt(z * z - 1);
                var r1 = -w * (z - s);
                var r2 = -w * (z + s);
                var c2 = (v - r1 * d) / (r2 - r1);
                var c1 = d - c2;
                var e1 = Math.Exp(r1 * t);
                var e2 = Math.Exp(r2 * t);
                x = c1 * e1 + c2 * e2;
                vel = c1 * r1 * e1 + c2 * r2 * e2;
            }
            return new SpringState((float)(target + x), (float)vel);
        }

        /// <summary>Within 2% of the move and nearly still.</summary>
        public static bool IsSettled(SpringState s, float target, float moveSize)
        {
            var band = 0.02f * Math.Max(Math.Abs(moveSize), 0.05f);
            return Math.Abs(s.X - target) <= band && Math.Abs(s.V) <= band * 2f * (float)Math.PI;
        }
    }

    /// <summary>A piece falling under constant gravity onto its cell; the cell floor is a wall, so it never passes the target.</summary>
    public static class FallMath
    {
        public static bool Step(ref float y, ref float v, float targetY, float g, float dt, out float impactSpeed)
        {
            impactSpeed = 0f;
            if (y <= targetY)
            {
                impactSpeed = -v;
                y = targetY;
                v = 0f;
                return true;
            }
            var ny = y + v * dt - 0.5f * g * dt * dt;
            var nv = v - g * dt;
            if (ny <= targetY)
            {
                // Speed at the moment of contact, from v² = v0² + 2gΔy.
                impactSpeed = (float)Math.Sqrt(Math.Max(0.0, v * (double)v + 2.0 * g * (y - targetY)));
                y = targetY;
                v = 0f;
                return true;
            }
            y = ny;
            v = nv;
            return false;
        }

        /// <summary>
        /// Turning onto a 45° diagonal step keeps only the speed along the slope (v·cos 45°), whose vertical part is
        /// v·cos 45°·sin 45° = v/2; on the slope gravity pulls at g·sin² 45° = g/2. A diagonal step is a ramp the piece
        /// slides down, so a fast piece slows to slide under an obstacle instead of flicking across in a frame.
        /// </summary>
        public const float RampEntrySpeed = 0.5f, RampGravity = 0.5f;

        /// <summary>
        /// A fall along a path of cell centres, in cell units: each point one row below the last and at most one column
        /// across. <paramref name="seg"/> is the step the piece is on (from point seg to seg + 1); start it at 0.
        /// Straight steps are a free fall, diagonal ones a ramp (<see cref="RampEntrySpeed"/>). <paramref name="x"/> is
        /// the point of the path at the new height. True once landed on the last point.
        /// </summary>
        public static bool StepPath(float[] xs, float[] ys, ref float y, ref float v, ref int seg, float g, float dt, out float x,
            out float impactSpeed)
        {
            impactSpeed = 0f;
            var last = ys.Length - 1;
            if (last <= 0)
            {
                x = xs[0];
                return true;
            }
            // Step by step: a frame that crosses a corner is split there, so the speed change happens where it should.
            while (true)
            {
                var a = xs[seg + 1] != xs[seg] ? g * RampGravity : g;
                var floor = ys[seg + 1];
                var tHit = (v + Math.Sqrt(v * (double)v + 2.0 * a * Math.Max(0f, y - floor))) / a;
                if (tHit > dt)
                {
                    y += v * dt - 0.5f * a * dt * dt;
                    v -= a * dt;
                    break;
                }
                dt -= (float)tHit;
                v -= a * (float)tHit;
                y = floor;
                seg++;
                if (seg == last)
                {
                    impactSpeed = -v;
                    v = 0f;
                    x = xs[last];
                    return true;
                }
                var turn = xs[seg + 1] - xs[seg];
                if (turn != 0f && turn != xs[seg] - xs[seg - 1]) v *= RampEntrySpeed;
            }
            var t = Math.Max(0f, Math.Min(1f, (ys[seg] - y) / (ys[seg] - ys[seg + 1])));
            x = xs[seg] + (xs[seg + 1] - xs[seg]) * t;
            return false;
        }
    }

    public static class MotionSettings
    {
        /// <summary>When true, every body jumps straight to rest.</summary>
        public static bool ReducedMotion;
    }
}
