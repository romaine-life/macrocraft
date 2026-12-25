using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
/// <summary>Captains: what makes each one blow his horn, what a charge does, and that no single way of standing suits both flags.</summary>
public class CaptainTests(ITestOutputHelper log)
{
    static readonly Package Back = Named(Packages.Kite(5.75f), "Long kite");
    static Package Named(Package p, string name) { p.Name = name; return p; }

    static World Fight(Flag f, Package p, Action<World>? watch = null, ulong seed = 1, float jitter = 0, Tuning? tuning = null, int brawlers = 8)
    {
        var s = new Scenario { Id = "t", Width = 48, Height = 32, TimeLimit = 120 };
        s.Squads.Add(new(0, UnitKind.Rifle, 11, 14, 16) { Group = 1 }); s.Squads.Add(new(1, UnitKind.Brawler, brawlers, 38, 16) { Attack = new(12, 16), Delay = 1, Package = Packages.Chaser(), Captain = f });
        var w = s.Build(tuning ?? new Tuning(), seed, jitter, q => q.Team == 0 ? p : q.Package); w.Issue(new(0, OrderKind.Attack, w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(), new(38, 16)));
        while (w.Winner < 0) { w.Step(); watch?.Invoke(w); } return w;
    }
    static int Horns(Flag f, Package p) { int n = 0; Fight(f, p, w => n += w.Events.Count(e => e.Kind == EvKind.HornBlown)); return n; }
    static int[] Ours(World w) => w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray();

    [Fact] public void HoundsChargeOnlyThoseWhoGiveGround() { Assert.True(Horns(Flag.Hound, Back) > 0); Assert.Equal(0, Horns(Flag.Hound, Packages.HoldTheLine())); }
    [Fact] public void RamsChargeOnlyThoseWhoStand() { Assert.True(Horns(Flag.Ram, Packages.HoldTheLine()) > 0); Assert.Equal(0, Horns(Flag.Ram, Back)); }

    /// <summary>The heart of it: one army, two flags, opposite answers.</summary>
    [Theory, InlineData(Flag.Hound), InlineData(Flag.Ram)]
    public void TheRightPackageIsTheOtherOneUnderTheOtherFlag(Flag f)
    {
        int back = 0, hold = 0; for (ulong i = 1; i <= 20; i++) { if (Fight(f, Back, null, i, .4f).Winner == 0) back++; if (Fight(f, Packages.HoldTheLine(), null, i, .4f).Winner == 0) hold++; }
        var (right, wrong) = f == Flag.Hound ? (hold, back) : (back, hold); Assert.True(right >= 17, $"right answer won {right} of 20"); Assert.True(wrong <= 6, $"wrong answer won {wrong} of 20");
    }

    /// <summary>Six men walk straight at the Hound's man, which takes them away from the Ram's man behind them. Nobody gives ground to the one and nobody stands up to the other, so neither has a reason to blow, and each reads the same whether the other one is there or not.</summary>
    [Fact] public void TwoCaptainsNearTheSameMenDoNotSpoilEachOthersReading()
    {
        List<float> Read(Flag whose, params Flag[] flags)
        {
            var s = new Scenario { Id = "t", Width = 70, Height = 30, ClearDay = true, Squads = { new(0, UnitKind.Shieldbearer, 6, 30, 15) { Group = 1 } } }; foreach (var f in flags) s.Squads.Add(new(1, UnitKind.Shieldbearer, 1, f == Flag.Hound ? 38.5f : 27.5f, 15) { Captain = f, Package = new() { LeftAlone = { new(Act.HoldStill) } } });
            var w = s.Build(new Tuning()); w.Issue(new(0, OrderKind.Move, Ours(w), new(36, 15))); var read = new List<float>(); while (w.Time < 2.5f) { w.Step(); Assert.DoesNotContain(w.Events, e => e.Kind == EvKind.HornRaised); read.Add(w.Horns.Single(h => h.Flag == whose).Giving); } return read;
        }
        // After two seconds they bump into the Hound's man, if he is there, and then they no longer walk alike.
        foreach (var f in new[] { Flag.Hound, Flag.Ram }) Assert.Equal(Read(f, f).Take(60), Read(f, Flag.Hound, Flag.Ram).Take(60));
    }

