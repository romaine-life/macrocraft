using System.Runtime.InteropServices; using System.Text.RegularExpressions; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions; using static RivalTests;
/// <summary>Tests that look at whole matches. Those take a while to play, so whatever needs none is in RivalRoundTests, which runs beside these.</summary>
public partial class RivalTests(ITestOutputHelper log)
{
    internal static readonly Tuning T = new();

    // ------------------------------------------------------------------ matches played once and looked at by several tests

    sealed record Turn(int Round, UnitKind[] Army, Scenario Next, Dictionary<UnitKind, Package> Before, Dictionary<UnitKind, Package> After, RivalThought Thought, float TrulyBefore, float TrulyAfter);
    sealed record Played(string Who, RivalMatch Match, List<Turn> Turns);

    internal static Package? Kite(UnitKind k) => k == UnitKind.Lobber ? Packages.Bombard() : Packages.Kite();
    static Package? Press(UnitKind k) => k switch { UnitKind.Lobber => Packages.Bombard(), UnitKind.Rifle => Packages.Press(), _ => Packages.Encircle() };
    internal static float Rate(Scenario s, Func<UnitKind, Package?> you, Func<UnitKind, Package?> them, int from = 1, int n = 30, RivalOpening open = default, float tough = 1) { var got = new float[n]; SideWork.For(n, i => got[i] = RivalFight.Play(s, T, you, them, (ulong)(from + i), open, tough).Win); return got.Average(); }

    /// <summary>Plays a match without hands. A player who answers looks at the packages they lost to and picks the best of a short list against them.</summary>
    static Played Play(string who, Func<UnitKind, Package?> start, bool answers, int from = 0, int rounds = 5, int seed = 1)
    {
        var m = RivalMatch.Start(who, seed); for (int i = 0; i < from; i++) m.Finish(-1, new()); m.Take(from == 0 ? new RivalMind(m, T).Think() : new() { Warm = true }); rounds += from; var turns = new List<Turn>(); var mine = new Dictionary<UnitKind, Package?>(); Package? You(UnitKind k) => mine.TryGetValue(k, out var p) ? p : start(k);
        while (!m.Over && m.Played < rounds)
        {
            var rec = new Recording(); float win = RivalFight.Play(m.Scenario(), T, You, m.Theirs.GetValueOrDefault, (ulong)(seed * 100 + m.Played), rec: rec).Win; m.Finish(win == 1 ? 1 : win == 0 ? 0 : -1, RivalEyes.Habits(RivalEyes.Watch(rec), 0, T)); if (m.Over) break; var next = m.Scenario();
            if (m.Pondering) { var old = m.Theirs.ToDictionary(x => x.Key, x => x.Value.Clone()); var th = new RivalMind(m, T).Think(); m.Take(th); if (!th.Warm) turns.Add(new(m.Played - 1, next.Squads.Select(q => q.Kind).Distinct().ToArray(), next, old, new(m.Theirs), th, Rate(next, You, old.GetValueOrDefault, n: 20), Rate(next, You, m.Theirs.GetValueOrDefault, n: 20))); }
            if (answers && win == 1) foreach (var k in next.Squads.Select(q => q.Kind).Distinct().ToList()) { var best = Answers(k).Append(You(k)).MaxBy(p => 1 - Rate(next, x => x == k ? p : You(x), m.Theirs.GetValueOrDefault, 100, 8)); mine[k] = best; }
        }
        return new(who, m, turns);
    }
    static IEnumerable<Package?> Answers(UnitKind k)
    {
        Rule R(Act a, params Condition[] w) => new(a, w); Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v }; var reload = new Condition(Cond.Reloading); Rule[][] steps = [[], [V(Act.Chase, 1, reload)], [V(Act.Chase, 3, reload)], [V(Act.BackAway, 3, reload)], [V(Act.BackAway, 6, reload)]]; Rule[] aims = [R(Act.AimNearest), R(Act.AimWeakest)];
        foreach (var a in aims) foreach (var s in steps) { var p = new Package { Attack = [a, .. s, R(k == UnitKind.Lobber ? Act.ShootAhead : k == UnitKind.Brawler ? Act.Surround : Act.Shoot)] }; p.LeftAlone = p.Attack; yield return p; }
    }
    internal static readonly string[] Names = Rivals.All.Select(r => r.Id).ToArray();
    /// <summary>
    /// Every match the tests look at, all side by side: each rival against somebody who never changes, against somebody who answers,
    /// with the last armies, which bring kegs, medics and harpooners, and a whole match against the package that wins most first rounds.
    /// </summary>
    static readonly Lazy<Played[]> All = new(() =>
    {
        var plays = new Func<string, Played>[] { w => Play(w, Kite, false), w => Play(w, Kite, true), w => Play(w, RivalMatch.First, false, 6, 2), w => Play(w, _ => Packages.HoldTheLine(), false, 0, 99) };
        return Task.WhenAll(plays.SelectMany(play => Names.Select(w => Task.Factory.StartNew(() => play(w), TaskCreationOptions.LongRunning)))).GetAwaiter().GetResult();
    });
    /// <summary>The whole match against the package that wins most first rounds, twice more from other places and with other ideas, so that one lucky round decides nothing.</summary>
    static readonly Lazy<Played[]> More = new(() => Task.WhenAll(new[] { 2, 3 }.SelectMany(seed => Names.Select(w => Task.Factory.StartNew(() => Play(w, _ => Packages.HoldTheLine(), false, 0, 99, seed), TaskCreationOptions.LongRunning)))).GetAwaiter().GetResult());
    static Played[] Set(int i) => All.Value[(i * Names.Length)..((i + 1) * Names.Length)];
    static Played[] Same => Set(0); static Played[] Answering => Set(1); static Played[] Whole => Set(3);
    static IEnumerable<(Played P, Turn T)> Every => All.Value.SelectMany(p => p.Turns.Select(t => (p, t)));
}
public partial class RivalRoundTests(ITestOutputHelper log)
{
    // ------------------------------------------------------------------ fair play

