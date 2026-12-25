using System.Numerics; using Macrocraft.Sim; using Xunit;

/// <summary>What counts towards a mark, and what does not. Which marks a fight has is found by `tools/balance -- marks`, so nothing here depends on any one fight.</summary>
public class MasteryTests
{
    static readonly Package Hold = new() { Name = "Hold", Reflexes = { new(Act.HoldStill) } };
    static World Field() => new(new Map(60, 30, []), new Tuning()) { TimeLimit = 9999 };
    static Unit[] Men(World w, int n, UnitKind k = UnitKind.Rifle, int team = 0, float x = 10) => Enumerable.Range(0, n).Select(i => w.Spawn(k, team, new Vector2(x, 6 + i * 2))).ToArray();
    static int[] Ids(params Unit[] us) => us.Select(u => u.Id).ToArray();
    static Deeds Run(World w, float seconds, Deeds? d = null, Action<World>? each = null) { d ??= new(); for (int i = 0; i < seconds * World.Rate; i++) { each?.Invoke(w); w.Step(); d.See(w); } return d; }
    static bool Open(Deeds d, Mark m, int bar = 0) => d.Open(new(m, bar)) && (m == Mark.QuickKeys || d.Met(new(m, bar)));

    [Fact] public void ByHandIsLostWithTheFirstSecondOfAPackage()
    {
        var w = Field(); var us = Men(w, 4); var d = Run(w, 2); Assert.True(Open(d, Mark.ByHand)); w.Issue(new(0, OrderKind.Idle, Ids(us[0]), SetsPackage: true, Package: Hold)); Run(w, 1, d); Assert.False(Open(d, Mark.ByHand));
        w.Issue(new(0, OrderKind.Idle, Ids(us[0]), SetsPackage: true)); Run(w, 1, d); Assert.False(Open(d, Mark.ByHand)); Assert.InRange(d.Packed, .05f, .08f);
    }
    [Fact] public void TryingAPackageBeforeTheClockStartsCostsNothing()
    {
        var w = Field(); var us = Ids(Men(w, 4)); w.Issue(new(0, OrderKind.Idle, us, SetsPackage: true, Package: Hold)); w.Flush(); w.Issue(new(0, OrderKind.Idle, us, SetsPackage: true)); w.Issue(new(0, OrderKind.Move, us, new(20, 10))); w.Flush();
        var d = Run(w, 1); Assert.True(Open(d, Mark.ByHand));
    }
    [Fact] public void ByHandMeansNoBuildPlan()
    {
        var w = Field(); Men(w, 2); var d = Run(w, 1); Assert.True(Open(d, Mark.ByHand)); w.Bases[0].Plan = new BuildPlan { Lines = { new() { Do = PlanAct.Train, Make = UnitKind.Rifle } } }; Run(w, .1f, d); Assert.False(Open(d, Mark.ByHand));
    }
    /// <summary>The clock shows whole seconds, so an order given while it says 0:05 is still in time.</summary>
    [Theory, InlineData(0, true), InlineData(5.9f, true), InlineData(6.1f, false)] public void HandsOffLooksAtTheClockAsItIsShown(float at, bool open)
    {
        var w = Field(); var us = Ids(Men(w, 2)); var d = Run(w, at); w.Issue(new(0, OrderKind.Move, us, new(20, 10))); Run(w, 1, d); Assert.Equal(open, Open(d, Mark.HandsOff)); Assert.Equal(open ? 0 : 1, d.Late);
    }
    [Fact] public void NumberingASquadIsNotAnOrderButAPackageKeyIs()
    {
        var w = Field(); var us = Ids(Men(w, 2)); var d = Run(w, 8); w.Issue(new(0, OrderKind.Idle, us, Group: 3)); w.Issue(new(1, OrderKind.Idle, [])); Run(w, 1, d); Assert.True(Open(d, Mark.HandsOff));
        w.Issue(new(0, OrderKind.Idle, us, SetsPackage: true, Package: Hold)); Run(w, 1, d); Assert.False(Open(d, Mark.HandsOff));
    }
    [Fact] public void CleanCountsFallenSoldiersAndNothingElse()
    {
        var w = Field(); var us = Men(w, 3); var keg = w.Spawn(UnitKind.Keg, 0, new(40, 25)); var foe = Men(w, 2, team: 1, x: 50); var d = Run(w, .5f); keg.Hp = 0; foe[0].Hp = 0; Run(w, .5f, d); Assert.Equal(0, d.Lost); Assert.True(Open(d, Mark.Clean));
        us[0].Hp = 0; Run(w, .5f, d); Assert.Equal(1, d.Lost); Assert.False(Open(d, Mark.Clean)); Assert.True(Open(d, Mark.Clean, 1)); us[1].Hp = 0; Run(w, .5f, d); Assert.False(Open(d, Mark.Clean, 1));
    }
    [Fact] public void LeanCountsEveryRuleOnceAndNoneThatIsOff()
    {
        var w = Field(); var us = Men(w, 6); Package Two(string name, bool on) => new() { Name = name, Attack = { new(Act.AimNearest) }, Reflexes = { new(Act.HoldStill), new(Act.Dodge) { On = on } } };
        w.Issue(new(0, OrderKind.Idle, Ids(us[0], us[1]), SetsPackage: true, Package: Two("One", false))); w.Issue(new(0, OrderKind.Idle, Ids(us[2]), SetsPackage: true, Package: Two("Same rules, another name", false))); var d = Run(w, 1); Assert.Equal(2, d.Rules); Assert.True(Open(d, Mark.Lean, 2)); Assert.False(Open(d, Mark.Lean, 1));
        w.Issue(new(0, OrderKind.Idle, Ids(us[3]), SetsPackage: true, Package: Two("Three rules", true))); Run(w, 1, d); Assert.Equal(5, d.Rules); w.Issue(new(0, OrderKind.Idle, Ids(us), SetsPackage: true)); Run(w, 1, d); Assert.Equal(5, d.Rules);
    }
    /// <summary>The package in the hands of the one who hit last gets the kill, twice the same rules are one package, and by hand nobody gets one.</summary>
    [Fact] public void QuickKeysCountsThePackagesThatTookSomebodyDown()
    {
        var w = Field(); var us = Men(w, 4); var foes = Men(w, 5, UnitKind.Brawler, 1, 13); foreach (var e in foes) { e.Hp = 4; e.S = new() { Name = e.S.Name, Hp = 95, Speed = 0, Damage = 0 }; } Package One(string name, Act a) => new() { Name = name, Attack = { new(a) } }; MarkGoal two = new(Mark.QuickKeys, 2);
        void Give(Package? p) => w.Issue(new(0, OrderKind.Idle, Ids(us), SetsPackage: true, Package: p)); Deeds Until(int down, Deeds d) { for (int i = 0; i < 30 * World.Rate && foes.Count(e => e.Hp <= 0) < down; i++) { var target = foes.First(e => e.Hp > 0); w.Issue(new(0, OrderKind.AttackUnit, Ids(us), Target: target.Id)); w.Step(); d.See(w); } return d; }
        var d = Until(1, new()); Assert.Equal(0, d.Felled); Assert.True(d.Open(two)); Assert.False(d.Met(two)); Assert.Equal(1, d.Short(two, 4)); Give(One("One", Act.AimNearest)); Until(2, d); Assert.Equal(1, d.Felled); Assert.Equal(.5f, d.Short(two, 4));
        Give(One("Another name", Act.AimNearest)); Until(3, d); Assert.Equal(1, d.Felled); Give(One("Two", Act.AimWeakest)); Until(4, d); Assert.Equal(2, d.Felled); Assert.True(d.Met(two)); Assert.Equal(0, d.Short(two, 4));
    }
    [Fact] public void ASlowGameIsRemembered() { var w = Field(); Men(w, 1); w.T.GameSpeed = .5f; var d = Run(w, .5f); w.T.GameSpeed = 1; Run(w, .5f, d); Assert.True(d.Slowed); }
    [Fact] public void SwiftLastsAsLongAsTheClockShowsIt() { var w = Field(); Men(w, 1); var d = Run(w, 4.9f); Assert.True(Open(d, Mark.Swift, 4)); Run(w, .2f, d); Assert.False(Open(d, Mark.Swift, 4)); }

