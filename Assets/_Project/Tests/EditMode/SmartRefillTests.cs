using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    public class SmartRefillTests
    {
        private static readonly Goal[] Never = { new Goal(GoalType.CollectColor, 999, PieceColor.Purple) };

        // After the swap the bottom row is "B G B" and the top row refills: only some refills leave a move.
        private static MoveResult Play(uint seed, bool smartRefill)
        {
            var g = new Match3Game(BoardText.Parse("R G R\nB R B"), Never, 10,
                new RandomPieceSource(new SeededRandom(seed), 5), new SeededRandom(seed + 500), smartRefill);
            var r = g.TrySwap(P(1, 0), P(1, 1));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(0, MatchFinder.Find(g.Board).Count, $"seed {seed}: board not stable");
            Assert.IsTrue(MoveFinder.HasAnyMove(g.Board), $"seed {seed}: no move");
            return r;
        }

        [Test]
        public void SmartRefill_LeavesAMove_WithoutShuffling()
        {
            for (uint s = 1; s <= 30; s++)
                Assert.IsFalse(Play(s, true).Events.Any(e => e is NoMovesLeft), $"seed {s}: refill left a dead board");
        }

        [Test]
        public void WithoutSmartRefill_DeadBoardsHappen()
        {
            // Guards the test above: the same setup does produce dead boards when refill is plain random.
            Assert.IsTrue(Enumerable.Range(1, 30).Any(s => Play((uint)s, false).Events.Any(e => e is NoMovesLeft)));
        }

        [Test]
        public void SmartRefill_RerolledPieces_MatchTheirEvents()
        {
            for (uint s = 1; s <= 30; s++)
            {
                var g = new Match3Game(BoardText.Parse("R G R\nB R B"), Never, 10,
                    new RandomPieceSource(new SeededRandom(s), 5), new SeededRandom(s + 500), true);
                var r = g.TrySwap(P(1, 0), P(1, 1));
                foreach (var spawn in r.Events.OfType<PieceSpawned>().GroupBy(e => e.Path[e.Path.Count - 1]).Select(grp => grp.Last()))
                {
                    var at = spawn.Path[spawn.Path.Count - 1];
                    Assert.AreSame(spawn.Piece, g.Board[at].Piece, $"seed {s}: the view would draw a different piece at {at}");
                }
            }
        }

        [Test]
        public void FromLevel_RefillsAtRandom()
        {
            // The pieces that fall in are not re-rolled to leave a move: a dead board is shuffled instead.
            var level = GeneratorTests.Level("_ _ _\n_ _ _\n_ _ _\n_ _ _", 5, 3, 30);
            var g = Match3Game.FromLevel(level);
            Assert.IsFalse(g.SmartRefill);
        }
    }
}
