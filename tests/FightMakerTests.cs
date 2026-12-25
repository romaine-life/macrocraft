using System.Collections; using System.Numerics; using System.Reflection; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

/// <summary>Fights the player makes: the line of text they travel as, keeping them playable, and saying whether they are any good.</summary>
public class FightMakerTests(ITestOutputHelper say)
{
    static IEnumerable<Scenario> Shipped => Campaign.All.Concat(Challenges.All);
    static readonly string[] LeftBehind = ["Id", "Title", "Brief", "Lesson", "Hint", "Answers", "About", "HandsFirst", "OwnRule"];

    /// <summary>Whatever anybody adds to a fight has to travel with it, so this looks at every field there is.</summary>
    static void Same(object? a, object? b, string where)
    {
        if (a is Package p && b is Package q) { Assert.True(ShareText.Write(p) == ShareText.Write(q), $"{where}: the package {p.Name} came back changed"); return; }
        if (a is float x && b is float y) { Assert.True(MathF.Abs(x - y) < .006f, $"{where}: {x} came back as {y}"); return; }
        if (a is null || b is null || a is string || a.GetType().IsPrimitive || a.GetType().IsEnum) { Assert.True(Equals(a, b), $"{where}: {a} came back as {b}"); return; }
        if (a is IEnumerable l && b is IEnumerable m) { var (c, d) = (l.Cast<object?>().ToList(), m.Cast<object?>().ToList()); Assert.True(c.Count == d.Count, $"{where}: {c.Count} came back as {d.Count}"); for (int i = 0; i < c.Count; i++) Same(c[i], d[i], $"{where}[{i}]"); return; }
        foreach (var f in a.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) Same(f.GetValue(a), f.GetValue(b), $"{where}.{f.Name}");
    }

    [Fact] public void EveryFightInTheGameSurvivesBeingSharedAsText()
    {
        int most = 0; foreach (var s in Shipped) { var f = FightMaker.From(s); string line = FightText.Write(f); most = Math.Max(most, line.Length); Assert.DoesNotContain('\n', line); var (back, problem) = FightText.Read("look at this: " + line + " !"); Assert.True(back != null, $"{s.Id}: {problem}"); foreach (var x in typeof(Scenario).GetFields(BindingFlags.Instance | BindingFlags.Public)) Same(x.GetValue(f), x.GetValue(back), $"{s.Id}.{x.Name}"); }
        say.WriteLine($"The longest is {most} letters, the first fight {FightText.Write(FightMaker.Fresh()).Length}"); Assert.True(most < 4000, $"{most} letters is too long to paste into a chat");
    }

    [Fact] public void ATemplateIsStillTheSameFight()
    {
        foreach (var s in Shipped) { var f = FightMaker.From(s); foreach (var x in typeof(Scenario).GetFields(BindingFlags.Instance | BindingFlags.Public)) if (!LeftBehind.Contains(x.Name)) Same(x.GetValue(s), x.GetValue(f), $"{s.Id}.{x.Name}"); Assert.Null(FightMaker.Missing(f)); Assert.Equal(FightMaker.Id, f.Id); }
    }

    [Fact] public void ChangingACopyLeavesTheFirstAlone()
    {
        var a = FightMaker.Fresh(); string was = FightText.Plain(a); var b = FightMaker.Copy(a); b.Squads.RemoveAt(0); b.Given.Clear(); FightMaker.AddRing(b, new(10, 10)); FightMaker.AddGate(b, FightMaker.NewGate(new(4, 14))); b.Walls = []; Assert.Equal(was, FightText.Plain(a));
    }

    /// <summary>Decision 285, for every fight there is and not only for the one on the desk.</summary>
    [Fact] public void CopiesOfAPackageFollowItAndNamesakesDoNot()
    {
        Package Mine(float back) { var p = Packages.Kite(); (p.Name, p.Note) = ("My kite", "Made from Kite."); p.Attack.First(r => r.Do == Act.BackAway).Value = back; return p; } float Back(Package? p) => p!.Attack.First(r => r.Do == Act.BackAway).Value;
        var s = FightMaker.Fresh(); s.Given = [Mine(4.5f), Packages.HoldTheLine()]; s.Squads[0] = s.Squads[0] with { Package = Mine(4.5f) }; s.Squads.Add(s.Squads[0] with { X = 12, Package = Mine(3) }); var kept = FightText.Read(FightText.Write(s)).Fight!; string before = FightText.Plain(kept), was = ShareText.Write(Mine(4.5f)); var now = Mine(12.75f);
        // The save has no room for notes, so a fight that has been in it holds a copy without one.
        foreach (var f in new[] { s, kept }) { var next = FightMaker.Follow(f, was, now)!; Assert.Equal([12.75f, 12.75f, 3], new[] { Back(next.Given[0]), Back(next.Squads[0].Package), Back(next.Squads[^1].Package) }); Assert.NotSame(now, next.Given[0]); Assert.Equal(12.75f, Back(FightText.Read(FightText.Write(next)).Fight!.Given[0])); }
        Assert.Equal(before, FightText.Plain(kept)); /* The first is left as it was, and so is every step that can be taken back. */ Assert.Null(FightMaker.Follow(FightMaker.Follow(s, was, now)!, was, now)); Assert.Null(FightMaker.Follow(FightMaker.Fresh(), was, now));
        // A new name is a change like any other.
        now = Mine(4.5f); now.Name = "Foo"; var named = FightMaker.Follow(s, was, now)!; Assert.Equal(["Foo", "Hold the line"], named.Given.Select(p => p.Name)); Assert.Equal("Foo", named.Squads[0].Package!.Name);
    }

