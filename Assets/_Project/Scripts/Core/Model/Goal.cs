using System.Collections.Generic;

namespace Match3.Core
{
    /// <summary>The values are stored in level assets, so new ones go at the end.</summary>
    public enum GoalType { CollectColor, ClearCardboard, LightAllDark, OpenCurtains, CutTape, DropProps, ClearGels, ClearSandbags }

    public sealed class Goal
    {
        public GoalType Type { get; }
        public PieceColor Color { get; }
        public int Target { get; }

        public Goal(GoalType type, int target, PieceColor color = PieceColor.Red)
        {
            Type = type;
            Target = target;
            Color = color;
        }
    }

    public sealed class LevelData
    {
        public string Name { get; }
        public int Width { get; }
        public int Height { get; }
        /// <summary>Layout in BoardText grammar; "_" cells are filled by the generator.</summary>
        public string Layout { get; }
        public int ColorCount { get; }
        public int Moves { get; }
        public IReadOnlyList<Goal> Goals { get; }
        public uint Seed { get; }
        /// <summary>Popcorn machine charges: rescues the player can use in this level.</summary>
        public int Machines { get; }

        public LevelData(string name, int width, int height, string layout, int colorCount, int moves,
            IReadOnlyList<Goal> goals, uint seed, int machines = 1)
        {
            Machines = machines;
            Name = name;
            Width = width;
            Height = height;
            Layout = layout;
            ColorCount = colorCount;
            Moves = moves;
            Goals = goals;
            Seed = seed;
        }
    }
}
