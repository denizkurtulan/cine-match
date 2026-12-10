using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    public class DroneTargetingTests
    {
        private static readonly HashSet<GridPos> None = new HashSet<GridPos>();

        [Test]
        public void Drone_PrefersGoalCells()
        {
            var b = BoardText.Parse("R R R\nR Y R\nR R R");
            var goals = new[] { new Goal(GoalType.CollectColor, 5, PieceColor.Yellow) };
            for (uint s = 1; s <= 10; s++) Assert.AreEqual(P(1, 1), DroneTargeting.Pick(b, goals, new SeededRandom(s), None));
        }

        [Test]
        public void Drone_FallsBackToCardboard()
        {
            var b = BoardText.Parse("R R R\nR 2 R\nR R R");
            for (uint s = 1; s <= 10; s++) Assert.AreEqual(P(1, 1), DroneTargeting.Pick(b, new Goal[0], new SeededRandom(s), None));
        }

        [Test]
        public void Drone_Random_IsSeedDeterministic()
        {
            var b = BoardText.Parse(Filled(6, 6));
            Assert.AreEqual(DroneTargeting.Pick(b, new Goal[0], new SeededRandom(4), None), DroneTargeting.Pick(b, new Goal[0], new SeededRandom(4), None));
            var picks = Enumerable.Range(1, 20).Select(s => DroneTargeting.Pick(b, new Goal[0], new SeededRandom((uint)s), None)).Distinct().Count();
            Assert.Greater(picks, 1);
        }

        [Test]
        public void Drone_NoCandidates_ReturnsNull()
        {
            Assert.IsNull(DroneTargeting.Pick(BoardText.Parse("_ _\n_ _"), new Goal[0], new SeededRandom(1), None));
        }

        [Test]
        public void Drone_NeverPicksExcluded()
        {
            var b = BoardText.Parse("R _\n_ _");
            Assert.IsNull(DroneTargeting.Pick(b, new Goal[0], new SeededRandom(1), new HashSet<GridPos> { P(0, 1) }));
        }
    }
}
