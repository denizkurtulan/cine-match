using Match3.Core;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>The in-level boosters the player owns, kept on the device. Three of each to start; more for coins.</summary>
    public static class BoosterBag
    {
        public const int StartCount = 3;

        public static readonly BoosterKind[] All = { BoosterKind.ClapperSnap, BoosterKind.BoomMic, BoosterKind.CameraDolly, BoosterKind.Reshoot };

        private static string Key(BoosterKind kind) => "Match3.Booster." + kind;

        public static int Count(BoosterKind kind) => Mathf.Max(0, PlayerPrefs.GetInt(Key(kind), StartCount));

        public static bool Take(BoosterKind kind)
        {
            var count = Count(kind);
            if (count <= 0) return false;
            PlayerPrefs.SetInt(Key(kind), count - 1);
            return true;
        }

        public static void Give(BoosterKind kind, int amount = 1)
        {
            if (amount > 0) PlayerPrefs.SetInt(Key(kind), Count(kind) + amount);
        }

        /// <summary>One more of a booster for coins; refused when coins are short.</summary>
        public static bool Buy(BoosterKind kind)
        {
            if (!Wallet.Spend(Wallet.BoosterCost)) return false;
            Give(kind);
            return true;
        }

        public static void Reset()
        {
            foreach (var kind in All) PlayerPrefs.DeleteKey(Key(kind));
        }
    }
}