    [Fact] public void TheNearestMarkIsTheOneThatNeededTheLeast()
    {
        var w = Field(); var us = Men(w, 10); var d = Run(w, 10, new(), w => { if (w.Tick % 15 == 0) w.Issue(new(0, OrderKind.Move, Ids(us), new(20, 10))); }); us[0].Hp = us[1].Hp = 0; Run(w, .1f, d);
        MarkGoal clean = new(Mark.Clean, 1), hands = new(Mark.HandsOff), swift = new(Mark.Swift, 5); Assert.True(d.Short(clean, 10) < d.Short(hands, 10)); Assert.True(d.Short(hands, 10) < d.Short(swift, 10)); Assert.Equal(0, d.Short(new(Mark.Clean, 2), 10));
    }
    [Fact] public void WhatWasMissingReadsWell()
    {
        var d = new Deeds { Lost = 3, Late = 1, Time = 24.7f }; Assert.Equal("You lost 3. Lose 2 at most.", Mastery.Missing(new(Mark.Clean, 2), d)); Assert.Equal("You lost 3. Lose nobody.", Mastery.Missing(new(Mark.Clean), d));
        Assert.Equal("You gave one order after 0:05.", Mastery.Missing(new(Mark.HandsOff), d)); d.Late = 7; Assert.Equal("You gave 7 orders after 0:05.", Mastery.Missing(new(Mark.HandsOff), d)); d.Rules = 6; Assert.Equal("You used 6 rules. Use 3 at most.", Mastery.Missing(new(Mark.Lean, 3), d)); Assert.Equal("None of your packages had a kill. It takes 3.", Mastery.Missing(new(Mark.QuickKeys, 3), d)); Assert.Equal("Win it 2 seconds sooner.", Mastery.Missing(new(Mark.Swift, 22), d)); Assert.Equal("Win it 1 second sooner.", Mastery.Missing(new(Mark.Swift, 23), d));
    }

