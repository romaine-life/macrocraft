using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
/// <summary>The fog on screen must agree with what the units really see: no more, and no less.</summary>
public class VisionTests(ITestOutputHelper log)
{
    static World Field(params Wall[] walls) => new(new Map(48, 32, walls), new Tuning()) { MoreComing = true };

    [Fact] public void GroundIsSeenExactlyWhereAUnitStandingThereWouldBe()
    {
        // Enemies stand still all over a map with walls. Away from the soft edge, each is seen if and only if its ground is.
        var walls = new Wall[] { new(20, 6, 2, 9), new(28, 18, 7, 3), new(10, 22, 1, 6) }; var rng = new Random(5); int lit = 0, dark = 0, edge = 0;
        for (int round = 0; round < 25; round++)
        {
            var w = Field(walls); var mine = new List<Unit>();
            for (int i = 0; i < 4; i++) mine.Add(Put(w, 0, rng, walls)); for (int i = 0; i < 40; i++) Put(w, 1, rng, walls);
            w.Step(); var f = Frame.Of(w); var v = new Vision(48, 32, walls); v.Look(f);
            for (int i = 0; i < f.Units.Length; i++)
            {
                var u = f.Units[i]; if (u.Team == 0) continue; float s = v.At(u.Pos);
                // Close to the edge of sight or of a shadow the drawing is allowed to be soft.
                bool sure = true; foreach (var o in new Vector2[] { new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(.7f, .7f), new(-.7f, .7f), new(.7f, -.7f), new(-.7f, -.7f) })
                    if (mine.Any(m => Vector2.Distance(m.Pos, u.Pos + o) <= m.S.Sight && w.Map.Clear(m.Pos, u.Pos + o, 0)) != f.Seen[i]) sure = false;
                if (!sure) { edge++; continue; }
                if (f.Seen[i]) { lit++; Assert.True(s > .5f, $"seen, but drawn dark ({s:0.00}) at {u.Pos}"); } else { dark++; Assert.True(s < .5f, $"unseen, but drawn lit ({s:0.00}) at {u.Pos}"); }
            }
        }
        log.WriteLine($"{lit} seen, {dark} unseen, {edge} on an edge"); Assert.True(lit > 100 && dark > 100);
    }
    static Unit Put(World w, int team, Random rng, Wall[] walls)
    {
        Vector2 p; do p = new(1 + 46 * (float)rng.NextDouble(), 1 + 30 * (float)rng.NextDouble()); while (walls.Any(q => p.X > q.X - .7f && p.X < q.X + q.W + .7f && p.Y > q.Y - .7f && p.Y < q.Y + q.H + .7f));
        var u = w.Spawn(UnitKind.Decoy, team, p); u.Order = new() { Kind = OrderKind.Hold }; return u;
    }

    [Fact] public void GroundStaysKnownAfterLeavingItButNotBeforeReachingIt()
    {
        var w = Field(); var u = w.Spawn(UnitKind.Runner, 0, new(4, 16)); u.Order = new() { Kind = OrderKind.Hold }; var v = new Vision(48, 32, []); w.Step(); v.Look(Frame.Of(w)); int near = Cell(v, 5, 16), far = Cell(v, 40, 16); Assert.True(v.First[near] < 5); Assert.Equal(int.MaxValue, v.First[far]);
        w.Issue(new(0, OrderKind.Move, [u.Id], new(44, 16))); for (int i = 0; i < 15 * World.Rate; i++) { w.Step(); if (i % 3 == 0) v.Look(Frame.Of(w)); }
        Assert.True(v.At(new(5, 16)) < .1f && v.At(new(40, 16)) > .9f); Assert.True(v.First[near] < 5); Assert.InRange(v.First[far], 30, 15 * World.Rate); int when = v.First[far]; v.Forget(when - 1); Assert.Equal(int.MaxValue, v.First[far]); Assert.True(v.First[near] < 5);
    }
    static int Cell(Vision v, float x, float y) => (int)(y * Vision.Res) * v.W + (int)(x * Vision.Res);

    [Fact] public void LookingIsQuickEnoughToDoManyTimesASecond()
    {
        var walls = new Wall[] { new(20, 6, 2, 9), new(28, 18, 7, 3), new(10, 22, 1, 6), new(40, 4, 2, 8), new(36, 24, 6, 2) }; var rng = new Random(9); var w = Field(walls); for (int i = 0; i < 60; i++) Put(w, 0, rng, walls); w.Step(); var f = Frame.Of(w); var v = new Vision(48, 32, walls); v.Look(f);
        var t = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 100; i++) v.Look(f); double ms = t.Elapsed.TotalMilliseconds / 100; log.WriteLine($"{ms:0.00} ms with 60 units and 5 walls"); Assert.True(ms < 20);
    }
}
