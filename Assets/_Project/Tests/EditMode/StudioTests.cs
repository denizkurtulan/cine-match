using Match3.Game;
using NUnit.Framework;

namespace Match3.Tests
{
    /// <summary>The studio meta game: stars from levels build the studio's tasks, in order, area by area.</summary>
    public class StudioTests
    {
        [SetUp, TearDown]
        public void Clean()
        {
            Progress.Reset();
            Studio.Reset();
        }

        private static void Win(int levels)
        {
            for (var i = 0; i < levels; i++) Progress.MarkWon(i);
        }

        [Test]
        public void Fresh_NoStars_NothingToBuild_FirstArea()
        {
            Assert.AreEqual(0, Studio.Stars);
            Assert.IsFalse(Studio.CanBuild);
            Assert.AreEqual("Backlot", Studio.CurrentArea.Name);
            Assert.AreEqual(Studio.Areas[0].Tasks[0], Studio.NextTask);
        }

        [Test]
        public void EveryFirstWin_EarnsAStar_BuildingSpendsThem()
        {
            Win(4);
            Assert.AreEqual(4, Studio.Stars);
            Assert.IsTrue(Studio.Build(), "the sign costs 1 star");
            Assert.IsTrue(Studio.Build(), "the spotlights cost 1");
            Assert.IsTrue(Studio.Build(), "the carpet costs 1");
            Assert.AreEqual(1, Studio.Stars);
            Assert.IsFalse(Studio.Build(), "the crane costs 2: not enough stars");
            Assert.AreEqual(3, Studio.TasksBuilt);
            Assert.AreEqual(3, Studio.BuiltInArea);
        }

        [Test]
        public void FinishingAnArea_MovesOnToTheNext()
        {
            Win(10);
            for (var i = 0; i < Studio.Areas[0].Tasks.Count; i++) Assert.IsTrue(Studio.Build());
            Assert.AreEqual("Sound Stage", Studio.CurrentArea.Name);
            Assert.AreEqual(0, Studio.BuiltInArea);
            Assert.AreEqual(10 - 7, Studio.Stars, "the backlot costs 1+1+1+2+2 = 7 stars");
        }

        [Test]
        public void TheDemosFifteenStars_BuildBothPaintedAreas_Exactly()
        {
            Win(15);
            while (Studio.Build()) { }
            Assert.AreEqual(Studio.Areas[0].Tasks.Count + Studio.Areas[1].Tasks.Count, Studio.TasksBuilt, "backlot and sound stage built");
            Assert.AreEqual(0, Studio.Stars, "no star left over");
            Assert.AreEqual("Costume Department", Studio.CurrentArea.Name);

            Progress.Reset();
            Studio.Reset();
            Win(14);
            while (Studio.Build()) { }
            Assert.AreEqual(Studio.Areas[0].Tasks.Count + Studio.Areas[1].Tasks.Count - 1, Studio.TasksBuilt, "one level short: the last task waits");
        }

        [Test]
        public void TheWholeStudioBuilt_HasNoNextTask()
        {
            Win(400);
            while (Studio.Build()) { }
            Assert.IsNull(Studio.NextTask);
            Assert.IsFalse(Studio.CanBuild);
            Assert.AreEqual(Studio.Areas.Count - 1, Studio.AreaIndex);
        }
    }
}
