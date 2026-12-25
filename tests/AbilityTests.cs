using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
public class AbilityTests(ITestOutputHelper log)
{
    static World Field(params Wall[] walls) => new(new Map(48, 32, walls), new Tuning()) { NoFog = true, MoreComing = true };
    static void Run(World w, float seconds) { for (int i = 0; i < seconds * World.Rate; i++) w.Step(); }
    static void Use(World w, Unit u, Vector2 at, int target = 0) => w.Issue(new(u.Team, OrderKind.Ability, [u.Id], at, target));
    static Unit Still(World w, UnitKind k, int team, float x, float y, Package? p = null, float facing = 0) { var u = w.Spawn(k, team, new(x, y), p, facing); u.Order = new() { Kind = OrderKind.Hold }; return u; }

    [Fact] public void AShotKegHurtsBothSidesAndSetsOffItsNeighbour()
    {
        var w = Field(); var keg = Still(w, UnitKind.Keg, 1, 20, 16); var next = Still(w, UnitKind.Keg, 1, 21.2f, 16); var friend = Still(w, UnitKind.Brawler, 1, 22.5f, 16); var mine = Still(w, UnitKind.Shieldbearer, 0, 20, 17.4f); var far = Still(w, UnitKind.Rifle, 0, 30, 28);
        keg.Hp = 0; w.Step(); Assert.Null(w.Get(keg.Id)); Assert.Null(w.Get(next.Id)); Assert.True(friend.Hp < friend.S.Hp); Assert.True(mine.Hp < mine.S.Hp); Assert.Equal(far.S.Hp, far.Hp);
    }
    [Fact] public void AKegGoesOffOnTouchAndOnItsFuse()
    {
        var w = Field(); var keg = w.Spawn(UnitKind.Keg, 0, new(10, 16)); var foe = Still(w, UnitKind.Worker, 1, 14, 16); w.Issue(new(0, OrderKind.Attack, [keg.Id], foe.Pos)); Run(w, 2); Assert.Null(w.Get(keg.Id)); Assert.True(foe.Hp <= 0);
        var other = Still(w, UnitKind.Keg, 0, 30, 16); Use(w, other, other.Pos); w.Step(); Assert.NotNull(w.Get(other.Id)); Run(w, .5f); Assert.Null(w.Get(other.Id));
    }

    [Fact] public void AHookDragsWhoeverStandsStill()
    {
        var w = Field(); var h = Still(w, UnitKind.Harpooner, 0, 10, 16); var foe = Still(w, UnitKind.Lobber, 1, 16, 16); Use(w, h, foe.Pos); Run(w, 1.6f);
        Assert.True(World.Gap(h, foe) < 1, $"{World.Gap(h, foe)} apart"); Assert.True(h.AbilityLeft > 0);
    }
    [Fact] public void AHookMissesWhoeverSidesteps()
    {
        var w = Field(); var h = Still(w, UnitKind.Harpooner, 0, 10, 16); var p = new Package(); p.Reflexes.Add(new(Act.Sidestep, new Condition(Cond.HookComing))); var foe = Still(w, UnitKind.Rifle, 1, 17, 16, p);
        Use(w, h, foe.Pos); Run(w, 1.6f); Assert.Equal(foe.S.Hp, foe.Hp); Assert.True(World.Gap(h, foe) > 4);
    }
    [Fact] public void AShieldTurnsAHookAsideAndSavesWhoeverIsBehind()
    {
        var w = Field(); var h = Still(w, UnitKind.Harpooner, 0, 10, 16); var guard = Still(w, UnitKind.Shieldbearer, 1, 14, 16, null, MathF.PI); var behind = Still(w, UnitKind.Lobber, 1, 16, 16); Use(w, h, behind.Pos); Run(w, 1.6f);
        Assert.True(World.Gap(h, guard) > 2.5f); Assert.True(World.Gap(h, behind) > 4); Assert.Equal(guard.S.Hp, guard.Hp);
    }
    [Fact] public void AWallStopsAHook()
    {
        var w = Field(new Wall(13, 10, 1, 12)); var h = Still(w, UnitKind.Harpooner, 0, 11, 16); var foe = Still(w, UnitKind.Rifle, 1, 16, 16); Use(w, h, foe.Pos); Run(w, 1.6f); Assert.Equal(foe.S.Hp, foe.Hp);
    }
    /// <summary>A fake throw makes a dodge package jump, and costs the thrower almost nothing.</summary>
    [Fact] public void AFakeThrowFoolsASidestepPackage()
    {
        var w = Field(); var h = Still(w, UnitKind.Harpooner, 0, 10, 16); var p = new Package(); p.Reflexes.Add(new(Act.Sidestep, new Condition(Cond.HookComing))); var foe = Still(w, UnitKind.Rifle, 1, 17, 16, p); var was = foe.Pos;
        Use(w, h, foe.Pos); Run(w, .3f); w.Issue(new(0, OrderKind.Hold, [h.Id])); Run(w, .2f); Assert.True(Vector2.Distance(foe.Pos, was) > .5f); Assert.Empty(w.Hooks); Assert.True(h.AbilityLeft < 1); Run(w, 1); Assert.True(h.AbilityLeft <= 0);
    }
    [Fact] public void OneKeyPressThrowsOneHook()
    {
        var w = Field(); var hs = Enumerable.Range(0, 3).Select(i => Still(w, UnitKind.Harpooner, 0, 10, 14 + i * 2)).ToList(); w.Issue(new(0, OrderKind.Ability, hs.Select(h => h.Id).ToArray(), new(17, 18))); w.Step(); Assert.True(hs[2].HookAim > 0); Assert.Equal(0, hs[0].HookAim); Assert.Equal(0, hs[1].HookAim);
    }

