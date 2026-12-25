using System.Numerics; using Macrocraft.Sim; using Xunit;

/// <summary>Gates, the enemies who want to get through them, the ones who lead you away, and fights against the clock.</summary>
public class GateTests
{
    static World Road(int spare, params Squad[] squads)
    {
        var s = new Scenario { Width = 50, Height = 30, Gates = [new(0, 10, 2, 10)], LetPast = spare }; foreach (var q in squads) s.Squads.Add(q); return s.Build(new Tuning());
    }
    static void Run(World w, float seconds) { for (int i = 0; i < seconds * World.Rate && w.Winner < 0; i++) w.Step(); }
    /// <summary>The world going on although the fight has been decided, as it does on screen.</summary>
    static void GoOn(World w, float seconds) { Assert.True(w.Winner >= 0); for (int i = 0; i < seconds * World.Rate; i++) w.Step(); }
    /// <summary>Decoys cannot win a fight on their own, so somebody real has to be on the map.</summary>
    static Squad FarOff() => new(1, UnitKind.Rifle, 1, 48, 28);
    static Squad Bystander() => new(0, UnitKind.Rifle, 1, 45, 3);
    static Squad Raiders(int n, float notice = 3.5f) => new(1, UnitKind.Runner, n, 20, 15) { Attack = new(1, 15), Package = Packages.Raider(notice) };

    [Fact] public void WhoeverReachesTheGateIsGoneAndCounted()
    {
        var w = Road(3, Bystander(), Raiders(2)); Run(w, 8); Assert.Equal(2, w.GotAway[1]); Assert.Equal(2, w.Through.Count); Assert.DoesNotContain(w.Units, u => u.Kind == UnitKind.Runner); Assert.Equal(0, w.Winner);
    }

    [Fact] public void OneTooManyThroughLosesTheFight() { var w = Road(1, Bystander(), Raiders(2)); Run(w, 8); Assert.Equal(1, w.Winner); }

    [Fact] public void ACanvasCartNeverCounts()
    {
        var w = Road(0, Bystander(), new Squad(1, UnitKind.Decoy, 1, 6, 15) { Attack = new(1, 15) }, FarOff()); Run(w, 6); Assert.Contains(w.Units, u => u.Kind == UnitKind.Decoy && u.Pos.X < 2); Assert.Equal(0, w.GotAway[1]); Assert.Equal(-1, w.Winner);
    }

    [Fact] public void ARaiderFightsOnlyWhoIsClose()
    {
        // Nobody within reach of its temper: it walks past. Somebody in the way: it stops and fights.
        var past = Road(9, new Squad(0, UnitKind.Shieldbearer, 1, 11, 25), Raiders(1)); Run(past, 8); Assert.Equal(1, past.GotAway[1]);
        var met = Road(9, new Squad(0, UnitKind.Shieldbearer, 1, 11, 15), Raiders(1)); Run(met, 4); Assert.Equal(0, met.GotAway[1]);
    }

    [Fact] public void ALureKeepsJustOutOfReach()
    {
        var w = Road(0, new Squad(0, UnitKind.Rifle, 4, 10, 15) { Package = Packages.Press() }, new Squad(1, UnitKind.Decoy, 1, 24, 15) { Attack = new(8, 15), Package = Packages.Lure() }, FarOff());
        w.Issue(new(0, OrderKind.Attack, w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(), new(24, 15)));
        for (int i = 0; i < 8 * World.Rate; i++) { w.Step(); Assert.Contains(w.Units, u => u.Kind == UnitKind.Decoy); }
        Assert.True(w.Units.Where(u => u.Team == 0).Max(u => u.Pos.X) > 16); // and it does lead them away
    }

    [Theory, InlineData(true), InlineData(false)] public void AGuardIsNotLedAway(bool alone)
    {
        // The same whether it was told to attack from its post or simply left standing there.
        var w = Road(0, new Squad(0, UnitKind.Rifle, 4, 10, 15) { Package = Packages.Guard() }, new Squad(1, UnitKind.Decoy, 1, 24, 15) { Attack = new(8, 15), Package = Packages.Lure() }, FarOff());
        if (!alone) foreach (var u in w.Units.Where(u => u.Team == 0)) w.Issue(new(0, OrderKind.Attack, [u.Id], u.Start));
        for (int i = 0; i < 10 * World.Rate; i++) { w.Step(); Assert.All(w.Units.Where(u => u.Team == 0), u => Assert.True(Vector2.Distance(u.Pos, u.Start) < 6.6f, $"{Vector2.Distance(u.Pos, u.Start)} away")); }
    }

