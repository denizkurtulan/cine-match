using System;
using Match3.Motion;
using NUnit.Framework;

namespace Match3.Tests
{
    /// <summary>Particles: a body thrown with linear drag and gravity, solved exactly; it fades as its drag dies down.</summary>
    public class BallisticTests
    {
        [Test]
        public void Exact_MatchesSmallStepIntegration()
        {
            float x = 0, v = 9, a = -14, k = 4;
            const float dt = 1e-4f;
            for (var i = 1; i <= 8000; i++)
            {
                v += (a - k * v) * dt;
                x += v * dt;
                if (i % 1000 != 0) continue;
                var t = i * dt;
                Assert.AreEqual(Ballistic.Position(0, 9, a, k, t), x, 0.01f, $"t={t}");
                Assert.AreEqual(Ballistic.Velocity(9, a, k, t), v, 0.01f, $"t={t}");
            }
        }

        [Test]
        public void WithoutGravity_CoastsTo_StartPlusVelocityOverDrag()
        {
            Assert.AreEqual(2.5f, Ballistic.Position(0.5f, 8f, 0f, 4f, 50f), 1e-4f, "x + v/k: where a thrown body comes to rest");
            Assert.AreEqual(2f, Ballistic.Coast(8f, 4f), 1e-6f);
        }

        [Test]
        public void WithGravity_SettlesToTerminalVelocity()
        {
            Assert.AreEqual(-14f / 4f, Ballistic.Velocity(9f, -14f, 4f, 50f), 1e-4f);
        }

        [Test]
        public void Fade_FollowsTheDrag_AndLifeComesFromTheModel()
        {
            Assert.AreEqual(1f, Ballistic.Fade(4f, 0f), 1e-6f);
            var life = Ballistic.Life(4f);
            Assert.AreEqual(Ballistic.Visible, Ballistic.Fade(4f, life), 1e-5f);
            Assert.AreEqual(Math.Log(1 / Ballistic.Visible) / 4, life, 1e-5);
            Assert.Less(Ballistic.Fade(4f, 0.6f), Ballistic.Fade(4f, 0.3f));
        }

        [Test]
        public void Presets_ReadAsTheirWords()
        {
            Assert.Less(Ballistic.Life(FeelPresets.Sparks.Drag), 1f / FeelPresets.Tempo, "sparks: quick");
            Assert.Less(FeelPresets.Sparks.Gravity, 0f, "sparks fall");
            Assert.Greater(FeelPresets.Smoke.Gravity, 0f, "smoke rises");
            Assert.Greater(Ballistic.Life(FeelPresets.Smoke.Drag), Ballistic.Life(FeelPresets.Sparks.Drag), "smoke lingers longer than sparks");
            Assert.Less(Math.Abs(FeelPresets.Motes.Gravity), Math.Abs(FeelPresets.Sparks.Gravity), "dust motes barely drift");
        }

        [Test]
        public void Kernels_AreTossedAndFallBack_TheJoltIsQuick()
        {
            Assert.Less(FeelPresets.Kernels.Gravity, -10f * FeelPresets.Tempo * FeelPresets.Tempo, "popcorn falls back down");
            Assert.Less(Ballistic.Life(FeelPresets.Kernels.Drag), 2f / FeelPresets.Tempo);
            Assert.Less(FeelPresets.Jolt.DampingRatio, 0.5f, "a jolt wobbles a few times");
            Assert.Greater(FeelPresets.Jolt.NaturalFrequency / (2 * Math.PI), 5f, "and quickly");
        }

        [Test]
        public void Tempo_SetsEveryGameMotionsPace_KeepingItsShape()
        {
            Assert.That(FeelPresets.Tempo, Is.InRange(0.88f, 0.92f), "a touch under brisk (asked 2026-12-10): 0.9, each motion ≈1.1× its feel words' own length (it was 1, before that 0.7)");
            Assert.AreEqual(3.4f * FeelPresets.Tempo, FeelPresets.Swap.NaturalFrequency / (2f * Math.PI), 1e-3f);
            Assert.AreEqual(0.82f, FeelPresets.Swap.DampingRatio, 1e-3f, "same overshoot at any pace");
            Assert.AreEqual(60f * FeelPresets.Tempo * FeelPresets.Tempo * 1.5f, FeelPresets.FallGravity, 1e-3f, "falls scale by the tempo², then pulled 1.5× harder: quicker cascades");
            Assert.AreEqual(1000f * FeelPresets.Tempo, FeelPresets.ArmFlick, 1e-3f, "kicks scale by the tempo: the clapper's swing keeps its size");
            Assert.AreEqual(4.2f, FeelPresets.Press.NaturalFrequency / (2f * Math.PI), 1e-3f, "a button press stays quick");
        }
    }
}
