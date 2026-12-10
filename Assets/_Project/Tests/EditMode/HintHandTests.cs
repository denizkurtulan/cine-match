using Match3.Game;
using Match3.Motion;
using NUnit.Framework;

namespace Match3.Tests
{
    /// <summary>The hint hand shows a move at a calm, readable pace, slower than a real swap.</summary>
    public class HintHandTests
    {
        [Test]
        public void TheHand_DragsSlowerThanASwap()
        {
            Assert.Less(HintHand.Motion.NaturalFrequency, FeelPresets.Swap.NaturalFrequency * 0.7f,
                "the demonstration must be easy to follow, not as quick as the player's own swap");
            Assert.GreaterOrEqual(HintHand.Motion.DampingRatio, 0.8f, "and still land without a wobble");
        }
    }
}
