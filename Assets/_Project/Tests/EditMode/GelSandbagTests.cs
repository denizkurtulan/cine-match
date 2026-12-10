using System;
using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    /// <summary>
    /// Colour gels and sandbags: single-layer blocks that hold no piece. A gel breaks to a match of its own colour next
    /// to it or to any hit; a sandbag only to a hit.
    /// </summary>
    public class GelSandbagTests
    {
        private static readonly Goal Never = new Goal(GoalType.CollectColor, 999, PieceColor.Purple);

        private static Match3Game Game(string layout, string[] feed, params Goal[] goals) =>
            new Match3Game(BoardText.Parse(layout), goals.Length > 0 ? goals : new[] { Never }, 10, new ScriptedPieceSource(feed),
                new SeededRandom(1), machines: 1);

        // Feeds without blue, alternating so they line up no group of their own.
        private static readonly string[] Feed = { "Y P Y P Y P Y P", "P Y P Y P Y P Y", "Y P Y P Y P Y P" };

        // Long alternating feeds for moves that clear much of the board.
        private static string[] LongFeed(int columns) => Enumerable.Range(0, columns)
            .Select(x => string.Join(" ", Enumerable.Range(0, 16).Select(i => (x + i) % 2 == 0 ? "B" : "Y"))).ToArray();

        private static List<BoardEvent> ClearStep(MoveResult r)
        {
            var events = r.Events.ToList();
            var first = events.FindIndex(e => e is StepEnd); // ends the swap step
            var second = events.FindIndex(first + 1, e => e is StepEnd);
            return events.GetRange(first + 1, second - first - 1);
        }

        // ---- 1. Cell and BoardText ----

        [Test]
        public void Cell_GelAndSandbag_AreNotPlayable_AndClone()
        {
            var gel = new Cell { Gel = PieceColor.Green };
            var bag = new Cell { Sandbag = true };
            Assert.IsFalse(gel.IsPlayable);
            Assert.IsFalse(bag.IsPlayable);
            Assert.AreEqual(PieceColor.Green, gel.Clone().Gel);
            Assert.IsTrue(bag.Clone().Sandbag);
            Assert.IsNull(new Cell().Clone().Gel);
            Assert.IsFalse(new Cell().Clone().Sandbag);
        }

        [Test]
        public void Parse_GelLetters_AreTheColoursInOrder_AndSIsASandbag()
        {
            var b = BoardText.Parse("r y b g p\nS _ R 1 .");
            for (var i = 0; i < 5; i++)
            {
                Assert.AreEqual((PieceColor)i, b[P(i, 1)].Gel, "rybgp"[i].ToString());
                Assert.IsNull(b[P(i, 1)].Piece);
            }
            Assert.IsTrue(b[P(0, 0)].Sandbag);
            Assert.IsNull(b[P(0, 0)].Piece);
            Assert.IsNull(b[P(0, 0)].Gel);
            Assert.IsFalse(b[P(1, 0)].Sandbag);
            Assert.AreEqual(PieceColor.Red, b[P(2, 0)].Piece.Color);
        }

        [Test]
        public void Format_RoundTrips()
        {
            const string t = "r y b g p\nS _ R! 1 .\nG# S p Y= _";
            Assert.AreEqual(t, BoardText.Format(BoardText.Parse(t)));
        }

        [Test]
        public void Parse_SuffixOnGelOrSandbag_Throws()
        {
            StringAssert.Contains("dark tile", Assert.Throws<FormatException>(() => BoardText.Parse("r!")).Message);
            StringAssert.Contains("dark tile", Assert.Throws<FormatException>(() => BoardText.Parse("S!")).Message);
            StringAssert.Contains("curtain", Assert.Throws<FormatException>(() => BoardText.Parse("g#")).Message);
            StringAssert.Contains("curtain", Assert.Throws<FormatException>(() => BoardText.Parse("S#")).Message);
            StringAssert.Contains("tape", Assert.Throws<FormatException>(() => BoardText.Parse("b~")).Message);
            StringAssert.Contains("tape", Assert.Throws<FormatException>(() => BoardText.Parse("S=")).Message);
            Assert.Throws<FormatException>(() => BoardText.Parse("s"), "lowercase s is no token");
        }

        [Test]
        public void Events_ToString_NameTheCell()
        {
            Assert.AreEqual("GelBroken " + P(1, 2) + " Blue", new GelBroken(P(1, 2), PieceColor.Blue).ToString());
            Assert.AreEqual("SandbagBroken " + P(1, 2), new SandbagBroken(P(1, 2)).ToString());
        }

        [Test]
        public void LayoutEditing_PaintsGelsAndSandbags_WithoutMarks_AndTogglesLeaveThem()
        {
            Assert.AreEqual("r", LayoutEditing.Paint("R!#", P(0, 0), "r"));
            Assert.AreEqual("S", LayoutEditing.Paint("_!~", P(0, 0), "S"));
            Assert.AreEqual("G!", LayoutEditing.Paint("r", P(0, 0), "G!"));
            foreach (var t in new[] { "p", "S" })
            {
                Assert.AreEqual(t, LayoutEditing.ToggleDark(t, P(0, 0)), t);
                Assert.AreEqual(t, LayoutEditing.ToggleCurtain(t, P(0, 0)), t);
                Assert.AreEqual(t, LayoutEditing.ToggleTape(t, P(0, 0)), t);
            }
        }

        // ---- 2. A match next to a gel ----

        [Test]
        public void AdjacentMatch_BreaksGelsOfItsColourOnly_OncePerGel()
        {
            // The L of reds touches the red gel (0,1) twice; the blue gel (2,1) touches it too.
            var b = BoardText.Parse("r R b\nR R G");
            var ctx = Ctx(b);
            EffectResolver.BreakAdjacentGels(ctx, new[] { P(0, 0), P(1, 0), P(1, 1) }, PieceColor.Red);
            Assert.IsNull(b[P(0, 1)].Gel);
            Assert.AreEqual(PieceColor.Blue, b[P(2, 1)].Gel);
            Assert.AreEqual("GelBroken " + P(0, 1) + " Red", ctx.Events.Single().ToString());
        }

        [Test]
        public void SwapMatch_NextToAGelOfItsColour_BreaksIt_AnotherColourStays()
        {
            // Swapping the blue up lines up three reds in the middle row: the red gel under its left end breaks, the
            // blue gel over its right end stays.
            var g = Game("G R b\nR B R\nr Y P", Feed, new Goal(GoalType.ClearGels, 2));
            var r = g.TrySwap(P(1, 1), P(1, 2));
            Assert.IsTrue(r.Accepted);
            var step = ClearStep(r);
            Assert.AreEqual(3, step.OfType<PieceCleared>().Count(), "precondition: a row of three reds");
            Assert.AreEqual("GelBroken " + P(0, 0) + " Red", step.OfType<GelBroken>().Single().ToString());
            Assert.AreEqual(1, r.Events.OfType<GelBroken>().Count());
            Assert.AreEqual(PieceColor.Blue, g.Board[P(2, 2)].Gel);
            Assert.IsNotNull(g.Board[P(0, 0)].Piece, "the cell is open again: a piece falls into it");
            Assert.AreEqual("GoalProgressed 0 1", r.Events.OfType<GoalProgressed>().Single().ToString());
        }

        [Test]
        public void SwapMatch_NextToASandbag_LeavesIt()
        {
            var g = Game("G R S\nR B R\nS Y P", Feed, new Goal(GoalType.ClearSandbags, 1));
            var r = g.TrySwap(P(1, 1), P(1, 2));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(3, ClearStep(r).OfType<PieceCleared>().Count(), "precondition: a row of three reds");
            Assert.AreEqual(0, r.Events.OfType<SandbagBroken>().Count());
            Assert.IsTrue(g.Board[P(0, 0)].Sandbag);
            Assert.IsTrue(g.Board[P(2, 2)].Sandbag);
            Assert.AreEqual(GameState.Playing, g.State);
        }

        [Test]
        public void TrySwap_WithAGelOrASandbag_Rejected()
        {
            var g = Game("R r G\nB S Y", Feed);
            foreach (var (a, b) in new[] { (P(0, 1), P(1, 1)), (P(1, 1), P(2, 1)), (P(1, 0), P(0, 0)), (P(1, 1), P(1, 0)) })
                Assert.IsFalse(g.TrySwap(a, b).Accepted, $"{a}->{b}");
            Assert.AreEqual(10, g.MovesLeft);
        }

        // ---- 3. Hits break both ----

        [Test]
        public void Hit_BreaksAGelOfAnyColour_AndASandbag_LeavingTheCellEmpty()
        {
            var b = BoardText.Parse("p S R");
            var ctx = Ctx(b);
            EffectResolver.HitCells(ctx, new[] { P(0, 0), P(1, 0), P(1, 0) }, ClearCause.External);
            Assert.AreEqual("_ _ R", BoardText.Format(b));
            CollectionAssert.AreEqual(new[] { "GelBroken " + P(0, 0) + " Purple", "SandbagBroken " + P(1, 0) },
                ctx.Events.Select(e => e.ToString()));
        }

        [Test]
        public void Beam_PassesThroughGelsAndSandbags_BreakingEach()
        {
            var b = BoardText.Parse("H y R S G");
            EffectResolver.Activate(Ctx(b), P(0, 0));
            Assert.AreEqual("_ _ _ _ _", BoardText.Format(b));
        }

        [Test]
        public void ComboBoosterAndMachine_BreakSandbagsAndGels()
        {
            // Pyro + spotlight: three rows lit across, the sandbag and the gel among them.
            var g = Game("Y G Y G Y\nG S X H G\ng P Y P G", LongFeed(5));
            var r = g.TrySwap(P(2, 1), P(3, 1));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(1, r.Events.OfType<SandbagBroken>().Count(e => e.At == P(1, 1)));
            Assert.AreEqual(1, r.Events.OfType<GelBroken>().Count(e => e.At == P(0, 0)));

            g = Game("R Y B G\nG S P R\nB p Y B\nY B R P", LongFeed(4));
            var booster = g.UseBooster(BoosterKind.ClapperSnap, P(1, 2));
            Assert.AreEqual(1, booster.Events.OfType<SandbagBroken>().Count());
            var machine = g.UseMachine(P(1, 1));
            Assert.AreEqual(1, machine.Events.OfType<GelBroken>().Count(e => e.At == P(1, 1)));
        }

        // ---- 4. Goals ----

        [Test]
        public void GoalType_NewGoals_AreAppended()
        {
            Assert.AreEqual(6, (int)GoalType.ClearGels);
            Assert.AreEqual(7, (int)GoalType.ClearSandbags);
        }

        [Test]
        public void GoalTracker_CountsGelsAndSandbags_EachForItsOwnGoal()
        {
            var board = BoardText.Parse("r S\nb S");
            var tracker = new GoalTracker(new[] { new Goal(GoalType.ClearGels, 2), new Goal(GoalType.ClearSandbags, 2) }, board);
            var output = new List<BoardEvent>();
            tracker.Observe(new GelBroken(P(0, 1), PieceColor.Red), output);
            tracker.Observe(new CardboardDamaged(P(0, 0), 0), output);
            Assert.AreEqual("GoalProgressed 0 1", string.Join("|", output));
            tracker.Observe(new SandbagBroken(P(1, 1)), output);
            tracker.Observe(new SandbagBroken(P(1, 0)), output);
            tracker.Observe(new GelBroken(P(0, 0), PieceColor.Blue), output);
            Assert.AreEqual("GoalProgressed 0 1|GoalProgressed 1 1|GoalProgressed 1 0|GoalProgressed 0 0", string.Join("|", output));
            Assert.IsTrue(tracker.AllDone);
        }

        // ---- 5. Validator ----

        private const string Layout = "_ _ _ _ _\n_ r _ S _\n_ _ _ _ _\n_ S _ g _\n_ _ _ _ _";

        private static LevelData Level(string layout, int colors, params Goal[] goals) =>
            new LevelData("t", 5, 5, layout, colors, 20, goals, 7);

        private static void AssertError(LevelData level, string fragment)
        {
            var errors = LevelValidator.Validate(level);
            Assert.IsTrue(errors.Any(e => e.Contains(fragment)), $"expected an error containing '{fragment}', got: {string.Join(" | ", errors)}");
        }

        [Test]
        public void Validator_GelsAndSandbags_Valid()
        {
            CollectionAssert.IsEmpty(LevelValidator.Validate(Level(Layout, 4, new Goal(GoalType.ClearGels, 2), new Goal(GoalType.ClearSandbags, 2))));
        }

        [Test]
        public void Validator_GoalAboveTheCount_IsAnError()
        {
            AssertError(Level(Layout, 4, new Goal(GoalType.ClearGels, 3)), "Jel hedefi");
            AssertError(Level(Layout, 4, new Goal(GoalType.ClearSandbags, 3)), "Kum torbası hedefi");
            AssertError(Level(Layout, 4, new Goal(GoalType.ClearGels, 0)), "en az 1");
        }

        [Test]
        public void Validator_GelColourOutsideThePalette_IsAnError()
        {
            var goal = new Goal(GoalType.ClearGels, 1);
            AssertError(Level(Layout.Replace("g", "p"), 4, goal), "Jel rengi");
            CollectionAssert.IsEmpty(LevelValidator.Validate(Level(Layout.Replace("g", "p"), 5, goal)));
        }

        // ---- 6. Drones ----

        private static readonly HashSet<GridPos> None = new HashSet<GridPos>();

        [Test]
        public void Drone_PicksGelsAndSandbags_ForTheirGoals()
        {
            var b = BoardText.Parse("R r R\nR Y R\nR S R");
            for (uint s = 1; s <= 10; s++)
            {
                Assert.AreEqual(P(1, 2), DroneTargeting.Pick(b, new[] { new Goal(GoalType.ClearGels, 1) }, new SeededRandom(s), None));
                Assert.AreEqual(P(1, 0), DroneTargeting.Pick(b, new[] { new Goal(GoalType.ClearSandbags, 1) }, new SeededRandom(s), None));
                Assert.AreEqual(P(1, 1), DroneTargeting.Pick(b, new[] { new Goal(GoalType.CollectColor, 1, PieceColor.Yellow) }, new SeededRandom(s), None));
            }
        }

        [Test]
        public void Drone_WithoutGoals_TakesGelsAndSandbagsAsObstacles()
        {
            var b = BoardText.Parse("R r R\nR Y R\nR S R");
            var picks = Enumerable.Range(1, 20).Select(s => DroneTargeting.Pick(b, new Goal[0], new SeededRandom((uint)s), None)).Distinct().ToList();
            CollectionAssert.AreEquivalent(new GridPos?[] { P(1, 2), P(1, 0) }, picks);
        }

        // ---- 7. Gravity, moves and shuffles go around them ----

        private static (Board board, List<BoardEvent> events) Settle(string layout, params string[] feed)
        {
            var board = BoardText.Parse(layout);
            var events = new List<BoardEvent>();
            Gravity.Settle(board, new ScriptedPieceSource(feed), events);
            return (board, events);
        }

        private static string Shape(BoardEvent e) =>
            e is PieceMoved m ? "moved " + string.Join(">", m.Path)
            : e is PieceSpawned s ? $"spawned {s.Piece.Color} col={s.Column} " + string.Join(">", s.Path)
            : e.ToString();

        // '@' is the blocker: one cardboard layer in one run, a gel or a sandbag in the others.
        [TestCase("R G\n@ B\n_ Y", "|R")]
        [TestCase("@ G R\n_ _ B\n_ Y _", "|G P G|P")]
        [TestCase("R 2 Y\n@ 2 B\nR _ P", "||G")]
        [TestCase("G @ Y\n_ _ _\nR _ B", "Y P||P Y")]
        public void Gravity_GelsAndSandbags_BlockExactlyLikeCardboard(string layout, string feed)
        {
            var (cardboard, cardboardEvents) = Settle(layout.Replace("@", "1"), feed.Split('|'));
            foreach (var block in new[] { "g", "S" })
            {
                var (board, events) = Settle(layout.Replace("@", block), feed.Split('|'));
                Assert.AreEqual(BoardText.Format(cardboard), BoardText.Format(board).Replace(block, "1"), block);
                CollectionAssert.AreEqual(cardboardEvents.Select(Shape), events.Select(Shape), block);
            }
        }

        [Test]
        public void MovesAndShuffles_GoAroundGelsAndSandbags()
        {
            // The only would-be moves pass through the gel or the sandbag.
            Assert.IsFalse(MoveFinder.HasAnyMove(BoardText.Parse("R R r R\nG Y S B")));
            var b = BoardText.Parse("r Y B S\nG P R G\nY B G P\nB R S Y");
            var events = new List<BoardEvent>();
            Shuffler.Shuffle(b, new SeededRandom(3), events);
            Assert.AreEqual(PieceColor.Red, b[P(0, 3)].Gel);
            Assert.IsTrue(b[P(3, 3)].Sandbag && b[P(2, 0)].Sandbag);
            Assert.IsNull(b[P(0, 3)].Piece);
            Assert.IsNull(b[P(3, 3)].Piece);
            var generated = BoardGenerator.Create(Level(Layout, 4, new Goal(GoalType.ClearGels, 1)), new SeededRandom(5));
            foreach (var p in generated.AllPositions())
                Assert.AreEqual(generated[p].IsPlayable, generated[p].Piece != null, p.ToString());
        }

        [Test]
        public void Autoplay_HandlesGelsAndSandbags()
        {
            const string layout = "_ _ _ _ _ _\n_ r _ _ S _\n_ _ _ _ _ _\n_ S _ _ b _\n_ _ y S _ _\n_ _ _ _ _ _";
            var goals = new[] { new Goal(GoalType.ClearGels, 3), new Goal(GoalType.ClearSandbags, 3) };
            for (uint seed = 1; seed <= 20; seed++)
                LevelAutoplayTests.Autoplay(new LevelData("gels and sandbags", 6, 6, layout, 4 + (int)(seed % 2), 30, goals, seed),
                    $"gels and sandbags seed {seed}");
        }
    }
}
