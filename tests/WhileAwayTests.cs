using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
namespace Macrocraft.Tests;

/// <summary>
/// The line beside the picture after a win, checked against the recording with counting of its own.
/// The rule it names has to be the one the squad followed most, and the same seconds are played again here with that rule taken out of the package.
/// </summary>
public class WhileAwayTests(ITestOutputHelper log)
{
    const float HalfWide = 12, HalfTall = 7;
    sealed class Won { public string Id = ""; public Scenario S = null!; public World W = null!; public readonly Recording R = new(); public readonly Looks Looks = new(); public readonly List<Vector2> Eyes = new(); public Dictionary<int, int[]> Squads = new(); public int Watched; public Away? A; public WhileAway F = null!; public override string ToString() => $"{Id}, watching {Watched}"; }

    /// <summary>A fight with its worked answer, with the camera on one squad all along, or on everything (0).</summary>
    static Won Play(string id, int watched)
    {
        var x = new Won { Id = id, Watched = watched, S = Campaign.All.Concat(Challenges.All).First(s => s.Id == id) }; Vector2 eye = default;
        void See(World w)
        {
            if (x.R.Frames.Count == 0) x.Squads = w.StartGroups.ToDictionary(g => g.Key, g => g.Value.ToArray()); x.R.Add(w); var us = w.Units.Where(u => watched > 0 && u.Alive && x.Squads[watched].Contains(u.Id)).ToList(); if (us.Count > 0) eye = us.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / us.Count;
            float a = watched > 0 ? HalfWide : 999, b = watched > 0 ? HalfTall : 999; x.Eyes.Add(eye); if (x.Looks.Due(w.Tick, eye)) x.Looks.See(w.Tick, eye, eye + new Vector2(-a, -b), eye + new Vector2(a, -b), eye + new Vector2(a, b), eye + new Vector2(-a, b));
        }
        // The first frame is the fight before anything has happened. The orders of the answer come after it, so it looks the same however it is made.
        See(x.S.Build(new Tuning())); x.W = Solutions.For.TryGetValue(id, out var steps) ? Solutions.Run(x.S, 1, 0, null, steps, new Tuning(), See) : ChallengeSolutions.Run(x.S, ChallengeSolutions.For[id], watch: See, tuning: new Tuning()); Find(x); return x;
    }
    static void Find(Won x) { x.F = new(x.S, x.W.T, x.W.Log, x.R, x.R.Frames.Count - 1, [SquadsAt.Of(x.Squads)], x.Looks); x.A = x.F.Find(); }

