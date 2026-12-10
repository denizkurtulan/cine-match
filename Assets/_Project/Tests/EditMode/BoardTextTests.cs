using System;
using System.Linq;
using Match3.Core;
using NUnit.Framework;

namespace Match3.Tests
{
    public class BoardTextTests
    {
        [Test]
        public void Parse_ReadsTopRowFirst()
        {
            var b = BoardText.Parse("R G\nB Y");
            Assert.AreEqual(PieceColor.Blue, b[new GridPos(0, 0)].Piece.Color);
            Assert.AreEqual(PieceColor.Green, b[new GridPos(1, 1)].Piece.Color);
        }

        [Test]
        public void Parse_AllTokenKinds()
        {
            var b = BoardText.Parse("_ . 2 H\nV D X K!\nR! Y B G");
            Assert.IsNull(b[new GridPos(0, 2)].Piece);
            Assert.AreEqual(CellKind.Gap, b[new GridPos(1, 2)].Kind);
            Assert.AreEqual(2, b[new GridPos(2, 2)].Cardboard);
            Assert.AreEqual(SpecialKind.Spotlight, b[new GridPos(3, 2)].Piece.Special);
            Assert.AreEqual(LineAxis.Horizontal, b[new GridPos(3, 2)].Piece.Axis);
            Assert.AreEqual(LineAxis.Vertical, b[new GridPos(0, 1)].Piece.Axis);
            Assert.AreEqual(SpecialKind.Drone, b[new GridPos(1, 1)].Piece.Special);
            Assert.AreEqual(SpecialKind.Pyro, b[new GridPos(2, 1)].Piece.Special);
            Assert.IsTrue(b[new GridPos(3, 1)].Dark);
            Assert.AreEqual(SpecialKind.Clapper, b[new GridPos(3, 1)].Piece.Special);
            Assert.IsTrue(b[new GridPos(0, 0)].Dark);
            Assert.AreEqual(PieceColor.Red, b[new GridPos(0, 0)].Piece.Color);
        }

        [Test]
        public void Format_RoundTrips()
        {
            const string t = "_ . 2 H\nV D X K!\nR! Y B G";
            Assert.AreEqual(t, BoardText.Format(BoardText.Parse(t)));
        }

        [Test]
        public void Parse_BadToken_Throws()
        {
            Assert.Throws<FormatException>(() => BoardText.Parse("R Z"));
        }

        [Test]
        public void Parse_DarkOnGap_Throws()
        {
            Assert.Throws<FormatException>(() => BoardText.Parse(".!"));
        }

        [Test]
        public void Parse_DarkOnCardboard_Throws()
        {
            Assert.Throws<FormatException>(() => BoardText.Parse("2!"));
        }

        [Test]
        public void Parse_RaggedRows_Throws()
        {
            Assert.Throws<FormatException>(() => BoardText.Parse("R G\nB"));
        }

        [Test]
        public void PieceColor_HasFiveColours()
        {
            // Names come back in value order, so this also pins the ints stored in level assets.
            CollectionAssert.AreEqual(new[] { "Red", "Yellow", "Blue", "Green", "Purple" }, Enum.GetNames(typeof(PieceColor)));
            Assert.AreEqual(5, Enum.GetValues(typeof(PieceColor)).Length);
        }

        [Test]
        public void Parse_FormerOrangeToken_Throws()
        {
            foreach (var t in new[] { "O", "R O", "O!", "O#" })
                StringAssert.Contains("unknown token", Assert.Throws<FormatException>(() => BoardText.Parse(t), t).Message);
        }

        [Test]
        public void Format_EveryColour_RoundTrips()
        {
            const string t = "R Y B G P";
            var b = BoardText.Parse(t);
            CollectionAssert.AreEqual((PieceColor[])Enum.GetValues(typeof(PieceColor)),
                Enumerable.Range(0, 5).Select(x => b[new GridPos(x, 0)].Piece.Color));
            Assert.AreEqual(t, BoardText.Format(b));
        }

        [Test]
        public void PieceIds_AreUnique()
        {
            var b = BoardText.Parse("R G B\nY R P");
            Assert.AreEqual(6, b.AllPositions().Select(p => b[p].Piece.Id).Distinct().Count());
        }
    }
}
