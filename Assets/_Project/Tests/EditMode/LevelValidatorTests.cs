using System.Linq;
using Match3.Core;
using NUnit.Framework;

namespace Match3.Tests
{
    public class LevelValidatorTests
    {
        private const string Layout5 = "_ _ _ _ _\n_ _ 1 _ _\n_ _ _ _ _\n_ R! _ _ _\n_ _ _ _ _";

        private static LevelData L(string layout = Layout5, int colors = 5, int moves = 20, int? width = null, int? height = null, params Goal[] goals)
        {
            var w = width ?? layout.Split('\n')[0].Split(' ').Length;
            var h = height ?? layout.Split('\n').Length;
            return new LevelData("t", w, h, layout, colors, moves,
                goals.Length > 0 ? goals : new[] { new Goal(GoalType.CollectColor, 10, PieceColor.Red) }, 7);
        }

        private static void AssertError(LevelData level, string fragment)
        {
            var errors = LevelValidator.Validate(level);
            Assert.IsTrue(errors.Any(e => e.Contains(fragment)), $"expected an error containing '{fragment}', got: {string.Join(" | ", errors)}");
        }

        [Test]
        public void Valid_Level_NoErrors()
        {
            CollectionAssert.IsEmpty(LevelValidator.Validate(L(goals: new[]
            {
                new Goal(GoalType.CollectColor, 10, PieceColor.Red),
                new Goal(GoalType.ClearCardboard, 1),
                new Goal(GoalType.LightAllDark, 1),
            })));
        }

        [Test] public void TooWide() => AssertError(L("_ _ _ _ _ _ _ _ _ _"), "9×11");
        [Test] public void TooTall() => AssertError(L(string.Join("\n", Enumerable.Repeat("_ _ _", 12))), "9×11");
        [Test] public void LayoutUnreadable() => AssertError(L("_ Z _"), "Düzen okunamadı");
        [Test] public void SizeMismatch() => AssertError(L(width: 4), "uyuşmuyor");
        [Test] public void ColorCountOutOfRange() => AssertError(L(colors: 3), "Renk sayısı");
        [Test] public void SixColours_Rejected() => AssertError(L(colors: 6), "Renk sayısı 4 ile 5 arasında olmalı.");

        [Test]
        public void FourAndFiveColours_Accepted()
        {
            CollectionAssert.IsEmpty(LevelValidator.Validate(L(colors: 4)));
            CollectionAssert.IsEmpty(LevelValidator.Validate(L(colors: 5)));
        }

        [Test] public void ZeroMoves() => AssertError(L(moves: 0), "Hamle");
        [Test] public void NoGoals() => AssertError(new LevelData("t", 5, 5, Layout5, 5, 20, new Goal[0], 1), "hedef");

        [Test]
        public void FourGoals() => AssertError(L(goals: Enumerable.Repeat(new Goal(GoalType.CollectColor, 5, PieceColor.Red), 4).ToArray()), "hedef");

        [Test] public void CollectColorNotInPalette() => AssertError(L(colors: 4, goals: new Goal(GoalType.CollectColor, 5, PieceColor.Purple)), "rengi");
        [Test] public void CollectTargetZero() => AssertError(L(goals: new Goal(GoalType.CollectColor, 0, PieceColor.Red)), "en az 1");
        [Test] public void CardboardGoalTooHigh() => AssertError(L(goals: new Goal(GoalType.ClearCardboard, 2)), "Karton");
        [Test] public void DarkGoalWithoutDarkTiles() => AssertError(L("_ _ _ _ _\n_ _ _ _ _\n_ _ _ _ _\n_ _ _ _ _\n_ _ _ _ _", goals: new Goal(GoalType.LightAllDark, 1)), "Karanlık");
        [Test] public void FixedPiecesMatch() => AssertError(L("R R R _ _\n_ _ _ _ _\n_ _ _ _ _\n_ _ _ _ _\n_ _ _ _ _"), "eşleşme");
        [Test] public void Unplayable() => AssertError(L("_ _", goals: new Goal(GoalType.CollectColor, 1, PieceColor.Red)), "üretilemiyor");
    }
}
