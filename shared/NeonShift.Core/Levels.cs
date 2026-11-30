using System.Collections.Generic;

namespace NeonShift.Core
{
    /// <summary>A solo puzzle: preset board, scripted queue, and a goal (clear N rows within M drops).</summary>
    public sealed class LevelDef
    {
        public string Id = "";
        public int World = -1, Index;
        public readonly List<KeyValuePair<Int3, Chroma>> Cells = new List<KeyValuePair<Int3, Chroma>>();
        public Chroma[] Queue = new Chroma[0];
        public int GoalRows, MaxDrops, TimeMs = 60_000;
        public int PrismRate = 8, BombRate, MirrorRate;
        public string HintKey = "";

        public void Add(int x, int y, int z, Chroma c) => Cells.Add(new KeyValuePair<Int3, Chroma>(new Int3(x, y, z), c));

        /// <summary>1-3 stars from drops left.</summary>
        public int Stars(int dropsUsed)
        {
            int left = MaxDrops - dropsUsed;
            return left >= 2 ? 3 : left >= 1 ? 2 : 1;
        }
    }

    /// <summary>
    /// The colour-wheel campaign: 6 worlds x 10 levels, each world introducing one idea.
    /// Levels are generated deterministically from their id so they never change between builds.
    /// </summary>
    public static class Campaign
    {
        public const int Worlds = 6, LevelsPerWorld = 10;
        /// <summary>Clearing this level of a world opens the next world (kept at the 3rd level so old saves still unlock).</summary>
        public const int UnlockNextWorldAt = 2;

        public enum Kind { Mono, Prism, Ice, Bomb, Mirror, White }

        /// <summary>Colour of each world on the wheel.</summary>
        public static readonly Chroma[] WorldColor = { Chroma.Red, Chroma.Yellow, Chroma.Cyan, Chroma.Magenta, Chroma.Blue, Chroma.White };
        public static readonly string[] WorldKey = { "w_mono", "w_prism", "w_ice", "w_bomb", "w_mirror", "w_white" };

        public static LevelDef Get(int world, int index)
        {
            var kind = (Kind)world;
            int rows, fillers, slack; bool doubleGap;
            if (index < 3)
            {
                // original hand-tuned levels: unchanged so players keep their stars
                rows = index + 1;                       // 1..3 rows to clear
                doubleGap = index == 2 && world >= 2;   // last level of later worlds: rows need 2 drops
                fillers = index + world / 2; slack = world >= 4 ? 2 : 3;
            }
            else
            {
                // levels 4-10 ramp up: more rows, double gaps, more filler pieces, less slack
                rows = index == 3 ? 2 : 3;
                doubleGap = index >= 6 || index % 2 == 0;
                fillers = 2 + index / 2 + world / 2;
                slack = index >= 8 ? 1 : 2;
            }
            var lvl = Build($"w{world + 1}-{index + 1}", (uint)(7919 * (world + 1) + 104729 * (index + 1)) + NewLevelSalt(world, index),
                            new[] { kind, kind, kind }, rows, doubleGap, fillers, slack);
            lvl.World = world; lvl.Index = index;
            lvl.HintKey = "hint_" + kind.ToString().ToLowerInvariant();
            return lvl;
        }


        /// <summary>
        /// Seed offset for levels 4-10. Picked so that every level is solvable
        /// (CoreTests.EveryLevel_IsSolvable proves it); never change it or saved stars stop matching.
        /// </summary>
        static uint NewLevelSalt(int world, int index)
        {
            if (index < 3) return 0;
            if ((world == 0 && index == 9) || (world == 3 && index == 4)) return 0;
            return 31337;
        }
        /// <summary>One puzzle per calendar day (yyyymmdd), same for every player.</summary>
        public static LevelDef Daily(int yyyymmdd)
        {
            var rng = new XorShift((uint)yyyymmdd * 2654435761u + 1);
            var kinds = new Kind[3];
            for (int i = 0; i < 3; i++) kinds[i] = (Kind)(rng.Next() % 6);
            var lvl = Build("daily-" + yyyymmdd, (uint)yyyymmdd, kinds, 3, doubleGap: (rng.Next() & 1) == 0, fillers: 3, slack: 1);
            lvl.TimeMs = 90_000; lvl.HintKey = "hint_daily";
            return lvl;
        }