    [Fact] public void TheyOnlyKnowWhatASpectatorCouldSee()
    {
        var rec = new Recording(); RivalFight.Play(RivalMatch.Start("rusk").Scenario(), T, Kite, _ => Packages.Press(), 0, rec: rec); var seen = RivalEyes.Habits(RivalEyes.Watch(rec), 0, T);
        Assert.True(seen[UnitKind.Rifle].Shots > 20); Assert.InRange(seen[UnitKind.Rifle].Nearest, .9f, 1);
        foreach (var f in rec.Frames) for (int i = 0; i < f.Units.Length; i++) { ref var u = ref f.Units[i]; u.Package = null; u.Part = Part.Reflexes; u.Rule = u.Aim = -1; u.Order = OrderKind.Hold; u.OrderPoint = default; u.Target = 0; u.Tag = 0; u.Reload = 0; u.Phase = Phase.Ready; }
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(seen), System.Text.Json.JsonSerializer.Serialize(RivalEyes.Habits(RivalEyes.Watch(rec), 0, T)));
        // A practice fight watched as it goes by shows the same as its recording.
        var live = new Spectator(0, T); var again = new Recording(); RivalFight.Play(RivalMatch.Start("rusk").Scenario(), T, Kite, _ => Packages.Press(), 0, rec: again, eyes: live); Assert.Equal(System.Text.Json.JsonSerializer.Serialize(seen), System.Text.Json.JsonSerializer.Serialize(live.Habits()));
        // Nothing they work from has room for a package, a rule or an order.
        foreach (var t in new[] { typeof(Glimpse), typeof(Dot), typeof(Blow), typeof(Habit) }) Assert.DoesNotContain(t.GetProperties(), p => p.PropertyType == typeof(Package) || p.PropertyType == typeof(Rule) || p.PropertyType == typeof(OrderKind) || p.Name.Contains("Order"));
    }

    [Fact] public void DifferentHabitsLookDifferent()
    {
        var s = RivalMatch.Start("rusk").Scenario(); Habit Of(Package p) { var rec = new Recording(); RivalFight.Play(s, T, _ => p, _ => Packages.Press(), 0, rec: rec); return RivalEyes.Habits(RivalEyes.Watch(rec), 0, T)[UnitKind.Rifle]; }
        var far = Of(new() { Attack = [new(Act.AimWeakest), new(Act.BackAway, new Condition(Cond.Reloading)) { Value = 9 }, new(Act.Shoot)] }); var on = Of(new() { Attack = [new(Act.AimNearest), new(Act.Chase, new Condition(Cond.Reloading)) { Value = 1 }, new(Act.Shoot)] });
        Assert.True(far.Back > on.Back + .2f, $"{far.Back} {on.Back}"); Assert.True(on.Forward > far.Forward + .2f, $"{on.Forward} {far.Forward}"); Assert.True(far.Weakest > on.Weakest); Assert.True(Habit.Apart(far, on) > 1); Assert.Equal(0, Habit.Apart(on, on));
    }

    /// <summary>What they claim about somebody has to be what that somebody was plainly seen doing. It may still be the wrong reason, but never the wrong habit.</summary>
    [Fact] public void TheyOnlySayWhatTheySaw()
    {
        Package Lobbers() => new() { Attack = [new(Act.AimType) { Type = UnitKind.Lobber }, new(Act.AimNearest), new(Act.Shoot)] }; Package Mates() => new() { Attack = [new(Act.AimWithSquad), new(Act.AimNearest), new(Act.Shoot)] };
        var players = new (string Name, Func<Package> Rifles)[] { ("Press", Packages.Press), ("Kite", () => Packages.Kite()), ("far away", () => Packages.Kite(9)), ("lobbers first", Lobbers), ("all at one", Mates) }; var said = new Dictionary<string, List<string>>(); foreach (var p in players) said[p.Name] = []; int claims = 0;
        foreach (var who in Names.Take(2)) for (int stage = 0; stage < 3; stage++) foreach (var (name, rifles) in players)
        {
            var m = RivalMatch.Start(who); for (int i = 0; i < stage * m.StageRounds; i++) m.Finish(-1, new()); var eyes = new Spectator(0, T); RivalFight.Play(m.Scenario(), T, k => k == UnitKind.Rifle ? rifles() : RivalMatch.First(k), m.Theirs.GetValueOrDefault, 3, eyes: eyes); m.Finish(0, eyes.Habits()); var t = new RivalMind(m, T).Study(); said[name].AddRange(t.Beliefs);
            log.WriteLine($"{who} stage {stage + 1}, {name}: {string.Join(" ", t.Beliefs)}   ({string.Join(", ", m.Seen.Where(x => x.Value.Shots >= 4).Select(x => $"{x.Key}: back {x.Value.Back:0.00}, forward {x.Value.Forward:0.00}, sideways {x.Value.Side:0.00}, still {x.Value.Still:0.00}, nearest {x.Value.Nearest:0.00}, weakest {x.Value.Weakest:0.00}, together {x.Value.Together:0.00}, dodge {x.Value.Dodge:0.00}, ahead {x.Value.Ahead:0.00}, {string.Join(" ", x.Value.Picks.Select(y => $"{y.Key} {y.Value:0.00}"))}"))})");
            foreach (var (k, h) in m.Seen) foreach (var b in t.Beliefs.Where(b => b.StartsWith($"Your {RuleText.TypeNames(k)} ")))
            {
                claims++; bool ok = b.Contains("back away") ? h.Back >= .25f : b.Contains("step forward") ? h.Forward >= .25f : b.Contains("stand still") ? h.Still >= .6f : b.Contains("shuffle apart") ? h.Side >= .25f : b.Contains("least health") ? h.Weakest >= .6f && h.Weakest > h.Nearest : b.Contains("same target") ? h.Together >= .6f : b.Contains("nearest") ? h.Nearest >= .6f : b.Contains("aim where") ? h.Ahead >= .6f : b.Contains("aim straight") ? h.Ahead <= .35f : b.Contains("seldom still there") ? h.Dodge >= .6f : b.Contains("usually still there") ? h.Dodge <= .35f : b.EndsWith("s first.") && h.Nearest < .7f && h.Picks.Any(x => x.Value >= .6f && b.Contains($"go for {RuleText.TypeNames(x.Key)} first"));
                Assert.True(ok, $"{who} stage {stage + 1}, {name}: {b}");
            }
        }
        log.WriteLine($"{claims} claims"); Assert.True(claims > 40); Assert.Contains("Your rifles go for lobbers first.", said["lobbers first"]); Assert.Contains("Your rifles all go for the same target.", said["all at one"]); Assert.DoesNotContain("Your rifles stand still between shots.", said["Press"]); Assert.Contains(said["far away"], b => b.StartsWith("Your rifles back away"));
    }

    /// <summary>Two shieldbearers against a whole army walk round the table for a minute. Nobody should have to go after them.</summary>
    [Fact] public void ARivalGivesUpOnceHardlyAnythingIsLeft()
    {
        float? Quit(int left, float until = 20, bool fight = false)
        {
            var m = RivalMatch.Start("fen"); var s = m.Scenario(); var w = s.Build(T, 1, 0, q => q.Team == 0 ? RivalMatch.First(q.Kind) : m.Theirs[q.Kind]); foreach (var u in w.Units.Where(u => u.Team == 1).OrderByDescending(u => u.Kind).Skip(left)) u.Hp = 0;
            var nerve = new RivalNerve(); while (w.Time < until) { if (fight && w.Tick % 30 == 0) foreach (var u in w.Units) if (u.Team == 0) u.Hp *= .95f; if (nerve.Gone(w)) return w.Time; w.Step(); } return null;
        }
        Assert.InRange(Quit(1) ?? 0, T.RivalQuitAfter, T.RivalQuitAfter + 1); Assert.Null(Quit(8)); Assert.Null(Quit(5)); Assert.Null(Quit(1, 6 - .5f)); Assert.Null(Quit(1, 11, true)); foreach (string name in new[] { "They give up below this share of your strength (%)", "And hardly hurting you for (seconds)" }) Assert.Contains(new Tuning().Entries(), e => e.Group == "Rival" && e.Label == name);
    }

    [Fact] public void TheLabDoesNotGiveAwayNewUnits()
    {
        var m = RivalMatch.Start("rusk"); for (int i = 0; i < 3; i++) m.Finish(-1, new()); m.Theirs[UnitKind.Brawler].Attack.Insert(0, new(Act.AimWeakest)); var lab = m.ForLab(RivalMatch.First).Theirs; Package In(UnitKind k) => lab.First(x => x.Kind == k).Package!;
        Assert.Equal("Only a guess", In(UnitKind.Brawler).Name); Assert.NotEqual(m.Theirs[UnitKind.Brawler].Attack.Count, In(UnitKind.Brawler).Attack.Count); Assert.Equal(m.Theirs[UnitKind.Rifle].ToJson(), In(UnitKind.Rifle).ToJson());
        m.Finish(-1, new()); lab = m.ForLab(RivalMatch.First).Theirs; Assert.Equal(m.Theirs[UnitKind.Brawler].ToJson(), In(UnitKind.Brawler).ToJson());
    }

    /// <summary>A round in which the player gives the first order only after so many seconds.</summary>
    static Dictionary<UnitKind, Habit> Saw(RivalMatch m, Func<UnitKind, Package?> yours, float after)
    {
        var s = m.Scenario(); var w = s.Build(T, 1, 0, q => q.Team == 0 ? yours(q.Kind) : m.Theirs.GetValueOrDefault(q.Kind)); var a = new RivalLeader(0, s); var b = new RivalLeader(1, s); var eyes = new Spectator(0, T); eyes.See(Glimpse.Of(w));
        while (w.Winner < 0) { if (w.Time >= after) a.Act(w); b.Act(w); w.Step(); eyes.See(Glimpse.Of(w)); } return eyes.Habits();
    }
    /// <summary>A player needs a moment to look round and give the order. That is not the same as standing there until they arrive.</summary>
    [Fact] public void OnlyAnArmyThatStaysPutIsSaidToWait()
    {
        foreach (var who in Names) for (int stage = 0; stage < 3; stage++) foreach (float after in new[] { 0, 1.5f, 3, 99 })
        {
            var m = RivalMatch.Start(who); for (int i = 0; i < stage * m.StageRounds; i++) m.Finish(-1, new()); var saw = Saw(m, RivalMatch.First, after); log.WriteLine($"{who} stage {stage + 1}, first order after {after} s: {string.Join(", ", saw.Select(x => $"{x.Key} {x.Value.Came:0.00}"))}");
            // Where runners come into view within two seconds nobody can be said to wait, and an order after three says nothing either way.
            Assert.All(saw.Values, h => Assert.InRange(h.Came, after == 99 ? 0 : after == 3 ? Habit.Waits + .01f : Habit.Comes, after == 99 ? Habit.Unsure : .65f)); if (after == 99 && stage == 0) Assert.All(saw.Values, h => Assert.Equal(0, h.Came)); if (stage > 0 || after is 0 or 1.5f) continue;
            m.Finish(0, saw); var t = new RivalMind(m, T).Study(); Assert.Equal(after == 99, t.Waits); Assert.Equal(after == 99, t.Beliefs.Contains("You wait for them to come to you."));
        }
    }

    /// <summary>They go by what they saw. The same packages look the same again, others do not, and a round in which nobody was seen says nothing either way.</summary>
    [Fact] public void FightingTheSameWayAgainIsNoticed()
    {
        foreach (var who in Names)
        {
            var m = RivalMatch.Start(who); m.Take(new() { Warm = true }); Dictionary<UnitKind, Habit> Saw(Package p, ulong start) { var eyes = new Spectator(0, T); RivalFight.Play(m.Scenario(), T, _ => p, m.Theirs.GetValueOrDefault, start, eyes: eyes); return eyes.Habits(); }
            var a = Saw(Packages.Kite(), 1); var b = Saw(Packages.Kite(), 2); var c = Saw(Packages.Press(), 3); log.WriteLine($"{who}: {RivalMatch.Alike(a, b):0.00} apart with the same package, {RivalMatch.Alike(b, c):0.00} with another");
            m.Finish(1, a); Assert.Equal(0, m.Same); m.Finish(1, b); Assert.Equal(1, m.Same); m.Finish(1, new()); Assert.Equal(1, m.Same); m.Finish(1, c); Assert.Equal(0, m.Same);
        }
    }

    /// <summary>Where a player goes is their hands and not their package. Running to a corner first must not look the same as walking straight in or standing still.</summary>
    [Fact] public void GoingOffToOneSideIsNoticed()
    {
        foreach (var who in Names) foreach (float aside in new[] { 0f, 11, -11 })
        {
            var m = RivalMatch.Start(who); m.Take(new() { Warm = true }); var eyes = new Spectator(0, T); RivalFight.Play(m.Scenario(), T, RivalMatch.First, m.Theirs.GetValueOrDefault, 2, new RivalOpening(false, 0, aside), eyes: eyes); m.Finish(0, eyes.Habits()); var t = new RivalMind(m, T).Study(); var h = m.Seen.Values.First();
            log.WriteLine($"{who}, {aside} to the side: seen {h.Along:0.0} along and {h.Aside:0.0} aside, came {h.Came:0.00}. {string.Join(" ", t.Beliefs)}"); bool off = aside != 0; Assert.Equal(off, t.Beliefs.Contains("You go off to one side and fight there.")); if (off) { Assert.Equal(MathF.Sign(aside), MathF.Sign(t.Open.Aside)); Assert.DoesNotContain("You wait for them to come to you.", t.Beliefs); } else Assert.Equal(0, t.Open.Aside);
        }
    }

    [Fact] public void BothSidesGetTheSameArmyOnEveryStage()
    {
        foreach (var who in Rivals.All) for (int r = 0; r < 12; r++)
        {
            var m = RivalMatch.Start(who.Id); for (int i = 0; i < r; i++) m.Finish(-1, new()); var s = m.Scenario(); var a = s.Squads.Where(q => q.Team == 0).ToList(); var b = s.Squads.Where(q => q.Team == 1).ToList();
            Assert.Equal(a.Select(q => (q.Kind, q.Count, MathF.Round(q.X, 2))), b.Select(q => (q.Kind, q.Count, MathF.Round(s.Width - q.X, 2)))); Assert.All(b, q => Assert.NotNull(q.Package));
        }
    }
}
public partial class RivalTests
{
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
            // Even when a second change was dropped, what is left has to be worth something. A reason for going after one kind of unit is about that kind.
            if (t.Thought is { Changes.Count: > 0, Bored: false, Gamble: false }) Assert.True(t.Thought.With - t.Thought.Without > 3.9f, $"{t.Thought.With} with it, {t.Thought.Without} without");
            // Out of ideas of their own, they fight the way they think the player does, and say that it is the player's way.
            if (t.Thought.YourWay) { Assert.StartsWith("Nothing of their own helped, so their ", t.Thought.Says); foreach (var c in t.Thought.Changes) { Assert.Contains($" {(p.Match.StageAt(t.Round + 1).Army.First(a => a.Kind == c.Kind).Count == 1 ? "copies" : "copy")} yours. They ", c.Says); Assert.Empty(RivalWords.Diff(t.Thought.Copy[c.Kind], t.After[c.Kind]).Added); Assert.Empty(RivalWords.Diff(t.Thought.Copy[c.Kind], t.After[c.Kind]).Gone); } }
            // Only somebody about to lose the match takes a chance, and they say so.
            if (t.Thought.Gamble) { Assert.True(t.Thought.With >= t.Thought.Without); Assert.StartsWith("They have nothing to lose, so ", t.Thought.Says); }
            if (t.Thought is { Because: var why and not "", Changes: [{ Added: var l }, ..] } && l.Count == 1 && t.Thought.Changes[0].Says is var says && Regex.Match(says, @"(?:shoot|go for) your (\w+) first") is { Success: true } first) Assert.StartsWith($"your {first.Groups[1].Value} ", why);
            // Units that are not mentioned have not changed. New ones are not told about: the page says they are new.
            var fresh = p.Match.NewAt(t.Round + 1); foreach (var k in t.Before.Keys.Except(fresh)) if (t.Thought.Changes.All(c => c.Kind != k)) Assert.Equal(All(t.Before[k]), All(t.After[k])); if (t.Thought.Because != "") Assert.Contains(RivalWords.Cap(t.Thought.Because) + ".", t.Thought.Beliefs);
            // Nothing changes that has not been met yet, and nothing at all when what they have is good enough.
            var met = p.Match.StageAt(t.Round).Army.Select(a => a.Kind).ToList(); Assert.All(t.Thought.Changes, c => Assert.Contains(c.Kind, met)); if (t.Thought.Content) Assert.Empty(t.Thought.Changes); if (t.Thought.Stolen) Assert.Equal("", t.Thought.Because);
        }
        Assert.True(Every.Count(x => x.T.Thought.Changes.Count > 0) >= 6);
    }

    [Fact] public void EveryChangeTheyCouldMakeCanBeSaidPlainly()
    {
        int n = 0; foreach (var who in Rivals.All) for (int played = 1; played <= 7; played += 3)
        {
            var m = RivalMatch.Start(who.Id); for (int i = 0; i < played; i++) m.Finish(-1, new()); foreach (var c in new RivalMind(m, T).Possible())
            {
                n++; bool one = m.StageAt(played).Army.First(a => a.Kind == c.Kind).Count == 1; Assert.StartsWith($"their {RivalWords.Name(c.Kind, one)} ", c.Says); if (one) Assert.Matches("^their [a-z]+ (will|threw|now copies) ", c.Says); Assert.DoesNotMatch(@"[{}]|  | ,|\bI\b|\bmy\b|\bme\b|\.$", c.Says); Assert.True(c.Says.Length < 230, c.Says); Assert.All(c.Added, x => Assert.DoesNotMatch(@"within 0(?!\.)|last 1 ", x)); Assert.Contains(m.StageAt(played - 1).Army, a => a.Kind == c.Kind); log.WriteLine($"{who.Name}, round {played}: {c.Says}.");
            }
        }
        log.WriteLine($"{n} changes"); Assert.True(n > 200);
    }

    [Fact] public void ThinkingStaysShort()
    {
        foreach (var (p, t) in Every) log.WriteLine($"{p.Who} round {t.Round + 1}: {t.Thought.Fights} fights, {t.Thought.Ideas} ideas"); Assert.All(Every, x => Assert.True(x.T.Thought.Fights < 2800, $"{x.P.Who} round {x.T.Round + 1}: {x.T.Thought.Fights}"));
    }

    [Fact] public void TakingTheChangeOutMakesThemLoseMore()
    {
        // Against the player they had in mind, on starts they never practised.
        float with = 0, without = 0; int n = 0, worse = 0;
        foreach (var (p, t) in Every.Where(x => x.T.Thought is { Changes.Count: > 0, Bored: false, Gamble: false }))
        {
            float a = Rate(t.Next, t.Thought.Copy.GetValueOrDefault, t.After.GetValueOrDefault, 40000, 90, t.Thought.Open, t.Thought.Tough), b = Rate(t.Next, t.Thought.Copy.GetValueOrDefault, t.Before.GetValueOrDefault, 40000, 90, t.Thought.Open, t.Thought.Tough); with += a; without += b; n++; if (a <= b) worse++; log.WriteLine($"{p.Who} round {t.Round + 1}: {a:0%} with, {b:0%} without");
        }
        Assert.True(with / n > without / n + .15f, $"{with / n:0%} with, {without / n:0%} without"); Assert.True(worse <= n / 10, $"{worse} of {n} changes did not hold up");
    }

    // ------------------------------------------------------------------ a race

    [Fact] public void TheyGetBetterAgainstSomeoneWhoNeverChanges()
    {
        var turns = Same.SelectMany(p => p.Turns).Where(t => t.Thought is { Changes.Count: > 0, Bored: false }).ToList(); float before = turns.Average(t => t.TrulyBefore), after = turns.Average(t => t.TrulyAfter);
        foreach (var p in Same) log.WriteLine($"{p.Who}: {p.Match.You} to the player, {p.Match.Them} to the rival"); log.WriteLine($"against the packages they never saw: {before:0%} before, {after:0%} after");
        // The score itself is mostly luck over so few rounds, and they hold back once well ahead. What has to hold is that an answer turns the odds, from behind to better than even.
        Assert.True(after > before + .1f, $"{before:0%} to {after:0%}"); Assert.True(after > .5f, $"{after:0%}");
    }

    [Fact] public void SomeoneWhoAnswersCanComeBack()
    {
        foreach (var p in Answering) log.WriteLine($"{p.Who}: {p.Match.You} to the player, {p.Match.Them} to the rival: {string.Join(" ", p.Match.Rounds.Select(r => r.Winner switch { 0 => "you", 1 => "them", _ => "level" }))}");
        // After losing a round and changing something, the next one is won more often than by someone who changes nothing.
        static (int Won, int Of) After(IEnumerable<Played> l) { int won = 0, of = 0; foreach (var p in l) for (int i = 1; i < p.Match.Rounds.Count; i++) if (p.Match.Rounds[i - 1].Winner == 1) { of++; if (p.Match.Rounds[i].Winner == 0) won++; } return (won, of); }
        var a = After(Answering); var b = After(Same); log.WriteLine($"the round after a loss: won {a.Won} of {a.Of} when answering, {b.Won} of {b.Of} when changing nothing"); Assert.True(a.Won > 0); Assert.True((float)a.Won / a.Of > (float)b.Won / Math.Max(1, b.Of));
    }

    /// <summary>The strongest package on the shelf wins the first round against anybody. Left alone it must not win the match, or there would be nothing to answer.</summary>
    [Fact] public void OnePackageNeverTouchedDoesNotWinAMatch()
    {
        var all = Whole.Concat(More.Value).ToList(); foreach (var p in all) { log.WriteLine($"{p.Who}: {p.Match.You} to the player, {p.Match.Them} to the rival: {string.Join(" ", p.Match.Rounds.Select(r => r.Winner switch { 0 => "you", 1 => "them", _ => "level" }))}"); foreach (var t in p.Turns) log.WriteLine($"   after round {t.Round + 1}: {(t.Thought.Says == "" ? "(nothing)" : t.Thought.Says)} {t.Thought.With}/{t.Thought.Without}, truly {t.TrulyBefore:0%} to {t.TrulyAfter:0%}"); }
        int won = all.Sum(p => p.Match.You), lost = all.Sum(p => p.Match.Them); log.WriteLine($"{all.Count(p => p.Match.You >= p.Match.Goal)} of {all.Count} matches and {won} of {won + lost} rounds to the player; the rounds after a change truly won by the rival {all.SelectMany(p => p.Turns).Where(t => t.Thought.Changes.Count > 0).Average(t => t.TrulyAfter):0%}, {all.SelectMany(p => p.Turns).Where(t => t.Thought.Changes.Count > 0).Average(t => t.TrulyBefore):0%} before it");
        // Nine matches with one to spare say more than three without: a rival who only wins two matches of three gets through three in 30 cases of 100, and through nine in 14.
        Assert.All(all, p => Assert.True(p.Match.Over)); Assert.True(all.Count(p => p.Match.Them == p.Match.Goal) >= 8, "an untouched package won more than one match of nine"); Assert.All(Names, who => Assert.True(all.Count(p => p.Who == who && p.Match.Them == p.Match.Goal) >= 2, who)); Assert.True(lost > won * 1.2f, $"{won} rounds to the player, {lost} to the rivals");
    }

    /// <summary>The habit they name as the one that counts really does count, on starts nobody practised.</summary>
    [Fact] public void TurningRoundTheHabitTheyNameBeatsTheirChange()
    {
        float kept = 0, turned = 0; int n = 0; foreach (var (p, t) in Every.Where(x => x.T.Thought.Changes.Count > 0))
        {
            var th = t.Thought; log.WriteLine($"{p.Who} round {t.Round + 1}: {(th.If == "" ? $"no single habit, at least {th.IfWon}" : $"if {th.If}, {th.IfWon} rounds of {th.Of}, not {th.With}")}"); if (th.If == "") continue;
            Assert.True(th.With - th.IfWon > 7.9f); Assert.DoesNotContain("{", th.If); Assert.Matches("^your? ", th.If); if (n++ >= 8) continue;
            float a = Rate(t.Next, th.Copy.GetValueOrDefault, t.After.GetValueOrDefault, 40000, 40, th.Open, th.Tough), b = Rate(t.Next, th.IfCopy.GetValueOrDefault, t.After.GetValueOrDefault, 40000, 40, th.IfOpen, th.Tough); kept += a; turned += b; log.WriteLine($"   on new starts: {a:0%} with the habit, {b:0%} with it turned round");
        }
        int looked = Math.Min(n, 8); Assert.True(looked >= 3); Assert.True(kept / looked > turned / looked + .15f, $"{kept / looked:0%} with the habits, {turned / looked:0%} without");
    }

    [Fact] public void EachRivalStaysThemselves()
    {
        // Rules they can't stand only turn up once nothing of their own has helped, and then they say so.
        static bool Pushed(Played p) => p.Turns.Any(t => t.Thought.YourWay || t.Thought.Reluctant);
        foreach (var (p, t) in Every) foreach (var c in t.Thought.Changes) { var (_, added) = RivalWords.Diff(t.Before[c.Kind], t.After[c.Kind]); if (added.Any(r => p.Match.Person.Likes(c.Kind, r) == null)) Assert.True(t.Thought.YourWay || t.Thought.Reluctant, $"{p.Who}: {t.Thought.Says}"); if (t.Thought is { Reluctant: true, Because: "", Sobered: false }) Assert.StartsWith("They've stopped being picky, so ", t.Thought.Says); }
        static string Way(RivalMatch m, UnitKind k) => string.Join("|", m.Theirs[k].Attack.Concat(m.Theirs[k].Reflexes).Select(RuleText.Describe)); var all = Same.Concat(Answering).Where(p => !Pushed(p)).ToList(); log.WriteLine($"{all.Count} matches of {Same.Length + Answering.Length} in which they got by with their own ideas"); Assert.True(all.Count >= 2);
        foreach (var p in all) foreach (var (k, pack) in p.Match.Theirs) foreach (var r in pack.Attack.Concat(pack.Reflexes)) Assert.True(p.Match.Person.Likes(k, r) != null, $"{p.Who} would never do this: {RuleText.Describe(r)}");
        foreach (var who in Rivals.All) foreach (var k in who.Stages.SelectMany(s => s.Army).Select(a => a.Kind).Distinct()) foreach (var r in who.Fresh(k).Append(who.Opening(k)).SelectMany(x => x.Attack)) Assert.True(who.Likes(k, r) != null, $"{who.Name}: {RuleText.Describe(r)}");
        // The same unit runs differently in different hands, and the same rival ends up somewhere else against a different player.
        var ways = all.SelectMany(p => p.Match.Theirs.Keys.Select(k => (p.Who, Kind: k, Way: Way(p.Match, k)))).ToList();
        foreach (var g in ways.GroupBy(w => w.Kind)) { log.WriteLine($"{g.Key}: {g.Select(w => w.Way).Distinct().Count()} ways in {g.Count()} matches"); foreach (var w in g) log.WriteLine($"   {w.Who}: {w.Way}"); }
        foreach (var a in ways) foreach (var b in ways) if (a.Kind == b.Kind && a.Who != b.Who) Assert.NotEqual(a.Way, b.Way);
        foreach (var (a, b) in Same.Zip(Answering).Where(x => !Pushed(x.First) || !Pushed(x.Second))) Assert.NotEqual(a.Match.Theirs.Keys.Order().Select(k => Way(a.Match, k)), b.Match.Theirs.Keys.Order().Select(k => b.Match.Theirs.ContainsKey(k) ? Way(b.Match, k) : ""));
    }
}
public partial class RivalRoundTests
{
    // ------------------------------------------------------------------ the match itself

