using System;
using System.Linq;

namespace Match3.Core
{
    /// <summary>Edits a BoardText layout string cell by cell (used by the level editor window). Coordinates are Y-up.</summary>
    public static class LayoutEditing
    {
        public static string Resize(string layout, int width, int height)
        {
            var old = Tokens(layout);
            var grid = new string[width, height];
            for (var x = 0; x < width; x++)
            for (var y = 0; y < height; y++)
                grid[x, y] = old != null && x < old.GetLength(0) && y < old.GetLength(1) ? old[x, y] : "_";
            return Join(grid);
        }

        public static string Paint(string layout, GridPos p, string token)
        {
            var grid = Tokens(layout) ?? throw new FormatException("layout is not valid");
            var old = grid[p.X, p.Y];
            grid[p.X, p.Y] = token + Marks(token, old.Contains("!"), old.Contains("#"), TapeOf(old));
            return Join(grid);
        }

        /// <summary>
        /// Hangs a curtain on a cell that holds a piece, or takes it off; gaps, cardboard, gels and sandbags are left as they are.
        /// A curtain takes the place of film tape: a cell cannot have both.
        /// </summary>
        public static string ToggleCurtain(string layout, GridPos p)
        {
            var grid = Tokens(layout) ?? throw new FormatException("layout is not valid");
            var t = grid[p.X, p.Y];
            var curtain = !t.Contains("#");
            grid[p.X, p.Y] = t.Substring(0, 1) + Marks(t.Substring(0, 1), t.Contains("!"), curtain, curtain ? 0 : TapeOf(t));
            return Join(grid);
        }

        public static string ToggleDark(string layout, GridPos p)
        {
            var grid = Tokens(layout) ?? throw new FormatException("layout is not valid");
            var t = grid[p.X, p.Y];
            grid[p.X, p.Y] = t.Substring(0, 1) + Marks(t.Substring(0, 1), !t.Contains("!"), t.Contains("#"), TapeOf(t));
            return Join(grid);
        }

        /// <summary>
        /// Film tape on a coloured piece or a random-piece cell: none, one layer, two layers, none again. Other cells
        /// are left as they are. Tape takes the place of a curtain: a cell cannot have both.
        /// </summary>
        public static string ToggleTape(string layout, GridPos p)
        {
            var grid = Tokens(layout) ?? throw new FormatException("layout is not valid");
            var t = grid[p.X, p.Y];
            if (!AllowsTape(t.Substring(0, 1))) return Join(grid);
            var tape = (TapeOf(t) + 1) % 3;
            grid[p.X, p.Y] = t.Substring(0, 1) + Marks(t.Substring(0, 1), t.Contains("!"), tape == 0 && t.Contains("#"), tape);
            return Join(grid);
        }

        /// <summary>The marks that <paramref name="head"/> can carry, in the order Format writes them.</summary>
        private static string Marks(string head, bool dark, bool curtain, int tape)
        {
            if (!AllowsDark(head)) return "";
            return (dark ? "!" : "") + (curtain ? "#" : "") + (!AllowsTape(head) || tape == 0 ? "" : tape == 1 ? "~" : "=");
        }

        private static int TapeOf(string token) => token.Contains("~") ? 1 : token.Contains("=") ? 2 : 0;

        private static bool AllowsDark(string token) => token.Length > 0 && ".123Srybgp".IndexOf(token[0]) < 0; // no marks on gaps or blocks

        private static bool AllowsTape(string token) => token.Length == 1 && "_RYBGP".IndexOf(token[0]) >= 0;

        /// <summary>[x, y] with y = 0 the bottom row, or null if the layout is not valid BoardText.</summary>
        private static string[,] Tokens(string layout)
        {
            try
            {
                BoardText.Parse(layout);
            }
            catch (FormatException)
            {
                return null;
            }
            var rows = layout.Replace("\r", "").Split('\n').Select(r => r.Trim()).Where(r => r.Length > 0)
                .Select(r => r.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).ToList();
            var h = rows.Count;
            var w = rows[0].Length;
            var grid = new string[w, h];
            for (var row = 0; row < h; row++)
            for (var x = 0; x < w; x++)
                grid[x, h - 1 - row] = rows[row][x];
            return grid;
        }

        private static string Join(string[,] grid)
        {
            var w = grid.GetLength(0);
            var h = grid.GetLength(1);
            return string.Join("\n", Enumerable.Range(0, h).Reverse()
                .Select(y => string.Join(" ", Enumerable.Range(0, w).Select(x => grid[x, y]))));
        }
    }
}
