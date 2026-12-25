using System.Globalization; using System.Numerics; using System.Text.RegularExpressions; using Macrocraft.Sim; using Xunit;
/// <summary>What a player does by hand, written down as a package: it carries over good ideas and mistakes alike, and says nothing that was not seen.</summary>
public class ShownByHandTests
{
    static readonly Tuning T = new();
    /// <summary>Somebody new to the genre, in a game that runs at half speed: twice as quick for the fight, and no quicker for themselves.</summary>
    static readonly BotSkill Slow = new("newcomer", 90, .225f, .06f, .11f, .45f, .9f, .7f, 1f);
    static Drill D(string id) => Drills.All.First(d => d.Id == id);
    static LabFight Overrun(Package? p) { var f = new LabFight(Campaign.All[0]); f.Packages[0] = p; return f; }

    static (World W, Recording Rec) Play(Scenario s, BotPlan plan, int seed)
    {
        var w = s.Build(T, 1, 0); var bot = new HumanBot(s, Slow, plan, seed); var rec = new Recording(); rec.Add(w); while (w.Winner < 0) { bot.Act(w); w.Step(); rec.Add(w); } return (w, rec);
    }
    static HandNotes Write((World W, Recording Rec) x, Func<Package, LabFight> with) => MyHands.Write(MyHands.Watch(x.Rec, x.W.Tick, T, MyHands.Led(x.Rec, x.W.Tick, x.W.Log)[0], x.W.Log), with, T);
    static float Wins(Func<Package, LabFight> with, Package p, int runs = 20) { int n = 0; Parallel.For(1, runs + 1, i => { if (with(p.Clone()).Run(T, (ulong)i).Won) Interlocked.Increment(ref n); }); return (float)n / runs; }

    static float Meets(Drill d, Package p, int runs = 20) { int n = 0; Parallel.For(1, runs + 1, i => { if (d.Fight(p.Clone()).Run(T, (ulong)i).Passed) Interlocked.Increment(ref n); }); return (float)n / runs; }

    [Fact] public void SlowHandsLoseTheFirstFightAndTheirCopyWinsIt()
    {
        var plan = new BotPlan { Step = StepWay.Back, Focus = FocusOn.Nearest, Abilities = false }; int won = 0; Parallel.For(1, 13, i => { if (Play(Campaign.All[0], plan, i).W.Winner == 0) Interlocked.Increment(ref won); }); Assert.True(won <= 1, $"by hand it was won {won} times of 12");
        var copies = Enumerable.Range(1, 3).Select(i => Write(Play(Campaign.All[0], plan, i), Overrun)).ToList(); Assert.All(copies, c => Assert.Contains(c.Package!.Attack, r => r.Do == Act.BackAway && r.When.Any(w => w.Kind == Cond.Reloading)));
        float mean = copies.Average(c => Wins(Overrun, c.Package!)); Assert.True(mean >= .25f, $"the copies win {mean:0%}: {string.Join(" / ", copies.Select(c => string.Join(" ", c.Rules.Select(r => r.Says))))}");
    }

    [Fact] public void AWrongIdeaStaysWrong()
    {
        // Backing away from runners, who are faster.
        var d = D("cannot-outrun"); var copies = Enumerable.Range(1, 3).Select(i => Write(Play(d.ByHand(), new() { Step = StepWay.Forward }, i), d.Fight)).ToList();
        Assert.All(copies, c => Assert.Contains(c.Package!.Attack, r => r.Do == Act.BackAway)); float mean = copies.Average(c => Wins(d.Fight, c.Package!)); Assert.True(mean <= .25f, $"the copies win {mean:0%}"); Assert.True(Wins(d.Fight, d.Answer) >= .8f);
    }

    /// <summary>All of ours, sent somewhere at certain times, by somebody who does nothing else.</summary>
    static (World W, Recording Rec) Send(Scenario s, Func<int, (OrderKind Kind, float X, float Y)?> at)
    {
        var w = s.Build(T, 1, 0); var rec = new Recording(); rec.Add(w); while (w.Winner < 0) { if (at(w.Tick) is { } o && w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray() is { Length: > 0 } us) w.Issue(new(0, o.Kind, us, new(o.X, o.Y))); w.Step(); rec.Add(w); } return (w, rec);
    }

