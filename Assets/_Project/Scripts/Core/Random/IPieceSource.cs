namespace Match3.Core
{
    public interface IPieceSource
    {
        Piece Next(Board board, int column);
    }
}
