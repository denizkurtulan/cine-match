using System;
using System.Collections.Generic;

namespace Match3.Core
{
    /// <summary>Effects of swapping two special pieces (design doc §7.4). Kinds are unordered; Clapper rules win.</summary>
    public static class ComboResolver
    {
        /// <summary>Both cells hold specials; <paramref name="a"/> is the combo centre.</summary>
        public static void Resolve(HitContext ctx, GridPos a, GridPos b)
        {
            var board = ctx.Board;
            var pa = board[a].Piece;
            var pb = board[b].Piece;
            if (pa == null || !pa.IsSpecial || pb == null || !pb.IsSpecial)
                throw new InvalidOperationException($"combo needs special pieces at {a} and {b}");

            EffectResolver.Enter(ctx);
            ctx.Events.Add(new ComboActivated(a, pa.Special, pb.Special));
            ctx.Activated.Add(pa.Id);
            ctx.Activated.Add(pb.Id);
            board[a].Piece = null;
            board[b].Piece = null;
            EffectResolver.Light(ctx, a);
            EffectResolver.Light(ctx, b);

            if (pa.Special == SpecialKind.Clapper || pb.Special == SpecialKind.Clapper)
            {
                var other = pa.Special == SpecialKind.Clapper ? pb : pa;
                if (other.Special == SpecialKind.Clapper)
                    EffectResolver.HitCells(ctx, board.AllPositions(), ClearCause.Combo);
                else
                    ConvertAndActivate(ctx, other.Special);
            }
            else if (pa.Special == SpecialKind.Drone || pb.Special == SpecialKind.Drone)
            {
                EffectResolver.HitCells(ctx, EffectResolver.Neighbors(board, a), ClearCause.Combo);
                if (pa.Special == pb.Special)
                {
                    // Three drones of one wave: they take off together, each to its own target.
                    foreach (var droneId in new[] { pa.Id, pb.Id, pa.Id })
                        EffectResolver.FlyDrone(ctx, droneId, a, ClearCause.Combo);
                }
                else
                {
                    var drone = pa.Special == SpecialKind.Drone ? pa : pb;
                    var carried = pa.Special == SpecialKind.Drone ? pb : pa;
                    // It flies to where the carried special covers the most targets; the special fires there as it lands.
                    EffectResolver.FlyDrone(ctx, drone.Id, a, ClearCause.Combo, t => Reach(board, carried, t),
                        t => EffectResolver.Fire(ctx, carried, t, null, ClearCause.Combo));
                }
            }
            else if (pa.Special == SpecialKind.Pyro && pb.Special == SpecialKind.Pyro)
            {
                EffectResolver.HitCells(ctx, EffectResolver.Square(board, a, 4), ClearCause.Combo); // 9×9
            }
            else
            {
                // Spot+Spot: the row and column through a. Spot+Pyro: three of each.
                var reach = pa.Special == pb.Special ? 0 : 1;
                var cells = new List<GridPos>();
                for (var d = -reach; d <= reach; d++)
                {
                    cells.AddRange(EffectResolver.Row(board, a.Y + d));
                    cells.AddRange(EffectResolver.Column(board, a.X + d));
                }
                EffectResolver.HitCells(ctx, cells, ClearCause.Combo);
            }
            EffectResolver.Leave(ctx);
        }

        /// <summary>The cells <paramref name="carried"/> (a Spotlight or a Pyro) hits when it fires at <paramref name="at"/>.</summary>
        private static List<GridPos> Reach(Board board, Piece carried, GridPos at) =>
            carried.Special == SpecialKind.Pyro ? EffectResolver.Square(board, at, 2)
            : carried.Axis == LineAxis.Horizontal ? EffectResolver.Row(board, at.Y) : EffectResolver.Column(board, at.X);

        /// <summary>Clapper + other: every piece of the most common color becomes that special, then each one fires. Taped pieces are left alone.</summary>
        private static void ConvertAndActivate(HitContext ctx, SpecialKind kind)
        {
            var board = ctx.Board;
            var converted = EffectResolver.CellsOfColor(board, EffectResolver.MostCommonColor(board));
            converted.RemoveAll(p => board[p].Tape > 0);
            foreach (var p in converted)
            {
                var axis = kind == SpecialKind.Spotlight && ctx.Rng.Next(2) != 0 ? LineAxis.Vertical : LineAxis.Horizontal;
                var old = board[p].Piece;
                var into = Piece.MakeSpecial(board.NextPieceId(), kind, axis);
                board[p].Piece = into;
                ctx.Events.Add(new PieceConverted(old.Id, p, into));
            }
            if (converted.Count > 0) ctx.Events.Add(new StepEnd()); // show the conversion, then fire
            foreach (var p in converted)
            {
                var piece = board[p].Piece;
                if (piece == null || ctx.Activated.Contains(piece.Id)) continue; // already fired in a chain
                EffectResolver.Activate(ctx, p);
            }
        }
    }
}
