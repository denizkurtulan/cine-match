using Match3.Game;
using NUnit.Framework;
using UnityEngine;

namespace Match3.Tests
{
    /// <summary>Where the board and the studio painting sit on a tall phone (world units = pixels / 100).</summary>
    public class FramingTests
    {
        private static readonly Vector2 Phone = new Vector2(10.8f, 23.4f);   // 1080 × 2340
        private static readonly Vector2 Painting = new Vector2(1024f, 1536f);

        [Test]
        public void Cinema_TheBoardIsCentredOnTheScreen()
        {
            var safe = new Rect(0f, 0f, Phone.x, Phone.y);
            // bg_cinema cover-fitted to the phone: 1.5 × 15.6 wide, 23.4 tall, its screen 20 %–80 % of the height.
            var screen = new Rect(-2.4f, 23.4f * (1f - 1228f / 1536f), 15.6f, 23.4f * 922f / 1536f);
            float top = Phone.y * 0.16f, bottom = Phone.y * 0.07f;
            GameController.CentreOn(screen, safe, 0.4f, ref top, ref bottom);
            var layout = new BoardLayout(8, 9, safe, top, bottom, 0.4f);
            Assert.AreEqual(screen.center.y, layout.BoardRect.center.y, 0.01f, "centred on the screen");
            Assert.GreaterOrEqual(layout.BoardRect.yMin, screen.yMin, "inside the screen");
            Assert.LessOrEqual(layout.BoardRect.yMax, screen.yMax, "inside the screen");
            Assert.LessOrEqual(layout.BoardRect.yMax, Phone.y * 0.84f + 1e-3f, "clear of the bar above");
        }

        [Test]
        public void Cinema_AScreenOutsideTheMargins_LeavesThemAlone()
        {
            var safe = new Rect(0f, 0f, Phone.x, Phone.y);
            var screen = new Rect(0f, 21f, Phone.x, 2f); // its middle is under the bar
            float top = 3f, bottom = 1f;
            GameController.CentreOn(screen, safe, 0.4f, ref top, ref bottom);
            Assert.AreEqual(3f, top);
            Assert.AreEqual(1f, bottom);
        }

        [Test]
        public void Studio_GlidesToAnElementOffToTheSide_NoFurtherThanTheCrop()
        {
            var view = new Vector2(1080f, 2340f);
            var fit = 2340f / 1536f;
            var crop = (1024f * fit - 1080f) * 0.5f;
            Assert.AreEqual(crop, StudioScene.PanTo(124f, Painting, view), 0.5f, "the spotlights at the far left: slide right all the way");
            Assert.AreEqual(-crop, StudioScene.PanTo(864f, Painting, view), 0.5f, "the crane at the far right: slide left all the way");
            Assert.AreEqual(-(600f - 512f) * fit, StudioScene.PanTo(600f, Painting, view), 0.5f, "a little right of the middle: brought to the middle");
            Assert.AreEqual(0f, StudioScene.PanTo(512f, Painting, view), 0.01f, "the carpet in the middle: no slide");
            Assert.AreEqual(0f, StudioScene.PanTo(124f, Painting, new Vector2(2048f, 2340f)), 0.01f, "nothing cropped on a wide screen");
        }

        [Test]
        public void Backdrop_SlidesByAShareOfItsCrop()
        {
            var b = Backdrop.Create(null);
            try
            {
                b.Use(PlaceholderArt.AreaEmpty(Studio.Areas[0]));
                var size = (Vector2)b.Current.bounds.size;
                var center = Phone * 0.5f;
                b.Fit(center, Phone);
                var k = Backdrop.CoverScale(size, Phone);
                var crop = (size.x * k - Phone.x) * 0.5f;
                Assert.AreEqual(center.x, b.transform.position.x, 1e-3f);
                b.Pan(1f);
                Assert.AreEqual(center.x + crop, b.transform.position.x, 1e-3f);
                b.Pan(-0.5f);
                Assert.AreEqual(center.x - crop * 0.5f, b.transform.position.x, 1e-3f);
                b.Use(b.Current);
                Assert.AreEqual(center.x - crop * 0.5f, b.transform.position.x, 1e-3f, "the same image keeps its slide");
            }
            finally
            {
                Object.DestroyImmediate(b.gameObject);
            }
        }
    }
}
