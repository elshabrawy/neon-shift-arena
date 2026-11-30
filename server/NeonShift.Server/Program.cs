using System.Text.Json;
using LiteNetLib;
using NeonShift.Core;
using NeonShift.Protocol;

// Neon Shift server
// - pairs players into 1v1 rooms and relays lockstep inputs
// - simulates every room itself, so recorded wins can be trusted
// - verifies Daily Puzzle results by replaying the submitted moves
// - serves World / per-country leaderboards (persisted to data/leaderboard.json)
var dataDir = Environment.GetEnvironmentVariable("NEONSHIFT_DATA") ?? Path.Combine(AppContext.BaseDirectory, "data");
int port = int.TryParse(Environment.GetEnvironmentVariable("NEONSHIFT_PORT"), out var p) ? p : Lockstep.Port;
var board = new LeaderboardStore(Path.Combine(dataDir, "leaderboard.json"));

var listener = new EventBasedNetListener();
var server = new NetManager(listener) { AutoRecycle = true, DisconnectTimeout = 8000 };
var players = new Dictionary<NetPeer, PlayerInfo>();
var waiting = new List<NetPeer>();
var rooms = new Dictionary<NetPeer, Room>();
var privateRooms = new Dictionary<string, NetPeer>();   // 4-digit code -> host waiting for a friend
var rng = new Random();

listener.ConnectionRequestEvent += req => { if (server.ConnectedPeersCount < 2000) req.AcceptIfKey(Lockstep.ConnectKey); else req.Reject(); };

listener.PeerDisconnectedEvent += (peer, info) =>
{
    waiting.Remove(peer);
    foreach (var kv in privateRooms.Where(kv => kv.Value == peer).ToList()) privateRooms.Remove(kv.Key);
    if (rooms.TryGetValue(peer, out var room)) room.Forfeit(peer);
    players.Remove(peer);
};

