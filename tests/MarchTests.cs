using System.Numerics; using Macrocraft.Sim; using Xunit;

/// <summary>Squads move like an army: they gather on the march, flow round one another, bend into an arc, fall back together and stay on the attack.</summary>
public class MarchTests
{
    static readonly Tuning T = new(); static readonly Package Statue = new() { Name = "Statue", Reflexes = { new(Act.HoldStill) } };
    static World Field(float w = 90, float h = 40, params Wall[] walls) => new(new Map(w, h, walls), new Tuning()) { TimeLimit = 9999 };
    static Unit[] Block(World w, int n, int perRow, float x, float y, UnitKind k = UnitKind.Rifle, int team = 0, Package? p = null) => Enumerable.Range(0, n).Select(i => w.Spawn(k, team, new Vector2(x - i / perRow * (T[k].Radius * 2 + .25f), y + (i % perRow - (perRow - 1) / 2f) * (T[k].Radius * 2 + .25f)), p, team == 0 ? 0 : MathF.PI)).ToArray();
    static Unit[] Scattered(World w, int n, Vector2 mid, float wide) { var r = new Random(3); return Enumerable.Range(0, n).Select(_ => { float a = r.NextSingle() * MathF.Tau, d = MathF.Sqrt(r.NextSingle()) * wide; return w.Spawn(UnitKind.Rifle, 0, mid + new Vector2(MathF.Cos(a), MathF.Sin(a)) * d); }).ToArray(); }
    static Unit Immortal(World w, float x, float y, UnitKind k = UnitKind.Rifle) { var u = w.Spawn(k, 1, new(x, y), Statue, MathF.PI); u.S = u.S.Clone(); u.S.Hp = u.Hp = 99999; return u; }
    static void Send(World w, Unit[] us, Vector2 to, OrderKind k = OrderKind.Move) => w.Issue(new(us[0].Team, k, us.Select(u => u.Id).ToArray(), to));
    static void Run(World w, float seconds) { for (int i = 0; i < seconds * World.Rate; i++) w.Step(); }
    static float Until(World w, float most, Func<bool> done) { for (int i = 0; i < most * World.Rate; i++) { if (done()) return i * World.Dt; w.Step(); } return 999; }
    static Vector2 Mid(Unit[] us) => us.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / us.Length;
    static float Far(Unit[] us) { var m = Mid(us); return us.Max(u => Vector2.Distance(u.Pos, m)); }
    static bool Stopped(Unit[] us) => us.All(u => u.Order.Kind == OrderKind.Idle);
    static void NobodyOverlaps(Unit[] us) { for (int i = 0; i < us.Length; i++) for (int j = i + 1; j < us.Length; j++) Assert.True(Vector2.Distance(us[i].Pos, us[j].Pos) > us[i].S.Radius + us[j].S.Radius - .06f, $"{i} stands in {j}"); }

    // ---------------------------------------------------------------- where a squad ends up

    [Theory, InlineData(4), InlineData(8), InlineData(16), InlineData(40)]
    public void ALongMarchEndsInALooseClumpRoundTheClick(int n)
    {
        // Two long files, as stiff as a squad can start.
        var w = Field(); var us = Block(w, n, Math.Max(2, n / 2), 14, 20); float began = Far(us); Send(w, us, new(50, 20)); w.Step(); float took = Until(w, 60, () => Stopped(us));
        Assert.InRange(took, 0, 36 / T[UnitKind.Rifle].Speed * 1.25f); Assert.True(Vector2.Distance(Mid(us), new(50, 20)) < .5f, $"middle at {Mid(us)}"); NobodyOverlaps(us);
        float disc = MathF.Sqrt(n) * (T[UnitKind.Rifle].Radius + .1f); Assert.True(Far(us) < disc * 1.35f + .3f, $"farthest {Far(us):0.0}, a disc would be {disc:0.0}, it began at {began:0.0}");
    }

    [Fact] public void AShortMoveKeepsTheRoughShape()
    {
        var w = Field(); var us = Scattered(w, 16, new(24, 20), 6); var from = Mid(us); var was = us.Select(u => u.Pos - from).ToArray(); float wide = Far(us); Send(w, us, new(33, 20)); w.Step(); Until(w, 20, () => Stopped(us));
        var to = Mid(us); Assert.True(Vector2.Distance(to, new(33, 20)) < .6f); Assert.InRange(Far(us), wide * .45f, wide * 1.05f);
        for (int i = 0; i < us.Length; i++) if (was[i].Length() > 2.5f) Assert.True(Vector2.Dot(Vector2.Normalize(was[i]), Vector2.Normalize(us[i].Pos - to)) > .7f, $"unit {i} changed sides");
    }

