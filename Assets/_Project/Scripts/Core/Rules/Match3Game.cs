using System;
using System.Collections.Generic;
using System.Linq;

namespace Match3.Core
{
    public enum GameState { Playing, Won, Lost }

    public sealed class MoveResult
    {
        public bool Accepted { get; }
        public IReadOnlyList<BoardEvent> Events { get; }
        public MoveResult(bool accepted, IReadOnlyList<BoardEvent> events) { Accepted = accepted; Events = events; }
    }

    /// <summary>
    /// One level in play: resolves a move into the ordered events the view replays. StepEnd separates steps;
    /// the swap is a step of its own and no step both clears and drops pieces.
    /// </summary>
    public sealed class Match3Game
    {
        private readonly GoalTracker tracker;
        private readonly IPieceSource source;
        private readonly SeededRandom rng;
        private const int MaxRerolls = 50;
        private static readonly SpecialKind[] BonusKinds = { SpecialKind.Spotlight, SpecialKind.Pyro, SpecialKind.Drone };
        private int lastSettleStart = -1, lastSettleEnd = -1;

        public Match3Game(Board board, IReadOnlyList<Goal> goals, int moves, IPieceSource source, SeededRandom rng, bool smartRefill = false, int machines = 0)
        {
            MachinesLeft = machines;
            SmartRefill = smartRefill;
            Board = board;
            tracker = new GoalTracker(goals, board);
            MovesLeft = moves;
            this.source = source;
            this.rng = rng;
        }

        public static Match3Game FromLevel(LevelData level)
        {
            var rng = new SeededRandom(level.Seed);
            var board = BoardGenerator.Create(level, rng);
            return new Match3Game(board, level.Goals, level.Moves, new RandomPieceSource(rng, level.ColorCount), rng, smartRefill: false,
                machines: level.Machines);
        }

        public Board Board { get; }
        public bool SmartRefill { get; }
        public int MovesLeft { get; private set; }
        public int MachinesLeft { get; private set; }
        public GameState State { get; private set; }
        public IReadOnlyList<GoalStatus> Goals => tracker.Status;

        /// <summary>The user dragged the piece at <paramref name="a"/> onto <paramref name="b"/>.</summary>
        public MoveResult TrySwap(GridPos a, GridPos b)
        {
            if (State != GameState.Playing || !HasPiece(a) || !HasPiece(b)) return Rejected();
            if (Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) != 1) return Rejected();
            // A prop only changes places with a coloured piece (which then has to match, like in any swap).
            if ((Board[a].Piece.IsProp && Board[b].Piece.IsSpecial) || (Board[a].Piece.IsSpecial && Board[b].Piece.IsProp))
                return new MoveResult(false, new BoardEvent[] { new SwapRejected(a, b) });

            SwapPieces(a, b);
            var moved = Board[b].Piece; // the dragged piece
            var other = Board[a].Piece;
            IReadOnlyList<MatchGroup> groups = null;
            if (!moved.IsSpecial && !other.IsSpecial)
            {
                groups = MatchFinder.Find(Board);
                if (groups.Count == 0)
                {
                    SwapPieces(a, b);
                    return new MoveResult(false, new BoardEvent[] { new SwapRejected(a, b) });
                }
            }

            MovesLeft -= 1;
            var ctx = NewContext();
            ctx.Events.Add(new Swapped(a, b));
            ctx.Events.Add(new StepEnd());

            if (groups != null)
            {
                ClearGroups(ctx, groups, b, a);
            }
            else if (moved.IsSpecial && other.IsSpecial)
            {
                ComboResolver.Resolve(ctx, b, a);
                ctx.Events.Add(new StepEnd());
            }
            else
            {
                var specialAt = moved.IsSpecial ? b : a;
                var coloredAt = moved.IsSpecial ? a : b;
                var special = Board[specialAt].Piece;
                if (special.Special == SpecialKind.Clapper)
                {
                    EffectResolver.Activate(ctx, specialAt, Board[coloredAt].Piece.Color);
                }
                else
                {
                    groups = MatchFinder.Find(Board);
                    if (groups.Count > 0) ClearGroups(ctx, groups, coloredAt, coloredAt);
                    EffectResolver.Activate(ctx, specialAt);
                }
                ctx.Events.Add(new StepEnd());
            }
            return Finish(ctx);
        }