    [Fact] public void BadTextIsExplainedAndNeverCrashes()
    {
        string line = FightText.Write(FightMaker.Fresh()); Assert.Equal((null, ""), FightText.Read("")); Assert.Contains("isn't a fight", FightText.Read("hello").Problem); Assert.Contains("a package", FightText.Read(ShareText.Write(Packages.Kite())).Problem); Assert.Contains("missing", FightText.Read(line[..^9] + "]").Problem);
        var r = new Random(3); for (int i = 0; i < 300; i++) { var c = line.ToCharArray(); for (int n = r.Next(1, 4); n > 0; n--) c[r.Next(c.Length)] = (char)r.Next(33, 126); var (f, problem) = FightText.Read(new(c)); Assert.True(f != null || problem != ""); }
    }

    [Fact] public void AFightOutOfBoundsIsPutRight()
    {
        var s = new Scenario { Title = "  [x]\n", Width = 5000, Height = float.NaN, TimeLimit = -4, HoldFor = 9, Walls = [new(90, 3, 40, 2), new(float.NaN, 0, 3, 3), new(5, 5, 0, 0)], Squads = { new(0, UnitKind.Rifle, 900, -50, 3) { PerRow = 0 }, new(1, (UnitKind)77, 3, 1, 1), new(1, UnitKind.Runner, 0, 1e9f, float.PositiveInfinity) { At = 1e9f, Attack = new(-9, 400) } } };
        FightMaker.Tidy(s); Assert.Equal("x", s.Title); Assert.Equal(FightMaker.MaxWidth, s.Width); Assert.Equal(2, s.Squads.Count); Assert.Single(s.Walls); Assert.False(s.Holds); Assert.True(s.Walls[0].X + s.Walls[0].W <= s.Width); foreach (var q in s.Squads) { Assert.InRange(q.Count, 1, FightMaker.MostUnits); Assert.InRange(q.X, 0, s.Width); Assert.InRange(q.Y, 0, s.Height); }
        var w = s.Build(new Tuning()); for (int i = 0; i < 90; i++) w.Step();
    }

    [Fact] public void ATableTakesOnlySoMany()
    {
        var s = FightMaker.Empty(); for (int i = 0; i < 20; i++) s.Squads.Add(new(i % 2, UnitKind.Runner, FightMaker.MostUnits, 5 + i, 9)); FightMaker.Tidy(s); Assert.Equal(FightMaker.MostTogether, FightMaker.Total(s)); Assert.Null(FightMaker.More(s, UnitKind.Runner, 1)); Assert.NotNull(FightMaker.More(s, UnitKind.Runner, -1));
    }

    [Fact] public void WhatIsMissingIsSaidInWords()
    {
        var s = FightMaker.Empty(); Assert.Contains("your side", FightMaker.Missing(s)); s.Squads.Add(FightMaker.New(s, UnitKind.Rifle, 0, new(8, 14))); Assert.Contains("nobody to fight", FightMaker.Missing(s)); s.Squads.Add(FightMaker.New(s, UnitKind.Brawler, 1, new(36, 14))); Assert.Null(FightMaker.Missing(s));
        Assert.Equal(1, s.Squads[0].Group); Assert.Equal(2, FightMaker.FreeKey(s)); Assert.Equal(new Vector2(8, 14), s.Squads[1].Attack); FightMaker.AddGate(s, new(0, 8, 2, 8)); Assert.Equal(new Vector2(1, 12), s.Squads[1].Attack);
        // Without its gate the squad comes for your army again.
        s.LetPast = 3; FightMaker.DropGate(s, 0); Assert.Equal(new Vector2(8, 14), s.Squads[1].Attack); Assert.Equal(0, s.LetPast); FightMaker.AddRing(s, new(22, 14)); Assert.True(s.Holds); Assert.Equal(new Vector2(22, 14), s.Squads[1].Attack); FightMaker.DropRing(s, 0); Assert.False(s.Holds); Assert.Equal(new Vector2(8, 14), s.Squads[1].Attack);
    }