    [Theory, InlineData(90, 29, 17), InlineData(78, 27, 15), InlineData(85, 31, 17), InlineData(96, 28, 15), InlineData(103, 30, 16), InlineData(81, 29, 16)]
    public void ClumsyHandsAreUnderstood(int from, int every, int shoot)
    {
        // Back and forth with no eye for the weapon: half a second of shooting, not quite half a second of walking away. For more than half of the time between shots they still are not on their way back.
        var d = D("step-back"); var x = Send(d.ByHand(), t => t < from ? null : (t - from) % every == 0 ? (OrderKind.Attack, 24, 13) : (t - from) % every == shoot ? (OrderKind.Move, 3, 13) : null);
        var n = Write(x, d.Fight); int sent = x.W.Log.Count(l => l.Cmd.Kind == OrderKind.Move); Assert.True(n.Package!.Attack.Exists(r => r.Do == Act.BackAway), $"{n.Facts.Pulled} of {sent} counted, {n.Facts.Habit.Back:0.00} back: {string.Join(" ", n.Rules.Select(q => q.Says))} {n.Word}"); Assert.InRange(n.Facts.Habit.Back, .05f, .5f); var r = n.Package.Attack.First(r => r.Do == Act.BackAway); Assert.Contains($"you pulled them back {n.Facts.Pulled} times", n.Rules.Select(q => q.Seen)); Assert.InRange(r.Value, 1, 6); Assert.True(n.Facts.Pulled >= sent / 2 && n.Facts.Pulled <= sent, $"{n.Facts.Pulled} of {sent} counted");
        float mine = Meets(d, n.Package), before = Meets(d, d.Starter); Assert.True(mine > before + .2f, $"the copy meets the goal {mine:0%} of the time, the package it started with {before:0%}");
    }

    /// <summary>Somebody who clicks to the other side of the enemy, lets everybody shoot for a moment, and clicks round again.</summary>
    static (World W, Recording Rec) Circle(Scenario s, float walk, float shoot, float turn, float room)
    {
        var w = s.Build(T, 1, 0); var rec = new Recording(); rec.Add(w); int next = 45; bool move = true;
        while (w.Winner < 0)
        {
            var us = w.Units.Where(u => u.Team == 0).ToList(); var foes = w.Units.Where(u => u.Team == 1).ToList();
            if (w.Tick >= next && us.Count > 0 && foes.Count > 0)
            {
                Vector2 m = new(us.Average(u => u.Pos.X), us.Average(u => u.Pos.Y)), c = new(foes.Average(u => u.Pos.X), foes.Average(u => u.Pos.Y)), off = Vector2.Normalize(m - c); bool go = move && Vector2.Distance(m, c) < 9; move = !move; next = w.Tick + (int)((go ? walk : shoot) * World.Rate);
                w.Issue(new(0, go ? OrderKind.Move : OrderKind.Attack, us.Select(u => u.Id).ToArray(), go ? Vector2.Clamp(c + room * new Vector2(off.X * MathF.Cos(turn) - off.Y * MathF.Sin(turn), off.X * MathF.Sin(turn) + off.Y * MathF.Cos(turn)), new(1.5f), new(s.Width - 1.5f, s.Height - 1.5f)) : c));
            }
            w.Step(); rec.Add(w);
        }
        return (w, rec);
    }

    /// <summary>In the thick of it, clicks that lead out are pulls, whichever way they go. Clicks to the other side of everybody are not, and no rule can say them.</summary>
    [Theory, InlineData("step-back", .4f), InlineData("step-back", .5f), InlineData("step-back", .8f), InlineData("step-back", .9f), InlineData("step-back", 1.3f), InlineData("step-back", 1.4f), InlineData("cannot-outrun", .5f), InlineData("cannot-outrun", .8f)]
    public void WalkingThroughTheEnemyIsNotSteppingBack(string id, float walk)
    {
        var d = D(id); var x = Circle(d.ByHand(), walk, .5f, MathF.PI, 6); var n = Write(x, d.Fight); int sent = x.W.Log.Count(l => l.Cmd.Kind == OrderKind.Move); string says = $"sent {sent} times, {n.Facts.Through} through, {n.Facts.Pulled} back, {n.Facts.Pushed} in: {string.Join(" ", n.Rules.Select(r => $"{r.Says} [{r.Seen}]"))} {n.Word}";
        Assert.True(n.Facts.Through >= 3 && n.Facts.Through > n.Facts.Pulled, says); Assert.False(n.Package!.Attack.Exists(r => r.Do is Act.BackAway or Act.Chase), says); Assert.StartsWith($"You sent them straight through the enemy {n.Facts.Through} times. ", n.Facts.Unsaid); if (n.Plain) Assert.StartsWith(n.Facts.Unsaid, n.Word);
        // The same hands, clicking away from them.
        var back = Write(Circle(d.ByHand(), walk, .5f, 0, 6), d.Fight); Assert.Equal(0, back.Facts.Through); Assert.Equal("", back.Facts.Unsaid); Assert.Contains(back.Package!.Attack, r => r.Do == Act.BackAway); Assert.Contains($"you pulled them back {back.Facts.Pulled} times", back.Rules.Select(r => r.Seen));
    }

