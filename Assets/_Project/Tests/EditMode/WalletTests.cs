using System;
using Match3.Core;
using Match3.Game;
using NUnit.Framework;

namespace Match3.Tests
{
    public class WalletTests
    {
        private DateTime now;

        [SetUp]
        public void SetUp()
        {
            now = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);
            Wallet.Clock = () => now;
            Wallet.Reset();
            BoosterBag.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            Wallet.Reset();
            BoosterBag.Reset();
            Wallet.Clock = () => DateTime.UtcNow;
        }

        [Test]
        public void NewPlayer_HasStartingCoins_AndFullLives()
        {
            Assert.AreEqual(Wallet.StartCoins, Wallet.Coins);
            Assert.AreEqual(Wallet.MaxLives, Wallet.Lives);
            Assert.AreEqual(TimeSpan.Zero, Wallet.NextLifeIn);
        }

        [Test]
        public void Spend_RefusesWhatIsNotThere()
        {
            Assert.IsTrue(Wallet.Spend(150));
            Assert.AreEqual(50, Wallet.Coins);
            Assert.IsFalse(Wallet.Spend(60), "only 50 left");
            Assert.AreEqual(50, Wallet.Coins, "a refused spend takes nothing");
            Assert.IsFalse(Wallet.Spend(-5));
        }

        [Test]
        public void LostLife_ComesBackAfterHalfAnHour_EvenWhileClosed()
        {
            Wallet.LoseLife();
            Wallet.LoseLife();
            Assert.AreEqual(3, Wallet.Lives);
            now += TimeSpan.FromMinutes(29);
            Assert.AreEqual(3, Wallet.Lives);
            Assert.AreEqual(TimeSpan.FromMinutes(1), Wallet.NextLifeIn);
            now += TimeSpan.FromMinutes(1);
            Assert.AreEqual(4, Wallet.Lives, "one back after 30 minutes");
            now += TimeSpan.FromHours(5);
            Assert.AreEqual(Wallet.MaxLives, Wallet.Lives, "never more than full");
        }

        [Test]
        public void NoLives_CannotGoBelowZero_RefillCostsCoins()
        {
            for (var i = 0; i < 7; i++) Wallet.LoseLife();
            Assert.AreEqual(0, Wallet.Lives);
            Assert.IsTrue(Wallet.Refill());
            Assert.AreEqual(Wallet.MaxLives, Wallet.Lives);
            Assert.AreEqual(Wallet.StartCoins - Wallet.RefillCost, Wallet.Coins);
            Assert.IsFalse(Wallet.Refill(), "nothing to refill when full");
        }

        [Test]
        public void Boosters_StartWithThree_TakeAndBuy()
        {
            Assert.AreEqual(BoosterBag.StartCount, BoosterBag.Count(BoosterKind.BoomMic));
            for (var i = 0; i < BoosterBag.StartCount; i++) Assert.IsTrue(BoosterBag.Take(BoosterKind.BoomMic));
            Assert.IsFalse(BoosterBag.Take(BoosterKind.BoomMic), "none left");
            Assert.IsTrue(BoosterBag.Buy(BoosterKind.BoomMic));
            Assert.AreEqual(1, BoosterBag.Count(BoosterKind.BoomMic));
            Assert.AreEqual(Wallet.StartCoins - Wallet.BoosterCost, Wallet.Coins);
            Assert.AreEqual(BoosterBag.StartCount, BoosterBag.Count(BoosterKind.Reshoot), "each booster counts on its own");
        }
    }
}
