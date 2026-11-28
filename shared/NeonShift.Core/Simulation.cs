using System;
using System.Collections.Generic;

namespace NeonShift.Core
{
    public enum ActionType : byte { None, Place, LensLeft, LensRight, Shield, Overdrive }

    public struct PlayerInput
    {
        public ActionType Action;
        public byte X, Z;
        public static PlayerInput Place(int x, int z) => new PlayerInput { Action = ActionType.Place, X = (byte)x, Z = (byte)z };
        public static PlayerInput Of(ActionType a) => new PlayerInput { Action = a };
    }

    public enum EffectKind : byte { Static, Fog, ForcedShift, Paint }

    public sealed class Effect
    {
        public EffectKind Kind;
        public int ApplyTick, Target;
        public uint Param;
        public Chroma[,] Map;
    }

    public enum EventKind : byte
    {
        Placed, Clear, LensShift, LensCooling, Incoming, StaticHit, Fog, ForcedShift, Painted, PaintCombo,
        ShieldUp, ShieldBlocked, Overdrive, SuddenDeath, BoardFull, GameOver
    }

    /// <summary>Things the view layer reacts to (sound, VFX, toasts). Never affects simulation.</summary>
    public struct MatchEvent
    {
        public EventKind Kind;
        public int Player;
        public int A, B;      // Placed: y,color | Clear: rows,white | LensShift: dir | Painted: cells | GameOver: winner
        public bool OnBeat;
        public ClearResult Clear;
        public Int3 Pos;
    }

    public sealed class MatchConfig
    {
        public bool Solo;                    // campaign / daily / tutorial: no rival, no attacks
        public int StartTimeMs = 60_000;
        public int SuddenDeathAtMs = 45_000; // match time when Sudden Death starts (-1 = never)
        public LevelDef Level;
        public static MatchConfig Versus() => new MatchConfig();
        public static MatchConfig ForLevel(LevelDef l) =>
            new MatchConfig { Solo = true, StartTimeMs = l.TimeMs, SuddenDeathAtMs = -1, Level = l };
    }

    public sealed class PlayerState
    {
        public readonly VoxelGrid Grid = new VoxelGrid(Board.N);
        public int Lens;                 // 0..3
        public int TimeMs;
        public int Score, Combo, Heat, Rows, Drops, BestClear;
        public int LastClearTick = -9999, OverdriveUntil = -1, LensCooldownUntil;
        public bool Shield;
        public readonly Chroma[] Queue = new Chroma[3];
        public int ScriptIndex;          // position in a level's scripted queue
        public bool InOverdrive(int tick) => tick < OverdriveUntil;
    }

    /// <summary>Authoritative, deterministic match. Same code runs in Unity, the server and tests.</summary>
    public sealed class Simulation
    {
        public const int TickRate = 30, MsPerTick = 1000 / TickRate;
        public const int EffectDelayTicks = 8;      // ~260 ms telegraph
        public const int LensCooldownTicks = 90;    // 3 s
        public const int BeatTicks = 15;            // 120 BPM
        public const int OverdriveTicks = 6 * TickRate;
        public const int ShieldCostMs = 5000;
        public const int PaintComboCells = 4;

        public readonly MatchConfig Config;
        public readonly PlayerState[] Players = { new PlayerState(), new PlayerState() };
        public readonly List<Effect> Pending = new List<Effect>();
        public readonly List<MatchEvent> Events = new List<MatchEvent>();
        public readonly XorShift Rng;
        public int Tick;
        public int Winner = -1;
        public bool Over => Winner >= 0;
        public int SuddenDeathTick => Config.SuddenDeathAtMs < 0 ? int.MaxValue : Config.SuddenDeathAtMs * TickRate / 1000;
        public bool SuddenDeath => Tick >= SuddenDeathTick;

        public Simulation(uint seed, MatchConfig config = null)
        {
            Config = config ?? MatchConfig.Versus();
            Rng = new XorShift(seed);
            var lvl = Config.Level;
            if (lvl != null) foreach (var kv in lvl.Cells) Players[0].Grid.Set(kv.Key, kv.Value);
            for (int p = 0; p < 2; p++)
            {
                Players[p].TimeMs = Config.StartTimeMs;
                for (int i = 0; i < 3; i++) Players[p].Queue[i] = NextPiece(p);
            }
        }