    [Fact] public void TheSameRoundLeadsToTheSameThoughtEvenAfterSaving()
    {
        var m = RivalMatch.Start("rusk", 5); m.Take(new() { Warm = true }); var rec = new Recording(); RivalFight.Play(m.Scenario(), T, Kite, m.Theirs.GetValueOrDefault, 0, rec: rec); m.Finish(0, RivalEyes.Habits(RivalEyes.Watch(rec), 0, T)); Assert.True(m.Pondering);
        var back = RivalMatch.FromJson(m.ToJson())!; Assert.Equal(m.ToJson(), back.ToJson()); Assert.True(back.Pondering); var a = new RivalMind(m, T).Think(); int was = SideWork.Threads; SideWork.Threads = 2; var b = new RivalMind(back, T).Think(); SideWork.Threads = was; Assert.Equal(a.Says, b.Says); Assert.Equal(a.With, b.With); Assert.Equal(a.Fights, b.Fights);
        m.Take(a); Assert.False(m.Pondering); Assert.Equal(a.Says, m.Rounds[^1].Change); Assert.Equal(m.ToJson(), RivalMatch.FromJson(m.ToJson())!.ToJson()); Assert.Null(RivalMatch.FromJson("{\"Who\":\"nobody\"}")); Assert.Null(RivalMatch.FromJson("broken")); Assert.Null(RivalMatch.FromJson(""));
    }

