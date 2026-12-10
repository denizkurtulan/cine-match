using Match3.Motion;
using NUnit.Framework;

namespace Match3.Tests
{
    /// <summary>The clapper's arm: flicked open, slammed onto its rail, caught by it, at rest on it.</summary>
    public class SlamTests
    {
        private const float Wall = -11f;
        private const float Dt = 1f / 60f;

        private static Slam Flicked()
        {
            var s = new Slam();
            s.Kick(FeelPresets.ArmFlick);
            return s;
        }

        private static void Step(ref Slam s) => s.Step(FeelPresets.Slam, Wall, FeelPresets.ArmPress, FeelPresets.ArmBounce, Dt);

        [Test]
        public void Flick_OpensTheArmBeforeItShuts()
        {
            var s = Flicked();
            var widest = 0f;
            for (var i = 0; i < 60 && !s.Struck; i++)
            {
                Step(ref s);
                if (s.Angle > widest) widest = s.Angle;
            }
            Assert.Greater(widest, 8f, "the arm swings open first, so the snap reads");
            Assert.IsTrue(s.Struck);
        }

        [Test]
        public void Arm_NeverPassesTheRail_AndComesToRestOnIt()
        {
            var s = Flicked();
            var frames = 0;
            for (; frames < 240 && !s.Resting; frames++)
            {
                Step(ref s);
                Assert.GreaterOrEqual(s.Angle, Wall, "the rail catches the arm");
            }
            Assert.IsTrue(s.Resting, "the arm settles on the rail");
            Assert.AreEqual(Wall, s.Angle);
            Assert.Less(frames * Dt, 0.4f, "a snap, not a slow close");
        }

        [Test]
        public void Arm_LandsHard_ThenBouncesOffTheRail()
        {
            var s = Flicked();
            for (var i = 0; i < 240 && !s.Resting; i++) Step(ref s);
            Assert.Greater(s.StrikeSpeed, 150f, "the hand presses past the rail, so the arm arrives with speed");
            Assert.Greater(s.Lift, 0.3f, "wood on wood: a small clack back off the rail (≈0.45°), at 60 fps too");
        }

        [Test]
        public void ReducedMotion_ShutsAtOnce()
        {
            var s = Flicked();
            s.Step(FeelPresets.Slam, Wall, FeelPresets.ArmPress, FeelPresets.ArmBounce, Dt, reduced: true);
            Assert.IsTrue(s.Struck && s.Resting);
            Assert.AreEqual(Wall, s.Angle);
        }
    }
}