    [Fact] public void GettingInFrontStopsARunnerThatOnlyWantsPast()
    {
        // Chasing from the side arrives behind it. Cutting it off does not.
        World Make(Act how) { var w = Road(0, new Squad(0, UnitKind.Runner, 1, 9, 22) { Package = new() { Attack = { new(Act.AimNearest), new(how, new Condition(Cond.TargetPassing)), new(Act.Shoot) } } }, Raiders(1, 2.5f)); w.Issue(new(0, OrderKind.Attack, [w.Units[0].Id], new(20, 15))); Run(w, 2.2f); return w; }
        Assert.Equal(0, Make(Act.GetInFront).GotAway[1]);
    }

    [Fact] public void SaysHowTheGateStandsAndHowItWasLost()
    {
        // The second one starts farther back, so for a moment there is one through and one more to come.
        var w = Road(1, Bystander(), Raiders(1), new Squad(1, UnitKind.Runner, 1, 26, 15) { Attack = new(1, 15), Package = Packages.Raider() }); Assert.Equal("Nobody through the gate. 1 may still pass", w.GoalText()); Assert.False(w.GoalAtRisk); var rec = new Recording(); rec.Add(w); bool one = false;
        while (w.Winner < 0) { w.Step(); rec.Add(w); if (w.GotAway[1] == 1) { one = true; Assert.Equal("1 through the gate. If one more gets there, you lose", w.GoalText()); Assert.True(w.GoalAtRisk); } }
        Assert.True(one, "both went through at once"); Assert.Equal(2, w.GotAway[1]); var s = Story.Of(rec, w.T, w.Winner); w.TellGoal(s); Assert.StartsWith("2 runners got through the gate, the last at 0:0", s.Lines[0]); Assert.Contains("away.", s.Lines[0]);
    }

    [Fact] public void WhatHappensAfterTheEndDoesNotCount()
    {
        // Six of them, a little apart. The world goes on for a while after the second has lost the fight for us, and the rest walk through as well.
        var w = Road(1, Bystander(), Raiders(1), new Squad(1, UnitKind.Runner, 1, 26, 15) { Attack = new(1, 15), Package = Packages.Raider() }, new Squad(1, UnitKind.Runner, 4, 32, 15) { Attack = new(1, 15), Package = Packages.Raider() }); var rec = new Recording(); rec.Add(w);
        while (w.Winner < 0) { w.Step(); rec.Add(w); } int then = w.Through.Count; string line = w.GoalText(), told = Tell(); Assert.Equal($"{then} through the gate", line); Assert.InRange(then, 2, 5);
        GoOn(w, 4); Assert.True(w.Through.Count > then, "nobody else came through"); Assert.Equal(line, w.GoalText()); Assert.Equal(told, Tell());
        string Tell() { var s = Story.Of(rec, w.T, w.Winner); w.TellGoal(s); return s.Lines[0]; }
    }

    [Fact] public void AShortClockIsOnScreenAndInTheStory()
    {
        var s = new Scenario { TimeLimit = 8, Squads = { new(0, UnitKind.Rifle, 2, 8, 15), new(1, UnitKind.Rifle, 2, 40, 15) { Package = new() } } }; var w = s.Build(new Tuning()); Assert.Equal("Beat them all before time runs out. 0:08 left", w.GoalText());
        var rec = new Recording(); rec.Add(w); while (w.Winner < 0) { w.Step(); rec.Add(w); } Assert.Equal(1, w.Winner); var t = Story.Of(rec, w.T, w.Winner); w.TellGoal(t); Assert.Contains("Time ran out", t.Lines[0]);
        Assert.Equal("Time ran out", w.GoalText()); GoOn(w, 2); Assert.Equal("Time ran out", w.GoalText()); Assert.True(w.GoalAtRisk);
        // Won with time to spare: the line says how much, and stays that way.
        w = s.Build(new Tuning()); Run(w, 3); foreach (var u in w.Units) if (u.Team == 1) u.Hp = 0; w.Step(); Assert.Equal(0, w.Winner); Assert.Equal("All beaten with 0:05 to spare", w.GoalText()); GoOn(w, 4); Assert.Equal("All beaten with 0:05 to spare", w.GoalText()); Assert.False(w.GoalAtRisk);
        // Beaten before the time was up: the clock had nothing to do with it.
        w = s.Build(new Tuning()); Run(w, 3); foreach (var u in w.Units) if (u.Team == 0) u.Hp = 0; w.Step(); Assert.Equal(1, w.Winner); Assert.Equal("", w.GoalText());
        s.TimeLimit = 240; Assert.Equal("", s.Build(new Tuning()).GoalText());
    }

    [Fact] public void ASquadLooksAfterTheGateItStartsBy()
    {
        var s = new Scenario { Width = 60, Height = 60, Gates = [new(0, 40, 2, 10)] }; Assert.True(s.HasPost(new(14, 45))); Assert.False(s.HasPost(new(14, 14))); Assert.Equal(new Vector2(2, 45), s.Gates[0].Nearest(new(14, 45))); Assert.Equal(12, s.Gates[0].Distance(new(14, 45)));
    }
}