    [Fact] public void TheWinnerStaysAsTheyAreAndFiveRoundsEndIt()
    {
        var m = RivalMatch.Start("fen"); m.Finish(1, new()); Assert.False(m.Pondering); m.Finish(0, new()); Assert.True(m.Pondering); m.Finish(-1, new()); Assert.True(m.Pondering); m.Finish(1, new()); Assert.False(m.Pondering); m.Finish(1, new()); Assert.True(m.Bored); Assert.True(m.Pondering, "well ahead after two in a row, they get bored");
        m.Finish(1, new()); m.Finish(1, new()); Assert.True(m.Over); Assert.False(m.Pondering); Assert.Equal((1, 5), (m.You, m.Them));
        // New units are tried out whoever won, and with them on the way nobody is bored.
        m = RivalMatch.Start("rusk"); Assert.True(m.Pondering); m.Take(new() { Warm = true }); Assert.False(m.Pondering); Assert.Null(m.Thought); m.Finish(-1, new()); m.Finish(1, new()); m.Finish(1, new()); Assert.False(m.Bored); Assert.Equal([UnitKind.Brawler], m.NewAt(m.Played)); Assert.True(m.Pondering);
        m.Finish(1, new()); Assert.False(m.Bored, "the first round in a new setting is no reason to be bored of it"); Assert.False(m.Pondering);
    }

