using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    /// <summary>In-level boosters: free hits on one cell, a row or a column, and a free reshuffle.</summary>
    public class BoosterTests
    {
        private static readonly Goal Never = new Goal(GoalType.CollectColor, 999, PieceColor.Purple);
        private static readonly BoosterKind[] Targeted = { BoosterKind.ClapperSnap, BoosterKind.BoomMic, BoosterKind.CameraDolly };

        private static Match3Game Game(string layout, int moves = 10, uint seed = 1, params Goal[] goals) =>
            new Match3Game(BoardText.Parse(layout), goals.Length > 0 ? goals : new[] { Never }, moves,
                new RandomPieceSource(new SeededRandom(7), 5), new SeededRandom(seed), machines: 1);

        private static List<BoardEvent> FirstStep(MoveResult r) => r.Events.Take(r.Events.ToList().FindIndex(e => e is StepEnd)).ToList();

        private static void AssertSettled(Board b)
        {
            Assert.AreEqual(0, MatchFinder.Find(b).Count, "matches at rest");
            foreach (var p in b.AllPositions())
                if (b[p].IsPlayable) Assert.IsNotNull(b[p].Piece, $"empty cell {p}");
        }

        [Test]
        public void Enums_AreAppended_SoStoredValuesKeepTheirMeaning()
        {
            CollectionAssert.AreEqual(new[] { "ClapperSnap", "BoomMic", "CameraDolly", "Reshoot" }, System.Enum.GetNames(typeof(BoosterKind)));
            CollectionAssert.AreEqual(new[] { "Match", "Special", "Combo", "External", "Bonus", "Booster" }, System.Enum.GetNames(typeof(ClearCause)));
        }

        [Test]
        public void BoosterUsed_ToString_NamesKindAndCell()
        {
            Assert.AreEqual("BoosterUsed BoomMic (1,2) area=2",
                new BoosterUsed(BoosterKind.BoomMic, P(1, 2), new[] { P(0, 2), P(1, 2) }).ToString());
        }

        [Test]
        public void ClapperSnap_HitsExactlyThatCell_WithoutSpendingAMove()
        {
            var g = Game(Filled(6, 6));
            var hit = g.Board[P(2, 3)].Piece;
            var r = g.UseBooster(BoosterKind.ClapperSnap, P(2, 3));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(10, g.MovesLeft);
            var used = (BoosterUsed)r.Events[0];
            Assert.AreEqual(BoosterKind.ClapperSnap, used.Kind);
            Assert.AreEqual(P(2, 3), used.At);
            CollectionAssert.AreEqual(new[] { P(2, 3) }, used.Area);
            var step = FirstStep(r);
            var cleared = step.OfType<PieceCleared>().Single();
            Assert.AreEqual(hit.Id, cleared.PieceId);
            Assert.AreEqual(P(2, 3), cleared.At);
            Assert.AreEqual(ClearCause.Booster, cleared.Cause);
            Assert.AreEqual(2, step.Count, "BoosterUsed and the one hit");
            Assert.IsTrue(r.Events.OfType<PieceSpawned>().Any(), "the hole is refilled");
            AssertSettled(g.Board);
        }

        [Test]
        public void BoomMic_HitsEveryCellOfTheRow()
        {
            var g = Game(Filled(6, 6));
            var r = g.UseBooster(BoosterKind.BoomMic, P(4, 2));
            Assert.IsTrue(r.Accepted);
            var row = Enumerable.Range(0, 6).Select(x => P(x, 2)).ToList();
            var used = (BoosterUsed)r.Events[0];
            Assert.AreEqual(P(4, 2), used.At);
            CollectionAssert.AreEqual(row, used.Area);
            var cleared = FirstStep(r).OfType<PieceCleared>().ToList();
            CollectionAssert.AreEqual(row, cleared.Select(c => c.At));
            Assert.IsTrue(cleared.All(c => c.Cause == ClearCause.Booster));
            Assert.AreEqual(10, g.MovesLeft);
            AssertSettled(g.Board);
        }

        [Test]
        public void CameraDolly_HitsEveryCellOfTheColumn()
        {
            var g = Game(Filled(6, 6));
            var r = g.UseBooster(BoosterKind.CameraDolly, P(4, 2));
            Assert.IsTrue(r.Accepted);
            var column = Enumerable.Range(0, 6).Select(y => P(4, y)).ToList();
            CollectionAssert.AreEqual(column, ((BoosterUsed)r.Events[0]).Area);
            var cleared = FirstStep(r).OfType<PieceCleared>().ToList();
            CollectionAssert.AreEqual(column, cleared.Select(c => c.At));
            Assert.IsTrue(cleared.All(c => c.Cause == ClearCause.Booster));
            Assert.AreEqual(10, g.MovesLeft);
            AssertSettled(g.Board);
        }

        [Test]
        public void RowAndColumn_SkipGaps()
        {
            var g = Game("R Y B\n. G P\nB P Y");
            CollectionAssert.AreEqual(new[] { P(1, 1), P(2, 1) }, ((BoosterUsed)g.UseBooster(BoosterKind.BoomMic, P(2, 1)).Events[0]).Area);
            g = Game("R Y B\n. G P\nB P Y");
            CollectionAssert.AreEqual(new[] { P(0, 0), P(0, 2) }, ((BoosterUsed)g.UseBooster(BoosterKind.CameraDolly, P(0, 2)).Events[0]).Area);
        }

        [Test]
        public void Hit_BreaksOneCardboardLayer_OpensACurtain_AndFiresASpecial()
        {
            var g = Game("R Y B G\nG 2 P# R\nB P H B\nY B R P");
            var covered = g.Board[P(2, 2)].Piece;
            var step = FirstStep(g.UseBooster(BoosterKind.ClapperSnap, P(1, 2)));
            Assert.AreEqual("CardboardDamaged (1,2) 1", step.Last().ToString());
            Assert.AreEqual(2, step.Count);

            step = FirstStep(g.UseBooster(BoosterKind.ClapperSnap, P(2, 2)));
            Assert.AreEqual("CurtainOpened (2,2)", step.Last().ToString());
            Assert.AreEqual(2, step.Count);
            Assert.AreSame(covered, g.Board[P(2, 2)].Piece, "the piece under the curtain stays");

            var r = g.UseBooster(BoosterKind.ClapperSnap, P(2, 1));
            var fired = r.Events.OfType<SpecialActivated>().First();
            Assert.AreEqual(P(2, 1), fired.At);
            Assert.IsTrue(r.Events.OfType<PieceCleared>().Any(c => c.Cause == ClearCause.Special), "the spotlight clears its row as usual");
        }

        [Test]
        public void Targeted_OffTheBoardOrOnAGap_Rejected_NothingChanges()
        {
            const string layout = "R Y B\n. G P\nB P Y";
            foreach (var kind in Targeted)
            foreach (var at in new[] { P(0, 1), P(-1, 0), P(3, 0), P(0, 3), P(1, -1) })
            {
                var g = Game(layout);
                var r = g.UseBooster(kind, at);
                Assert.IsFalse(r.Accepted, $"{kind} {at}");
                Assert.AreEqual(0, r.Events.Count, $"{kind} {at}");
                Assert.AreEqual(layout, BoardText.Format(g.Board), $"{kind} {at}");
                Assert.AreEqual(10, g.MovesLeft);
            }
        }

        [Test]
        public void AnyBooster_WhenTheGameIsOver_Rejected()
        {
            foreach (BoosterKind kind in System.Enum.GetValues(typeof(BoosterKind)))
            {
                var g = Game(Filled(6, 6), goals: new Goal(GoalType.CollectColor, 1, PieceColor.Red));
                g.ClearCells(new[] { P(0, 0) }); // red: wins
                Assert.AreEqual(GameState.Won, g.State, "precondition");
                var board = BoardText.Format(g.Board);
                var r = g.UseBooster(kind, P(2, 2));
                Assert.IsFalse(r.Accepted, kind.ToString());
                Assert.AreEqual(0, r.Events.Count, kind.ToString());
                Assert.AreEqual(board, BoardText.Format(g.Board), kind.ToString());
            }
        }

        [Test]
        public void Booster_CountsTowardGoals_AndCanWin()
        {
            var g = Game(Filled(6, 6), moves: 5, goals: new Goal(GoalType.CollectColor, 1, PieceColor.Red));
            var r = g.UseBooster(BoosterKind.ClapperSnap, P(0, 0)); // red in Filled
            Assert.AreEqual(GameState.Won, g.State);
            Assert.IsTrue(r.Events.OfType<GameEnded>().Single().Won);
            Assert.AreEqual("GoalProgressed 0 0", r.Events[2].ToString(), "right after the hit");
        }

        [Test]
        public void Booster_NeverLosesTheGame()
        {
            foreach (BoosterKind kind in System.Enum.GetValues(typeof(BoosterKind)))
            {
                var g = Game(Filled(6, 6), moves: 1);
                var r = g.UseBooster(kind, P(2, 2));
                Assert.IsTrue(r.Accepted, kind.ToString());
                Assert.AreEqual(GameState.Playing, g.State, kind.ToString());
                Assert.AreEqual(1, g.MovesLeft, kind.ToString());
                Assert.IsFalse(r.Events.OfType<GameEnded>().Any(), kind.ToString());
            }
        }

        // ---- Reshoot ----

        private static string ColorBag(Board b) =>
            string.Concat(b.AllPositions().Where(p => b[p].Piece != null).Select(p => b[p].Piece.Color.ToString()[0]).OrderBy(c => c));

        [Test]
        public void Reshoot_ShufflesTheBoard_IgnoringTheCell()
        {
            foreach (var at in new[] { P(1, 1), P(-5, 99) })
            {
                var g = Game(Filled(6, 6));
                var before = BoardText.Format(g.Board);
                var bag = ColorBag(g.Board);
                var r = g.UseBooster(BoosterKind.Reshoot, at);
                Assert.IsTrue(r.Accepted);
                var used = (BoosterUsed)r.Events[0];
                Assert.AreEqual(BoosterKind.Reshoot, used.Kind);
                Assert.AreEqual(at, used.At);
                Assert.AreEqual(0, used.Area.Count);
                Assert.IsInstanceOf<Shuffled>(r.Events[1]);
                Assert.IsInstanceOf<StepEnd>(r.Events[2]);
                Assert.AreEqual(3, r.Events.Count, "a shuffled board is at rest: nothing follows");
                Assert.AreNotEqual(before, BoardText.Format(g.Board));
                Assert.AreEqual(bag, ColorBag(g.Board), "the same pieces");
                Assert.AreEqual(10, g.MovesLeft);
                AssertSettled(g.Board);
                Assert.IsTrue(MoveFinder.HasAnyMove(g.Board));
            }
        }

        [Test]
        public void Reshoot_WhenNoShuffleIsPossible_Rejected_AndLeavesTheRandomStreamAlone()
        {
            // Four different pieces: no arrangement has a move, so the shuffle fails.
            Match3Game Dead() => new Match3Game(BoardText.Parse("R G\nB Y"), new[] { Never }, 10,
                new RandomPieceSource(new SeededRandom(7), 5), new SeededRandom(4));
            var differs = false;
            for (var k = 0; k < 6; k++)
            {
                var plain = Dead();
                var g = Dead();
                var r = g.UseBooster(BoosterKind.Reshoot, P(0, 0));
                Assert.IsFalse(r.Accepted);
                Assert.AreEqual(0, r.Events.Count);
                Assert.AreEqual("R G\nB Y", BoardText.Format(g.Board));

                // What follows must be what would have happened without the refused booster.
                var cells = new[] { P(k % 2, k / 2 % 2) };
                var expected = string.Join("|", plain.ClearCells(cells).Events);
                Assert.AreEqual(expected, string.Join("|", g.ClearCells(cells).Events), $"k={k}");
                differs |= expected.Contains("PieceConverted") || expected.Contains("Shuffled");
            }
            Assert.IsTrue(differs, "precondition: the follow-up draws from the game's random stream");
        }
    }
}