listener.NetworkReceiveEvent += (peer, reader, _, _) =>
{
    var data = reader.GetRemainingBytes();
    if (data.Length == 0) return;
    try
    {
        switch (data[0])
        {
            case Lockstep.MsgHello:
                var info = Lockstep.ReadHello(data);
                if (string.IsNullOrEmpty(info.Id)) { peer.Disconnect(); return; }
                if (string.IsNullOrEmpty(info.Name)) info.Name = "Player";
                players[peer] = info;
                SendRating(peer, 0);
                break;

            case Lockstep.MsgFindMatch:
                if (!players.ContainsKey(peer) || rooms.ContainsKey(peer) || waiting.Contains(peer)) return;
                // closest rating first, so new players meet new players
                int myRating = board.RatingOf(players[peer].Id);
                var rival = waiting.Where(w => players[w].Id != players[peer].Id)
                                   .OrderBy(w => Math.Abs(board.RatingOf(players[w].Id) - myRating)).FirstOrDefault();
                if (rival == null) { waiting.Add(peer); return; }
                waiting.Remove(rival);
                var r = new Room(rival, peer, (uint)rng.Next(1, int.MaxValue), players[rival], players[peer], OnRoomEnd);
                rooms[rival] = r; rooms[peer] = r;
                r.Begin();
                Log($"match {players[rival].Name} vs {players[peer].Name} (seed {r.Seed})");
                break;

            case Lockstep.MsgCreateRoom:
            {
                if (!players.ContainsKey(peer) || rooms.ContainsKey(peer)) return;
                waiting.Remove(peer);
                foreach (var kv in privateRooms.Where(kv => kv.Value == peer).ToList()) privateRooms.Remove(kv.Key);
                string code;
                do code = rng.Next(1000, 10000).ToString(); while (privateRooms.ContainsKey(code));
                privateRooms[code] = peer;
                peer.Send(Lockstep.RoomCode(code), DeliveryMethod.ReliableOrdered);
                break;
            }

            case Lockstep.MsgJoinRoom:
            {
                if (!players.ContainsKey(peer) || rooms.ContainsKey(peer)) return;
                var code = Lockstep.ReadJoinRoom(data);
                if (!privateRooms.TryGetValue(code, out var host) || host == peer || !players.ContainsKey(host))
                {
                    peer.Send(Lockstep.RoomCode(""), DeliveryMethod.ReliableOrdered);
                    return;
                }
                privateRooms.Remove(code);
                waiting.Remove(peer);
                var pr = new Room(host, peer, (uint)rng.Next(1, int.MaxValue), players[host], players[peer], OnRoomEnd) { Ranked = false };
                rooms[host] = pr; rooms[peer] = pr;
                pr.Begin();
                Log($"private room {code}: {players[host].Name} vs {players[peer].Name}");
                break;
            }

            case Lockstep.MsgInput:
                if (rooms.TryGetValue(peer, out var room)) room.OnInput(peer, data);
                break;

            case Lockstep.MsgEmote:
                if (rooms.TryGetValue(peer, out var er)) er.Other(peer).Send(data, DeliveryMethod.ReliableOrdered);
                break;

            case Lockstep.MsgLeft:
                if (rooms.TryGetValue(peer, out var lr)) lr.Forfeit(peer);
                break;

            case Lockstep.MsgDailySubmit:
            {
                if (!players.TryGetValue(peer, out var who)) return;
                var (date, moves) = Lockstep.ReadDailySubmit(data);
                int today = int.Parse(DateTime.UtcNow.ToString("yyyyMMdd"));
                if (Math.Abs(date - today) > 1) return;            // only today's (±1 day for time zones)
                var (won, drops, score) = Lockstep.VerifyDaily(date, moves);
                if (won) { board.SubmitDaily(date, who, drops, score); Log($"daily {date}: {who.Name} solved in {drops}"); }
                SendBoard(peer, Lockstep.BoardDaily, date, "");
                break;
            }

            case Lockstep.MsgQuery:
            {
                var (kind, date, country) = Lockstep.ReadQuery(data);
                SendBoard(peer, kind, date, country);
                break;
            }
        }
    }
    catch (Exception ex) { Log($"bad packet from {peer}: {ex.Message}"); }
};

void SendBoard(NetPeer peer, byte kind, int date, string country)
{
    players.TryGetValue(peer, out var who);
    var entries = kind == Lockstep.BoardDaily ? board.TopDaily(date, country, who.Id)
                : kind == Lockstep.BoardRanked ? board.TopRated(country, who.Id)
                : board.TopWins(country, who.Id);
    peer.Send(Lockstep.Board(kind, entries), DeliveryMethod.ReliableOrdered);
}

void SendRating(NetPeer peer, int delta)
{
    if (!players.TryGetValue(peer, out var who)) return;
    peer.Send(Lockstep.Rating(board.RatingOf(who.Id), delta, board.Season), DeliveryMethod.ReliableOrdered);
}

void OnRoomEnd(Room r, int winner)
{
    rooms.Remove(r.A); rooms.Remove(r.B);
    if (winner < 0) return;
    var w = winner == 0 ? r.InfoA : r.InfoB;
    board.AddWin(w);
    if (r.Ranked)
    {
        var (da, db) = board.ApplyElo(r.InfoA, r.InfoB, winner == 0);
        SendRating(r.A, da); SendRating(r.B, db);
    }
    Log($"room over: {w.Name} wins");
}

static void Log(string s) => Console.WriteLine($"{DateTime.Now:HH:mm:ss} {s}");

server.Start(port);
Log($"Neon Shift server on UDP {port} · data: {dataDir}");
while (true)
{
    server.PollEvents();
    board.FlushIfDirty();
    Thread.Sleep(2);
}

// =====================================================================

sealed class Room
{
    public readonly NetPeer A, B;
    public readonly uint Seed;
    public readonly PlayerInfo InfoA, InfoB;
    /// <summary>Public matchmaking games change Elo; private friend rooms don't.</summary>
    public bool Ranked = true;
    readonly Simulation _sim;
    readonly Dictionary<int, PlayerInput>[] _inputs = { new(), new() };
    readonly Action<Room, int> _onEnd;
    bool _ended;

