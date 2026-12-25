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
    [Fact] public void OnePressSendsOneKegToWhereItWasPointed()
    {
        var w = Field(); var kegs = Enumerable.Range(0, 3).Select(i => Still(w, UnitKind.Keg, 0, 10, 10 + i * 5)).ToList(); void Press() => w.Issue(new(0, OrderKind.Ability, kegs.Select(k => k.Id).ToArray(), new(16, 20)));
        Press(); Run(w, .5f); Assert.True(kegs[2].Pos.X > 10.8f); Assert.Equal(10, kegs[1].Pos.X, .01f); Assert.Equal(10, kegs[0].Pos.X, .01f);
        Press(); Run(w, .5f); Assert.True(kegs[1].Pos.X > 10.5f); Assert.Equal(10, kegs[0].Pos.X, .01f);
        // They wait there until somebody comes near enough to be hurt, and go off without being touched.
        Run(w, 3); Assert.InRange(System.Numerics.Vector2.Distance(kegs[2].Pos, new(16, 20)), 0, .5f); Assert.NotNull(w.Get(kegs[1].Id)); var foe = Still(w, UnitKind.Worker, 1, 17.6f, 20); Run(w, .6f); Assert.Null(w.Get(kegs[2].Id)); Assert.True(foe.Hp < foe.S.Hp); Assert.NotNull(w.Get(kegs[0].Id));
    }
    [Fact] public void ASentKegGoesOffAtTheFirstEnemyItTouchesAndGoesAfterTheOnePointedAt()
    {
        var w = Field(); var keg = Still(w, UnitKind.Keg, 0, 10, 16); var inTheWay = Still(w, UnitKind.Worker, 1, 14, 16); Use(w, keg, new(20, 16)); Run(w, 2.5f); Assert.Null(w.Get(keg.Id)); Assert.True(keg.Pos.X < 14); Assert.True(inTheWay.Hp < inTheWay.S.Hp);
        keg = Still(w, UnitKind.Keg, 0, 30, 10); var prey = w.Spawn(UnitKind.Worker, 1, new(34, 10)); w.Issue(new(1, OrderKind.Move, [prey.Id], new(34, 24))); Use(w, keg, prey.Pos, prey.Id); Run(w, 8); Assert.Null(w.Get(keg.Id)); Assert.True(prey.Hp < prey.S.Hp); Assert.True(keg.Pos.Y > 12);
    }
    [Fact] public void NearTheEnemyASentKegsPackageTakesOverButNotBefore()
    {
        var w = Field(); var keg = Still(w, UnitKind.Keg, 0, 10, 16, Packages.RollIn()); var foes = Enumerable.Range(0, 4).Select(i => Still(w, UnitKind.Worker, 1, 24, 14.8f + i * .8f)).ToList(); Use(w, keg, foes[1].Pos, foes[1].Id);
        Run(w, 1); Assert.Equal(OrderKind.Ability, keg.Order.Kind); Assert.Equal(-1, keg.RuleIndex); while (w.Get(keg.Id) != null && keg.Order.Kind == OrderKind.Ability && w.Tick < 300) w.Step();
        Assert.Equal(OrderKind.Attack, keg.Order.Kind); Assert.InRange(foes[1].Pos.X - keg.Pos.X, 4, w.T.KegTakeover + .5f); Run(w, 3); Assert.Null(w.Get(keg.Id)); Assert.True(foes.Count(f => f.Hp < f.S.Hp) >= 3);
    }
    [Fact] public void TheNextPressTakesAnotherKegEvenWhileThePackageLandsTheFirst()
    {
        var w = Field(); var kegs = Enumerable.Range(0, 3).Select(i => Still(w, UnitKind.Keg, 0, 14, 12 + i * 4, Packages.RollIn())).ToList(); var foe = Still(w, UnitKind.Shieldbearer, 1, 24, 16); void Press() => w.Issue(new(0, OrderKind.Ability, kegs.Select(k => k.Id).ToArray(), foe.Pos, foe.Id));
        Press(); while (kegs[1].Order.Kind != OrderKind.Attack && w.Tick < 300) w.Step(); Assert.Equal(OrderKind.Attack, kegs[1].Order.Kind); Assert.Equal([OrderKind.Hold, OrderKind.Hold], new[] { kegs[0], kegs[2] }.Select(k => k.Order.Kind));
        Press(); w.Step(); w.Step(); Assert.Equal(OrderKind.Attack, kegs[1].Order.Kind); Assert.Single(new[] { kegs[0], kegs[2] }, k => k.Order.Kind == OrderKind.Ability);
    }
    [Fact] public void AnyOtherOrderCallsASentKegBack()
    {
        var w = Field(); var keg = Still(w, UnitKind.Keg, 0, 10, 16); Use(w, keg, new(16, 16)); Run(w, .5f); Assert.True(keg.Pos.X > 10.8f); w.Issue(new(0, OrderKind.Hold, [keg.Id])); Run(w, 4); Assert.NotNull(w.Get(keg.Id)); Assert.True(keg.Pos.X < 13);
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
    [Fact] public void AMedicToldByHandWarmsItsBeamBeforeAnybodyIsHurt()
    {
        var w = new Scenario { Width = 40, Height = 20, Squads = { new(0, UnitKind.Medic, 1, 10, 10) { Package = Packages.PatchUp() }, new(0, UnitKind.Shieldbearer, 1, 13, 10), new(1, UnitKind.Rifle, 1, 38, 2) } }.Build(new Tuning()); var m = w.Units[0]; var f = w.Units[1];
        for (int i = 0; i < 90; i++) w.Step(); Assert.False(m.Mending); // left to its package it waits until somebody is hurt
        w.Issue(new(0, OrderKind.Ability, [m.Id], f.Pos, f.Id)); for (int i = 0; i < 90; i++) w.Step(); Assert.True(m.Mending); Assert.True(m.MendFor >= w.T.MendWarmUp);
        f.Hp -= 60; float hp = f.Hp; for (int i = 0; i < 30; i++) w.Step(); Assert.InRange(f.Hp - hp, w.T.MendFast * .9f, w.T.MendFast * 1.1f);
    }

    [Fact] public void BandagesRunOutAndOnlyAFewComeBack()
    {
        var w = Field(); w.T.MendSupply = 60; w.T.MendRefill = 3; var m = w.Spawn(UnitKind.Medic, 0, new(10, 16)); var a = Still(w, UnitKind.Shieldbearer, 0, 12, 16); a.Hp = 10; Use(w, m, a.Pos, a.Id); int i = 0;
        while (!m.Out && ++i < 300) w.Step(); Assert.True(m.Out); Assert.Equal(70, a.Hp, .1f); Assert.Contains(w.Events, e => e.Kind == EvKind.MendOut && e.Unit == m.Id); Run(w, .2f); Assert.False(m.Mending); Run(w, 10); Assert.InRange(a.Hp, 75, 70 + 10.4f * w.T.MendRefill);
    }

    /// <summary>Two medics could keep the last man up against three, for ever. With an end to their bandages these fights have one too. Two shield walls face to face are not among them: three against three take 109 seconds without a single medic.</summary>
    [Theory, InlineData(UnitKind.Brawler, 6), InlineData(UnitKind.Rifle, 6), InlineData(UnitKind.Harpooner, 3), InlineData(UnitKind.Lobber, 4)]
    public void FightsWithMedicsAndJammersOnBothSidesEnd(UnitKind kind, int n)
    {
        var late = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(1, 13, seed =>
        {
            List<Squad> Side(int team, float x) => [new(team, kind, n, x, 16) { Package = Packages.Usual(kind, team == 1), PerRow = 5 }, new(team, UnitKind.Medic, 2, x, 16) { Package = Packages.Usual(UnitKind.Medic, team == 1), PerRow = 5 }, new(team, UnitKind.Jammer, 1, x, 16) { Package = Packages.Usual(UnitKind.Jammer, team == 1), PerRow = 5 }];
            var w = new Scenario { Id = "end", Width = 50, Height = 32, TimeLimit = 120, Squads = [.. Side(0, 12), .. Side(1, 38).Select(q => q with { Attack = new(10, 16) })] }.Build(new Tuning(), (ulong)seed, .5f, q => q.Package);
            for (; w.Winner < 0; w.Step()) if (w.Tick % 15 == 0 && w.Units.Where(u => u.Team == 0 && u.Order.Kind == OrderKind.Idle).Select(u => u.Id).ToArray() is { Length: > 0 } ids && w.Units.FirstOrDefault(u => u.Team == 1) is { } foe) w.Issue(new(0, OrderKind.Attack, ids, foe.Pos));
            if (w.Time > 100) late.Add($"{seed}: {w.Time:0}s, left {string.Join(" ", w.Units.Select(u => $"{u.Team}{u.Kind}"))}");
        });
        Assert.True(late.IsEmpty, string.Join("\n", late));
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
    const float Beats = .6f, LosesTo = .35f;
    [Fact] public void KegsBeatCrowdsAndLoseToSpacingAndShields()
    {
        Matchup.Entry[] kegs = [E(UnitKind.Keg, 10, Packages.RollIn())];
        Assert.True(Rate("kegs v brawlers", kegs, [E(UnitKind.Brawler, 6, Packages.Chaser())]) >= Beats); Assert.True(Rate("kegs v runners", kegs, [E(UnitKind.Runner, 11, Packages.Chaser())]) >= Beats);
        Assert.True(Rate("kegs v rifles in loose order", kegs, [E(UnitKind.Rifle, 9, Packages.LooseOrder())]) <= LosesTo); Assert.True(Rate("kegs v shieldbearers", [E(UnitKind.Keg, 9, Packages.RollIn())], [E(UnitKind.Shieldbearer, 4, Packages.Chaser())]) <= LosesTo);
        Assert.True(Rate("kegs at the nearest thing v idle rifles", [E(UnitKind.Keg, 10, Packages.ShortFuse())], [E(UnitKind.Rifle, 9, null)]) + .3f < Rate("kegs at the crowd v idle rifles", kegs, [E(UnitKind.Rifle, 9, null)]));
    }
    [Fact] public void HarpoonersBeatLobbersAndKitersAndLoseToSidestepsAndShields()
    {
        Matchup.Entry[] hooks = [E(UnitKind.Harpooner, 4, Packages.HookAndHaul())];
        Assert.True(Rate("harpooners v lobbers", hooks, [E(UnitKind.Lobber, 3, Packages.Gunner())]) >= Beats); Assert.True(Rate("harpooners v kiting rifles", hooks, [E(UnitKind.Rifle, 7, Packages.Kite())]) >= Beats);
        Assert.True(Rate("harpooners v rifles that sidestep", hooks, [E(UnitKind.Rifle, 7, Packages.LooseOrder())]) <= LosesTo); Assert.True(Rate("harpooners v shieldbearers", hooks, [E(UnitKind.Shieldbearer, 4, Packages.Chaser())]) <= LosesTo);
    }
    [Fact] public void MedicsHelpInLongFightsAndLoseToFocusedDamage()
    {
        Matchup.Entry[] With(Package p) => [E(UnitKind.Shieldbearer, 4, Packages.Chaser()), E(UnitKind.Medic, 2, p)]; Matchup.Entry[] brawlers = [E(UnitKind.Brawler, 8, Packages.Chaser())];
        Assert.True(Rate("shieldbearers and medics v brawlers", With(Packages.PatchUp()), brawlers) >= Beats); Assert.True(Rate("shieldbearers and medics v encircling brawlers", With(Packages.PatchUp()), [E(UnitKind.Brawler, 8, Packages.Encircle())]) <= LosesTo);
    }
    [Fact] public void JammersBeatPackagesAndDoNothingAgainstUnitsThatNeedNone()
    {
        Matchup.Entry[] kiters = [E(UnitKind.Rifle, 11, Packages.Kite())];
        float with = Rate("four shieldbearers and a jammer v kiting rifles", [E(UnitKind.Shieldbearer, 4, Packages.Chaser()), E(UnitKind.Jammer, 1, Packages.Blackout())], kiters), without = Rate("five shieldbearers v kiting rifles", [E(UnitKind.Shieldbearer, 5, Packages.Chaser())], kiters);
        Assert.True(with >= Beats && without <= LosesTo, $"{with:0%} with, {without:0%} without"); Assert.True(Rate("kiting rifles and their own jammer v brawlers", [E(UnitKind.Rifle, 8, Packages.Kite()), E(UnitKind.Jammer, 1, Packages.Blackout())], [E(UnitKind.Brawler, 7, Packages.Chaser())]) <= LosesTo);
    }

    static Story Told(int seed, params Squad[] squads)
    {
        var w = new Scenario { Id = "told", Width = 50, Height = 32, TimeLimit = 90, Squads = squads.ToList() }.Build(new(), (ulong)seed, .5f, q => q.Package); var r = new Recording(); r.Add(w); w.Issue(new(0, OrderKind.Attack, w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(), new(40, 16)));
        while (w.Winner < 0) { w.Step(); r.Add(w); } return Story.Of(r, w.T, w.Winner);
    }
    [Fact] public void TheStorySaysWhatBecameOfTheHooks()
    {
        Squad us = new(0, UnitKind.Harpooner, 4, 12, 16) { Package = Packages.HookAndHaul(), PerRow = 5, Group = 1 }; Squad Foe(UnitKind k, int n, Package p) => new(1, k, n, 38, 16) { Package = p, Attack = new(10, 16), PerRow = 5 };
        void Says(string what, Squad foe, bool won, string line)
        {
            var told = Enumerable.Range(1, 4).Select(i => Told(i, us, foe)).ToList(); foreach (var s in told) log.WriteLine($"{what}, {(s.Won ? "won" : "lost")}: {string.Join(" / ", s.Lines)}");
            Assert.Contains(told, s => s.Won == won && s.Lines.Any(l => l.Contains("hooks") && l.Contains(line)));
        }
        Says("shieldbearers", Foe(UnitKind.Shieldbearer, 4, Packages.Chaser()), false, "Shields turned"); Says("rifles that step aside", Foe(UnitKind.Rifle, 7, Packages.LooseOrder()), false, "They step out of a hook's way"); Says("lobbers", Foe(UnitKind.Lobber, 3, Packages.Gunner()), true, "of them caught somebody");
    }
}
