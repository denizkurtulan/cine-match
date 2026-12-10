namespace Match3.Game
{
    public enum SoundId { Tap, Swap, SwapRejected, Match, SpecialCreated, Spotlight, Drone, Pyro, Clapper, Combo, Cardboard, DarkLit, Shuffle, GoalDone, Win, Lose, Machine, Curtain, Star, Build, PanelOpen,
        BoosterClapper, BoosterBoom, BoosterDolly, BoosterReshoot, Hint, NewOnSet, Coin, CoinsMany, HeartLost, PlusMoves,
        PropPlace, AreaComplete, TapeCut, TapeBreak, PropDrop, DroneLand, Purchase }

    /// <summary>Phone haptics, weakest to strongest.</summary>
    public enum HapticKind { None, Light, Medium, Heavy }

    /// <summary>One sound to play, at a pitch, with an optional haptic.</summary>
    public readonly struct Cue
    {
        public readonly SoundId Id;
        public readonly float Pitch;
        public readonly HapticKind Haptic;
        public Cue(SoundId id, float pitch, HapticKind haptic) { Id = id; Pitch = pitch; Haptic = haptic; }
        public override string ToString() => $"{Id} x{Pitch:0.00} {Haptic}";
    }
}
