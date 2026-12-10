using System;
using System.Collections.Generic;

namespace Match3.Core
{
    public sealed class Board
    {
        private readonly Cell[,] cells;
        private int nextPieceId;

        public int Width { get; }
        public int Height { get; }

        public Board(int width, int height)
        {
            if (width < 1 || height < 1) throw new ArgumentOutOfRangeException(nameof(width));
            Width = width;
            Height = height;
            cells = new Cell[width, height];
            for (var x = 0; x < width; x++)
            for (var y = 0; y < height; y++)
                cells[x, y] = new Cell();
        }

        public Cell this[GridPos p] => cells[p.X, p.Y];

        public bool InBounds(GridPos p) => p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height;

        public int NextPieceId() => ++nextPieceId;

        /// <summary>All positions, row by row from the bottom row, left to right.</summary>
        public IEnumerable<GridPos> AllPositions()
        {
            for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
                yield return new GridPos(x, y);
        }

        public Board Clone()
        {
            var copy = new Board(Width, Height) { nextPieceId = nextPieceId };
            for (var x = 0; x < Width; x++)
            for (var y = 0; y < Height; y++)
                copy.cells[x, y] = cells[x, y].Clone();
            return copy;
        }
    }
}
