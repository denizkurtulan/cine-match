using System.Collections.Generic;

namespace Match3.Core
{
    public sealed class GoalStatus
    {
        public Goal Goal { get; }
        public int Remaining { get; internal set; }
        public bool Done => Remaining == 0;
        public GoalStatus(Goal goal, int remaining) { Goal = goal; Remaining = remaining; }
    }

    /// <summary>Counts board events against the level goals. A LightAllDark goal counts the board's dark cells, not its Target.</summary>
    public sealed class GoalTracker
    {
        private readonly List<GoalStatus> status = new List<GoalStatus>();

        public GoalTracker(IReadOnlyList<Goal> goals, Board board)
        {
            var dark = 0;
            foreach (var p in board.AllPositions())
                if (board[p].Dark) dark++;
            foreach (var goal in goals)
                status.Add(new GoalStatus(goal, goal.Type == GoalType.LightAllDark ? dark : goal.Target));
        }

        public IReadOnlyList<GoalStatus> Status => status;

        public bool AllDone
        {
            get
            {
                foreach (var s in status)
                    if (!s.Done) return false;
                return true;
            }
        }

        public IReadOnlyList<Goal> Open
        {
            get
            {
                var open = new List<Goal>();
                foreach (var s in status)
                    if (!s.Done) open.Add(s.Goal);
                return open;
            }
        }

        /// <summary>Appends one GoalProgressed to <paramref name="output"/> for every goal that <paramref name="e"/> advances.</summary>
        public void Observe(BoardEvent e, List<BoardEvent> output)
        {
            for (var i = 0; i < status.Count; i++)
            {
                var s = status[i];
                if (s.Done || !Counts(e, s.Goal)) continue;
                s.Remaining -= 1;
                output.Add(new GoalProgressed(i, s.Remaining));
            }
        }

        private static bool Counts(BoardEvent e, Goal goal)
        {
            switch (goal.Type)
            {
                case GoalType.CollectColor: return e is PieceCleared cleared && cleared.Color == goal.Color;
                case GoalType.ClearCardboard: return e is CardboardDamaged damaged && damaged.Remaining == 0;
                case GoalType.OpenCurtains: return e is CurtainOpened;
                case GoalType.CutTape: return e is TapeCut;
                case GoalType.DropProps: return e is PropCollected;
                case GoalType.ClearGels: return e is GelBroken;
                case GoalType.ClearSandbags: return e is SandbagBroken;
                default: return e is DarkLit;
            }
        }
    }
}