    /// <summary>A mark was proved for one fight and one set of numbers. If either changes it may have become impossible, so it is gone until it has been proved again.</summary>
    [Fact] public void AFightThatHasChangedHasNoMarks()
    {
        static Scenario Copy(Scenario s) { var c = new Scenario(); foreach (var f in typeof(Scenario).GetFields().Where(f => !f.IsStatic)) f.SetValue(c, f.GetValue(s)); return c; }
        foreach (var s in Campaign.All) { uint print = Mastery.Print(s, new()); Assert.Equal(print, Mastery.Print(Copy(s), new())); var more = Copy(s); more.Squads = [.. s.Squads, new(1, UnitKind.Runner, 1, 5, 5)]; Assert.NotEqual(print, Mastery.Print(more, new())); Assert.Empty(Mastery.Of(more)); var t = new Tuning(); t[UnitKind.Rifle].Damage += 1; Assert.NotEqual(print, Mastery.Print(s, t)); }
        var here = System.Globalization.CultureInfo.CurrentCulture; try { uint print = Mastery.Print(Campaign.All[1], new()); System.Globalization.CultureInfo.CurrentCulture = new("de-DE"); Assert.Equal(print, Mastery.Print(Campaign.All[1], new())); } finally { System.Globalization.CultureInfo.CurrentCulture = here; }
    }

    /// <summary>What the prover may write: never more than three, never the same twice.</summary>
    [Fact] public void NoFightHasMoreThanThreeMarks() => Assert.All(Mastery.Table, x => { Assert.InRange(x.Value.Goals.Length, 0, 3); Assert.Equal(x.Value.Goals.Length, x.Value.Goals.Select(g => g.Mark).Distinct().Count()); Assert.NotEqual(0u, x.Value.Proved); });
}
