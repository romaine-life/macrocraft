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
        // Nowhere else, so scouting still matters.
        Assert.All(Campaign.All, s => Assert.Equal(s.Id is "habits" or "ring", s.ClearDay));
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

    /// <summary>
    /// What the fight is about: whoever has the right idea wins with slow hands too, as long as a package does the shooting. The same idea and good hands alone are too slow,
    /// because the guns don't rest long enough for them.
    /// </summary>
    [Fact] public void TheRightIdeaAndAPackageBeatGoodHands()
    {
        var slow = new BotSkill("slow", 55, .5f, .08f, .2f, .9f, 2, .3f, .9f); const int tries = 24;
        int Won(BotSkill hands, Package? p, float dare, StepWay step)
        {
            var s = FightMaker.Copy(Fight); s.Given = p == null ? [] : [p]; var plan = new BotPlan { Feints = 5, Dare = dare, Retreat = 2.5f, Step = step, Dodge = false, Linger = step == StepWay.None ? .15f : 0, Use = p == null ? new Dictionary<int, PackageUse>() : new Dictionary<int, PackageUse> { [HumanBot.KeyOf(1, UnitKind.Rifle, false)] = new(0) } };
            int won = 0; Parallel.For(1, tries + 1, i => { if (HumanBot.Play(s, new Tuning(), hands, plan, i).Winner == 0) Interlocked.Increment(ref won); }); log.WriteLine($"{hands.Name}, {p?.Name ?? "by hand"}, {dare} over the line, steps {step}: {won} of {tries}"); return won;
        }
        // Whether they turn back when the guns fire or already before the line.
        foreach (float dare in new[] { 2f, -1 })
        {
            Assert.True(Won(slow, Packages.Press(), dare, StepWay.None) >= tries / 2); Assert.True(Won(BotSkill.Good, Packages.Press(), dare, StepWay.None) > tries * .65f);
            foreach (var step in new[] { StepWay.None, StepWay.Forward }) Assert.True(Won(BotSkill.Good, null, dare, step) < tries * .35f);
        }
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
        var (story, w) = Lose((0, There, true)); Assert.Equal(1, w.Winner); Assert.Equal(Fault.Awake, story.Cause?.Kind); Assert.StartsWith("Their eyes were open when you went in.", story.Cause!.Text); Assert.Equal(Fight.Lesson, story.Advice);
    }
    /// <summary>Whoever puts them to rest and then waits too long is told that they woke up.</summary>
    [Fact] public void TheLossStoryTellsThatTheyWokeUp()
    {
        var (story, w) = Lose((0, There, false), (2.2f, Back, false), (3.5f, There, false), (4.9f, Back, false), (6.2f, There, false), (7.5f, Back, false), (11, There, true)); Assert.Equal(1, w.Winner); Assert.Equal(Fault.Awake, story.Cause?.Kind); Assert.Contains("guns were still standing when they opened", story.Cause!.Text);
    }
}