    public Room(NetPeer a, NetPeer b, uint seed, PlayerInfo ia, PlayerInfo ib, Action<Room, int> onEnd)
    {
        A = a; B = b; Seed = seed; InfoA = ia; InfoB = ib; _onEnd = onEnd;
        _sim = new Simulation(seed);
    }

    public NetPeer Other(NetPeer p) => p == A ? B : A;

    public void Begin()
    {
        A.Send(Lockstep.Start(Seed, 0, InfoA.Signature, InfoB.Signature, InfoA.Name, InfoB.Name), DeliveryMethod.ReliableOrdered);
        B.Send(Lockstep.Start(Seed, 1, InfoA.Signature, InfoB.Signature, InfoA.Name, InfoB.Name), DeliveryMethod.ReliableOrdered);
    }

    public void OnInput(NetPeer from, byte[] data)
    {
        Other(from).Send(data, DeliveryMethod.ReliableOrdered);
        if (_ended) return;
        var (tick, input) = Lockstep.ReadInput(data);
        int idx = from == A ? 0 : 1;
        if (tick <= _sim.Tick || tick > _sim.Tick + 600) return;
        _inputs[idx][tick] = input;
        // advance the authoritative copy whenever both players' inputs for the next tick are known
        while (!_sim.Over)
        {
            int next = _sim.Tick + 1;
            if (!_inputs[0].TryGetValue(next, out var i0) || !_inputs[1].TryGetValue(next, out var i1)) break;
            _inputs[0].Remove(next); _inputs[1].Remove(next);
            _sim.Step(i0, i1);
        }
        if (_sim.Over) End(_sim.Winner);
    }

    public void Forfeit(NetPeer leaver)
    {
        if (_ended) return;
        Other(leaver).Send(Lockstep.Left(), DeliveryMethod.ReliableOrdered);
        // only count a forfeit once the match has really started (5 s in)
        End(_sim.Tick > 150 ? (leaver == A ? 1 : 0) : -1);
    }

    void End(int winner) { if (_ended) return; _ended = true; _onEnd(this, winner); }
}

sealed class LeaderboardStore
{
    public sealed class Row { public string Id = ""; public string Name = ""; public string Country = ""; public int Value; public int Score; public long Updated; }
    public sealed class Data
    {
        public Dictionary<string, Dictionary<string, Row>> Daily { get; set; } = new();
        public Dictionary<string, Row> Wins { get; set; } = new();
        /// <summary>Elo per player for the current season (Value = rating).</summary>
        public Dictionary<string, Row> Rated { get; set; } = new();
        public int Season { get; set; }
        /// <summary>Top 10 of each finished season, kept for a hall of fame.</summary>
        public Dictionary<string, List<Row>> PastSeasons { get; set; } = new();
    }

    readonly string _path;
    readonly Data _d;
    bool _dirty; DateTime _lastFlush = DateTime.MinValue;
    static readonly JsonSerializerOptions Json = new() { WriteIndented = false, IncludeFields = true };

    public LeaderboardStore(string path)
    {
        _path = path;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _d = File.Exists(path) ? JsonSerializer.Deserialize<Data>(File.ReadAllText(path), Json) ?? new Data() : new Data();
    }