        Chroma NextPiece(int p)
        {
            var ps = Players[p];
            var lvl = Config.Level;
            if (p == 0 && lvl != null && ps.ScriptIndex < lvl.Queue.Length) return lvl.Queue[ps.ScriptIndex++];
            int prism = lvl?.PrismRate ?? 8, bomb = lvl?.BombRate ?? 3, mirror = lvl?.MirrorRate ?? 3;
            uint r = Rng.Next() % 100;
            if (r < prism) return Chroma.Prism;
            if (r < prism + mirror) return Chroma.Mirror;
            var c = (Chroma)(1 << (int)(Rng.Next() % 3));
            return r < prism + mirror + bomb ? c | Chroma.Bomb : c;
        }

        public static bool IsOnBeat(int tick) { int m = tick % BeatTicks; return m <= 3 || m >= BeatTicks - 3; }

        public void Step(PlayerInput p0, PlayerInput p1)
        {
            Events.Clear();
            if (Over) return;
            Tick++;
            if (Tick == SuddenDeathTick)
                Events.Add(new MatchEvent { Kind = EventKind.SuddenDeath });

            Apply(0, p0);
            if (!Config.Solo) Apply(1, p1);
            ResolveEffects();
            int drain = SuddenDeath ? MsPerTick * 2 : MsPerTick;
            Players[0].TimeMs -= drain;
            if (!Config.Solo) Players[1].TimeMs -= drain;
            CheckEnd();
        }

        void End(int winner) { Winner = winner; Events.Add(new MatchEvent { Kind = EventKind.GameOver, A = winner }); }

        void CheckEnd()
        {
            if (Over) return;
            var me = Players[0];
            if (Config.Solo)
            {
                var l = Config.Level;
                if (l != null && l.GoalRows > 0 && me.Rows >= l.GoalRows) End(0);
                else if (me.TimeMs <= 0 || Board.IsFull(me.Grid)) End(1);
                else if (l != null && l.MaxDrops > 0 && me.Drops >= l.MaxDrops) End(1);
                return;
            }
            bool f0 = Board.IsFull(Players[0].Grid), f1 = Board.IsFull(Players[1].Grid);
            if (f0 || f1)
            {
                if (f0) Events.Add(new MatchEvent { Kind = EventKind.BoardFull, Player = 0 });
                if (f1) Events.Add(new MatchEvent { Kind = EventKind.BoardFull, Player = 1 });
                End(f0 && f1 ? (Players[0].Score >= Players[1].Score ? 0 : 1) : f0 ? 1 : 0);
                return;
            }
            bool d0 = Players[0].TimeMs <= 0, d1 = Players[1].TimeMs <= 0;
            if (d0 || d1) End(d0 && d1 ? (Players[0].Score >= Players[1].Score ? 0 : 1) : d0 ? 1 : 0);
        }

        void Apply(int p, PlayerInput input)
        {
            var me = Players[p];
            switch (input.Action)
            {
                case ActionType.Place: Place(p, input.X, input.Z); break;
                case ActionType.LensLeft: Lens(p, 1); break;
                case ActionType.LensRight: Lens(p, -1); break;
                case ActionType.Shield:
                    if (Config.Solo) break;
                    if (!me.Shield && me.TimeMs > ShieldCostMs + 1000)
                    {
                        me.Shield = true; me.TimeMs -= ShieldCostMs;
                        Events.Add(new MatchEvent { Kind = EventKind.ShieldUp, Player = p });
                    }
                    break;
                case ActionType.Overdrive:
                    if (me.Heat >= 100)
                    {
                        me.Heat = 0; me.OverdriveUntil = Tick + OverdriveTicks;
                        Events.Add(new MatchEvent { Kind = EventKind.Overdrive, Player = p });
                    }
                    break;
            }
        }

