using System;
using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    /// <summary>
    /// Film tape wraps a piece in one or two layers: the piece cannot be moved and does not fall, but it matches where
    /// it lies. A match it is part of, or a hit, cuts one layer and leaves the piece.
    /// </summary>
    public class TapeTests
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

        // ---- 1. Cell and text ----

        [Test]
        public void Cell_Clone_CopiesTape()
        {
            Assert.AreEqual(2, new Cell { Piece = Piece.Colored(1, PieceColor.Red), Tape = 2 }.Clone().Tape);
            Assert.AreEqual(0, new Cell().Clone().Tape);
        }

        [Test]
        public void Cell_TapedPiece_IsInPlayButNotFree()
        {
            var b = BoardText.Parse("R~ G B# 2");
            Assert.IsTrue(b[P(0, 0)].IsPlayable, "a taped piece still matches");
            Assert.IsFalse(b[P(0, 0)].IsFree, "but it cannot move");
            Assert.IsTrue(b[P(1, 0)].IsFree);
            Assert.IsFalse(b[P(2, 0)].IsFree);
            Assert.IsFalse(b[P(3, 0)].IsFree);
        }

        [Test]
        public void Parse_TapeSuffixes_OnPiecesAndOnTheRandomCell()
        {
            var b = BoardText.Parse("R~ B= _~ _=\nG!~ _!= Y _");
            Assert.AreEqual(1, b[P(0, 1)].Tape);
            Assert.AreEqual(PieceColor.Red, b[P(0, 1)].Piece.Color);
            Assert.AreEqual(2, b[P(1, 1)].Tape);
            Assert.AreEqual(1, b[P(2, 1)].Tape);
            Assert.IsNull(b[P(2, 1)].Piece);
            Assert.AreEqual(2, b[P(3, 1)].Tape);
            Assert.AreEqual(1, b[P(0, 0)].Tape);
            Assert.IsTrue(b[P(0, 0)].Dark);
            Assert.AreEqual(2, b[P(1, 0)].Tape);
            Assert.IsTrue(b[P(1, 0)].Dark);
            Assert.IsNull(b[P(1, 0)].Piece);
            Assert.AreEqual(0, b[P(2, 0)].Tape);
            Assert.AreEqual(0, b[P(3, 0)].Tape);
        }

        [Test]
        public void Format_WritesDarkThenCurtainThenTape_AndRoundTrips()
        {
            const string t = "R~ B= _~ _=\nG!~ _!= Y _";
            Assert.AreEqual(t, BoardText.Format(BoardText.Parse(t)));
            Assert.AreEqual("G!~", BoardText.Format(BoardText.Parse("G~!")));
            Assert.AreEqual("_!=", BoardText.Format(BoardText.Parse("_=!")));
            Assert.AreEqual("R!#~", BoardText.Format(BoardText.Parse("R~#!")), "readable (the validator refuses tape under a curtain)");
        }

        [Test]
        public void Parse_TapeWhereItCannotBe_Throws()
        {
            foreach (var t in new[] { ".~", "2=", "H~", "V=", "D~", "X~", "K=", "Q~", "Q=" })
                StringAssert.Contains("tape", Assert.Throws<FormatException>(() => BoardText.Parse(t), t).Message, t);
        }

        [Test]
        public void Parse_RepeatedTapeSuffix_Throws()
        {
            foreach (var t in new[] { "R~~", "R==", "R~=", "R=~", "R~!~", "~", "=" })
                Assert.Throws<FormatException>(() => BoardText.Parse(t), t);
        }

        [Test]
        public void TapeCut_ToString_NamesCellAndRemainingLayers()
        {
            Assert.AreEqual("TapeCut (1,2) 1", new TapeCut(P(1, 2), 1).ToString());
        }

        [Test]
        public void PieceCatalog_NamesTheTape()
        {
            Assert.AreEqual("Film tape", PieceCatalog.TapeName);
        }

        // ---- 2. A taped piece cannot be moved ----

        [Test]
        public void TrySwap_WithATapedPiece_Rejected_NoMoveSpent()
        {
            // Untaped, swapping the middle red down would line up three reds.
            const string layout = "G R~ B\nR B R";
            var g = Game(layout, "Y P", "Y P", "Y P");
            foreach (var (a, b) in new[] { (P(1, 1), P(1, 0)), (P(1, 0), P(1, 1)), (P(0, 1), P(1, 1)), (P(1, 1), P(2, 1)) })
            {
                var r = g.TrySwap(a, b);
                Assert.IsFalse(r.Accepted, $"{a}->{b}");
                Assert.AreEqual(0, r.Events.Count, $"{a}->{b}");
            }
            Assert.AreEqual(10, g.MovesLeft);
            Assert.AreEqual(layout, BoardText.Format(g.Board));
        }

        [Test]
        public void TrySwap_SpecialOntoATapedPiece_Rejected()
        {
            var g = Game("H R~\nB Y", "G P", "G P");
            Assert.IsFalse(g.TrySwap(P(0, 1), P(1, 1)).Accepted);
            Assert.IsFalse(g.TrySwap(P(1, 1), P(0, 1)).Accepted);
            Assert.AreEqual(10, g.MovesLeft);
            Assert.AreEqual("H R~\nB Y", BoardText.Format(g.Board));
        }

        // ---- 3. It matches where it lies; a match cuts one layer ----

        [Test]
        public void MatchFinder_IncludesTapedPieces()
        {
            var group = MatchFinder.Find(BoardText.Parse("R R~ R=")).Single();
            CollectionAssert.AreEqual(new[] { P(0, 0), P(1, 0), P(2, 0) }, group.Cells);
            Assert.AreEqual(1, MatchFinder.Find(BoardText.Parse("R~ R\nR R=")).Count, "squares too");
        }

        [TestCase("~", 0, "G B P\nR B B\nB R Y")]
        [TestCase("=", 1, "G B P\nR~ B B\nB R Y")]
        public void Match_WithATapedPiece_CutsOneLayer_AndClearsTheOthers(string tape, int remaining, string after)
        {
            var g = Game("G R B\nR" + tape + " B R\nB R Y", "", "B", "P");
            var taped = g.Board[P(0, 1)].Piece;
            var r = g.TrySwap(P(1, 1), P(1, 2));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(9, g.MovesLeft);
            var step = StepWith<TapeCut>(r);
            var cut = step.OfType<TapeCut>().Single();
            Assert.AreEqual(P(0, 1), cut.At);
            Assert.AreEqual(remaining, cut.Remaining);
            CollectionAssert.AreEqual(new[] { P(1, 1), P(2, 1) }, step.OfType<PieceCleared>().Select(c => c.At));
            Assert.IsFalse(r.Events.OfType<PieceCleared>().Any(c => c.PieceId == taped.Id), "the taped piece is not cleared");
            Assert.AreEqual(1, r.Events.OfType<TapeCut>().Count());
            Assert.AreSame(taped, g.Board[P(0, 1)].Piece);
            Assert.AreEqual(remaining, g.Board[P(0, 1)].Tape);
            Assert.AreEqual(after, BoardText.Format(g.Board));
        }

        [Test]
        public void Match_NextToATapedPiece_LeavesTheTape()
        {
            // The taped green touches the cleared row from above and is not part of the match.
            var g = Game("G~ R B\nR B R\nB R Y", "", "Y G", "P");
            var r = g.TrySwap(P(1, 1), P(1, 2));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(0, r.Events.OfType<TapeCut>().Count());
            Assert.AreEqual(1, g.Board[P(0, 2)].Tape);
        }

        [Test]
        public void Match_OnADarkTapedCell_LightsOnlyWhenThePieceGoes()
        {
            var g = Game("G R B\nR!~ B R\nB R Y", "", "B", "P");
            var r = g.TrySwap(P(1, 1), P(1, 2));
            Assert.IsFalse(r.Events.OfType<DarkLit>().Any(), "the piece is still there");
            Assert.IsTrue(g.Board[P(0, 1)].Dark);
        }

        [Test]
        public void FreedPiece_IsAnOrdinaryPieceAgain()
        {
            var b = BoardText.Parse("R~\nG\n_");
            var red = b[P(0, 2)].Piece;
            var source = new ScriptedPieceSource("Y");
            Gravity.Settle(b, source, new List<BoardEvent>());
            Assert.AreEqual("R~\n_\nG", BoardText.Format(b), "precondition: taped, it hangs over the hole");
            // One hit cuts the only layer; then the piece falls like any other and the column refills.
            EffectResolver.HitCells(Ctx(b), new[] { P(0, 2) }, ClearCause.Special);
            Gravity.Settle(b, source, new List<BoardEvent>());
            Assert.AreEqual("Y\nR\nG", BoardText.Format(b));
            Assert.AreSame(red, b[P(0, 1)].Piece);
        }

        // ---- 4. Specials made by a match that holds a taped piece ----

        [Test]
        public void FourInLine_WithATapedPiece_PutsTheSpecialOnTheSwapCell()
        {
            var g = Game("B Y R Y\nR~ R G R", "", "P", "", "P");
            var taped = g.Board[P(0, 0)].Piece;
            var r = g.TrySwap(P(2, 1), P(2, 0));
            Assert.IsTrue(r.Accepted);
            var made = r.Events.OfType<SpecialCreated>().Single();
            Assert.AreEqual(P(2, 0), made.At);
            Assert.AreEqual(SpecialKind.Spotlight, made.Piece.Special);
            Assert.AreEqual(3, StepWith<SpecialCreated>(r).OfType<PieceCleared>().Count());
            Assert.AreSame(taped, g.Board[P(0, 0)].Piece);
            Assert.AreEqual("B P G P\nR Y V Y", BoardText.Format(g.Board));
        }

        [Test]
        public void Cascade_SpecialNeverLandsOnATapedCell()
        {
            // The four reds are found by the cascade (no swap cell). A four-line puts its special on its second
            // cell, which is taped here: the special goes to the first cleared cell instead.
            var g = Game("G B Y B P\nR R~ R R G", new RandomPieceSource(new SeededRandom(7), 5));
            var r = g.ClearCells(new[] { P(4, 1) });
            var made = r.Events.OfType<SpecialCreated>().First();
            Assert.AreEqual(P(0, 0), made.At);
            var step = StepWith<SpecialCreated>(r);
            Assert.AreEqual(P(1, 0), step.OfType<TapeCut>().Single().At);
            CollectionAssert.AreEqual(new[] { P(0, 0), P(2, 0), P(3, 0) }, step.OfType<PieceCleared>().Select(c => c.At));
            Assert.AreEqual(5, step.Count, "three clears, one cut, one special: nothing else in the step");
        }

        [Test]
        public void Match_OfOnlyTapedPieces_CutsThemAll_AndMakesNoSpecial()
        {
            var g = Game("G B Y B\nR~ R~ R~ R~", new RandomPieceSource(new SeededRandom(7), 5));
            var r = g.ClearCells(new[] { P(0, 1) });
            var step = StepWith<TapeCut>(r);
            Assert.AreEqual(4, step.OfType<TapeCut>().Count());
            Assert.AreEqual(0, step.OfType<PieceCleared>().Count());
            Assert.AreEqual(0, step.OfType<SpecialCreated>().Count());
            // Freed, the four reds are an ordinary match on the next pass.
            var events = r.Events.ToList();
            var start = events.FindIndex(events.FindLastIndex(e => e is TapeCut), e => e is StepEnd) + 1;
            var next = events.GetRange(start, events.FindIndex(start, e => e is StepEnd) - start);
            CollectionAssert.AreEqual(new[] { P(0, 0), P(1, 0), P(2, 0), P(3, 0) }, next.OfType<PieceCleared>().Select(c => c.At));
            Assert.AreEqual(1, next.OfType<SpecialCreated>().Count());
            Assert.AreEqual(0, MatchFinder.Find(g.Board).Count);
        }

        // ---- 5. Hits cut one layer and leave the piece ----

        [Test]
        public void Hit_OnATapedPiece_CutsOneLayer_InsteadOfClearing()
        {
            var b = BoardText.Parse("R= G~ B");
            var red = b[P(0, 0)].Piece;
            var ctx = Ctx(b);
            EffectResolver.HitCells(ctx, b.AllPositions(), ClearCause.Special);
            Assert.AreEqual("R~ G _", BoardText.Format(b));
            Assert.AreSame(red, b[P(0, 0)].Piece);
            CollectionAssert.AreEqual(new[] { "TapeCut (0,0) 1", "TapeCut (1,0) 0" }, ctx.Events.OfType<TapeCut>().Select(e => e.ToString()));
            Assert.AreEqual(1, ctx.CountOf<PieceCleared>());
            EffectResolver.HitCells(ctx, new[] { P(1, 0) }, ClearCause.Special);
            Assert.AreEqual("R~ _ _", BoardText.Format(b), "a freed piece is cleared by the next hit");
        }

        [Test]
        public void Hit_OnADarkTapedCell_LightsOnlyWhenThePieceGoes()
        {
            var b = BoardText.Parse("R!~");
            var ctx = Ctx(b);
            EffectResolver.HitCells(ctx, new[] { P(0, 0) }, ClearCause.Special);
            Assert.AreEqual("R!", BoardText.Format(b));
            Assert.AreEqual(0, ctx.CountOf<DarkLit>());
            EffectResolver.HitCells(ctx, new[] { P(0, 0) }, ClearCause.Special);
            Assert.AreEqual("_", BoardText.Format(b));
            Assert.AreEqual(1, ctx.CountOf<DarkLit>());
        }

        [Test]
        public void Special_ReachingATapedPiece_CutsOneLayer()
        {
            var b = BoardText.Parse("Y= H P");
            var ctx = Ctx(b);
            EffectResolver.Activate(ctx, P(1, 0));
            Assert.AreEqual("Y~ _ _", BoardText.Format(b));
            Assert.AreEqual("TapeCut (0,0) 1", ctx.Events.OfType<TapeCut>().Single().ToString());
        }

        [Test]
        public void Machine_And_Booster_CutOneLayer_AndKeepThePiece()
        {
            var g = Game("Y P R\nB G= P\nR Y B", new RandomPieceSource(new SeededRandom(7), 5));
            var green = g.Board[P(1, 1)].Piece;
            var r = g.UseMachine(P(1, 1));
            var first = r.Events.Take(r.Events.ToList().FindIndex(e => e is StepEnd)).ToList();
            Assert.AreEqual("TapeCut (1,1) 1", first.OfType<TapeCut>().Single().ToString());
            Assert.AreEqual(8, first.OfType<PieceCleared>().Count());
            Assert.AreSame(green, g.Board[P(1, 1)].Piece);

            r = g.UseBooster(BoosterKind.ClapperSnap, P(1, 1));
            CollectionAssert.AreEqual(new[] { "BoosterUsed ClapperSnap (1,1) area=1", "TapeCut (1,1) 0", "StepEnd" }, r.Events.Take(3).Select(e => e.ToString()));
            Assert.AreSame(green, g.Board[P(1, 1)].Piece);
            Assert.AreEqual(0, g.Board[P(1, 1)].Tape);
        }

        [Test]
        public void Clapper_CutsTapedPiecesOfItsColour()
        {
            var b = BoardText.Parse("R= G R\nK R B");
            var ctx = Ctx(b);
            EffectResolver.Activate(ctx, P(0, 0), PieceColor.Red);
            Assert.AreEqual("R~ G _\n_ _ B", BoardText.Format(b));
            Assert.AreEqual(1, ctx.CountOf<TapeCut>());
        }

        [Test]
        public void ClapperCombo_NeverConvertsATapedPiece()
        {
            var b = BoardText.Parse("R~ R G\nK H B");
            var taped = b[P(0, 1)].Piece;
            var ctx = Ctx(b);
            ComboResolver.Resolve(ctx, P(0, 0), P(1, 0));
            Assert.IsFalse(ctx.Events.OfType<PieceConverted>().Any(c => c.PieceId == taped.Id));
            Assert.AreSame(taped, b[P(0, 1)].Piece);
            Assert.IsFalse(b[P(0, 1)].Piece.IsSpecial);
        }

        // ---- 6. Gravity ----

        [Test]
        public void Gravity_TapedPiece_StaysPut_AndNothingSpawnsThroughIt()
        {
            var (board, events) = Settle("R~\n_\nG", "B");
            Assert.AreEqual("R~\n_\nG", BoardText.Format(board));
            Assert.AreEqual(0, events.Count);
        }

        private static string Shape(BoardEvent e) =>
            e is PieceMoved m ? "moved " + string.Join(">", m.Path)
            : e is PieceSpawned s ? $"spawned {s.Piece.Color} col={s.Column} " + string.Join(">", s.Path)
            : e.ToString();

        // '@' is the blocker: one cardboard layer in one run, a taped purple piece in the other.
        [TestCase("R G\n@ B\n_ Y", "|R")]
        [TestCase("@ G R\n_ _ B\n_ Y _", "|G P G|P")]
        [TestCase("R 2 Y\n@ 2 B\nR _ P", "||G")]
        [TestCase("G @ Y\n_ _ _\nR _ B", "Y P||P Y")]
        public void Gravity_Tape_BlocksExactlyLikeCardboard(string layout, string feed)
        {
            foreach (var tape in new[] { "P~", "P=" })
            {
                var (cardboard, cardboardEvents) = Settle(layout.Replace("@", "1"), feed.Split('|'));
                var (taped, tapedEvents) = Settle(layout.Replace("@", tape), feed.Split('|'));
                Assert.AreEqual(BoardText.Format(cardboard), BoardText.Format(taped).Replace(tape, "1"));
                CollectionAssert.AreEqual(cardboardEvents.Select(Shape), tapedEvents.Select(Shape));
            }
        }

        [Test]
        public void EmptyTapedCell_OnAnUnfilledLayout_IsInert()
        {
            // "_~" is for the generator to fill. Left empty, nothing falls into it and the game does not wait for it.
            var (board, events) = Settle("G\n_~", "B");
            Assert.AreEqual("G\n_~", BoardText.Format(board));
            Assert.AreEqual(0, events.Count);

            var g = Game("R G= B\n_~ Y P", new RandomPieceSource(new SeededRandom(7), 5));
            var all = g.ClearCells(new[] { P(1, 1) }).Events.ToList(); // only cuts tape: nothing has to fall
            Assert.IsNull(g.Board[P(0, 0)].Piece);
            for (var i = 1; i < all.Count; i++)
                Assert.IsFalse(all[i] is StepEnd && all[i - 1] is StepEnd, $"empty step at {i}: {string.Join("|", all)}");
        }

        [Test]
        public void Gravity_TapedPiece_IsNotADiagonalSource()
        {
            // (1,0) is sealed by the cardboard above it. Its upper-left neighbour is taped, so the upper-right one comes.
            var (board, _) = Settle("R 2 Y\nG~ 2 B\nR _ P", "", "", "P");
            Assert.AreEqual("R 2 P\nG~ 2 Y\nR B P", BoardText.Format(board));
        }

        // ---- 7. Moves, shuffle, generator ----

        [Test]
        public void MoveFinder_TapedPieces_MatchInPlaceButAreNotMoved()
        {
            Assert.IsTrue(MoveFinder.HasAnyMove(BoardText.Parse("R G R\nB R B")), "precondition: a move without tape");
            Assert.IsFalse(MoveFinder.HasAnyMove(BoardText.Parse("R G R\nB R~ B")), "a taped piece cannot be swapped");
            Assert.IsFalse(MoveFinder.HasAnyMove(BoardText.Parse("R G= R\nB R B")), "nor swapped with");
            Assert.IsNull(MoveFinder.FindAny(BoardText.Parse("R G R\nB R~ B")));
            // Unlike a covered piece, a taped one completes a match from where it lies.
            Assert.AreEqual((P(1, 0), P(1, 1)), MoveFinder.FindAny(BoardText.Parse("R G R~\nB R B")));
            Assert.AreEqual((P(1, 0), P(1, 1)), MoveFinder.FindAny(BoardText.Parse("R= G R~\nB R B")));
        }

        [Test]
        public void MoveFinder_Move_IsAcceptedByTheGame()
        {
            var g = Game("R= G R~\nB R B", new RandomPieceSource(new SeededRandom(7), 5));
            var m = MoveFinder.FindAny(g.Board).Value;
            var r = g.TrySwap(m.a, m.b);
            Assert.IsTrue(r.Accepted);
            CollectionAssert.AreEqual(new[] { "TapeCut (0,1) 1", "TapeCut (2,1) 0" },
                StepWith<TapeCut>(r).OfType<TapeCut>().Select(e => e.ToString()));
        }

        [Test]
        public void Shuffle_LeavesTapedPiecesWhereTheyAre()
        {
            for (uint s = 1; s <= 20; s++)
            {
                var b = BoardText.Parse("R G B Y\nB Y~ R G\nR G B= Y\nB Y R G");
                var taped = new[] { P(1, 2), P(2, 1) }.ToDictionary(p => p, p => b[p].Piece);
                var events = new List<BoardEvent>();
                Assert.IsTrue(Shuffler.Shuffle(b, new SeededRandom(s), events), $"seed {s}");
                Assert.IsTrue(events.OfType<Shuffled>().Any(), $"seed {s}: precondition, a permutation");
                foreach (var entry in taped)
                    Assert.AreSame(entry.Value, b[entry.Key].Piece, $"seed {s}: taped piece moved from {entry.Key}");
                Assert.AreEqual(1, b[P(1, 2)].Tape, $"seed {s}");
                Assert.AreEqual(2, b[P(2, 1)].Tape, $"seed {s}");
                var movedIds = events.OfType<Shuffled>().SelectMany(e => e.Moves).Select(m => m.pieceId).ToList();
                Assert.IsFalse(taped.Values.Any(p => movedIds.Contains(p.Id)), $"seed {s}: a taped piece is in the shuffle");
                Assert.AreEqual(0, MatchFinder.Find(b).Count, $"seed {s}: taped pieces count for matches");
                Assert.IsTrue(MoveFinder.HasAnyMove(b), $"seed {s}");
            }
        }

        [Test]
        public void Shuffle_RecolourFallback_KeepsTapedPieces()
        {
            // Every free piece has its own colour, so no permutation has a move and the shuffle recolours.
            var recoloured = 0;
            for (uint s = 1; s <= 20; s++)
            {
                var b = BoardText.Parse("R~ G B\nY R P");
                var taped = b[P(0, 1)].Piece;
                var events = new List<BoardEvent>();
                if (!Shuffler.Shuffle(b, new SeededRandom(s), events)) continue;
                if (events.OfType<Shuffled>().Any()) continue; // the taped red gave a permutation a move
                recoloured++;
                Assert.AreSame(taped, b[P(0, 1)].Piece, $"seed {s}");
                Assert.AreEqual(1, b[P(0, 1)].Tape, $"seed {s}");
                Assert.IsFalse(events.OfType<PieceConverted>().Any(c => c.PieceId == taped.Id), $"seed {s}");
                Assert.AreEqual(0, MatchFinder.Find(b).Count, $"seed {s}");
            }
            Assert.Greater(recoloured, 0, "precondition: the fallback runs for some seed");
        }

        [Test]
        public void Deadlock_LastResortSpecial_NeverReplacesATapedPiece()
        {
            // No arrangement of a 2×2 board has a move, so a piece becomes a special: it must be the only free one.
            for (uint s = 1; s <= 20; s++)
            {
                var g = new Match3Game(BoardText.Parse("Y G~\nB~ R~"), new[] { Never }, 10, new ScriptedPieceSource("P"), new SeededRandom(s));
                var r = g.ClearCells(new[] { P(0, 1) });
                var given = r.Events.OfType<PieceConverted>().Where(c => c.Into.IsSpecial).ToList();
                Assert.AreEqual(1, given.Count, $"seed {s}: precondition, the last resort ran");
                Assert.AreEqual(P(0, 1), given[0].At, $"seed {s}");
            }
        }

        [Test]
        public void WinBonus_NeverConvertsATapedPiece()
        {
            for (uint s = 1; s <= 20; s++)
            {
                var g = new Match3Game(BoardText.Parse("Y~ P~ B~\nG R G\nB~ Y~ P~"), new[] { new Goal(GoalType.CollectColor, 1, PieceColor.Red) }, 6,
                    new RandomPieceSource(new SeededRandom(s), 5), new SeededRandom(s));
                var taped = g.Board.AllPositions().Where(p => g.Board[p].Tape > 0).ToList();
                var r = g.ClearCells(new[] { P(1, 1) });
                Assert.AreEqual(GameState.Won, g.State, "precondition");
                var converted = r.Events.OfType<PieceConverted>().ToList();
                Assert.Greater(converted.Count, 0, "precondition: the bonus ran");
                Assert.IsFalse(converted.Any(c => taped.Contains(c.At)), $"seed {s}");
            }
        }

        private const string TapeLayout =
            "_ _ _~ _ _ _\n" +
            "_ R= _ _ _~ _\n" +
            "_ _ _ _!= _~ _\n" +
            "_= _ _ 2 _ _\n" +
            "_ _ . _ _ _=\n" +
            "_ _~ _!~ _ _ _";

        [Test]
        public void Generator_FillsTapedCells_KeepsTheTape_AndLeavesNoMatch()
        {
            var layout = BoardText.Parse(TapeLayout);
            for (uint s = 1; s <= 100; s++)
            {
                var b = BoardGenerator.Create(GeneratorTests.Level(TapeLayout, 4, s), new SeededRandom(s));
                foreach (var p in b.AllPositions())
                {
                    Assert.AreEqual(layout[p].Tape, b[p].Tape, $"seed {s} {p}");
                    Assert.AreEqual(layout[p].Dark, b[p].Dark, $"seed {s} {p}");
                    if (b[p].Tape == 0) continue;
                    Assert.IsNotNull(b[p].Piece, $"seed {s}: taped cell {p} was left empty");
                    Assert.IsFalse(b[p].Piece.IsSpecial || b[p].Piece.IsProp, $"seed {s}: {b[p].Piece} under tape at {p}");
                    Assert.Less((int)b[p].Piece.Color, 4, $"seed {s} {p}");
                }
                Assert.AreEqual(PieceColor.Red, b[P(1, 4)].Piece.Color, $"seed {s}: a fixed taped piece changed");
                Assert.AreEqual(0, MatchFinder.Find(b).Count, $"seed {s}: taped pieces count for matches");
                Assert.IsTrue(MoveFinder.HasAnyMove(b), $"seed {s}");
            }
        }

        [Test]
        public void Generator_TapedCells_GetDifferentColoursAcrossSeeds()
        {
            var colours = Enumerable.Range(1, 40).Select(s =>
                BoardGenerator.Create(GeneratorTests.Level(TapeLayout, 4, (uint)s), new SeededRandom((uint)s))[P(2, 5)].Piece.Color).Distinct().Count();
            Assert.Greater(colours, 1, "a '_~' cell holds a generated piece, not a fixed one");
        }

        [Test]
        public void Refill_NeverSpawnsTape()
        {
            var level = GeneratorTests.Level(TapeLayout, 4, 11, 30);
            var g = Match3Game.FromLevel(level);
            var layers = g.Board.AllPositions().Sum(p => g.Board[p].Tape);
            for (var i = 0; i < 30 && g.State == GameState.Playing; i++)
            {
                var m = MoveFinder.FindAny(g.Board).Value;
                var r = m.a == m.b ? g.Tap(m.a) : g.TrySwap(m.a, m.b);
                Assert.IsTrue(r.Accepted);
                var now = g.Board.AllPositions().Sum(p => g.Board[p].Tape);
                Assert.AreEqual(layers - r.Events.OfType<TapeCut>().Count(), now, $"move {i}: tape only ever goes away, one layer per cut");
                layers = now;
            }
        }

        [Test]
        public void Levels_WithTape_PlayOut()
        {
            for (uint s = 1; s <= 40; s++)
                PlayOut(GeneratorTests.Level(TapeLayout, 4 + (int)(s % 2), s, 25, new Goal(GoalType.CutTape, 13)), $"tape seed {s}");
        }

        // ---- 8. Drone ----

        private static readonly HashSet<GridPos> None = new HashSet<GridPos>();

        [Test]
        public void Drone_WithACutTapeGoal_GoesForTape()
        {
            // The cardboard is an obstacle too, but only the tape serves the goal.
            var b = BoardText.Parse("R R R\n2 Y= R\nR R R");
            var goals = new[] { new Goal(GoalType.CutTape, 1) };
            for (uint s = 1; s <= 10; s++) Assert.AreEqual(P(1, 1), DroneTargeting.Pick(b, goals, new SeededRandom(s), None));
        }

        [Test]
        public void Drone_WithoutGoalCells_PrefersTapeToAPlainPiece()
        {
            var b = BoardText.Parse("R R R\nR Y~ R\nR R R");
            for (uint s = 1; s <= 10; s++) Assert.AreEqual(P(1, 1), DroneTargeting.Pick(b, new Goal[0], new SeededRandom(s), None));
        }

        [Test]
        public void Drone_CollectAndDarkGoals_AreNotServedByATapedPiece()
        {
            // A hit on the taped yellow only cuts tape: it collects nothing and lights nothing.
            var b = BoardText.Parse("Y!~ R R\nR Y R");
            var goals = new[] { new Goal(GoalType.CollectColor, 5, PieceColor.Yellow), new Goal(GoalType.LightAllDark, 1) };
            for (uint s = 1; s <= 10; s++) Assert.AreEqual(P(1, 0), DroneTargeting.Pick(b, goals, new SeededRandom(s), None));
        }

        // ---- 9. Goal and validator ----

        [Test]
        public void GoalType_NewGoals_AreAppended_SoStoredValuesKeepTheirMeaning()
        {
            CollectionAssert.AreEqual(new[] { "CollectColor", "ClearCardboard", "LightAllDark", "OpenCurtains", "CutTape", "DropProps", "ClearGels", "ClearSandbags" },
                Enum.GetNames(typeof(GoalType)));
        }

        [Test]
        public void GoalTracker_CountsEveryCutLayer_ForCutTapeOnly()
        {
            var board = BoardText.Parse("R= G#\nB Y");
            var tracker = new GoalTracker(new[] { new Goal(GoalType.CutTape, 2), new Goal(GoalType.OpenCurtains, 1) }, board);
            var output = new List<BoardEvent>();
            tracker.Observe(new TapeCut(P(0, 1), 1), output);
            Assert.AreEqual("GoalProgressed 0 1", string.Join("|", output));
            tracker.Observe(new CurtainOpened(P(1, 1)), output);
            Assert.AreEqual("GoalProgressed 0 1|GoalProgressed 1 0", string.Join("|", output));
            Assert.IsFalse(tracker.AllDone);
            tracker.Observe(new TapeCut(P(0, 1), 0), output);
            Assert.IsTrue(tracker.AllDone);
        }

        [Test]
        public void Game_CutTapeGoal_IsWonWhenTheLastLayerIsCut()
        {
            var g = Game("R G= B\nG B R", new RandomPieceSource(new SeededRandom(7), 5), new Goal(GoalType.CutTape, 2));
            var first = g.ClearCells(new[] { P(1, 1) }).Events.ToList();
            Assert.AreEqual("TapeCut (1,1) 1|GoalProgressed 0 1", string.Join("|", first.Take(2)));
            Assert.AreEqual(GameState.Playing, g.State);
            g.ClearCells(new[] { P(1, 1) });
            Assert.AreEqual(GameState.Won, g.State);
        }

        private const string TapeLevel = "_ _ _ _ _\n_ _= _ _ _\n_ _ _ _ _\n_ R~ _ _ _\n_ _ _ _ _";

        private static LevelData L(string layout, params Goal[] goals) => new LevelData("t", 5, 5, layout, 5, 20, goals, 7);

        private static void AssertError(LevelData level, string fragment)
        {
            var errors = LevelValidator.Validate(level);
            Assert.IsTrue(errors.Any(e => e.Contains(fragment)), $"expected an error containing '{fragment}', got: {string.Join(" | ", errors)}");
        }

        [Test]
        public void Validator_CutTapeGoal_UpToTheLayerCount_IsValid()
        {
            CollectionAssert.IsEmpty(LevelValidator.Validate(L(TapeLevel, new Goal(GoalType.CutTape, 3))));
            CollectionAssert.IsEmpty(LevelValidator.Validate(L(TapeLevel, new Goal(GoalType.CollectColor, 5, PieceColor.Red))), "tape needs no goal");
        }

        [Test]
        public void Validator_CutTapeGoal_AboveTheLayerCount_IsAnError()
        {
            AssertError(L(TapeLevel, new Goal(GoalType.CutTape, 4)), "Film bandı hedefi");
        }

        [Test]
        public void Validator_CutTapeGoal_TargetZero_IsAnError()
        {
            AssertError(L(TapeLevel, new Goal(GoalType.CutTape, 0)), "en az 1");
        }

        [Test]
        public void Validator_TapeUnderACurtain_IsAnError()
        {
            var goal = new Goal(GoalType.CollectColor, 10, PieceColor.Red);
            AssertError(L(TapeLevel.Replace("R~", "R#~"), goal), "aynı karede");
            AssertError(L(TapeLevel.Replace("_=", "_#="), goal), "aynı karede");
            Assert.IsFalse(LevelValidator.Validate(L(TapeLevel.Replace("_ _ _ _ _\n_ R~", "_ _# _ _ _\n_ R~"), goal)).Any(e => e.Contains("aynı karede")),
                "tape and curtain on different cells are fine");
        }

        [Test]
        public void Validator_TapeOnGapCardboardOrSpecial_IsAnError()
        {
            var goal = new Goal(GoalType.CollectColor, 10, PieceColor.Red);
            foreach (var bad in new[] { ".~", "2=", "H~" })
                AssertError(L(TapeLevel.Replace("R~", bad), goal), "tape");
        }

        [Test]
        public void Validator_ReadyMatchThroughATapedPiece_IsAnError()
        {
            AssertError(L("R R~ R _ _\n_ _ _ _ _\n_ _ _ _ _\n_ _ _ _ _\n_ _ _ _ _", new Goal(GoalType.CollectColor, 10, PieceColor.Red)), "eşleşme");
        }

        // ---- 10. Level editor ----

        [Test]
        public void LayoutEditing_ToggleTape_CyclesNoneOneTwo()
        {
            const string layout = "R! 2 H\n_ . G";
            var one = LayoutEditing.ToggleTape(layout, P(0, 1));
            Assert.AreEqual("R!~ 2 H\n_ . G", one);
            var two = LayoutEditing.ToggleTape(one, P(0, 1));
            Assert.AreEqual("R!= 2 H\n_ . G", two);
            Assert.AreEqual(layout, LayoutEditing.ToggleTape(two, P(0, 1)));
            Assert.AreEqual("R! 2 H\n_~ . G", LayoutEditing.ToggleTape(layout, P(0, 0)), "the random cell takes tape too");
            Assert.AreEqual("R! 2 H\n_ . G~", LayoutEditing.ToggleTape(layout, P(2, 0)));
        }

        [Test]
        public void LayoutEditing_ToggleTape_OnlyWherePiecesCanBeTaped()
        {
            const string layout = "2 H Q\n. K 3";
            foreach (var p in BoardText.Parse(layout).AllPositions())
                Assert.AreEqual(layout, LayoutEditing.ToggleTape(layout, p), p.ToString());
        }

        [Test]
        public void LayoutEditing_TapeAndCurtain_ReplaceEachOther()
        {
            Assert.AreEqual("R!~", LayoutEditing.ToggleTape("R!#", P(0, 0)));
            Assert.AreEqual("R!#", LayoutEditing.ToggleCurtain("R!=", P(0, 0)));
            Assert.AreEqual("R!", LayoutEditing.ToggleCurtain("R!#", P(0, 0)));
        }

        [Test]
        public void LayoutEditing_ToggleDark_KeepsTheTape()
        {
            Assert.AreEqual("R!~", LayoutEditing.ToggleDark("R~", P(0, 0)));
            Assert.AreEqual("_=", LayoutEditing.ToggleDark("_!=", P(0, 0)));
        }

        [Test]
        public void LayoutEditing_Paint_KeepsTheTapeWhereAllowed()
        {
            Assert.AreEqual("G~", LayoutEditing.Paint("R~", P(0, 0), "G"));
            Assert.AreEqual("_!=", LayoutEditing.Paint("R!=", P(0, 0), "_"));
            Assert.AreEqual("H!", LayoutEditing.Paint("R!~", P(0, 0), "H"));
            Assert.AreEqual("Q", LayoutEditing.Paint("R~", P(0, 0), "Q"));
            Assert.AreEqual("1", LayoutEditing.Paint("R!=", P(0, 0), "1"));
            Assert.AreEqual(".", LayoutEditing.Paint("_~", P(0, 0), "."));
        }
    }
}
