using Match3.Game;
using Match3.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Tests
{
    /// <summary>The pieces added by the UI principles review that need no scene: the switch, the tip's lines, the list's states.</summary>
    public class UiReviewTests
    {
        [TearDown]
        public void TearDown() => MotionSettings.ReducedMotion = false;

        private static SpringToggle MakeToggle(out GameObject go)
        {
            go = new GameObject("switch", typeof(RectTransform));
            var t = go.AddComponent<SpringToggle>(); // edit mode: Awake is not called
            t.track = go.AddComponent<Image>();
            t.knob = (RectTransform)new GameObject("knob", typeof(RectTransform)).transform;
            t.knob.SetParent(go.transform, false);
            return t;
        }

        [Test]
        public void SpringToggle_PutsTheKnobAtItsEnd_AndTheTrackFollowsIt()
        {
            var t = MakeToggle(out var go);
            t.Set(true, false);
            Assert.IsTrue(t.On);
            Assert.AreEqual(1f, t.Knob, 1e-5f);
            Assert.AreEqual(1f, t.knob.anchorMin.x, 1e-5f, "the knob sits at the on end");
            Assert.AreEqual(PlaceholderArt.Ink, t.track.color, "an on track is ink");
            t.Set(false, false);
            Assert.AreEqual(0f, t.knob.anchorMin.x, 1e-5f);
            Assert.AreEqual(SpringToggle.OffTone, t.track.color);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void SpringToggle_Travels_NeverPastTheTrack_AndSettles()
        {
            var t = MakeToggle(out var go);
            t.Set(false, false);
            t.Set(true, true);
            Assert.AreEqual(0f, t.Knob, 1e-5f, "a tap sets a target; the knob starts from where it is");
            var body = Place(t);
            var moved = false;
            for (var i = 0; i < 120; i++)
            {
                body.Step(1f / 60f);
                Assert.LessOrEqual(t.Knob, 1f, "the track's end is a wall");
                Assert.GreaterOrEqual(t.Knob, 0f);
                if (i == 3) moved = t.Knob > 0.05f && t.Knob < 0.95f;
            }
            Assert.IsTrue(moved, "the knob travels, it does not jump");
            Assert.AreEqual(1f, t.Knob, 1e-3f, "and comes to rest at the on end");
            Object.DestroyImmediate(go);
        }

        [Test]
        public void SpringToggle_ReducedMotion_Jumps()
        {
            MotionSettings.ReducedMotion = true;
            var t = MakeToggle(out var go);
            t.Set(false, false);
            t.Set(true, true);
            typeof(SpringToggle).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(t, null);
            Assert.AreEqual(1f, t.Knob, 1e-5f);
            Object.DestroyImmediate(go);
        }

        // Edit mode has no frame clock to trust: the knob's body is stepped by hand at 60 fps.
        private static Body Place(SpringToggle t) =>
            (Body)typeof(SpringToggle).GetProperty("Place", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(t);

        [Test]
        public void GuideTip_TooLongForOneLine_IsSetAsTwoEvenLines()
        {
            var tip = GuideView.Balanced("Swipe a piece to line up three of a kind!");
            var lines = tip.Split('\n');
            Assert.AreEqual(2, lines.Length, "a long tip is set on two lines");
            Assert.GreaterOrEqual(Mathf.Min(lines[0].Length, lines[1].Length), 0.7f * Mathf.Max(lines[0].Length, lines[1].Length),
                "of about the same length, never a word left over");
            Assert.AreEqual("Match two-by-two!", GuideView.Balanced("Match two-by-two!"), "a short tip stays on one line");
        }

        [Test]
        public void LevelList_States_FollowProgress()
        {
            var locks = LevelSelectView.LocksOn;
            LevelSelectView.LocksOn = true; // the locks as they were; they are off for now
            try
            {
            Assert.AreEqual(LevelState.Done, LevelSelectView.StateOf(0, 2));
            Assert.AreEqual(LevelState.Done, LevelSelectView.StateOf(1, 2));
            Assert.AreEqual(LevelState.Next, LevelSelectView.StateOf(2, 2));
            Assert.AreEqual(LevelState.Locked, LevelSelectView.StateOf(3, 2));
            Assert.AreEqual(LevelState.Next, LevelSelectView.StateOf(0, 0), "a new player starts at level 1");
            }
            finally { LevelSelectView.LocksOn = locks; }
        }

        [Test]
        public void LevelList_LocksOff_EveryLevelIsOpen_WonOnesStillDone()
        {
            var locks = LevelSelectView.LocksOn;
            LevelSelectView.LocksOn = false;
            try
            {
                Assert.AreEqual(LevelState.Done, LevelSelectView.StateOf(0, 2), "won levels keep their check");
                Assert.AreEqual(LevelState.Next, LevelSelectView.StateOf(2, 2), "the next level is still the red row");
                Assert.AreEqual(LevelState.Open, LevelSelectView.StateOf(3, 2), "later levels can be chosen");
                Assert.AreEqual(LevelState.Open, LevelSelectView.StateOf(59, 0));
            }
            finally { LevelSelectView.LocksOn = locks; }
        }
    }
}
