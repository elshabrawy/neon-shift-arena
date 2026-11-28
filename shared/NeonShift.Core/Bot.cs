namespace NeonShift.Core
{
    /// <summary>Deterministic greedy opponent. Difficulty 0..2 changes speed and smartness.</summary>
    public sealed class Bot
    {
        readonly XorShift _rng;
        readonly int _difficulty;
        int _nextMove, _nextLens;

        public Bot(uint seed, int difficulty = 1)
        {
            _rng = new XorShift(seed); _difficulty = difficulty;
            _nextMove = 40; _nextLens = 270;
        }

        int Range(int lo, int hi) => lo + (int)(_rng.Next() % (uint)(hi - lo));

        public PlayerInput Think(Simulation sim, int me)
        {
            var p = sim.Players[me];
            if (p.Heat >= 100) return PlayerInput.Of(ActionType.Overdrive);

            if (sim.Tick >= _nextLens)
            {
                _nextLens = sim.Tick + Range(200, 380);
                return PlayerInput.Of((_rng.Next() & 1) == 0 ? ActionType.LensLeft : ActionType.LensRight);
            }
            if (sim.Tick < _nextMove) return default;
            _nextMove = sim.Tick + (_difficulty == 0 ? Range(45, 70) : _difficulty == 1 ? Range(27, 51) : Range(15, 30));

            var color = p.Queue[0];
            int bestX = -1, bestZ = -1, best = int.MinValue;
            for (int x = 0; x < Board.N; x++)
            for (int z = 0; z < Board.N; z++)
            {
                var g = p.Grid.Clone();
                int y = Board.Land(g, x, z, color, out var landed);
                if (y < 0) continue;
                var r = Board.ResolveClears(g);
                int score = r.Rows * 100 - y * 4 + (int)(_rng.Next() % 12);
                if (_difficulty > 0)
                {
                    foreach (var d in new[] { new Int3(1, 0, 0), new Int3(-1, 0, 0), new Int3(0, 0, 1), new Int3(0, 0, -1) })
                        if (ChromaRules.Base(p.Grid.Get(new Int3(x, y, z) + d)) == ChromaRules.Base(landed)) score += 8;
                }
                if (score > best) { best = score; bestX = x; bestZ = z; }
            }
            return bestX < 0 ? default : PlayerInput.Place(bestX, bestZ);
        }
    }
}
