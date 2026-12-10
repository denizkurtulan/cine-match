using System.Linq;
using System.Collections.Generic;
using System;
using Match3.Motion;
using NUnit.Framework;

namespace Match3.Tests
{
    public class SpringMathTests
    {
        private static void AssertStepMatchesExact(SpringParams p)
        {
            var s = new SpringState(0, 0);
            for (var i = 1; i <= 60; i++)
            {
                s = SpringMath.Step(p, s, 1f, 1f / 60f);
                var e = SpringMath.Exact(p, 0, 0, 1f, i / 60f);
                Assert.AreEqual(e.X, s.X, 0.005f, $"frame {i}");
            }
        }

        [Test] public void Step_MatchesExact_Underdamped() => AssertStepMatchesExact(FeelPresets.Swap);
        [Test] public void Step_MatchesExact_Critical() => AssertStepMatchesExact(SpringParams.FromFrequency(1, 3, 1));
        [Test] public void Step_MatchesExact_Overdamped() => AssertStepMatchesExact(SpringParams.FromFrequency(1, 3, 1.5f));

        [Test]
        public void Exact_StartsAtInitialState()
        {
            var s = SpringMath.Exact(FeelPresets.Pop, 0.3f, 2f, 1f, 0f);
            Assert.AreEqual(0.3f, s.X, 1e-5f);
            Assert.AreEqual(2f, s.V, 1e-4f);
        }

        private static float Peak(SpringParams p)
        {
            var s = new SpringState(0, 0);
            var peak = 0f;
            for (var i = 0; i < 480; i++)
            {
                s = SpringMath.Step(p, s, 1f, 1f / 240f);
                peak = Math.Max(peak, s.X);
            }
            return peak;
        }

        [Test] public void Swap_OvershootAbout1Percent() => Assert.That(Peak(FeelPresets.Swap), Is.InRange(1.005f, 1.02f));
        [Test] public void Pop_OvershootAbout20Percent() => Assert.That(Peak(FeelPresets.Pop), Is.InRange(1.15f, 1.25f));

        [Test]
        public void Swap_SettlesWithin280ms()
        {
            var s = new SpringState(0, 0);
            var lastUnsettled = 0f;
            for (var i = 1; i <= 240; i++)
            {
                s = SpringMath.Step(FeelPresets.Swap, s, 1f, 1f / 240f);
                if (!SpringMath.IsSettled(s, 1f, 1f)) lastUnsettled = i / 240f;
            }
            Assert.LessOrEqual(lastUnsettled, 0.28f, "within 280 ms: \"snappy\" at tempo 0.9, a touch under the words' own speed");
        }

        [Test]
        public void Step_LargeDt_Stable()
        {
            var s = new SpringState(0, 0);
            for (var i = 0; i < 50; i++) s = SpringMath.Step(FeelPresets.Swap, s, 1f, 0.1f);
            Assert.IsFalse(float.IsNaN(s.X) || float.IsInfinity(s.X));
            Assert.AreEqual(1f, s.X, 1e-3f);
        }

        [Test]
        public void Fall_OneCell_LandsAbout165ms()
        {
            float y = 1, v = 0, t = 0;
            while (!FallMath.Step(ref y, ref v, 0, FeelPresets.FallGravity, 1f / 240f, out _)) t += 1f / 240f;
            Assert.That(t, Is.InRange(0.155f, 0.18f), "≈165 ms: tempo 0.9 (a touch under brisk), falls pulled 1.5× harder still");
        }

        [Test]
        public void Fall_NeverPassesTarget()
        {
            foreach (var dt in new[] { 1f / 240f, 1f / 60f, 0.1f, 0.5f })
            {
                float y = 9, v = 0;
                var landed = false;
                for (var i = 0; i < 1000 && !landed; i++)
                {
                    landed = FallMath.Step(ref y, ref v, 0, FeelPresets.FallGravity, dt, out var impact);
                    Assert.GreaterOrEqual(y, 0f);
                    if (landed) Assert.Greater(impact, 0f);
                }
                Assert.IsTrue(landed);
                Assert.AreEqual(0f, y);
            }
        }

        private static List<float> PathFallX(float[] xs, float[] ys, float dt, out int frames)
        {
            float y = ys[0], v = 0;
            var seg = 0;
            var trace = new List<float>();
            frames = 0;
            while (frames++ < 10000)
            {
                var landed = FallMath.StepPath(xs, ys, ref y, ref v, ref seg, FeelPresets.FallGravity, dt, out var x, out _);
                trace.Add(x);
                if (landed) break;
            }
            return trace;
        }

        [Test]
        public void PathFall_DiagonalAfterALongDrop_SlidesOverSeveralFrames()
        {
            // Four cells straight down, then one diagonal step under an obstacle, at 60 fps.
            var trace = PathFallX(new float[] { 0, 0, 0, 0, 0, 1 }, new float[] { 5, 4, 3, 2, 1, 0 }, 1f / 60f, out _);
            var maxStep = 0f;
            for (var i = 1; i < trace.Count; i++) maxStep = System.Math.Max(maxStep, System.Math.Abs(trace[i] - trace[i - 1]));
            // At the brisk tempo a four-cell drop arrives at ≈27 cells/s; the ramp halves that, so the slide crosses in four
            // frames (≈0.26 cell each). Without the ramp it would cross in two, at ≈0.45 cell a frame.
            Assert.LessOrEqual(maxStep, 0.3f, "no sideways flick: under a third of a cell in one frame");
            Assert.GreaterOrEqual(trace.Count(x => x > 0.01f && x < 0.99f), 4, "the slide is seen on its way");
            Assert.AreEqual(1f, trace[trace.Count - 1]);
        }

        [Test]
        public void PathFall_Straight_IsAPlainFall()
        {
            foreach (var dt in new[] { 1f / 240f, 1f / 60f, 0.1f })
            {
                PathFallX(new float[] { 2, 2, 2, 2 }, new float[] { 3, 2, 1, 0 }, dt, out var pathFrames);
                float y = 3, v = 0;
                var frames = 0;
                while (frames++ < 10000 && !FallMath.Step(ref y, ref v, 0, FeelPresets.FallGravity, dt, out _)) { }
                Assert.AreEqual(frames, pathFrames, $"dt {dt}");
            }
        }

        [Test]
        public void PathFall_DiagonalFromRest_TakesRootTwoAsLongAsADrop()
        {
            // On a 45° ramp gravity pulls at half strength: one row takes √2 times as long as falling it straight.
            PathFallX(new float[] { 0, 1 }, new float[] { 1, 0 }, 1f / 2400f, out var slide);
            PathFallX(new float[] { 0, 0 }, new float[] { 1, 0 }, 1f / 2400f, out var drop);
            Assert.AreEqual(System.Math.Sqrt(2), slide / (double)drop, 0.01);
        }

        [Test]
        public void PathFall_FromRest_SlidesStraightAlongTheDiagonal()
        {
            float y = 1, v = 0;
            var seg = 0;
            for (var i = 0; i < 1000; i++)
            {
                var landed = FallMath.StepPath(new float[] { 0, -1 }, new float[] { 1, 0 }, ref y, ref v, ref seg, FeelPresets.FallGravity, 1f / 60f, out var x, out _);
                Assert.AreEqual(-(1 - y), x, 1e-5f, "on the 45° line");
                if (landed) return;
            }
            Assert.Fail("never landed");
        }
    }
}
