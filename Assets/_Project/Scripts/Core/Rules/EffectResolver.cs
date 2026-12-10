using System;
using System.Collections.Generic;

namespace Match3.Core
{
    public sealed class HitContext
    {
        public readonly Board Board;
        public readonly SeededRandom Rng;
        public readonly IReadOnlyList<Goal> OpenGoals;
        public readonly List<BoardEvent> Events;
        public readonly ISet<int> Activated = new HashSet<int>();
        // Resolutions in progress (they nest), and the drones set off inside them that wait for the outermost one to
        // end: EffectResolver.Enter and Leave.
        internal int Depth;
        internal readonly List<DroneLaunch> Launches = new List<DroneLaunch>();

        public HitContext(Board board, SeededRandom rng, IReadOnlyList<Goal> openGoals, List<BoardEvent> events)
        {
            Board = board;
            Rng = rng;
            OpenGoals = openGoals ?? Array.Empty<Goal>();
            Events = events;
        }
    }

    /// <summary>A drone that went off and waits for its wave to take off: <see cref="EffectResolver.FlyDrone"/>.</summary>
    internal readonly struct DroneLaunch
    {
        public readonly int DroneId;
        public readonly GridPos From;
        public readonly ClearCause Cause;
        public readonly Func<GridPos, IEnumerable<GridPos>> Reach;
        public readonly Action<GridPos> Landed;

        public DroneLaunch(int droneId, GridPos from, ClearCause cause, Func<GridPos, IEnumerable<GridPos>> reach, Action<GridPos> landed)
        {
            DroneId = droneId; From = from; Cause = cause; Reach = reach; Landed = landed;
        }
    }

    /// <summary>
    /// Hits on cells and the effects of single special pieces. A special hit by another effect activates
    /// too (chain); <see cref="HitContext.Activated"/> holds the ids that already fired in this resolution.
    /// Drones set off in one resolution take off together once it is over: <see cref="Leave"/>.
    /// </summary>
    public static class EffectResolver
    {
        private static readonly GridPos[] Orthogonal = { GridPos.Up, GridPos.Down, GridPos.Left, GridPos.Right };

        /// <summary>
        /// Hits each distinct in-bounds cell once, in the given order. A hit takes a cardboard layer, or breaks a gel or a
        /// sandbag. A hit on a curtain only opens it: the piece
        /// under it stays and a special under it does not fire. A hit on a taped piece only cuts one layer of tape.
        /// A hit on a lost prop does nothing.
        /// </summary>
        public static void HitCells(HitContext ctx, IEnumerable<GridPos> cells, ClearCause cause)
        {
            Enter(ctx);
            var board = ctx.Board;
            var seen = new HashSet<GridPos>();
            foreach (var p in cells)
            {
                if (!board.InBounds(p) || !seen.Add(p)) continue;
                var cell = board[p];
                if (cell.Kind == CellKind.Gap) continue;
                if (cell.Cardboard > 0)
                {
                    cell.Cardboard -= 1;
                    ctx.Events.Add(new CardboardDamaged(p, cell.Cardboard));
                    continue;
                }
                if (cell.Gel != null)
                {
                    var color = cell.Gel.Value;
                    cell.Gel = null;
                    ctx.Events.Add(new GelBroken(p, color));
                    continue;
                }
                if (cell.Sandbag)
                {
                    cell.Sandbag = false;
                    ctx.Events.Add(new SandbagBroken(p));
                    continue;
                }
                if (cell.Curtain)
                {
                    cell.Curtain = false;
                    ctx.Events.Add(new CurtainOpened(p));
                    continue;
                }
                if (cell.Tape > 0)
                {
                    cell.Tape -= 1;
                    ctx.Events.Add(new TapeCut(p, cell.Tape));
                    continue;
                }
                var piece = cell.Piece;
                if (piece == null || piece.IsProp) continue;
                if (!piece.IsSpecial)
                {
                    cell.Piece = null;
                    ctx.Events.Add(new PieceCleared(piece.Id, p, cause, piece.Color));
                    Light(ctx, p);
                }
                else if (!ctx.Activated.Contains(piece.Id))
                {
                    Activate(ctx, p);
                }
            }
            Leave(ctx);
        }

