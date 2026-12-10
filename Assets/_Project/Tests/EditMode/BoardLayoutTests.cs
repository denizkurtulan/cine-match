using Match3.Core;
using Match3.Game;
using NUnit.Framework;
using UnityEngine;

namespace Match3.Tests
{
    public class BoardLayoutTests
    {
        private const float Top = 2.4f, Bottom = 1.6f, Eps = 1e-4f;

        private static readonly Rect[] SafeAreas =
        {
            new Rect(0, 0, 10.8f, 19.2f),       // 9:16
            new Rect(0, 1.02f, 10.8f, 21.36f),  // 9:21 with notch (23.4 tall minus 1.32 top, 1.02 bottom)
            new Rect(0, 0, 15.36f, 20.48f),     // 3:4 tablet
        };

        private static readonly (int w, int h)[] Boards = { (9, 11), (7, 9), (5, 5) };

        [Test]
        public void BoardLayout_FitsSafeArea_AcrossAspects()
        {
            foreach (var safe in SafeAreas)
            foreach (var (w, h) in Boards)
            {
                var layout = new BoardLayout(w, h, safe, Top, Bottom);
                var avail = new Rect(safe.x, safe.y + Bottom, safe.width, safe.height - Top - Bottom);
                var r = layout.BoardRect;
                var tag = $"{safe} {w}x{h}";
                Assert.GreaterOrEqual(r.xMin, avail.xMin - Eps, tag);
                Assert.LessOrEqual(r.xMax, avail.xMax + Eps, tag);
                Assert.GreaterOrEqual(r.yMin, avail.yMin - Eps, tag);
                Assert.LessOrEqual(r.yMax, avail.yMax + Eps, tag);
                Assert.IsTrue(Mathf.Abs(r.width - avail.width) < Eps || Mathf.Abs(r.height - avail.height) < Eps, tag + " fills one dimension");
                Assert.AreEqual(r.width / w, r.height / h, Eps, tag + " square cells");
                Assert.AreEqual(r.width / w, layout.CellSize, Eps, tag);
                Assert.AreEqual(avail.center.x, r.center.x, Eps, tag + " centered");
                for (var x = 0; x < w; x++)
                for (var y = 0; y < h; y++)
                {
                    var p = new GridPos(x, y);
                    Assert.IsTrue(layout.TryWorldToCell(layout.CellToWorld(p), out var back), tag + p);
                    Assert.AreEqual(p, back, tag);
                }
                Assert.IsFalse(layout.TryWorldToCell(new Vector2(r.xMin - 0.01f, r.center.y), out _), tag);
                Assert.IsFalse(layout.TryWorldToCell(new Vector2(r.center.x, r.yMax + 0.01f), out _), tag);
            }
        }

        [Test]
        public void BoardLayout_KeepsSideMargin()
        {
            var safe = new Rect(0, 0, 10.8f, 23.4f);
            var layout = new BoardLayout(9, 9, safe, Top, Bottom, 0.5f);
            Assert.AreEqual(0.5f, layout.BoardRect.xMin, Eps);
            Assert.AreEqual(10.3f, layout.BoardRect.xMax, Eps);
            Assert.AreEqual(9.8f / 9f, layout.CellSize, Eps);
        }
    }
}