    [Fact] public void AClickInsideTheSquadClosesItUp()
    {
        var w = Field(); var us = Scattered(w, 16, new(30, 20), 7); float wide = Far(us); Send(w, us, new(31, 20)); w.Step(); Until(w, 20, () => Stopped(us));
        Assert.True(Far(us) < wide * .5f, $"{wide:0.0} became {Far(us):0.0}"); Assert.True(Vector2.Distance(Mid(us), new(31, 20)) < .5f); NobodyOverlaps(us);
    }

    [Fact] public void OneUnitGoesExactlyToTheClick() { var w = Field(); var us = Block(w, 1, 1, 14, 20); Send(w, us, new(31.3f, 17.7f)); w.Step(); Until(w, 20, () => Stopped(us)); Assert.True(Vector2.Distance(us[0].Pos, new(31.3f, 17.7f)) < .15f); }

    [Fact] public void EverybodySetsOffOnTheNextStep()
    {
        var w = Field(); var us = Block(w, 40, 8, 14, 20); Send(w, us, new(50, 24)); w.Step(); var from = us.Select(u => u.Pos).ToArray(); w.Step();
        for (int i = 0; i < us.Length; i++) Assert.True(Vector2.Dot(us[i].Pos - from[i], Vector2.Normalize(new(36, 4))) > us[i].S.Speed * World.Dt * .6f, $"unit {i} hangs back");
    }

    // ---------------------------------------------------------------- flowing round one another

    [Fact] public void SquadsMarchingHeadOnGetPastEachOther()
    {
        var w = Field(90, 60); var a = Block(w, 16, 5, 14, 30); var b = Block(w, 16, 5, 46, 30); Send(w, a, new(46, 30)); Send(w, b, new(14, 30)); w.Step();
        Assert.InRange(Until(w, 40, () => Stopped(a) && Stopped(b)), 0, 16); Assert.True(Vector2.Distance(Mid(a), new(46, 30)) < 1); Assert.True(Vector2.Distance(Mid(b), new(14, 30)) < 1);
    }

    [Theory, InlineData(4.5f, 16, 14), InlineData(2, 16, 15), InlineData(2, 40, 19)]
    public void ASquadGoesThroughAGapWithoutJamming(float gap, int n, float within)
    {
        var w = Field(90, 40, new Wall(31, 0, 2, 20 - gap / 2), new Wall(31, 20 + gap / 2, 2, 20 - gap / 2)); var us = Block(w, n, 5, 18, 14); Send(w, us, new(48, 20)); w.Step();
        Assert.InRange(Until(w, 60, () => Stopped(us)), 0, within); Assert.All(us, u => Assert.True(u.Pos.X > 34));
    }

    // ---------------------------------------------------------------- taking up places to fight from

    [Fact] public void ShootersBendIntoAnArcAndAllGetToFire()
    {
        var w = Field(70); var us = Block(w, 16, 5, 14, 20); var foe = Immortal(w, 34, 20); Send(w, us, new(34, 20), OrderKind.Attack); w.Step(); var shot = new HashSet<int>();
        Until(w, 12, () => { foreach (var e in w.Events) if (e.Kind == EvKind.Shot) shot.Add(e.Unit); return shot.Count == 16; }); Assert.Equal(16, shot.Count);
        var a = us.Select(u => MathF.Atan2(u.Pos.Y - foe.Pos.Y, foe.Pos.X - u.Pos.X)).ToList(); Assert.True((a.Max() - a.Min()) * 180 / MathF.PI > 80, $"the front is only {(a.Max() - a.Min()) * 180 / MathF.PI:0} degrees wide");
    }

    [Fact] public void BrawlersFindFreeSidesInsteadOfQueueing()
    {
        var w = Field(70); var us = Block(w, 6, 2, 14, 20, UnitKind.Brawler); var foe = Immortal(w, 24, 20); Send(w, us, new(24, 20), OrderKind.Attack); w.Step(); var hits = new HashSet<int>();
        Until(w, 9, () => { foreach (var e in w.Events) if (e.Kind == EvKind.Melee) hits.Add(e.Unit); return hits.Count == 6; }); Assert.InRange(hits.Count, 5, 6);
    }

    [Fact] public void EncirclingBrawlersShareOutTheirTargetsAndNobodyGetsStuck()
    {
        var w = Field(70); var us = Block(w, 12, 4, 14, 20, UnitKind.Brawler, p: Packages.Encircle()); foreach (float y in new[] { 15f, 20f, 25f }) Immortal(w, 30, y); Send(w, us, new(30, 20), OrderKind.Attack); w.Step(); var hits = new HashSet<int>();
        Until(w, 14, () => { foreach (var e in w.Events) if (e.Kind == EvKind.Melee) hits.Add(e.Unit); return hits.Count == 12; }); Assert.InRange(hits.Count, 10, 12);
    }

