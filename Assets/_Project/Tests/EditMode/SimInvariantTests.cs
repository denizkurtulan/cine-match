using System.Collections.Generic;
using System.Linq;
using System.Text;
using Match3.Core;
using NUnit.Framework;

namespace Match3.Tests
{
    /// <summary>
    /// Seeded random play on boards full of specials and obstacles. After every move: the board is at rest (no
    /// match), full, its ids unique and new ids only ever grow; an accepted move costs exactly one move, a refused one
    /// changes nothing; and the same seed always plays out the same events.
    /// </summary>
    public class SimInvariantTests
    {
        private const int Seeds = 120;
        private const int MovesPerGame = 40;

        private static readonly string[] Layouts =
        {
            // Specials of every kind next to each other: the random policy keeps finding combos.
            "_ _ _ _ _ _ _\n_ H _ D _ X _\n_ _ K _ V _ _\n_ X _ _ _ D _\n_ _ V _ K _ _\n_ D _ H _ X _\n_ _ _ _ _ _ _",
            // Obstacles: gaps, cardboard, curtains, tape and dark tiles.
            ". _ _ _ _ _ .\n_ 2 _!# _ 1 _ _\n_~ _ X _ _= _ _\n_! _! _! D _! _! _!\n_ _ K _ _ 3 _\n_# _# _ H _ _# _#\n. _ _ _ _ _ .",
            // A plain 8×9 board: long cascades.
            "_ _ _ _ _ _ _ _\n_ _ _ _ _ _ _ _\n_ _ _ _ _ _ _ _\n_ _ _ _ _ _ _ _\n_ _ _ _ _ _ _ _\n_ _ _ _ _ _ _ _\n_ _ _ _ _ _ _ _\n_ _ _ _ _ _ _ _\n_ _ _ _ _ _ _ _",
        };

        private static LevelData Level(int layout, uint seed)
        {
            var text = Layouts[layout];
            var rows = text.Split('\n');
            var goals = new[] { new Goal(GoalType.CollectColor, 9999, PieceColor.Blue) }; // never won: play the full game
            return new LevelData("sim" + layout, rows[0].Split(' ').Length, rows.Length, text, 5, MovesPerGame, goals, seed);
        }

        [Test]
        public void RandomPlay_KeepsBoardInvariants()
        {
            var moves = 0;
            for (var layout = 0; layout < Layouts.Length; layout++)
                for (uint seed = 0; seed < Seeds; seed++)
                    moves += Play(Level(layout, seed), seed, null);
            Assert.Greater(moves, Layouts.Length * Seeds * 10, "the random policy should find plenty of moves");
        }

        [Test]
        public void RandomPlay_IsDeterministic()
        {
            for (var layout = 0; layout < Layouts.Length; layout++)
                for (uint seed = 0; seed < 20; seed++)
                {
                    var first = new StringBuilder();
                    var second = new StringBuilder();
                    Play(Level(layout, seed), seed, first);
                    Play(Level(layout, seed), seed, second);
                    Assert.AreEqual(first.ToString(), second.ToString(), $"layout {layout} seed {seed}");
                }
        }

        /// <summary>Plays random moves (swaps of neighbours, taps) until the game ends; returns the moves accepted.</summary>
        private static int Play(LevelData level, uint seed, StringBuilder log)
        {
            var g = Match3Game.FromLevel(level);
            var policy = new SeededRandom(seed * 7919u + 13u);
            var b = g.Board;
            var maxId = MaxId(b);
            var prevIds = new HashSet<int>(b.AllPositions().Where(p => b[p].Piece != null).Select(p => b[p].Piece.Id));
            var accepted = 0;
            var tries = 0;
            while (g.State == GameState.Playing && tries++ < 4000)
            {
                var a = new GridPos(policy.Next(b.Width), policy.Next(b.Height));
                var tap = policy.Next(6) == 0;
                var dir = new[] { GridPos.Up, GridPos.Down, GridPos.Left, GridPos.Right }[policy.Next(4)];
                var before = BoardText.Format(b);
                var movesBefore = g.MovesLeft;
                var r = tap ? g.Tap(a) : g.TrySwap(a, a + dir);
                var tag = $"{level.Name} seed {seed} move {accepted} {(tap ? "tap " + a : a + "->" + (a + dir))}";
                if (!r.Accepted)
                {
                    Assert.AreEqual(before, BoardText.Format(b), tag + ": a refused move changed the board");
                    Assert.AreEqual(movesBefore, g.MovesLeft, tag + ": a refused move cost a move");
                    continue;
                }
                accepted++;
                if (g.State == GameState.Playing) Assert.AreEqual(movesBefore - 1, g.MovesLeft, tag + ": a move costs one move");
                log?.AppendLine(tag).AppendLine(string.Join(",", r.Events.Select(e => e.ToString())));
                Assert.AreEqual(0, MatchFinder.Find(b).Count, $"{tag}: matches at rest\n{BoardText.Format(b)}");
                var ids = new HashSet<int>();
                foreach (var p in b.AllPositions())
                {
                    var cell = b[p];
                    if (cell.IsFree) Assert.IsNotNull(cell.Piece, $"{tag}: empty cell {p}\n{BoardText.Format(b)}");
                    if (cell.Piece == null) continue;
                    Assert.IsTrue(ids.Add(cell.Piece.Id), $"{tag}: duplicate id {cell.Piece.Id}");
                }
                var cleared = r.Events.OfType<PieceCleared>().Select(e => e.PieceId).ToList();
                Assert.AreEqual(cleared.Count, cleared.Distinct().Count(), tag + ": a piece was cleared twice");
                foreach (var id in ids)
                {
                    Assert.IsFalse(cleared.Contains(id), $"{tag}: cleared piece {id} is still on the board");
                    Assert.IsTrue(prevIds.Contains(id) || id > maxId, $"{tag}: id {id} was reused");
                }
                prevIds = ids;
                maxId = System.Math.Max(maxId, MaxId(b));
            }
            Assert.AreNotEqual(GameState.Playing, g.State, $"{level.Name} seed {seed}: the random policy never ended the game");
            return accepted;
        }

        private static int MaxId(Board b) =>
            b.AllPositions().Where(p => b[p].Piece != null).Select(p => b[p].Piece.Id).DefaultIfEmpty(0).Max();
    }
}
