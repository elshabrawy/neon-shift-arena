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
        /// <summary>0 = Neon, 1 = Ramadan Nights, 2 = Sunset (level 5), 3 = Emerald (level 10).</summary>
        public static int Theme { get => PlayerPrefs.GetInt("ns.theme", 0); set { PlayerPrefs.SetInt("ns.theme", value); Notify(); } }
        public static bool ColorBlind { get => PlayerPrefs.GetInt("ns.cb", 0) == 1; set { PlayerPrefs.SetInt("ns.cb", value ? 1 : 0); Notify(); } }
        public static bool Haptics { get => PlayerPrefs.GetInt("ns.haptics", 1) == 1; set { PlayerPrefs.SetInt("ns.haptics", value ? 1 : 0); Notify(); } }
        public static bool Voice { get => PlayerPrefs.GetInt("ns.voice", 1) == 1; set { PlayerPrefs.SetInt("ns.voice", value ? 1 : 0); Notify(); } }
        public static bool TutorialDone { get => PlayerPrefs.GetInt("ns.tut", 0) == 1; set { PlayerPrefs.SetInt("ns.tut", value ? 1 : 0); PlayerPrefs.Save(); } }
        /// <summary>Default server (AWS EC2, systemd service "neonshift"). Players can override it in the Online screen.</summary>
        public const string DefaultServer = "16.16.224.13:9050";
        /// <summary>Old home-PC tunnel; saved copies of it are moved to the new default.</summary>
        const string OldTunnel = "stallion-constr.tun.ply.gg:18008";
        public static string ServerAddress
        {
            get { var s = PlayerPrefs.GetString("ns.server", DefaultServer); return s == OldTunnel || s.Length == 0 ? DefaultServer : s; }
            set { PlayerPrefs.SetString("ns.server", value); PlayerPrefs.Save(); }
        }

        // ---- identity (leaderboards) ----
        public static string PlayerId
        {
            get
            {
                var id = PlayerPrefs.GetString("ns.pid", "");
                if (id.Length == 0) { id = Guid.NewGuid().ToString("N"); PlayerPrefs.SetString("ns.pid", id); PlayerPrefs.Save(); }
                return id;
            }
        }
        public static string PlayerName
        {
            get
            {
                var n = PlayerPrefs.GetString("ns.name", "");
                if (n.Length == 0) { n = "Player" + UnityEngine.Random.Range(1000, 9999); PlayerPrefs.SetString("ns.name", n); PlayerPrefs.Save(); }
                return n;
            }
            set { var v = (value ?? "").Trim(); if (v.Length > 16) v = v.Substring(0, 16); if (v.Length > 0) { PlayerPrefs.SetString("ns.name", v); PlayerPrefs.Save(); } }
        }
        public static string Country
        {
            get { try { return new System.Globalization.RegionInfo(System.Globalization.CultureInfo.CurrentCulture.Name).TwoLetterISORegionName; } catch { return ""; } }
        }
        public static NeonShift.Protocol.PlayerInfo Me => new NeonShift.Protocol.PlayerInfo { Id = PlayerId, Name = PlayerName, Country = Country, Signature = (byte)Signature };

        // ---- campaign ----
        public static int Stars(string levelId) => PlayerPrefs.GetInt("ns.star." + levelId, 0);
        public static void SetStars(string levelId, int stars)
        {
            if (stars > Stars(levelId)) { PlayerPrefs.SetInt("ns.star." + levelId, stars); PlayerPrefs.Save(); }
        }
        public static bool Unlocked(int world, int index)
        {
            if (world == 0 && index == 0) return true;
            int pw = index > 0 ? world : world - 1, pi = index > 0 ? index - 1 : Campaign.UnlockNextWorldAt;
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
