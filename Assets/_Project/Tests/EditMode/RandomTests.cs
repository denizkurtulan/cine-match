using System;
using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using NUnit.Framework;

namespace Match3.Tests
{
    public class RandomTests
    {
        [Test]
        public void SeededRandom_SameSeed_SameSequence()
        {
            var a = new SeededRandom(42);
            var b = new SeededRandom(42);
            for (var i = 0; i < 1000; i++) Assert.AreEqual(a.Next(1000), b.Next(1000));
        }

        [Test]
        public void SeededRandom_DifferentSeed_Differs()
        {
            var a = new SeededRandom(1);
            var b = new SeededRandom(2);
            var same = Enumerable.Range(0, 100).Count(_ => a.Next(1000) == b.Next(1000));
            Assert.Less(same, 10);
        }

        [Test]
        public void SeededRandom_Next_InRange()
        {
            var r = new SeededRandom(7);
            var counts = new int[6];
            for (var i = 0; i < 10000; i++)
            {
                var v = r.Next(6);
                Assert.That(v, Is.InRange(0, 5));
                counts[v]++;
            }
            foreach (var c in counts) Assert.GreaterOrEqual(c, 1400);
        }

        [Test]
        public void SeededRandom_ZeroSeed_StillRandom()
        {
            var r = new SeededRandom(0);
            Assert.AreEqual(1, Enumerable.Range(0, 50).Select(_ => r.Next(1000)).Distinct().Count() > 40 ? 1 : 0);
        }

        [Test]
        public void RandomPieceSource_RespectsColorCount()
        {
            var board = new Board(1, 1);
            var src = new RandomPieceSource(new SeededRandom(3), 4);
            var seen = new HashSet<PieceColor>();
            for (var i = 0; i < 2000; i++)
            {
                var p = src.Next(board, 0);
                Assert.IsFalse(p.IsSpecial);
                seen.Add(p.Color);
            }
            CollectionAssert.AreEquivalent(new[] { PieceColor.Red, PieceColor.Yellow, PieceColor.Blue, PieceColor.Green }, seen);
        }

        [Test]
        public void ScriptedPieceSource_ConsumesPerColumn()
        {
            var board = new Board(2, 1);
            var src = new ScriptedPieceSource("R G", "B");
            Assert.AreEqual(PieceColor.Red, src.Next(board, 0).Color);
            Assert.AreEqual(PieceColor.Blue, src.Next(board, 1).Color);
            Assert.AreEqual(PieceColor.Green, src.Next(board, 0).Color);
            Assert.Throws<InvalidOperationException>(() => src.Next(board, 1));
        }

        [Test]
        public void ScriptedPieceSource_NonColourToken_Throws()
        {
            var board = new Board(1, 1);
            foreach (var token in new[] { "O", "H", "_" }) // "O" was the sixth colour once
                Assert.Throws<FormatException>(() => new ScriptedPieceSource(token).Next(board, 0), token);
            Assert.AreEqual(PieceColor.Purple, new ScriptedPieceSource("P").Next(board, 0).Color);
        }

        [Test]
        public void ScriptedPieceSource_IdsComeFromBoard()
        {
            var board = new Board(1, 1);
            var src = new ScriptedPieceSource("R R");
            Assert.AreNotEqual(src.Next(board, 0).Id, src.Next(board, 0).Id);
        }
    }
}
