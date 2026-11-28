using System.Collections.Generic;

namespace NeonShift.Core
{
    public struct ClearResult
    {
        public int Rows;        // rows cleared (all cascades)
        public int WhiteRows;   // rows cleared by a red+green+blue mix
        public int Chain;       // cascade depth
        public int Bombs;       // bombs detonated
        public int Thawed;      // ice blocks melted (stay on the board)
        public List<int> Cells; // indices of removed cells (for VFX)
        public List<Chroma> CellColors;
    }

    /// <summary>Gravity board rules shared by client, server and bots. Integer-only and deterministic.</summary>
    public static class Board
    {
        public const int N = 6;

        public static int Index(Int3 p, int n) => p.X + n * (p.Y + n * p.Z);
        public static Int3 Pos(int i, int n) => new Int3(i % n, i / n % n, i / (n * n));

        public static int DropHeight(VoxelGrid g, int x, int z)
        {
            for (int y = 0; y < g.Size; y++) if (g.Get(new Int3(x, y, z)) == Chroma.None) return y;
            return -1;
        }

        public static int ColumnHeight(VoxelGrid g, int x, int z)
        {
            int h = DropHeight(g, x, z);
            return h < 0 ? g.Size : h;
        }

        /// <summary>
        /// Drops a piece into column (x,z). Mirror pieces copy the colour below (Prism on the floor or on junk).
        /// Returns the landing height, or -1 if the column is full.
        /// </summary>
        public static int Land(VoxelGrid g, int x, int z, Chroma piece, out Chroma landed)
        {
            landed = Chroma.None;
            if (x < 0 || z < 0 || x >= g.Size || z >= g.Size) return -1;
            int y = DropHeight(g, x, z);
            if (y < 0) return -1;
            if (piece == Chroma.Mirror)
            {
                var below = y > 0 ? (Chroma)((byte)g.Get(new Int3(x, y - 1, z)) & 7) : Chroma.None;
                piece = below != Chroma.None ? below : Chroma.Prism;
            }
            g.Set(new Int3(x, y, z), piece);
            landed = piece;
            return y;
        }

        public static bool IsFull(VoxelGrid g)
        {
            for (int x = 0; x < g.Size; x++)
            for (int z = 0; z < g.Size; z++)
                if (DropHeight(g, x, z) >= 0) return false;
            return true;
        }

        public static void Collapse(VoxelGrid g)
        {
            int n = g.Size;
            for (int x = 0; x < n; x++)
            for (int z = 0; z < n; z++)
            {
                int w = 0;
                for (int y = 0; y < n; y++)
                {
                    var c = g.Get(new Int3(x, y, z));
                    if (c == Chroma.None) continue;
                    g.Set(new Int3(x, y, z), Chroma.None);
                    g.Set(new Int3(x, w++, z), c);
                }
            }
        }

        static int Pop3(int m) => (m & 1) + ((m >> 1) & 1) + ((m >> 2) & 1);

        /// <summary>
        /// Full rows along X or Z clear when they are one colour (no Static),
        /// or when their colours + Prism wildcards cover red, green and blue (also clears Static).
        /// Bombs blast neighbours; Ice melts instead of clearing. Cascades until stable.
        /// </summary>
        public static ClearResult ResolveClears(VoxelGrid g)
        {
            var res = new ClearResult { Cells = new List<int>(), CellColors = new List<Chroma>() };
            int n = g.Size;
            var mark = new HashSet<int>();
            var thawed = new HashSet<int>();   // melted this call: their rows can't re-clear instantly
            var row = new Int3[n];
            var stack = new Stack<int>();

            while (true)
            {
                mark.Clear();
                int rows = 0, white = 0;
                for (int y = 0; y < n; y++)
                for (int a = 0; a < n; a++)
                for (int dir = 0; dir < 2; dir++)
                {
                    for (int b = 0; b < n; b++) row[b] = dir == 0 ? new Int3(b, y, a) : new Int3(a, y, b);
                    int m = 0, prism = 0, stat = 0; Chroma first = Chroma.None; bool full = true, same = true;
                    foreach (var p in row)
                    {
                        var raw = g.Get(p);
                        if (raw == Chroma.None || thawed.Contains(Index(p, n))) { full = false; break; }
                        var c = ChromaRules.Base(raw);
                        if (c == Chroma.Static) { stat++; continue; }
                        if (c == Chroma.Prism) { prism++; continue; }
                        if (first == Chroma.None) first = c; else if (c != first) same = false;
                        m |= (int)c;
                    }
                    if (!full) continue;
                    bool isWhite = Pop3(m) >= 1 && Pop3(m) + prism >= 3;
                    if ((same && stat == 0 && first != Chroma.None) || isWhite)
                    {
                        rows++;
                        if (!same || stat > 0) white++;
                        foreach (var p in row) mark.Add(Index(p, n));
                    }
                }
                if (rows == 0) break;

                // bombs: blast the 3x3x3 neighbourhood, chaining into other bombs
                foreach (var i in mark) if (ChromaRules.IsBomb(g.Get(Pos(i, n)))) stack.Push(i);
                var blasted = new HashSet<int>();
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    if (!blasted.Add(i)) continue;
                    res.Bombs++;
                    var c = Pos(i, n);
                    for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        var q = c + new Int3(dx, dy, dz);
                        if (!g.InBounds(q) || g.Get(q) == Chroma.None) continue;
                        int qi = Index(q, n);
                        mark.Add(qi);
                        if (ChromaRules.IsBomb(g.Get(q)) && !blasted.Contains(qi)) stack.Push(qi);
                    }
                }

                foreach (var i in mark)
                {
                    var p = Pos(i, n);
                    var raw = g.Get(p);
                    if (ChromaRules.IsIce(raw) && !blasted.Contains(i))
                    {
                        g.Set(p, raw & ~Chroma.Ice);
                        thawed.Add(i); res.Thawed++;
                        continue;
                    }
                    res.Cells.Add(i); res.CellColors.Add(ChromaRules.Base(raw));
                    g.Set(p, Chroma.None);
                }
                res.Rows += rows; res.WhiteRows += white; res.Chain++;
                Collapse(g);
                // collapsing moves cells, so thawed indices are no longer meaningful
                thawed.Clear();
                if (res.Chain > 32) break;
            }
            return res;
        }

        /// <summary>Recolours the target's bottom layer with a projected light map. Returns cells changed.</summary>
        public static int Paint(VoxelGrid dst, Chroma[,] map)
        {
            int n = dst.Size, changed = 0;
            for (int x = 0; x < n; x++)
            for (int z = 0; z < n; z++)
            {
                var p = new Int3(x, 0, z);
                var raw = dst.Get(p); var cur = ChromaRules.Base(raw); var light = map[x, z];
                if (cur == Chroma.None || cur == Chroma.Static || light == Chroma.None || light == Chroma.Static || light == cur) continue;
                dst.Set(p, light | (raw & (Chroma.Bomb | Chroma.Ice)));
                changed++;
            }
            return changed;
        }
    }
}
