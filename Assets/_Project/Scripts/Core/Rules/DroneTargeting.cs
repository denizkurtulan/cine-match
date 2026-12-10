using System;
using System.Collections.Generic;

namespace Match3.Core
{
    public static class DroneTargeting
    {
        /// <summary>
        /// Uniform pick inside the first non-empty tier: cells serving an open goal, then any cardboard, gel, sandbag,
        /// curtain or tape, then any piece. Candidates are in AllPositions order and never in <paramref name="exclude"/>.
        /// Null when nothing is left. With <paramref name="reach"/> (the cells a carried special would hit from a
        /// candidate) the pick is uniform among the candidates whose reach covers the most cells of that tier.
        /// </summary>
        public static GridPos? Pick(Board b, IReadOnlyList<Goal> openGoals, SeededRandom rng, ISet<GridPos> exclude,
            Func<GridPos, IEnumerable<GridPos>> reach = null)
        {
            var goalCells = new List<GridPos>();
            var obstacles = new List<GridPos>();
            var pieces = new List<GridPos>();
            foreach (var p in b.AllPositions())
            {
                if (exclude.Contains(p)) continue;
                var cell = b[p];
                if (cell.Kind == CellKind.Gap) continue;
                if (ServesGoal(cell, openGoals)) goalCells.Add(p);
                if (cell.Cardboard > 0 || cell.Gel != null || cell.Sandbag || cell.Curtain || cell.Tape > 0) obstacles.Add(p);
                else if (cell.Piece != null && !cell.Piece.IsProp) pieces.Add(p);
            }
            var tier = goalCells.Count > 0 ? goalCells : obstacles.Count > 0 ? obstacles : pieces;
            if (tier.Count == 0) return null;
            if (reach != null) tier = MostCovering(tier, reach);
            return tier[rng.Next(tier.Count)];
        }

        private static List<GridPos> MostCovering(List<GridPos> tier, Func<GridPos, IEnumerable<GridPos>> reach)
        {
            var inTier = new HashSet<GridPos>(tier);
            var best = new List<GridPos>();
            var bestScore = -1;
            foreach (var p in tier)
            {
                var score = 0;
                foreach (var q in reach(p))
                    if (inTier.Contains(q)) score++;
                if (score > bestScore)
                {
                    bestScore = score;
                    best.Clear();
                }
                if (score == bestScore) best.Add(p);
            }
            return best;
        }

        private static bool ServesGoal(Cell cell, IReadOnlyList<Goal> openGoals)
        {
            var piece = cell.IsFree ? cell.Piece : null; // a hit on a curtain or on tape leaves the piece
            if (piece != null && piece.IsProp) piece = null; // and a hit on a prop does nothing
            foreach (var goal in openGoals)
                switch (goal.Type)
                {
                    case GoalType.ClearCardboard:
                        if (cell.Cardboard > 0) return true;
                        break;
                    case GoalType.ClearGels:
                        if (cell.Gel != null) return true;
                        break;
                    case GoalType.ClearSandbags:
                        if (cell.Sandbag) return true;
                        break;
                    case GoalType.OpenCurtains:
                        if (cell.Curtain) return true;
                        break;
                    case GoalType.CutTape:
                        if (cell.Tape > 0) return true;
                        break;
                    case GoalType.LightAllDark:
                        if (cell.Dark && piece != null) return true;
                        break;
                    case GoalType.CollectColor:
                        if (piece != null && !piece.IsSpecial && piece.Color == goal.Color) return true;
                        break;
                }
            return false;
        }
    }
}