        /// <summary>Removes the special at <paramref name="at"/> and runs its effect.</summary>
        public static void Activate(HitContext ctx, GridPos at, PieceColor? swappedColor = null)
        {
            var cell = ctx.Board[at];
            var piece = cell.Piece;
            if (piece == null || !piece.IsSpecial) throw new InvalidOperationException($"no special piece at {at}");
            Enter(ctx);
            ctx.Activated.Add(piece.Id);
            cell.Piece = null;
            Light(ctx, at);
            Fire(ctx, piece, at, swappedColor, ClearCause.Special);
            Leave(ctx);
        }

        /// <summary>
        /// Runs the effect of a special that is already off the board as if it stood at <paramref name="at"/>.
        /// </summary>
        internal static void Fire(HitContext ctx, Piece piece, GridPos at, PieceColor? swappedColor, ClearCause cause)
        {
            var board = ctx.Board;
            List<GridPos> area;
            switch (piece.Special)
            {
                case SpecialKind.Spotlight:
                    area = piece.Axis == LineAxis.Horizontal ? Row(board, at.Y) : Column(board, at.X);
                    break;
                case SpecialKind.Pyro:
                    area = Square(board, at, 2);
                    break;
                case SpecialKind.Drone:
                    area = Neighbors(board, at);
                    break;
                default:
                    area = CellsOfColor(board, swappedColor ?? MostCommonColor(board));
                    break;
            }
            area.Remove(at);
            ctx.Events.Add(new SpecialActivated(piece.Id, at, area));
            HitCells(ctx, area, cause);
            if (piece.Special == SpecialKind.Drone) FlyDrone(ctx, piece.Id, at, cause);
        }

        /// <summary>
        /// Sets a drone off from <paramref name="from"/>, inside a resolution. It does not fly yet: it takes off with
        /// every other drone set off in that resolution once the outermost one ends (<see cref="Leave"/>).
        /// <paramref name="reach"/>: see <see cref="DroneTargeting.Pick"/>. <paramref name="landed"/> runs right after
        /// its target was hit (a carried special fires there); a drone left without a target does not fly at all.
        /// </summary>
        internal static void FlyDrone(HitContext ctx, int droneId, GridPos from, ClearCause cause,
            Func<GridPos, IEnumerable<GridPos>> reach = null, Action<GridPos> landed = null) =>
            ctx.Launches.Add(new DroneLaunch(droneId, from, cause, reach, landed));

        /// <summary>
        /// Opens a resolution; every call is paired with <see cref="Leave"/>. Resolutions nest (a blast hits a special,
        /// which hits cells, ...).
        /// </summary>
        internal static void Enter(HitContext ctx) => ctx.Depth++;

        /// <summary>
        /// Closes a resolution. The outermost one first sends off the drones that were set off inside it, wave by wave.
        /// A wave: each drone picks its target among what the resolution left on the board, outside its own cell and
        /// never one a drone of the same wave took; they all fly in one step; then each target is hit as its drone lands.
        /// The drones those hits set off are the next wave: a drone set off by a landing takes off only after it.
        /// </summary>
        internal static void Leave(HitContext ctx)
        {
            // The waves run inside the resolution (depth 1): what a landing sets off waits here for the next wave.
            while (ctx.Depth == 1 && ctx.Launches.Count > 0)
            {
                var wave = new List<(DroneLaunch launch, GridPos target)>();
                var taken = new HashSet<GridPos>();
                foreach (var launch in ctx.Launches)
                {
                    var target = DroneTargeting.Pick(ctx.Board, ctx.OpenGoals, ctx.Rng, new HashSet<GridPos>(taken) { launch.From }, launch.Reach);
                    if (target == null) continue;
                    taken.Add(target.Value);
                    ctx.Events.Add(new DroneFlew(launch.DroneId, launch.From, target.Value));
                    wave.Add((launch, target.Value));
                }
                ctx.Launches.Clear();
                if (wave.Count > 0) ctx.Events.Add(new StepEnd()); // the flights play on their own: a target is hit once its drone has landed
                foreach (var (launch, target) in wave)
                {
                    HitCells(ctx, new[] { target }, launch.Cause);
                    launch.Landed?.Invoke(target);
                }
            }
            ctx.Depth--;
        }