    /// <summary>Closing the game in a bad round must not undo it, so the match remembers that a round is running.</summary>
    [Fact] public void AMatchRemembersThatARoundIsRunning()
    {
        var m = RivalMatch.Start("rusk"); m.Finish(1, new()); Assert.False(m.Running); m.Running = true; m = RivalMatch.FromJson(m.ToJson())!; Assert.True(m.Running); m.Finish(1, new()); Assert.False(m.Running); Assert.Equal((0, 2), (m.You, m.Them)); Assert.False(RivalMatch.FromJson(m.ToJson())!.Running);
    }

    /// <summary>What they counted on before a round stays with that round, so the page can say whether they were right.</summary>
    [Fact] public void WhatTheyHopedForIsWrittenDown()
    {
        var m = RivalMatch.Start("rusk"); m.Finish(0, new()); Assert.Equal(-1, m.Rounds[0].Hoped); m.Take(new() { Changes = [new(UnitKind.Rifle, "their rifles now wait", [], [], [])], Now = new(m.Theirs), With = 34, Without = 10, Of = 40 }); m.Finish(1, new()); Assert.Equal(85, m.Rounds[1].Hoped); m.Finish(0, new()); Assert.Equal(-1, m.Rounds[2].Hoped); Assert.Equal(m.ToJson(), RivalMatch.FromJson(m.ToJson())!.ToJson());
    }

