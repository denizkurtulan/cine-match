using System.Collections.Generic;

namespace Match3.Game
{
    /// <summary>Plays cues: their sounds when sound is on, their haptic when haptics are on. Both switches persist in PlayerPrefs.</summary>
    public static class Sfx
    {
        public const string SoundKey = "Match3.Sound";
        public const string HapticsKey = "Match3.Haptics";

        public static bool SoundOn = true;
        public static bool HapticsOn = true;

        /// <summary>Sounds started so far. Used by PlayMode tests.</summary>
        public static int Played { get; private set; }

        /// <summary>The last sound started. Used by PlayMode tests.</summary>
        public static SoundId Last { get; private set; }

        /// <summary>The last sounds started, oldest first. Used by PlayMode tests.</summary>
        public static readonly List<SoundId> History = new List<SoundId>();

        private static SfxPlayer player;
        private static int turn;

        public static void Play(SoundId id) => PlayStep(new[] { new Cue(id, 1f, HapticKind.None) });

        public static void PlayStep(IReadOnlyList<Cue> cues)
        {
            foreach (var cue in cues)
            {
                if (SoundOn)
                {
                    // Sounds with several takes play them in turn, each a shade higher or lower, so a cascade never drones.
                    var takes = PlaceholderSound.Clips(cue.Id);
                    var clip = takes[turn % takes.Count];
                    var pitch = takes.Count > 1 ? cue.Pitch * (1f + 0.02f * (turn % 3 - 1)) : cue.Pitch;
                    turn++;
                    if (clip != null)
                    {
                        if (player == null) player = SfxPlayer.Create();
                        player.Play(clip, pitch);
                        Played++;
                        Last = cue.Id;
                        History.Add(cue.Id);
                        if (History.Count > 32) History.RemoveAt(0);
                    }
                }
                if (HapticsOn) Haptics.Play(cue.Haptic);
            }
        }
    }
}
