using System;
using System.Collections.Generic;

namespace Match3.Core
{
    public static class Shuffler
    {
        private const int MaxPermutations = 200;
        private const int MaxRecolors = 50;
        private static readonly int ColorKinds = Enum.GetValues(typeof(PieceColor)).Length;

        /// <summary>
        /// Rearranges the colored pieces so that no group exists and a move does; specials, props, cardboard, gaps,
        /// covered (curtained) and taped pieces and dark flags stay. Tries permutations first (pieces keep their ids), then full recolors (new pieces).
        /// Returns false and leaves the board and <paramref name="events"/> untouched if every attempt fails.
        /// </summary>
        public static bool Shuffle(Board b, SeededRandom rng, List<BoardEvent> events)
        {
            var cells = new List<GridPos>();
            foreach (var p in b.AllPositions())
            {
                var cell = b[p];
                if (cell.IsFree && cell.Piece != null && cell.Piece.IsColored) cells.Add(p);
            }
            var pieces = new Piece[cells.Count];
            for (var i = 0; i < pieces.Length; i++) pieces[i] = b[cells[i]].Piece;

            // Attempts run on a copy, so b only changes once an arrangement is accepted.
            var work = b.Clone();

            // Build the arrangement cell by cell (bottom row first, left to right) from the same pieces: each cell
            // takes a colour that does not complete a 3-run or a 2×2 block with the cells already placed, chosen at
            // random weighted by how many pieces of that colour are left. This almost always works on the first try.
            var byColor = new List<Piece>[ColorKinds];
            for (var c = 0; c < ColorKinds; c++) byColor[c] = new List<Piece>();
            foreach (var piece in pieces) byColor[(int)piece.Color].Add(piece);
            for (var attempt = 0; attempt < MaxPermutations; attempt++)
            {
                if (!TryArrange(work, cells, byColor, rng)) continue;
                if (!IsPlayable(work)) continue;

                var moves = new List<(int pieceId, GridPos to)>();
                foreach (var cell in cells)
                {
                    var piece = work[cell].Piece;
                    if (b[cell].Piece != piece) moves.Add((piece.Id, cell));
                }
                foreach (var cell in cells) b[cell].Piece = work[cell].Piece;
                events.Add(new Shuffled(moves));
                events.Add(new StepEnd());
                return true;
            }

            var colorCount = 1;
            foreach (var piece in pieces) colorCount = Math.Max(colorCount, (int)piece.Color + 1);
            for (var attempt = 0; attempt < MaxRecolors; attempt++)
            {
                foreach (var p in cells) work[p].Piece = null;
                BoardGenerator.Fill(work, cells, colorCount, rng);
                if (!IsPlayable(work)) continue;

                foreach (var p in cells)
                {
                    var old = b[p].Piece;
                    var piece = Piece.Colored(b.NextPieceId(), work[p].Piece.Color);
                    b[p].Piece = piece;
                    events.Add(new PieceConverted(old.Id, p, piece));
                }
                events.Add(new StepEnd());
                return true;
            }
            return false;
        }

        private static bool TryArrange(Board work, List<GridPos> cells, List<Piece>[] byColor, SeededRandom rng)
        {
            var left = new int[ColorKinds];
            for (var c = 0; c < ColorKinds; c++)
            {
                left[c] = byColor[c].Count;
                // Shuffle each bucket so which piece of a colour lands where also varies.
                for (var i = byColor[c].Count - 1; i > 0; i--)
                {
                    var j = rng.Next(i + 1);
                    var t = byColor[c][i];
                    byColor[c][i] = byColor[c][j];
                    byColor[c][j] = t;
                }
            }
            foreach (var p in cells) work[p].Piece = null;
            for (var i = 0; i < cells.Count; i++)
            {
                var p = cells[i];
                var total = 0;
                for (var c = 0; c < ColorKinds; c++)
                    if (left[c] > 0 && !Completes(work, p, (PieceColor)c)) total += left[c];
                if (total == 0) return false;
                var r = rng.Next(total);
                var chosen = 0;
                for (var c = 0; c < ColorKinds; c++)
                {
                    if (left[c] == 0 || Completes(work, p, (PieceColor)c)) continue;
                    if (r < left[c]) { chosen = c; break; }
                    r -= left[c];
                }
                left[chosen]--;
                work[p].Piece = byColor[chosen][byColor[chosen].Count - 1 - left[chosen]];
            }
            return true;
        }

        /// <summary>Would colour c at p complete a 3-run or a 2×2 block with pieces already on the board?</summary>
        private static bool Completes(Board b, GridPos p, PieceColor c)
        {
            bool Same(int dx, int dy)
            {
                var q = new GridPos(p.X + dx, p.Y + dy);
                if (!b.InBounds(q)) return false;
                var cell = b[q];
                return cell.IsPlayable && cell.Piece != null && cell.Piece.IsColored && cell.Piece.Color == c;
            }
            if (Same(-1, 0) && Same(-2, 0)) return true;
            if (Same(1, 0) && Same(2, 0)) return true;
            if (Same(-1, 0) && Same(1, 0)) return true;
            if (Same(0, -1) && Same(0, -2)) return true;
            if (Same(0, 1) && Same(0, 2)) return true;
            if (Same(0, -1) && Same(0, 1)) return true;
            foreach (var (dx, dy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                if (Same(dx, 0) && Same(0, dy) && Same(dx, dy)) return true;
            return false;
        }

        private static bool IsPlayable(Board board) => MatchFinder.Find(board).Count == 0 && MoveFinder.HasAnyMove(board);
    }
}
