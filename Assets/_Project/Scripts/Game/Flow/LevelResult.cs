using System;
using System.Collections.Generic;
using Match3.Core;

namespace Match3.Game
{
    /// <summary>What the result panel shows for a finished level.</summary>
    public readonly struct LevelResult
    {
        public readonly bool Won;
        /// <summary>First time this level was won: it earns a star.</summary>
        public readonly bool NewStar;
        public readonly bool CanGoNext;
        public readonly string LevelName;
        public readonly IReadOnlyList<GoalStatus> Goals;

        public LevelResult(bool won, bool newStar, bool canGoNext, string levelName, IReadOnlyList<GoalStatus> goals)
        {
            Won = won;
            NewStar = newStar;
            CanGoNext = canGoNext;
            LevelName = levelName ?? "";
            Goals = goals ?? Array.Empty<GoalStatus>();
        }
    }
}
