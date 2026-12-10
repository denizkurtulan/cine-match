using Match3.Motion;
using NUnit.Framework;

namespace Match3.Tests
{
    /// <summary>The stunt pigeon's wing: it beats by itself while it flies, and folds when it stops.</summary>
    public class WingbeatTests
    {
        private const float Dt = 1f / 60f;

        private static void Fly(ref Wingbeat w, int frames, bool driven, ref float low, ref float high)
        {
            for (var i = 0; i < frames; i++)
            {
                w.Step(driven ? FeelPresets.Wingbeat : FeelPresets.Clear, driven, FeelPresets.WingRaised, FeelPresets.WingStroke, Dt);
                if (w.Angle < low) low = w.Angle;
                if (w.Angle > high) high = w.Angle;
            }
        }

        [Test]
        public void Flying_TheWingKeepsBeating()
        {
            var w = new Wingbeat();
            float low = 0f, high = 0f;
            Fly(ref w, 30, true, ref low, ref high); // take-off
            var before = w.Strokes;
            low = high = w.Angle;
            Fly(ref w, 120, true, ref low, ref high);
            Assert.GreaterOrEqual(w.Strokes - before, 4, "5–6 beats a second, sustained: nothing winds down while it flies");
            Assert.Greater(high - low, 25f, "a full beat, top to bottom");
            Assert.Less(high - low, 50f, "a wing, not a windmill");
        }

        [Test]
        public void Landed_TheWingFolds()
        {
            var w = new Wingbeat();
            float low = 0f, high = 0f;
            Fly(ref w, 60, true, ref low, ref high);
            var strokes = w.Strokes;
            Fly(ref w, 60, false, ref low, ref high);
            Assert.AreEqual(strokes, w.Strokes, "no beats once it has landed");
            Assert.AreEqual(0f, w.Angle, 0.5f, "back as it is drawn");
        }

        [Test]
        public void ReducedMotion_StillWings()
        {
            var w = new Wingbeat();
            w.Step(FeelPresets.Wingbeat, true, FeelPresets.WingRaised, FeelPresets.WingStroke, Dt, reduced: true);
            Assert.AreEqual(0f, w.Angle);
            Assert.AreEqual(0, w.Strokes);
        }
    }
}
