using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    /// <summary>The popcorn machine: a per-level rescue that hits the 3×3 around a chosen cell without spending a move.</summary>
    public class MachineTests
    {
        private static readonly Goal Never = new Goal(GoalType.CollectColor, 999, PieceColor.Purple);

        private static Match3Game Game(string layout, int machines = 1, int moves = 10, params Goal[] goals) =>
            new Match3Game(BoardText.Parse(layout), goals.Length > 0 ? goals : new[] { Never }, moves,
                new RandomPieceSource(new SeededRandom(7), 5), new SeededRandom(1), machines: machines);

        private static int FirstStepEnd(MoveResult r) => r.Events.ToList().FindIndex(e => e is StepEnd);

        [Test]
        public void UseMachine_HitsTheThreeByThree_WithoutSpendingAMove()
        {
            var g = Game(Filled(6, 6));
            var r = g.UseMachine(P(2, 2));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(10, g.MovesLeft, "a rescue must not cost a move");
            Assert.AreEqual(0, g.MachinesLeft);
            var fired = (MachineFired)r.Events[0];
            Assert.AreEqual(P(2, 2), fired.Target);
            CollectionAssert.AreEquivalent(
                new[] { P(1, 1), P(2, 1), P(3, 1), P(1, 2), P(2, 2), P(3, 2), P(1, 3), P(2, 3), P(3, 3) }, fired.Area);
            var firstStep = r.Events.Take(FirstStepEnd(r)).OfType<PieceCleared>().ToList();
            Assert.AreEqual(9, firstStep.Count);
            Assert.IsTrue(firstStep.All(c => c.Cause == ClearCause.External));
            Assert.AreEqual(0, MatchFinder.Find(g.Board).Count, "the board settles as after any move");
        }

        [Test]
        public void UseMachine_AtACorner_StaysOnTheBoard_AndSkipsGaps()
        {
            var g = Game("R Y B\n. G P\nB P Y");
            var fired = (MachineFired)g.UseMachine(P(0, 2)).Events[0];
            CollectionAssert.AreEquivalent(new[] { P(0, 2), P(1, 2), P(1, 1) }, fired.Area);
        }

        [Test]
        public void UseMachine_DamagesCardboard_LightsDark_AndFiresSpecials()
        {
            var g = Game("R Y B G\nG 2 P! R\nB P Y B\nY B R P");
            Put(g.Board, P(2, 1), SpecialKind.Spotlight, LineAxis.Horizontal);
            var r = g.UseMachine(P(1, 1));
            var heat = r.Events.Take(FirstStepEnd(r)).ToList(); // the machine's own step; cascades come after
            Assert.AreEqual(1, heat.OfType<CardboardDamaged>().Count(d => d.At == P(1, 2) && d.Remaining == 1));
            Assert.IsTrue(heat.OfType<DarkLit>().Any(d => d.At == P(2, 2)));
            Assert.AreEqual(1, heat.OfType<SpecialActivated>().Count(), "a special in the heat goes off");
        }

        [Test]
        public void UseMachine_Rejected_WhenItCannot_AndKeepsTheCharge()
        {
            var g = Game("R Y B\n. G P\nB P Y");
            Assert.IsFalse(g.UseMachine(P(0, 1)).Accepted, "a gap");
            Assert.IsFalse(g.UseMachine(P(5, 5)).Accepted, "off the board");
            Assert.IsEmpty(g.UseMachine(P(-1, 0)).Events);
            Assert.AreEqual(1, g.MachinesLeft);
            Assert.IsTrue(g.UseMachine(P(1, 1)).Accepted);
            Assert.IsFalse(g.UseMachine(P(1, 1)).Accepted, "no charge left");
            Assert.AreEqual(0, Game(Filled(4, 4), machines: 0).MachinesLeft);
            Assert.IsFalse(Game(Filled(4, 4), machines: 0).UseMachine(P(1, 1)).Accepted);
        }

        [Test]
        public void UseMachine_CountsTowardGoals_AndCanWin()
        {
            var g = Game(Filled(6, 6), moves: 5, goals: new Goal(GoalType.CollectColor, 1, PieceColor.Red));
            var r = g.UseMachine(P(0, 0)); // (0,0) is red in Filled
            Assert.AreEqual(GameState.Won, g.State);
            Assert.IsTrue(r.Events.OfType<GameEnded>().Single().Won);
            Assert.IsFalse(g.UseMachine(P(3, 3)).Accepted, "the game is over");
        }

        [Test]
        public void Level_GivesOneMachineByDefault()
        {
            var open = string.Join("\n", Enumerable.Repeat("_ _ _ _ _ _", 6)); // the generator fills it
            var level = new LevelData("t", 6, 6, open, 5, 10, new[] { Never }, 3);
            Assert.AreEqual(1, level.Machines);
            Assert.AreEqual(1, Match3Game.FromLevel(level).MachinesLeft);
            var two = new LevelData("t", 6, 6, open, 5, 10, new[] { Never }, 3, machines: 2);
            Assert.AreEqual(2, Match3Game.FromLevel(two).MachinesLeft);
        }
    }
}