    /// <summary>A rival who can't find anything of their own takes up what the player was seen doing, rules they can't stand included.</summary>
    [Fact] public void OutOfIdeasTheyFightYourWay()
    {
        int found = 0; foreach (var (who, yours) in new (string, Func<Package>)[] { ("rusk", Packages.HoldTheLine), ("fen", Packages.HoldTheLine), ("rusk", () => Packages.Kite(6)) })
        {
            var m = RivalMatch.Start(who, 3); m.Take(new() { Warm = true }); var eyes = new Spectator(0, T); RivalFight.Play(m.Scenario(), T, _ => yours(), m.Theirs.GetValueOrDefault, 5, eyes: eyes); m.Finish(0, eyes.Habits()); var t = new RivalMind(m, T).Think(); log.WriteLine($"{who} against {yours().Name}: {(t.Says == "" ? "(nothing)" : t.Says)} {t.With}/{t.Without}, {t.Ideas} ideas, {t.Fights} fights"); Assert.NotEmpty(t.Changes); Assert.True(t.Fights < 2800); if (!t.YourWay) continue;
            found++; m.Take(t); float win = Rate(m.Scenario(), _ => yours(), m.Theirs.GetValueOrDefault, 7000, 60); log.WriteLine($"   against the package itself they now win {win:0%}"); Assert.InRange(win, .25f, .75f);
        }
        log.WriteLine($"{found} times your way");
    }

