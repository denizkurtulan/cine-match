using System;
using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    /// <summary>
    /// The curtain covers a piece: it cannot be moved, matched or fall until a match next to it or a hit opens it.
    /// </summary>
    public class CurtainTests
    {
        private static readonly Goal Never = new Goal(GoalType.CollectColor, 999, PieceColor.Purple);

        private static Match3Game Game(string layout, IPieceSource source, params Goal[] goals) =>
            new Match3Game(BoardText.Parse(layout), goals.Length > 0 ? goals : new[] { Never }, 10, source, new SeededRandom(1), machines: 1);

        private static Match3Game Game(string layout, params string[] feed) => Game(layout, new ScriptedPieceSource(feed));

        private static (Board board, List<BoardEvent> events) Settle(string layout, params string[] feed)
        {
            var board = BoardText.Parse(layout);
            var events = new List<BoardEvent>();
            Gravity.Settle(board, new ScriptedPieceSource(feed), events);
            return (board, events);
        }

        // ---- 1. Cell ----

        [Test]
        public void Cell_Clone_CopiesCurtain()
        {
            var cell = new Cell { Piece = Piece.Colored(1, PieceColor.Red), Curtain = true };
            Assert.IsTrue(cell.Clone().Curtain);
            Assert.IsFalse(new Cell().Clone().Curtain);
        }

        // ---- 2. BoardText ----

        [Test]
        public void Parse_CurtainSuffix_WithAndWithoutDark()
        {
            var b = BoardText.Parse("R# _# H!#\nG#! B! Y");
            Assert.IsTrue(b[P(0, 1)].Curtain);
            Assert.IsFalse(b[P(0, 1)].Dark);
            Assert.AreEqual(PieceColor.Red, b[P(0, 1)].Piece.Color);
            Assert.IsTrue(b[P(1, 1)].Curtain);
            Assert.IsNull(b[P(1, 1)].Piece);
            Assert.IsTrue(b[P(2, 1)].Curtain);
            Assert.IsTrue(b[P(2, 1)].Dark);
            Assert.AreEqual(SpecialKind.Spotlight, b[P(2, 1)].Piece.Special);
            Assert.IsTrue(b[P(0, 0)].Curtain, "'#!' is accepted too");
            Assert.IsTrue(b[P(0, 0)].Dark);
            Assert.IsFalse(b[P(1, 0)].Curtain);
            Assert.IsTrue(b[P(1, 0)].Dark);
            Assert.IsFalse(b[P(2, 0)].Curtain);
        }

        [Test]
        public void Format_WritesDarkThenCurtain_AndRoundTrips()
        {
            const string t = "R# _# H!#\nG!# B! Y";
            Assert.AreEqual(t, BoardText.Format(BoardText.Parse(t)));
            Assert.AreEqual("G!#", BoardText.Format(BoardText.Parse("G#!")));
        }

        [Test]
        public void Parse_CurtainOnGapOrCardboard_Throws()
        {
            StringAssert.Contains("curtain", Assert.Throws<FormatException>(() => BoardText.Parse(".#")).Message);
            StringAssert.Contains("curtain", Assert.Throws<FormatException>(() => BoardText.Parse("2#")).Message);
        }

        [Test]
        public void Parse_RepeatedOrUnknownSuffix_Throws()
        {
            foreach (var t in new[] { "R##", "R#!#", "R!!", "R!#!", "R#x", "#" })
                Assert.Throws<FormatException>(() => BoardText.Parse(t), t);
        }

        [Test]
        public void CurtainOpened_ToString_NamesTheCell()
        {
            Assert.AreEqual("CurtainOpened " + P(1, 2), new CurtainOpened(P(1, 2)).ToString());
        }

        [Test]
        public void LayoutEditing_ToggleDark_KeepsTheCurtain()
        {
            Assert.AreEqual("R!#", LayoutEditing.ToggleDark("R#", P(0, 0)));
            Assert.AreEqual("R#", LayoutEditing.ToggleDark("R!#", P(0, 0)));
            Assert.AreEqual("R#", LayoutEditing.ToggleDark("R#!", P(0, 0)));
        }

        [Test]
        public void LayoutEditing_Paint_KeepsTheCurtainWhereAllowed()
        {
            Assert.AreEqual("G#", LayoutEditing.Paint("R#", P(0, 0), "G"));
            Assert.AreEqual("H!#", LayoutEditing.Paint("R!#", P(0, 0), "H"));
            Assert.AreEqual("1", LayoutEditing.Paint("R!#", P(0, 0), "1"));
            Assert.AreEqual(".", LayoutEditing.Paint("_#", P(0, 0), "."));
        }

        // ---- 3. A covered piece cannot be moved or used ----

        [Test]
        public void TrySwap_WithACoveredPiece_Rejected_NoMoveSpent()
        {
            // Without the curtain, swapping the covered red down would line up three reds.
            const string layout = "G R# B\nR B R";
            var g = Game(layout, "Y P", "Y P", "Y P");
            foreach (var (a, b) in new[] { (P(1, 1), P(1, 0)), (P(1, 0), P(1, 1)), (P(0, 1), P(1, 1)) })
            {
                var r = g.TrySwap(a, b);
                Assert.IsFalse(r.Accepted, $"{a}->{b}");
                Assert.AreEqual(0, r.Events.Count, $"{a}->{b}");
            }
            Assert.AreEqual(10, g.MovesLeft);
            Assert.AreEqual(layout, BoardText.Format(g.Board));
        }

        [Test]
        public void TrySwap_SpecialOntoACoveredPiece_Rejected()
        {
            var g = Game("H R#\nB Y", "G P", "G P");
            Assert.IsFalse(g.TrySwap(P(0, 1), P(1, 1)).Accepted);
            Assert.AreEqual(10, g.MovesLeft);
            Assert.AreEqual("H R#\nB Y", BoardText.Format(g.Board));
        }

        [Test]
        public void Tap_OnACoveredSpecial_Rejected()
        {
            var g = Game("H# G\nB Y", "R P", "R P");
            var r = g.Tap(P(0, 1));
            Assert.IsFalse(r.Accepted);
            Assert.AreEqual(0, r.Events.Count);
            Assert.AreEqual(10, g.MovesLeft);
            Assert.AreEqual("H# G\nB Y", BoardText.Format(g.Board));
        }

        // ---- 4. MatchFinder ----

        [Test]
        public void MatchFinder_NeverIncludesACoveredCell()
        {
            Assert.AreEqual(0, MatchFinder.Find(BoardText.Parse("R R# R")).Count);
            Assert.AreEqual(0, MatchFinder.Find(BoardText.Parse("R# R R")).Count);
            Assert.AreEqual(0, MatchFinder.Find(BoardText.Parse("R R#\nR R")).Count);
            var group = MatchFinder.Find(BoardText.Parse("R R R R#")).Single();
            CollectionAssert.AreEqual(new[] { P(0, 0), P(1, 0), P(2, 0) }, group.Cells);
            Assert.AreEqual(MatchShape.Three, group.Shape);
        }

        // ---- 5. Gravity ----

        [Test]
        public void Gravity_CoveredPiece_StaysPut_AndNothingSpawnsThroughIt()
        {
            var (board, events) = Settle("R#\n_\nG", "B");
            Assert.AreEqual("R#\n_\nG", BoardText.Format(board));
            Assert.AreEqual(0, events.Count);
        }

        [Test]
        public void Gravity_CellUnderACurtain_IsFilledDiagonally()
        {
            var board = BoardText.Parse("R G\nP# B\n_ Y");
            var blueId = board[P(1, 1)].Piece.Id;
            var events = new List<BoardEvent>();
            Gravity.Settle(board, new ScriptedPieceSource("", "P"), events);
            Assert.AreEqual("R P\nP# G\nB Y", BoardText.Format(board));
            CollectionAssert.AreEqual(new[] { P(1, 1), P(0, 0) }, events.OfType<PieceMoved>().Single(m => m.PieceId == blueId).Path);
        }

        [Test]
        public void Gravity_CoveredPiece_IsNotADiagonalSource()
        {
            // (1,0) is sealed by the cardboard above it. Its upper-left neighbour is covered, so the upper-right one comes.
            var (board, _) = Settle("R 2 Y\nG# 2 B\nR _ P", "", "", "P");
            Assert.AreEqual("R 2 P\nG# 2 Y\nR B P", BoardText.Format(board));
        }

        private static string Shape(BoardEvent e) =>
            e is PieceMoved m ? "moved " + string.Join(">", m.Path)
            : e is PieceSpawned s ? $"spawned {s.Piece.Color} col={s.Column} " + string.Join(">", s.Path)
            : e.ToString();

        // '@' is the blocker: one cardboard layer in one run, a covered purple piece in the other.
        [TestCase("R G\n@ B\n_ Y", "|R")]
        [TestCase("@ G R\n_ _ B\n_ Y _", "|G P G|P")]
        [TestCase("R 2 Y\n@ 2 B\nR _ P", "||G")]
        [TestCase("G @ Y\n_ _ _\nR _ B", "Y P||P Y")]
        public void Gravity_Curtain_BlocksExactlyLikeCardboard(string layout, string feed)
        {
            var (cardboard, cardboardEvents) = Settle(layout.Replace("@", "1"), feed.Split('|'));
            var (curtain, curtainEvents) = Settle(layout.Replace("@", "P#"), feed.Split('|'));
            Assert.AreEqual(BoardText.Format(cardboard), BoardText.Format(curtain).Replace("P#", "1"));
            CollectionAssert.AreEqual(cardboardEvents.Select(Shape), curtainEvents.Select(Shape));
        }

        // ---- 6a. A match next to a curtain opens it ----

        private static List<BoardEvent> ClearStep(MoveResult r)
        {
            var events = r.Events.ToList();
            var first = events.FindIndex(e => e is StepEnd); // ends the swap step
            var second = events.FindIndex(first + 1, e => e is StepEnd);
            return events.GetRange(first + 1, second - first - 1);
        }

        [Test]
        public void Match_NextToACurtain_OpensIt_AndThePieceStays()
        {
            var g = Game("G R B#\nR B R\nB# R Y", "Y", "P", "Y");
            var above = g.Board[P(2, 2)].Piece;
            var below = g.Board[P(0, 0)].Piece;
            var r = g.TrySwap(P(1, 1), P(1, 2));
            Assert.IsTrue(r.Accepted);
            var step = ClearStep(r);
            Assert.AreEqual(3, step.OfType<PieceCleared>().Count());
            CollectionAssert.AreEquivalent(new[] { P(0, 0), P(2, 2) }, step.OfType<CurtainOpened>().Select(e => e.At));
            Assert.AreEqual(2, r.Events.OfType<CurtainOpened>().Count());
            // Uncovered, the piece is a normal one again: the one above the cleared row falls into it.
            Assert.AreEqual("Y P Y\nG B B\nB R Y", BoardText.Format(g.Board));
            Assert.AreSame(above, g.Board[P(2, 1)].Piece);
            Assert.AreSame(below, g.Board[P(0, 0)].Piece);
        }

        [Test]
        public void Match_DiagonalToACurtain_LeavesItClosed()
        {
            var g = Game("G R B Y#\nR B R G\nB R Y P", "R", "P", "R", "");
            var r = g.TrySwap(P(1, 1), P(1, 2));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(0, r.Events.OfType<CurtainOpened>().Count());
            Assert.AreEqual("R P R Y#\nG B B G\nB R Y P", BoardText.Format(g.Board));
        }

        [Test]
        public void Match_TouchingACurtainTwice_OpensItOnce()
        {
            // The L of reds has the covered cell (1,2) both above its foot and beside its stem.
            var g = Game("R G B\nR Y# G\nG R R\nR B Y", "Y P", "Y", "P");
            var r = g.TrySwap(P(0, 0), P(0, 1));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(5, ClearStep(r).OfType<PieceCleared>().Count(), "precondition: an L of five");
            Assert.AreEqual(P(1, 2), r.Events.OfType<CurtainOpened>().Single().At);
        }

        [Test]
        public void OpenedPiece_ThatCompletesAMatch_IsClearedByTheCascade()
        {
            var g = Game("R R R#\nG B G", "B", "G", "B");
            var events = g.ClearCells(new[] { P(2, 1) }).Events.ToList();
            var opened = events.FindIndex(e => e is CurtainOpened);
            Assert.GreaterOrEqual(opened, 0, "the hit opens the curtain");
            var cleared = events.OfType<PieceCleared>().ToList();
            Assert.AreEqual(3, cleared.Count);
            Assert.IsTrue(cleared.All(c => c.Cause == ClearCause.Match && c.Color == PieceColor.Red));
            Assert.Less(opened, events.FindIndex(e => e is PieceCleared));
            Assert.AreEqual("B G B\nG B G", BoardText.Format(g.Board));
        }

        // ---- 6b. A hit opens the curtain and leaves the piece ----

        [Test]
        public void Hit_OnACurtain_OpensIt_InsteadOfClearingOrActivating()
        {
            var b = BoardText.Parse("R# H# G");
            var red = b[P(0, 0)].Piece;
            var spotlight = b[P(1, 0)].Piece;
            var ctx = Ctx(b);
            EffectResolver.HitCells(ctx, b.AllPositions(), ClearCause.Special);
            Assert.AreEqual("R H _", BoardText.Format(b));
            Assert.AreSame(red, b[P(0, 0)].Piece);
            Assert.AreSame(spotlight, b[P(1, 0)].Piece);
            CollectionAssert.AreEqual(new[] { P(0, 0), P(1, 0) }, ctx.Events.OfType<CurtainOpened>().Select(e => e.At));
            Assert.AreEqual(0, ctx.CountOf<SpecialActivated>());
            Assert.AreEqual(1, ctx.CountOf<PieceCleared>());
        }

        [Test]
        public void Special_ReachingACurtain_OpensIt_AndLeavesThePiece()
        {
            var b = BoardText.Parse("Y# H P");
            var ctx = Ctx(b);
            EffectResolver.Activate(ctx, P(1, 0));
            Assert.AreEqual("Y _ _", BoardText.Format(b));
            Assert.AreEqual(P(0, 0), ctx.Events.OfType<CurtainOpened>().Single().At);
        }

        [Test]
        public void Hit_OnADarkCoveredCell_OpensTheCurtain_AndLightsOnlyWhenThePieceGoes()
        {
            var b = BoardText.Parse("R!#");
            var ctx = Ctx(b);
            EffectResolver.HitCells(ctx, new[] { P(0, 0) }, ClearCause.Special);
            Assert.AreEqual("R!", BoardText.Format(b));
            Assert.AreEqual(0, ctx.CountOf<DarkLit>());
            EffectResolver.HitCells(ctx, new[] { P(0, 0) }, ClearCause.Special);
            Assert.AreEqual("_", BoardText.Format(b));
            Assert.AreEqual(1, ctx.CountOf<DarkLit>());
        }

        [Test]
        public void Combo_ThatClearsTheBoard_OnlyOpensCurtains()
        {
            var b = BoardText.Parse("K K\nR# G");
            var ctx = Ctx(b);
            ComboResolver.Resolve(ctx, P(0, 1), P(1, 1));
            Assert.AreEqual("_ _\nR _", BoardText.Format(b));
            Assert.AreEqual(1, ctx.CountOf<CurtainOpened>());
        }

        [Test]
        public void Machine_OpensACurtainInItsArea_AndKeepsThePiece()
        {
            var g = Game("Y P R\nB G# P\nR Y B", new RandomPieceSource(new SeededRandom(7), 5));
            var green = g.Board[P(1, 1)].Piece;
            var r = g.UseMachine(P(1, 1));
            Assert.IsTrue(r.Accepted);
            var firstStep = r.Events.Take(r.Events.ToList().FindIndex(e => e is StepEnd)).ToList();
            Assert.AreEqual(P(1, 1), firstStep.OfType<CurtainOpened>().Single().At);
            Assert.AreEqual(8, firstStep.OfType<PieceCleared>().Count());
            Assert.IsFalse(firstStep.OfType<PieceCleared>().Any(c => c.PieceId == green.Id));
        }

        [Test]
        public void Clapper_DoesNotPickOrCountCoveredPieces()
        {
            var b = BoardText.Parse("R# G R\nK R B");
            var ctx = Ctx(b);
            EffectResolver.Activate(ctx, P(0, 0), PieceColor.Red);
            Assert.AreEqual("R# G _\n_ _ B", BoardText.Format(b));
            Assert.AreEqual(0, ctx.CountOf<CurtainOpened>());
            Assert.AreEqual(PieceColor.Green, EffectResolver.MostCommonColor(BoardText.Parse("R# R# G\nR# G B")));
        }

        [Test]
        public void ClapperCombo_NeverConvertsACoveredPiece()
        {
            var b = BoardText.Parse("R# R G\nK H B");
            var covered = b[P(0, 1)].Piece;
            var ctx = Ctx(b);
            ComboResolver.Resolve(ctx, P(0, 0), P(1, 0));
            Assert.IsFalse(ctx.Events.OfType<PieceConverted>().Any(c => c.PieceId == covered.Id));
            Assert.AreSame(covered, b[P(0, 1)].Piece);
        }

        // ---- Drone targeting (mirrors cardboard) ----

        private static readonly HashSet<GridPos> None = new HashSet<GridPos>();

        [Test]
        public void Drone_WithAnOpenCurtainsGoal_GoesForACurtain()
        {
            // The cardboard is an obstacle too, but only the curtain serves the goal.
            var b = BoardText.Parse("R R R\n2 Y# R\nR R R");
            var goals = new[] { new Goal(GoalType.OpenCurtains, 1) };
            for (uint s = 1; s <= 10; s++) Assert.AreEqual(P(1, 1), DroneTargeting.Pick(b, goals, new SeededRandom(s), None));
        }

        [Test]
        public void Drone_WithoutGoalCells_PrefersACurtainToAPlainPiece()
        {
            var b = BoardText.Parse("R R R\nR Y# R\nR R R");
            for (uint s = 1; s <= 10; s++) Assert.AreEqual(P(1, 1), DroneTargeting.Pick(b, new Goal[0], new SeededRandom(s), None));
        }

        [Test]
        public void Drone_CollectGoal_IsNotServedByACoveredPiece()
        {
            var b = BoardText.Parse("Y# R R\nR Y R");
            var goals = new[] { new Goal(GoalType.CollectColor, 5, PieceColor.Yellow) };
            for (uint s = 1; s <= 10; s++) Assert.AreEqual(P(1, 0), DroneTargeting.Pick(b, goals, new SeededRandom(s), None));
        }

        // ---- 7. Covered pieces are fixed ----

        [Test]
        public void MoveFinder_CoveredPieces_AreNotMoves()
        {
            Assert.IsTrue(MoveFinder.HasAnyMove(BoardText.Parse("R G R\nB R B")), "precondition: a move without curtains");
            Assert.IsFalse(MoveFinder.HasAnyMove(BoardText.Parse("R G R\nB R# B")), "a covered piece cannot be swapped");
            Assert.IsFalse(MoveFinder.HasAnyMove(BoardText.Parse("R G# R\nB R B")), "nor swapped with");
            Assert.IsFalse(MoveFinder.HasAnyMove(BoardText.Parse("R G R#\nB R B")), "a covered piece completes no match");
            Assert.IsFalse(MoveFinder.HasAnyMove(BoardText.Parse("H# G\nB Y")), "a covered special cannot be tapped");
            Assert.IsNull(MoveFinder.FindAny(BoardText.Parse("R G R\nB R# B")));
        }

        [Test]
        public void Shuffle_LeavesCoveredPiecesWhereTheyAre()
        {
            for (uint s = 1; s <= 20; s++)
            {
                var b = BoardText.Parse("R G B Y\nB Y# R G\nR G B# Y\nB Y R G");
                var covered = new[] { P(1, 2), P(2, 1) }.ToDictionary(p => p, p => b[p].Piece);
                var events = new List<BoardEvent>();
                Assert.IsTrue(Shuffler.Shuffle(b, new SeededRandom(s), events), $"seed {s}");
                foreach (var entry in covered)
                {
                    Assert.AreSame(entry.Value, b[entry.Key].Piece, $"seed {s}: covered piece moved from {entry.Key}");
                    Assert.IsTrue(b[entry.Key].Curtain, $"seed {s}");
                }
                var movedIds = events.OfType<Shuffled>().SelectMany(e => e.Moves).Select(m => m.pieceId).ToList();
                Assert.IsFalse(covered.Values.Any(p => movedIds.Contains(p.Id)), $"seed {s}: a covered piece is in the shuffle");
                Assert.AreEqual(0, MatchFinder.Find(b).Count, $"seed {s}");
                Assert.IsTrue(MoveFinder.HasAnyMove(b), $"seed {s}");
            }
        }

        [Test]
        public void Shuffle_RecolourFallback_KeepsCoveredPieces()
        {
            // Every free piece has its own colour (the second red is covered and never counts), so no arrangement
            // has a move and the shuffle falls back to recolouring.
            var recoloured = 0;
            for (uint s = 1; s <= 20; s++)
            {
                var b = BoardText.Parse("R# G B\nY R P");
                var covered = b[P(0, 1)].Piece;
                var events = new List<BoardEvent>();
                if (!Shuffler.Shuffle(b, new SeededRandom(s), events)) continue;
                recoloured++;
                Assert.IsFalse(events.OfType<Shuffled>().Any(), $"seed {s}: precondition, not a permutation");
                Assert.AreSame(covered, b[P(0, 1)].Piece, $"seed {s}");
                Assert.IsTrue(b[P(0, 1)].Curtain, $"seed {s}");
                Assert.AreEqual(5, events.OfType<PieceConverted>().Count(), $"seed {s}");
                Assert.IsFalse(events.OfType<PieceConverted>().Any(c => c.PieceId == covered.Id), $"seed {s}");
                Assert.IsTrue(MoveFinder.HasAnyMove(b), $"seed {s}");
            }
            Assert.Greater(recoloured, 0, "precondition: the fallback works for some seed");
        }

        /// <summary>The same board with every covered cell turned into a gap: what is left is what the player can really move.</summary>
        private static Board WithoutCovered(Board board)
        {
            var copy = board.Clone();
            foreach (var p in copy.AllPositions())
            {
                if (!copy[p].Curtain) continue;
                copy[p].Curtain = false;
                copy[p].Piece = null;
                copy[p].Kind = CellKind.Gap;
            }
            return copy;
        }

        [Test]
        public void SmartRefill_DoesNotCountOrTouchCoveredPieces()
        {
            // After the swap the middle row is "B G B" and the top row refills. The covered bottom row would give a
            // move (G down into "G# P# G#") if covered pieces counted, so a refill that leaves only that one is dead.
            for (uint s = 1; s <= 30; s++)
            {
                var g = new Match3Game(BoardText.Parse("R G R\nB R B\nG# P# G#"), new[] { Never }, 10,
                    new RandomPieceSource(new SeededRandom(s), 5), new SeededRandom(s + 500), smartRefill: true);
                var covered = new[] { P(0, 0), P(1, 0), P(2, 0) }.Select(p => g.Board[p].Piece).ToList();
                var r = g.TrySwap(P(1, 1), P(1, 2));
                Assert.IsTrue(r.Accepted, $"seed {s}");
                Assert.IsFalse(r.Events.Any(e => e is NoMovesLeft), $"seed {s}: refill left a dead board");
                Assert.IsTrue(MoveFinder.HasAnyMove(WithoutCovered(g.Board)), $"seed {s}: the only move needs a covered piece");
                for (var x = 0; x < 3; x++)
                {
                    Assert.AreSame(covered[x], g.Board[P(x, 0)].Piece, $"seed {s}");
                    Assert.IsTrue(g.Board[P(x, 0)].Curtain, $"seed {s}");
                }
            }
        }

        private const string CurtainLayout =
            "_ _ _# _ _ _\n" +
            "_ R# _ _ _# _\n" +
            "_ _ _ _# _# _\n" +
            "_# _ _ 2 _ _\n" +
            "_ _ . _ _ _#\n" +
            "_ _# _# _ _ _";

        [Test]
        public void Generator_FillsCoveredCells_KeepsCurtains_AndHidesNoMatch()
        {
            var layout = BoardText.Parse(CurtainLayout);
            for (uint s = 1; s <= 100; s++)
            {
                var b = BoardGenerator.Create(GeneratorTests.Level(CurtainLayout, 4, s), new SeededRandom(s));
                foreach (var p in b.AllPositions())
                {
                    Assert.AreEqual(layout[p].Curtain, b[p].Curtain, $"seed {s} {p}");
                    if (b[p].Curtain) Assert.IsNotNull(b[p].Piece, $"seed {s}: covered cell {p} was left empty");
                }
                Assert.AreEqual(PieceColor.Red, b[P(1, 4)].Piece.Color, $"seed {s}: a fixed covered piece changed");
                Assert.AreEqual(0, MatchFinder.Find(b).Count, $"seed {s}");
                Assert.IsTrue(MoveFinder.HasAnyMove(b), $"seed {s}");
                Assert.IsTrue(MoveFinder.HasAnyMove(WithoutCovered(b)), $"seed {s}: the only move needs a covered piece");
                var lifted = b.Clone();
                foreach (var p in lifted.AllPositions()) lifted[p].Curtain = false;
                Assert.AreEqual(0, MatchFinder.Find(lifted).Count, $"seed {s}: a match is waiting under a curtain");
            }
        }

        [Test]
        public void Generator_FewColors_StillHidesNoMatch()
        {
            // With two colours the fill often has no free colour, so only the generator's own check keeps
            // a ready match from waiting under a curtain.
            const string layout = "_ _ _# _\n_ _ _ _\n_# _ _ _\n_ _ _ _#";
            for (uint s = 1; s <= 200; s++)
            {
                var b = BoardGenerator.Create(GeneratorTests.Level(layout, 2, s), new SeededRandom(s));
                foreach (var p in b.AllPositions())
                {
                    Assert.IsNotNull(b[p].Piece, $"seed {s} {p}");
                    b[p].Curtain = false;
                }
                Assert.AreEqual(0, MatchFinder.Find(b).Count, $"seed {s}: a match is waiting under a curtain");
            }
        }

        [Test]
        public void Generator_AllowsADesignedMatchUnderACurtain()
        {
            // "R# R R" is fixed by the designer: not a match while covered, so the level is still generated.
            var b = BoardGenerator.Create(GeneratorTests.Level("R# R R _\n_ _ _ _\n_ _ _ _\n_ _ _ _"), new SeededRandom(1));
            Assert.AreEqual("R# R R", BoardText.Format(b).Split('\n')[0].Substring(0, 6));
        }

        // ---- 8. Goal and validator ----

        [Test]
        public void GoalType_OpenCurtains_IsAppended_SoStoredValuesKeepTheirMeaning()
        {
            Assert.AreEqual(0, (int)GoalType.CollectColor);
            Assert.AreEqual(1, (int)GoalType.ClearCardboard);
            Assert.AreEqual(2, (int)GoalType.LightAllDark);
            Assert.AreEqual(3, (int)GoalType.OpenCurtains);
        }

        [Test]
        public void GoalTracker_CountsCurtainOpened_ForOpenCurtainsOnly()
        {
            var board = BoardText.Parse("R!# G#\nB Y");
            var tracker = new GoalTracker(new[] { new Goal(GoalType.OpenCurtains, 2), new Goal(GoalType.LightAllDark, 1) }, board);
            var output = new List<BoardEvent>();
            tracker.Observe(new CurtainOpened(P(0, 1)), output);
            Assert.AreEqual("GoalProgressed 0 1", string.Join("|", output));
            tracker.Observe(new DarkLit(P(0, 1)), output);
            Assert.AreEqual("GoalProgressed 0 1|GoalProgressed 1 0", string.Join("|", output));
            Assert.IsFalse(tracker.AllDone);
            tracker.Observe(new CurtainOpened(P(1, 1)), output);
            Assert.IsTrue(tracker.AllDone);
        }

        [Test]
        public void Game_OpenCurtainsGoal_IsWonWhenTheLastCurtainOpens()
        {
            var g = Game("R G# B\nG B R", new RandomPieceSource(new SeededRandom(7), 5), new Goal(GoalType.OpenCurtains, 1));
            var events = g.ClearCells(new[] { P(1, 1) }).Events.ToList();
            var opened = events.FindIndex(e => e is CurtainOpened);
            Assert.GreaterOrEqual(opened, 0);
            Assert.AreEqual("GoalProgressed 0 0", events[opened + 1].ToString());
            Assert.AreEqual(GameState.Won, g.State);
        }

        private const string CurtainLevel = "_ _ _ _ _\n_ _# _ _ _\n_ _ _ _ _\n_ R# _ _ _\n_ _ _ _ _";

        private static LevelData L(string layout, params Goal[] goals) => new LevelData("t", 5, 5, layout, 5, 20, goals, 7);

        private static void AssertError(LevelData level, string fragment)
        {
            var errors = LevelValidator.Validate(level);
            Assert.IsTrue(errors.Any(e => e.Contains(fragment)), $"expected an error containing '{fragment}', got: {string.Join(" | ", errors)}");
        }

        [Test]
        public void Validator_OpenCurtainsGoal_WithEnoughCurtains_IsValid()
        {
            CollectionAssert.IsEmpty(LevelValidator.Validate(L(CurtainLevel, new Goal(GoalType.OpenCurtains, 2))));
        }

        [Test]
        public void Validator_OpenCurtainsGoal_AboveTheCurtainCount_IsAnError()
        {
            AssertError(L(CurtainLevel, new Goal(GoalType.OpenCurtains, 3)), "Perde");
        }

        [Test]
        public void Validator_OpenCurtainsGoal_TargetZero_IsAnError()
        {
            AssertError(L(CurtainLevel, new Goal(GoalType.OpenCurtains, 0)), "en az 1");
        }

        [Test]
        public void Validator_CurtainOnGapOrCardboard_IsAnError()
        {
            var goal = new Goal(GoalType.CollectColor, 10, PieceColor.Red);
            AssertError(L(CurtainLevel.Replace("R#", ".#"), goal), "curtain");
            AssertError(L(CurtainLevel.Replace("R#", "2#"), goal), "curtain");
        }

        [Test]
        public void LayoutEditing_ToggleCurtain_OnPiecesOnly_AndBack()
        {
            const string layout = "R! 2\n_ .";
            var once = LayoutEditing.ToggleCurtain(layout, new GridPos(0, 1));
            Assert.AreEqual("R!# 2\n_ .", once);
            Assert.AreEqual(layout, LayoutEditing.ToggleCurtain(once, new GridPos(0, 1)), "a second toggle takes it off");
            Assert.AreEqual(layout, LayoutEditing.ToggleCurtain(layout, new GridPos(1, 1)), "no curtain on cardboard");
            Assert.AreEqual(layout, LayoutEditing.ToggleCurtain(layout, new GridPos(1, 0)), "no curtain on a gap");
            Assert.AreEqual("R! 2\n_# .", LayoutEditing.ToggleCurtain(layout, new GridPos(0, 0)));
        }
    }
}
