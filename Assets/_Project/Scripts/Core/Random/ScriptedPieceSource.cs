using System;
using System.Collections.Generic;

namespace Match3.Core
{
    /// <summary>Test feed: columns[x] is a token string ("R G B") consumed left to right for column x.</summary>
    public sealed class ScriptedPieceSource : IPieceSource
    {
        private readonly Queue<char>[] columns;

        public ScriptedPieceSource(params string[] columns)
        {
            this.columns = new Queue<char>[columns.Length];
            for (var i = 0; i < columns.Length; i++)
            {
                this.columns[i] = new Queue<char>();
                foreach (var token in (columns[i] ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
                    this.columns[i].Enqueue(token[0]);
            }
        }

        public Piece Next(Board board, int column)
        {
            if (column >= columns.Length || columns[column].Count == 0)
                throw new InvalidOperationException($"column {column} exhausted");
            var c = columns[column].Dequeue();
            var index = "RYBGP".IndexOf(c); // in PieceColor order
            if (index < 0) throw new FormatException($"scripted pieces must be colors, got '{c}'");
            return Piece.Colored(board.NextPieceId(), (PieceColor)index);
        }
    }
}