        public MoveResult Tap(GridPos p)
        {
            if (State != GameState.Playing || !HasPiece(p) || !Board[p].Piece.IsSpecial) return Rejected();
            MovesLeft -= 1;
            var ctx = NewContext();
            EffectResolver.Activate(ctx, p);
            ctx.Events.Add(new StepEnd());
            return Finish(ctx);
        }

        /// <summary>Hits the given cells without spending a move.</summary>
        public MoveResult ClearCells(IReadOnlyList<GridPos> cells)
        {
            if (State != GameState.Playing) return Rejected();
            var ctx = NewContext();
            EffectResolver.HitCells(ctx, cells, ClearCause.External);
            ctx.Events.Add(new StepEnd());
            return Finish(ctx);
        }

        /// <summary>
        /// The popcorn machine: hits the 3×3 around <paramref name="target"/> (on-board, non-gap cells) without spending a
        /// move, then the board settles as after any move. Uses one charge; a refused use keeps it.
        /// </summary>
        public MoveResult UseMachine(GridPos target)
        {
            if (State != GameState.Playing || MachinesLeft <= 0 || !Board.InBounds(target) || Board[target].Kind == CellKind.Gap)
                return Rejected();
            MachinesLeft -= 1;
            var area = new List<GridPos>(9);
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var p = new GridPos(target.X + dx, target.Y + dy);
                if (Board.InBounds(p) && Board[p].Kind != CellKind.Gap) area.Add(p);
            }
            var ctx = NewContext();
            ctx.Events.Add(new MachineFired(target, area));
            EffectResolver.HitCells(ctx, area, ClearCause.External);
            ctx.Events.Add(new StepEnd());
            return Finish(ctx);
        }

        /// <summary>
        /// An in-level booster; never spends a move. ClapperSnap hits the cell <paramref name="at"/>, BoomMic its row,
        /// CameraDolly its column; Reshoot ignores <paramref name="at"/> and shuffles the board. Refused, with nothing
        /// changed, when the game is over, when a targeted booster points off the board or at a gap, or when no
        /// shuffle is possible.
        /// </summary>
        public MoveResult UseBooster(BoosterKind kind, GridPos at)
        {
            if (State != GameState.Playing) return Rejected();
            var ctx = NewContext();
            if (kind == BoosterKind.Reshoot)
            {
                ctx.Events.Add(new BoosterUsed(kind, at, Array.Empty<GridPos>()));
                var saved = rng.State; // a refused booster must not move the random stream
                if (!Shuffler.Shuffle(Board, rng, ctx.Events))
                {
                    rng.State = saved;
                    return Rejected();
                }
                return Finish(ctx);
            }
            if (!Board.InBounds(at) || Board[at].Kind == CellKind.Gap) return Rejected();
            var line = kind == BoosterKind.BoomMic ? EffectResolver.Row(Board, at.Y)
                : kind == BoosterKind.CameraDolly ? EffectResolver.Column(Board, at.X)
                : new List<GridPos> { at };
            var area = new List<GridPos>(line.Count);
            foreach (var p in line)
                if (Board[p].Kind != CellKind.Gap) area.Add(p);
            ctx.Events.Add(new BoosterUsed(kind, at, area));
            EffectResolver.HitCells(ctx, area, ClearCause.Booster);
            ctx.Events.Add(new StepEnd());
            return Finish(ctx);
        }

        /// <summary>
        /// The "more moves" offer: continues a game that was lost by running out of moves. False, with nothing changed,
        /// in any other state or for a count below 1. Emits no event. A lost game's board was not checked for moves,
        /// so follow up with <see cref="ShuffleIfStuck"/>.
        /// </summary>
        public bool AddMoves(int count)
        {
            if (State != GameState.Lost || MovesLeft != 0 || count < 1) return false;
            MovesLeft += count;
            State = GameState.Playing;
            return true;
        }

        /// <summary>
        /// If the game is on and the board has no move, announces it and shuffles, exactly as the end of a move does.
        /// Not accepted (no events) otherwise.
        /// </summary>
        public MoveResult ShuffleIfStuck()
        {
            if (State != GameState.Playing || MoveFinder.HasAnyMove(Board)) return Rejected();
            var events = new List<BoardEvent>();
            BreakDeadlock(events);
            return new MoveResult(true, events);
        }

        private static MoveResult Rejected() => new MoveResult(false, Array.Empty<BoardEvent>());

        private HitContext NewContext() => new HitContext(Board, rng, tracker.Open, new List<BoardEvent>());

        private bool HasPiece(GridPos p) => Board.InBounds(p) && Board[p].IsFree && Board[p].Piece != null;

        private void SwapPieces(GridPos a, GridPos b)
        {
            var piece = Board[a].Piece;
            Board[a].Piece = Board[b].Piece;
            Board[b].Piece = piece;
        }

        /// <summary>
        /// One clear step. A created special goes to <paramref name="preferred"/> if its group holds that cell,
        /// else to <paramref name="fallback"/> if the group holds that one, else to the group's own cell.
        /// A taped piece in a group loses one layer of tape and stays; a special never takes its cell.
        /// </summary>
        private void ClearGroups(HitContext ctx, IReadOnlyList<MatchGroup> groups, GridPos? preferred, GridPos? fallback)
        {
            foreach (var group in groups)
            {
                foreach (var p in group.Cells)
                {
                    if (Board[p].Tape > 0)
                    {
                        Board[p].Tape -= 1;
                        ctx.Events.Add(new TapeCut(p, Board[p].Tape));
                        continue;
                    }
                    var piece = Board[p].Piece;
                    Board[p].Piece = null;
                    ctx.Events.Add(new PieceCleared(piece.Id, p, ClearCause.Match, piece.Color));
                    EffectResolver.Light(ctx, p);
                }
                EffectResolver.DamageAdjacentCardboard(ctx, group.Cells);
                EffectResolver.BreakAdjacentGels(ctx, group.Cells, group.Color);
                EffectResolver.OpenAdjacentCurtains(ctx, group.Cells);
                if (group.ResultSpecial == SpecialKind.None) continue;
                var at = group.SpecialOrigin(preferred.HasValue && Contains(group, preferred.Value) ? preferred : fallback);
                if (Board[at].Piece != null && !FirstClearedCell(group, out at)) continue; // a taped piece is still there
                var special = Piece.MakeSpecial(Board.NextPieceId(), group.ResultSpecial, group.SpecialAxis);
                Board[at].Piece = special;
                ctx.Events.Add(new SpecialCreated(special, at));
            }
            ctx.Events.Add(new StepEnd());
        }

        private bool FirstClearedCell(MatchGroup group, out GridPos at)
        {
            foreach (var p in group.Cells)
            {
                at = p;
                if (Board[p].Piece == null) return true;
            }
            at = default;
            return false;
        }

        private static bool Contains(MatchGroup group, GridPos p)
        {
            foreach (var cell in group.Cells)
                if (cell == p) return true;
            return false;
        }

        /// <summary>
        /// Runs the cascade to a stable board, counts the move's events against the goals and ends the game if due.
        /// A game that goes on with no possible move gets its board shuffled.
        /// </summary>
        private MoveResult Finish(HitContext ctx)
        {
            lastSettleStart = lastSettleEnd = -1;
            RunCascade(ctx);
            if (SmartRefill && !MoveFinder.HasAnyMove(Board)) Reroll(ctx);

            var events = new List<BoardEvent>(ctx.Events.Count + 1);
            foreach (var e in ctx.Events)
            {
                events.Add(e);
                tracker.Observe(e, events);
            }
            if (tracker.AllDone)
            {
                State = GameState.Won;
                events.AddRange(WinBonus());
                events.Add(new GameEnded(true));
            }
            else if (MovesLeft == 0)
            {
                State = GameState.Lost;
                events.Add(new GameEnded(false));
            }
            else if (!MoveFinder.HasAnyMove(Board))
            {
                BreakDeadlock(events);
            }
            return new MoveResult(true, events);
        }

        /// <summary>The board has no move: says so, then shuffles it (or, if no shuffle works, gives a special).</summary>
        private void BreakDeadlock(List<BoardEvent> events)
        {
            var shuffle = new List<BoardEvent> { new NoMovesLeft(), new StepEnd() };
            if (!Shuffler.Shuffle(Board, rng, shuffle)) GiveSpecial(shuffle);
            foreach (var e in shuffle)
            {
                events.Add(e);
                tracker.Observe(e, events);
            }
        }

        /// <summary>
        /// Last resort when no arrangement of the board has a move: turn one random colored piece into a Pyro,
        /// which can always be tapped, so the player is never stranded.
        /// </summary>
        private void GiveSpecial(List<BoardEvent> events)
        {
            var candidates = new List<GridPos>();
            foreach (var p in Board.AllPositions())
                if (Board[p].IsFree && Board[p].Piece != null && Board[p].Piece.IsColored) candidates.Add(p);
            if (candidates.Count == 0) return;
            var at = candidates[rng.Next(candidates.Count)];
            var pyro = Piece.MakeSpecial(Board.NextPieceId(), SpecialKind.Pyro);
            events.Add(new PieceConverted(Board[at].Piece.Id, at, pyro));
            events.Add(new StepEnd());
            Board[at].Piece = pyro;
        }

        /// <summary>
        /// Smart refill: if the board came to rest with no move, roll new colours for the pieces that just fell in
        /// (before anything is shown, so the player never sees the swap), until a move exists and no match does.
        /// Only the last fall's new pieces are touched, so every earlier board the view shows stays as resolved.
        /// If no roll works, the original pieces stay and the shuffle takes over. A prop that fell in stays a prop.
        /// </summary>
        private void Reroll(HitContext ctx)
        {
            if (lastSettleStart < 0) return;
            var spawns = new List<int>();
            for (var i = lastSettleStart; i < lastSettleEnd; i++)
                if (ctx.Events[i] is PieceSpawned spawned && !spawned.Piece.IsProp) spawns.Add(i);
            if (spawns.Count == 0) return;
            var originals = spawns.Select(i => (PieceSpawned)ctx.Events[i]).ToList();

            for (var attempt = 0; attempt < MaxRerolls; attempt++)
            {
                foreach (var i in spawns)
                {
                    var old = (PieceSpawned)ctx.Events[i];
                    var piece = source.Next(Board, old.Column);
                    Board[old.Path[old.Path.Count - 1]].Piece = piece;
                    ctx.Events[i] = new PieceSpawned(piece, old.Column, old.Path);
                }
                if (MatchFinder.Find(Board).Count == 0 && MoveFinder.HasAnyMove(Board)) return;
            }
            for (var k = 0; k < spawns.Count; k++)
            {
                var o = originals[k];
                Board[o.Path[o.Path.Count - 1]].Piece = o.Piece;
                ctx.Events[spawns[k]] = o;
            }
        }

        private void RunCascade(HitContext ctx)
        {
            while (true)
            {
                if (HasEmptyCell())
                {
                    lastSettleStart = ctx.Events.Count;
                    Gravity.Settle(Board, source, ctx.Events);
                    lastSettleEnd = ctx.Events.Count;
                    SpawnOwedProp(ctx);
                    ctx.Events.Add(new StepEnd());
                }
                // Props that came to rest on the bottom leave in the same step as the matches of this board.
                var collected = CollectProps(ctx);
                var groups = MatchFinder.Find(Board);
                if (groups.Count > 0) ClearGroups(ctx, groups, null, null);
                else if (collected) ctx.Events.Add(new StepEnd());
                else break;
            }
        }

        /// <summary>
        /// Takes every prop that lies on the bottom cell of its column (only gaps below it, or nothing) off the board.
        /// A covered prop stays until its curtain opens.
        /// </summary>
        private bool CollectProps(HitContext ctx)
        {
            var any = false;
            foreach (var p in Board.AllPositions())
            {
                var cell = Board[p];
                if (!cell.IsFree || cell.Piece == null || !cell.Piece.IsProp || !IsColumnBottom(p)) continue;
                ctx.Events.Add(new PropCollected(p, cell.Piece.Id));
                cell.Piece = null;
                any = true;
            }
            return any;
        }

        private bool IsColumnBottom(GridPos p)
        {
            for (var y = p.Y - 1; y >= 0; y--)
                if (Board[new GridPos(p.X, y)].Kind != CellKind.Gap) return false;
            return true;
        }

        /// <summary>
        /// When a DropProps goal needs more props than this move has collected and none is on the board, one of the
        /// pieces that just fell in becomes a prop: the topmost new piece of a column picked by the seeded random
        /// stream among the columns that refilled. It keeps the id and the path of the piece it replaces, and this
        /// happens before the fall is shown.
        /// </summary>
        private void SpawnOwedProp(HitContext ctx)
        {
            var owed = 0;
            foreach (var s in tracker.Status)
                if (s.Goal.Type == GoalType.DropProps) owed = Math.Max(owed, s.Remaining);
            if (owed == 0) return;
            foreach (var e in ctx.Events)
                if (e is PropCollected) owed--;
            if (owed <= 0) return;
            foreach (var p in Board.AllPositions())
                if (Board[p].Piece != null && Board[p].Piece.IsProp) return;

            var columns = new List<int>();
            for (var i = lastSettleStart; i < lastSettleEnd; i++)
                if (ctx.Events[i] is PieceSpawned spawn && !columns.Contains(spawn.Column)) columns.Add(spawn.Column);
            if (columns.Count == 0) return;
            var column = columns[rng.Next(columns.Count)];
            for (var i = lastSettleEnd - 1; i >= lastSettleStart; i--)
            {
                if (!(ctx.Events[i] is PieceSpawned spawn) || spawn.Column != column) continue;
                var prop = Piece.MakeProp(spawn.Piece.Id);
                Board[spawn.Path[spawn.Path.Count - 1]].Piece = prop;
                ctx.Events[i] = new PieceSpawned(prop, spawn.Column, spawn.Path);
                return;
            }
        }

        /// <summary>
        /// Each move left turns a random colored piece into a random Spotlight (either axis), Pyro or Drone, then they
        /// all fire (spec §9).
        /// The game is already won, so these events do not go through the goal tracker.
        /// </summary>
        private List<BoardEvent> WinBonus()
        {
            var ctx = new HitContext(Board, rng, Array.Empty<Goal>(), new List<BoardEvent>());
            var converted = new List<(GridPos pos, int id)>();
            for (; MovesLeft > 0; MovesLeft--)
            {
                var candidates = new List<GridPos>();
                foreach (var p in Board.AllPositions())
                {
                    var piece = Board[p].Piece;
                    if (Board[p].IsFree && piece != null && piece.IsColored) candidates.Add(p);
                }
                if (candidates.Count == 0) continue;
                var at = candidates[rng.Next(candidates.Count)];
                var axis = rng.Next(2) == 0 ? LineAxis.Horizontal : LineAxis.Vertical;
                var special = Piece.MakeSpecial(Board.NextPieceId(), BonusKinds[rng.Next(BonusKinds.Length)], axis);
                ctx.Events.Add(new PieceConverted(Board[at].Piece.Id, at, special));
                Board[at].Piece = special;
                converted.Add((at, special.Id));
            }
            if (converted.Count == 0) return ctx.Events;
            ctx.Events.Add(new StepEnd());
            EffectResolver.Enter(ctx); // one resolution: they all fire in one step, and their drones take off together
            foreach (var (pos, id) in converted)
                if (Board[pos].Piece != null && Board[pos].Piece.Id == id && !ctx.Activated.Contains(id))
                    EffectResolver.Activate(ctx, pos);
            EffectResolver.Leave(ctx);
            ctx.Events.Add(new StepEnd());
            RunCascade(ctx);
            return ctx.Events;
        }

        private bool HasEmptyCell()
        {
            foreach (var p in Board.AllPositions())
                if (Board[p].IsFree && Board[p].Piece == null) return true;
            return false;
        }
    }
}
