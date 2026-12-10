using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    /// <summary>
    /// Special-piece rules, one test per rule.
    /// </summary>
    public class SpecialRulesTests
    {
        private static readonly Goal Never = new Goal(GoalType.CollectColor, 999, PieceColor.Purple);

        private static Match3Game Game(string layout, int moves = 10, uint seed = 1, params Goal[] goals) =>
            new Match3Game(BoardText.Parse(layout), goals.Length > 0 ? goals : new[] { Never }, moves,
                new RandomPieceSource(new SeededRandom(seed + 100), 5), new SeededRandom(seed));

        // ---- Which match makes which special ----

        [Test]
        public void FourInAColumn_MakesHorizontalSpotlight_AtTheMovedCell()
        {
            // Dragging the red at (1,1) left completes a red column of four at x = 0.
            var g = Game("R G\nR B\nG R\nR B");
            var r = g.TrySwap(P(1, 1), P(0, 1));
            var created = r.Events.OfType<SpecialCreated>().First();
            Assert.AreEqual(P(0, 1), created.At);
            Assert.AreEqual(SpecialKind.Spotlight, created.Piece.Special);
            Assert.AreEqual(LineAxis.Horizontal, created.Piece.Axis, "a vertical four fires across: a row");
        }

        [Test]
        public void TWithAFourLongArm_IsPyro()
        {
            var groups = MatchFinder.Find(BoardText.Parse("R R R\nG R B\nB R G\nY R P"));
            Assert.AreEqual(SpecialKind.Pyro, groups.Single().ResultSpecial);
        }

        [Test]
        public void FiveInALineCrossingAThree_IsClapper()
        {
            var groups = MatchFinder.Find(BoardText.Parse("G B R B G\nB G R G B\nR R R R R"));
            Assert.AreEqual(SpecialKind.Clapper, groups.Single().ResultSpecial);
        }

        // ---- Activation ----

        [Test]
        public void Combo_CostsOneMove_AndIsCentredOnTheMovedCell()
        {
            var g = Game(Filled(7, 7));
            Put(g.Board, P(3, 3), SpecialKind.Spotlight, LineAxis.Horizontal);
            Put(g.Board, P(4, 3), SpecialKind.Spotlight, LineAxis.Vertical);
            var r = g.TrySwap(P(3, 3), P(4, 3));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(9, g.MovesLeft);
            Assert.AreEqual(P(4, 3), r.Events.OfType<ComboActivated>().Single().At);
            var cleared = r.Events.OfType<PieceCleared>().Select(e => e.At).ToList();
            Assert.IsTrue(cleared.Contains(P(4, 0)) && cleared.Contains(P(4, 6)), "the column through the moved cell");
            Assert.IsFalse(cleared.Contains(P(3, 0)), "not the column the piece came from");
        }

        [Test]
        public void ClapperHitByAChain_ClearsTheMostCommonColour()
        {
            var board = BoardText.Parse(Filled(6, 6)); // red is the most common colour
            Put(board, P(0, 0), SpecialKind.Spotlight, LineAxis.Horizontal);
            Put(board, P(3, 0), SpecialKind.Clapper);
            EffectResolver.Activate(Ctx(board), P(0, 0));
            Assert.IsFalse(board.AllPositions().Any(p => board[p].Piece != null && board[p].Piece.IsColored && board[p].Piece.Color == PieceColor.Red));
        }

        // ---- A drone carrying a special flies where that special does the most for the goals ----

        private static Board CardboardBoard(params GridPos[] cardboard)
        {
            var board = BoardText.Parse(Filled(7, 7));
            foreach (var p in cardboard)
            {
                board[p].Piece = null;
                board[p].Cardboard = 1;
            }
            return board;
        }

        [Test]
        public void DroneSpot_FliesToTheLineWithTheMostGoals()
        {
            var row = new[] { P(0, 5), P(2, 5), P(4, 5) };
            for (uint seed = 1; seed <= 20; seed++)
            {
                var board = CardboardBoard(row.Append(P(6, 0)).ToArray());
                Put(board, P(1, 1), SpecialKind.Drone);
                Put(board, P(2, 1), SpecialKind.Spotlight, LineAxis.Horizontal);
                var ctx = Ctx(board, seed, new Goal(GoalType.ClearCardboard, 4));
                ComboResolver.Resolve(ctx, P(1, 1), P(2, 1));
                foreach (var p in row) Assert.AreEqual(0, board[p].Cardboard, $"seed {seed}: {p}");
            }
        }

        [Test]
        public void DronePyro_FliesToTheClusterOfGoals()
        {
            var cluster = new[] { P(5, 5), P(6, 5), P(5, 6), P(6, 6) };
            for (uint seed = 1; seed <= 20; seed++)
            {
                var board = CardboardBoard(cluster.Append(P(0, 6)).ToArray());
                Put(board, P(1, 1), SpecialKind.Drone);
                Put(board, P(2, 1), SpecialKind.Pyro);
                var ctx = Ctx(board, seed, new Goal(GoalType.ClearCardboard, 5));
                ComboResolver.Resolve(ctx, P(1, 1), P(2, 1));
                foreach (var p in cluster) Assert.AreEqual(0, board[p].Cardboard, $"seed {seed}: {p}");
            }
        }

        // ---- End of the level ----

        [Test]
        public void WinBonus_DropsRandomSpecials_NotOnlySpotlights()
        {
            var kinds = new System.Collections.Generic.HashSet<SpecialKind>();
            for (uint seed = 1; seed <= 20; seed++)
            {
                var g = new Match3Game(BoardText.Parse("G R B\nR B R\nB R Y"), new[] { new Goal(GoalType.CollectColor, 3, PieceColor.Red) }, 6,
                    new RandomPieceSource(new SeededRandom(seed + 50), 5), new SeededRandom(seed));
                var r = g.TrySwap(P(1, 1), P(1, 2));
                Assert.AreEqual(GameState.Won, g.State);
                foreach (var c in r.Events.OfType<PieceConverted>()) kinds.Add(c.Into.Special);
            }
            CollectionAssert.IsSubsetOf(kinds, new[] { SpecialKind.Spotlight, SpecialKind.Pyro, SpecialKind.Drone });
            Assert.AreEqual(3, kinds.Count, "every kind of the bonus shows up in 20 games");
        }
    }
}
