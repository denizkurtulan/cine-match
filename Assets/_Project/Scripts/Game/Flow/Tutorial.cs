using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// Guidance a player sees once: the hand on the first move of the first levels, and a "New on set" card the first
    /// time a level brings something new. What has been seen is kept on the device.
    /// </summary>
    public static class Tutorial
    {
        public const int GuidedLevels = 4; // one per special: spotlight, stunt pigeon, pyro, clapper
        private const string Prefix = "Match3.Seen.";

        public static bool ShouldGuide(int levelIndex) => levelIndex >= 0 && levelIndex < GuidedLevels && !Seen("guide." + levelIndex);

        public static void Guided(int levelIndex) => MarkSeen("guide." + levelIndex);

        public static bool Seen(string key) => PlayerPrefs.GetInt(Prefix + key, 0) == 1;

        public static void MarkSeen(string key) => PlayerPrefs.SetInt(Prefix + key, 1);

        public static void Reset()
        {
            for (var i = 0; i < GuidedLevels; i++) PlayerPrefs.DeleteKey(Prefix + "guide." + i);
            foreach (var f in NewOnSet.All) PlayerPrefs.DeleteKey(Prefix + f.Key);
        }
    }
}
