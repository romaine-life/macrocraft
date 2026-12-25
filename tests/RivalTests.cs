using System.Runtime.InteropServices; using System.Text.RegularExpressions; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
public class RivalTests(ITestOutputHelper log)
{
    static readonly Tuning T = new(); static RivalTests() => SideWork.Threads = Math.Max(1, Environment.ProcessorCount);

    // ------------------------------------------------------------------ matches played once and looked at by several tests

    sealed record Turn(int Round, UnitKind[] Army, Scenario Next, Dictionary<UnitKind, Package> Before, Dictionary<UnitKind, Package> After, RivalThought Thought, float TrulyBefore, float TrulyAfter);
    sealed record Played(string Who, RivalMatch Match, List<Turn> Turns);

    static Package? Kite(UnitKind k) => k == UnitKind.Lobber ? Packages.Bombard() : Packages.Kite();
    static Package? Press(UnitKind k) => k switch { UnitKind.Lobber => Packages.Bombard(), UnitKind.Rifle => Packages.Press(), _ => Packages.Encircle() };
    static float Rate(Scenario s, Func<UnitKind, Package?> you, Func<UnitKind, Package?> them, int from = 1, int n = 30, bool waits = false, float tough = 1) { var got = new float[n]; SideWork.For(n, i => got[i] = RivalFight.Play(s, T, you, them, (ulong)(from + i), waits, tough).Win); return got.Average(); }