    /// <summary>Whatever may be played has to go on for longer than a moment, and nothing else is held back.</summary>
    [Fact] public void AFightThatWouldBeOverAtOnceCannotBeStarted()
    {
        foreach (var ours in FightMaker.Kinds) foreach (var theirs in FightMaker.Kinds) foreach (float late in new[] { 0f, 5 }) foreach (bool ring in new[] { false, true })
        {
            var s = FightMaker.Empty(); s.Squads.Add(new(0, ours, 3, 8, 14) { At = late }); s.Squads.Add(new(1, theirs, 3, 36, 14)); if (ring) FightMaker.AddRing(s, new(22, 14)); var w = s.Build(new Tuning()); w.Step(); w.Step();
            Assert.True(FightMaker.Missing(s) == null == w.Winner < 0, $"3 {ours} after {late} s against 3 {theirs}{(ring ? " with a ring" : "")}: {FightMaker.Missing(s) ?? "may be played"}, and after two steps the winner is {w.Winner}");
        }
    }

    [Fact] public void ASquadCanRunForItAndHasToBeStopped()
    {
        var s = FightMaker.Empty(); s.Squads.Add(FightMaker.New(s, UnitKind.Rifle, 0, new(8, 14))); s.Squads.Add(FightMaker.New(s, UnitKind.Runner, 1, new(36, 6))); s.Squads.Add(FightMaker.New(s, UnitKind.Brawler, 1, new(36, 20))); Assert.False(s.HasObjective);
        FightMaker.Send(s, 1, Errand.Escape); Assert.Equal(new Vector2(3, 6), Assert.Single(s.Squads[1].March!)); Assert.Null(s.Squads[1].Attack); Assert.Equal(1, s.LetPast); Assert.Equal("runners", s.Many); FightMaker.Send(s, 2, Errand.Escape); Assert.Equal("units", s.Many);
        FightMaker.Send(s, 2, Errand.Attack); Assert.Equal(new Vector2(8, 14), s.Squads[2].Attack); Assert.Null(s.Squads[2].March); FightMaker.Send(s, 1, Errand.Stay); Assert.False(FightMaker.Escapes(s)); Assert.Equal(0, s.LetPast); FightMaker.Send(s, 1, Errand.Escape); Assert.Equal("runners", s.Many);
        // With nobody in their way they are gone, and that loses it.
        s.Squads.RemoveAt(2); s.Squads[0] = new(0, UnitKind.Rifle, 1, 40, 26); var w = s.Build(new Tuning()); while (w.Winner < 0) w.Step(); Assert.Equal(1, w.Winner); Assert.True(w.GotAway[1] > s.LetPast);
    }

    static Ruling Judge(int ours, int theirs) { var s = FightMaker.Empty(); s.Squads.Add(new(0, UnitKind.Rifle, ours, 10, 14) { Group = 1 }); s.Squads.Add(new(1, UnitKind.Brawler, theirs, 34, 14) { Package = Packages.Chaser(), Attack = new(10, 14) }); return new FightJudge(s, new Tuning()).Rule(); }
    [Fact] public void TheJudgeKnowsAWalkoverFromAMassacre()
    {
        var easy = Judge(12, 3); say.WriteLine($"{easy}"); Assert.Equal(Fit.TooEasy, easy.Fit); Assert.True(easy.Plain > .5f);
        var hard = Judge(3, 14); say.WriteLine($"{hard}"); Assert.Equal(Fit.TooHard, hard.Fit); Assert.Equal(0, hard.Hands);
        // What it proposes has to be true: the fight it hands back is no longer too easy, or too hard.
        foreach (var r in new[] { easy, hard }) { Assert.True(r.Better != null && r.Does != "", r.Says); var again = new FightJudge(r.Better!, new Tuning()).Rule(); say.WriteLine($"then: {again}"); Assert.Equal(Fit.Right, again.Fit); }
    }

    [Fact] public void TheJudgeStopsWhenToldTo() { using var stop = new CancellationTokenSource(); stop.Cancel(); Assert.ThrowsAny<OperationCanceledException>(() => new FightJudge(FightMaker.Fresh(), new Tuning(), stop.Token).Rule()); }

    [Fact] public void TheFirstFightIsWorthPlaying() { var r = new FightJudge(FightMaker.Fresh(), new Tuning()).Rule(); say.WriteLine($"{r}"); Assert.Equal(Fit.Right, r.Fit); }
}
