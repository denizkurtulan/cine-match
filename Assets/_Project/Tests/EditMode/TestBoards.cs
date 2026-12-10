using System.Collections.Generic;
using System.Linq;
using System.Text;
using Match3.Core;

namespace Match3.Tests
{
    internal static class TestBoards
    {
        public static GridPos P(int x, int y) => new GridPos(x, y);

        /// <summary>A w×h layout where cell (x,y) is "RYBGP"[(x + 2y) % 5]: no two neighbours share a colour, and red is the most common on 6×6.</summary>
        public static string Filled(int w, int h)
        {
            var sb = new StringBuilder();
            for (var y = h - 1; y >= 0; y--)
            {
                for (var x = 0; x < w; x++)
                {
                    if (x > 0) sb.Append(' ');
                    sb.Append("RYBGP"[(x + 2 * y) % 5]);
                }
                if (y > 0) sb.Append('\n');
            }
            return sb.ToString();
        }

        public static void Put(Board b, GridPos p, SpecialKind kind, LineAxis axis = LineAxis.Horizontal) =>
            b[p].Piece = Piece.MakeSpecial(b.NextPieceId(), kind, axis);

        public static HitContext Ctx(Board b, uint seed = 1, params Goal[] goals) =>
            new HitContext(b, new SeededRandom(seed), goals, new List<BoardEvent>());

        public static bool Empty(Board b, GridPos p) => b[p].Piece == null;

        public static int CountOf<T>(this HitContext ctx) where T : BoardEvent => ctx.Events.OfType<T>().Count();

        /// <summary>The events of the step that holds the first <typeparamref name="T"/>: from the StepEnd before it to the one after.</summary>
        public static List<BoardEvent> StepWith<T>(MoveResult r) where T : BoardEvent
        {
            var events = r.Events.ToList();
            var at = events.FindIndex(e => e is T);
            if (at < 0) return new List<BoardEvent>();
            var start = events.FindLastIndex(at, e => e is StepEnd) + 1;
            var end = events.FindIndex(at, e => e is StepEnd);
            return events.GetRange(start, (end < 0 ? events.Count : end) - start);
        }

        /// <summary>
        /// Plays a level with the first move the finder offers until it ends, checking after every move that the board
        /// is at rest, full and consistent. Returns the final state.
        /// </summary>
        public static GameState PlayOut(LevelData level, string tag)
        {
            var g = Match3Game.FromLevel(level);
            var played = 0;
            while (g.State == GameState.Playing)
            {
                var m = MoveFinder.FindAny(g.Board);
                NUnit.Framework.Assert.IsTrue(m.HasValue, $"{tag}: stuck after {played} moves\n{BoardText.Format(g.Board)}");
                var r = m.Value.a == m.Value.b ? g.Tap(m.Value.a) : g.TrySwap(m.Value.a, m.Value.b);
                NUnit.Framework.Assert.IsTrue(r.Accepted, $"{tag}: move {played} {m.Value.a}->{m.Value.b} rejected\n{BoardText.Format(g.Board)}");
                played++;
                NUnit.Framework.Assert.LessOrEqual(played, level.Moves, tag + ": played past the move limit");
                var b = g.Board;
                NUnit.Framework.Assert.AreEqual(0, MatchFinder.Find(b).Count, $"{tag}: matches at rest after move {played}");
                foreach (var p in b.AllPositions())
                    if (b[p].IsFree) NUnit.Framework.Assert.IsNotNull(b[p].Piece, $"{tag}: empty cell {p} after move {played}");
                var ids = b.AllPositions().Where(p => b[p].Piece != null).Select(p => b[p].Piece.Id).ToList();
                NUnit.Framework.Assert.AreEqual(ids.Count, ids.Distinct().Count(), $"{tag}: duplicate ids after move {played}");
                NUnit.Framework.Assert.AreEqual(g.State != GameState.Playing, r.Events.LastOrDefault() is GameEnded, tag);
            }
            return g.State;
        }
    }
}
