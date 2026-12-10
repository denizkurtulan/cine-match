using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    public class EndGameTests
    {
        private const string Simple = "G R B\nR B R\nB R Y";

        [Test]
        public void GoalsDoneOnLastMove_IsWin()
        {
            var g = new Match3Game(BoardText.Parse(Simple), new[] { new Goal(GoalType.CollectColor, 3, PieceColor.Red) }, 1,
                new ScriptedPieceSource("Y", "P", "Y"), new SeededRandom(1));
            var r = g.TrySwap(P(1, 1), P(1, 2));
            Assert.AreEqual(GameState.Won, g.State);
            Assert.IsTrue(((GameEnded)r.Events.Last()).Won);
        }

        [Test]
        public void GoalsDoneMidCascade_IsWin_EvenWithZeroMovesAfter()
        {
            var g = new Match3Game(BoardText.Parse(Simple),
                new[] { new Goal(GoalType.CollectColor, 6, PieceColor.Red) }, 1,
                new ScriptedPieceSource("R Y", "R P", "R Y"), new SeededRandom(1));
            g.TrySwap(P(1, 1), P(1, 2));
            Assert.AreEqual(GameState.Won, g.State);
            Assert.AreEqual(0, g.MovesLeft);
        }

        [Test]
        public void WinBonus_ConvertsRemainingMoves()
        {
            var g = new Match3Game(BoardText.Parse(Simple), new[] { new Goal(GoalType.CollectColor, 3, PieceColor.Red) }, 4,
                new RandomPieceSource(new SeededRandom(8), 5), new SeededRandom(1));
            var r = g.TrySwap(P(1, 1), P(1, 2));
            Assert.AreEqual(GameState.Won, g.State);
            var conversions = r.Events.OfType<PieceConverted>().ToList();
            Assert.AreEqual(3, conversions.Count);
            Assert.IsTrue(conversions.All(c => c.Into.Special != SpecialKind.None && c.Into.Special != SpecialKind.Clapper));
            Assert.AreEqual(0, g.MovesLeft);
        }

        [Test]
        public void WinBonus_EndsWithGameEnded_NoGoalEventsAfterWin()
        {
            var g = new Match3Game(BoardText.Parse(Simple), new[] { new Goal(GoalType.CollectColor, 3, PieceColor.Red) }, 4,
                new RandomPieceSource(new SeededRandom(8), 5), new SeededRandom(1));
            var events = g.TrySwap(P(1, 1), P(1, 2)).Events.ToList();
            Assert.IsTrue(((GameEnded)events.Last()).Won);
            var firstBonus = events.FindIndex(e => e is PieceConverted);
            Assert.IsFalse(events.Skip(firstBonus).OfType<GoalProgressed>().Any());
        }

        [Test]
        public void SameSeedSameMoves_IdenticalEvents()
        {
            var level = GeneratorTests.Level(
                "_ _ _ _ _ _ _\n_ _ _ _ _ _ _\n_ _ _ _ _ _ _\n_ _ _ _ _ _ _\n_ _ _ _ _ _ _\n_ _ _ _ _ _ _\n_ _ _ _ _ _ _",
                5, 123, 30, new Goal(GoalType.CollectColor, 500, PieceColor.Red));
            string Play()
            {
                var g = Match3Game.FromLevel(level);
                var log = new System.Text.StringBuilder();
                for (var i = 0; i < 20 && g.State == GameState.Playing; i++)
                {
                    var m = MoveFinder.FindAny(g.Board).Value;
                    var r = m.a == m.b ? g.Tap(m.a) : g.TrySwap(m.a, m.b);
                    Assert.IsTrue(r.Accepted);
                    foreach (var e in r.Events) log.AppendLine(e.ToString());
                }
                return log.ToString();
            }
            var first = Play();
            Assert.Greater(first.Length, 0);
            Assert.AreEqual(first, Play());
        }
    }
}
