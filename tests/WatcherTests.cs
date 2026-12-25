using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
/// <summary>Gunners who watch you: they stop believing somebody who always turns back, rest for a while, and their eyes show it.</summary>
public class WatcherTests(ITestOutputHelper log)
{
    static Scenario Fight => Campaign.All.First(s => s.Id == "habits");
    static List<Unit> Guns(World w) => w.Units.Where(u => u.Team == 1).ToList();
    /// <summary>Seconds they rest once they have stopped believing.</summary>
    static float Rest => Fight.Squads.First(q => q.Team == 1).Package!.Attack.First(r => r.For > 0).For;
    static Frame Look(World w) => Frame.Of(w);

    [Fact] public void OnAClearDayEverybodySeesEverybody()
    {
        var w = Fight.Build(new Tuning()); w.Step(); w.Step(); w.Step(); w.Step(); var f = Look(w); Assert.All(f.Seen, Assert.True);
        // Hardly anywhere else, so scouting still matters.
        Assert.All(Campaign.All, s => Assert.Equal(s.Id is "habits" or "ring" or "false-face", s.ClearDay));
    }

    /// <summary>Three times over the line and back. All of them rest at once, the rear as well, and nobody fires a shell until they are awake again.</summary>
    [Fact] public void TurningBackThreeTimesPutsThemAllToRest()
    {
        float first = -1, last = -1, woke = -1; int fired = 0; var seen = new List<float>();
        Solutions.Run(Fight, 1, 0, null, Solutions.For["habits"], null, w =>
        {
            var g = Guns(w); if (g.Count == 0) return; int rest = g.Count(u => World.OffGuard(u) > 0); if (rest > 0 && first < 0) first = w.Time; if (rest == g.Count && last < 0) last = w.Time; if (last > 0 && rest == 0 && woke < 0) woke = w.Time;
            if (rest == g.Count) fired += w.Events.Count(e => e.Kind == EvKind.ShellFired); if (w.Tick % 6 == 0 && last < 0) seen.Add(Look(w).Units.Where(u => u.Team == 1).Average(u => u.Belief));
        });
        Assert.InRange(first, 5, 10); Assert.InRange(last - first, 0, .5f); Assert.Equal(0, fired); if (woke > 0) Assert.InRange(woke - last, Rest - 1, Rest + 1);
        // The lids sink step by step, and never lift while the player keeps turning back.
        Assert.Equal(1, seen[0]); for (int i = 1; i < seen.Count; i++) Assert.True(seen[i] <= seen[i - 1] + .01f, $"their eyes opened again, from {seen[i - 1]:0.00} to {seen[i]:0.00}"); Assert.True(seen.Select(x => MathF.Round(x, 1)).Distinct().Count() >= 3);
    }

    [Fact] public void EyesShowWhatTheyDo()
    {
        var p = Packages.Press(); Solutions.Run(Fight, 3, .4f, null, Solutions.For["habits"], null, w =>
        {
            if (w.Tick % 5 != 0) return; var f = Look(w);
            foreach (var u in f.Units) if (u.Team == 0) Assert.False(u.Watches); else { Assert.True(u.Watches); Assert.InRange(u.Belief, 0, 1); Assert.Equal(u.Belief == 0, u.WornOut > 0); }
        });
        Assert.DoesNotContain(Look(Campaign.All.First(s => s.Id == "the-bet").Build(new Tuning())).Units, u => u.Watches);
    }

    [Fact] public void WalkingStraightInLoses()
    {
        foreach (var p in Fight.Given.Append(null!)) { var w = Solutions.Run(Fight, 1, 0, _ => p); Assert.Equal(1, w.Winner); Assert.True(Guns(w).Count >= 5, $"{p?.Name ?? "no package"} got too close"); }
    }

    /// <summary>The red line is the truth. Whoever turns back before it has dared nothing and fools nobody, however often he does it. Once most of the squad has been over it, it counts.</summary>
    [Theory, InlineData(.4f, false), InlineData(1.5f, false), InlineData(-2, true)] public void OnlyWhoeverStepsOverTheLineFoolsThem(float before, bool fooled)
    {
        var w = Fight.Build(new Tuning()); int turns = 0; bool forth = false; float least = 1, reach = w.T[UnitKind.Lobber].Range;
        while (w.Winner < 0 && turns < 6 && least > 0)
        {
            var us = w.Units.Where(u => u.Team == 0).ToList(); float gap = us.Min(u => Guns(w).Min(e => World.Gap(u, e))) - reach; least = MathF.Min(least, Guns(w).Average(u => w.Belief(u)!.Value));
            if (forth ? gap < before : gap > MathF.Max(0, before) + 2) { forth = !forth; if (!forth) turns++; w.Issue(new(0, OrderKind.Move, us.Select(u => u.Id).ToArray(), forth ? There : Back)); }
            w.Step();
        }
        Assert.Equal(fooled ? 3 : 6, turns); Assert.Equal(fooled ? 0 : 1, least);
    }

