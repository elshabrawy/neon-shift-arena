using System;
using UnityEngine;

namespace NeonShift.Client
{
    /// <summary>
    /// Player progression kept on the device: XP and player level, daily login rewards,
    /// unlockable themes, the last known ranked rating, and seasonal events (Ramadan double XP).
    /// </summary>
    public static class Progress
    {
        public static event Action Changed;

        // ---- XP / level ----
        public static int Xp => PlayerPrefs.GetInt("ns.xp", 0);

        /// <summary>XP needed to go from level n to n+1: 100, 150, 200, ...</summary>
        public static int XpForLevel(int level) => 50 + 50 * level;

        public static int LevelOf(int xp, out int into, out int need)
        {
            int lvl = 1; need = XpForLevel(1);
            while (xp >= need) { xp -= need; lvl++; need = XpForLevel(lvl); }
            into = xp;
            return lvl;
        }
        public static int Level => LevelOf(Xp, out _, out _);

        /// <summary>Adds XP (doubled during events). Returns how many levels were gained.</summary>
        public static int AddXp(int amount, out int added)
        {
            added = EventActive ? amount * 2 : amount;
            int before = Level;
            PlayerPrefs.SetInt("ns.xp", Xp + added);
            PlayerPrefs.Save();
            Changed?.Invoke();
            return Level - before;
        }

        /// <summary>XP for finishing a match: always something, more for winning.</summary>
        public static int MatchXp(bool win, bool online, int stars) =>
            (win ? 60 : 20) + (online ? 20 : 0) + stars * 10;

        // ---- unlocks ----
        public const int ThemeCount = 4;
        static readonly int[] ThemeUnlockLevel = { 1, 1, 5, 10 };   // Neon, Ramadan Nights, Sunset, Emerald
        public static int ThemeUnlockAt(int theme) => ThemeUnlockLevel[Mathf.Clamp(theme, 0, ThemeCount - 1)];
        public static bool ThemeUnlocked(int theme) => Level >= ThemeUnlockAt(theme);

        // ---- daily login reward ----
        public static int LoginStreak => PlayerPrefs.GetInt("ns.login.streak", 0);

        /// <summary>Call on reaching the menu. Returns XP granted (0 if already claimed today).</summary>
        public static int ClaimDailyReward()
        {
            int today = Settings.Today;
            int last = PlayerPrefs.GetInt("ns.login.last", 0);
            if (last == today) return 0;
            int yesterday = int.Parse(DateTime.Now.AddDays(-1).ToString("yyyyMMdd"));
            int streak = last == yesterday ? LoginStreak + 1 : 1;
            PlayerPrefs.SetInt("ns.login.streak", streak);
            PlayerPrefs.SetInt("ns.login.last", today);
            AddXp(25 + 25 * Mathf.Min(streak, 7), out int added);   // 50 .. 200 XP, maxes out after a week
            return added;
        }

        // ---- ranked ----
        public static int Rating { get => PlayerPrefs.GetInt("ns.rating", NeonShift.Protocol.Lockstep.StartRating); set { PlayerPrefs.SetInt("ns.rating", value); PlayerPrefs.Save(); Changed?.Invoke(); } }
        public static int Season { get => PlayerPrefs.GetInt("ns.season", 0); set => PlayerPrefs.SetInt("ns.season", value); }
        public static readonly string[] TierKeys = { "tier0", "tier1", "tier2", "tier3", "tier4", "tier5" };
        public static string TierName(int rating) => Loc.T(TierKeys[NeonShift.Protocol.Lockstep.Tier(rating)]);

        // ---- matches (ad grace period) ----
        public static int MatchesPlayed => PlayerPrefs.GetInt("ns.matches", 0);
        public static void CountMatch() { PlayerPrefs.SetInt("ns.matches", MatchesPlayed + 1); PlayerPrefs.Save(); }

        // ---- seasonal events ----
        // Approximate Ramadan dates (they depend on moon sighting; a day either side is fine for a game event).
        static readonly (int from, int to)[] Ramadan =
        {
            (20270207, 20270309), (20280127, 20280226), (20290115, 20290214), (20300104, 20300203),
        };
        public static bool EventActive
        {
            get
            {
                int t = Settings.Today;
                foreach (var (from, to) in Ramadan) if (t >= from && t <= to) return true;
                return false;
            }
        }
    }
}
