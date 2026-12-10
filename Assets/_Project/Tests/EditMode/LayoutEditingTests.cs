using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    public class LayoutEditingTests
    {
        [Test]
        public void Resize_Grow_KeepsBottomLeft()
        {
            Assert.AreEqual("_ _ _\nR G _\nB Y _", LayoutEditing.Resize("R G\nB Y", 3, 3));
        }

        [Test]
        public void Resize_Shrink_KeepsBottomLeft()
        {
            Assert.AreEqual("B", LayoutEditing.Resize("R G\nB Y", 1, 1));
        }

        [Test]
        public void Resize_InvalidLayout_AllEmpty()
        {
            Assert.AreEqual("_ _\n_ _", LayoutEditing.Resize("garbage ? here", 2, 2));
            Assert.AreEqual("_ _", LayoutEditing.Resize("", 2, 1));
        }

        [Test]
        public void Paint_SetsToken()
        {
            Assert.AreEqual("R .\nB Y", LayoutEditing.Paint("R G\nB Y", P(1, 1), "."));
            Assert.AreEqual("R G\n2 Y", LayoutEditing.Paint("R G\nB Y", P(0, 0), "2"));
        }

        [Test]
        public void Paint_KeepsDarkWhereAllowed()
        {
            Assert.AreEqual("H!", LayoutEditing.Paint("R!", P(0, 0), "H"));
            Assert.AreEqual("1", LayoutEditing.Paint("R!", P(0, 0), "1"));
            Assert.AreEqual(".", LayoutEditing.Paint("_!", P(0, 0), "."));
        }

        [Test]
        public void ToggleDark_OnPieceAndEmpty()
        {
            Assert.AreEqual("R! _", LayoutEditing.ToggleDark("R _", P(0, 0)));
            Assert.AreEqual("R _!", LayoutEditing.ToggleDark("R _", P(1, 0)));
            Assert.AreEqual("R _", LayoutEditing.ToggleDark("R! _", P(0, 0)));
        }

        [Test]
        public void ToggleDark_OnCardboardOrGap_NoChange()
        {
            Assert.AreEqual("2 .", LayoutEditing.ToggleDark("2 .", P(0, 0)));
            Assert.AreEqual("2 .", LayoutEditing.ToggleDark("2 .", P(1, 0)));
        }
    }
}
