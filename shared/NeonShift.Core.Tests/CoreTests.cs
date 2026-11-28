using System.Collections.Generic;
using System.Linq;
using NeonShift.Core;
using NeonShift.Protocol;
using Xunit;
using Xunit.Abstractions;

public class CoreTests
{
    readonly ITestOutputHelper _out;
    public CoreTests(ITestOutputHelper o) { _out = o; }

    static VoxelGrid Row(params Chroma[] colors)
    {
        var g = new VoxelGrid(Board.N);
        for (int x = 0; x < colors.Length; x++) g.Set(new Int3(x, 0, 0), colors[x]);
        return g;
    }
    const Chroma R = Chroma.Red, G = Chroma.Green, B = Chroma.Blue;

    [Fact]
    public void AdditiveMixing()
    {
        Assert.Equal(Chroma.Magenta, ChromaRules.Mix(R, B));
        Assert.Equal(Chroma.White, ChromaRules.Mix(Chroma.Yellow, B));
        Assert.Equal(Chroma.Cyan, ChromaRules.Mix(Chroma.Prism, Chroma.Cyan));
        Assert.Equal(Chroma.Magenta, ChromaRules.Mix(R | Chroma.Bomb, B | Chroma.Ice));
    }

    [Fact] public void SameColourRow_Clears() => Assert.Equal(1, Board.ResolveClears(Row(R, R, R, R, R, R)).Rows);

    [Fact]
    public void RgbRow_ClearsAsWhite_IncludingStatic()
    {
        var g = Row(R, G, B, Chroma.Static, R, G);
        Assert.Equal(1, Board.ResolveClears(g).WhiteRows);
        Assert.Equal(Chroma.None, g.Get(new Int3(3, 0, 0)));
    }

    [Fact]
    public void TwoColourRow_DoesNotClear_UnlessPrism()
    {
        Assert.Equal(0, Board.ResolveClears(Row(R, G, R, G, R, G)).Rows);
        Assert.Equal(1, Board.ResolveClears(Row(R, G, Chroma.Prism, G, R, G)).Rows);
    }

    [Fact]
    public void StaticOnlyRow_NeverClears() =>
        Assert.Equal(0, Board.ResolveClears(Row(Chroma.Static, Chroma.Static, Chroma.Static, Chroma.Static, Chroma.Static, Chroma.Static)).Rows);

    [Fact]
    public void GravityCollapsesAfterClear()
    {
        var g = Row(B, B, B, B, B, B);
        g.Set(new Int3(2, 1, 0), R);
        Board.ResolveClears(g);
        Assert.Equal(R, g.Get(new Int3(2, 0, 0)));
    }

    [Fact]
    public void IceMeltsOnFirstClear()
    {
        var g = Row(R, R, R | Chroma.Ice, R, R, R);
        var r = Board.ResolveClears(g);
        Assert.Equal(1, r.Rows); Assert.Equal(1, r.Thawed);
        Assert.Equal(R, g.Get(new Int3(2, 0, 0)));
    }

    [Fact]
    public void BombBlastsNeighbours()
    {
        var g = Row(R, R, R | Chroma.Bomb, R, R, R);
        g.Set(new Int3(2, 0, 1), Chroma.Static);
        var r = Board.ResolveClears(g);
        Assert.Equal(1, r.Bombs);
        Assert.Equal(Chroma.None, g.Get(new Int3(2, 0, 1)));
    }

    [Fact]
    public void MirrorCopiesColourBelow()
    {
        var g = new VoxelGrid(Board.N);
        g.Set(new Int3(1, 0, 1), B | Chroma.Bomb);
        Board.Land(g, 1, 1, Chroma.Mirror, out var landed);
        Assert.Equal(B, landed);
        Board.Land(g, 3, 3, Chroma.Mirror, out landed);
        Assert.Equal(Chroma.Prism, landed);
    }

    [Fact]
    public void ProjectionMixesDepth()
    {
        var g = new VoxelGrid(Board.N);
        g.Set(new Int3(2, 3, 0), R);
        g.Set(new Int3(2, 3, 5), G);
        Assert.Equal(Chroma.Yellow, Projector.Project(g, Lens.North)[2, 3]);
    }

    [Fact]
    public void BotVsBot_IsDeterministic_AndFinishes()
    {
        (ulong, int, int) Run()
        {
            var sim = new Simulation(7);
            var a = new Bot(11, 2); var b = new Bot(22, 1);
            for (int t = 0; t < 30 * 60 * 3 && !sim.Over; t++) sim.Step(a.Think(sim, 0), b.Think(sim, 1));
            return (sim.StateHash(), sim.Players[0].Score + sim.Players[1].Score, sim.Winner);
        }
        var r1 = Run(); var r2 = Run();
        Assert.Equal(r1, r2);
        Assert.True(r1.Item2 > 0, "bots should clear rows");
        Assert.True(r1.Item3 >= 0, "match should end (60 s + sudden death)");
    }

    [Fact]
    public void SuddenDeath_Fires()
    {
        var sim = new Simulation(3);
        bool fired = false;
        for (int t = 0; t < 30 * 50 && !sim.Over; t++)
        {
            sim.Step(default, default);
            fired |= sim.Events.Any(e => e.Kind == EventKind.SuddenDeath);
        }
        Assert.True(fired);
    }

    static IEnumerable<LevelDef> AllLevels()
    {
        for (int w = 0; w < Campaign.Worlds; w++)
            for (int i = 0; i < Campaign.LevelsPerWorld; i++) yield return Campaign.Get(w, i);
        for (int d = 0; d < 30; d++) yield return Campaign.Daily(20261201 + d);
        yield return Campaign.Tutorial(1);
        yield return Campaign.Tutorial(3);
    }

    [Fact]
    public void EveryLevel_IsSolvable_AndNotAlreadySolved()
    {
        var failed = new List<string>();
        foreach (var l in AllLevels())
        {
            var sim = new Simulation(1, MatchConfig.ForLevel(l));
            var pre = sim.Players[0].Grid.Clone();
            Assert.True(Board.ResolveClears(pre).Rows == 0, l.Id + " starts with a clearable row");

            // play the solver's plan through the real simulation
            var queue = new List<Chroma>(sim.Players[0].Queue);
            for (int i = sim.Players[0].ScriptIndex; i < l.Queue.Length; i++) queue.Add(l.Queue[i]);
            var plan = Solver.Solve(sim.Players[0].Grid, queue, 0, 0, l.GoalRows, l.MaxDrops);
            if (plan == null) { failed.Add(l.Id + " (no plan)"); continue; }
            foreach (var m in plan) { sim.Step(PlayerInput.Place(m.X, m.Z), default); }
            if (sim.Winner != 0) failed.Add($"{l.Id} (plan didn't win: rows {sim.Players[0].Rows}/{l.GoalRows})");
            else _out.WriteLine($"{l.Id}: {plan.Count}/{l.MaxDrops} drops");
        }
        Assert.True(failed.Count == 0, "Unsolvable: " + string.Join(", ", failed));
    }

    [Fact]
    public void InputPacketRoundTrip()
    {
        var p = new InputPacket { Tick = 77, Seq = 3, Input = PlayerInput.Place(4, 5) };
        var back = InputPacket.Read(p.Write());
        Assert.Equal(4, back.Input.X); Assert.Equal(5, back.Input.Z); Assert.Equal(ActionType.Place, back.Input.Action);
    }
}
