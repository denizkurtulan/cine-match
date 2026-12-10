using System;
using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    /// <summary>
    /// A lost prop is a piece without colour: it never matches and no hit removes it. It falls like any piece and is
    /// collected when it comes to rest on the bottom cell of its column.
    /// </summary>
    public class PropTests
    {
        private static readonly Goal Never = new Goal(GoalType.CollectColor, 999, PieceColor.Purple);

        private static Match3Game Game(string layout, IPieceSource source, params Goal[] goals) =>
            new Match3Game(BoardText.Parse(layout), goals.Length > 0 ? goals : new[] { Never }, 10, source, new SeededRandom(1), machines: 1);

        private static Match3Game Game(string layout, params string[] feed) => Game(layout, new ScriptedPieceSource(feed));

        private static IPieceSource Random(uint seed = 7) => new RandomPieceSource(new SeededRandom(seed), 5);

        private static List<GridPos> Props(Board b) => b.AllPositions().Where(p => b[p].Piece != null && b[p].Piece.IsProp).ToList();

        private static string Kinds(IEnumerable<BoardEvent> events) => string.Join(",", events.Select(e => e.GetType().Name));

        // ---- 1. Piece and text ----

        [Test]
        public void MakeProp_IsNeitherColouredNorSpecial()
        {
            var prop = Piece.MakeProp(7);
            Assert.AreEqual(7, prop.Id);
            Assert.IsTrue(prop.IsProp);
            Assert.IsFalse(prop.IsSpecial);
            Assert.IsFalse(prop.IsColored);
            Assert.AreEqual("Prop#7", prop.ToString());
            Assert.IsFalse(Piece.Colored(1, PieceColor.Red).IsProp);
            Assert.IsTrue(Piece.Colored(1, PieceColor.Red).IsColored);
            Assert.IsFalse(Piece.MakeSpecial(1, SpecialKind.Pyro).IsProp);
            Assert.IsFalse(Piece.MakeSpecial(1, SpecialKind.Pyro).IsColored);
        }

        [Test]
        public void BoardText_Q_IsAProp_AndRoundTrips()
        {
            const string t = "Q R Q!\nG Q# Q!#";
            var b = BoardText.Parse(t);
            Assert.IsTrue(b[P(0, 1)].Piece.IsProp);
            Assert.IsFalse(b[P(1, 1)].Piece.IsProp);
            Assert.IsTrue(b[P(2, 1)].Piece.IsProp && b[P(2, 1)].Dark);
            Assert.IsTrue(b[P(1, 0)].Piece.IsProp && b[P(1, 0)].Curtain);
            Assert.AreEqual(t, BoardText.Format(b));
            Assert.AreEqual(5, b.AllPositions().Select(p => b[p].Piece.Id).Distinct().Count() - 1, "props take ids like any piece");
        }

        [Test]
        public void PropCollected_ToString_And_CatalogName()
        {
            Assert.AreEqual("PropCollected #3 (1,0)", new PropCollected(P(1, 0), 3).ToString());
            Assert.AreEqual("Lost prop", PieceCatalog.PropName);
        }

        // ---- 2. Props never match ----

        [Test]
        public void MatchFinder_NeverIncludesAProp()
        {
            Assert.AreEqual(0, MatchFinder.Find(BoardText.Parse("Q Q Q")).Count);
            Assert.AreEqual(0, MatchFinder.Find(BoardText.Parse("Q Q\nQ Q")).Count);
            Assert.AreEqual(0, MatchFinder.Find(BoardText.Parse("R Q R")).Count);
            Assert.AreEqual(0, MatchFinder.Find(BoardText.Parse("R R Q")).Count, "a prop is not a red piece");
            CollectionAssert.AreEqual(new[] { P(0, 0), P(1, 0), P(2, 0) }, MatchFinder.Find(BoardText.Parse("R R R Q")).Single().Cells);
        }

        [Test]
        public void MostCommonColour_And_Clapper_IgnoreProps()
        {
            Assert.AreEqual(PieceColor.Green, EffectResolver.MostCommonColor(BoardText.Parse("Q Q Q\nG G R")));
            var b = BoardText.Parse("Q R G\nK H B");
            var prop = b[P(0, 1)].Piece;
            var ctx = Ctx(b);
            ComboResolver.Resolve(ctx, P(0, 0), P(1, 0)); // clapper + spotlight converts the most common colour
            Assert.AreSame(prop, b[P(0, 1)].Piece);
            Assert.IsFalse(ctx.Events.OfType<PieceConverted>().Any(c => c.PieceId == prop.Id));
        }

        // ---- 3. Swaps ----

        [TestCase(2, 1, 2, 0, TestName = "Swap_PropDraggedDown_WhereTheColouredPieceMatches_Accepted")]
        [TestCase(2, 0, 2, 1, TestName = "Swap_ColouredPieceDraggedOntoAProp_WhereItMatches_Accepted")]
        public void Swap_WithAProp_WhenTheColouredPieceMatches(int ax, int ay, int bx, int by)
        {
            var g = Game("R R Q\nG B R", "Y", "P", "Y G");
            var prop = g.Board[P(2, 1)].Piece;
            var r = g.TrySwap(P(ax, ay), P(bx, by));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(9, g.MovesLeft);
            Assert.AreEqual("Swapped,StepEnd,PieceCleared,PieceCleared,PieceCleared,StepEnd", Kinds(r.Events.Take(6)));
            // The swap put the prop on the bottom row: it is collected once the board has settled.
            var collected = r.Events.OfType<PropCollected>().Single();
            Assert.AreEqual(P(2, 0), collected.At);
            Assert.AreEqual(prop.Id, collected.PieceId);
            Assert.AreEqual(0, Props(g.Board).Count);
        }

        [Test]
        public void Swap_WithAProp_WithoutAMatch_SwapsBack_NoMoveSpent()
        {
            const string layout = "R G Q\nG B R";
            var g = Game(layout);
            foreach (var (a, b) in new[] { (P(2, 1), P(2, 0)), (P(2, 0), P(2, 1)), (P(2, 1), P(1, 1)) })
            {
                var r = g.TrySwap(a, b);
                Assert.IsFalse(r.Accepted, $"{a}->{b}");
                Assert.AreEqual($"SwapRejected {a} {b}", string.Join("|", r.Events), $"{a}->{b}");
            }
            Assert.AreEqual(10, g.MovesLeft);
            Assert.AreEqual(layout, BoardText.Format(g.Board));
        }

        [Test]
        public void Swap_TwoProps_Rejected()
        {
            var g = Game("Q Q\nR G\nB Y");
            var r = g.TrySwap(P(0, 2), P(1, 2));
            Assert.IsFalse(r.Accepted);
            Assert.AreEqual("SwapRejected (0,2) (1,2)", string.Join("|", r.Events));
            Assert.AreEqual(10, g.MovesLeft);
        }

        [Test]
        public void Swap_PropWithASpecial_Rejected_AndTheSpecialDoesNotFire()
        {
            const string layout = "Q H\nR G\nB Y";
            var g = Game(layout);
            foreach (var (a, b) in new[] { (P(0, 2), P(1, 2)), (P(1, 2), P(0, 2)) })
            {
                var r = g.TrySwap(a, b);
                Assert.IsFalse(r.Accepted, $"{a}->{b}");
                Assert.AreEqual($"SwapRejected {a} {b}", string.Join("|", r.Events), $"{a}->{b}");
            }
            Assert.AreEqual(10, g.MovesLeft);
            Assert.AreEqual(layout, BoardText.Format(g.Board));
        }

        [Test]
        public void Tap_OnAProp_Rejected()
        {
            var g = Game("Q H\nR G\nB Y");
            var r = g.Tap(P(0, 2));
            Assert.IsFalse(r.Accepted);
            Assert.AreEqual(0, r.Events.Count);
            Assert.AreEqual(10, g.MovesLeft);
        }

        // ---- 4. Falling and collection ----

        [Test]
        public void Gravity_PropFallsLikeAPiece()
        {
            var board = BoardText.Parse("Q\n_\nG");
            var prop = board[P(0, 2)].Piece;
            var events = new List<BoardEvent>();
            Gravity.Settle(board, new ScriptedPieceSource("B"), events);
            Assert.AreEqual("B\nQ\nG", BoardText.Format(board));
            CollectionAssert.AreEqual(new[] { P(0, 2), P(0, 1) }, events.OfType<PieceMoved>().Single(m => m.PieceId == prop.Id).Path);
        }

        [Test]
        public void PropOnTheBottomCell_IsCollected_OnceTheBoardHasSettled_AndTheCellRefills()
        {
            var g = Game("G B Y\nQ R G", "Y", "", "P");
            var prop = g.Board[P(0, 0)].Piece;
            var r = g.ClearCells(new[] { P(2, 1) });
            // The hit, the refill, then the collection as a step of its own, then the column above falls in.
            Assert.AreEqual("PieceCleared,StepEnd,PieceSpawned,StepEnd,PropCollected,StepEnd,PieceMoved,PieceSpawned,StepEnd", Kinds(r.Events.Take(9)));
            Assert.AreEqual($"PropCollected #{prop.Id} (0,0)", r.Events[4].ToString());
            Assert.AreEqual(0, Props(g.Board).Count);
            foreach (var p in g.Board.AllPositions()) Assert.IsNotNull(g.Board[p].Piece, p.ToString());
        }

        [Test]
        public void ColumnBottom_IsTheLowestCellThatIsNotAGap()
        {
            // Column 0 ends at its top cell (gaps below): collected there. Column 1 has a cell under its gap, and
            // nothing passes a gap: the prop is not at the bottom and stays.
            var g = Game("Q Q G\n. . B\n. R Y", Random());
            var stuck = g.Board[P(1, 2)].Piece;
            var r = g.ClearCells(new[] { P(2, 2) });
            Assert.AreEqual(P(0, 2), r.Events.OfType<PropCollected>().Single().At);
            Assert.AreSame(stuck, g.Board[P(1, 2)].Piece);
        }

        [Test]
        public void PropAboveCardboard_Waits_UntilItCanFallToTheBottom()
        {
            var g = Game("Q G B\n1 R Y", Random());
            var prop = g.Board[P(0, 1)].Piece;
            var r = g.ClearCells(new[] { P(1, 1) });
            Assert.IsFalse(r.Events.OfType<PropCollected>().Any(), "the bottom cell is under the cardboard");
            Assert.AreSame(prop, g.Board[P(0, 1)].Piece);

            var events = g.ClearCells(new[] { P(0, 0) }).Events.ToList();
            var fell = events.FindIndex(e => e is PieceMoved m && m.PieceId == prop.Id);
            var collected = events.FindIndex(e => e is PropCollected);
            Assert.GreaterOrEqual(fell, 0, "the cardboard is gone: the prop falls");
            Assert.Greater(collected, fell);
            Assert.AreEqual(P(0, 0), ((PropCollected)events[collected]).At);
        }

        [Test]
        public void PropUnderACurtain_IsCollectedOnlyOnceUncovered()
        {
            var g = Game("G B Y\nQ# R G", Random());
            var r = g.ClearCells(new[] { P(2, 1) });
            Assert.IsFalse(r.Events.OfType<PropCollected>().Any());
            r = g.ClearCells(new[] { P(0, 0) });
            Assert.AreEqual("CurtainOpened,StepEnd,PropCollected,StepEnd", Kinds(r.Events.Take(4)));
        }

        [Test]
        public void Collection_SharesItsStep_WithTheMatchesOfThatBoard()
        {
            // The red that drops in completes the top row while the prop lands on the bottom cell.
            var g = Game("Q R R\nB G Y", "R P Y", "B", "P");
            var r = g.ClearCells(new[] { P(0, 0) });
            var step = StepWith<PropCollected>(r);
            Assert.AreEqual("PropCollected,PieceCleared,PieceCleared,PieceCleared", Kinds(step));
            Assert.IsTrue(step.OfType<PieceCleared>().All(c => c.Cause == ClearCause.Match && c.At.Y == 1));
            // Both holes of the first column and the two of the cleared row are refilled in the next step.
            var events = r.Events.ToList();
            var after = events.FindIndex(events.FindIndex(e => e is PropCollected), e => e is StepEnd) + 1;
            Assert.AreEqual("PieceSpawned,PieceSpawned,PieceSpawned,PieceSpawned,StepEnd", Kinds(events.Skip(after).Take(5)));
        }

        // ---- 5. Hits pass a prop ----

        [Test]
        public void Hit_OnAProp_DoesNothing()
        {
            var b = BoardText.Parse("Q! G Q");
            var props = new[] { b[P(0, 0)].Piece, b[P(2, 0)].Piece };
            var ctx = Ctx(b);
            EffectResolver.HitCells(ctx, b.AllPositions(), ClearCause.Special);
            Assert.AreEqual("Q! _ Q", BoardText.Format(b));
            Assert.AreSame(props[0], b[P(0, 0)].Piece);
            Assert.AreSame(props[1], b[P(2, 0)].Piece);
            Assert.AreEqual("PieceCleared", Kinds(ctx.Events), "one event: the green piece");
        }

        [Test]
        public void Specials_And_Combos_LeaveProps()
        {
            var b = BoardText.Parse("Q H R");
            EffectResolver.Activate(Ctx(b), P(1, 0));
            Assert.AreEqual("Q _ _", BoardText.Format(b));

            b = BoardText.Parse("K K\nQ G");
            ComboResolver.Resolve(Ctx(b), P(0, 1), P(1, 1));
            Assert.AreEqual("_ _\nQ _", BoardText.Format(b));
        }

        [Test]
        public void Booster_And_Machine_LeaveProps()
        {
            var g = Game("G B Y\nQ R G\n2 Y P", Random());
            var prop = g.Board[P(0, 1)].Piece;
            var r = g.UseBooster(BoosterKind.ClapperSnap, P(0, 1));
            Assert.IsTrue(r.Accepted, "a wasted booster is still a use");
            Assert.AreEqual("BoosterUsed,StepEnd", Kinds(r.Events.Take(2)));
            Assert.IsFalse(r.Events.OfType<PieceCleared>().Any());
            Assert.AreSame(prop, g.Board[P(0, 1)].Piece);

            r = g.UseMachine(P(0, 1));
            var heat = r.Events.Take(r.Events.ToList().FindIndex(e => e is StepEnd)).ToList();
            Assert.AreEqual(4, heat.OfType<PieceCleared>().Count(), "the four coloured pieces around it");
            Assert.IsFalse(r.Events.OfType<PieceCleared>().Any(c => c.PieceId == prop.Id));
        }

        // ---- 6. Moves, shuffle, last resorts ----

        [Test]
        public void MoveFinder_CountsAPropSwap_OnlyWhenTheColouredPieceMatches()
        {
            Assert.AreEqual((P(2, 0), P(2, 1)), MoveFinder.FindAny(BoardText.Parse("R R Q\nG B R")));
            Assert.IsFalse(MoveFinder.HasAnyMove(BoardText.Parse("R G Q\nG B R")));
            Assert.IsFalse(MoveFinder.HasAnyMove(BoardText.Parse("Q Q Q\nQ Q Q")));
            Assert.IsFalse(MoveFinder.HasAnyMove(BoardText.Parse("R R Q#\nG B R")), "a covered prop cannot be swapped");
        }

        [Test]
        public void Shuffle_LeavesPropsWhereTheyAre()
        {
            for (uint s = 1; s <= 20; s++)
            {
                var b = BoardText.Parse("R G B Y\nB Q R G\nR G Q Y\nB Y R G");
                var props = new[] { P(1, 2), P(2, 1) }.ToDictionary(p => p, p => b[p].Piece);
                var events = new List<BoardEvent>();
                Assert.IsTrue(Shuffler.Shuffle(b, new SeededRandom(s), events), $"seed {s}");
                foreach (var entry in props) Assert.AreSame(entry.Value, b[entry.Key].Piece, $"seed {s}: prop moved from {entry.Key}");
                var touched = events.OfType<Shuffled>().SelectMany(e => e.Moves).Select(m => m.pieceId)
                    .Concat(events.OfType<PieceConverted>().Select(c => c.PieceId)).ToList();
                Assert.IsFalse(props.Values.Any(p => touched.Contains(p.Id)), $"seed {s}: a prop is in the shuffle");
                Assert.AreEqual(0, MatchFinder.Find(b).Count, $"seed {s}");
                Assert.IsTrue(MoveFinder.HasAnyMove(b), $"seed {s}");
            }
        }

        [Test]
        public void Shuffle_NeverTreatsAPropAsARedNeighbour()
        {
            // The only arrangements with a move and no match are "R R G R" and "R G R R": both put a red next to a
            // prop. If props counted as red ("Q Q R" a finished run), no permutation would be allowed.
            for (uint s = 1; s <= 20; s++)
            {
                var b = BoardText.Parse("Q Q G R R R");
                var events = new List<BoardEvent>();
                Assert.IsTrue(Shuffler.Shuffle(b, new SeededRandom(s), events), $"seed {s}");
                Assert.IsTrue(events.OfType<Shuffled>().Any(), $"seed {s}: the pieces are rearranged, not recoloured");
                StringAssert.StartsWith("Q Q R ", BoardText.Format(b), $"seed {s}");
            }
        }

        [Test]
        public void Generator_NeverTreatsAPropAsARedNeighbour()
        {
            const string layout = "Q Q _ _\n_ _ _ _\n_ _ _ _\n_ _ _ _";
            var red = 0;
            for (uint s = 1; s <= 100; s++)
            {
                var b = BoardGenerator.Create(GeneratorTests.Level(layout, 4, s), new SeededRandom(s));
                Assert.AreEqual(2, Props(b).Count, $"seed {s}: the generator makes no props and keeps the fixed ones");
                if (b[P(2, 3)].Piece.Color == PieceColor.Red) red++;
            }
            Assert.Greater(red, 5, "a red piece next to two props completes nothing");
        }

        [Test]
        public void Deadlock_LastResortSpecial_NeverReplacesAProp()
        {
            // Both props rest on cardboard, so they stay; the only free coloured piece is the one that drops in.
            for (uint s = 1; s <= 20; s++)
            {
                var g = new Match3Game(BoardText.Parse("Y Q\nQ 1\n2 ."), new[] { Never }, 10, new ScriptedPieceSource("P"), new SeededRandom(s));
                var r = g.ClearCells(new[] { P(0, 2) });
                var given = r.Events.OfType<PieceConverted>().Where(c => c.Into.IsSpecial).ToList();
                Assert.AreEqual(1, given.Count, $"seed {s}: precondition, the last resort ran");
                Assert.AreEqual(P(0, 2), given[0].At, $"seed {s}");
                Assert.AreEqual(2, Props(g.Board).Count, $"seed {s}");
            }
        }

        [Test]
        public void WinBonus_NeverConvertsAProp()
        {
            for (uint s = 1; s <= 20; s++)
            {
                var g = new Match3Game(BoardText.Parse("Q G Q\n1 R 1"), new[] { new Goal(GoalType.CollectColor, 1, PieceColor.Red) }, 6,
                    Random(s), new SeededRandom(s));
                var props = Props(g.Board).Select(p => g.Board[p].Piece.Id).ToList();
                var r = g.ClearCells(new[] { P(1, 0) });
                Assert.AreEqual(GameState.Won, g.State, "precondition");
                var converted = r.Events.OfType<PieceConverted>().ToList();
                Assert.Greater(converted.Count, 0, "precondition: the bonus ran");
                Assert.IsFalse(converted.Any(c => props.Contains(c.PieceId)), $"seed {s}");
            }
        }

        // ---- 7. Drone ----

        private static readonly HashSet<GridPos> None = new HashSet<GridPos>();

        [Test]
        public void Drone_NeverTargetsAProp()
        {
            var b = BoardText.Parse("Q Q\nQ Y");
            for (uint s = 1; s <= 10; s++) Assert.AreEqual(P(1, 0), DroneTargeting.Pick(b, new Goal[0], new SeededRandom(s), None));
            // A prop is not a red piece and a hit on it lights nothing.
            b = BoardText.Parse("Q! Q\nQ Y");
            var goals = new[] { new Goal(GoalType.CollectColor, 5, PieceColor.Red), new Goal(GoalType.LightAllDark, 1), new Goal(GoalType.DropProps, 1) };
            for (uint s = 1; s <= 10; s++) Assert.AreEqual(P(1, 0), DroneTargeting.Pick(b, goals, new SeededRandom(s), None));
        }

        // ---- 8. Goal ----

        [Test]
        public void GoalTracker_CountsCollectedProps_ForDropPropsOnly()
        {
            var tracker = new GoalTracker(new[] { new Goal(GoalType.DropProps, 2), new Goal(GoalType.CutTape, 1) }, BoardText.Parse("Q R~\nB Y"));
            var output = new List<BoardEvent>();
            tracker.Observe(new PropCollected(P(0, 0), 1), output);
            Assert.AreEqual("GoalProgressed 0 1", string.Join("|", output));
            tracker.Observe(new TapeCut(P(1, 1), 0), output);
            Assert.AreEqual("GoalProgressed 0 1|GoalProgressed 1 0", string.Join("|", output));
            Assert.IsFalse(tracker.AllDone);
            tracker.Observe(new PropCollected(P(0, 0), 2), output);
            Assert.IsTrue(tracker.AllDone);
        }

        [Test]
        public void Game_DropPropsGoal_IsWonWhenTheLastPropIsCollected()
        {
            var g = new Match3Game(BoardText.Parse("G B Y\nQ R G"), new[] { new Goal(GoalType.DropProps, 1) }, 3, Random(), new SeededRandom(1));
            var events = g.ClearCells(new[] { P(2, 1) }).Events.ToList();
            var collected = events.FindIndex(e => e is PropCollected);
            Assert.AreEqual("GoalProgressed 0 0", events[collected + 1].ToString());
            Assert.AreEqual(GameState.Won, g.State);
            Assert.IsFalse(events.OfType<PieceSpawned>().Any(e => e.Piece.IsProp), "no prop is owed any more");
        }

        // ---- 9. Refill brings the props the goal still needs ----

        /// <summary>
        /// "Q R R / B G Y" with (0,0) hit: the prop lands on the bottom cell while a red completes the top row, so the
        /// prop leaves in the same step as the match and the refill after it feeds three columns at once.
        /// </summary>
        private static (Match3Game game, MoveResult result) CollectThenRefill(uint seed, int target, string layout = "Q R R\nB G Y")
        {
            var g = new Match3Game(BoardText.Parse(layout), new[] { new Goal(GoalType.DropProps, target), Never }, 10,
                new ScriptedPieceSource("R P Y", "B", "P"), new SeededRandom(seed));
            var r = g.ClearCells(new[] { P(0, 0) });
            Assert.AreEqual(1, r.Events.OfType<PropCollected>().Count(), "precondition");
            return (g, r);
        }

        [Test]
        public void Refill_SpawnsAProp_WhenOneIsOwedAndNoneIsOnTheBoard()
        {
            var columns = new HashSet<int>();
            for (uint s = 1; s <= 30; s++)
            {
                var (g, r) = CollectThenRefill(s, 2);
                var events = r.Events.ToList();
                var spawn = events.OfType<PieceSpawned>().Single(e => e.Piece.IsProp);
                Assert.Greater(events.IndexOf(spawn), events.FindIndex(e => e is PropCollected), $"seed {s}: only after the first one left");
                var at = spawn.Path[spawn.Path.Count - 1];
                Assert.AreEqual(1, at.Y, $"seed {s}: it comes in at the top");
                Assert.AreEqual(spawn.Column, at.X, $"seed {s}");
                Assert.AreSame(spawn.Piece, g.Board[at].Piece, $"seed {s}: the view would draw a different piece at {at}");
                CollectionAssert.AreEqual(new[] { at }, Props(g.Board), $"seed {s}");
                Assert.AreEqual(1, g.Goals[0].Remaining, $"seed {s}");
                var ids = g.Board.AllPositions().Select(p => g.Board[p].Piece.Id).ToList();
                Assert.AreEqual(ids.Count, ids.Distinct().Count(), $"seed {s}: duplicate ids");
                columns.Add(spawn.Column);

                var (again, _) = CollectThenRefill(s, 2);
                Assert.AreEqual(BoardText.Format(g.Board), BoardText.Format(again.Board), $"seed {s}: same seed, same column");
            }
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, columns, "the seeded random stream picks among the columns that refill");
        }

        [Test]
        public void Refill_SpawnsNoProp_WhenNoneIsOwed()
        {
            for (uint s = 1; s <= 10; s++)
            {
                var (g, r) = CollectThenRefill(s, 1);
                Assert.IsFalse(r.Events.OfType<PieceSpawned>().Any(e => e.Piece.IsProp), $"seed {s}");
                Assert.AreEqual(0, Props(g.Board).Count, $"seed {s}");
            }
        }

        [Test]
        public void Refill_SpawnsNoProp_WhileOneIsStillOnTheBoard()
        {
            for (uint s = 1; s <= 10; s++)
            {
                // The second prop rests on cardboard in the fourth column.
                var (g, r) = CollectThenRefill(s, 3, "Q R R Q\nB G Y 2");
                Assert.IsFalse(r.Events.OfType<PieceSpawned>().Any(e => e.Piece.IsProp), $"seed {s}");
                CollectionAssert.AreEqual(new[] { P(3, 1) }, Props(g.Board), $"seed {s}");
            }
        }

        [Test]
        public void SmartRefill_Reroll_KeepsTheSpawnedProp()
        {
            // After the swap the bottom row is "B G B" and the top row refills with a prop among the three: often
            // no move is left, and the reroll that follows must not roll the prop away.
            var dead = 0;
            for (uint s = 1; s <= 60; s++)
            {
                var g = new Match3Game(BoardText.Parse("R G R\nB R B"), new[] { new Goal(GoalType.DropProps, 1), Never }, 10,
                    new RandomPieceSource(new SeededRandom(s), 5), new SeededRandom(s + 500), smartRefill: true);
                var r = g.TrySwap(P(1, 0), P(1, 1));
                Assert.IsTrue(r.Accepted);
                var spawn = r.Events.OfType<PieceSpawned>().Single(e => e.Piece.IsProp);
                var at = spawn.Path[spawn.Path.Count - 1];
                Assert.AreSame(spawn.Piece, g.Board[at].Piece, $"seed {s}: the spawned prop is gone");
                Assert.AreEqual(1, Props(g.Board).Count, $"seed {s}");
                if (r.Events.Any(e => e is NoMovesLeft)) dead++;
            }
            Assert.Greater(dead, 0, "precondition: some seeds do end without a move, so the reroll ran");
        }

        private const string PropLayout =
            "_ Q _ _ _ _\n" +
            "_ _ _ _ _ _\n" +
            "_ _ _ _ _ _\n" +
            "_ _ _ _ _ _\n" +
            "_ _ _ _ _ _\n" +
            "_ _ _ _ _ _";

        [Test]
        public void Level_BringsOneNewProp_ForEachCollectedOne_WhileMoreAreOwed()
        {
            var most = 0;
            for (uint s = 1; s <= 20; s++)
            {
                var g = Match3Game.FromLevel(GeneratorTests.Level(PropLayout, 4, s, 40, new Goal(GoalType.DropProps, 3)));
                int collected = 0, spawned = 0;
                for (var turn = 0; g.State == GameState.Playing; turn++)
                {
                    // Every third turn a free column booster under the prop helps it down, so the goal is in reach.
                    var props = Props(g.Board);
                    var m = MoveFinder.FindAny(g.Board).Value;
                    var r = turn % 3 == 2 && props.Count > 0 ? g.UseBooster(BoosterKind.CameraDolly, props[0])
                        : m.a == m.b ? g.Tap(m.a) : g.TrySwap(m.a, m.b);
                    Assert.IsTrue(r.Accepted, $"seed {s} turn {turn}");
                    collected += r.Events.OfType<PropCollected>().Count();
                    spawned += r.Events.OfType<PieceSpawned>().Count(e => e.Piece.IsProp);
                    Assert.AreEqual(Math.Min(collected, 2), spawned, $"seed {s} turn {turn}: the layout has one prop, the goal needs three");
                    if (g.State == GameState.Playing) Assert.AreEqual(1, Props(g.Board).Count, $"seed {s} turn {turn}");
                }
                if (g.State == GameState.Won) Assert.AreEqual(3, collected, $"seed {s}");
                most = Math.Max(most, collected);
            }
            Assert.AreEqual(3, most, "precondition: some seed collects all three");
        }

        internal const string MixedLayout =
            ". Q _ _ _ Q .\n" +
            "_ _ _~ _ _= _ _\n" +
            "_ _ _ _ _ _ _\n" +
            "_ _# _ 2 _ _! _\n" +
            "_ _ _ _ _ _ _\n" +
            "_ _= _ . _ _~ _\n" +
            "_ _ _ _ _ _ _";

        [Test]
        public void Levels_WithPropsAndTape_PlayOut()
        {
            for (uint s = 1; s <= 40; s++)
                PlayOut(GeneratorTests.Level(MixedLayout, 4 + (int)(s % 2), s, 30, new Goal(GoalType.DropProps, 3), new Goal(GoalType.CutTape, 6)),
                    $"mixed seed {s}");
        }

        [Test]
        public void Level_WithProps_SameSeedSameMoves_IdenticalEvents()
        {
            string Run()
            {
                var g = Match3Game.FromLevel(GeneratorTests.Level(MixedLayout, 5, 21, 30, new Goal(GoalType.DropProps, 3)));
                var log = new List<string>();
                for (var turn = 0; g.State == GameState.Playing; turn++)
                {
                    var m = MoveFinder.FindAny(g.Board).Value;
                    var r = turn % 4 == 3 ? g.UseBooster(BoosterKind.CameraDolly, P(1 + turn % 5, 0)) : m.a == m.b ? g.Tap(m.a) : g.TrySwap(m.a, m.b);
                    log.AddRange(r.Events.Select(e => e.ToString()));
                }
                return string.Join("\n", log);
            }
            var first = Run();
            StringAssert.Contains("PropCollected", first, "precondition: props are collected in this run");
            Assert.AreEqual(first, Run());
        }

        // ---- 10. Validator and editor ----

        private const string PropLevel = "_ Q _ _ _\n_ _ _ _ _\n_ _ _ _ _\n_ _ _ _ _\n_ _ _ _ _";

        private static LevelData L(string layout, params Goal[] goals) => new LevelData("t", 5, 5, layout, 5, 20, goals, 7);

        private static void AssertError(LevelData level, string fragment)
        {
            var errors = LevelValidator.Validate(level);
            Assert.IsTrue(errors.Any(e => e.Contains(fragment)), $"expected an error containing '{fragment}', got: {string.Join(" | ", errors)}");
        }

        [Test]
        public void Validator_DropPropsGoal_WithAPropInTheLayout_IsValid()
        {
            CollectionAssert.IsEmpty(LevelValidator.Validate(L(PropLevel, new Goal(GoalType.DropProps, 1))));
            CollectionAssert.IsEmpty(LevelValidator.Validate(L(PropLevel, new Goal(GoalType.DropProps, 4))), "more than the layout holds: refill brings the rest");
        }

        [Test]
        public void Validator_DropPropsGoal_WithoutAProp_IsAnError()
        {
            AssertError(L(PropLevel.Replace("Q", "_"), new Goal(GoalType.DropProps, 1)), "Kayıp eşya");
        }

        [Test]
        public void Validator_DropPropsGoal_TargetZero_IsAnError()
        {
            AssertError(L(PropLevel, new Goal(GoalType.DropProps, 0)), "en az 1");
        }

        [Test]
        public void LayoutEditing_Paint_Prop_KeepsDarkAndCurtain()
        {
            Assert.AreEqual("Q!#", LayoutEditing.Paint("R!#", P(0, 0), "Q"));
            Assert.AreEqual("Q!", LayoutEditing.ToggleDark("Q", P(0, 0)));
            Assert.AreEqual("Q#", LayoutEditing.ToggleCurtain("Q", P(0, 0)));
        }
    }
}
