using System.Collections;
using System.Collections.Generic;
using Match3.Game;
using Match3.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Match3.PlayTests
{
    /// <summary>During a level the director is only on his monitor: never a full-body figure on the tip, the cards or the result.</summary>
    public class DirectorInLevelTests
    {
        private GameController controller;
        private AppFlow flow;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            MotionSettings.ReducedMotion = false;
            Tutorial.Reset();
            Voice.On = false;
            SceneManager.LoadScene("Main");
            yield return null;
            controller = Object.FindFirstObjectByType<GameController>();
            flow = Object.FindFirstObjectByType<AppFlow>();
        }

        [TearDown]
        public void TearDown()
        {
            Tutorial.Reset();
            Voice.On = true;
        }

        /// <summary>Images on screen showing one of the full-body director poses.</summary>
        private static List<string> FullBodyOnScreen()
        {
            var poses = new HashSet<Sprite>();
            foreach (DirectorPose p in System.Enum.GetValues(typeof(DirectorPose)))
            {
                var s = PlaceholderArt.Director(p);
                if (s != null) poses.Add(s);
            }
            var found = new List<string>();
            foreach (var img in Object.FindObjectsByType<Image>(FindObjectsSortMode.None))
                if (img.isActiveAndEnabled && img.sprite != null && poses.Contains(img.sprite))
                    found.Add(img.transform.parent.name + "/" + img.name);
            return found;
        }

        /// <summary>Lets panels finish opening and closing (the home screen leaves on its spring): up to 3 s, sooner once no
        /// full-body figure is left.</summary>
        private static IEnumerator Settle()
        {
            for (var i = 0; i < 30; i++) yield return null;
            var end = Time.realtimeSinceStartup + 3f;
            while (FullBodyOnScreen().Count > 0 && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator TheTip_IsHisBubble_HeLooksUpFromTheMonitor()
        {
            foreach (var f in NewOnSet.All) Tutorial.MarkSeen(f.Key);
            flow.StartLevel(0);
            yield return null;
            Assert.IsTrue(controller.guide.IsOpen, "level 1 is guided");
            Assert.AreEqual(DirectorEvent.Tip, DirectorCut.Main.Current?.Event, "the tip is his reaction now");
            Assert.IsTrue(DirectorCut.Main.Current.AtPlayer, "he looks up at the player as he gives it");
            yield return Settle();
            Assert.IsEmpty(FullBodyOnScreen(), "no full-body director beside the tip");
            Assert.IsTrue(controller.hud.director.gameObject.activeInHierarchy, "he is on his monitor");
        }

        [UnityTest]
        public IEnumerator TheNewOnSetCard_AndTheResult_HaveNoFullBodyDirector()
        {
            for (var i = 0; i < Tutorial.GuidedLevels; i++) Tutorial.Guided(i);
            var shown = 0;
            for (var i = 0; i < flow.catalog.levels.Count && shown == 0; i++)
            {
                if (NewOnSet.FirstUnseen(flow.catalog.levels[i]) == null) continue;
                flow.StartLevel(i);
                yield return Settle();
                if (!flow.newOnSet.IsOpen) continue;
                shown++;
                Assert.IsEmpty(FullBodyOnScreen(), "no full-body director on the New on set card");
            }
            Assert.Greater(shown, 0, "some level opens a New on set card");

            foreach (var f in NewOnSet.All) Tutorial.MarkSeen(f.Key);
            flow.StartLevel(3);
            yield return null;
            flow.LevelEnded(true);
            yield return Settle();
            Assert.IsEmpty(FullBodyOnScreen(), "none on a win");
            flow.StartLevel(3);
            yield return null;
            flow.LevelEnded(false);
            yield return Settle();
            Assert.IsEmpty(FullBodyOnScreen(), "none on a loss");
        }

        [UnityTest]
        public IEnumerator TheHomeScreen_KeepsHisFullBodyFigure()
        {
            flow.ShowHome();
            for (var i = 0; i < 30; i++) yield return null;
            Assert.IsNotEmpty(FullBodyOnScreen(), "outside a level he still stands on the home screen");
        }
    }
}