    [Fact] public void ThePackageThatWonMostIsRemembered()
    {
        var m = RivalMatch.Start("rusk"); Assert.Null(m.Best); m.Finish(0, new()); Assert.Null(m.Best); m.Finish(1, new()); m.Finish(1, new()); var first = m.Theirs[UnitKind.Rifle].Clone(); Assert.Equal(2, m.Best!.Won);
        // Another package is counted on its own, and the same rules under another name are the same package.
        m.Theirs[UnitKind.Rifle] = Rivals.Get("quill").Opening(UnitKind.Rifle); m.Finish(1, new()); first.Name = "Something else"; m.Theirs[UnitKind.Rifle] = first; m = RivalMatch.FromJson(m.ToJson())!; m.Finish(1, new());
        Assert.Equal(2, m.Trust.Count); Assert.Equal(3, m.Best!.Won); Assert.Empty(RivalWords.Diff(m.Best.Package, first).Added);
        var past = RivalPast.FromJson(new RivalPast(m.You, m.Them, m.Best).ToJson())!; Assert.Equal((1, 4, 3), (past.You, past.Them, past.Best!.Won)); Assert.Equal(first.Attack.Count, past.Best.Package.Attack.Count); Assert.Null(RivalPast.FromJson("")); Assert.Null(RivalPast.FromJson("not a save"));
    }

    [Fact] public void AMatchKeepsTheNumbersItStartedWith()
    {
        var t = new Tuning { RivalGoal = 2, RivalStage = 1, RivalTime = 40 }; var m = RivalMatch.Start("quill", 1, t); Assert.Equal(40, m.Scenario().TimeLimit); m.Finish(0, new()); Assert.Contains(m.Scenario().Squads, q => q.Kind == UnitKind.Runner); m = RivalMatch.FromJson(m.ToJson())!; m.Finish(0, new()); Assert.True(m.Over);
        // Every kind of unit has a package to start with, on offer from the first round it is there.
        foreach (var who in Rivals.All) for (int i = 0; i < 9; i += 3) { m = RivalMatch.Start(who.Id); foreach (var (k, _) in m.StageAt(i).Army) Assert.Contains(m.ScenarioAt(i).Given, p => p.Name == RivalMatch.First(k).Name); }
        foreach (string name in new[] { "Rounds to win a match", "Longest round (seconds)" }) Assert.Contains(new Tuning().Entries(), e => e.Group == "Rival" && e.Label == name);
    }

    [Fact] public void NewUnitsAreBroughtInForACloseFight()
    {
        // Measured against the packages everybody starts with, on starts they did not practise. Settling on what is close beats turning up with the first thing they thought of.
        float plain = 0, tried = 0; int n = 0; foreach (var who in Rivals.All) for (int i = 0; i < 9; i += 3)
        {
            var m = RivalMatch.Start(who.Id); for (int r = 0; r < i; r++) m.Finish(1, new()); foreach (var (k, _) in m.StageAt(i).Army) if (!m.NewAt(i).Contains(k)) m.Theirs[k] = RivalMatch.First(k); if (i > 0) { m.You = m.Them; } Assert.NotEmpty(m.NewAt(i));
            float a = Rate(m.Scenario(), RivalMatch.First, m.Theirs.GetValueOrDefault, 5000, 120); var t = new RivalMind(m, T).Think(); Assert.True(t.Warm); Assert.Empty(t.Changes); var before = m.Theirs.Keys.Except(m.NewAt(i)).ToDictionary(k => k, k => m.Theirs[k].ToJson()); m.Take(t); Assert.False(m.Pondering); foreach (var (k, p) in before) Assert.Equal(p, m.Theirs[k].ToJson());
            float b = Rate(m.Scenario(), RivalMatch.First, m.Theirs.GetValueOrDefault, 5000, 120); plain += MathF.Abs(a - .5f); tried += MathF.Abs(b - .5f); n++; log.WriteLine($"{who.Name} from round {i + 1}: {a:0%} with the first idea, {b:0%} after trying some, {t.Fights} fights: {string.Join(" / ", m.NewAt(i).Select(k => k + ": " + string.Join("; ", m.Theirs[k].Attack.Concat(m.Theirs[k].Reflexes).Select(RuleText.Describe))))}"); Assert.True(t.Fights < 700);
        }
        log.WriteLine($"on average {plain / n:0%} from even with the first idea, {tried / n:0%} after trying some"); Assert.True(tried < plain); Assert.True(tried / n < .3f);
    }