    public void SubmitDaily(int date, PlayerInfo p, int drops, int score)
    {
        var key = date.ToString();
        if (!_d.Daily.TryGetValue(key, out var day)) _d.Daily[key] = day = new();
        if (day.TryGetValue(p.Id, out var row) && (row.Value < drops || (row.Value == drops && row.Score >= score))) { row.Name = p.Name; return; }
        day[p.Id] = new Row { Id = p.Id, Name = p.Name, Country = p.Country, Value = drops, Score = score, Updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
        // keep only the last 14 days
        foreach (var old in _d.Daily.Keys.OrderByDescending(k => k).Skip(14).ToList()) _d.Daily.Remove(old);
        _dirty = true;
    }

    public void AddWin(PlayerInfo p)
    {
        if (!_d.Wins.TryGetValue(p.Id, out var row)) _d.Wins[p.Id] = row = new Row { Id = p.Id };
        row.Name = p.Name; row.Country = p.Country; row.Value++; row.Updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        _dirty = true;
    }

    public List<BoardEntry> TopDaily(int date, string country, string you) =>
        Top(_d.Daily.TryGetValue(date.ToString(), out var day) ? day.Values : Enumerable.Empty<Row>(), country, you,
            rows => rows.OrderBy(r => r.Value).ThenByDescending(r => r.Score).ThenBy(r => r.Updated));

    public List<BoardEntry> TopWins(string country, string you) =>
        Top(_d.Wins.Values, country, you, rows => rows.OrderByDescending(r => r.Value).ThenBy(r => r.Updated));

    static List<BoardEntry> Top(IEnumerable<Row> rows, string country, string you, Func<IEnumerable<Row>, IOrderedEnumerable<Row>> order)
    {
        var filtered = string.IsNullOrEmpty(country) ? rows : rows.Where(r => r.Country == country);
        var ranked = order(filtered).Select((r, i) => new BoardEntry
        {
            Rank = i + 1, Name = r.Name, Country = r.Country, Value = r.Value, Score = r.Score, IsYou = r.Id == you,
        }).ToList();
        var top = ranked.Take(10).ToList();
        var me = ranked.FirstOrDefault(e => e.IsYou);
        if (me.IsYou && me.Rank > 10) top.Add(me);
        return top;
    }


    // ---- ranked: Elo with monthly seasons ----
    static int CurrentSeason => int.Parse(DateTime.UtcNow.ToString("yyyyMM"));

    public int Season { get { RollSeason(); return _d.Season; } }

    /// <summary>On a new month: archive the top 10, then pull everyone halfway back to the start rating.</summary>
    void RollSeason()
    {
        int now = CurrentSeason;
        if (_d.Season == now) return;
        if (_d.Season != 0 && _d.Rated.Count > 0)
            _d.PastSeasons[_d.Season.ToString()] = _d.Rated.Values.OrderByDescending(r => r.Value).Take(10)
                .Select(r => new Row { Id = r.Id, Name = r.Name, Country = r.Country, Value = r.Value, Updated = r.Updated }).ToList();
        foreach (var r in _d.Rated.Values) r.Value = (r.Value + Lockstep.StartRating) / 2;
        _d.Season = now;
        _dirty = true;
    }

    public int RatingOf(string id) { RollSeason(); return _d.Rated.TryGetValue(id, out var r) ? r.Value : Lockstep.StartRating; }

    public (int deltaA, int deltaB) ApplyElo(PlayerInfo a, PlayerInfo b, bool aWon)
    {
        RollSeason();
        Row Get(PlayerInfo p)
        {
            if (!_d.Rated.TryGetValue(p.Id, out var row)) _d.Rated[p.Id] = row = new Row { Id = p.Id, Value = Lockstep.StartRating };
            row.Name = p.Name; row.Country = p.Country; row.Updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return row;
        }
        var ra = Get(a); var rb = Get(b);
        int d = Lockstep.EloDelta(ra.Value, rb.Value, aWon);
        ra.Value += d; rb.Value -= d;
        _dirty = true;
        return (d, -d);
    }

    public List<BoardEntry> TopRated(string country, string you)
    {
        RollSeason();
        return Top(_d.Rated.Values, country, you, rows => rows.OrderByDescending(r => r.Value).ThenBy(r => r.Updated));
    }
    public void FlushIfDirty()
    {
        if (!_dirty || (DateTime.UtcNow - _lastFlush).TotalSeconds < 2) return;
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_d, Json));
        File.Move(tmp, _path, overwrite: true);
        _dirty = false; _lastFlush = DateTime.UtcNow;
    }
}
