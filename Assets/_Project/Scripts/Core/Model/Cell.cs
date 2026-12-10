namespace Match3.Core
{
    public enum CellKind { Normal, Gap }

    public sealed class Cell
    {
        public CellKind Kind;
        public Piece Piece;
        /// <summary>Cardboard layers, 0..3. A cell with cardboard holds no piece.</summary>
        public int Cardboard;
        public bool Dark;
        /// <summary>A curtain covers the cell's piece, which stays put and out of play until it opens. Never on a gap or a cardboard cell.</summary>
        public bool Curtain;
        /// <summary>
        /// Film tape layers around the cell's piece, 0..2. A taped piece stays put (no swap, no fall, no shuffle) but
        /// matches where it lies. Only on a coloured piece, or on an empty cell of a layout the generator has yet to fill.
        /// </summary>
        public int Tape;
        /// <summary>A colour gel of this colour (one layer), or null. A cell with a gel holds no piece.</summary>
        public PieceColor? Gel;
        /// <summary>A sandbag (one layer). A cell with a sandbag holds no piece.</summary>
        public bool Sandbag;

        /// <summary>A cell whose piece (if any) is in play: it takes part in matches.</summary>
        public bool IsPlayable => Kind == CellKind.Normal && Cardboard == 0 && Gel == null && !Sandbag && !Curtain;

        /// <summary>A playable cell without tape: its piece can also move (swap, fall, shuffle), and when empty a piece can enter it.</summary>
        public bool IsFree => IsPlayable && Tape == 0;

        public Cell Clone() => new Cell { Kind = Kind, Piece = Piece, Cardboard = Cardboard, Dark = Dark, Curtain = Curtain, Tape = Tape, Gel = Gel, Sandbag = Sandbag };
    }
}
