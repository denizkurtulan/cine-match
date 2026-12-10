using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    public class Match3GameTests
    {
        private static readonly Goal Never = new Goal(GoalType.CollectColor, 999, PieceColor.Purple);

        private static Match3Game Game(string layout, IPieceSource source, int moves = 10, params Goal[] goals) =>
            new Match3Game(BoardText.Parse(layout), goals.Length > 0 ? goals : new[] { Never }, moves, source, new SeededRandom(1));

        private static Match3Game Game(string layout, params string[] feed) => Game(layout, new ScriptedPieceSource(feed));

        private static IPieceSource Rand(uint seed = 7, int colors = 5) => new RandomPieceSource(new SeededRandom(seed), colors);

        private static void AssertStable(Board b)
        {
            Assert.AreEqual(0, MatchFinder.Find(b).Count, "board has matches at rest:\n" + BoardText.Format(b));
            foreach (var p in b.AllPositions())
                if (b[p].IsPlayable) Assert.IsNotNull(b[p].Piece, $"empty playable cell {p}");
            var ids = b.AllPositions().Where(p => b[p].Piece != null).Select(p => b[p].Piece.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count(), "duplicate piece ids");
        }

        private const string Simple = "G R B\nR B R\nB R Y";

        [Test]
        public void TrySwap_InvalidTargets_NotAccepted_NoMoveSpent()
        {
            var g = Game("R G B _\nY . 2 P\nR G B Y");
            var cases = new[]
            {
                (P(0, 0), P(-1, 0)), // out of bounds
                (P(0, 0), P(1, 1)),  // diagonal
                (P(1, 0), P(1, 1)),  // gap
                (P(2, 0), P(2, 1)),  // cardboard
                (P(3, 1), P(3, 2)),  // empty cell
                (P(0, 0), P(0, 0)),  // same cell
            };
            foreach (var (a, b) in cases)
            {
                var r = g.TrySwap(a, b);
                Assert.IsFalse(r.Accepted, $"{a}->{b}");
                Assert.AreEqual(0, r.Events.Count, $"{a}->{b}");
                Assert.AreEqual(10, g.MovesLeft);
            }
        }

        [Test]
        public void TrySwap_NoMatch_SwapsBack_NoMoveSpent()
        {
            var g = Game("R G\nB Y");
            var r = g.TrySwap(P(0, 0), P(1, 0));
            Assert.IsFalse(r.Accepted);
            Assert.AreEqual(1, r.Events.Count);
            Assert.IsInstanceOf<SwapRejected>(r.Events[0]);
            Assert.AreEqual("R G\nB Y", BoardText.Format(g.Board));
            Assert.AreEqual(10, g.MovesLeft);
        }

        [Test]
        public void TrySwap_Match_ClearsAndRefills()
        {
            var g = Game(Simple, "Y", "P", "Y");
            var r = g.TrySwap(P(1, 1), P(1, 2));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(9, g.MovesLeft);
            Assert.AreEqual("Y P Y\nG B B\nB R Y", BoardText.Format(g.Board));
            Assert.IsInstanceOf<Swapped>(r.Events[0]);
            Assert.AreEqual(3, r.Events.OfType<PieceCleared>().Count());
        }

        [Test]
        public void Swap_FourInLine_CreatesSpotlightAtMovedCell()
        {
            var g = Game("G Y R Y\nR R B R", "B", "G", "", "P");
            var r = g.TrySwap(P(2, 1), P(2, 0));
            Assert.IsTrue(r.Accepted);
            var created = r.Events.OfType<SpecialCreated>().Single();
            Assert.AreEqual(P(2, 0), created.At);
            Assert.AreEqual(SpecialKind.Spotlight, created.Piece.Special);
            Assert.AreEqual(LineAxis.Vertical, created.Piece.Axis); // a horizontal four fires across: a column
            Assert.AreEqual("B G B P\nG Y V Y", BoardText.Format(g.Board));
        }

        private const string Grid6 =
            "R G B R G B\n" +
            "G B R G B R\n" +
            "R G B R G B\n" +
            "G B R G B R\n" +
            "R G B R G B\n" +
            "Y P Y P Y P";

        private static MoveResult FirstAcceptedSwap(Match3Game g)
        {
            foreach (var p in g.Board.AllPositions())
            foreach (var d in new[] { GridPos.Right, GridPos.Up })
            {
                var r = g.TrySwap(p, p + d);
                if (r.Accepted) return r;
            }
            Assert.Fail("no accepted swap found");
            return null;
        }

        [Test]
        public void Cascade_EndsWithStableBoard()
        {
            for (uint seed = 1; seed <= 10; seed++)
            {
                var g = Game(Grid6, Rand(seed));
                FirstAcceptedSwap(g);
                AssertStable(g.Board);
            }
        }

        [Test]
        public void Cascade_StepsSeparateSwapClearAndFall()
        {
            var g = Game(Grid6, Rand(3));
            var r = FirstAcceptedSwap(g);
            Assert.IsInstanceOf<StepEnd>(r.Events.Last(e => !(e is GameEnded) && !(e is GoalProgressed)));
            var steps = new List<List<BoardEvent>> { new List<BoardEvent>() };
            foreach (var e in r.Events)
            {
                if (e is StepEnd) steps.Add(new List<BoardEvent>());
                else steps[steps.Count - 1].Add(e);
            }
            Assert.IsTrue(steps[0].Count == 1 && steps[0][0] is Swapped, "first step is the swap alone");
            foreach (var s in steps)
            {
                var clears = s.Any(e => e is PieceCleared || e is SpecialActivated);
                var falls = s.Any(e => e is PieceMoved || e is PieceSpawned);
                Assert.IsFalse(clears && falls, "a step mixes clearing and falling");
            }
        }

        [Test]
        public void SpecialPlusPiece_SwapAlwaysAccepted()
        {
            var g = Game("H G\nB Y", Rand());
            var r = g.TrySwap(P(0, 1), P(1, 1));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(9, g.MovesLeft);
            Assert.AreEqual(1, r.Events.OfType<SpecialActivated>().Count(e => e.At == P(1, 1)));
        }

        [Test]
        public void ClapperPlusPiece_ClearsThatColor()
        {
            var g = Game("K R\nR B\nB R", "B G", "Y B");
            var r = g.TrySwap(P(0, 2), P(1, 2));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(3, r.Events.OfType<PieceCleared>().Count(e => e.Cause == ClearCause.Special));
            Assert.AreEqual("G B\nB Y\nB B", BoardText.Format(g.Board));
        }

        [Test]
        public void TwoSpecials_Combo()
        {
            var g = Game("H V\nR G", Rand());
            var r = g.TrySwap(P(0, 1), P(1, 1));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(1, r.Events.OfType<ComboActivated>().Count());
        }

        [Test]
        public void Tap_Special_Activates_SpendsMove()
        {
            var g = Game("R G B\nY H P\nP R G", Rand());
            var r = g.Tap(P(1, 1));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(9, g.MovesLeft);
            Assert.AreEqual(1, r.Events.OfType<SpecialActivated>().Count(e => e.At == P(1, 1)));
        }

        [Test]
        public void Tap_ColoredPiece_NotAccepted()
        {
            var g = Game("R G B\nY H P\nP R G", Rand());
            var r = g.Tap(P(0, 0));
            Assert.IsFalse(r.Accepted);
            Assert.AreEqual(0, r.Events.Count);
            Assert.AreEqual(10, g.MovesLeft);
        }

        [Test]
        public void Goals_CollectColor_CountsOnlyThatColor()
        {
            var g = Game(Simple, new ScriptedPieceSource("Y", "P", "Y"), 10,
                new Goal(GoalType.CollectColor, 5, PieceColor.Red), new Goal(GoalType.CollectColor, 5, PieceColor.Blue));
            var r = g.TrySwap(P(1, 1), P(1, 2));
            Assert.AreEqual(2, g.Goals[0].Remaining);
            Assert.AreEqual(5, g.Goals[1].Remaining);
            Assert.IsTrue(r.Events.OfType<GoalProgressed>().Any(e => e.GoalIndex == 0 && e.Remaining == 2));
        }

        [Test]
        public void Goals_ConvertedPiecesDontCount()
        {
            var board = BoardText.Parse("R R");
            var t = new GoalTracker(new[] { new Goal(GoalType.CollectColor, 5, PieceColor.Red) }, board);
            var output = new List<BoardEvent>();
            t.Observe(new PieceConverted(1, P(0, 0), Piece.MakeSpecial(9, SpecialKind.Pyro)), output);
            Assert.AreEqual(5, t.Status[0].Remaining);
            t.Observe(new PieceCleared(2, P(1, 0), ClearCause.Match, PieceColor.Red), output);
            Assert.AreEqual(4, t.Status[0].Remaining);
            Assert.AreEqual(1, output.Count);
        }

        [Test]
        public void Goals_CardboardCountsWhenRemoved()
        {
            var t = new GoalTracker(new[] { new Goal(GoalType.ClearCardboard, 2) }, BoardText.Parse("2 1"));
            var output = new List<BoardEvent>();
            t.Observe(new CardboardDamaged(P(0, 0), 1), output);
            Assert.AreEqual(2, t.Status[0].Remaining);
            t.Observe(new CardboardDamaged(P(1, 0), 0), output);
            Assert.AreEqual(1, t.Status[0].Remaining);
        }

        [Test]
        public void Goals_LightAllDark_TargetIsDarkCount()
        {
            var t = new GoalTracker(new[] { new Goal(GoalType.LightAllDark, 99) }, BoardText.Parse("R! G!\nB Y!"));
            Assert.AreEqual(3, t.Status[0].Remaining);
            t.Observe(new DarkLit(P(0, 1)), new List<BoardEvent>());
            Assert.AreEqual(2, t.Status[0].Remaining);
        }

        [Test]
        public void Goals_NeverBelowZero()
        {
            var t = new GoalTracker(new[] { new Goal(GoalType.CollectColor, 1, PieceColor.Red) }, BoardText.Parse("R"));
            var output = new List<BoardEvent>();
            t.Observe(new PieceCleared(1, P(0, 0), ClearCause.Match, PieceColor.Red), output);
            t.Observe(new PieceCleared(2, P(0, 0), ClearCause.Match, PieceColor.Red), output);
            Assert.AreEqual(0, t.Status[0].Remaining);
            Assert.IsTrue(t.AllDone);
            Assert.AreEqual(0, t.Open.Count);
            Assert.AreEqual(1, output.Count);
        }

        [Test]
        public void GoalsDone_IsWon()
        {
            var g = Game(Simple, Rand(), 10, new Goal(GoalType.CollectColor, 3, PieceColor.Red));
            var r = g.TrySwap(P(1, 1), P(1, 2));
            Assert.AreEqual(GameState.Won, g.State);
            Assert.IsTrue(((GameEnded)r.Events.Last()).Won);
        }

        [Test]
        public void MovesZero_GoalsOpen_IsLost()
        {
            var g = Game(Simple, new ScriptedPieceSource("Y", "P", "Y"), 1);
            var r = g.TrySwap(P(1, 1), P(1, 2));
            Assert.AreEqual(GameState.Lost, g.State);
            Assert.IsFalse(((GameEnded)r.Events.Last()).Won);
        }

        [Test]
        public void NotPlaying_RejectsInput()
        {
            var g = Game(Simple, new ScriptedPieceSource("Y", "P", "Y"), 1);
            g.TrySwap(P(1, 1), P(1, 2));
            Assert.IsFalse(g.TrySwap(P(0, 0), P(1, 0)).Accepted);
            Assert.IsFalse(g.Tap(P(0, 0)).Accepted);
            Assert.IsFalse(g.ClearCells(new[] { P(0, 0) }).Accepted);
        }

        [Test]
        public void ClearCells_NoMoveCost_Cascades()
        {
            var g = Game(Simple, Rand());
            var r = g.ClearCells(new[] { P(0, 0) });
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(10, g.MovesLeft);
            Assert.AreEqual(ClearCause.External, r.Events.OfType<PieceCleared>().First().Cause);
            AssertStable(g.Board);
        }

        [Test]
        public void PieceIds_UniqueAfterLongCascade()
        {
            const string layout =
                ". . _ _ _ _ _ . .\n" +
                "_ _ _ _ _ _ _ _ _\n" +
                "_ _ 2 _ _ _ 1 _ _\n" +
                "_ _ _ _ _ _ _ _ _\n" +
                "_ _ _ _ . _ _ _ _\n" +
                "_ _ _ _ K K _ _ _\n" +
                "_ 3 _ _ _ _ _ 2 _\n" +
                "_ _ _ _ _ _ _ _ _\n" +
                "_ _ _ _ 1 _ _ _ _\n" +
                "_ _ _ _ _ _ _ _ _\n" +
                "_ _ _ _ _ _ _ _ _";
            var board = BoardText.Parse(layout);
            var fill = Rand(21);
            foreach (var p in board.AllPositions())
                if (board[p].IsPlayable && board[p].Piece == null) board[p].Piece = fill.Next(board, p.X);
            var g = new Match3Game(board, new[] { Never }, 10, Rand(22), new SeededRandom(2));
            var r = g.TrySwap(P(4, 5), P(5, 5));
            Assert.IsTrue(r.Accepted);
            AssertStable(g.Board);
        }
    }
}
