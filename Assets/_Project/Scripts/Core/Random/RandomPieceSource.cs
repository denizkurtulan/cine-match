namespace Match3.Core
{
    public sealed class RandomPieceSource : IPieceSource
    {
        private readonly SeededRandom rng;
        private readonly int colorCount;

        public RandomPieceSource(SeededRandom rng, int colorCount)
        {
            this.rng = rng;
            this.colorCount = colorCount;
        }

        public Piece Next(Board board, int column) => Piece.Colored(board.NextPieceId(), (PieceColor)rng.Next(colorCount));
    }
}
