using System.Linq;
using Match3.Core;
using Match3.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Match3.Tests
{
    /// <summary>Plays every shipped level with a greedy player and checks the board's invariants after each move.</summary>
    public class LevelAutoplayTests
    {
        private const string CatalogPath = "Assets/_Project/Levels/LevelCatalog.asset";

        private static LevelCatalog Catalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(CatalogPath);
            Assert.IsNotNull(catalog, "level catalog missing: run Match3 ▸ Create Default Levels");
            return catalog;
        }

        [Test]
        public void Catalog_HasFifteenLevels()
        {
            Assert.AreEqual(15, Catalog().levels.Count);
        }

        [Test]
        public void AllLevels_Validate()
        {
            foreach (var level in Catalog().levels)
                CollectionAssert.IsEmpty(LevelValidator.Validate(level.ToLevelData()), level.levelName);
        }

        private static void AssertInvariants(Board b, string tag)
        {
            Assert.AreEqual(0, MatchFinder.Find(b).Count, tag + " matches at rest");
            foreach (var p in b.AllPositions())
                if (b[p].IsPlayable) Assert.IsNotNull(b[p].Piece, $"{tag} empty playable cell {p}");
            var ids = b.AllPositions().Where(p => b[p].Piece != null).Select(p => b[p].Piece.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count(), tag + " duplicate ids");
        }

        internal static GameState Autoplay(LevelData data, string tag)
        {
            var g = Match3Game.FromLevel(data);
            AssertInvariants(g.Board, tag + " start");
            var accepted = 0;
            while (g.State == GameState.Playing)
            {
                var m = MoveFinder.FindAny(g.Board);
                Assert.IsTrue(m.HasValue, tag + " stuck: no move while playing");
                var special = g.Board.AllPositions().FirstOrDefault(p => g.Board[p].Piece != null && g.Board[p].Piece.IsSpecial && g.Board[p].IsPlayable && !g.Board[p].Curtain);
                var hasSpecial = g.Board.InBounds(special) && g.Board[special].Piece != null && g.Board[special].Piece.IsSpecial && !g.Board[special].Curtain;
                var r = hasSpecial ? g.Tap(special) : m.Value.a == m.Value.b ? g.Tap(m.Value.a) : g.TrySwap(m.Value.a, m.Value.b);
                Assert.IsTrue(r.Accepted, $"{tag} move {accepted} rejected");
                accepted++;
                Assert.LessOrEqual(accepted, data.Moves, tag + " played past the move limit");
                AssertInvariants(g.Board, $"{tag} after move {accepted}");
                Assert.AreEqual(g.State != GameState.Playing, r.Events.LastOrDefault() is GameEnded, tag + " GameEnded only when the game ends");
            }
            if (g.State == GameState.Lost) Assert.AreEqual(0, g.MovesLeft, tag);
            return g.State;
        }

        [Test]
        public void Autoplay_HandlesTapeAndProps()
        {
            var goals = new[] { new Goal(GoalType.DropProps, 3), new Goal(GoalType.CutTape, 6) };
            for (uint seed = 1; seed <= 20; seed++)
                Autoplay(new LevelData("tape and props", 7, 7, PropTests.MixedLayout, 4 + (int)(seed % 2), 30, goals, seed), $"tape and props seed {seed}");
        }

        [Test]
        public void AllLevels_Autoplay_Invariants()
        {
            foreach (var level in Catalog().levels)
            {
                var data = level.ToLevelData();
                for (uint k = 0; k < 3; k++)
                {
                    var d = new LevelData(data.Name, data.Width, data.Height, data.Layout, data.ColorCount, data.Moves, data.Goals, data.Seed + k);
                    Autoplay(d, $"{level.levelName} seed {d.Seed}");
                }
            }
        }
    }
}