    /// <summary>The same as for a captain of your own. Whoever hooks him while his horn is up has stopped the charge, and he cannot lift it on the rope either.</summary>
    [Fact] public void AHookTakesTheHornOutOfHisHands()
    {
        var s = new Scenario { Id = "t", Width = 60, Height = 40, ClearDay = true, Squads = { new(0, UnitKind.Harpooner, 1, 15, 20), new(0, UnitKind.Rifle, 4, 14, 24), new(1, UnitKind.Brawler, 1, 20.5f, 20) { Captain = Flag.Ram } } };
        var w = s.Build(new Tuning()); foreach (var u in w.Units) { u.Order = new() { Kind = OrderKind.Hold }; u.Hp = 1e6f; } var horn = w.Horns[0]; var him = w.Get(horn.Captain)!; int raised = 0, blown = 0, called = 0, caught = -1;
        while (w.Time < 9)
        {
            if (horn.Raised && raised == 1 && called++ == 0) w.Issue(new(0, OrderKind.Ability, [w.Units[0].Id], him.Pos)); bool caughtNow = him.Caught; w.Step(); if (him.HookedBy != 0 && caught < 0) { caught = w.Tick; Assert.Equal(0, blown); }
            foreach (var e in w.Events) if (e.Kind == EvKind.HornRaised) { raised++; Assert.False(caughtNow); } else if (e.Kind == EvKind.HornBlown) { blown++; Assert.Equal(2, raised); } else if (e.Kind == EvKind.HornLowered) Assert.True(him.Caught);
            if (him.Caught) Assert.False(horn.Raised);
        }
        Assert.True(caught > 0, "the hook never caught him"); Assert.True(blown > 0, "once he is free he lifts it again");
    }

    /// <summary>Most people press a key 0.4 to 0.7 seconds after they see something. That has to be enough, and dozing off must not be.</summary>
    [Theory, InlineData(Flag.Hound, .7f, true), InlineData(Flag.Ram, .7f, true), InlineData(Flag.Hound, 2f, false), InlineData(Flag.Ram, 2f, false)]
    public void ChangingYourStanceWhileTheHornIsUpCallsTheChargeOff(Flag f, float late, bool safe)
    {
        var (wrong, right) = f == Flag.Hound ? (Back, Packages.HoldTheLine()) : (Packages.HoldTheLine(), Back); int off = 0, horns = 0;
        for (ulong i = 1; i <= 20; i++)
        {
            int up = -1; bool first = true; Fight(f, wrong, w =>
            {
                foreach (var e in w.Events) if (e.Kind == EvKind.HornRaised && up < 0) up = w.Tick; else if (first && e.Kind is EvKind.HornBlown or EvKind.HornLowered) { if (first) { horns++; if (e.Kind == EvKind.HornLowered) off++; } first = false; }
                if (up >= 0 && w.Tick == up + (int)(late * World.Rate) && Ours(w) is { Length: > 0 } us) w.Issue(new(0, OrderKind.Idle, us, SetsPackage: true, Package: right));
            }, i, .4f);
        }
        Assert.Equal(20, horns); if (safe) Assert.True(off >= 18, $"called off {off} of 20"); else Assert.True(off <= 2, $"called off {off} of 20");
    }