    /// <summary>Plays a match without hands. A player who answers looks at the packages they lost to and picks the best of a short list against them.</summary>
    static Played Play(string who, Func<UnitKind, Package?> start, bool answers, int rounds = 7, int seed = 1)
    {
        var m = RivalMatch.Start(who, seed); var turns = new List<Turn>(); var mine = new Dictionary<UnitKind, Package?>(); Package? You(UnitKind k) => mine.TryGetValue(k, out var p) ? p : start(k);
        while (!m.Over && m.Played < rounds)
        {
            var rec = new Recording(); float win = RivalFight.Play(m.Scenario(), T, You, m.Theirs.GetValueOrDefault, (ulong)(seed * 100 + m.Played), rec: rec).Win; m.Finish(win == 1 ? 1 : win == 0 ? 0 : -1, RivalEyes.Habits(RivalEyes.Watch(rec), 0, T)); if (m.Over) break; var next = m.Scenario();
            if (m.Pondering) { var old = m.Theirs.ToDictionary(x => x.Key, x => x.Value.Clone()); m.Take(new RivalMind(m, T).Think()); turns.Add(new(m.Played - 1, next.Squads.Select(q => q.Kind).Distinct().ToArray(), next, old, new(m.Theirs), m.Thought!, Rate(next, You, old.GetValueOrDefault), Rate(next, You, m.Theirs.GetValueOrDefault))); }
            else if (answers) foreach (var k in next.Squads.Select(q => q.Kind).Distinct().ToList()) { var best = Answers(k).Append(You(k)).MaxBy(p => 1 - Rate(next, x => x == k ? p : You(x), m.Theirs.GetValueOrDefault, 100, 8)); mine[k] = best; }
        }
        return new(who, m, turns);
    }
    static IEnumerable<Package?> Answers(UnitKind k)
    {
        Rule R(Act a, params Condition[] w) => new(a, w); Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v }; var reload = new Condition(Cond.Reloading); Rule[][] steps = [[], [V(Act.Chase, 1, reload)], [V(Act.Chase, 3, reload)], [V(Act.BackAway, 3, reload)], [V(Act.BackAway, 6, reload)]]; Rule[] aims = [R(Act.AimNearest), R(Act.AimWeakest)];
        foreach (var a in aims) foreach (var s in steps) { var p = new Package { Attack = [a, .. s, R(k == UnitKind.Lobber ? Act.ShootAhead : k == UnitKind.Brawler ? Act.Surround : Act.Shoot)] }; p.LeftAlone = p.Attack; yield return p; }
    }
    static readonly string[] Names = Rivals.All.Select(r => r.Id).ToArray();
    static readonly Lazy<List<Played>> Same = new(() => Names.Select(w => Play(w, Kite, false)).ToList()), Answering = new(() => Names.Select(w => Play(w, Kite, true)).ToList());
    static IEnumerable<(Played P, Turn T)> Every => Same.Value.Concat(Answering.Value).SelectMany(p => p.Turns.Select(t => (p, t)));

    // ------------------------------------------------------------------ fair play

    [Fact] public void TheyOnlyKnowWhatASpectatorCouldSee()
    {
        var rec = new Recording(); RivalFight.Play(RivalMatch.Start("rusk").Scenario(), T, Kite, _ => Packages.Press(), 0, rec: rec); var seen = RivalEyes.Habits(RivalEyes.Watch(rec), 0, T);
        Assert.True(seen[UnitKind.Rifle].Shots > 20); Assert.InRange(seen[UnitKind.Rifle].Nearest, .9f, 1);
        foreach (var f in rec.Frames) for (int i = 0; i < f.Units.Length; i++) { ref var u = ref f.Units[i]; u.Package = null; u.Part = Part.Reflexes; u.Rule = u.Aim = -1; u.Order = OrderKind.Hold; u.OrderPoint = default; u.Target = 0; u.Tag = 0; u.Reload = 0; u.Phase = Phase.Ready; }
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(seen), System.Text.Json.JsonSerializer.Serialize(RivalEyes.Habits(RivalEyes.Watch(rec), 0, T)));
        // Nothing they work from has room for a package, a rule or an order.
        foreach (var t in new[] { typeof(Glimpse), typeof(Dot), typeof(Blow), typeof(Habit) }) Assert.DoesNotContain(t.GetProperties(), p => p.PropertyType == typeof(Package) || p.PropertyType == typeof(Rule) || p.PropertyType == typeof(OrderKind) || p.Name.Contains("Order"));
    }

    [Fact] public void DifferentHabitsLookDifferent()
    {
        var s = RivalMatch.Start("rusk").Scenario(); Habit Of(Package p) { var rec = new Recording(); RivalFight.Play(s, T, _ => p, _ => Packages.Press(), 0, rec: rec); return RivalEyes.Habits(RivalEyes.Watch(rec), 0, T)[UnitKind.Rifle]; }
        var far = Of(new() { Attack = [new(Act.AimWeakest), new(Act.BackAway, new Condition(Cond.Reloading)) { Value = 9 }, new(Act.Shoot)] }); var on = Of(new() { Attack = [new(Act.AimNearest), new(Act.Chase, new Condition(Cond.Reloading)) { Value = 1 }, new(Act.Shoot)] });
        Assert.True(far.Back > on.Back + .2f, $"{far.Back} {on.Back}"); Assert.True(on.Forward > far.Forward + .2f, $"{on.Forward} {far.Forward}"); Assert.True(far.Weakest > on.Weakest); Assert.True(Habit.Apart(far, on) > 1); Assert.Equal(0, Habit.Apart(on, on));
    }

    [Fact] public void BothSidesGetTheSameArmyOnEveryStage()
    {
        foreach (var who in Rivals.All) for (int r = 0; r < 12; r++)
        {
            var m = RivalMatch.Start(who.Id); for (int i = 0; i < r; i++) m.Finish(-1, new()); var s = m.Scenario(); var a = s.Squads.Where(q => q.Team == 0).ToList(); var b = s.Squads.Where(q => q.Team == 1).ToList();
            Assert.Equal(a.Select(q => (q.Kind, q.Count, MathF.Round(q.X, 2))), b.Select(q => (q.Kind, q.Count, MathF.Round(s.Width - q.X, 2)))); Assert.All(b, q => Assert.NotNull(q.Package));
        }
    }

    // ------------------------------------------------------------------ what they say

    [Fact] public void WhatTheySayIsWhatTheyChanged()
    {
        foreach (var (p, t) in Every)
        {
            log.WriteLine($"{p.Who} round {t.Round + 1}: {(t.Thought.Says == "" ? "(nothing)" : t.Thought.Says)}   practice {t.Thought.With}/{t.Thought.Without} of {t.Thought.Of}, truly {t.TrulyBefore:0%} to {t.TrulyAfter:0%}");
            string All(Package x) => string.Join("|", x.Attack.Concat(x.Reflexes).Select(RuleText.Describe));
            foreach (var c in t.Thought.Changes)
            {
                Assert.Equal(All(t.Before[c.Kind]), string.Join("|", c.Package.Where(l => l.Mark <= 0).Select(l => l.Text))); Assert.Equal(All(t.After[c.Kind]), string.Join("|", c.Package.Where(l => l.Mark >= 0).Select(l => l.Text))); Assert.Contains(c.Package, l => l.Mark != 0);
                var known = c.Package.SelectMany(l => Regex.Matches(l.Text, @"[\d.]+").Select(n => n.Value.TrimEnd('.'))).ToHashSet(); foreach (Match n in Regex.Matches(c.Says, @"\d+(\.\d+)?")) Assert.Contains(n.Value, known); Assert.DoesNotContain("{", c.Says); Assert.DoesNotContain("  ", c.Says);
            }
            // Units that are not mentioned have not changed.
            foreach (var k in t.Before.Keys) if (t.Thought.Changes.All(c => c.Kind != k)) Assert.Equal(All(t.Before[k]), All(t.After[k])); if (t.Thought.Because != "") Assert.Contains(RivalWords.Cap(t.Thought.Because) + ".", t.Thought.Beliefs);
        }
        Assert.True(Every.Count(x => x.T.Thought.Changes.Count > 0) >= 6);
    }

    [Fact] public void TakingTheChangeOutMakesThemLoseMore()
    {
        // Against the player they had in mind, on starts they never practised.
        float with = 0, without = 0; int n = 0, worse = 0;
        foreach (var (p, t) in Every.Where(x => x.T.Thought is { Changes.Count: > 0, Bored: false }))
        {
            float a = Rate(t.Next, t.Thought.Copy.GetValueOrDefault, t.After.GetValueOrDefault, 40000, 30, t.Thought.Waits, t.Thought.Tough), b = Rate(t.Next, t.Thought.Copy.GetValueOrDefault, t.Before.GetValueOrDefault, 40000, 30, t.Thought.Waits, t.Thought.Tough); with += a; without += b; n++; if (a <= b) worse++; log.WriteLine($"{p.Who} round {t.Round + 1}: {a:0%} with, {b:0%} without");
        }
        Assert.True(with / n > without / n + .15f, $"{with / n:0%} with, {without / n:0%} without"); Assert.True(worse <= n / 10, $"{worse} of {n} changes did not hold up");
    }

    // ------------------------------------------------------------------ a race

    [Fact] public void TheyGetBetterAgainstSomeoneWhoNeverChanges()
    {
        var turns = Same.Value.SelectMany(p => p.Turns).Where(t => t.Thought is { Changes.Count: > 0, Bored: false }).ToList(); float before = turns.Average(t => t.TrulyBefore), after = turns.Average(t => t.TrulyAfter);
        foreach (var p in Same.Value) log.WriteLine($"{p.Who}: {p.Match.You} to the player, {p.Match.Them} to the rival"); log.WriteLine($"against the packages they never saw: {before:0%} before, {after:0%} after");
        Assert.True(after > before + .1f, $"{before:0%} to {after:0%}"); Assert.True(Same.Value.Sum(p => p.Match.Them) > Same.Value.Sum(p => p.Match.You));
    }

    [Fact] public void SomeoneWhoAnswersCanComeBack()
    {
        foreach (var p in Answering.Value) log.WriteLine($"{p.Who}: {p.Match.You} to the player, {p.Match.Them} to the rival: {string.Join(" ", p.Match.Rounds.Select(r => r.Winner switch { 0 => "you", 1 => "them", _ => "level" }))}");
        // After losing a round and changing something, the next one is won more often than by someone who changes nothing.
        static (int Won, int Of) After(IEnumerable<Played> l) { int won = 0, of = 0; foreach (var p in l) for (int i = 1; i < p.Match.Rounds.Count; i++) if (p.Match.Rounds[i - 1].Winner == 1) { of++; if (p.Match.Rounds[i].Winner == 0) won++; } return (won, of); }
        var a = After(Answering.Value); var b = After(Same.Value); log.WriteLine($"the round after a loss: won {a.Won} of {a.Of} when answering, {b.Won} of {b.Of} when changing nothing"); Assert.True(a.Won > 0); Assert.True((float)a.Won / a.Of > (float)b.Won / Math.Max(1, b.Of));
    }

    [Fact] public void EachRivalStaysThemselves()
    {
        static string Way(RivalMatch m, UnitKind k) => string.Join("|", m.Theirs[k].Attack.Concat(m.Theirs[k].Reflexes).Select(RuleText.Describe)); var all = Same.Value.Concat(Answering.Value).ToList();
        foreach (var p in all) foreach (var (k, pack) in p.Match.Theirs) foreach (var r in pack.Attack.Concat(pack.Reflexes)) Assert.True(p.Match.Person.Likes(k, r) != null, $"{p.Who} would never do this: {RuleText.Describe(r)}");
        foreach (var who in Rivals.All) foreach (var k in Enum.GetValues<UnitKind>().Where(k => k is UnitKind.Rifle or UnitKind.Brawler or UnitKind.Lobber or UnitKind.Runner or UnitKind.Shieldbearer)) foreach (var r in who.Fresh(k).Append(who.Opening(k)).SelectMany(x => x.Attack)) Assert.True(who.Likes(k, r) != null, $"{who.Name}: {RuleText.Describe(r)}");
        // The same unit runs differently in different hands, and the same rival ends up somewhere else against a different player.
        var ways = all.SelectMany(p => p.Match.Theirs.Keys.Select(k => (p.Who, Kind: k, Way: Way(p.Match, k)))).ToList();
        foreach (var g in ways.GroupBy(w => w.Kind)) { log.WriteLine($"{g.Key}: {g.Select(w => w.Way).Distinct().Count()} ways in {g.Count()} matches"); foreach (var w in g) log.WriteLine($"   {w.Who}: {w.Way}"); }
        foreach (var a in ways) foreach (var b in ways) if (a.Kind == b.Kind && a.Who != b.Who) Assert.NotEqual(a.Way, b.Way);
        foreach (var (a, b) in Same.Value.Zip(Answering.Value)) Assert.NotEqual(a.Match.Theirs.Keys.Order().Select(k => Way(a.Match, k)), b.Match.Theirs.Keys.Order().Select(k => b.Match.Theirs.ContainsKey(k) ? Way(b.Match, k) : ""));
    }

    // ------------------------------------------------------------------ the match itself

    [Fact] public void TheSameRoundLeadsToTheSameThoughtEvenAfterSaving()
    {
        var m = RivalMatch.Start("rusk", 5); var rec = new Recording(); RivalFight.Play(m.Scenario(), T, Kite, m.Theirs.GetValueOrDefault, 0, rec: rec); m.Finish(0, RivalEyes.Habits(RivalEyes.Watch(rec), 0, T)); Assert.True(m.Pondering);
        var back = RivalMatch.FromJson(m.ToJson())!; Assert.Equal(m.ToJson(), back.ToJson()); Assert.True(back.Pondering); var a = new RivalMind(m, T).Think(); int was = SideWork.Threads; SideWork.Threads = 2; var b = new RivalMind(back, T).Think(); SideWork.Threads = was; Assert.Equal(a.Says, b.Says); Assert.Equal(a.With, b.With); Assert.Equal(a.Fights, b.Fights);
        m.Take(a); Assert.False(m.Pondering); Assert.Equal(a.Says, m.Rounds[^1].Change); Assert.Equal(m.ToJson(), RivalMatch.FromJson(m.ToJson())!.ToJson()); Assert.Null(RivalMatch.FromJson("{\"Who\":\"nobody\"}")); Assert.Null(RivalMatch.FromJson("broken")); Assert.Null(RivalMatch.FromJson(""));
    }

    [Fact] public void TheWinnerStaysAsTheyAreAndFiveRoundsEndIt()
    {
        var m = RivalMatch.Start("fen"); m.Finish(1, new()); Assert.False(m.Pondering); m.Finish(0, new()); Assert.True(m.Pondering); m.Finish(-1, new()); Assert.True(m.Pondering); m.Finish(1, new()); Assert.False(m.Pondering); m.Finish(1, new()); Assert.True(m.Pondering, "well ahead after two in a row, they get bored");
        m.Finish(1, new()); m.Finish(1, new()); Assert.True(m.Over); Assert.False(m.Pondering); Assert.Equal((1, 5), (m.You, m.Them));
    }

    [Fact] public void ThinkingStopsWhenTold()
    {
        var m = RivalMatch.Start("rusk"); for (int i = 0; i < 6; i++) m.Finish(-1, new()); var stop = new CancellationTokenSource(); var w = Task.Factory.StartNew(() => new RivalMind(m, T).Think(null, stop.Token), TaskCreationOptions.LongRunning); Thread.Sleep(150);
        Assert.False(w.IsCompleted); var clock = System.Diagnostics.Stopwatch.StartNew(); stop.Cancel(); Assert.ThrowsAny<AggregateException>(() => w.Wait(5000)); log.WriteLine($"stopped in {clock.ElapsedMilliseconds} ms"); Assert.True(w.IsFaulted || w.IsCanceled); Assert.True(clock.ElapsedMilliseconds < 1500);
    }

    [Fact] public void SideWorkKeepsToItsShareOfThePc()
    {
        int was = SideWork.Threads; SideWork.Threads = 3; int now = 0, most = 0; var done = new int[200]; int mine = OperatingSystem.IsLinux() ? GetPriority(0, 0) : 0, lowest = 99;
        SideWork.For(200, i => { int n = Interlocked.Increment(ref now); lock (done) { most = Math.Max(most, n); if (OperatingSystem.IsLinux()) lowest = Math.Min(lowest, GetPriority(0, 0)); } Thread.Sleep(1); Interlocked.Increment(ref done[i]); Interlocked.Decrement(ref now); }); SideWork.Threads = was;
        Assert.All(done, d => Assert.Equal(1, d)); Assert.InRange(most, 1, 3); if (OperatingSystem.IsLinux()) { log.WriteLine($"niceness {mine} here, {lowest} or more there"); Assert.True(lowest > mine || mine >= 19); }
        Assert.Throws<InvalidOperationException>(() => SideWork.For(10, i => { if (i == 4) throw new InvalidOperationException(); }));
    }
    [DllImport("libc", EntryPoint = "getpriority")] static extern int GetPriority(int which, int who);
}
