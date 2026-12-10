using Match3.Game;
using NUnit.Framework;
using UnityEngine;

namespace Match3.Tests
{
    /// <summary>How far the player got, kept on the device: the home screen offers the first level not yet won.</summary>
    public class ProgressTests
    {
        [SetUp, TearDown]
        public void Clean() => Progress.Reset();

        [Test]
        public void Fresh_StartsAtTheFirstLevel()
        {
            Assert.AreEqual(0, Progress.Completed);
            Assert.AreEqual(0, Progress.NextIndex(10));
        }

        [Test]
        public void Winning_OffersTheNextLevel()
        {
            Progress.MarkWon(0);
            Assert.AreEqual(1, Progress.Completed);
            Assert.AreEqual(1, Progress.NextIndex(10));
        }

        [Test]
        public void WinningALaterLevelFromTheList_JumpsAhead_ReplayingNeverGoesBack()
        {
            Progress.MarkWon(5);
            Assert.AreEqual(6, Progress.Completed);
            Progress.MarkWon(2);
            Assert.AreEqual(6, Progress.Completed);
        }

        [Test]
        public void AllLevelsWon_OffersTheLastOne()
        {
            Progress.MarkWon(9);
            Assert.AreEqual(9, Progress.NextIndex(10));
            Assert.AreEqual(0, Progress.NextIndex(0), "no levels: nothing to clamp to");
        }

        [Test]
        public void AllWon_OnlyOnceTheLastLevelIsWon()
        {
            Assert.IsFalse(Progress.AllWon(15));
            Progress.MarkWon(13);
            Assert.IsFalse(Progress.AllWon(15), "one level still to play");
            Progress.MarkWon(14);
            Assert.IsTrue(Progress.AllWon(15));
            Assert.IsFalse(Progress.AllWon(0), "no levels: nothing was won");
        }

        [Test]
        public void Progress_IsKeptOnTheDevice()
        {
            Progress.MarkWon(3);
            Assert.AreEqual(4, PlayerPrefs.GetInt(Progress.Key, 0));
        }
    }
}
