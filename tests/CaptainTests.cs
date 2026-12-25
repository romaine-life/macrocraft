using System.Numerics; using Macrocraft.Sim; using Xunit;
/// <summary>Captains: what makes each one blow his horn, what a charge does, and that no single way of standing suits both flags.</summary>
public class CaptainTests
{
    static readonly Package Back = Named(Packages.Kite(5.75f), "Long kite");
    static Package Named(Package p, string name) { p.Name = name; return p; }

    static World Fight(Flag f, Package p, Action<World>? watch = null, ulong seed = 1, float jitter = 0, Tuning? tuning = null)
    {
        var s = new Scenario { Id = "t", Width = 48, Height = 32, TimeLimit = 120 };
        s.Squads.Add(new(0, UnitKind.Rifle, 11, 14, 16) { Group = 1 }); s.Squads.Add(new(1, UnitKind.Brawler, 6, 38, 16) { Attack = new(12, 16), Delay = 1, Package = Packages.Chaser(), Captain = f });
        var w = s.Build(tuning ?? new Tuning(), seed, jitter, q => q.Team == 0 ? p : q.Package); w.Issue(new(0, OrderKind.Attack, w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(), new(38, 16)));
        while (w.Winner < 0) { w.Step(); watch?.Invoke(w); } return w;
    }
    static int Horns(Flag f, Package p) { int n = 0; Fight(f, p, w => n += w.Events.Count(e => e.Kind == EvKind.HornBlown)); return n; }

    [Fact] public void HoundsChargeOnlyThoseWhoGiveGround() { Assert.True(Horns(Flag.Hound, Back) > 0); Assert.Equal(0, Horns(Flag.Hound, Packages.HoldTheLine())); }
    [Fact] public void RamsChargeOnlyThoseWhoStand() { Assert.True(Horns(Flag.Ram, Packages.HoldTheLine()) > 0); Assert.Equal(0, Horns(Flag.Ram, Back)); }

    /// <summary>The heart of it: one army, two flags, opposite answers.</summary>
    [Theory, InlineData(Flag.Hound), InlineData(Flag.Ram)]
    public void TheRightPackageIsTheOtherOneUnderTheOtherFlag(Flag f)
    {
        int back = 0, hold = 0; for (ulong i = 1; i <= 20; i++) { if (Fight(f, Back, null, i, .4f).Winner == 0) back++; if (Fight(f, Packages.HoldTheLine(), null, i, .4f).Winner == 0) hold++; }
        var (right, wrong) = f == Flag.Hound ? (hold, back) : (back, hold); Assert.True(right >= 17, $"right answer won {right} of 20"); Assert.True(wrong <= 3, $"wrong answer won {wrong} of 20");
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
        (Vector2, float, float, float, float)[] Now(World x) => x.Units.Select(u => (u.Pos, u.Hp, u.Charge, u.Worn, u.Giving)).ToArray();
        while (w.Winner < 0) { w.Step(); seen.Add(Now(w)); if (copy != null) { copy.Step(); Assert.Equal(Now(w), Now(copy)); } else if (w.Units.Any(u => u.Charge > 0)) copy = w.Fork(); }
        Assert.NotNull(copy); foreach (int at in new[] { 60, 150, 250, seen.Count }) if (at <= seen.Count) Assert.Equal(seen[at - 1], Now(World.Rerun(s, new Tuning(), w.Log, at)));
    }

    [Fact] public void RulesSeeAChargeOnceTheHornGoesUpAndThatTheyAreWornOutAfter()
    {
        // Units make up their minds before the horns move on, so what they see is how things stood a step earlier.
        bool up = false, worn = false, before = false; var p = Back.Clone(); p.Attack.Insert(1, new(Act.HoldStill, new Condition(Cond.TargetWorn))); p.Attack.Insert(1, new(Act.HoldStill, new Condition(Cond.EnemyCharging, 14)));
        Fight(Flag.Hound, p, tuning: new Tuning { ChargeTime = 1 }, watch: w => { bool see = w.Units.Any(u => u.Team == 0 && u.RuleIndex == 1); up |= see; Assert.True(!see || before); before = w.Units.Any(u => u.Charge > 0) || w.Horns.Any(h => h.Raised); worn |= w.Units.Any(u => u.Team == 0 && u.RuleIndex == 2); }); Assert.True(up); Assert.True(worn);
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
}
