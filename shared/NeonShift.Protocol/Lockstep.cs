using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NeonShift.Core;

namespace NeonShift.Protocol
{
    /// <summary>Who a player is (sent on connect). Id is a random GUID kept on the device.</summary>
    public struct PlayerInfo
    {
        public string Id, Name, Country;
        public byte Signature;
    }

    public struct BoardEntry
    {
        public int Rank;
        public string Name, Country;
        public int Value;   // daily: drops used · wins: number of wins
        public int Score;
        public bool IsYou;
    }

    /// <summary>
    /// Wire format. Online play is lockstep: both clients run the same deterministic Simulation,
    /// the server pairs players, relays per-tick inputs and also simulates the match itself
    /// so it can record wins it can trust. Leaderboard submissions are re-played server-side too.
    /// </summary>
    public static class Lockstep
    {
        public const string ConnectKey = "neon-shift-v2";
        public const int Port = 9050;
        public const int InputDelayTicks = 4;   // ~130 ms: hides network latency

        public const byte MsgHello = 0x02, MsgFindMatch = 0x03, MsgStart = 0x60, MsgInput = 0x10, MsgEmote = 0x50,
                          MsgLeft = 0x61, MsgHash = 0x62,
                          MsgDailySubmit = 0x70, MsgQuery = 0x71, MsgBoard = 0x72;

        public const byte BoardDaily = 0, BoardWins = 1;

