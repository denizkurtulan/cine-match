using System;
using System.Collections.Generic;

namespace Match3.Core
{
    public static class BoardGenerator
    {
        private const int MaxAttempts = 100;

        /// <summary>
        /// Parses the level layout and fills its empty cells (covered and taped ones too) so that no group exists and a
        /// move does. Fixed pieces, covered or not, stay as the layout has them; tape stays on its cell.
        /// </summary>
        public static Board Create(LevelData level, SeededRandom rng)
        {
            for (var attempt = 0; attempt < MaxAttempts; attempt++)
            {
                var board = BoardText.Parse(level.Layout);
                // Curtains are lifted while the board is filled, so covered cells get a piece and covered pieces
                // count as neighbours: opening a curtain must not reveal a group that a generated piece completes.
                var curtains = new List<GridPos>();
                var empty = new List<GridPos>();
                foreach (var p in board.AllPositions())
                {
                    if (board[p].Curtain)
                    {
                        curtains.Add(p);
                        board[p].Curtain = false;
                    }
                    if (board[p].IsPlayable && board[p].Piece == null) empty.Add(p);
                }
                Fill(board, empty, level.ColorCount, rng);
                var hidesGroup = curtains.Count > 0 && AnyGroupHolds(MatchFinder.Find(board), empty);
                foreach (var p in curtains) board[p].Curtain = true;
                if (!hidesGroup && MatchFinder.Find(board).Count == 0 && MoveFinder.HasAnyMove(board)) return board;
            }
            throw new InvalidOperationException($"no playable board for {level.Name}");
        }

        /// <summary>
        /// Puts a new colored piece on each of <paramref name="cells"/>, in order. The color is uniform among the first
        /// <paramref name="colorCount"/> colors that would not complete a run of 3 or a 2×2 block with the pieces
        /// already on the board; if every color would, any of them.
        /// </summary>
        internal static void Fill(Board board, IReadOnlyList<GridPos> cells, int colorCount, SeededRandom rng)
        {
            var allowed = new List<PieceColor>(colorCount);
            foreach (var p in cells)
            {
                allowed.Clear();
                for (var c = 0; c < colorCount; c++)
                    if (!CompletesGroup(board, p, (PieceColor)c)) allowed.Add((PieceColor)c);
                var color = allowed.Count > 0 ? allowed[rng.Next(allowed.Count)] : (PieceColor)rng.Next(colorCount);
                board[p].Piece = Piece.Colored(board.NextPieceId(), color);
            }
        }

        private static bool AnyGroupHolds(IReadOnlyList<MatchGroup> groups, List<GridPos> cells)
        {
            var set = new HashSet<GridPos>(cells);
            foreach (var group in groups)
            foreach (var p in group.Cells)
                if (set.Contains(p)) return true;
            return false;
        }

        private static bool CompletesGroup(Board b, GridPos p, PieceColor color)
        {
            if (RunLength(b, p, GridPos.Left, color) + RunLength(b, p, GridPos.Right, color) >= 2) return true;
            if (RunLength(b, p, GridPos.Down, color) + RunLength(b, p, GridPos.Up, color) >= 2) return true;
            for (var dx = -1; dx <= 1; dx += 2)
            for (var dy = -1; dy <= 1; dy += 2)
                if (Same(b, new GridPos(p.X + dx, p.Y), color) && Same(b, new GridPos(p.X, p.Y + dy), color) &&
                    Same(b, new GridPos(p.X + dx, p.Y + dy), color))
                    return true;
            return false;
        }

        private static int RunLength(Board b, GridPos from, GridPos step, PieceColor color)
        {
            var length = 0;
            for (var p = from + step; Same(b, p, color); p += step) length++;
            return length;
        }

        private static bool Same(Board b, GridPos p, PieceColor color)
        {
            if (!b.InBounds(p)) return false;
            var cell = b[p];
            return cell.IsPlayable && cell.Piece != null && cell.Piece.IsColored && cell.Piece.Color == color;
        }
    }
}
