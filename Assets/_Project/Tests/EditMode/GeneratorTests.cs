using System;
using System.Linq;
using Match3.Core;
using NUnit.Framework;
using static Match3.Tests.TestBoards;

namespace Match3.Tests
{
    public class GeneratorTests
    {
        public const string BigLayout =
            ". . _ _ _ _ _ . .\n" +
            "_ _ _ _ _ _ _ _ _\n" +
            "_ _ 2 _ _ _ 1 _ _\n" +
            "_ _ _ _ _ _ _ _ _\n" +
            "_ _ _ _ . _ _ _ _\n" +
            "_ _ _ _ _ _ _ _ _\n" +
            "_ 3 _ _ _ _ _ 2 _\n" +
            "_ _ _ _ _ _ _ _ _\n" +
            "_ _ _ _ 1 _ _ _ _\n" +
            "_ _ _ _ _ _ _ _ _\n" +
            "_ _ _ _ _ _ _ _ _";

        public static LevelData Level(string layout, int colors = 5, uint seed = 1, int moves = 20, params Goal[] goals)
        {
            var b = BoardText.Parse(layout);
            return new LevelData("test", b.Width, b.Height, layout, colors, moves,
                goals.Length > 0 ? goals : new[] { new Goal(GoalType.CollectColor, 999, PieceColor.Red) }, seed);
        }

        [Test]
        public void Generator_NoInitialMatches()
        {
            for (uint s = 1; s <= 200; s++)
                Assert.AreEqual(0, MatchFinder.Find(BoardGenerator.Create(Level(BigLayout), new SeededRandom(s))).Count, $"seed {s}");
        }

        [Test]
        public void Generator_NoInitialMatches_FewColors()
        {
            for (uint s = 1; s <= 200; s++)
                Assert.AreEqual(0, MatchFinder.Find(BoardGenerator.Create(Level("_ _ _ _\n_ _ _ _\n_ _ _ _\n_ _ _ _", 2), new SeededRandom(s))).Count, $"seed {s}");
        }

        [Test]
        public void Generator_HasMove()
        {
            for (uint s = 1; s <= 200; s++)
                Assert.IsTrue(MoveFinder.HasAnyMove(BoardGenerator.Create(Level(BigLayout), new SeededRandom(s))), $"seed {s}");
        }

        [Test]
        public void Generator_FillsAllPlayable()
        {
            var b = BoardGenerator.Create(Level(BigLayout), new SeededRandom(3));
            foreach (var p in b.AllPositions()) Assert.AreEqual(b[p].IsPlayable, b[p].Piece != null, p.ToString());
            Assert.AreEqual(2, b[P(2, 8)].Cardboard);
            Assert.AreEqual(CellKind.Gap, b[P(0, 10)].Kind);
        }

        [Test]
        public void Generator_KeepsFixedPieces()
        {
            var b = BoardGenerator.Create(Level("_ _ _ _\n_ R! _ H\n_ _ _ _\n_ _ _ _"), new SeededRandom(5));
            Assert.AreEqual(PieceColor.Red, b[P(1, 2)].Piece.Color);
            Assert.IsTrue(b[P(1, 2)].Dark);
            Assert.AreEqual(SpecialKind.Spotlight, b[P(3, 2)].Piece.Special);
        }

        [Test]
        public void Generator_SameSeed_SameBoard()
        {
            Assert.AreEqual(BoardText.Format(BoardGenerator.Create(Level(BigLayout), new SeededRandom(9))),
                BoardText.Format(BoardGenerator.Create(Level(BigLayout), new SeededRandom(9))));
        }

        [Test]
        public void Generator_RespectsColorCount()
        {
            var b = BoardGenerator.Create(Level(BigLayout, 4), new SeededRandom(2));
            Assert.IsFalse(b.AllPositions().Any(p => b[p].Piece != null && (int)b[p].Piece.Color >= 4));
        }

        [Test]
        public void Generator_Impossible_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => BoardGenerator.Create(Level("_ _"), new SeededRandom(1)));
        }

        [Test]
        public void FromLevel_UsesLevelSettings()
        {
            var level = Level(BigLayout, 5, 42, 17, new Goal(GoalType.ClearCardboard, 3));
            var g = Match3Game.FromLevel(level);
            Assert.AreEqual(17, g.MovesLeft);
            Assert.AreEqual(GoalType.ClearCardboard, g.Goals[0].Goal.Type);
            Assert.AreEqual(BoardText.Format(BoardGenerator.Create(level, new SeededRandom(42))), BoardText.Format(g.Board));
        }
    }
}
