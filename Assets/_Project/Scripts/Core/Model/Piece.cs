namespace Match3.Core
{
    /// <summary>In palette order: a level with N colours uses the first N, so 4-colour levels have no star. The values are stored in level assets.</summary>
    public enum PieceColor { Red, Yellow, Blue, Green, Purple }

    public enum SpecialKind { None, Spotlight, Drone, Pyro, Clapper }

    public enum LineAxis { Horizontal, Vertical }

    /// <summary>
    /// A piece on the board. Specials are colorless: Color is ignored when IsSpecial. So is a lost prop (IsProp),
    /// which is neither coloured nor special: it never matches and no hit removes it.
    /// </summary>
    public sealed class Piece
    {
        public int Id { get; }
        public PieceColor Color { get; }
        public SpecialKind Special { get; }
        public LineAxis Axis { get; }

        public bool IsProp { get; }

        public bool IsSpecial => Special != SpecialKind.None;

        /// <summary>An ordinary piece: it has a colour and matches.</summary>
        public bool IsColored => !IsSpecial && !IsProp;

        public Piece(int id, PieceColor color, SpecialKind special = SpecialKind.None, LineAxis axis = LineAxis.Horizontal)
        {
            Id = id;
            Color = color;
            Special = special;
            Axis = axis;
        }

        private Piece(int id)
        {
            Id = id;
            IsProp = true;
        }

        public static Piece Colored(int id, PieceColor color) => new Piece(id, color);

        public static Piece MakeProp(int id) => new Piece(id);

        public static Piece MakeSpecial(int id, SpecialKind kind, LineAxis axis = LineAxis.Horizontal) =>
            new Piece(id, PieceColor.Red, kind, axis);

        public override string ToString() => IsProp ? $"Prop#{Id}" : IsSpecial ? $"{Special}#{Id}" : $"{Color}#{Id}";
    }
}
