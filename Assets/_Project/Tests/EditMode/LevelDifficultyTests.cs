using System.Linq;
using Match3.Core;
using Match3.Game;
using NUnit.Framework;
using UnityEditor;

namespace Match3.Tests
{
    /// <summary>
    /// Locks the difficulty curve: the greedy autoplayer (taps a special first, else the first legal swap) must win
    /// each level about as often as its target. Absolute rates differ from a human's; the shape of the curve is the point.
    /// Seeds here (Seed+100..) differ from the ones the move counts were measured on (Seed+1000..).
    /// </summary>
    public class LevelDifficultyTests
    {
        private const int Games = 40;
        private const int Band = 5; // ±5 wins of 40 = ±12.5 points

        // Target greedy win rate per level, in percent (docs/design/level-plan.md): a gentle demo curve, 75–95% except the
        // Hard Level 12 (50%) and the Super Hard Level 14 (35%); every Premiere (5, 10, 15) at 95%.
        private static readonly int[] Targets =
        {
            95, 95, 90, 90, 95,
            90, 85, 85, 75, 95,
            85, 50, 80, 35, 95,
        };

        [Test]
        public void GreedyWinRate_FollowsTheCurve()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/_Project/Levels/LevelCatalog.asset");
            Assert.AreEqual(Targets.Length, catalog.levels.Count);
            var report = new System.Text.StringBuilder();
            var failures = 0;
            for (var i = 0; i < Targets.Length; i++)
            {
                var d = catalog.levels[i].ToLevelData();
                var wins = Enumerable.Range(0, Games).Count(k =>
                    LevelAutoplayTests.Autoplay(new LevelData(d.Name, d.Width, d.Height, d.Layout, d.ColorCount, d.Moves, d.Goals, d.Seed + 100 + (uint)k), d.Name) == GameState.Won);
                var expected = Targets[i] * Games / 100;
                var ok = System.Math.Abs(wins - expected) <= Band;
                if (!ok) failures++;
                report.AppendLine($"{d.Name}: {wins}/{Games} (target {expected}±{Band}){(ok ? "" : "  <-- off")}");
            }
            UnityEngine.Debug.Log("Match3 difficulty:\n" + report);
            Assert.AreEqual(0, failures, report.ToString());
        }
    }
}