    [Fact] public void GoingRoundAShieldIsWrittenDown()
    {
        var d = D("shield-wall"); var x = Circle(d.ByHand(), 1.2f, .8f, 2, 5); var n = Write(x, d.Fight); int sent = x.W.Log.Count(l => l.Cmd.Kind == OrderKind.Move), all = 0, past = 0; var ours = x.Rec.Frames[0].Units.Where(u => u.Team == 0).Select(u => u.Id).ToHashSet();
        foreach (var e in x.Rec.Frames.SelectMany(f => f.Events)) if (ours.Contains(e.Other)) if (e.Kind == EvKind.Blocked) all++; else if (e.Kind == EvKind.Hit) { all++; past++; }
        Assert.Equal((float)past / all, n.Facts.Past, 3); Assert.InRange(n.Facts.Rounded, 3, sent); string says = $"{sent} times sent, {past} of {all} got past. {string.Join(" ", n.Rules.Select(r => $"{r.Says} [{r.Seen}]"))} {n.Word}";
        Assert.True(n.Package!.Attack.Exists(r => r.Do == Act.Flank), says); Assert.Contains($"you sent them round {n.Facts.Rounded} times", n.Rules.Select(r => r.Seen));
        // Standing in front of them is not going round.
        var front = Write(Send(d.ByHand(), t => t == 0 ? (OrderKind.Attack, 15, 8) : null), d.Fight); Assert.Equal(0, front.Facts.Rounded); Assert.DoesNotContain(front.Package!.Attack, r => r.Do == Act.Flank); if (front.Plain) Assert.EndsWith("Get them round behind the shields and I will see it.", front.Word);
    }

    [Fact] public void ASquadThatComesLaterIsSeenToo()
    {
        var s = new Scenario { Id = "later", Title = "Later", Width = 40, Height = 26, TimeLimit = 60, Squads = { new(0, UnitKind.Brawler, 1, 4, 4) { Group = 1 }, new(0, UnitKind.Rifle, 6, 10, 13) { Group = 2, At = 3 }, new(1, UnitKind.Brawler, 3, 30, 13) { Attack = new(8, 13) } } };
        var x = Send(s, t => t == 100 ? (OrderKind.Attack, 20, 13) : null); var led = MyHands.Led(x.Rec, x.W.Tick, x.W.Log).Single(q => q.Tag == 2); var f = MyHands.Watch(x.Rec, x.W.Tick, T, led, x.W.Log); Assert.Equal(led.Shots, f.Habit.Shots); Assert.True(f.Habit.Shots > 5);
        LabFight With(Package p) { var l = new LabFight(s); l.Packages[1] = p; return l; } Assert.Equal(["Aim at the nearest.", "Always move in and attack."], MyHands.Write(f, With, T).Rules.Select(r => r.Says));
    }

    [Fact] public void WhoOnlyStoodIsToldSo()
    {
        var d = D("step-back"); var n = Write(Send(d.ByHand(), t => t == 0 ? (OrderKind.Attack, 20, 13) : null), d.Fight); Assert.True(n.Plain); Assert.Equal("They stood and shot the whole time, so that is all I can write. Step back while they reload and I will see it.", n.Word); Assert.Equal(["Aim at the nearest.", "Always move in and attack."], n.Rules.Select(r => r.Says));
        // Where the enemy is faster, stepping back is the trap, so it is not what gets suggested.
        var fast = D("cannot-outrun"); Assert.DoesNotContain("Step back", Write(Send(fast.ByHand(), t => t == 0 ? (OrderKind.Attack, 20, 13) : null), fast.Fight).Word);
    }