    [Fact] public void MostRoundsAreSettledInTime()
    {
        // Level rounds score nothing, so a stage where neither side gets anywhere would never end. It happened with two medics on each side.
        foreach (var who in Rivals.All) for (int i = 0; i < 9; i += 3)
        {
            var m = RivalMatch.Start(who.Id); for (int r = 0; r < i; r++) m.Finish(-1, new()); var s = m.Scenario(); const int n = 20;
            foreach (var (name, them) in new (string, Func<UnitKind, Package?>)[] { ("the same", RivalMatch.First), ("theirs", m.Theirs.GetValueOrDefault) }) { var got = new float[n]; SideWork.For(n, x => got[x] = RivalFight.Play(s, T, RivalMatch.First, them, (ulong)(700 + x)).Win); int level = got.Count(x => x == .5f); log.WriteLine($"{who.Name} from round {i + 1}, the first packages against {name}: {level} of {n} level"); Assert.True(level < n / 2, $"{who.Name} from round {i + 1}: {level} of {n} rounds end level, so nobody gets anywhere with that army"); }
        }
    }

    [Fact] public void TheSheetSaysWhatThePlayerChangedAndTheRivalNeverLooks()
    {
        var m = RivalMatch.Start("rusk", 5); m.Take(new() { Warm = true }); Dictionary<UnitKind, Package?> Use(Package? p) => new() { [UnitKind.Rifle] = p }; var edited = Packages.Press(); edited.Attack.RemoveAt(0);
        foreach (var p in new[] { Packages.Kite(), Packages.Kite(), Packages.Press(), edited, null, Packages.Kite() }) m.Finish(-1, new(), Use(p));
        Assert.Equal(["", "You gave your rifles Press instead of Kite.", "You edited Press.", "You ran your rifles by hand.", "You gave your rifles Kite.", ""], m.Rounds.Select(r => r.Yours)); Assert.Equal(m.ToJson(), RivalMatch.FromJson(m.ToJson())!.ToJson());
        // Two players who were seen doing the same get the same answer, whatever their packages were called and whatever was in them.
        var rec = new Recording(); RivalFight.Play(RivalMatch.Start("rusk", 5).Scenario(), T, Kite, _ => Packages.Press(), 0, rec: rec); RivalThought Ask(Package p) { var x = RivalMatch.Start("rusk", 5); x.Take(new() { Warm = true }); x.Finish(0, RivalEyes.Habits(rec, 0, T), Use(p)); return new RivalMind(x, T).Think(); }
        string Told(RivalThought t) => System.Text.Json.JsonSerializer.Serialize(t); Assert.Equal(Told(Ask(Packages.Kite())), Told(Ask(Packages.Headhunter())));
    }

    /// <summary>At match point a rival with no real answer still does something, says that it is a gamble, and only does it then.</summary>
    [Fact] public void NobodyStandsStillAtMatchPoint()
    {
        // Where nobody can hurt anybody, nothing can help either.
        var calm = T.Clone(); calm[UnitKind.Rifle].Damage = 0; calm.RivalTime = 12; foreach (int you in new[] { 4, 1 })
        {
            var m = RivalMatch.Start("rusk", 3, calm); m.Finish(0, new()); m.You = you; var before = m.Theirs[UnitKind.Rifle].ToJson(); var t = new RivalMind(m, calm).Think(); log.WriteLine($"{you} rounds against them: {(t.Says == "" ? "(nothing)" : t.Says)}   {t.With}/{t.Without} of {t.Of}, {t.Ideas} ideas, {t.Fights} fights"); Assert.True(t.Fights < 2800); Assert.Equal(you == 4, t.Gamble);
            if (you == 1) { Assert.Empty(t.Changes); Assert.Equal(before, t.Now[UnitKind.Rifle].ToJson()); continue; }
            Assert.Single(t.Changes); Assert.True(t.With >= t.Without); Assert.Equal("", t.Because); Assert.StartsWith("They have nothing to lose, so their rifles ", t.Says); Assert.All(t.Now[UnitKind.Rifle].Attack, r => Assert.NotNull(m.Person.Likes(UnitKind.Rifle, r)));
        }
        // With a real answer at hand there is no need to gamble.
        var real = RivalMatch.Start("rusk", 3); real.Finish(0, new()); var rec = new Recording(); RivalFight.Play(real.Scenario(), T, Kite, real.Theirs.GetValueOrDefault, 5, rec: rec); real.Finish(0, RivalEyes.Habits(rec, 0, T)); real.You = 4; var th = new RivalMind(real, T).Think(); log.WriteLine($"{th.Says}   {th.With}/{th.Without}"); if (th.With - th.Without > 3.9f) Assert.False(th.Gamble);
    }

    [Fact] public void ThinkingStopsWhenTold()
    {
        var m = RivalMatch.Start("rusk"); for (int i = 0; i < 6; i++) m.Finish(-1, new()); var stop = new CancellationTokenSource(); var w = Task.Factory.StartNew(() => new RivalMind(m, T).Think(null, stop.Token), TaskCreationOptions.LongRunning); Thread.Sleep(150);
        Assert.False(w.IsCompleted); var clock = System.Diagnostics.Stopwatch.StartNew(); stop.Cancel(); Assert.ThrowsAny<AggregateException>(() => w.Wait(5000)); log.WriteLine($"stopped in {clock.ElapsedMilliseconds} ms"); Assert.True(w.IsFaulted || w.IsCanceled); Assert.True(clock.ElapsedMilliseconds < 1500);
    }

    [Fact] public void SideWorkKeepsToItsShareOfThePc()
    {
        int was = SideWork.Threads; SideWork.Threads = 3; SideWork.Polite = true; int now = 0, most = 0; var done = new int[200]; int mine = OperatingSystem.IsLinux() ? GetPriority(0, 0) : 0, lowest = 99;
        SideWork.For(200, i => { int n = Interlocked.Increment(ref now); lock (done) { most = Math.Max(most, n); if (OperatingSystem.IsLinux()) lowest = Math.Min(lowest, GetPriority(0, 0)); } Thread.Sleep(1); Interlocked.Increment(ref done[i]); Interlocked.Decrement(ref now); }); SideWork.Threads = was; SideWork.Polite = false;
        Assert.All(done, d => Assert.Equal(1, d)); Assert.InRange(most, 1, 3); if (OperatingSystem.IsLinux()) { log.WriteLine($"niceness {mine} here, {lowest} or more there"); Assert.True(lowest > mine || mine >= 19); }
        Assert.Throws<InvalidOperationException>(() => SideWork.For(10, i => { if (i == 4) throw new InvalidOperationException(); }));
    }
    [DllImport("libc", EntryPoint = "getpriority")] static extern int GetPriority(int which, int who);
}