    static readonly string[] Many = ["two-fronts", "pick-your-target", "false-face", "three-fronts", "nobody-gets-past", "stop-thief", "mind-the-corners", "before-the-bell", "dead-air", "save-some", "four-gates", "the-big-one"];
    static readonly Lazy<List<Won>> Fights = new(() =>
    {
        var all = new List<Won>(); var todo = Many.Where(id => Campaign.All.Concat(Challenges.All).Any(s => s.Id == id)).SelectMany(id => new[] { 1, 2 }.Select(w => (id, w))).ToList();
        Parallel.ForEach(todo, new() { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, t => { var x = Play(t.id, t.w); if (x.W.Winner == 0) lock (all) all.Add(x); }); return all.OrderBy(x => x.Id, StringComparer.Ordinal).ThenBy(x => x.Watched).ToList();
    });

    // ---------------------------------------------------------------- counted again

    static bool OnScreen(Won x, int tick, Vector2 p) { var e = x.Eyes[tick] - p; return MathF.Abs(e.X) <= HalfWide && MathF.Abs(e.Y) <= HalfTall; }
    static float Share(Won x, int squad, int from, int to)
    {
        int n = 0, seen = 0; for (int i = from - from % Looks.Every; i < to; i += Looks.Every) { var us = x.R.Frames[i].Units.Where(u => x.Squads[squad].Contains(u.Id) && u.Kind.IsSoldier()).ToList(); if (us.Count == 0) continue; n++; if (us.Count(u => OnScreen(x, i, u.Pos)) > us.Count * WhileAway.InView) seen++; }
        return n == 0 ? 1 : seen / (float)n;
    }
    static string Says(Rule r) => new Package { Attack = { r } }.ToJson();
    static float Dealt(Won x, int[] ids, int from, int to) => x.R.Frames.Skip(from).Take(to - from + 1).Sum(f => f.Events.Where(e => e.Kind == EvKind.Hit && ids.Contains(e.Other) && !ids.Contains(e.Unit)).Sum(e => e.Value));
    static int Died(Won x, int[] ids, int from, int to) => x.R.Frames.Skip(from).Take(to - from + 1).Sum(f => f.Events.Count(e => e.Kind == EvKind.Death && ids.Contains(e.Unit)));
    static int Killed(Won x, int[] ids, int from, int to)
    {
        int n = 0; for (int i = from; i <= to; i++) foreach (var d in x.R.Frames[i].Events.Where(e => e.Kind == EvKind.Death && e.Other == 1)) { for (int j = i; j >= 0; j--) { var hits = x.R.Frames[j].Events.Where(e => e.Kind == EvKind.Hit && e.Unit == d.Unit).ToList(); if (hits.Count == 0) continue; if (ids.Contains(hits[^1].Other)) n++; break; } } return n;
    }
    /// <summary>Whether there were eight seconds in which it brought somebody down, and no fewer than it lost, and somebody lived through them.</summary>
    static bool DidWell(Won x, int squad)
    {
        var ids = x.Squads[squad]; int end = x.R.Frames.Count - 1, last = Math.Max(0, end - WhileAway.Long); for (int a = 0; ; a = Math.Min(a + 10, last))
        {
            int b = Math.Min(a + WhileAway.Long, end); if (Dealt(x, ids, a, b) > 0 && x.R.Frames[a].Units.Any(u => ids.Contains(u.Id) && x.R.Frames[b].Units.Any(v => v.Id == u.Id)) && Killed(x, ids, a, b) is > 0 and var k && k >= Died(x, ids, a, b)) return true; if (a >= last) return false;
        }
    }
    static int Passed(Won x, int from, int to) => x.R.Frames.Skip(from).Take(to - from + 1).Sum(f => f.Events.Count(e => e.Kind == EvKind.Through));
    static float Health(IEnumerable<(int Id, float Hp)> us, int[] ids) => us.Where(u => ids.Contains(u.Id)).Sum(u => u.Hp);

    /// <summary>What was wrong with what one win was told, or nothing.</summary>
    List<string> Wrong(Won x)
    {
        var bad = new List<string>(); if (x.A is not { } a) return bad; var ids = x.Squads[a.Squad]; var fr = x.R.Frames; string line = a.Line;
        var fought = x.Squads.Keys.Where(g => Dealt(x, x.Squads[g], 0, fr.Count - 1) > 0).ToList(); float its = Share(x, a.Squad, 0, fr.Count); if (its > WhileAway.NotLooking && fought.Any(g => Share(x, g, 0, fr.Count) < its - .001f && DidWell(x, g))) bad.Add($"squad {a.Squad} was not the one they saw least"); if ((a.Lost > a.Killed || a.Killed == 0) && (a.Credit is Credit.None or Credit.Shots || fought.Any(g => Share(x, g, 0, fr.Count) <= WhileAway.NotLooking && a.Lost > a.Killed && DidWell(x, g)))) bad.Add("there is nothing in it to be proud of");
        if (a.To - a.From > WhileAway.Long || a.To >= fr.Count) bad.Add("the stretch is not where it should be"); float seen = Share(x, a.Squad, a.From, a.To); if ((a.Lead == "You weren't looking.") != seen <= WhileAway.NotLooking) bad.Add($"it was on screen for {seen:P0} of it, and yet: \"{a.Lead}\"");
        if (!line.StartsWith($"Squad {a.Squad}, {a.From / 30 / 60}:{a.From / 30 % 60:00}: ")) bad.Add("it names another moment"); if (!fr[a.From].Units.Any(u => u.Id == a.Eye) || !fr[a.To].Units.Any(u => u.Id == a.Eye) || !ids.Contains(a.Eye)) bad.Add("the camera has nobody to follow");
        int killed = Killed(x, ids, a.From, a.To), died = Died(x, ids, a.From, a.To), passed = Passed(x, a.From, a.To);
        string end = line.Contains("obody got through") ? "gate" : line.Contains("ook down") ? "both" : "lost"; string low = line.ToLowerInvariant(); if (end == "gate" ? passed > 0 || x.S.Gates.Length == 0 : end == "both" ? !low.Contains($"took down {AwayWords.Count(killed)} and lost {AwayWords.Count(died)}.") : killed > 0 || !low.Contains(died == 0 ? "it lost nobody." : $"{AwayWords.Count(fr[a.From].Units.Count(u => ids.Contains(u.Id)) - died)} of {AwayWords.Count(fr[a.From].Units.Count(u => ids.Contains(u.Id)))} came through.")) bad.Add($"{killed} fell to it, it lost {died} and {passed} got through");
        if (a.Rule == null) { if (a.Without != "" || line.Contains(", so it") || a.Credit != Credit.None) bad.Add("no rule is known, but it tells of one"); return bad; }

        // The rule is the one in use most.
        var use = new Dictionary<(Package, string), int>(ReferenceOrValue.I); for (int i = a.From; i <= a.To; i++) foreach (var u in fr[i].Units) if (ids.Contains(u.Id) && u.Package is { } p && u.Rule >= 0) { var k = (p, Says(p[u.Part][u.Rule])); use[k] = use.GetValueOrDefault(k) + 1; }
        var mine = (a.Package!, Says(a.Rule)); if (use.Count == 0 || use.GetValueOrDefault(mine) < use.Values.Max()) bad.Add($"the rule in use most was another one: {string.Join(", ", use.OrderByDescending(u => u.Value).Take(2).Select(u => $"{u.Value} x {RuleText.Describe(a.Rule)}"))}");
        if (!line.Contains(AwayWords.Say(a.Rule, a.Aim, false)) && !line.Contains(AwayWords.Say(a.Rule, a.Aim, true))) bad.Add("the sentence is about another rule");

        // It did the work: with the rule taken out, the same seconds go worse in the way it says.
        var less = a.Package!.Clone(); foreach (var part in Enum.GetValues<Part>()) less[part].RemoveAll(r => Says(r) == Says(a.Rule)); bool gate = a.Credit == Credit.Gate; int late = gate ? Math.Min(a.To + 150, fr.Count - 1) : a.To;
        var w = World.Rerun(x.S, new Tuning(), x.W.Log, a.From); int next = x.W.Log.TakeWhile(l => l.Tick < a.From).Count(), through = 0, lost = 0; float dealt = 0, left = -1;
        while (w.Tick < late && w.Winner < 0)
        {
            while (next < x.W.Log.Count && x.W.Log[next].Tick <= w.Tick) w.Issue(x.W.Log[next++].Cmd); foreach (var u in w.Units) if (ids.Contains(u.Id) && ReferenceEquals(u.Package, a.Package)) { u.Package = less; u.RuleIndex = u.AimIndex = -1; u.Keep = u.KeepReflex = default; }
            w.Step(); foreach (var e in w.Events) { if (e.Kind == EvKind.Through) through++; if (w.Tick > a.To) continue; if (e.Kind == EvKind.Death && ids.Contains(e.Unit)) lost++; if (e.Kind == EvKind.Hit && ids.Contains(e.Other) && !ids.Contains(e.Unit)) dealt += e.Value; } if (w.Tick == a.To) left = Health(w.Units.Select(u => (u.Id, u.Hp)), ids);
        }
        if (left < 0) left = Health(w.Units.Select(u => (u.Id, u.Hp)), ids); float had = Health(fr[a.From].Units.Select(u => (u.Id, u.Hp)), ids), kept = Health(fr[a.To].Units.Select(u => (u.Id, u.Hp)), ids), did = Dealt(x, ids, a.From + 1, a.To); int went = Passed(x, a.From + 1, late); died = Died(x, ids, a.From + 1, a.To);
        string told = $"without it {left:0} health is left instead of {kept:0} of {had:0}, {lost} die instead of {died}, it deals {dealt:0} instead of {did:0} and {through} get through instead of {went}";
        if (a.Credit switch { Credit.Gate => through <= went, Credit.Alive => left > kept - .05f * had, Credit.Harm => dealt > .8f * did, _ => Mine(x, a, ids) < .6f }) bad.Add($"the rule did not do the work ({a.Credit}): {told}");
        if (a.Without != "") { int n = Enumerable.Range(1, 40).FirstOrDefault(i => a.Without.Contains($", {AwayWords.Count(i)} ")); if (a.Without.Contains("would have died") ? lost < died + n : a.Without.Contains("would have.") ? through < n || went > 0 : dealt > .5f * did) bad.Add($"\"{a.Without}\" But {told}"); }
        return bad;
    }
    /// <summary>The share of the harm from shots that the rule started.</summary>
    static float Mine(Won x, Away a, int[] ids)
    {
        float all = 0, its = 0; for (int i = a.From; i <= a.To; i++) foreach (var h in x.R.Frames[i].Events.Where(e => e.Kind == EvKind.Hit && ids.Contains(e.Other) && !ids.Contains(e.Unit)))
        {
            all += h.Value; for (int j = i; j >= 0; j--) { if (!x.R.Frames[j].Events.Any(e => e.Kind is EvKind.Shot or EvKind.Melee or EvKind.ShellFired && e.Unit == h.Other)) continue; var u = x.R.Frames[j].Units.FirstOrDefault(u => u.Id == h.Other); if (u.Package == a.Package && u.Rule >= 0 && Says(u.Package![u.Part][u.Rule]) == Says(a.Rule!)) its += h.Value; break; }
        }
        return all <= 0 ? 0 : its / all;
    }
    sealed class ReferenceOrValue : IEqualityComparer<(Package P, string R)> { public static readonly ReferenceOrValue I = new(); public bool Equals((Package P, string R) a, (Package P, string R) b) => ReferenceEquals(a.P, b.P) && a.R == b.R; public int GetHashCode((Package P, string R) a) => a.R.GetHashCode(); }

    // ---------------------------------------------------------------- the tests

    [Fact] public void WhatItSaysIsTrue()
    {
        var all = Fights.Value; var wrong = new List<string>(); int rules = 0, missed = 0;
        foreach (var x in all) { var bad = Wrong(x); log.WriteLine($"{x}: {(x.A == null ? $"nothing to show ({string.Join(", ", x.Squads.Select(q => $"squad {q.Key} dealt {Dealt(x, q.Value, 0, x.R.Frames.Count - 1):0} and was seen {Share(x, q.Key, 0, x.R.Frames.Count):P0}"))})" : $"{x.A.Text}   [{x.A.Credit}, frames {x.A.From} to {x.A.To}, seen {x.A.Seen:P0}, {x.F.Runs} short replays{(x.F.Matched ? "" : ", NOT THE SAME FIGHT")}]")}{string.Concat(bad.Select(b => "\n   ** " + b))}"); wrong.AddRange(bad.Select(b => $"{x}: {b}. It said: {x.A!.Text}")); if (x.A?.Rule != null) rules++; if (x.A?.Lead == "You weren't looking.") missed++; }
        log.WriteLine($"{all.Count} fights won, {missed} with something missed, {rules} with a rule."); Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        Assert.True(all.Count >= 8, "too few of these fights are won to learn anything"); Assert.All(all, x => Assert.True(x.F.Matched || x.A == null, $"{x} did not come out the same when it was played again")); Assert.True(missed * 2 >= all.Count, "the camera was on one squad, so the others should have been missed"); Assert.True(rules * 2 >= all.Count, "hardly any of them names a rule");
    }

    [Fact] public void ItNeverSaysYouWereNotLookingWhenYouWere() { var x = Play("two-fronts", 0); Assert.Equal(0, x.W.Winner); Assert.NotNull(x.A); Assert.Equal("", x.A!.Lead); Assert.Equal(1, x.A.Seen); }

    [Fact] public void NothingAfterALossOrWithOneSquad()
    {
        var one = Play("overrun", 1); Assert.Equal(0, one.W.Winner); Assert.Null(one.A);
        var s = Campaign.All.First(s => s.Id == "two-fronts"); var w = s.Build(new Tuning()); var r = new Recording(); r.Add(w); while (w.Winner < 0) { w.Step(); r.Add(w); }
        Assert.Equal(1, w.Winner); Assert.Null(new WhileAway(s, w.T, w.Log, r, r.Frames.Count - 1, [SquadsAt.Of(w.StartGroups)], new Looks()).Find());
    }

    [Fact] public void NoRuleIsNamedWhenTheFightComesOutDifferently()
    {
        // The orders are lost, so playing it again is another fight, and nothing can be learned from it.
        var some = Fights.Value.First(w => w.A?.Rule != null); var x = Play(some.Id, some.Watched); Assert.NotNull(x.A?.Rule); var f = new WhileAway(x.S, x.W.T, [], x.R, x.R.Frames.Count - 1, [SquadsAt.Of(x.Squads)], x.Looks); var a = f.Find();
        Assert.False(f.Matched); Assert.NotNull(a); Assert.Null(a!.Rule); Assert.Equal("", a.Without); x.A = a; Assert.Empty(Wrong(x));
    }

    [Fact] public void ASquadIsWhoeverHadTheNumberThen()
    {
        // The player swaps the two numbers when it is as good as over. What squad 2 did before that was still done by the first squad 2.
        var x = Play("two-fronts", 1); int late = x.R.Frames.Count - 30; Assert.Equal(2, x.A!.Squad); Assert.True(x.A.To < late, "the picture runs to the very end, so this says nothing");
        var f = new WhileAway(x.S, x.W.T, x.W.Log, x.R, x.R.Frames.Count - 1, [SquadsAt.Of(x.Squads), SquadsAt.Of(new Dictionary<int, int[]> { [1] = x.Squads[2], [2] = x.Squads[1] }, late)], x.Looks); var a = f.Find()!;
        Assert.Equal(x.A.Line, a.Line); Assert.True(a.Members.SetEquals(x.Squads[2])); Assert.InRange(a.To, 0, late);
    }

    [Fact] public void ChangingThePackageAfterwardsChangesNothing()
    {
        var x = Play("two-fronts", 1); string said = x.A!.Text; var f = new WhileAway(x.S, x.W.T, x.W.Log, x.R, x.R.Frames.Count - 1, [SquadsAt.Of(x.Squads)], x.Looks);
        var packs = x.W.Log.Select(l => l.Cmd.Package).OfType<Package>().Distinct().Select(p => (p, Was: p.Clone())).ToList(); foreach (var (p, _) in packs) { p.Attack.Clear(); p.LeftAlone.Clear(); }
        try { Assert.Equal(said, f.Find()!.Text); } finally { foreach (var (p, was) in packs) { p.Attack = was.Attack; p.LeftAlone = was.LeftAlone; } }
    }

    [Fact] public void EveryRuleCanBeToldAsSomethingThatHappened()
    {
        foreach (var c in Enum.GetValues<Cond>()) { var x = new Condition(c, 3, UnitKind.Rifle, 5); Assert.True(AwayWords.Silent(c) ^ (AwayWords.Because(x) ?? AwayWords.When(x, false) ?? AwayWords.Who(x)) != null, $"{c} has no words in sim/WhileAway.cs. Say what was the case, or that it explains nothing."); }
        foreach (var a in Enum.GetValues<Act>()) { var r = new Rule(a) { Type = UnitKind.Lobber }; if (r.IsAim) Assert.NotEqual(AwayWords.Did(new(Act.Shoot), null, false), AwayWords.Did(new(Act.Shoot), r, false)); else Assert.True(AwayWords.Did(r, null, false) != null, $"{a} has no words in sim/WhileAway.cs. Say what the squad did."); }
        Assert.Equal("it had strayed too far, so it turned back", AwayWords.Say(new(Act.BackToSpot, new Condition(Cond.FarFromSpot, 5)), null, false));
        Assert.Equal("between shots it backed away", AwayWords.Say(new(Act.BackAway, new Condition(Cond.Reloading)), null, false));
        Assert.Equal("the brawlers came close, so between shots it backed away", AwayWords.Say(new(Act.BackAway, new(Cond.Reloading), new(Cond.EnemyWithin, 4, UnitKind.Brawler)), null, false));
        Assert.Equal("whoever was below 40% health backed away", AwayWords.Say(new(Act.BackAway, new Condition(Cond.HealthBelow, 40)), null, false));
    }

    [Fact] public void WhatWasOnScreenIsRemembered()
    {
        Vector2[] At(float x) => [new(x - 5, 0), new(x + 5, 0), new(x + 7, 10), new(x - 7, 10)]; var l = new Looks(); Assert.True(l.Due(0, new(10, 5))); l.See(0, new(10, 5), At(10)); Assert.False(l.Due(4, new(11, 5))); Assert.True(l.Shows(3, new(10, 5))); Assert.False(l.Shows(3, new(30, 5))); Assert.False(l.Shows(3, new(3.5f, 1))); Assert.True(l.Shows(3, new(3.5f, 9)));
        // A quick look at the other squad counts, and so does a second look in the replay.
        Assert.True(l.Due(5, new(30, 5))); l.See(5, new(30, 5), At(30)); Assert.True(l.Shows(3, new(30, 5))); Assert.True(l.Shows(3, new(10, 5)));
        l.See(100, new(10, 5), At(10)); var kept = l.Copy(); l.Forget(60); Assert.True(l.Shows(3, new(10, 5))); Assert.False(l.Shows(100, new(10, 5))); Assert.True(kept.Shows(100, new(10, 5))); Assert.True(l.Due(100, new(10, 5)));
    }
}
