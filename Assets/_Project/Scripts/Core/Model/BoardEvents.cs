using System.Collections.Generic;

namespace Match3.Core
{
    public enum ClearCause { Match, Special, Combo, External, Bonus, Booster }

    /// <summary>In-level boosters. The values may be stored (inventories), so new ones go at the end.</summary>
    public enum BoosterKind { ClapperSnap, BoomMic, CameraDolly, Reshoot }

    /// <summary>Something that happened on the board. The view plays these in order; StepEnd separates steps.</summary>
    public abstract class BoardEvent { }

    public sealed class Swapped : BoardEvent
    {
        public readonly GridPos A, B;
        public Swapped(GridPos a, GridPos b) { A = a; B = b; }
        public override string ToString() => $"Swapped {A} {B}";
    }

    public sealed class SwapRejected : BoardEvent
    {
        public readonly GridPos A, B;
        public SwapRejected(GridPos a, GridPos b) { A = a; B = b; }
        public override string ToString() => $"SwapRejected {A} {B}";
    }

    public sealed class PieceCleared : BoardEvent
    {
        public readonly int PieceId;
        public readonly GridPos At;
        public readonly ClearCause Cause;
        public readonly PieceColor Color;
        public PieceCleared(int pieceId, GridPos at, ClearCause cause, PieceColor color)
        {
            PieceId = pieceId; At = at; Cause = cause; Color = color;
        }
        public override string ToString() => $"PieceCleared #{PieceId} {Color} {At} {Cause}";
    }

    public sealed class SpecialCreated : BoardEvent
    {
        public readonly Piece Piece;
        public readonly GridPos At;
        public SpecialCreated(Piece piece, GridPos at) { Piece = piece; At = at; }
        public override string ToString() => $"SpecialCreated {Piece} {At}";
    }

    public sealed class SpecialActivated : BoardEvent
    {
        public readonly int PieceId;
        public readonly GridPos At;
        public readonly IReadOnlyList<GridPos> Area;
        public SpecialActivated(int pieceId, GridPos at, IReadOnlyList<GridPos> area) { PieceId = pieceId; At = at; Area = area; }
        public override string ToString() => $"SpecialActivated #{PieceId} {At} area={Area.Count}";
    }

    public sealed class ComboActivated : BoardEvent
    {
        public readonly GridPos At;
        public readonly SpecialKind A, B;
        public ComboActivated(GridPos at, SpecialKind a, SpecialKind b) { At = at; A = a; B = b; }
        public override string ToString() => $"ComboActivated {At} {A}+{B}";
    }

    public sealed class PieceConverted : BoardEvent
    {
        public readonly int PieceId;
        public readonly GridPos At;
        public readonly Piece Into;
        public PieceConverted(int pieceId, GridPos at, Piece into) { PieceId = pieceId; At = at; Into = into; }
        public override string ToString() => $"PieceConverted #{PieceId} {At} -> {Into}";
    }

    public sealed class DroneFlew : BoardEvent
    {
        public readonly int PieceId;
        public readonly GridPos From, To;
        public DroneFlew(int pieceId, GridPos from, GridPos to) { PieceId = pieceId; From = from; To = to; }
        public override string ToString() => $"DroneFlew #{PieceId} {From}->{To}";
    }

    public sealed class PieceMoved : BoardEvent
    {
        public readonly int PieceId;
        public readonly IReadOnlyList<GridPos> Path;
        public PieceMoved(int pieceId, IReadOnlyList<GridPos> path) { PieceId = pieceId; Path = path; }
        public override string ToString() => $"PieceMoved #{PieceId} {string.Join(">", Path)}";
    }

    public sealed class PieceSpawned : BoardEvent
    {
        public readonly Piece Piece;
        public readonly int Column;
        public readonly IReadOnlyList<GridPos> Path;
        public PieceSpawned(Piece piece, int column, IReadOnlyList<GridPos> path) { Piece = piece; Column = column; Path = path; }
        public override string ToString() => $"PieceSpawned {Piece} col={Column} {string.Join(">", Path)}";
    }

    public sealed class CardboardDamaged : BoardEvent
    {
        public readonly GridPos At;
        public readonly int Remaining;
        public CardboardDamaged(GridPos at, int remaining) { At = at; Remaining = remaining; }
        public override string ToString() => $"CardboardDamaged {At} {Remaining}";
    }