    /// <summary>A wrong stance has to hurt, and still leave a fight to be fought.</summary>
    [Theory, InlineData(Flag.Hound), InlineData(Flag.Ram)]
    public void BeingCaughtByAChargeHurtsWithoutEndingTheFight(Flag f)
    {
        float lost = 0; int n = 0; for (ulong i = 1; i <= 20; i++)
        {
            int blown = -1, had = 0; Fight(f, f == Flag.Hound ? Back : Packages.HoldTheLine(), w =>
            {
                if (blown < 0 && w.Events.Any(e => e.Kind == EvKind.HornBlown)) { blown = w.Tick; had = Ours(w).Length; }
                if (blown >= 0 && w.Tick == blown + (int)((w.T.ChargeTime + .3f) * World.Rate)) { lost += (had - Ours(w).Length) / 11f; n++; }
            }, i, .4f, null, 7);
        }
        Assert.True(n >= 15); Assert.InRange(lost / n, .25f, .6f);
    }

    static World Baited(ulong seed, int brawlers, Action<World>? watch = null)
    {
        var s = new Scenario { Id = "t", Width = 48, Height = 32, TimeLimit = 120 };
        s.Squads.Add(new(0, UnitKind.Rifle, 11, 14, 16) { Group = 1 }); s.Squads.Add(new(1, UnitKind.Brawler, brawlers, 38, 16) { Attack = new(12, 16), Delay = 1, Package = Packages.Chaser(), Captain = Flag.Hound });
        return Baiter.Play(s.Build(new Tuning(), seed, .4f, q => q.Team == 0 ? null : q.Package), Back, Packages.HoldTheLine(), watch);
    }

    /// <summary>One rifle gives ground under his nose while the others stay out of his sight: he blows for that one alone.</summary>
    [Fact] public void ABaitWastesTheWholeChargeOnOneRifle()
    {
        int horns = 0, lost = 0; for (ulong i = 1; i <= 20; i++)
        {
            int blown = -1; Baited(i, 10, w => { if (blown < 0 && w.Events.Any(e => e.Kind == EvKind.HornBlown)) { blown = w.Tick; horns++; } if (blown >= 0 && w.Tick == blown + (int)((w.T.ChargeTime + .3f) * World.Rate)) lost += 11 - Ours(w).Length; });
        }
        log.WriteLine($"{horns} charges cost {lost} rifles"); Assert.Equal(20, horns); Assert.True(lost <= 30, $"20 charges cost {lost} rifles");
    }

    /// <summary>Too many to stand against and a flag that punishes backing off: none of these packages wins more than now and then. Somebody who sends a bait and strikes while they are worn out does.</summary>
    [Fact] public void ACarefulPersonWhoBaitsWinsWhatThePackagesLose()
    {
        int by = 0; for (ulong i = 1; i <= 20; i++) if (Baited(i, 10).Winner == 0) by++;
        var best = CaptainWays.All.Select(p => (p.Name, Won: Enumerable.Range(1, 20).Count(i => Fight(Flag.Hound, p, null, (ulong)i, .4f, null, 10).Winner == 0))).MaxBy(x => x.Won);
        log.WriteLine($"baited {by} of 20, best package {best.Name} {best.Won} of 20"); Assert.True(by >= 17, $"baiting won {by} of 20"); Assert.True(best.Won <= 6, $"{best.Name} won {best.Won} of 20");
    }

    [Fact] public void AChargeWearsThemOut()
    {
        // A short charge, so the fight is still going when it ends.
        bool charged = false, worn = false; Fight(Flag.Hound, Back, tuning: new Tuning { ChargeTime = 1 }, watch: w => { foreach (var u in w.Units) if (u.Team == 1) { charged |= u.Charge > 0; if (u.Worn > 0) { worn = true; Assert.True(u.Charge <= 0); } } }); Assert.True(charged && worn);
    }

    [Fact] public void TheHornDiesWithTheCaptain()
    {
        int after = 0; bool dead = false;
        Fight(Flag.Hound, Back, w => { if (!dead) { var c = w.Units.FirstOrDefault(u => u.IsCaptain); if (c != null) { c.Hp = 0; dead = true; } } else after += w.Events.Count(e => e.Kind == EvKind.HornBlown); });
        Assert.True(dead); Assert.Equal(0, after);
    }