    /// <summary>
    /// The fooling is up to the player. A package can turn round by itself whenever a gun is near, and when that happened just before the line it won nearly every time with
    /// nobody at the keyboard. These are the best of 1,300 packages that try it, from both sides of the line.
    /// </summary>
    [Fact] public void NoPackageFoolsThemByItself()
    {
        static Condition C(Cond k, float v = 0) => new(k, v); static Rule Close(Cond c, float v) => new(Act.Chase, C(Cond.Reloading), C(c, v)) { Value = 1.5f }; static Rule Away(float line, float keep) => new(Act.BackAway, C(Cond.EnemyWithin, line)) { Value = 14, For = keep };
        const int tries = 20; int most = 0;
        foreach (var (line, keep) in new[] { (12f, .5f), (11.5f, .5f), (11, .5f), (10.5f, .5f), (10, .5f), (9.5f, .5f), (9, .5f), (9, 2.5f), (8.5f, 1), (7.5f, 2.5f) }) foreach (bool dodges in new[] { false, true })
        {
            var p = new Package { Name = $"Turns round at {line}", Attack = [new(Act.AimNearest), Close(Cond.TargetWorn, 0), new(Act.Shoot, C(Cond.TargetWorn)), Close(Cond.EnemyWithin, 6.5f), new(Act.Shoot, C(Cond.EnemyWithin, 6.5f)), Away(line, keep), new(Act.Shoot)], AloneWithin = 14 };
            if (dodges) p.Reflexes.Add(new(Act.Dodge, C(Cond.ShellComing))); int won = 0; Parallel.For(1, tries + 1, i => { if (Solutions.Run(Fight, (ulong)i, i == 1 ? 0 : .4f, _ => p).Winner == 0) Interlocked.Increment(ref won); }); log.WriteLine($"{p.Name} for {keep}{(dodges ? ", dodges" : "")}: {won} of {tries}"); most = Math.Max(most, won);
        }
        Assert.True(most <= tries / 4, $"one of them wins {most} of {tries} with nobody at the keyboard");
    }

    /// <summary>
    /// What the fight is about: whoever has the right idea wins with slow hands too, as long as a package does the shooting. The same idea and good hands alone are too slow,
    /// because the guns don't rest long enough for them, not even for those who click attack again before the weapons are loaded.
    /// </summary>
    [Fact] public void TheRightIdeaAndAPackageBeatGoodHands()
    {
        var slow = new BotSkill("slow", 55, .5f, .08f, .2f, .9f, 2, .3f, .9f); const int tries = 24;
        int Won(BotSkill hands, Package? p, float dare, StepWay step, float stride = 0)
        {
            var s = FightMaker.Copy(Fight); s.Given = p == null ? [] : [p]; var plan = new BotPlan { Feints = 5, Dare = dare, Retreat = 2.5f, Step = step, Stride = stride, Dodge = false, Linger = step == StepWay.None ? .15f : 0, Use = p == null ? new Dictionary<int, PackageUse>() : new Dictionary<int, PackageUse> { [HumanBot.KeyOf(1, UnitKind.Rifle, false)] = new(0) } };
            int won = 0; Parallel.For(1, tries + 1, i => { if (HumanBot.Play(s, new Tuning(), hands, plan, i).Winner == 0) Interlocked.Increment(ref won); }); log.WriteLine($"{hands.Name}, {p?.Name ?? "by hand"}, {dare} over the line, steps {step} {stride}: {won} of {tries}"); return won;
        }
        // Whoever turns back when they fire is two or three over the line by then.
        var bad = new List<string>(); void Must(bool ok, string what) { if (!ok) bad.Add(what); }
        foreach (float dare in new[] { 2f, 3 })
        {
            Must(Won(slow, Packages.Press(), dare, StepWay.None) >= tries / 2, $"slow hands with Press, {dare}"); Must(Won(BotSkill.Good, Packages.Press(), dare, StepWay.None) > tries * .65f, $"good hands with Press, {dare}");
            foreach (var (step, stride) in new[] { (StepWay.None, 0), (StepWay.Forward, 0), (StepWay.Forward, .25f), (StepWay.Forward, .35f) }) Must(Won(BotSkill.Good, null, dare, step, stride) < tries * .35f, $"by hand, {dare}, {step} {stride}");
        }
        Assert.True(bad.Count == 0, string.Join("; ", bad));
    }