    /// <summary>The colour gel at <see cref="At"/> broke; the cell is empty now.</summary>
    public sealed class GelBroken : BoardEvent
    {
        public readonly GridPos At;
        public readonly PieceColor Color;
        public GelBroken(GridPos at, PieceColor color) { At = at; Color = color; }
        public override string ToString() => $"GelBroken {At} {Color}";
    }

    /// <summary>The sandbag at <see cref="At"/> broke; the cell is empty now.</summary>
    public sealed class SandbagBroken : BoardEvent
    {
        public readonly GridPos At;
        public SandbagBroken(GridPos at) { At = at; }
        public override string ToString() => $"SandbagBroken {At}";
    }

    public sealed class CurtainOpened : BoardEvent
    {
        public readonly GridPos At;
        public CurtainOpened(GridPos at) { At = at; }
        public override string ToString() => $"CurtainOpened {At}";
    }

    /// <summary>One layer of film tape came off the piece at <see cref="At"/>; at 0 the piece is free.</summary>
    public sealed class TapeCut : BoardEvent
    {
        public readonly GridPos At;
        public readonly int Remaining;
        public TapeCut(GridPos at, int remaining) { At = at; Remaining = remaining; }
        public override string ToString() => $"TapeCut {At} {Remaining}";
    }

    /// <summary>A lost prop reached the bottom of its column and left the board.</summary>
    public sealed class PropCollected : BoardEvent
    {
        public readonly GridPos At;
        public readonly int PieceId;
        public PropCollected(GridPos at, int pieceId) { At = at; PieceId = pieceId; }
        public override string ToString() => $"PropCollected #{PieceId} {At}";
    }

    public sealed class DarkLit : BoardEvent
    {
        public readonly GridPos At;
        public DarkLit(GridPos at) { At = at; }
        public override string ToString() => $"DarkLit {At}";
    }

    public sealed class GoalProgressed : BoardEvent
    {
        public readonly int GoalIndex, Remaining;
        public GoalProgressed(int goalIndex, int remaining) { GoalIndex = goalIndex; Remaining = remaining; }
        public override string ToString() => $"GoalProgressed {GoalIndex} {Remaining}";
    }

    public sealed class Shuffled : BoardEvent
    {
        public readonly IReadOnlyList<(int pieceId, GridPos to)> Moves;
        public Shuffled(IReadOnlyList<(int pieceId, GridPos to)> moves) { Moves = moves; }
        public override string ToString() => $"Shuffled {Moves.Count}";
    }

    /// <summary>No move is left on the board; a shuffle (or a free special) follows.</summary>
    public sealed class NoMovesLeft : BoardEvent
    {
        public override string ToString() => "NoMovesLeft";
    }

    /// <summary>The popcorn machine heats <see cref="Area"/>, the 3×3 around <see cref="Target"/> that is on the board.</summary>
    public sealed class MachineFired : BoardEvent
    {
        public readonly GridPos Target;
        public readonly IReadOnlyList<GridPos> Area;
        public MachineFired(GridPos target, IReadOnlyList<GridPos> area) { Target = target; Area = area; }
        public override string ToString() => $"MachineFired {Target} area={Area.Count}";
    }

    /// <summary>A booster was used on <see cref="At"/>; its hits land on <see cref="Area"/> (empty for Reshoot, which shuffles).</summary>
    public sealed class BoosterUsed : BoardEvent
    {
        public readonly BoosterKind Kind;
        public readonly GridPos At;
        public readonly IReadOnlyList<GridPos> Area;
        public BoosterUsed(BoosterKind kind, GridPos at, IReadOnlyList<GridPos> area) { Kind = kind; At = at; Area = area; }
        public override string ToString() => $"BoosterUsed {Kind} {At} area={Area.Count}";
    }

    public sealed class StepEnd : BoardEvent
    {
        public override string ToString() => "StepEnd";
    }

    public sealed class GameEnded : BoardEvent
    {
        public readonly bool Won;
        public GameEnded(bool won) { Won = won; }
        public override string ToString() => $"GameEnded won={Won}";
    }
}
