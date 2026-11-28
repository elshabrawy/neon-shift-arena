using System.Collections.Generic;

namespace NeonShift.Core
{
    /// <summary>
    /// Depth-first puzzle solver. Used by tests (every level must be winnable) and by the in-game Hint button.
    /// Candidate moves: every column that can still take a block, ordered so promising ones are tried first.
    /// </summary>
    public static class Solver
    {
        public struct Move { public int X, Z; }

        /// <summary>Returns the full plan from the current state, or null if none found within the node budget.</summary>
        public static List<Move> Solve(VoxelGrid grid, IList<Chroma> queue, int queueStart, int rowsDone, int goalRows, int dropsLeft, int nodeBudget = 200_000)
        {
            var plan = new List<Move>();
            int nodes = 0;
            return Dfs(grid, queue, queueStart, rowsDone, goalRows, dropsLeft, plan, ref nodes, nodeBudget) ? plan : null;
        }

        static bool Dfs(VoxelGrid g, IList<Chroma> q, int qi, int rows, int goal, int left, List<Move> plan, ref int nodes, int budget)
        {
            if (rows >= goal) return true;
            if (left <= 0 || qi >= q.Count || ++nodes > budget) return false;

            var piece = q[qi];
            var cands = new List<(int score, int x, int z, VoxelGrid next, int gained)>();
            for (int x = 0; x < g.Size; x++)
            for (int z = 0; z < g.Size; z++)
            {
                var next = g.Clone();
                int y = Board.Land(next, x, z, piece, out _);
                if (y < 0) continue;
                var r = Board.ResolveClears(next);
                // prefer clears, then filling holes in partly-built rows, then low dumps on spare rows
                int neighbours = 0;
                for (int k = 0; k < g.Size; k++)
                {
                    if (k != x && g.Get(new Int3(k, y, z)) != Chroma.None) neighbours++;
                    if (k != z && g.Get(new Int3(x, y, k)) != Chroma.None) neighbours++;
                }
                int score = r.Rows * 1000 + neighbours * 10 - y * 5;
                cands.Add((score, x, z, next, r.Rows));
            }
            cands.Sort((a, b) => b.score.CompareTo(a.score));

            // try the best few targeted moves, plus one "dump" move (lowest-neighbour column)
            int tries = 0;
            for (int i = 0; i < cands.Count && tries < 6; i++, tries++)
            {
                var c = cands[i];
                plan.Add(new Move { X = c.x, Z = c.z });
                if (Dfs(c.next, q, qi + 1, rows + c.gained, goal, left - 1, plan, ref nodes, budget)) return true;
                plan.RemoveAt(plan.Count - 1);
            }
            if (cands.Count > 6)
            {
                var d = cands[cands.Count - 1];
                plan.Add(new Move { X = d.x, Z = d.z });
                if (Dfs(d.next, q, qi + 1, rows + d.gained, goal, left - 1, plan, ref nodes, budget)) return true;
                plan.RemoveAt(plan.Count - 1);
            }
            return false;
        }
    }
}