    [Fact] public void ReplaysAndCopiesStayExactWithCaptains()
    {
        var s = new Scenario { Id = "t", Width = 48, Height = 32, TimeLimit = 120 }; s.Squads.Add(new(0, UnitKind.Rifle, 9, 14, 16) { Group = 1, Package = Back }); s.Squads.Add(new(1, UnitKind.Brawler, 6, 38, 16) { Attack = new(12, 16), Package = Packages.Chaser(), Captain = Flag.Hound });
        var w = s.Build(new Tuning()); var seen = new List<(Vector2, float, float, float, float)[]>(); World? copy = null; w.Issue(new(0, OrderKind.Attack, w.StartGroups[1].ToArray(), new(30, 16)));
        (Vector2, float, float, float, float)[] Now(World x) => x.Units.Select(u => (u.Pos, u.Hp, u.Charge, u.Worn, x.Horns[0].Gave.GetValueOrDefault(u.Id))).ToArray();
        while (w.Winner < 0) { w.Step(); seen.Add(Now(w)); if (copy != null) { copy.Step(); Assert.Equal(Now(w), Now(copy)); } else if (w.Units.Any(u => u.Charge > 0)) copy = w.Fork(); }
        Assert.NotNull(copy); foreach (int at in new[] { 60, 150, 250, seen.Count }) if (at <= seen.Count) Assert.Equal(seen[at - 1], Now(World.Rerun(s, new Tuning(), w.Log, at)));
    }

    /// <summary>A rule that could hear the horn would do the opposite whenever it goes up, and call off every charge under either flag.</summary>
    [Fact] public void RulesSeeAChargeAndThatTheyAreWornOutButNeverARaisedHorn()
    {
        // Units make up their minds before the horns move on, so what they see is how things stood a step earlier.
        bool saw = false, worn = false, charge = false, up = false, quiet = false; var p = Back.Clone(); p.Attack.Insert(1, new(Act.HoldStill, new Condition(Cond.TargetWorn))); p.Attack.Insert(1, new(Act.HoldStill, new Condition(Cond.EnemyCharging, 14)));
        Fight(Flag.Hound, p, tuning: new Tuning { ChargeTime = 1 }, watch: w => { bool see = w.Units.Any(u => u.Team == 0 && u.RuleIndex == 1); saw |= see; Assert.True(!see || charge); quiet |= up && !charge && !see; charge = w.Units.Any(u => u.Charge > 0); up = w.Horns.Any(h => h.Raised); worn |= w.Units.Any(u => u.Team == 0 && u.RuleIndex == 2); });
        Assert.True(saw); Assert.True(worn); Assert.True(quiet);
    }

    /// <summary>What the pictures are drawn from says what the fight knows.</summary>
    [Fact] public void FramesShowTheFlagTheHornAndTheCharge()
    {
        bool up = false, charge = false, gone = false; Fight(Flag.Hound, Back, w =>
        {
            var f = Frame.Of(w); var h = w.Horns[0]; bool lives = w.Get(h.Captain) != null; Assert.Equal(lives ? 1 : 0, f.Horns.Length); Assert.Equal(lives ? 1 : 0, f.Units.Count(u => u.Captain)); gone |= !lives;
            foreach (var u in f.Units) { Assert.Equal(u.Team == 1 && lives ? Flag.Hound : Flag.None, u.Flag); Assert.Equal(lives && h.Raised && u.Team == 1, u.Horn > 0); up |= u.Horn > 0; charge |= u.Charging > 0; }
        });
        Assert.True(up && charge);
    }