    // ---------------------------------------------------------------- falling back

    /// <summary>How well the ways out agree, from 0 for a burst in every direction to 1 for one body, while anybody backs away.</summary>
    static float Agreement(Unit[] us, World w) { var ways = us.Where(u => u.Alive && w.Tick - u.AwayTick < 6).Select(u => u.AwayDir).ToList(); return ways.Count < 4 ? -1 : ways.Aggregate(Vector2.Zero, (a, d) => a + d).Length() / ways.Count; }

    [Fact] public void ASquadFallsBackAsOneBody()
    {
        var w = Field(80); var us = Block(w, 8, 4, 40, 20, p: Packages.Kite()); var foes = Block(w, 6, 6, 52, 20, UnitKind.Brawler, 1, Packages.Chaser()); Send(w, us, new(44, 20), OrderKind.Attack); Send(w, foes, new(40, 20), OrderKind.Attack);
        var seen = new List<float>(); var far = new List<float>(); for (int i = 0; i < 9 * World.Rate; i++) { w.Step(); if (Agreement(us, w) is >= 0 and var a) { seen.Add(a); far.Add(Far(us.Where(u => u.Alive).ToArray())); } }
        Assert.True(seen.Count > 60); Assert.True(seen.Average() > .8f, $"agreement {seen.Average():0.00}"); Assert.True(far.Average() < 5, $"farthest from the middle {far.Average():0.0} on average");
    }

    [Fact] public void AUnitOnItsOwnStillSavesItself()
    {
        // The brawler stands between this rifle and its squad, so the way to the others is the wrong way.
        var w = Field(80); Block(w, 6, 3, 30, 20, p: Packages.Kite()); var alone = w.Spawn(UnitKind.Rifle, 0, new Vector2(40, 20), Packages.Kite()); var foe = w.Spawn(UnitKind.Brawler, 1, new Vector2(37.8f, 20), Packages.Chaser(), 0); w.Issue(new(1, OrderKind.AttackUnit, [foe.Id], default, alone.Id));
        Run(w, 1.2f); Assert.True(alone.Pos.X > 41, $"it went to {alone.Pos}");
    }

    // ---------------------------------------------------------------- an attack stays an attack

    static Package TwoMinds() => new() { Name = "Two minds", Attack = { new(Act.AimNearest), new(Act.Shoot) }, LeftAlone = { new(Act.HoldStill) } };

    [Fact] public void AnAttackLastsUntilNobodyIsNear()
    {
        var w = Field(70); var us = Block(w, 4, 4, 20, 20, p: TwoMinds()); var foe = w.Spawn(UnitKind.Shieldbearer, 1, new Vector2(27, 20), Statue, 0); Send(w, us, new(22, 20), OrderKind.Attack);
        int left = 0; while (foe.Alive && w.Time < 40) { w.Step(); if (w.Time > 3 && foe.Alive && us.Any(u => u.Order.Kind != OrderKind.Attack || (u.RuleIndex >= 0 && u.RulePart == Part.LeftAlone))) left++; }
        Assert.False(foe.Alive); Assert.Equal(0, left); Run(w, 4); Assert.True(Stopped(us)); Assert.True(Vector2.Distance(Mid(us), new(22, 20)) < 4);
    }

    [Fact] public void AMoveStillEndsWhereItWasSent()
    {
        var w = Field(70); var us = Block(w, 4, 4, 20, 20, p: TwoMinds()); Immortal(w, 28, 20); Send(w, us, new(24, 20)); w.Step(); Run(w, 4); Assert.True(Stopped(us)); Assert.All(us, u => Assert.Equal(Part.LeftAlone, u.RulePart));
    }

    [Fact] public void TheNextQueuedOrderDoesNotWaitForTheEnemy()
    {
        var w = Field(70); var us = Block(w, 4, 4, 20, 20); Immortal(w, 30, 30); Send(w, us, new(24, 20), OrderKind.Move); w.Issue(new(0, OrderKind.Attack, us.Select(u => u.Id).ToArray(), new(27, 12))); w.Issue(new(0, OrderKind.Move, us.Select(u => u.Id).ToArray(), new(50, 8), Queue: true));
        w.Step(); Until(w, 25, () => Stopped(us)); Assert.True(Vector2.Distance(Mid(us), new(50, 8)) < 1);
    }
}