        /// <summary>Interactive tutorial steps: 0 drop, 1 chroma burst, 2 rotate, 3 prism burst.</summary>
        public static LevelDef Tutorial(int step)
        {
            var l = new LevelDef { Id = "tutorial-" + step, TimeMs = 600_000, PrismRate = 0 };
            switch (step)
            {
                case 0:
                    l.Queue = new[] { Chroma.Red, Chroma.Red, Chroma.Red, Chroma.Red };
                    l.HintKey = "tut_drop"; break;
                case 1:
                    for (int x = 0; x < Board.N; x++) if (x != 3) l.Add(x, 0, 2, Chroma.Red);
                    l.Queue = new[] { Chroma.Red, Chroma.Red };
                    l.GoalRows = 1; l.MaxDrops = 99; l.HintKey = "tut_row"; break;
                case 2:
                    l.Add(1, 0, 1, Chroma.Blue); l.Add(4, 0, 4, Chroma.Green); l.Add(1, 1, 1, Chroma.Red);
                    l.Queue = new[] { Chroma.Green, Chroma.Blue };
                    l.HintKey = "tut_rotate"; break;
                default:
                    Chroma[] row = { Chroma.Red, Chroma.Green, Chroma.Blue, Chroma.Red, Chroma.Green };
                    for (int x = 0; x < 5; x++) l.Add(x, 0, 3, row[x]);
                    l.Queue = new[] { Chroma.Blue, Chroma.Blue };
                    l.GoalRows = 1; l.MaxDrops = 99; l.HintKey = "tut_prism"; break;
            }
            return l;
        }

        // ------------------------------------------------------------------
        // Every target row sits on z = 0, 2 or 4 so rows along Z never fill by accident.
        // Mirror/White rows stand on a "dead" support row at y = 0 and live at y = 1.
        static LevelDef Build(string id, uint seed, Kind[] kinds, int rows, bool doubleGap, int fillers, int slack)
        {
            var rng = new XorShift(seed | 1);
            var lvl = new LevelDef { Id = id, GoalRows = rows };
            var needed = new List<Chroma>();
            Chroma[] prim = { Chroma.Red, Chroma.Green, Chroma.Blue };

            for (int r = 0; r < rows; r++)
            {
                int z = r * 2;
                var kind = kinds[r % kinds.Length];
                var c = prim[rng.Next() % 3];
                var other = prim[((int)(rng.Next() % 2) + 1 + System.Array.IndexOf(prim, c)) % 3];
                var third = (Chroma)(7 & ~(int)c & ~(int)other);
                int gap = (int)(rng.Next() % Board.N);
                int gap2 = doubleGap ? (gap + 2 + (int)(rng.Next() % 3)) % Board.N : -1;
                int y = kind == Kind.Mirror || kind == Kind.White ? 1 : 0;

                for (int x = 0; x < Board.N; x++)
                {
                    if (y == 1)
                    {
                        // support row: alternating two colours never clears (not one colour, not RGB)
                        lvl.Add(x, 0, z, kind == Kind.Mirror ? (x % 2 == gap % 2 ? c : other) : (x % 2 == 0 ? Chroma.Static : other));
                    }
                    if (x == gap || x == gap2) continue;
                    Chroma cell;
                    switch (kind)
                    {
                        case Kind.Prism: cell = x % 2 == 0 ? c : other; break;              // needs the third colour / prism
                        case Kind.Ice: cell = c | ((x == (gap + 3) % Board.N) ? Chroma.Ice : 0); break;
                        case Kind.White: cell = x % 3 == 0 ? Chroma.Static : (x % 3 == 1 ? c : other); break;
                        default: cell = c; break;
                    }
                    lvl.Add(x, y, z, cell);
                }

                Chroma need;
                switch (kind)
                {
                    case Kind.Prism: need = (r % 2 == 0) ? Chroma.Prism : third; break;
                    case Kind.White: need = third; break;
                    case Kind.Bomb: need = c | Chroma.Bomb; break;
                    case Kind.Mirror: need = Chroma.Mirror; break;
                    default: need = c; break;
                }
                needed.Add(need);
                if (doubleGap) needed.Add(kind == Kind.Bomb || kind == Kind.Mirror ? c : kind == Kind.White ? Chroma.Prism : need == Chroma.Prism ? third : need);
            }

            // White rows need all three colours present: make sure the gap colour completes R+G+B
            // Bomb levels: add some junk next to target rows so the blast has something to destroy.
            foreach (var k in kinds)
                if (k == Kind.Bomb)
                    for (int x = 0; x < Board.N; x += 2) lvl.Add(x, 0, 1, Chroma.Static);

            // interleave needed pieces with filler pieces (fillers can go on the free odd rows)
            var queue = new List<Chroma>();
            int f = fillers;
            foreach (var need in needed)
            {
                if (f > 0 && (rng.Next() & 1) == 0) { queue.Add(prim[rng.Next() % 3]); f--; }
                queue.Add(need);
            }
            while (f-- > 0) queue.Insert((int)(rng.Next() % (uint)(queue.Count + 1)), prim[rng.Next() % 3]);
            lvl.Queue = queue.ToArray();
            lvl.MaxDrops = queue.Count + slack;
            lvl.PrismRate = 10;
            return lvl;
        }
    }
}
