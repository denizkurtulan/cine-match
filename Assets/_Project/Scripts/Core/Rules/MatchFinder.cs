using System.Collections.Generic;
using System.Linq;

namespace Match3.Core
{
    public enum MatchShape { Three, FourLine, Square, LT, FiveLine }

    internal sealed class Run
    {
        public readonly LineAxis Axis;
        public readonly List<GridPos> Cells; // ordered left→right or bottom→top
        public Run(LineAxis axis, List<GridPos> cells) { Axis = axis; Cells = cells; }
    }

    public sealed class MatchGroup
    {
        private readonly List<Run> runs;
        private readonly List<GridPos> squareCorners; // bottom-left corner of each 2×2 block

        public PieceColor Color { get; }
        public IReadOnlyList<GridPos> Cells { get; }
        public MatchShape Shape { get; }
        public LineAxis Axis { get; }
        /// <summary>The axis a created Spotlight fires along: across the match, so a horizontal four lights a column.</summary>
        public LineAxis SpecialAxis => Axis == LineAxis.Horizontal ? LineAxis.Vertical : LineAxis.Horizontal;

        internal MatchGroup(PieceColor color, List<GridPos> cells, List<Run> runs, List<GridPos> squareCorners)
        {
            Color = color;
            Cells = cells;
            this.runs = runs;
            this.squareCorners = squareCorners;

            var longest = runs.OrderByDescending(r => r.Cells.Count).FirstOrDefault();
            var hasH = runs.Any(r => r.Axis == LineAxis.Horizontal);
            var hasV = runs.Any(r => r.Axis == LineAxis.Vertical);
            if (longest != null && longest.Cells.Count >= 5) Shape = MatchShape.FiveLine;
            else if (hasH && hasV) Shape = MatchShape.LT;
            else if (longest != null && longest.Cells.Count == 4) Shape = MatchShape.FourLine;
            else if (squareCorners.Count > 0) Shape = MatchShape.Square;
            else Shape = MatchShape.Three;
            Axis = longest?.Axis ?? LineAxis.Horizontal;
        }

        public SpecialKind ResultSpecial
        {
            get
            {
                switch (Shape)
                {
                    case MatchShape.FiveLine: return SpecialKind.Clapper;
                    case MatchShape.LT: return SpecialKind.Pyro;
                    case MatchShape.FourLine: return SpecialKind.Spotlight;
                    case MatchShape.Square: return SpecialKind.Drone;
                    default: return SpecialKind.None;
                }
            }
        }

        /// <summary>Where the created special goes: the preferred (swapped) cell if it is in the group, else a shape-specific cell.</summary>
        public GridPos SpecialOrigin(GridPos? preferred)
        {
            if (preferred.HasValue && Cells.Contains(preferred.Value)) return preferred.Value;
            switch (Shape)
            {
                case MatchShape.LT:
                    foreach (var h in runs.Where(r => r.Axis == LineAxis.Horizontal))
                    foreach (var v in runs.Where(r => r.Axis == LineAxis.Vertical))
                    {
                        var shared = h.Cells.Intersect(v.Cells).ToList();
                        if (shared.Count > 0) return shared[0];
                    }
                    break;
                case MatchShape.Square:
                    return squareCorners.OrderBy(c => c.Y).ThenBy(c => c.X).First();
            }
            var longest = runs.OrderByDescending(r => r.Cells.Count).First();
            return longest.Cells[longest.Cells.Count >= 5 ? 2 : 1];
        }
    }

    public static class MatchFinder
    {
        public static IReadOnlyList<MatchGroup> Find(Board board)
        {
            var runs = FindRuns(board);
            var squares = FindSquares(board);

            // Union cells that share a run or a 2×2 block.
            var parent = new Dictionary<GridPos, GridPos>();
            GridPos Root(GridPos p)
            {
                while (parent[p] != p) p = parent[p] = parent[parent[p]];
                return p;
            }
            void Union(GridPos a, GridPos b)
            {
                if (!parent.ContainsKey(a)) parent[a] = a;
                if (!parent.ContainsKey(b)) parent[b] = b;
                var ra = Root(a);
                var rb = Root(b);
                if (ra != rb) parent[rb] = ra;
            }
            foreach (var run in runs)
                for (var i = 0; i < run.Cells.Count; i++) Union(run.Cells[0], run.Cells[i]);
            foreach (var c in squares)
            {
                Union(c, c + GridPos.Right);
                Union(c, c + GridPos.Up);
                Union(c, c + GridPos.Up + GridPos.Right);
            }

            var groups = new List<MatchGroup>();
            var roots = parent.Keys.ToList().ToDictionary(p => p, Root);
            foreach (var component in roots.Keys.GroupBy(p => roots[p]))
            {
                var cells = component.OrderBy(p => p.Y).ThenBy(p => p.X).ToList();
                var root = component.Key;
                var groupRuns = runs.Where(r => roots[r.Cells[0]] == root).ToList();
                var groupSquares = squares.Where(s => roots[s] == root).ToList();
                groups.Add(new MatchGroup(board[cells[0]].Piece.Color, cells, groupRuns, groupSquares));
            }
            return groups.OrderBy(g => g.Cells[0].Y).ThenBy(g => g.Cells[0].X).ToList();
        }

        private static bool Matchable(Board b, GridPos p, out PieceColor color)
        {
            color = default;
            if (!b.InBounds(p)) return false;
            var cell = b[p];
            if (!cell.IsPlayable || cell.Piece == null || !cell.Piece.IsColored) return false;
            color = cell.Piece.Color;
            return true;
        }

        private static bool Same(Board b, GridPos p, PieceColor color) => Matchable(b, p, out var c) && c == color;

        private static List<Run> FindRuns(Board b)
        {
            var runs = new List<Run>();
            Scan(b, runs, LineAxis.Horizontal, GridPos.Right);
            Scan(b, runs, LineAxis.Vertical, GridPos.Up);
            return runs;
        }

        private static void Scan(Board b, List<Run> runs, LineAxis axis, GridPos step)
        {
            foreach (var start in b.AllPositions())
            {
                if (!Matchable(b, start, out var color)) continue;
                if (Same(b, start - step, color)) continue; // not the start of a run
                var cells = new List<GridPos> { start };
                var p = start + step;
                while (Same(b, p, color))
                {
                    cells.Add(p);
                    p += step;
                }
                if (cells.Count >= 3) runs.Add(new Run(axis, cells));
            }
        }

        private static List<GridPos> FindSquares(Board b)
        {
            var corners = new List<GridPos>();
            foreach (var p in b.AllPositions())
            {
                if (!Matchable(b, p, out var color)) continue;
                if (Same(b, p + GridPos.Right, color) && Same(b, p + GridPos.Up, color) &&
                    Same(b, p + GridPos.Up + GridPos.Right, color))
                    corners.Add(p);
            }
            return corners;
        }
    }
}
