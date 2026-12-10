using System.Linq;
using Match3.Core;
using NUnit.Framework;

namespace Match3.Tests
{
    public class MatchFinderTests
    {
        private static MatchGroup Single(string board)
        {
            var groups = MatchFinder.Find(BoardText.Parse(board));
            Assert.AreEqual(1, groups.Count, "expected exactly one group");
            return groups[0];
        }

        [Test]
        public void Three_Horizontal()
        {
            var g = Single("R R R G\nB G B Y");
            Assert.AreEqual(MatchShape.Three, g.Shape);
            Assert.AreEqual(3, g.Cells.Count);
            Assert.AreEqual(PieceColor.Red, g.Color);
            Assert.AreEqual(SpecialKind.None, g.ResultSpecial);
        }

        [Test]
        public void Three_Vertical()
        {
            var g = Single("R G\nR B\nR Y");
            Assert.AreEqual(MatchShape.Three, g.Shape);
            CollectionAssert.AreEquivalent(new[] { new GridPos(0, 0), new GridPos(0, 1), new GridPos(0, 2) }, g.Cells);
        }

        [Test]
        public void NoMatch_ReturnsEmpty()
        {
            Assert.AreEqual(0, MatchFinder.Find(BoardText.Parse("R G R\nG R G")).Count);
        }

        [Test]
        public void FourLine_Horizontal_SpotlightVertical()
        {
            var g = Single("R R R R\nG B G B");
            Assert.AreEqual(MatchShape.FourLine, g.Shape);
            Assert.AreEqual(LineAxis.Horizontal, g.Axis);
            Assert.AreEqual(LineAxis.Vertical, g.SpecialAxis);
            Assert.AreEqual(SpecialKind.Spotlight, g.ResultSpecial);
        }

        [Test]
        public void FourLine_Vertical_SpotlightHorizontal()
        {
            var g = Single("R G\nR B\nR G\nR B");
            Assert.AreEqual(MatchShape.FourLine, g.Shape);
            Assert.AreEqual(LineAxis.Vertical, g.Axis);
            Assert.AreEqual(LineAxis.Horizontal, g.SpecialAxis);
        }

        [Test]
        public void FiveLine_Clapper()
        {
            var g = Single("R R R R R");
            Assert.AreEqual(MatchShape.FiveLine, g.Shape);
            Assert.AreEqual(SpecialKind.Clapper, g.ResultSpecial);
        }

        [Test]
        public void SixLine_IsClapper()
        {
            var g = Single("R R R R R R");
            Assert.AreEqual(MatchShape.FiveLine, g.Shape);
            Assert.AreEqual(6, g.Cells.Count);
        }

        [Test]
        public void LShape_Pyro()
        {
            var g = Single("R G B\nR B G\nR R R");
            Assert.AreEqual(MatchShape.LT, g.Shape);
            Assert.AreEqual(5, g.Cells.Count);
            Assert.AreEqual(SpecialKind.Pyro, g.ResultSpecial);
        }

        [Test]
        public void TShape_Pyro()
        {
            var g = Single("R R R\nG R B\nB R G");
            Assert.AreEqual(MatchShape.LT, g.Shape);
            Assert.AreEqual(5, g.Cells.Count);
        }

        [Test]
        public void Square_Drone()
        {
            var g = Single("R R G\nR R B\nG B Y");
            Assert.AreEqual(MatchShape.Square, g.Shape);
            Assert.AreEqual(4, g.Cells.Count);
            Assert.AreEqual(SpecialKind.Drone, g.ResultSpecial);
        }

        [Test]
        public void SquarePlusOne_IsSquare()
        {
            var g = Single("R R R\nR R G\nB G B");
            Assert.AreEqual(MatchShape.Square, g.Shape);
            Assert.AreEqual(5, g.Cells.Count);
        }

        [Test]
        public void SquareTouchingFour_KeepsFourLine()
        {
            var g = Single("R R R R\nR R G B\nG B Y P");
            Assert.AreEqual(MatchShape.FourLine, g.Shape);
            Assert.AreEqual(6, g.Cells.Count);
        }

        [Test]
        public void SpecialsNeverMatch()
        {
            var g = Single("H R R R");
            Assert.AreEqual(MatchShape.Three, g.Shape);
            Assert.AreEqual(3, g.Cells.Count);
        }

        [Test]
        public void GapsBreakRuns()
        {
            Assert.AreEqual(0, MatchFinder.Find(BoardText.Parse("R R . R")).Count);
        }

        [Test]
        public void CardboardBreaksRuns()
        {
            Assert.AreEqual(0, MatchFinder.Find(BoardText.Parse("R R 1 R")).Count);
        }

        [Test]
        public void TwoSeparateGroups()
        {
            var groups = MatchFinder.Find(BoardText.Parse("R R R B\nG Y P B\nG Y P B"));
            Assert.AreEqual(2, groups.Count);
            CollectionAssert.AreEquivalent(new[] { PieceColor.Red, PieceColor.Blue }, groups.Select(g => g.Color));
        }

        [Test]
        public void SpecialOrigin_PrefersSwappedCell()
        {
            var g = Single("R R R R");
            Assert.AreEqual(new GridPos(3, 0), g.SpecialOrigin(new GridPos(3, 0)));
            Assert.AreEqual(new GridPos(1, 0), g.SpecialOrigin(null));
            Assert.AreEqual(new GridPos(1, 0), g.SpecialOrigin(new GridPos(5, 5)));
        }

        [Test]
        public void SpecialOrigin_LT_IsIntersection()
        {
            var g = Single("R G B\nR B G\nR R R");
            Assert.AreEqual(new GridPos(0, 0), g.SpecialOrigin(null));
        }

        [Test]
        public void SpecialOrigin_Five_IsMiddle()
        {
            Assert.AreEqual(new GridPos(2, 0), Single("R R R R R").SpecialOrigin(null));
        }

        [Test]
        public void SpecialOrigin_Square_IsBottomLeft()
        {
            Assert.AreEqual(new GridPos(0, 1), Single("R R G\nR R B\nG B Y").SpecialOrigin(null));
        }
    }
}
