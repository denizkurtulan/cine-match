using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    public class ComboTests
    {
        private static Board Combo(int w, int h, GridPos a, SpecialKind ka, GridPos b, SpecialKind kb, out HitContext ctx,
            LineAxis axisA = LineAxis.Horizontal, LineAxis axisB = LineAxis.Vertical, params Goal[] goals)
        {
            var board = BoardText.Parse(Filled(w, h));
            Put(board, a, ka, axisA);
            Put(board, b, kb, axisB);
            ctx = Ctx(board, 1, goals);
            ComboResolver.Resolve(ctx, a, b);
            return board;
        }

        [Test]
        public void SpotSpot_Cross()
        {
            var b = Combo(7, 7, P(3, 3), SpecialKind.Spotlight, P(3, 4), SpecialKind.Spotlight, out var ctx);
            Assert.AreEqual(1, ctx.CountOf<ComboActivated>());
            foreach (var p in b.AllPositions()) Assert.AreEqual(p.X == 3 || p.Y == 3, Empty(b, p), p.ToString());
        }

        [Test]
        public void SpotPyro_ThreeRowsThreeCols()
        {
            var b = Combo(7, 7, P(3, 3), SpecialKind.Spotlight, P(4, 3), SpecialKind.Pyro, out _);
            foreach (var p in b.AllPositions())
                Assert.AreEqual(System.Math.Abs(p.X - 3) <= 1 || System.Math.Abs(p.Y - 3) <= 1, Empty(b, p), p.ToString());
        }

        [Test]
        public void PyroPyro_9x9()
        {
            // A four-cell radius around the centre; an 11×11 board so the edge of the blast shows.
            var b = Combo(11, 11, P(5, 5), SpecialKind.Pyro, P(5, 6), SpecialKind.Pyro, out _);
            foreach (var p in b.AllPositions())
                Assert.AreEqual(System.Math.Abs(p.X - 5) <= 4 && System.Math.Abs(p.Y - 5) <= 4, Empty(b, p), p.ToString());
        }

        [Test]
        public void DroneSpot_SpotFiresAtTarget()
        {
            var board = BoardText.Parse(Filled(7, 7));
            board[P(6, 6)].Piece = null;
            board[P(6, 6)].Cardboard = 1;
            Put(board, P(1, 1), SpecialKind.Drone);
            Put(board, P(2, 1), SpecialKind.Spotlight, LineAxis.Horizontal);
            var ctx = Ctx(board, 1, new Goal(GoalType.ClearCardboard, 1));
            ComboResolver.Resolve(ctx, P(1, 1), P(2, 1));
            Assert.AreEqual(P(6, 6), ctx.Events.OfType<DroneFlew>().Single().To);
            Assert.AreEqual(0, board[P(6, 6)].Cardboard);
            for (var x = 0; x < 7; x++) Assert.IsTrue(Empty(board, P(x, 6)), $"row 6 cell {x}");
            foreach (var n in new[] { P(1, 2), P(1, 0), P(0, 1) }) Assert.IsTrue(Empty(board, n), n.ToString());
        }

        [Test]
        public void DroneDrone_ThreeTargets()
        {
            Combo(7, 7, P(3, 3), SpecialKind.Drone, P(3, 4), SpecialKind.Drone, out var ctx);
            var flights = ctx.Events.OfType<DroneFlew>().ToList();
            Assert.AreEqual(3, flights.Count);
            Assert.AreEqual(3, flights.Select(f => f.To).Distinct().Count());
        }

        private static void AssertClapperCombo(SpecialKind other)
        {
            var board = BoardText.Parse(Filled(6, 6));
            Put(board, P(1, 0), SpecialKind.Clapper);
            Put(board, P(2, 0), other);
            var reds = board.AllPositions().Count(p => board[p].Piece != null && !board[p].Piece.IsSpecial && board[p].Piece.Color == PieceColor.Red);
            var ctx = Ctx(board);
            ComboResolver.Resolve(ctx, P(1, 0), P(2, 0));
            var converted = ctx.Events.OfType<PieceConverted>().ToList();
            Assert.AreEqual(reds, converted.Count);
            Assert.IsTrue(converted.All(c => c.Into.Special == other));
            Assert.IsFalse(board.AllPositions().Any(p => board[p].Piece != null && !board[p].Piece.IsSpecial && board[p].Piece.Color == PieceColor.Red));
            Assert.GreaterOrEqual(ctx.CountOf<SpecialActivated>(), reds);
        }

        [Test] public void ClapperSpot_ConvertsMostCommonThenFires() => AssertClapperCombo(SpecialKind.Spotlight);
        [Test] public void ClapperPyro_ConvertsMostCommonThenFires() => AssertClapperCombo(SpecialKind.Pyro);
        [Test] public void ClapperDrone_ConvertsMostCommonThenFires() => AssertClapperCombo(SpecialKind.Drone);

        [Test]
        public void ClapperCombo_ConvertsInItsOwnStep()
        {
            var board = BoardText.Parse(Filled(6, 6));
            Put(board, P(1, 0), SpecialKind.Clapper);
            Put(board, P(2, 0), SpecialKind.Pyro);
            var ctx = Ctx(board);
            ComboResolver.Resolve(ctx, P(1, 0), P(2, 0));
            var lastConvert = ctx.Events.FindLastIndex(e => e is PieceConverted);
            var firstFire = ctx.Events.FindIndex(e => e is SpecialActivated);
            Assert.IsTrue(ctx.Events.Skip(lastConvert).Take(firstFire - lastConvert).Any(e => e is StepEnd),
                "conversions and their activations must be in separate steps");
        }

        [Test]
        public void ClapperClapper_ClearsBoard()
        {
            var board = BoardText.Parse("R G B\n2 . Y\nY P R");
            Put(board, P(0, 0), SpecialKind.Clapper);
            Put(board, P(1, 0), SpecialKind.Clapper);
            ComboResolver.Resolve(Ctx(board), P(0, 0), P(1, 0));
            Assert.AreEqual("_ _ _\n1 . _\n_ _ _", BoardText.Format(board));
        }
    }
}
