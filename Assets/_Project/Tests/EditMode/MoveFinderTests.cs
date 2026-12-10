using Match3.Core;
using NUnit.Framework;

namespace Match3.Tests
{
    public class MoveFinderTests
    {
        [Test]
        public void MoveFinder_FindsSwapMove()
        {
            var b = BoardText.Parse("R G R\nB R B");
            var m = MoveFinder.FindAny(b);
            Assert.IsTrue(m.HasValue);
            Assert.AreNotEqual(m.Value.a, m.Value.b);
            var clone = b.Clone();
            var t = clone[m.Value.a].Piece;
            clone[m.Value.a].Piece = clone[m.Value.b].Piece;
            clone[m.Value.b].Piece = t;
            Assert.Greater(MatchFinder.Find(clone).Count, 0);
            Assert.AreEqual("R G R\nB R B", BoardText.Format(b), "FindAny must not change the board");
        }

        [Test]
        public void FindHint_PrefersTheSwapThatMakesASpecial()
        {
            var b = BoardText.Parse("B G Y Y P Y\nG B R P Y G\nR R G B G P");
            var any = MoveFinder.FindAny(b);
            Assert.AreEqual((new GridPos(2, 0), new GridPos(2, 1)), any.Value, "the first swap found makes a plain three");
            var hint = MoveFinder.FindHint(b);
            Assert.AreEqual((new GridPos(4, 1), new GridPos(4, 2)), hint.Value, "the hint shows the four in a line");
            Assert.AreEqual("B G Y Y P Y\nG B R P Y G\nR R G B G P", BoardText.Format(b), "FindHint must not change the board");
        }

        [Test]
        public void FindHint_FindsTheFiveInALine()
        {
            // Swapping (2,2)↔(2,3) lines up five reds on the top row; the scan finds a plain three first.
            var b = BoardText.Parse("R R G R R B\nY B R P G G\nB P Y Y G P\nP Y B G B Y");
            Assert.AreEqual((new GridPos(1, 0), new GridPos(1, 1)), MoveFinder.FindAny(b).Value);
            Assert.AreEqual((new GridPos(2, 2), new GridPos(2, 3)), MoveFinder.FindHint(b).Value);
        }

        [Test]
        public void FindHint_ShowsACombo_WhenTwoSpecialsTouch()
        {
            var b = BoardText.Parse("R G R B\nB R H V\nY B G Y");
            Assert.AreEqual((new GridPos(2, 1), new GridPos(3, 1)), MoveFinder.FindHint(b).Value);
            b = BoardText.Parse("R G R B\nB R H# V\nY B G Y");
            Assert.AreNotEqual((new GridPos(2, 1), new GridPos(3, 1)), MoveFinder.FindHint(b).Value, "a special behind a curtain can't be swapped");
        }

        [Test]
        public void MoveFinder_SpecialCountsAsMove()
        {
            var b = BoardText.Parse("H G\nB Y");
            Assert.IsTrue(MoveFinder.HasAnyMove(b));
            var m = MoveFinder.FindAny(b);
            Assert.AreEqual(m.Value.a, m.Value.b);
        }

        [Test]
        public void MoveFinder_DeadBoard_False()
        {
            Assert.IsFalse(MoveFinder.HasAnyMove(BoardText.Parse("R G\nB Y")));
            Assert.IsNull(MoveFinder.FindAny(BoardText.Parse("R G\nB Y")));
        }

        [Test]
        public void MoveFinder_IgnoresGapsAndCardboard()
        {
            Assert.IsFalse(MoveFinder.HasAnyMove(BoardText.Parse("R G R\nB . B")));
            Assert.IsFalse(MoveFinder.HasAnyMove(BoardText.Parse("R G R\nB 1 B")));
        }
    }
}