        static byte[] Build(byte type, Action<BinaryWriter> body)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(type); body(w); w.Flush();
                return ms.ToArray();
            }
        }
        static BinaryReader Reader(byte[] b) { var r = new BinaryReader(new MemoryStream(b), Encoding.UTF8); r.ReadByte(); return r; }

        static string Clean(string s, int max)
        {
            s = (s ?? "").Trim();
            var sb = new StringBuilder();
            foreach (var ch in s) if (!char.IsControl(ch)) sb.Append(ch);
            s = sb.ToString();
            return s.Length > max ? s.Substring(0, max) : s;
        }

        // ---- identity ----
        public static byte[] Hello(PlayerInfo p) => Build(MsgHello, w =>
        {
            w.Write(Clean(p.Id, 40)); w.Write(Clean(p.Name, 16)); w.Write(Clean(p.Country, 2).ToUpperInvariant()); w.Write(p.Signature);
        });
        public static PlayerInfo ReadHello(byte[] b)
        {
            var r = Reader(b);
            return new PlayerInfo { Id = Clean(r.ReadString(), 40), Name = Clean(r.ReadString(), 16), Country = Clean(r.ReadString(), 2).ToUpperInvariant(), Signature = r.ReadByte() };
        }
        public static byte[] FindMatch() => new[] { MsgFindMatch };

        // ---- match ----
        public static byte[] Start(uint seed, byte yourIndex, byte sig0, byte sig1, string name0, string name1) => Build(MsgStart, w =>
        {
            w.Write(seed); w.Write(yourIndex); w.Write(sig0); w.Write(sig1); w.Write(name0 ?? ""); w.Write(name1 ?? "");
        });
        public static (uint seed, int index, byte sig0, byte sig1, string name0, string name1) ReadStart(byte[] b)
        {
            var r = Reader(b);
            return (r.ReadUInt32(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadString(), r.ReadString());
        }

        public static byte[] Input(int tick, PlayerInput i)
        {
            var b = new byte[8];
            b[0] = MsgInput; BitConverter.GetBytes(tick).CopyTo(b, 1); b[5] = (byte)i.Action; b[6] = i.X; b[7] = i.Z;
            return b;
        }
        public static (int tick, PlayerInput input) ReadInput(byte[] b) =>
            (BitConverter.ToInt32(b, 1), new PlayerInput { Action = (ActionType)b[5], X = b[6], Z = b[7] });

        public static byte[] Emote(byte kind) => new[] { MsgEmote, kind };
        public static byte[] Left() => new[] { MsgLeft };

        // ---- leaderboards ----
        /// <summary>Daily puzzle result as the ordered list of drop columns; the server replays it to verify.</summary>
        public static byte[] DailySubmit(int date, IList<(byte x, byte z)> moves) => Build(MsgDailySubmit, w =>
        {
            w.Write(date); w.Write((ushort)moves.Count);
            foreach (var m in moves) { w.Write(m.x); w.Write(m.z); }
        });
        public static (int date, List<(byte x, byte z)> moves) ReadDailySubmit(byte[] b)
        {
            var r = Reader(b);
            int date = r.ReadInt32(); int n = Math.Min((int)r.ReadUInt16(), 200);
            var list = new List<(byte, byte)>(n);
            for (int i = 0; i < n; i++) list.Add((r.ReadByte(), r.ReadByte()));
            return (date, list);
        }

        public static byte[] Query(byte board, int date, string country) => Build(MsgQuery, w => { w.Write(board); w.Write(date); w.Write(Clean(country, 2).ToUpperInvariant()); });
        public static (byte board, int date, string country) ReadQuery(byte[] b) { var r = Reader(b); return (r.ReadByte(), r.ReadInt32(), Clean(r.ReadString(), 2)); }

        public static byte[] Board(byte board, IList<BoardEntry> entries) => Build(MsgBoard, w =>
        {
            w.Write(board); w.Write((byte)entries.Count);
            foreach (var e in entries) { w.Write(e.Rank); w.Write(e.Name ?? ""); w.Write(e.Country ?? ""); w.Write(e.Value); w.Write(e.Score); w.Write(e.IsYou); }
        });
        public static (byte board, List<BoardEntry> entries) ReadBoard(byte[] b)
        {
            var r = Reader(b);
            byte board = r.ReadByte(); int n = r.ReadByte();
            var list = new List<BoardEntry>(n);
            for (int i = 0; i < n; i++)
                list.Add(new BoardEntry { Rank = r.ReadInt32(), Name = r.ReadString(), Country = r.ReadString(), Value = r.ReadInt32(), Score = r.ReadInt32(), IsYou = r.ReadBoolean() });
            return (board, list);
        }

        /// <summary>Replays a daily solution exactly as the client played it. Returns (won, drops, score).</summary>
        public static (bool won, int drops, int score) VerifyDaily(int date, IList<(byte x, byte z)> moves)
        {
            var sim = new Simulation((uint)date, MatchConfig.ForLevel(Campaign.Daily(date)));
            foreach (var m in moves)
            {
                if (sim.Over) break;
                sim.Step(PlayerInput.Place(m.x, m.z), default);
            }
            return (sim.Winner == 0, sim.Players[0].Drops, sim.Players[0].Score);
        }


        // ---- ranked (Elo, monthly seasons) & private rooms ----
        public const byte MsgCreateRoom = 0x04, MsgJoinRoom = 0x05, MsgRoomCode = 0x06, MsgRating = 0x73;
        public const byte BoardRanked = 2;
        public const int StartRating = 1000;

        /// <summary>Server → client: your rating, rank this season and the season id (yyyyMM).</summary>
        public static byte[] Rating(int rating, int delta, int season) => Build(MsgRating, w => { w.Write(rating); w.Write(delta); w.Write(season); });
        public static (int rating, int delta, int season) ReadRating(byte[] b) { var r = Reader(b); return (r.ReadInt32(), r.ReadInt32(), r.ReadInt32()); }

        public static byte[] CreateRoom() => new[] { MsgCreateRoom };
        public static byte[] JoinRoom(string code) => Build(MsgJoinRoom, w => w.Write(Clean(code, 6)));
        public static string ReadJoinRoom(byte[] b) => Clean(Reader(b).ReadString(), 6);
        /// <summary>Server → client: the code of the room you created, or "" when a join code was not found.</summary>
        public static byte[] RoomCode(string code) => Build(MsgRoomCode, w => w.Write(code ?? ""));
        public static string ReadRoomCode(byte[] b) => Reader(b).ReadString();

        /// <summary>Standard Elo with K = 32. Returns the change for player A (B gets the negative).</summary>
        public static int EloDelta(int ratingA, int ratingB, bool aWon)
        {
            double expected = 1.0 / (1.0 + Math.Pow(10, (ratingB - ratingA) / 400.0));
            return (int)Math.Round(32 * ((aWon ? 1 : 0) - expected));
        }

        /// <summary>Tier index 0..5 (Bronze, Silver, Gold, Platinum, Diamond, Neon).</summary>
        public static int Tier(int rating) => rating < 900 ? 0 : rating < 1100 ? 1 : rating < 1300 ? 2 : rating < 1500 ? 3 : rating < 1700 ? 4 : 5;
        /// <summary>"host" or "host:port" → (host, port).</summary>
        public static (string host, int port) ParseAddress(string address)
        {
            address = (address ?? "").Trim();
            int i = address.LastIndexOf(':');
            if (i > 0 && int.TryParse(address.Substring(i + 1), out int p)) return (address.Substring(0, i), p);
            return (address, Port);
        }
    }
}
