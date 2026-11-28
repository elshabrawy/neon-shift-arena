namespace NeonShift.Core
{
    /// <summary>
    /// THE signature mechanic. Looking through a Lens flattens the 3D grid into a 2D
    /// "light map": every column along the view axis mixes its colours additively.
    /// That light map is what gets painted onto the opponent's board on a Lens Shift.
    /// </summary>
    public static class Projector
    {
        public static Chroma[,] Project(VoxelGrid g, Lens lens)
        {
            int n = g.Size;
            var map = new Chroma[n, n];
            for (int u = 0; u < n; u++)
            for (int v = 0; v < n; v++)
            {
                Chroma acc = Chroma.None;
                for (int d = 0; d < n; d++)
                {
                    var c = ChromaRules.Base(g.Get(ToWorld(lens, u, v, d, n)));
                    if (c != Chroma.None) acc = acc == Chroma.None ? c : ChromaRules.Mix(acc, c);
                }
                map[u, v] = acc;
            }
            return map;
        }

        /// <summary>(u,v) = screen coords, d = depth into the screen.</summary>
        public static Int3 ToWorld(Lens lens, int u, int v, int d, int n)
        {
            switch (lens)
            {
                case Lens.North: return new Int3(u, v, d);
                case Lens.East:  return new Int3(n - 1 - d, v, u);
                case Lens.South: return new Int3(n - 1 - u, v, n - 1 - d);
                case Lens.West:  return new Int3(d, v, n - 1 - u);
                default:         return new Int3(u, n - 1 - d, v); // Top
            }
        }
    }
}