    /// <summary>Several blocks can follow one captain, and then they all charge on his horn.</summary>
    [Fact] public void ABandOfBlocksFollowsOneCaptain()
    {
        var s = new Scenario { Id = "t", Width = 48, Height = 32, TimeLimit = 60 }; s.Squads.Add(new(0, UnitKind.Rifle, 8, 14, 16) { Package = Back });
        s.Squads.Add(new(1, UnitKind.Shieldbearer, 2, 34, 16) { Attack = new(12, 16), Band = 1 }); s.Squads.Add(new(1, UnitKind.Rifle, 4, 37, 16) { Attack = new(12, 16), Band = 1, Captain = Flag.Hound }); s.Squads.Add(new(1, UnitKind.Brawler, 1, 37, 26));
        var w = s.Build(new Tuning()); Assert.Single(w.Horns); Assert.Equal(6, w.Horns[0].Men.Count); Assert.Equal(UnitKind.Rifle, w.Get(w.Horns[0].Captain)!.Kind); Assert.Single(w.Units, u => u.IsCaptain); Assert.Null(w.Units[^1].Horn);
        w.Horns[0].Raise = World.Dt; w.Step(); Assert.Equal(6, w.Units.Count(u => u.Charge > 0));
    }

    [Fact] public void ALabMatchupCanGiveEitherSideACaptain()
    {
        var m = Matchup.Default(); m.Theirs.Add(new() { Kind = UnitKind.Rifle, Count = 3 }); m.TheirFlag = Flag.Ram; m = Matchup.FromJson(m.ToJson()); var w = m.Build().Scenario.Build(new Tuning()); var h = Assert.Single(w.Horns); Assert.Equal((1, Flag.Ram, 9), (h.Team, h.Flag, h.Men.Count)); Assert.Equal(UnitKind.Brawler, w.Get(h.Captain)!.Kind);
        m.OurFlag = Flag.Hound; m.TheirFlag = Flag.None; w = m.Build().Scenario.Build(new Tuning()); Assert.Equal(0, Assert.Single(w.Horns).Team);
    }

    /// <summary>The story of a loss names the charge, with the flag, the moment and the dead as they were, and only where the fight would have gone better without it.</summary>
    [Theory, InlineData(Flag.Hound), InlineData(Flag.Ram), InlineData(Flag.None)]
    public void TheLossStoryTellsWhichFlagWasMisread(Flag f)
    {
        var t = new Tuning(); var rec = new Recording(); int up = -1, blown = -1, died = 0; var s = new Scenario { Id = "t", Width = 48, Height = 32, TimeLimit = 120 };
        s.Squads.Add(new(0, UnitKind.Rifle, 11, 14, 16) { Group = 1, Package = f == Flag.Ram ? Packages.HoldTheLine() : Back }); s.Squads.Add(new(1, UnitKind.Brawler, f == Flag.None ? 16 : 8, 38, 16) { Attack = new(12, 16), Delay = 1, Package = Packages.Chaser(), Captain = f });
        var w = s.Build(t); rec.Add(w); w.Issue(new(0, OrderKind.Attack, w.StartGroups[1].ToArray(), new(38, 16)));
        while (w.Winner < 0)
        {
            int had = Ours(w).Length; w.Step(); rec.Add(w); if (blown >= 0 && w.Tick <= blown + 4 * World.Rate) died += had - Ours(w).Length;
            foreach (var e in w.Events) if (blown < 0) { if (e.Kind == EvKind.HornRaised) up = w.Tick; else if (e.Kind == EvKind.HornBlown) blown = w.Tick; }
        }
        Assert.Equal(1, w.Winner); var q = new Inquest(s, t, w.Log, rec, rec.Frames.Count - 1, []); var story = q.Hold(); log.WriteLine(string.Join(" / ", story.Lines)); foreach (var x in q.Tried) log.WriteLine($"{x.Kind} {x.Mean:0.00} {x.Passed} {x.Text}");
        if (f == Flag.None) { Assert.DoesNotContain(story.Lines, l => l.Contains("captain")); return; }
        Assert.Equal(Fault.Horn, story.Cause?.Kind); Assert.Contains($"You {(f == Flag.Hound ? "gave" : "stood your")} ground at {up / World.Rate / 60}:{up / World.Rate % 60:00} while their captain flew a {(f == Flag.Hound ? "hound" : "ram")}. He charged, and you lost {died} in the next 4 seconds.", story.Lines);
    }
}
