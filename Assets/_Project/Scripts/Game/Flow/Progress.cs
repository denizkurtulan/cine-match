using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// How far the player got, kept on the device (PlayerPrefs, no server): the number of levels up to and including
    /// the furthest one won. The home screen offers the first level after that; replaying an earlier one never goes back.
    /// </summary>
    public static class Progress
    {
        public const string Key = "Match3.Completed";

        public static int Completed => PlayerPrefs.GetInt(Key, 0);

        public static void MarkWon(int index)
        {
            if (index + 1 <= Completed) return;
            PlayerPrefs.SetInt(Key, index + 1);
            PlayerPrefs.Save();
        }

        /// <summary>The level the home screen offers: the first not yet won, or the last one once all are won.</summary>
        public static int NextIndex(int levelCount) => levelCount <= 0 ? 0 : Mathf.Min(Completed, levelCount - 1);

        /// <summary>Every level of the catalog won: the home screen shows its end state instead of a level to play.</summary>
        public static bool AllWon(int levelCount) => levelCount > 0 && Completed >= levelCount;

        public static void Reset()
        {
            PlayerPrefs.DeleteKey(Key);
            DevSave.Clear(); // a real save never keeps the developer's stars or Levels button
        }
    }
}
