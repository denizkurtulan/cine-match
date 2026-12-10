using System;
using Match3.Game;
using NUnit.Framework;
using UnityEngine;

namespace Match3.Tests
{
    /// <summary>The board tray's outline on the shapes that matter: a rectangle, an L, a hole, a one-cell spur.</summary>
    public class BoardTrayTests
    {
        /// <summary>A grid from rows written top first: '#' is a cell, '.' a gap.</summary>
        private static Func<int, int, bool> Grid(params string[] rowsTopFirst)
        {
            var h = rowsTopFirst.Length;
            return (x, y) => y >= 0 && y < h && x >= 0 && x < rowsTopFirst[h - 1 - y].Length && rowsTopFirst[h - 1 - y][x] == '#';
        }

        [Test]
        public void Rectangle_EdgesOnTheCellBorders_CornersRounded()
        {
            var g = Grid("###", "###");
            Assert.AreEqual(0.5f, BoardTray.Coverage(g, 0f, 1f, BoardTray.Round), 1e-4f, "a straight edge lies on the cell border");
            Assert.IsTrue(BoardTray.OnTray(g, 1.5f, 1f), "the middle is tray");
            Assert.IsTrue(BoardTray.OnTray(g, 0.02f, 1f), "just inside a straight edge is tray");
            Assert.IsFalse(BoardTray.OnTray(g, -0.02f, 1f), "just outside it is not");
            Assert.IsFalse(BoardTray.OnTray(g, 0.03f, 0.03f), "the corner is rounded off");
            Assert.IsTrue(BoardTray.OnTray(g, 0.2f, 0.2f), "but not by much");
        }

        [Test]
        public void Rim_RunsItsWidthOutsideStraightEdges_AndRoundsCorners()
        {
            var g = Grid("###", "###");
            Assert.IsTrue(BoardTray.OnRim(g, -BoardTray.RimWidth + 0.02f, 1f), "the rim reaches its width out");
            Assert.IsFalse(BoardTray.OnRim(g, -BoardTray.RimWidth - 0.02f, 1f), "and no further");
            Assert.IsFalse(BoardTray.OnRim(g, -BoardTray.RimWidth + 0.02f, -BoardTray.RimWidth + 0.02f), "its corner is round, not square");
        }

        [Test]
        public void LShape_TheInnerCornerFillsInSoftly()
        {
            var g = Grid("#..", "###");
            // The inner corner is at (1, 1): just outside both edges, in the missing cell, the tray fills in.
            Assert.IsTrue(BoardTray.OnTray(g, 1.03f, 1.03f), "the inner corner is filleted");
            Assert.IsFalse(BoardTray.OnTray(g, 1.3f, 1.3f), "but only near the corner");
            Assert.IsFalse(BoardTray.OnTray(g, 2.5f, 1.5f), "the gap stays a gap");
        }

        [Test]
        public void Hole_StaysOpen_WithTheRimRunningInsideIt()
        {
            var g = Grid("###", "#.#", "###");
            Assert.IsFalse(BoardTray.OnTray(g, 1.5f, 1.5f), "the hole's middle is not tray");
            Assert.IsFalse(BoardTray.OnRim(g, 1.5f, 1.5f), "nor rim");
            Assert.IsTrue(BoardTray.OnRim(g, 1f + BoardTray.RimWidth - 0.02f, 1.5f), "the rim lines the hole's edge");
            Assert.IsFalse(BoardTray.OnTray(g, 1f + 0.02f, 1.5f), "the tray stops at the cell border");
        }

        [Test]
        public void OneCellSpur_KeepsItsWidth_ItsTipRounded()
        {
            var g = Grid(".#.", "###");
            Assert.IsTrue(BoardTray.OnTray(g, 1.5f, 1.5f), "the spur's middle is tray");
            Assert.IsTrue(BoardTray.OnTray(g, 1.02f, 1.5f), "it keeps its full width");
            Assert.IsFalse(BoardTray.OnTray(g, 0.98f, 1.5f));
            Assert.IsFalse(BoardTray.OnTray(g, 1.03f, 1.97f), "its tip's corners are round");
            Assert.IsTrue(BoardTray.OnTray(g, 1.5f, 1.98f), "its tip's middle reaches the border");
        }

        private static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        [Test]
        public void CellTones_AreAShadeDarker_StillWarmCream()
        {
            // Asked 2026-12-08: "ızgara biraz daha koyu olsun". Was ≈0.95 and ≈0.89.
            Assert.That(Luma(BoardTray.Light), Is.InRange(0.84f, 0.88f), "light cell");
            Assert.That(Luma(BoardTray.Light) - Luma(BoardTray.Dark), Is.InRange(0.04f, 0.08f), "the checker stays gentle");
            foreach (var c in new[] { BoardTray.Light, BoardTray.Dark })
                Assert.IsTrue(c.r > c.g && c.g > c.b, "warm cream, not grey");
        }
    }
}
