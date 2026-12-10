using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    public class ShuffleTests
    {
        private const string Dead = "R G B Y\nB Y R G\nR G B Y\nB Y R G";

        private static string ColorBag(Board b) =>
            string.Concat(b.AllPositions().Where(p => b[p].Piece != null && !b[p].Piece.IsSpecial)
                .Select(p => b[p].Piece.Color.ToString()[0]).OrderBy(c => c));

        [Test]
        public void Shuffle_ProducesMoveAndNoMatches()
        {
            var b = BoardText.Parse(Dead);
            Assert.IsFalse(MoveFinder.HasAnyMove(b), "precondition: board is dead");
            var bag = ColorBag(b);
            var events = new List<BoardEvent>();
            Assert.IsTrue(Shuffler.Shuffle(b, new SeededRandom(1), events));
            Assert.AreEqual(0, MatchFinder.Find(b).Count);
            Assert.IsTrue(MoveFinder.HasAnyMove(b));
            Assert.AreEqual(bag, ColorBag(b), "a permutation keeps the colors");
            Assert.AreEqual(1, events.OfType<Shuffled>().Count());
            Assert.IsInstanceOf<StepEnd>(events.Last());
        }

        [Test]
        public void Shuffle_KeepsSpecialsAndObstacles()
        {
            var b = BoardText.Parse("R G B Y\nB 2 R! G\nR G H Y\nB Y R G");
            Assert.IsTrue(Shuffler.Shuffle(b, new SeededRandom(3), new List<BoardEvent>()));
            Assert.AreEqual(2, b[P(1, 2)].Cardboard);
            Assert.IsTrue(b[P(2, 2)].Dark);
            Assert.AreEqual(SpecialKind.Spotlight, b[P(2, 1)].Piece.Special);
        }

        [Test]
        public void Shuffle_ImpossibleBoard_TerminatesWithinCap()
        {
            var b = BoardText.Parse("R G\nB Y");
            var events = new List<BoardEvent>();
            Assert.IsFalse(Shuffler.Shuffle(b, new SeededRandom(1), events));
            Assert.AreEqual(0, events.Count);
        }

        [Test]
        public void Game_ShuffleImpossible_ConvertsPieceToSpecial()
        {
            var g = new Match3Game(BoardText.Parse("R G\nB Y"),
                new[] { new Goal(GoalType.CollectColor, 999, PieceColor.Purple) }, 10,
                new ScriptedPieceSource("P", ""), new SeededRandom(4));
            var r = g.ClearCells(new[] { P(0, 0) });
            Assert.IsTrue(r.Accepted);
            Assert.IsTrue(r.Events.OfType<PieceConverted>().Any(c => c.Into.IsSpecial), "a dead board with no shuffle must get a special");
            Assert.IsTrue(MoveFinder.HasAnyMove(g.Board));
            Assert.AreEqual(GameState.Playing, g.State);
        }

        [Test]
        public void Shuffle_KeepsPieces_OnGeneratedBoards()
        {
            for (uint s = 1; s <= 30; s++)
            {
                var level = GeneratorTests.Level(GeneratorTests.BigLayout, 5, s);
                var b = BoardGenerator.Create(level, new SeededRandom(s));
                var events = new List<BoardEvent>();
                Assert.IsTrue(Shuffler.Shuffle(b, new SeededRandom(s + 1000), events), $"seed {s}");
                Assert.IsTrue(events.OfType<Shuffled>().Any(), $"seed {s}: pieces should move, not be recreated");
                Assert.IsFalse(events.OfType<PieceConverted>().Any(), $"seed {s}: recolored instead of shuffling");
                Assert.AreEqual(0, MatchFinder.Find(b).Count, $"seed {s}");
                Assert.IsTrue(MoveFinder.HasAnyMove(b), $"seed {s}");
            }
        }

        [Test]
        public void Game_Deadlock_AnnouncesNoMovesBeforeShuffle()
        {
            var g = new Match3Game(BoardText.Parse("R G R\nB R B"),
                new[] { new Goal(GoalType.CollectColor, 999, PieceColor.Purple) }, 10,
                new ScriptedPieceSource("Y", "R", "P"), new SeededRandom(4));
            var events = g.TrySwap(P(1, 0), P(1, 1)).Events.ToList();
            var notice = events.FindIndex(e => e is NoMovesLeft);
            var fix = events.FindIndex(e => e is Shuffled || e is PieceConverted);
            Assert.GreaterOrEqual(notice, 0, "no NoMovesLeft event");
            Assert.Less(notice, fix);
            Assert.IsInstanceOf<StepEnd>(events[notice + 1], "the notice gets its own step");
        }

        [Test]
        public void Game_DeadlockAfterMove_Shuffles()
        {
            var g = new Match3Game(BoardText.Parse("R G R\nB R B"),
                new[] { new Goal(GoalType.CollectColor, 999, PieceColor.Purple) }, 10,
                new ScriptedPieceSource("Y", "R", "P"), new SeededRandom(4));
            var r = g.TrySwap(P(1, 0), P(1, 1));
            Assert.IsTrue(r.Accepted);
            Assert.IsTrue(r.Events.Any(e => e is Shuffled || e is PieceConverted), "dead board was not reshuffled");
            Assert.IsTrue(MoveFinder.HasAnyMove(g.Board));
            Assert.AreEqual(0, MatchFinder.Find(g.Board).Count);
        }
    }
}
