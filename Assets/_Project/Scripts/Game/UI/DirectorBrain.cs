using System;
using Match3.Core;

namespace Match3.Game
{
    /// <summary>
    /// The director's lasting state and where he looks; his short reactions to moments are <see cref="DirectorCut"/>'s and
    /// show over this. He watches the board: after a move he looks where it was made, then back at its middle. His
    /// resting face follows the level (neutral, worried when moves run low and the goals are far, excited in the last moves
    /// when they are near), a long wait makes him look up at the player,
    /// impatient but kind, a win is a cheer, a loss is sorry and then encouraging; each lasts as long as its cause.
    /// Plain C# with the clock passed in, so it is tested without a scene.
    /// </summary>
    public sealed class DirectorBrain
    {
        /// <summary>Seconds he keeps looking where a move was made, or at the player, before going back.</summary>
        public const float LookHold = 1.4f;
        /// <summary>Seconds without a move before he looks up, impatient (the hint hand comes first, at 8 s).</summary>
        public const float ImpatientAfter = 12f;
        /// <summary>Seconds of sorrow at a loss before he turns encouraging.</summary>
        public const float EncourageAfter = 2f;
        /// <summary>Goal progress (0–1) for excitement in the last moves, and below which running low on moves is worrying.</summary>
        public const float ExcitedAt = 0.7f, BehindBelow = 0.5f;

        public DirectorMood Mood { get; private set; } = DirectorMood.Idle;
        /// <summary>Where on the board he looks, each -1…1: x from the left column to the right, y from the bottom row to the top.</summary>
        public float LookX { get; private set; }
        public float LookY { get; private set; }
        /// <summary>Looking up at the player instead of at the board.</summary>
        public bool AtPlayer { get; private set; }

        private DirectorMood resting = DirectorMood.Idle;
        private GameState state = GameState.Playing;
        private float lookUntil, playerUntil, endedAt, lastMoveAt;

        public void Start(float now)
        {
            Mood = resting = DirectorMood.Idle;
            state = GameState.Playing;
            LookX = LookY = 0f;
            AtPlayer = false;
            lookUntil = playerUntil = endedAt = float.NegativeInfinity;
            lastMoveAt = now;
        }

        /// <summary>A move was made at (x, y) on the board, each -1…1.</summary>
        public void Moved(float now, float x, float y)
        {
            lastMoveAt = now;
            LookX = Clamp(x);
            LookY = Clamp(y);
            lookUntil = now + LookHold;
        }

        /// <summary>The level after a move: goal progress 0–1, moves left of the most there were, and whether it ended.</summary>
        public void Follow(float now, float progress, int movesLeft, int mostMoves, GameState gameState)
        {
            var was = resting;
            if (gameState != GameState.Playing && state == GameState.Playing) endedAt = now;
            if (gameState == GameState.Playing && state != GameState.Playing) lastMoveAt = now; // played on
            state = gameState;
            resting = Resting(progress, movesLeft, mostMoves);
            // Entering the last moves he glances at the player, worried or excited.
            if (state == GameState.Playing && resting != was && (resting == DirectorMood.Worried || resting == DirectorMood.Excited))
                playerUntil = Math.Max(playerUntil, now + LookHold);
        }

        /// <summary>The resting face while playing.</summary>
        public static DirectorMood Resting(float progress, int movesLeft, int mostMoves)
        {
            if (movesLeft <= HudView.FewMoves) return progress >= ExcitedAt ? DirectorMood.Excited : DirectorMood.Worried;
            if (movesLeft * 4 <= mostMoves && progress < BehindBelow) return DirectorMood.Worried;
            return DirectorMood.Idle; // mostly neutral: the big moments are the cut's reactions
        }

        /// <summary>Goal progress 0–1: the mean share done over all goals.</summary>
        public static float Progress(Match3Game game)
        {
            if (game == null || game.Goals.Count == 0) return 0f;
            var sum = 0f;
            foreach (var g in game.Goals)
            {
                var target = Math.Max(g.Goal.Target, g.Remaining);
                sum += target <= 0 ? 1f : 1f - (float)g.Remaining / target;
            }
            return sum / game.Goals.Count;
        }

        public void Tick(float now)
        {
            if (state == GameState.Won) Mood = DirectorMood.Cheer;
            else if (state == GameState.Lost) Mood = now - endedAt < EncourageAfter ? DirectorMood.Sad : DirectorMood.Encourage;
            else if (now - lastMoveAt >= ImpatientAfter) Mood = DirectorMood.Impatient;
            else Mood = resting;
            AtPlayer = state != GameState.Playing || now < playerUntil || Mood == DirectorMood.Impatient;
            if (now >= lookUntil) LookX = LookY = 0f;
        }

        private static float Clamp(float v) => Math.Max(-1f, Math.Min(1f, v));
    }
}
