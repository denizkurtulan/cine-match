using UnityEngine;

namespace Match3.Game
{
    public enum MusicId { None, Home, Level, LevelHard }

    /// <summary>
    /// The background music: one looping track per screen (home, a level, a Hard level), crossfaded when it changes,
    /// ducked under the result jingles, and silent when the player turns music off (kept in PlayerPrefs by AppFlow).
    /// </summary>
    public static class Music
    {
        public const string Key = "Match3.Music";

        public static bool On { get; private set; } = true;
        public static MusicId Current { get; private set; }
        public static int Variant { get; private set; }
        public static bool Ducked { get; private set; }

        /// <summary>Is a track meant to be heard right now (music on and a track chosen)?</summary>
        public static bool Audible => player != null && player.Audible;

        private static MusicPlayer player;
        private static MusicPlayer Player => player != null ? player : (player = MusicPlayer.Create());

        public static string FileId(MusicId id)
        {
            switch (id)
            {
                case MusicId.Home: return "music_home";
                case MusicId.Level: return "music_level";
                case MusicId.LevelHard: return "music_level_hard";
                default: return null;
            }
        }

        public static AudioClip Clip(MusicId id) => Clip(id, 0);

        /// <summary>A track's take: 0 is the main one, 1 its second take (file suffix _b); the main one if that is missing.</summary>
        public static AudioClip Clip(MusicId id, int variant)
        {
            if (id == MusicId.None) return null;
            if (variant > 0)
            {
                var other = Resources.Load<AudioClip>($"Music/{FileId(id)}_{(char)('a' + variant)}");
                if (other != null) return other;
            }
            return Resources.Load<AudioClip>("Music/" + FileId(id));
        }

        public static void Play(MusicId id) => Play(id, Variant);

        /// <summary>Plays a track's take; the same track and take carries on where it is.</summary>
        public static void Play(MusicId id, int variant)
        {
            Current = id;
            Variant = variant;
            Ducked = false;
            Apply();
        }

        /// <summary>Quieter under a result jingle; back up with the next track.</summary>
        public static void Duck(bool on)
        {
            Ducked = on;
            Apply();
        }

        public static void SetOn(bool on)
        {
            On = on;
            if (player != null || on) Apply();
        }

        private static void Apply() => Player.Play(On ? Clip(Current, Variant) : null, Ducked);
    }
}
