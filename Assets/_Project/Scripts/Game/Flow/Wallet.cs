using System;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// Coins and lives, kept on the device. Coins: earned by winning, spent on +5 moves, boosters and refilling lives.
    /// Lives: five at most; a level given up costs one; one comes back every half hour (counted from the clock, so it
    /// also refills while the game is closed). The clock is swappable so tests can move time.
    /// </summary>
    public static class Wallet
    {
        public const string CoinsKey = "Match3.Coins";
        public const string LivesKey = "Match3.Lives";
        public const string LivesAtKey = "Match3.LivesAt";
        public const int StartCoins = 200;
        public const int MaxLives = 5;
        public const int WinCoins = 10;
        public const int PlayOnCost = 90;
        public const int PlayOnMoves = 5;
        public const int RefillCost = 100;
        public const int BoosterCost = 50;
        public static readonly TimeSpan LifeEvery = TimeSpan.FromMinutes(30);

        public static Func<DateTime> Clock = () => DateTime.UtcNow;

        public static int Coins => PlayerPrefs.GetInt(CoinsKey, StartCoins);

        public static void AddCoins(int amount)
        {
            if (amount > 0) PlayerPrefs.SetInt(CoinsKey, Coins + amount);
        }

        public static bool CanAfford(int amount) => amount >= 0 && Coins >= amount;

        public static bool Spend(int amount)
        {
            if (!CanAfford(amount)) return false;
            PlayerPrefs.SetInt(CoinsKey, Coins - amount);
            return true;
        }

        public static int Lives
        {
            get
            {
                Regenerate();
                return StoredLives;
            }
        }

        /// <summary>Time until the next life comes back; zero when lives are full.</summary>
        public static TimeSpan NextLifeIn
        {
            get
            {
                Regenerate();
                if (StoredLives >= MaxLives) return TimeSpan.Zero;
                var left = LifeEvery - (Clock() - LivesSince);
                return left < TimeSpan.Zero ? TimeSpan.Zero : left;
            }
        }

        public static void LoseLife()
        {
            Regenerate();
            var lives = StoredLives;
            if (lives <= 0) return;
            if (lives >= MaxLives) LivesSince = Clock(); // the refill clock starts with the first life lost
            PlayerPrefs.SetInt(LivesKey, lives - 1);
        }

        /// <summary>All lives back for coins; refused when lives are full or coins are short.</summary>
        public static bool Refill()
        {
            if (Lives >= MaxLives || !Spend(RefillCost)) return false;
            PlayerPrefs.SetInt(LivesKey, MaxLives);
            return true;
        }

        public static void Reset()
        {
            PlayerPrefs.DeleteKey(CoinsKey);
            PlayerPrefs.DeleteKey(LivesKey);
            PlayerPrefs.DeleteKey(LivesAtKey);
        }

        private static int StoredLives => Mathf.Clamp(PlayerPrefs.GetInt(LivesKey, MaxLives), 0, MaxLives);

        private static DateTime LivesSince
        {
            get => long.TryParse(PlayerPrefs.GetString(LivesAtKey, ""), out var ticks) ? new DateTime(ticks, DateTimeKind.Utc) : Clock();
            set => PlayerPrefs.SetString(LivesAtKey, value.Ticks.ToString());
        }

        private static void Regenerate()
        {
            var lives = StoredLives;
            if (lives >= MaxLives) return;
            var since = LivesSince;
            var earned = (int)((Clock() - since).Ticks / LifeEvery.Ticks);
            if (earned <= 0) return;
            lives = Math.Min(MaxLives, lives + earned);
            PlayerPrefs.SetInt(LivesKey, lives);
            LivesSince = lives >= MaxLives ? Clock() : since + TimeSpan.FromTicks(LifeEvery.Ticks * earned);
        }
    }
}
