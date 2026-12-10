namespace Match3.Core
{
    public static class MoveFinder
    {
        private static readonly GridPos[] Steps = { GridPos.Right, GridPos.Up };

        /// <summary>
        /// True if any special exists (a tap is a move) or an adjacent swap of two free pieces makes a group. Taped
        /// pieces are never swapped but count for the group where they lie. A lost prop can be one of the two
        /// swapped pieces: it never matches, so the other piece has to make the group.
        /// </summary>
        public static bool HasAnyMove(Board b) => FirstSpecial(b).HasValue || FirstSwap(b).HasValue;

        /// <summary>A swap that makes a group; if none but a special exists, (p, p) meaning "tap p"; else null.</summary>
        public static (GridPos a, GridPos b)? FindAny(Board b)
        {
            var swap = FirstSwap(b);
            if (swap.HasValue) return swap;
            var special = FirstSpecial(b);
            if (special.HasValue) return (special.Value, special.Value);
            return null;
        }

        /// <summary>
        /// The move the hand shows: two specials side by side (a combo) first, then the swap that makes the biggest
        /// special (five in a line, then L/T, four in a line, a square, then a plain three; the first found wins a tie),
        /// then a special to tap.
        /// </summary>
        public static (GridPos a, GridPos b)? FindHint(Board board)
        {
            foreach (var p in board.AllPositions())
            {
                if (!IsFreeSpecial(board, p)) continue;
                foreach (var step in Steps)
                    if (IsFreeSpecial(board, p + step)) return (p, p + step);
            }
            (GridPos a, GridPos b)? best = null;
            var bestRank = -1;
            foreach (var p in board.AllPositions())
            {
                if (!CanSwap(board, p)) continue;
                foreach (var step in Steps)
                {
                    var q = p + step;
                    if (!CanSwap(board, q)) continue;
                    Swap(board, p, q);
                    var rank = -1;
                    foreach (var g in MatchFinder.Find(board)) rank = System.Math.Max(rank, Rank(g.Shape));
                    Swap(board, p, q);
                    if (rank > bestRank)
                    {
                        bestRank = rank;
                        best = (p, q);
                    }
                }
            }
            if (best.HasValue) return best;
            var special = FirstSpecial(board);
            return special.HasValue ? (special.Value, special.Value) : ((GridPos, GridPos)?)null;
        }

        private static bool IsFreeSpecial(Board board, GridPos p) =>
            board.InBounds(p) && board[p].IsFree && board[p].Piece != null && board[p].Piece.IsSpecial;

        private static int Rank(MatchShape shape)
        {
            switch (shape)
            {
                case MatchShape.FiveLine: return 4;
                case MatchShape.LT: return 3;
                case MatchShape.FourLine: return 2;
                case MatchShape.Square: return 1;
                default: return 0;
            }
        }

        /// <summary>Scans <see cref="Board.AllPositions"/>, trying Right then Up from each cell. The board is swapped and restored.</summary>
        private static (GridPos a, GridPos b)? FirstSwap(Board board)
        {
            foreach (var p in board.AllPositions())
            {
                if (!CanSwap(board, p)) continue;
                foreach (var step in Steps)
                {
                    var q = p + step;
                    if (!CanSwap(board, q)) continue;
                    Swap(board, p, q);
                    var makesGroup = MatchFinder.Find(board).Count > 0;
                    Swap(board, p, q);
                    if (makesGroup) return (p, q);
                }
            }
            return null;
        }

        private static GridPos? FirstSpecial(Board board)
        {
            foreach (var p in board.AllPositions())
            {
                var cell = board[p];
                if (cell.IsPlayable && cell.Piece != null && cell.Piece.IsSpecial) return p;
            }
            return null;
        }

        private static bool CanSwap(Board board, GridPos p)
        {
            if (!board.InBounds(p)) return false;
            var cell = board[p];
            return cell.IsFree && cell.Piece != null && !cell.Piece.IsSpecial;
        }

        private static void Swap(Board board, GridPos a, GridPos b)
        {
            var piece = board[a].Piece;
            board[a].Piece = board[b].Piece;
            board[b].Piece = piece;
        }
    }
}