        void Place(int p, int x, int z)
        {
            var me = Players[p];
            int y = Board.Land(me.Grid, x, z, me.Queue[0], out var landed);
            if (y < 0) return;
            me.Queue[0] = me.Queue[1]; me.Queue[1] = me.Queue[2]; me.Queue[2] = NextPiece(p);
            me.Drops++;
            Events.Add(new MatchEvent { Kind = EventKind.Placed, Player = p, A = y, B = (int)landed, Pos = new Int3(x, y, z) });

            var r = Board.ResolveClears(me.Grid);
            if (r.Rows == 0) return;

            me.Combo = Tick - me.LastClearTick <= TickRate * 2 ? me.Combo + 1 : 1;
            me.LastClearTick = Tick;
            me.Rows += r.Rows;
            bool beat = IsOnBeat(Tick);
            int mult = (1 + me.Combo / 2) * r.Chain;
            if (beat) mult *= 2;
            if (me.InOverdrive(Tick)) mult *= 2;
            if (SuddenDeath) mult *= 2;

            int gained = (r.Rows * 100 + r.Bombs * 50) * mult;
            me.Score += gained;
            me.BestClear = Math.Max(me.BestClear, gained);
            me.TimeMs += r.Rows * 3000 + r.WhiteRows * 2000;
            me.Heat = Math.Min(100, me.Heat + r.Rows * 15 + r.Bombs * 10);
            Events.Add(new MatchEvent { Kind = EventKind.Clear, Player = p, A = r.Rows, B = r.WhiteRows, OnBeat = beat, Clear = r });

            if (Config.Solo) return;
            int opp = 1 - p;
            for (int i = 0; i < r.Rows; i++) Schedule(EffectKind.Static, opp, Rng.Next(), null);
            if (me.Combo >= 2) Schedule(EffectKind.Fog, opp, 0, null);
            if (r.WhiteRows > 0) Schedule(EffectKind.ForcedShift, opp, Rng.Next(), null);
        }

        void Lens(int p, int dir)
        {
            var me = Players[p];
            if (Tick < me.LensCooldownUntil) { Events.Add(new MatchEvent { Kind = EventKind.LensCooling, Player = p }); return; }
            me.Lens = (me.Lens + dir + 4) & 3;
            me.LensCooldownUntil = Tick + (Config.Solo ? 10 : LensCooldownTicks);
            Events.Add(new MatchEvent { Kind = EventKind.LensShift, Player = p, A = dir });
            if (!Config.Solo) Schedule(EffectKind.Paint, 1 - p, 0, Projector.Project(me.Grid, (Lens)me.Lens));
        }

        void Schedule(EffectKind k, int target, uint param, Chroma[,] map)
        {
            Pending.Add(new Effect { Kind = k, Target = target, ApplyTick = Tick + EffectDelayTicks, Param = param, Map = map });
            Events.Add(new MatchEvent { Kind = EventKind.Incoming, Player = target, A = (int)k });
        }

        void ResolveEffects()
        {
            for (int i = 0; i < Pending.Count; i++)
            {
                var e = Pending[i];
                if (e.ApplyTick > Tick) continue;
                Pending.RemoveAt(i--);
                var t = Players[e.Target];
                if (t.Shield && e.Kind != EffectKind.Paint)
                {
                    t.Shield = false;
                    Events.Add(new MatchEvent { Kind = EventKind.ShieldBlocked, Player = e.Target });
                    continue;
                }
                switch (e.Kind)
                {
                    case EffectKind.Static:
                        for (int k = 0; k < 20; k++)
                        {
                            uint r = e.Param + (uint)k * 7919u;
                            int x = (int)(r % Board.N), z = (int)(r / Board.N % Board.N);
                            int y = Board.DropHeight(t.Grid, x, z);
                            if (y < 0) continue;
                            t.Grid.Set(new Int3(x, y, z), Chroma.Static);
                            break;
                        }
                        Events.Add(new MatchEvent { Kind = EventKind.StaticHit, Player = e.Target });
                        break;
                    case EffectKind.Fog:
                        Events.Add(new MatchEvent { Kind = EventKind.Fog, Player = e.Target });
                        break;
                    case EffectKind.ForcedShift:
                        int dir = (e.Param & 1) == 0 ? 1 : -1;
                        t.Lens = (t.Lens + dir + 4) & 3;
                        Events.Add(new MatchEvent { Kind = EventKind.ForcedShift, Player = e.Target, A = dir });
                        break;
                    case EffectKind.Paint:
                        int n = Board.Paint(t.Grid, e.Map);
                        Events.Add(new MatchEvent { Kind = EventKind.Painted, Player = e.Target, A = n });
                        if (n >= PaintComboCells)
                        {
                            var attacker = Players[1 - e.Target];
                            int bonus = n * 25 * (SuddenDeath ? 2 : 1);
                            attacker.Score += bonus;
                            attacker.Heat = Math.Min(100, attacker.Heat + 10);
                            Events.Add(new MatchEvent { Kind = EventKind.PaintCombo, Player = 1 - e.Target, A = n, B = bonus });
                        }
                        break;
                }
            }
        }

        public ulong StateHash() => Players[0].Grid.Hash() * 31 + Players[1].Grid.Hash() + (ulong)Tick;
    }

    public sealed class XorShift
    {
        private uint _s;
        public XorShift(uint seed) { _s = seed == 0 ? 0x9E3779B9u : seed; }
        public uint Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s; }
    }
}
