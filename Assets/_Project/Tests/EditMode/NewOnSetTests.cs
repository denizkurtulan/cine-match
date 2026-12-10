using Match3.Core;
using Match3.Game;
using NUnit.Framework;
using UnityEditor;

namespace Match3.Tests
{
    public class NewOnSetTests
    {
        private bool powersDefault;
        [SetUp] public void SetUp() { Tutorial.Reset(); powersDefault = GameController.PowersOn; }
        [TearDown] public void TearDown() { Tutorial.Reset(); GameController.PowersOn = powersDefault; }

        private static LevelCatalog Catalog => AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/_Project/Levels/LevelCatalog.asset");

        [Test]
        public void Features_AreFoundInTheLayout()
        {
            var data = new LevelData("t", 4, 2, "_~ 1 _# Q\n_! S _ g", 4, 10, new[] { new Goal(GoalType.CutTape, 1) }, 1);
            // Gels and sandbags are in the rules but on no level yet: they have no card (level-plan.md §1.1).
            CollectionAssert.AreEqual(new[] { NewOnSet.Cardboard, NewOnSet.Dark, NewOnSet.Curtain, NewOnSet.Tape, NewOnSet.Props },
                NewOnSet.In(data, 0));
            CollectionAssert.Contains(NewOnSet.In(data, 1), NewOnSet.Machine);
        }

        [Test]
        public void EachFeature_IsIntroducedOnce_AtTheFirstLevelThatHasIt()
        {
            GameController.PowersOn = true; // with the power bar, the machine is one of the features
            var introducedAt = new System.Collections.Generic.Dictionary<string, int>();
            var levels = Catalog.levels;
            for (var i = 0; i < levels.Count; i++)
            {
                var f = NewOnSet.FirstUnseen(levels[i]);
                while (f != null)
                {
                    introducedAt[f.Key] = i + 1;
                    Tutorial.MarkSeen(f.Key);
                    f = NewOnSet.FirstUnseen(levels[i]);
                }
            }
            // The demo's order (docs/design/level-plan.md).
            Assert.AreEqual(5, introducedAt["cardboard"], "cardboard arrives with the first Premiere");
            Assert.AreEqual(6, introducedAt["dark"], "the unlit stage at level 6");
            Assert.AreEqual(7, introducedAt["machine"], "the popcorn machine at level 7");
            Assert.AreEqual(8, introducedAt["curtain"], "curtains at level 8");
            Assert.AreEqual(11, introducedAt["tape"], "film tape at level 11");
            Assert.AreEqual(13, introducedAt["props"], "lost props at level 13");
            Assert.AreEqual(NewOnSet.All.Count, introducedAt.Count, "every feature appears somewhere");
        }

        [Test]
        public void PowerBarOff_TheMachineIsNeverIntroduced()
        {
            GameController.PowersOn = false;
            foreach (var level in Catalog.levels)
            {
                for (var f = NewOnSet.FirstUnseen(level); f != null; f = NewOnSet.FirstUnseen(level))
                {
                    Assert.AreNotSame(NewOnSet.Machine, f, level.levelName + " introduces the hidden machine");
                    Tutorial.MarkSeen(f.Key);
                }
            }
        }

        [Test]
        public void Guide_OnlyOnTheFirstLevels_AndOnlyOnce()
        {
            Assert.IsTrue(Tutorial.ShouldGuide(0));
            Assert.IsFalse(Tutorial.ShouldGuide(Tutorial.GuidedLevels));
            Tutorial.Guided(0);
            Assert.IsFalse(Tutorial.ShouldGuide(0));
            Assert.IsTrue(Tutorial.ShouldGuide(1));
        }
    }
}