    [Fact] public void MendingSpeedsUpOnOneFriendAndStartsOverOnTheNext()
    {
        var w = Field(); var m = w.Spawn(UnitKind.Medic, 0, new(10, 16)); var a = Still(w, UnitKind.Shieldbearer, 0, 12, 16); var b = Still(w, UnitKind.Shieldbearer, 0, 10, 18); a.Hp = b.Hp = 20;
        Use(w, m, a.Pos, a.Id); Run(w, .5f); float early = a.Hp - 20; Run(w, 2.5f); float was = a.Hp; Run(w, .5f); float late = a.Hp - was; Assert.True(late > early * 2, $"{early} then {late}"); Assert.Equal(20, b.Hp);
        Use(w, m, b.Pos, b.Id); Run(w, .5f); Assert.True(b.Hp - 20 < late * .6f); Assert.True(m.MendFor < .6f);
    }
    [Fact] public void AMedicOrJammerAloneHasLost()
    {
        foreach (var k in new[] { UnitKind.Medic, UnitKind.Jammer }) { var w = Field(); w.MoreComing = false; w.Spawn(UnitKind.Rifle, 0, new(5, 5)); w.Spawn(k, 1, new(40, 25)); w.Step(); Assert.Equal(0, w.Winner); }
    }

    [Fact] public void AFieldSwitchesOffPackagesOnBothSidesAndOnlyInside()
    {
        var w = Field(); var j = Still(w, UnitKind.Jammer, 0, 20, 16); var mine = Still(w, UnitKind.Rifle, 0, 22, 16, Packages.Kite()); var foe = Still(w, UnitKind.Rifle, 1, 24, 16, Packages.Kite()); var far = Still(w, UnitKind.Rifle, 1, 34, 16, Packages.Kite());
        foe.S = far.S = mine.S = new() { Hp = 999, Damage = 0 }; Run(w, .1f); Assert.False(foe.Jammed); Use(w, j, j.Pos); Run(w, 1.2f); Assert.True(foe.Jammed && mine.Jammed); Assert.False(far.Jammed); Use(w, j, j.Pos); Run(w, .1f); Assert.False(foe.Jammed || mine.Jammed);
    }
    [Fact] public void AJammedUnitStillObeysOrders()
    {
        var w = Field(); var j = Still(w, UnitKind.Jammer, 1, 20, 16); var u = w.Spawn(UnitKind.Rifle, 0, new(22, 16), Packages.Kite()); Use(w, j, j.Pos); Run(w, 1); w.Issue(new(0, OrderKind.Move, [u.Id], new(22, 20))); Run(w, 2); Assert.True(Vector2.Distance(u.Pos, new(22, 20)) < .5f);
    }

    [Fact] public void EveryNewPackageSurvivesSavingAndCanBeEdited()
    {
        foreach (var k in Enum.GetValues<UnitKind>().Where(k => k.IsSoldier())) foreach (bool enemy in new[] { false, true }) { var p = Packages.Usual(k, enemy); Assert.Equal(p.ToJson(), Package.FromJson(p.ToJson()).ToJson()); }
        foreach (var k in new[] { UnitKind.Keg, UnitKind.Harpooner, UnitKind.Medic, UnitKind.Jammer }) Assert.Contains(k, RuleGuide.Kinds);
    }
    [Fact] public void TheNewNumbersAreAllInTheTuningPanelAndCopied()
    {
        var t = new Tuning(); foreach (var e in t.Entries()) if (e.Group is "Keg" or "Harpooner" or "Medic" or "Jammer") { Assert.InRange(e.Default, e.Min, e.Max); e.Set(e.Max); }
        Assert.Equal(t.Entries().Select(e => e.Get()), t.Clone().Entries().Select(e => e.Get()));
    }

    // ---- each unit has something it beats and something that beats it, at equal cost

    static Matchup.Entry E(UnitKind k, int n, Package? p) => new() { Kind = k, Count = n, Package = p };
    float Rate(string what, Matchup.Entry[] ours, Matchup.Entry[] theirs)
    {
        var t = new Tuning(); float a = ours.Sum(e => t[e.Kind].Cost * e.Count), b = theirs.Sum(e => t[e.Kind].Cost * e.Count); Assert.InRange(a / b, .88f, 1.12f);
        var x = new Batch(new Matchup { Ours = ours.ToList(), Theirs = theirs.ToList() }.Build(), t, 60); x.Work.Wait(); log.WriteLine($"{what}: {x.WinRate:0%} ({a:0} against {b:0})"); return x.WinRate;
    }
}