        /// <summary>Most frequent color among colored pieces; ties go to the lowest enum value, an empty board to Red.</summary>
        public static PieceColor MostCommonColor(Board b)
        {
            var counts = new int[Enum.GetValues(typeof(PieceColor)).Length];
            foreach (var p in b.AllPositions())
            {
                var cell = b[p];
                if (cell.IsPlayable && cell.Piece != null && cell.Piece.IsColored) counts[(int)cell.Piece.Color]++;
            }
            var best = 0;
            for (var i = 1; i < counts.Length; i++)
                if (counts[i] > counts[best]) best = i;
            return (PieceColor)best;
        }

        /// <summary>Every cardboard cell orthogonally adjacent to the matched group loses one layer, once.</summary>
        public static void DamageAdjacentCardboard(HitContext ctx, IReadOnlyList<GridPos> matchedCells)
        {
            var board = ctx.Board;
            var seen = new HashSet<GridPos>();
            foreach (var m in matchedCells)
            foreach (var d in Orthogonal)
            {
                var p = m + d;
                if (!board.InBounds(p) || board[p].Cardboard == 0 || !seen.Add(p)) continue;
                board[p].Cardboard -= 1;
                ctx.Events.Add(new CardboardDamaged(p, board[p].Cardboard));
            }
        }

        /// <summary>Every gel of the group's colour orthogonally adjacent to the matched group breaks. Other gels stay.</summary>
        public static void BreakAdjacentGels(HitContext ctx, IReadOnlyList<GridPos> matchedCells, PieceColor color)
        {
            var board = ctx.Board;
            foreach (var m in matchedCells)
            foreach (var d in Orthogonal)
            {
                var p = m + d;
                if (!board.InBounds(p) || board[p].Gel != color) continue;
                board[p].Gel = null;
                ctx.Events.Add(new GelBroken(p, color));
            }
        }

        /// <summary>Every curtain orthogonally adjacent to the matched group opens.</summary>
        public static void OpenAdjacentCurtains(HitContext ctx, IReadOnlyList<GridPos> matchedCells)
        {
            var board = ctx.Board;
            foreach (var m in matchedCells)
            foreach (var d in Orthogonal)
            {
                var p = m + d;
                if (!board.InBounds(p) || !board[p].Curtain) continue;
                board[p].Curtain = false;
                ctx.Events.Add(new CurtainOpened(p));
            }
        }

        internal static void Light(HitContext ctx, GridPos at)
        {
            var cell = ctx.Board[at];
            if (!cell.Dark) return;
            cell.Dark = false;
            ctx.Events.Add(new DarkLit(at));
        }

        internal static List<GridPos> Row(Board board, int y)
        {
            var cells = new List<GridPos>();
            for (var x = 0; x < board.Width; x++) cells.Add(new GridPos(x, y));
            return cells;
        }

        internal static List<GridPos> Column(Board board, int x)
        {
            var cells = new List<GridPos>();
            for (var y = 0; y < board.Height; y++) cells.Add(new GridPos(x, y));
            return cells;
        }

        /// <summary>The (2·radius+1)² square around <paramref name="center"/>, clipped to the board.</summary>
        internal static List<GridPos> Square(Board board, GridPos center, int radius)
        {
            var cells = new List<GridPos>();
            for (var y = center.Y - radius; y <= center.Y + radius; y++)
            for (var x = center.X - radius; x <= center.X + radius; x++)
            {
                var p = new GridPos(x, y);
                if (board.InBounds(p)) cells.Add(p);
            }
            return cells;
        }

        internal static List<GridPos> Neighbors(Board board, GridPos at)
        {
            var cells = new List<GridPos>();
            foreach (var d in Orthogonal)
                if (board.InBounds(at + d)) cells.Add(at + d);
            return cells;
        }

        /// <summary>Cells holding a colored (non-special) piece of <paramref name="color"/>, in AllPositions order.</summary>
        internal static List<GridPos> CellsOfColor(Board board, PieceColor color)
        {
            var cells = new List<GridPos>();
            foreach (var p in board.AllPositions())
            {
                var cell = board[p];
                if (cell.IsPlayable && cell.Piece != null && cell.Piece.IsColored && cell.Piece.Color == color) cells.Add(p);
            }
            return cells;
        }
    }
}
