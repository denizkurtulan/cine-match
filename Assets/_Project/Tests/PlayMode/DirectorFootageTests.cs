using System.Collections;
using System.Linq;
using Match3.Game;
using Match3.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Match3.PlayTests
{
    /// <summary>The director, on video only: the clips in the monitor, reacting to what the cut decides; a still frame
    /// under reduced motion; hidden without the clips.</summary>
    public class DirectorFootageTests
    {
        private GameController controller;
        private AppFlow flow;
        private static readonly System.Func<string, UnityEngine.Video.VideoClip> TheClips = DirectorFootage.Load;
        private float now; // the director's clock, driven by the test: real time on a busy machine would make him impatient

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            MotionSettings.ReducedMotion = false;
            now = 1000f;
            DirectorCamView.Clock = () => now;
            DirectorCut.Main.Reset(now); // the cut lives for the whole app: nothing from another test carries over
            DirectorFootage.MissedStarts = 0;
            foreach (var f in NewOnSet.All) Tutorial.MarkSeen(f.Key);
            for (var i = 0; i < Tutorial.GuidedLevels; i++) Tutorial.Guided(i);
            Voice.On = false; // no voice line may start the talking clip by itself
            SceneManager.LoadScene("Main");
            yield return null;
            controller = Object.FindFirstObjectByType<GameController>();
            flow = Object.FindFirstObjectByType<AppFlow>();
            Voice.On = false; // again: the scene's AppFlow turns it back on from the player's setting as it starts
        }

        [TearDown]
        public void TearDown()
        {
            DirectorCamView.Clock = DirectorCamView.RealClock;
            MotionSettings.ReducedMotion = false;
            DirectorFootage.MissedStarts = 0;
            DirectorFootage.Load = TheClips;
            Tutorial.Reset();
            Voice.On = true;
        }

        /// <summary>Waits for a condition, at most this many real seconds (a ceiling for a broken run, never the
        /// expected time: the clips decode in real time and a busy machine is slow).</summary>
        private static IEnumerator Until(System.Func<bool> done, float seconds = 30f)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator Video_PlaysInTheMonitor_ReactsAndGoesBack_WithoutABlankFrame()
        {
            flow.StartLevel(3);
            var cam = controller.hud.director;
            var spike = cam.Footage;
            Assert.IsNotNull(spike, "the footage rides on the monitor");
            Assert.GreaterOrEqual(spike.Cover, 0.999f, "the still covers the window until the first frame is drawn");
            Assert.AreEqual(DirectorFootage.Neutral, spike.StillShown);
            var startCeiling = Time.realtimeSinceStartup + 30f;
            while (!spike.Showing)
            {
                yield return null;
                Assert.GreaterOrEqual(spike.Cover, 0.999f, "never a blank window while the video starts: " + spike);
                if (Time.realtimeSinceStartup > startCeiling) Assert.Fail("the video never drew its first frame: " + spike);
            }
            Assert.IsNull(spike.StillShown, "the video replaces the still");
            StringAssert.StartsWith("idle", spike.Playing, "he starts on an idle variant");

            // A combo: the joy clip comes forward, then idle again, and the lens is never left uncovered on the way.
            DirectorCut.Main.Raise(DirectorEvent.Combo, now);
            var seen = new System.Collections.Generic.List<string>();
            var end = Time.realtimeSinceStartup + 30f;
            var leftJoy = false;
            var blends = 0;
            while (Time.realtimeSinceStartup < end && !leftJoy)
            {
                yield return null;
                Assert.GreaterOrEqual(spike.Cover, 0.999f, "no blank or see-through frame while clips change");
                if (spike.Blending) blends++;
                if (seen.Count == 0 || seen[seen.Count - 1] != spike.Playing) seen.Add(spike.Playing);
                leftJoy = seen.Contains("joy") && spike.Playing != "joy";
            }
            Assert.Contains("joy", seen, "a combo plays the joy clip: " + spike);
            Assert.Greater(blends, 2, "each change is a crossfade over several frames, never a cut");
            StringAssert.StartsWith("idle", spike.Playing, "then an idle variant takes over: " + string.Join(" > ", seen));
        }

        [UnityTest]
        public IEnumerator OnlyBigMoments_PlayAClip_AndClipsRestBetween()
        {
            flow.StartLevel(3);
            yield return null;
            var cam = controller.hud.director;
            var spike = cam.Footage;
            yield return Until(() => spike.Showing);
            Assert.IsTrue(spike.Showing, spike.ToString());
            StringAssert.StartsWith("idle", spike.Playing);

            // Waits in real seconds: the runner's frames are much shorter than a clip's start and a crossfade.
            // (An ordinary move raises nothing at all: DirectorCutTests.)
            now += 2f;
            DirectorCut.Main.Raise(DirectorEvent.Combo, now);
            yield return Until(() => spike.Playing == "joy");
            Assert.AreEqual("joy", spike.Playing, "a combo plays the laugh: " + spike);
            yield return Until(() => spike.Playing != "joy" && !spike.Blending);

            now += DirectorReactions.JoyRest - 5f;
            DirectorCut.Main.Raise(DirectorEvent.BigCombo, now); // the biggest moment: no gap, but the laugh rests
            yield return Until(() => spike.Playing == "joy", 3f); // a laugh would start within this
            Assert.AreNotEqual("joy", spike.Playing, "the next big moment inside the rest gets no second laugh: " + spike);
        }

        [UnityTest]
        public IEnumerator AMissedStart_IsAskedAgain_UntilItRuns()
        {
            // As a first VideoPlayer on a busy device: it gets ready but does not run, more times than a few.
            DirectorFootage.MissedStarts = 4;
            flow.StartLevel(3);
            var spike = controller.hud.director.Footage;
            var ceiling = Time.realtimeSinceStartup + 30f;
            while (!spike.Showing && Time.realtimeSinceStartup < ceiling)
            {
                yield return null;
                Assert.GreaterOrEqual(spike.Cover, 0.999f, "the still covers the wait: " + spike);
            }
            Assert.IsTrue(spike.Showing, "the video comes in the end, it is never given up: " + spike);
            Assert.GreaterOrEqual(spike.Restarts, 4, "each missed start was asked again");
        }

        [UnityTest]
        public IEnumerator ReducedMotion_ShowsAStill_OfWhatTheCutChose()
        {
            MotionSettings.ReducedMotion = true;
            flow.StartLevel(3);
            yield return null;
            var cam = controller.hud.director;
            var spike = cam.Footage;
            for (var i = 0; i < 30; i++) yield return null;
            Assert.IsFalse(spike.Showing, "no video under reduced motion");
            Assert.IsFalse(cam.GetComponentsInChildren<UnityEngine.Video.VideoPlayer>().Any(p => p.isPlaying), "no clip plays");
            Assert.AreEqual(DirectorFootage.Neutral, spike.StillShown, "he looks down at the board, still");
            Assert.GreaterOrEqual(spike.Cover, 0.999f);

            DirectorCut.Main.Raise(DirectorEvent.Combo, now);
            yield return null;
            Assert.AreEqual("joy", spike.StillShown, "the cut's laugh, as a still");
            now += DirectorReactions.For(DirectorEvent.Combo).Hold + 0.1f;
            yield return null;
            Assert.AreEqual(DirectorFootage.Neutral, spike.StillShown, "and back to watching");
            Assert.IsFalse(cam.GetComponentsInChildren<UnityEngine.Video.VideoPlayer>().Any(p => p.isPlaying));
        }

        [UnityTest]
        public IEnumerator WithoutTheClips_HeIsHidden()
        {
            flow.StartLevel(3);
            yield return null;
            var cam = controller.hud.director;
            Assert.IsTrue(cam.gameObject.activeSelf);
            DirectorFootage.Load = _ => null;
            cam.Show();
            Assert.IsFalse(cam.gameObject.activeSelf, "no clips, no director (no stand-in)");
            yield return null;
        }
    }
}