    /// <summary>Half of the shells go where they stand and half where they were heading, and it stays like that when half of the gunners no longer bother to fire. So the briefing is right to the end.</summary>
    [Fact] public void TheyAimBothWaysForAsLongAsTheyFire()
    {
        var n = new int[3, 2]; for (ulong seed = 1; seed <= 12; seed++)
        {
            var seen = new HashSet<Shell>(); bool shut = false; Solutions.Run(Fight, seed, .4f, null, Solutions.For["habits"], null, w =>
            {
                var g = Guns(w); if (g.Count == 0 || shut) return; if (g.Any(u => World.OffGuard(u) > 0)) { shut = true; return; }
                int turns = (int)MathF.Round((1 - g.Average(u => w.Belief(u)!.Value)) * 3); foreach (var x in w.Shells) if (x.Team == 1 && seen.Add(x)) n[Math.Min(2, turns), x.Ahead ? 1 : 0]++;
            });
        }
        for (int k = 0; k < 3; k++) { log.WriteLine($"after {k} turns: {n[k, 0]} at them, {n[k, 1]} ahead of them"); Assert.InRange(n[k, 1] / (float)Math.Max(1, n[k, 0] + n[k, 1]), .35f, .65f); }
    }

    /// <summary>A player's own rule can tell a gun that rests from one that is awake: these rifles only ever shoot at the first kind.</summary>
    [Fact] public void ARuleCanTellThatTheyRest()
    {
        static List<Rule> only() => [new(Act.AimNearest), new(Act.Shoot, new Condition(Cond.TargetWorn)), new(Act.HoldStill)]; var careful = new Package { Name = "Careful", Attack = only(), LeftAlone = only() };
        var steps = Solutions.For["habits"].ToArray(); steps[^1] = steps[^1] with { Package = careful }; int shots = 0; float woke = -1; bool slept = false;
        Solutions.Run(Fight, 1, 0, null, steps, null, w =>
        {
            var g = Guns(w); if (g.Count == 0) return; bool rest = g.Any(u => World.OffGuard(u) > 0); slept |= rest; if (slept && !rest && woke < 0) woke = w.Time; if (w.Time < 8.8f) return;
            int n = w.Events.Count(e => e.Kind == EvKind.Shot && w.Get(e.Unit) is { Team: 0 }); shots += n; if (woke > 0 && w.Time > woke + .5f) Assert.Equal(0, n);
        });
        Assert.True(shots > 20, $"only {shots} shots at resting guns"); Assert.True(woke > 0);
    }

    static readonly Vector2 There = new(36, 16), Back = new(12, 16);
    (Story, World) Lose(params (float At, Vector2 To, bool Attack)[] orders)
    {
        var t = new Tuning(); var rec = new Recording(); var w = Fight.Build(t); rec.Add(w); int at = 0; var p = Packages.Press();
        int[] us() => w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(); w.Issue(new(0, OrderKind.Idle, us(), SetsPackage: true, Package: p));
        while (w.Winner < 0) { while (at < orders.Length && orders[at].At <= w.Time) { var o = orders[at++]; w.Issue(new(0, o.Attack ? OrderKind.Attack : OrderKind.Move, us(), o.To)); } w.Step(); rec.Add(w); }
        var q = new Inquest(Fight, t, w.Log, rec, rec.Frames.Count - 1, Fight.Given); var story = q.Hold(); foreach (string l in story.Lines) log.WriteLine(l); log.WriteLine($"advice: {story.Advice}"); foreach (var x in q.Tried) log.WriteLine($"{x.Kind} {x.First:0.00} {x.Mean:0.00} {x.Passed} {x.Text}"); return (story, w);
    }
    [Fact] public void TheFirstLossOnlyNudges() { Assert.NotEqual("", Fight.Nudge); foreach (string word in new[] { "shut", "rest", "asleep", "go in" }) Assert.DoesNotContain(word, Fight.Nudge + Fight.Hint + Fight.Brief, StringComparison.OrdinalIgnoreCase); }
    /// <summary>Whoever just walks in is told that they were awake, and gets a word of advice.</summary>
    [Fact] public void TheLossStoryTellsThatTheirEyesWereOpen()
    {
        var (story, w) = Lose((0, There, true)); Assert.Equal(1, w.Winner); Assert.Equal(Fault.Awake, story.Cause?.Kind); Assert.StartsWith("Their eyes were open when you went in.", story.Cause!.Text); Assert.Equal(Fight.Lesson, story.Advice); Assert.False(story.Fooled);
    }
    /// <summary>Whoever puts them to rest and then waits too long is told that they woke up. He knows the trick, so his card doesn't push him towards it, not even after a first loss.</summary>
    [Fact] public void TheLossStoryTellsThatTheyWokeUp()
    {
        var (story, w) = Lose((0, There, false), (2.2f, Back, false), (3.5f, There, false), (4.9f, Back, false), (6.2f, There, false), (7.5f, Back, false), (11, There, true)); Assert.Equal(1, w.Winner); Assert.Equal(Fault.Awake, story.Cause?.Kind); Assert.Contains("guns were still standing when they opened", story.Cause!.Text); Assert.True(story.Fooled); Assert.Equal(Fight.Lesson, story.Advice);
    }
}
