using Match3.Core;
using Match3.Game;
using NUnit.Framework;

namespace Match3.Tests
{
    /// <summary>The director's lasting state (how the level goes) and where he looks; his reactions are the cut's (DirectorCutTests).</summary>
    public class DirectorBrainTests
    {
        private static DirectorBrain Playing(float progress = 0.1f, int movesLeft = 20, int most = 20)
        {
            var b = new DirectorBrain();
            b.Start(0f);
            b.Follow(0f, progress, movesLeft, most, GameState.Playing);
            b.Tick(0f);
            return b;
        }

        [TestCase(0.2f, 20, 30, DirectorMood.Idle)]
        [TestCase(0.65f, 20, 30, DirectorMood.Idle)]       // mostly neutral: good progress alone is no smile
        [TestCase(0.95f, 20, 30, DirectorMood.Idle)]
        [TestCase(0.8f, 4, 30, DirectorMood.Excited)]
        [TestCase(0.3f, 4, 30, DirectorMood.Worried)]
        [TestCase(0.3f, 7, 30, DirectorMood.Worried)]
        [TestCase(0.6f, 7, 30, DirectorMood.Idle)]
        public void RestingFace_FollowsGoalsAndMoves(float progress, int left, int most, DirectorMood expected)
        {
            Assert.AreEqual(expected, DirectorBrain.Resting(progress, left, most));
        }

        [Test]
        public void StartsWatchingTheBoard_NotThePlayer()
        {
            var b = Playing();
            Assert.AreEqual(DirectorMood.Idle, b.Mood);
            Assert.IsFalse(b.AtPlayer);
            Assert.AreEqual(0f, b.LookX);
            Assert.AreEqual(0f, b.LookY);
        }

        [Test]
        public void AMove_IsLookedAt_ThenHeLooksBackToTheMiddle()
        {
            var b = Playing();
            b.Moved(1f, -0.8f, 0.5f);
            b.Tick(1.1f);
            Assert.AreEqual(-0.8f, b.LookX, 1e-4);
            Assert.AreEqual(0.5f, b.LookY, 1e-4);
            Assert.IsFalse(b.AtPlayer, "a plain move is watched on the board");
            b.Tick(1f + DirectorBrain.LookHold + 0.01f);
            Assert.AreEqual(0f, b.LookX);
            Assert.AreEqual(0f, b.LookY);
        }

        [TestCase("idle_a", 0.0, 0.0)]     // starting now lands in its opening pose
        [TestCase("idle_a", 6.0, 0.76)]    // waits for the shared pose near its end
        [TestCase("idle_a", 3.0, -1.0)]    // far from it: cut in with the quick crossfade
        [TestCase("idle_c", 5.2, 0.0)]
        [TestCase("idle_b", 5.5, 1.09)]
        [TestCase("joy", 1.0, -1.0)]       // only idle clips are measured
        public void AReaction_WaitsForTheSharedPose_OnlyWhenItIsNear(string clip, double time, double expected)
        {
            Assert.AreEqual(expected, DirectorFootage.HandOverDelay(clip, time), 1e-6);
        }

        [Test]
        public void ALongWait_MakesHimImpatient_AndAMoveCalmsHim()
        {
            Assert.GreaterOrEqual(DirectorBrain.ImpatientAfter, 10f, "only after a long wait (the hint hand comes first)");
            var b = Playing();
            b.Tick(DirectorBrain.ImpatientAfter - 0.1f);
            Assert.AreEqual(DirectorMood.Idle, b.Mood);
            b.Tick(DirectorBrain.ImpatientAfter + 0.1f);
            Assert.AreEqual(DirectorMood.Impatient, b.Mood);
            Assert.IsTrue(b.AtPlayer, "he looks up at the player");
            b.Moved(DirectorBrain.ImpatientAfter + 1f, 0f, 0f);
            b.Tick(DirectorBrain.ImpatientAfter + 1.1f);
            Assert.AreEqual(DirectorMood.Idle, b.Mood);
            Assert.IsFalse(b.AtPlayer);
        }

        [Test]
        public void EnteringTheLastMoves_HeGlancesAtThePlayer()
        {
            var b = Playing(0.2f, 6, 20);
            Assert.IsFalse(b.AtPlayer);
            b.Moved(1f, 0f, 0f);
            b.Follow(1.5f, 0.2f, 5, 20, GameState.Playing);
            b.Tick(1.6f);
            Assert.AreEqual(DirectorMood.Worried, b.Mood, "far from the goals with few moves left");
            Assert.IsTrue(b.AtPlayer);
            b.Tick(1.5f + DirectorBrain.LookHold + 0.01f);
            Assert.AreEqual(DirectorMood.Worried, b.Mood, "the face stays");
            Assert.IsFalse(b.AtPlayer, "the look is brief");

            var near = Playing(0.6f, 6, 20);
            near.Follow(1f, 0.8f, 5, 20, GameState.Playing);
            near.Tick(1.1f);
            Assert.AreEqual(DirectorMood.Excited, near.Mood, "close to the goals in the last moves");
        }

        [Test]
        public void AWin_IsCheered_ALoss_IsSorryThenEncouraging()
        {
            var won = Playing();
            won.Follow(2f, 1f, 3, 20, GameState.Won);
            won.Tick(2.1f);
            Assert.AreEqual(DirectorMood.Cheer, won.Mood);
            Assert.IsTrue(won.AtPlayer);

            var lost = Playing();
            lost.Follow(2f, 0.4f, 0, 20, GameState.Lost);
            lost.Tick(2.1f);
            Assert.AreEqual(DirectorMood.Sad, lost.Mood);
            lost.Tick(2f + DirectorBrain.EncourageAfter + 0.01f);
            Assert.AreEqual(DirectorMood.Encourage, lost.Mood);
            Assert.IsTrue(lost.AtPlayer);
        }

        [Test]
        public void PlayingOn_AfterALoss_GoesBackToWatching()
        {
            var b = Playing();
            b.Follow(2f, 0.4f, 0, 20, GameState.Lost);
            b.Follow(5f, 0.4f, 5, 20, GameState.Playing);
            b.Tick(5.1f);
            Assert.AreEqual(DirectorMood.Worried, b.Mood);
            b.Tick(5f + DirectorBrain.LookHold + 0.01f);
            Assert.IsFalse(b.AtPlayer);
            b.Tick(5f + DirectorBrain.ImpatientAfter - 0.5f);
            Assert.AreNotEqual(DirectorMood.Impatient, b.Mood, "the wait counts from playing on, not from the last move");
        }
    }
}
