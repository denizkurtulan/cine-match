using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// The developer's test save (editor menu "Match3/Play (Geliştirici Kaydı)"), kept apart from the player's own:
    /// a bonus of stars Studio adds to what was earned, and a flag that puts a small "Levels" button on Home so every
    /// level can be played and replayed. Any reset (Progress, Studio, a fresh start) clears both, so a real save never
    /// carries them.
    /// </summary>
    public static class DevSave
    {
        public const string BonusKey = "Match3.DevStars", FlagKey = "Match3.DevSave";

        /// <summary>Extra stars the dev save gives (0 in a real save).</summary>
        public static int Bonus => Mathf.Max(0, PlayerPrefs.GetInt(BonusKey, 0));
        /// <summary>The dev save is on: Home shows its Levels button.</summary>
        public static bool On => PlayerPrefs.GetInt(FlagKey, 0) == 1;

        public static void Turn(bool on, int bonus)
        {
            if (on)
            {
                PlayerPrefs.SetInt(FlagKey, 1);
                PlayerPrefs.SetInt(BonusKey, Mathf.Max(0, bonus));
            }
            else Clear();
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            PlayerPrefs.DeleteKey(FlagKey);
            PlayerPrefs.DeleteKey(BonusKey);
        }
    }
}
