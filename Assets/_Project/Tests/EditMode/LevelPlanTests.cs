using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using Match3.Game;
using NUnit.Framework;
using UnityEditor;

namespace Match3.Tests
{
    /// <summary>
    /// Keeps the fifteen demo levels on the plan of docs/design/level-plan.md: three episodes of five, one Hard (12) and
    /// one Super Hard (14), moves in each episode's band, obstacle goals that ask for every obstacle, every mechanic
    /// arriving on its level, staged specials on levels 1–4, a ready combo on every Premiere and every kind of special
    /// on the finale.
    /// </summary>
    public class LevelPlanTests
    {
        private static List<LevelAsset> Levels() =>
            AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/_Project/Levels/LevelCatalog.asset").levels;

        private static int Episode(int i) => i / 5 + 1; // i is 0-based
        private static bool Premiere(int i) => i % 5 == 4;

        /// <summary>The kinds of two free specials side by side on the opening board (a combo one swap away), or null.</summary>
        private static string ReadyCombo(LevelAsset level)
        {
            var b = BoardText.Parse(level.layout);
            foreach (var p in b.AllPositions())
            foreach (var q in new[] { new GridPos(p.X + 1, p.Y), new GridPos(p.X, p.Y + 1) })
            {
                if (!b.InBounds(q)) continue;
                Piece x = b[p].Piece, y = b[q].Piece;
                if (x == null || y == null || !x.IsSpecial || !y.IsSpecial || b[p].Curtain || b[q].Curtain) continue;
                return string.Join("+", new[] { x.Special, y.Special }.OrderBy(k => k));
            }
            return null;
        }

        [Test]
        public void Fifteen_InThreeEpisodesOfFive()
        {
            Assert.AreEqual(15, Levels().Count);
        }

        [Test]
        public void OneHard_At12_OneSuperHard_At14()
        {
            var levels = Levels();
            for (var i = 0; i < levels.Count; i++)
            {
                Assert.AreEqual(i == 11, levels[i].hard, $"{levels[i].levelName} Hard");
                Assert.AreEqual(i == 13, levels[i].superHard, $"{levels[i].levelName} Super Hard");
            }
        }

        [Test]
        public void Moves_StayInTheEpisodeBand_AndNeighboursStayClose()
        {
            var levels = Levels();
            for (var i = 0; i < levels.Count; i++)
            {
                int lo = Episode(i) == 1 ? 22 : 20, hi = Episode(i) == 1 ? 30 : 28;
                Assert.That(levels[i].moves, Is.InRange(lo, hi), levels[i].levelName);
                if (i > 0 && !Premiere(i) && !Premiere(i - 1))
                    Assert.LessOrEqual(System.Math.Abs(levels[i].moves - levels[i - 1].moves), 8, levels[i].levelName + " next to the one before");
            }
        }

        [Test]
        public void ObstacleGoals_AskForEveryObstacleOnTheBoard()
        {
            foreach (var level in Levels())
            {
                var b = BoardText.Parse(level.layout);
                var cells = b.AllPositions().Select(p => b[p]).ToList();
                foreach (var g in level.goals)
                {
                    int onBoard;
                    switch (g.type)
                    {
                        case GoalType.ClearCardboard: onBoard = cells.Count(c => c.Cardboard > 0); break;
                        case GoalType.LightAllDark: onBoard = cells.Count(c => c.Dark); break;
                        case GoalType.OpenCurtains: onBoard = cells.Count(c => c.Curtain); break;
                        case GoalType.CutTape: onBoard = cells.Sum(c => c.Tape); break;
                        case GoalType.DropProps: onBoard = cells.Count(c => c.Piece != null && c.Piece.IsProp); break;
                        case GoalType.ClearGels: onBoard = cells.Count(c => c.Gel != null); break;
                        case GoalType.ClearSandbags: onBoard = cells.Count(c => c.Sandbag); break;
                        default: continue;
                    }
                    Assert.AreEqual(onBoard, g.target, $"{level.levelName} {g.type}");
                }
            }
        }

        [Test]
        public void EveryMechanic_ArrivesOnItsLevel()
        {
            var levels = Levels();
            var first = new Dictionary<string, int>();
            void Seen(string key, int i) { if (!first.ContainsKey(key)) first[key] = i + 1; }
            for (var i = 0; i < levels.Count; i++)
            {
                foreach (var f in NewOnSet.In(levels[i].ToLevelData(), levels[i].machines)) Seen(f.Key, i);
                var b = BoardText.Parse(levels[i].layout);
                foreach (var p in b.AllPositions())
                {
                    if (b[p].Cardboard >= 3) Seen("cardboard3", i);
                    if (b[p].Curtain && b[p].Piece != null && b[p].Piece.IsSpecial) Seen("special behind a curtain", i);
                }
            }
            var expected = new Dictionary<string, int>
            {
                { "cardboard", 5 }, { "dark", 6 }, { "machine", 7 }, { "cardboard3", 7 }, { "curtain", 8 },
                { "special behind a curtain", 8 }, { "tape", 11 }, { "props", 13 },
            };
            CollectionAssert.AreEquivalent(expected, first);
        }

        [Test]
        public void Levels1To4_StageOneSpecialEach_AndTheHandShowsIt()
        {
            var expected = new[] { MatchShape.FourLine, MatchShape.Square, MatchShape.LT, MatchShape.FiveLine };
            var levels = Levels();
            for (var i = 0; i < expected.Length; i++)
            {
                var g = Match3Game.FromLevel(levels[i].ToLevelData());
                var hint = MoveFinder.FindHint(g.Board).Value;
                var b = g.Board.Clone();
                var t = b[hint.a].Piece;
                b[hint.a].Piece = b[hint.b].Piece;
                b[hint.b].Piece = t;
                var best = MatchFinder.Find(b).Select(m => m.Shape).Max();
                Assert.AreEqual(expected[i], best, levels[i].levelName);
            }
        }

        [Test]
        public void Premieres_OfferAReadyCombo_EachADifferentOne_OnFourColours()
        {
            var levels = Levels();
            var combos = new List<string>();
            for (var i = 0; i < levels.Count; i++)
            {
                var combo = ReadyCombo(levels[i]);
                if (!Premiere(i))
                {
                    Assert.IsNull(combo, levels[i].levelName + ": ready combos wait for the Premieres");
                    continue;
                }
                Assert.IsNotNull(combo, levels[i].levelName + " has two specials side by side");
                combos.Add(combo);
                Assert.AreEqual(4, levels[i].colorCount, levels[i].levelName);
            }
            Assert.AreEqual(3, combos.Count);
            Assert.AreNotEqual(combos[0], combos[1], "Level 10 shows another combo than Level 5");
        }

        [Test]
        public void TheFinale_HasEveryKindOfSpecial()
        {
            var b = BoardText.Parse(Levels()[14].layout);
            var kinds = b.AllPositions().Where(p => b[p].Piece != null && b[p].Piece.IsSpecial).Select(p => b[p].Piece.Special).Distinct();
            CollectionAssert.IsSupersetOf(kinds, new[] { SpecialKind.Spotlight, SpecialKind.Drone, SpecialKind.Pyro, SpecialKind.Clapper });
        }
    }
}
