using System.Collections.Generic;

namespace Match3.Core
{
    /// <summary>
    /// Gravity and refill. Gaps, cardboard, covered (curtained) and taped pieces never move and nothing passes through them.
    /// The fall runs in ticks, one cell per piece per tick: a piece falls straight down when it can; a piece that cannot
    /// slides one cell diagonally (down-left first, then down-right) into an empty cell that nothing can reach from
    /// above (one under an obstacle or a gap). So the slide flows with the straight fall instead of waiting for it.
    /// New pieces spawn at the column's topmost non-gap cell, one per tick, and fall and slide by the same rules.
    /// </summary>
    public static class Gravity
    {
        /// <summary>
        /// Settles the board and appends one PieceMoved per moved piece (by piece id), then one PieceSpawned
        /// per new piece (in spawn order), each with its whole path for this call.
        /// </summary>
        public static void Settle(Board board, IPieceSource source, List<BoardEvent> events)
        {
            var movedPaths = new SortedDictionary<int, List<GridPos>>();
            var spawnedPaths = new Dictionary<int, List<GridPos>>();
            var spawns = new List<PieceSpawned>();
            var spawnCount = new int[board.Width];

            while (true)
            {
                var changed = Tick();
                changed |= Spawn();
                if (!changed) break;
            }

            foreach (var entry in movedPaths) events.Add(new PieceMoved(entry.Key, entry.Value));
            events.AddRange(spawns);

            // Bottom row first, so every piece takes at most one step (it only moves to a row already scanned), a column
            // falls together, and a piece slides only once the cell under it has stayed taken.
            bool Tick()
            {
                var changed = false;
                for (var y = 1; y < board.Height; y++)
                for (var x = 0; x < board.Width; x++)
                {
                    var p = new GridPos(x, y);
                    if (!HasPiece(p)) continue;
                    var below = new GridPos(x, y - 1);
                    if (IsEmpty(board[below]))
                    {
                        Step(p, below);
                        changed = true;
                        continue;
                    }
                    foreach (var side in Sides)
                    {
                        var to = new GridPos(x + side, y - 1);
                        if (!board.InBounds(to) || !IsEmpty(board[to]) || !Sealed(to)) continue;
                        Step(p, to);
                        changed = true;
                        break;
                    }
                }
                return changed;
            }

            bool Spawn()
            {
                var changed = false;
                for (var x = 0; x < board.Width; x++)
                {
                    var y = board.Height - 1;
                    while (y >= 0 && board[new GridPos(x, y)].Kind == CellKind.Gap) y--;
                    if (y < 0 || !IsEmpty(board[new GridPos(x, y)])) continue;
                    var piece = source.Next(board, x);
                    board[new GridPos(x, y)].Piece = piece;
                    // The k-th new piece of a column starts k cells higher, so a column of new pieces falls stacked.
                    var k = spawnCount[x]++;
                    var path = new List<GridPos>();
                    for (var vy = y + 1 + k; vy > y; vy--) path.Add(new GridPos(x, vy));
                    path.Add(new GridPos(x, y));
                    spawnedPaths[piece.Id] = path;
                    spawns.Add(new PieceSpawned(piece, x, path));
                    changed = true;
                }
                return changed;
            }

            // An empty cell nothing can fall into: above it, past empty cells, is a cell that holds no free piece. Only
            // gaps up to the top mean the column's spawner is in the empty run and will fill it.
            bool Sealed(GridPos p)
            {
                var y = FirstObstacleAbove(p.X, p.Y);
                if (y < board.Height && board[new GridPos(p.X, y)].IsFree) return false; // a piece that will fall here
                while (y < board.Height && board[new GridPos(p.X, y)].Kind == CellKind.Gap) y++;
                return y < board.Height;
            }

            // Y of the first cell above (x, y) that is not an empty free cell; board.Height if there is none.
            int FirstObstacleAbove(int x, int y)
            {
                var yy = y + 1;
                while (yy < board.Height && IsEmpty(board[new GridPos(x, yy)])) yy++;
                return yy;
            }

            bool HasPiece(GridPos p) => board.InBounds(p) && board[p].IsFree && board[p].Piece != null;

            void Step(GridPos from, GridPos to)
            {
                var piece = board[from].Piece;
                board[from].Piece = null;
                board[to].Piece = piece;
                if (!spawnedPaths.TryGetValue(piece.Id, out var path) && !movedPaths.TryGetValue(piece.Id, out path))
                    movedPaths[piece.Id] = path = new List<GridPos> { from };
                path.Add(to);
            }
        }

        private static readonly int[] Sides = { -1, 1 };

        private static bool IsEmpty(Cell cell) => cell.IsFree && cell.Piece == null;
    }
}