    [Fact] public void WhatAPackageDidIsNotTheirs()
    {
        // The first fight again: on a package for a while, then steered by hand.
        var s = Campaign.All[0]; var w = s.Build(T, 1, 0); var bot = new HumanBot(s, Slow, new() { Step = StepWay.Back, Abilities = false }, 2); var rec = new Recording(); rec.Add(w); var kite = Packages.Kite(); int shots = 0;
        w.Issue(new(0, OrderKind.Idle, w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(), SetsPackage: true, Package: kite));
        while (w.Winner < 0)
        {
            bot.Act(w); if (w.Time > 8) foreach (var u in w.Units) if (u.Team == 0) u.Package = null; var bare = w.Units.Where(u => u is { Team: 0, Package: null }).Select(u => u.Id).ToHashSet(); w.Step(); rec.Add(w); shots += w.Events.Count(e => e.Kind == EvKind.Shot && bare.Contains(e.Unit));
        }
        var f = MyHands.Watch(rec, w.Tick, T, new(1, UnitKind.Rifle, 9, 1, 1), w.Log); Assert.True(shots > 0 && w.Time > 8); Assert.InRange(f.Habit.Shots, shots - 9, shots); // Shots on the very tick the package went are nobody's.
        // Somebody who never leads a squad without a package has shown nothing.
        w = s.Build(T, 1, 0); rec = new(); rec.Add(w); w.Issue(new(0, OrderKind.Idle, w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(), SetsPackage: true, Package: kite)); w.Issue(new(0, OrderKind.Attack, w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(), new(30, 15))); while (w.Winner < 0) { w.Step(); rec.Add(w); }
        Assert.Empty(MyHands.Led(rec, w.Tick, w.Log));
    }

