using System;
using NeonShift.Core;
using UnityEngine;

namespace NeonShift.Client
{
    /// <summary>Everything the player chooses or earns, saved in PlayerPrefs.</summary>
    public static class Settings
    {
        public static event Action Changed;
        static void Notify() { PlayerPrefs.Save(); Changed?.Invoke(); }

        public static readonly Chroma[] SignatureColors = { Chroma.Red, Chroma.Green, Chroma.Blue, Chroma.Yellow, Chroma.Magenta, Chroma.Cyan };

        public static int Signature { get => PlayerPrefs.GetInt("ns.sig", 5); set { PlayerPrefs.SetInt("ns.sig", value); Notify(); } }
        public static Chroma SignatureColor => SignatureColors[Mathf.Clamp(Signature, 0, 5)];
        /// <summary>0 = Neon, 1 = Ramadan Nights.</summary>
        public static int Theme { get => PlayerPrefs.GetInt("ns.theme", 0); set { PlayerPrefs.SetInt("ns.theme", value); Notify(); } }
        public static bool ColorBlind { get => PlayerPrefs.GetInt("ns.cb", 0) == 1; set { PlayerPrefs.SetInt("ns.cb", value ? 1 : 0); Notify(); } }
        public static bool Voice { get => PlayerPrefs.GetInt("ns.voice", 1) == 1; set { PlayerPrefs.SetInt("ns.voice", value ? 1 : 0); Notify(); } }
        public static bool TutorialDone { get => PlayerPrefs.GetInt("ns.tut", 0) == 1; set { PlayerPrefs.SetInt("ns.tut", value ? 1 : 0); PlayerPrefs.Save(); } }
        public static string ServerAddress { get => PlayerPrefs.GetString("ns.server", "127.0.0.1"); set { PlayerPrefs.SetString("ns.server", value); PlayerPrefs.Save(); } }

        // ---- campaign ----
        public static int Stars(string levelId) => PlayerPrefs.GetInt("ns.star." + levelId, 0);
        public static void SetStars(string levelId, int stars)
        {
            if (stars > Stars(levelId)) { PlayerPrefs.SetInt("ns.star." + levelId, stars); PlayerPrefs.Save(); }
        }
        public static bool Unlocked(int world, int index)
        {
            if (world == 0 && index == 0) return true;
            int pw = index > 0 ? world : world - 1, pi = index > 0 ? index - 1 : Campaign.LevelsPerWorld - 1;
            return Stars(Campaign.Get(pw, pi).Id) > 0;
        }
        public static int WorldStars(int world)
        {
            int s = 0;
            for (int i = 0; i < Campaign.LevelsPerWorld; i++) s += Stars(Campaign.Get(world, i).Id);
            return s;
        }

        // ---- daily ----
        public static int Today => int.Parse(DateTime.Now.ToString("yyyyMMdd"));
        public static int DailyBest(int date) => PlayerPrefs.GetInt("ns.daily." + date, 0);
        public static int Streak => PlayerPrefs.GetInt("ns.streak", 0);
        public static void DailyWon(int date, int dropsUsed)
        {
            int best = DailyBest(date);
            if (best == 0 || dropsUsed < best) PlayerPrefs.SetInt("ns.daily." + date, dropsUsed);
            int last = PlayerPrefs.GetInt("ns.streak.last", 0);
            if (last != date)
            {
                var yesterday = int.Parse(DateTime.Now.AddDays(-1).ToString("yyyyMMdd"));
                PlayerPrefs.SetInt("ns.streak", last == yesterday ? Streak + 1 : 1);
                PlayerPrefs.SetInt("ns.streak.last", date);
            }
            PlayerPrefs.Save();
        }
    }
}
