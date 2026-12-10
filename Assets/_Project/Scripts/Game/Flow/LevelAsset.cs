using System;
using System.Collections.Generic;
using System.Linq;
using Match3.Core;
using UnityEngine;

namespace Match3.Game
{
    [Serializable]
    public sealed class GoalEntry
    {
        public GoalType type;
        public PieceColor color;
        public int target = 10;
    }

    /// <summary>A level as a Unity asset. The board is one text field in BoardText grammar, so it diffs well in git.</summary>
    [CreateAssetMenu(menuName = "Match3/Level", fileName = "Level")]
    public sealed class LevelAsset : ScriptableObject
    {
        public string levelName = "Level";
        public int width = 7;
        public int height = 7;
        [TextArea(6, 14)] public string layout = "";
        public int colorCount = 4;
        public int moves = 20;
        [Tooltip("Shown as \"Hard\" on the level start card.")] public bool hard;
        [Tooltip("Shown as \"Super Hard\" on the level start card (instead of Hard).")] public bool superHard;
        [Tooltip("Popcorn machine charges for this level.")] public int machines = 1;
        public List<GoalEntry> goals = new List<GoalEntry>();
        public uint seed = 1;

        /// <summary>Hard or Super Hard: the level gets the hard music and ribbon.</summary>
        public bool AnyHard => hard || superHard;

        public LevelData ToLevelData() =>
            new LevelData(levelName, width, height, layout, colorCount, moves,
                goals.Select(g => new Goal(g.type, g.target, g.color)).ToList(), seed, machines);
    }
}