    public static IEnumerable<object[]> Shown => new (string Id, BotPlan Plan)[] { ("step-back", new() { Step = StepWay.Back }), ("catch-kiter", new() { Step = StepWay.Forward, Focus = FocusOn.Weakest, Room = 0 }), ("cannot-outrun", new() { Step = StepWay.Forward }), ("focus", new() { Focus = FocusOn.Weakest }) }.SelectMany(x => Enumerable.Range(1, 2).Select(i => new object[] { x.Id, x.Plan, i }));
    /// <summary>Counts again, in another way and straight from the recording, every number that stands beside a rule.</summary>
    [Theory, MemberData(nameof(Shown))] public void EveryNumberCanBeCountedAgain(string id, BotPlan plan, int seed)
    {
        var d = D(id); var x = Play(d.ByHand(), plan, seed); var n = Write(x, d.Fight); var p = n.Package!; var frames = x.Rec.Frames; float cool = T[UnitKind.Rifle].Cooldown * World.Rate; static float Gap(in UnitFrame a, in UnitFrame b) => Vector2.Distance(a.Pos, b.Pos) - a.Radius - b.Radius;
        int shots = 0, choices = 0, near = 0, weak = 0, mates = 0, same = 0, still = 0; var last = new Dictionary<int, (int At, int Tick)>(); var between = new List<(float Gap, float Toward)>();
        for (int i = 1; i <= x.W.Tick; i++)
        {
            var was = frames[i - 1].Units.ToDictionary(u => u.Id); var foes = was.Values.Where(u => u.Team == 1).ToList();
            foreach (var e in frames[i].Events.Where(e => e.Kind == EvKind.Shot && was.TryGetValue(e.Unit, out var by) && by.Team == 0 && was.ContainsKey(e.Other)))
            {
                shots++; var me = was[e.Unit]; var it = was[e.Other]; var reach = foes.Where(f => Gap(me, f) <= T[UnitKind.Rifle].Range + .6f).ToList(); if (reach.Count > 1) { choices++; if (Gap(me, it) <= reach.Min(f => Gap(me, f)) + .3f) near++; if (it.Hp <= reach.Min(f => f.Hp) + .1f) weak++; }
                foreach (var (who, a) in last) if (who != me.Id && i - a.Tick < 30) { mates++; if (a.At == it.Id) same++; } last[me.Id] = (it.Id, i);
            }
            if (i % 3 != 0) continue; var now = frames[i].Units; var them = now.Where(u => u.Team == 1 && T[u.Kind].Threat >= .3f).ToList(); if (them.Count == 0) continue;
            foreach (var u in now.Where(u => u.Team == 0 && last.TryGetValue(u.Id, out var a) && i - a.Tick >= 3 && i - a.Tick <= cool)) { var foe = them.MinBy(f => Gap(u, f)); if (Gap(u, foe) >= 10) continue; if (u.Vel.Length() < .4f) still++; between.Add((Gap(u, foe), u.Vel.Length() < .4f ? 0 : Vector2.Dot(Vector2.Normalize(u.Vel), Vector2.Normalize(foe.Pos - u.Pos)))); }
        }
        // Orders to walk away from the enemies who are close, or toward them, or, out of a scuffle, to the other side of them. The same again within a moment is the same order.
        int Sent(string way)
        {
            int n = 0; (string? Way, int At) was = (null, -99);
            foreach (var (tick, c) in x.W.Log.Where(l => l.Cmd.Team == 0 && !l.Cmd.SetsPackage && l.Cmd.Kind != OrderKind.Ability))
            {
                var us = frames[tick].Units.Where(u => u.Team == 0 && c.Units.Contains(u.Id)).ToList(); if (us.Count == 0) continue; string? now = null; var mid = new Vector2(us.Average(u => u.Pos.X), us.Average(u => u.Pos.Y));
                var close = frames[tick].Units.Where(e => e.Team == 1 && us.Min(u => Gap(u, e)) < 8).ToList();
                if (c.Kind == OrderKind.Move && close.Count > 0) { var foe = new Vector2(close.Average(e => e.Pos.X), close.Average(e => e.Pos.Y)); var (a, b) = (c.Point - mid, foe - mid); float cos = Vector2.Dot(a, b) / (a.Length() * b.Length()); bool leaves = b.Length() < 3 && Vector2.Distance(c.Point, foe) > b.Length() + 2, over = cos > 0 && close.Count(e => Vector2.Dot(e.Pos - mid, a) > 0) * 4 >= close.Count * 3 || cos > .6f && b.Length() > .4f; now = leaves && over ? "through" : cos < -.3f || leaves ? "away" : cos > .3f ? "in" : null; }
                if (now != null && (now != was.Way || tick - was.At > 12) && now == way) n++; was = (now, tick);
            }
            return n;
        }
        float Share(IEnumerable<(float Gap, float Toward)> of, Func<float, bool> which) { var l = of.ToList(); return l.Count == 0 ? 0 : 100f * l.Count(m => which(m.Toward)) / l.Count; }
        Assert.Equal(p.Attack.Count + p.Reflexes.Count, n.Rules.Count); Assert.Equal((Sent("away"), Sent("in"), Sent("through")), (n.Facts.Pulled, n.Facts.Pushed, n.Facts.Through)); if (Regex.Match(n.Word, @"stood still (\d+)%") is { Success: true } stood) Assert.True(MathF.Abs(float.Parse(stood.Groups[1].Value) - 100f * still / between.Count) <= 1.01f, n.Word);
        for (int i = 0; i < p.Attack.Count; i++)
        {
            var r = p.Attack[i]; Assert.Equal(RuleText.Describe(p.Attack, i) + ".", n.Rules[i].Says); if (Regex.Match(n.Rules[i].Seen, @"\d+") is not { Success: true } m) { Assert.True(r.Do == Act.AimNearest && choices < 3); continue; }
            if (n.Rules[i].Seen.StartsWith("you ")) { Assert.Equal(int.Parse(m.Value), Sent(r.Do == Act.BackAway ? "away" : "in")); Assert.True(between.Count(b => r.Do == Act.BackAway ? b.Toward < -.3f : b.Toward > .3f) > .05f * between.Count); continue; }
            float said = float.Parse(m.Value, CultureInfo.InvariantCulture), true_ = r.Do switch { Act.AimNearest => 100f * near / choices, Act.AimWeakest => 100f * weak / choices, Act.AimWithSquad => 100f * same / mates, Act.BackAway => Share(between.Where(b => b.Gap < r.Value), t => t < -.3f), Act.Chase => Share(between.Where(b => b.Gap >= r.Value), t => t > .3f), _ => shots };
            Assert.True(MathF.Abs(said - true_) <= 1.01f, $"{n.Rules[i].Says} {n.Rules[i].Seen}, but it was {true_:0.0}");
        }
    }
}
