using Match3.Game;
using NUnit.Framework;
using UnityEngine;

namespace Match3.Tests
{
    /// <summary>
    /// The project enters Play Mode without reloading the domain, so static caches outlive a play session while the
    /// sprites they hold are destroyed at its end. A cache must never hand out a destroyed sprite.
    /// </summary>
    public class ArtCacheTests
    {
        [Test]
        public void AGeneratedSprite_DestroyedAfterAPlaySession_IsMadeAgain()
        {
            var first = PlaceholderArt.Square();
            Assert.IsTrue(first != null);
            Object.DestroyImmediate(first.texture);
            Object.DestroyImmediate(first);
            var again = PlaceholderArt.Square();
            Assert.IsTrue(again != null, "the cache handed out a destroyed sprite (it starts the next level with a NullReferenceException)");
            Assert.IsTrue(again.texture != null);
        }

        [Test]
        public void AnApprovedSprite_UnloadedAfterAPlaySession_IsLoadedAgain()
        {
            var first = PlaceholderArt.Cinema();
            Assume.That(first != null, "needs the cinema art");
            Resources.UnloadAsset(first);
            var again = PlaceholderArt.Cinema();
            Assert.IsTrue(again != null && again.texture != null);
        }
    }
}
