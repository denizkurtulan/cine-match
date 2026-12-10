using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    /// <summary>The "+5 moves" offer: a game lost by running out of moves can be continued.</summary>
    public class AddMovesTests
    {
        private static readonly Goal Never = new Goal(GoalType.CollectColor, 999, PieceColor.Purple);

        /// <summary>One move on "G R B / R B R / B R Y" with the given goal; the board is "Y P Y / G B B / B R Y" afterwards.</summary>
        private static Match3Game AfterOneMove(Goal goal, int moves)
        {
            var g = new Match3Game(BoardText.Parse("G R B\nR B R\nB R Y"), new[] { goal }, moves,
                new ScriptedPieceSource("Y G", "P R", "Y P"), new SeededRandom(1));
            Assert.IsTrue(g.TrySwap(P(1, 1), P(1, 2)).Accepted);
            return g;
        }

        [Test]
        public void LostByMoves_AddMoves_PlaysOn_AndTheNextSwapIsAccepted()
        {
            var g = AfterOneMove(Never, 1);
            Assert.AreEqual(GameState.Lost, g.State, "precondition");
            Assert.IsFalse(g.TrySwap(P(0, 0), P(0, 1)).Accepted, "precondition: a lost game takes no input");

            Assert.IsTrue(g.AddMoves(5));
            Assert.AreEqual(GameState.Playing, g.State);
            Assert.AreEqual(5, g.MovesLeft);

            var r = g.TrySwap(P(0, 0), P(0, 1));
            Assert.IsTrue(r.Accepted);
            Assert.AreEqual(4, g.MovesLeft);
            Assert.AreEqual(GameState.Playing, g.State);
            Assert.IsFalse(r.Events.OfType<GameEnded>().Any());
        }

        [Test]
        public void AddMoves_KeepsBoardAndGoalProgress()
        {
            var g = AfterOneMove(new Goal(GoalType.CollectColor, 5, PieceColor.Red), 1);
            Assert.AreEqual(GameState.Lost, g.State, "precondition");
            var board = BoardText.Format(g.Board);
            Assert.IsTrue(g.AddMoves(2));
            Assert.AreEqual(board, BoardText.Format(g.Board));
            Assert.AreEqual(2, g.Goals[0].Remaining, "three reds were collected before the loss");
        }

        [Test]
        public void AddMoves_OnAWonGame_False_ChangesNothing()
        {
            var g = AfterOneMove(new Goal(GoalType.CollectColor, 3, PieceColor.Red), 1);
            Assert.AreEqual(GameState.Won, g.State, "precondition");
            Assert.IsFalse(g.AddMoves(5));
            Assert.AreEqual(GameState.Won, g.State);
            Assert.AreEqual(0, g.MovesLeft);
        }

        [Test]
        public void AddMoves_WhilePlaying_False_ChangesNothing()
        {
            var g = AfterOneMove(Never, 3);
            Assert.AreEqual(GameState.Playing, g.State, "precondition");
            Assert.IsFalse(g.AddMoves(5));
            Assert.AreEqual(2, g.MovesLeft);
            Assert.AreEqual(GameState.Playing, g.State);
        }

        [TestCase(0)]
        [TestCase(-3)]
        public void AddMoves_CountNotPositive_False_ChangesNothing(int count)
        {
            var g = AfterOneMove(Never, 1);
            Assert.IsFalse(g.AddMoves(count));
            Assert.AreEqual(GameState.Lost, g.State);
            Assert.AreEqual(0, g.MovesLeft);
        }

        // ---- A loss skips the dead-board check, so a continued game may have no move ----

        /// <summary>"R G R / B R B": the only move leaves a dead board; with one move the game is lost there, unshuffled.</summary>
        private static Match3Game LostOnADeadBoard()
        {
            var g = new Match3Game(BoardText.Parse("R G R\nB R B"), new[] { Never }, 1,
                new ScriptedPieceSource("Y", "R", "P"), new SeededRandom(4));
            var r = g.TrySwap(P(1, 0), P(1, 1));
            Assert.AreEqual(GameState.Lost, g.State, "precondition");
            Assert.IsFalse(r.Events.Any(e => e is NoMovesLeft || e is Shuffled), "precondition: a lost game is not shuffled");
            Assert.IsFalse(MoveFinder.HasAnyMove(g.Board), "precondition: dead board");
            return g;
        }

        [Test]
        public void ShuffleIfStuck_AfterAddMovesOnADeadBoard_GivesAMove()
        {
            var g = LostOnADeadBoard();
            Assert.IsFalse(g.ShuffleIfStuck().Accepted, "not while the game is lost");
            Assert.IsTrue(g.AddMoves(5));

            var r = g.ShuffleIfStuck();
            Assert.IsTrue(r.Accepted);
            Assert.IsInstanceOf<NoMovesLeft>(r.Events[0]);
            Assert.IsInstanceOf<StepEnd>(r.Events[1]);
            Assert.IsTrue(r.Events.Any(e => e is Shuffled || e is PieceConverted));
            Assert.IsTrue(MoveFinder.HasAnyMove(g.Board));
            Assert.AreEqual(5, g.MovesLeft, "no move spent");
            Assert.AreEqual(GameState.Playing, g.State);

            var again = g.ShuffleIfStuck();
            Assert.IsFalse(again.Accepted, "a board with a move is left alone");
            Assert.AreEqual(0, again.Events.Count);
        }

        [Test]
        public void ShuffleIfStuck_WhenAMoveExists_NotAccepted_ChangesNothing()
        {
            var g = AfterOneMove(Never, 1);
            g.AddMoves(5);
            var board = BoardText.Format(g.Board);
            var r = g.ShuffleIfStuck();
            Assert.IsFalse(r.Accepted);
            Assert.AreEqual(0, r.Events.Count);
            Assert.AreEqual(board, BoardText.Format(g.Board));
        }
    }
}
