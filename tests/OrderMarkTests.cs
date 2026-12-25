using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
/// <summary>The player's orders as marks in the lab: whatever is not moved has to stay exactly as it was, and whatever is moved has to mean the same at its new moment.</summary>
public class OrderMarkTests(ITestOutputHelper log)
{
    static readonly Tuning T = new();
    static readonly Package Kite = Packages.Kite(), Press = Packages.Press();
    static Scenario Field(params Squad[] who) { var s = new Scenario { Id = "field", Title = "field", Width = 64, Height = 32, TimeLimit = 90, Given = { Kite, Press } }; s.Squads.AddRange(who); return s; }
    static Scenario Two() => Field(new(0, UnitKind.Rifle, 6, 8, 10) { Group = 1 }, new(0, UnitKind.Runner, 5, 8, 22) { Group = 2 }, new(1, UnitKind.Brawler, 7, 52, 16) { Package = Packages.Chaser(), Attack = new(8, 16) }, new(1, UnitKind.Lobber, 1, 56, 16) { Package = Packages.Bombard() });
    static int[] Of(World w, int squad) => w.StartGroups[squad].ToArray();
    /// <summary>Plays a fight with these orders, each at its second.</summary>
    static (LabFight F, Recording Rec) Play(Scenario s, Func<World, (float At, Command Cmd)[]> orders)
    {
        var w = s.Build(T.Clone()); var todo = orders(w).OrderBy(x => x.At).ToList(); var rec = new Recording(); rec.Add(w);
        while (w.Winner < 0) { while (todo.Count > 0 && todo[0].At <= w.Time + .001f) { w.Issue(todo[0].Cmd); todo.RemoveAt(0); } w.Step(); rec.Add(w); } return (LabFight.AsPlayed(s, w.Log.ToArray(), w.Tick, T), rec);
    }
    static Command Key(int[] ids, Package? p, bool queue = false) => new(0, OrderKind.Idle, ids, SetsPackage: true, Package: p, Queue: queue); static Command Go(OrderKind k, int[] ids, float x, float y, int target = 0) => new(0, k, ids, new(x, y), target);
    static string See(Recording r) => string.Join("\n", r.Frames.Select(f => string.Join(";", f.Units.Select(u => $"{u.Id} {u.Pos.X:R},{u.Pos.Y:R} {u.Hp:R} {u.Package?.Name}"))));
    static Recording Watch(LabFight f, ulong seed = 0) { var rec = new Recording(); f.Snapshot().Run(T, seed, rec); return rec; }
    static Dictionary<int, int> To(params (int No, int Tick)[] m) => m.ToDictionary(x => x.No, x => x.Tick);

    [Fact] public void EveryOrderIsOneMarkInItsSquadsRow()
    {
        var s = Two(); int lobber = 0; var (f, _) = Play(s, w => { int[] a = Of(w, 1), b = Of(w, 2), all = [.. a, .. b]; lobber = w.Units.First(u => u.Kind == UnitKind.Lobber).Id; return
        [
            (0, Key(a, Kite)), (0, Key(b, null)), // How they start: no marks.
            (1, Go(OrderKind.Attack, all, 30, 16)), // Both squads.
            (3, Go(OrderKind.Move, a, 14, 10)), (3.2f, Go(OrderKind.Move, a, 14.5f, 10.4f)), (3.4f, Go(OrderKind.Move, a, 13.8f, 9.8f)), // Three quick clicks on one spot.
            (3.6f, Go(OrderKind.Move, a, 24, 10)), // Somewhere else.
            (5.5f, Go(OrderKind.Move, a, 24, 10)), // The same place, but much later.
            (6, Key(a, Press)), (6.2f, Go(OrderKind.AttackUnit, b, 50, 16, lobber)), (6.4f, Go(OrderKind.AttackUnit, b, 50, 16, lobber)), (7, Go(OrderKind.Hold, a, 0, 0)), (7.5f, new(0, OrderKind.Idle, b)),
        ]; });
        var m = OrderMarks.Of(f, T); string Row(int squad) => string.Join(", ", m.All.Where(x => x.Squad == squad).Select(x => $"{x.Given / 30f:0.#} {x.Words}{(x.Clicks > 1 ? " x" + x.Clicks : "")}"));
        Assert.Equal("1 attack, 3 move x3, 3.6 move, 5.5 move, 6 Press, 7 hold", Row(0)); Assert.Equal("1 attack, 6.2 click the lobber x2, 7.5 stop", Row(1));
    }

    [Fact] public void WithNothingMovedItIsTheFightThatWasPlayed()
    {
        var s = Two(); var (f, rec) = Play(s, w => [(0, Key(Of(w, 1), Kite)), (1, Go(OrderKind.Attack, [.. Of(w, 1), .. Of(w, 2)], 30, 16)), (4, Key(Of(w, 1), Press)), (5, Go(OrderKind.Move, Of(w, 2), 12, 20))]);
        var m = OrderMarks.Of(f, T); string print = f.Fingerprint(); Assert.Equal(See(rec), See(Watch(f))); f.Give(m, To((0, m.All[0].Given))); Assert.Equal(print, f.Fingerprint()); Assert.Equal(See(rec), See(Watch(f)));
        // Moved away and back again it is the old fight once more, varied starts included.
        var was = f.Run(T, 7); f.Give(m, To((2, 20))); Assert.NotEqual(print, f.Fingerprint()); Assert.NotEqual(See(rec), See(Watch(f))); f.Give(m, null); Assert.Equal(print, f.Fingerprint()); Assert.Equal(See(rec), See(Watch(f))); Assert.Equal(was, f.Run(T, 7));
        // The marks are read from the orders as they were given, whatever has been moved since.
        f.Give(m, To((0, 90), (1, -1))); Assert.Equal(m.All.Select(x => (x.Squad, x.Given, x.Words)), OrderMarks.Of(f, T).All.Select(x => (x.Squad, x.Given, x.Words)));
    }

    [Fact] public void MovingOneSquadsOrderLeavesTheOtherSquadAlone()
    {
        var (f, _) = Play(Two(), w => [(1, Go(OrderKind.Attack, [.. Of(w, 1), .. Of(w, 2)], 30, 16)), (4, Go(OrderKind.Attack, Of(w, 1), 40, 16))]);
        var m = OrderMarks.Of(f, T); var first = m.All.Where(x => x.Given == 30).ToList(); Assert.Equal([0, 1], first.Select(x => x.Squad)); f.Give(m, To((first[1].No, 150)));
        var rec = Watch(f); Vector2 Mid(int at, UnitKind k) { var us = rec.Frames[at].Units.Where(u => u.Team == 0 && u.Kind == k).ToList(); return us.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / us.Count; }
        Assert.True(Mid(120, UnitKind.Rifle).X - Mid(0, UnitKind.Rifle).X > 3); Assert.True(MathF.Abs(Mid(140, UnitKind.Runner).X - Mid(0, UnitKind.Runner).X) < 1); Assert.True(Mid(200, UnitKind.Runner).X - Mid(0, UnitKind.Runner).X > 2);
    }

    [Fact] public void LeavingAnOrderOutTakesItAway()
    {
        var (f, _) = Play(Two(), w => [(0, Key(Of(w, 1), Kite)), (1, Go(OrderKind.Attack, Of(w, 1), 30, 10)), (3, Key(Of(w, 1), Press)), (5, Key(Of(w, 1), Kite))]); var m = OrderMarks.Of(f, T);
        Assert.Equal(["attack", "Press", "Kite"], m.All.Select(x => x.Words)); int press = Enumerable.Range(0, f.Packages.Length).First(i => f.Packages[i]?.Name == "Press"); Assert.Equal(3, f.Seats[press].From, .05f); Assert.False(f.Never(press));
        f.Give(m, To((1, 60))); Assert.Equal(2, f.Seats[press].From, .05f); Assert.Contains(Watch(f).Frames[62].Units, u => u.Package?.Name == "Press");
        f.Give(m, To((1, -1))); Assert.True(f.Never(press)); Assert.All(Watch(f).Frames, x => Assert.DoesNotContain(x.Units, u => u.Package?.Name == "Press")); Assert.True(f.Snapshot().Never(press));
        // Kite was also what they began with, so leaving out the later key does not take that away.
        f.Give(m, To((2, -1))); Assert.False(f.Never(0)); Assert.Contains(Watch(f).Frames[30].Units, u => u.Package?.Name == "Kite");
    }

    [Fact] public void NobodyClicksOnAnEnemyTheyCannotSee()
    {
        // The lobber comes into sight late. A click on it that is moved to the start becomes an attack on the place where it stood.
        int lobber = 0; Vector2 stood = default; var s = Two(); var (f, _) = Play(s, w => { lobber = w.Units.First(u => u.Kind == UnitKind.Lobber).Id; return [(14, Go(OrderKind.AttackUnit, Of(w, 2), 0, 0, lobber))]; });
        var w = s.Build(T); while (w.Tick < 14 * 30) w.Step(); stood = w.GetAny(lobber)!.Pos; var m = OrderMarks.Of(f, T); Assert.Equal("click the lobber", Assert.Single(m.All).Words); Assert.Equal(2, m.All[0].Given / 30f - 12, .01f);
        f.Give(m, To((0, 15))); var at = Watch(f).Frames[20].Units.First(u => u.Team == 0 && u.Kind == UnitKind.Runner); Assert.Equal(OrderKind.Attack, at.Order); Assert.InRange(Vector2.Distance(at.Spot, stood), 0, 1.5f);
    }

    [Fact] public void AnOrderToTheWholeSquadIsForEveryoneItHasByThen()
    {
        // Late in the fight only a few are left to be told. Told at the start, it goes to all of them.
        var s = Two(); int[] left = []; var w = s.Build(T.Clone()); w.Issue(Go(OrderKind.Attack, Of(w, 1), 40, 16)); while (w.Winner < 0) { left = Of(w, 1).Where(id => w.Get(id) != null).ToArray(); if (left.Length <= 3 && w.Log.Count < 2) w.Issue(Go(OrderKind.Move, left, 8, 28)); w.Step(); }
        var f = LabFight.AsPlayed(s, w.Log.ToArray(), w.Tick, T); var m = OrderMarks.Of(f, T); Assert.Equal(["attack", "move"], m.All.Select(x => x.Words)); f.Give(m, To((1, 30)));
        Assert.Equal(6, Watch(f).Frames[33].Units.Count(u => u.Team == 0 && u.Kind == UnitKind.Rifle && u.Order == OrderKind.Move));
    }

    /// <summary>The critic's own case: "Dead air" with the packages of the worked answer and the click on the jammer six seconds late.</summary>
    [Fact] public async Task TheRightMomentWinsAFightThatTheWrongOneLost()
    {
        var s = Challenges.All.First(x => x.Id == "dead-air"); var plan = ChallengeSolutions.For["dead-air"].ToArray(); int step = Array.FindIndex(plan, x => x.Kill != null); float on = plan[step].At; plan[step] = plan[step] with { At = on + 6 };
        var w = ChallengeSolutions.Run(s, plan, 1, 0, T); var f = LabFight.AsPlayed(s, w.Log.ToArray(), w.Tick, T); var m = OrderMarks.Of(f, T); foreach (var x in m.All) log.WriteLine($"{x.No}: squad {x.Squad}, {x.Given / 30f:0.0} s, {x.Words}"); var click = Assert.Single(m.All, x => x.Words == "click the jammer");
        int Won(LabFight x) { var b = new Batch(x, T, 25); b.Work.Wait(); return b.Results.Count(r => r.Won); } int late = Won(f), alone = Won(f.WithoutOrders()); f.Give(m, To((click.No, click.Given - 180))); int good = Won(f); log.WriteLine($"late {late}, on time {good}, without orders {alone}");
        Assert.True(good >= late + 10, $"{good} of 25 on time, {late} six seconds late"); Assert.True(good >= alone + 10, $"{good} of 25 with the orders, {alone} without");
        // Every moment, from the fight as it was lost: the chart finds the right one, and says so.
        f.Give(m, null); var at = OrderMarks.Moments(click.Given, w.Tick).Where(x => MathF.Abs(x - on - 3) < 5.6f).ToArray(); Assert.Contains(at, x => OrderMarks.Tick(x) == click.Given); at = [-1, .. at]; var c = System.Diagnostics.Stopwatch.StartNew(); var all = m.Try(f, T, click.No, at, 40); await all.Work; string says = m.Verdict(all, click.No, click.Given * World.Dt);
        log.WriteLine($"{all.Total} fights in {c.ElapsedMilliseconds} ms: " + string.Join(" ", at.Select((x, i) => $"{OrderMarks.Clock(x)}={all.Pass(i).Rate * 100:0}"))); log.WriteLine(says);
        Assert.InRange(all.Values[all.Best], on - 2, on + 2); Assert.StartsWith("This click ", says); Assert.Contains($"You gave it at {OrderMarks.Clock(click.Given * World.Dt)}, which wins ", says); Assert.EndsWith("Without it: 0%.", says);
        // A moment that is clearly no good stops early. The best one and the player's own always play every start.
        Assert.Equal(all.Total, all.Done); Assert.Equal(40, all.Pass(all.Best).N); Assert.Equal(40, all.Pass(Array.FindIndex(at, x => OrderMarks.Tick(x) == click.Given)).N); Assert.Contains(Enumerable.Range(0, at.Length), v => all.Pass(v).N < 40);
    }

    [Fact] public void TheChartKnowsWhenAnOrderIsLeftOutNow()
    {
        var (f, _) = Play(Two(), w => [(1, Go(OrderKind.Attack, Of(w, 1), 30, 10)), (3, Go(OrderKind.Move, Of(w, 1), 8, 28))]); var m = OrderMarks.Of(f, T); Assert.Equal(90, m.All[1].Given); float[] at = [-1, 2, 3, 4];
        string Says(float now, params int[] wins) { var s = new Sweep(at, Array.IndexOf(at, now), (v, seed, _) => { bool won = ((int)seed - 1) % 100 < wins[v]; return new(seed, won, won, 1, 1, 0, 1, 1, 10); }); s.Work.Wait(); return m.Verdict(s, 1, now); }
        Assert.Equal("This click at 0:02 wins 90 of 100. You gave it at 0:03, which wins 20. Without it: 10%.", Says(3, 10, 90, 20, 30)); Assert.Equal("This click at 0:02 wins 90 of 100. It is left out now, which wins 10.", Says(-1, 10, 90, 20, 30));
        Assert.Equal("Leaving this click out wins 90 of 100, more than giving it at any moment. You have it at 0:04, which wins 30.", Says(4, 90, 10, 20, 30)); Assert.Equal("Leaving this click out wins 90 of 100, more than giving it at any moment. It is left out now.", Says(-1, 90, 10, 20, 30));
        // The fight may have been won, so this must not talk of losing it.
        Assert.Equal("Hardly any run goes well at any moment, so the moment of this click isn't what decides the fight.", Says(3, 0, 1, 2, 0));
    }

    [Fact] public void TheMomentsToTryAreWholeSecondsRoundItsOwn()
    {
        Assert.Equal([15, 45, 75, 105], OrderMarks.Moments(45, 110).Select(OrderMarks.Tick)); Assert.Equal([0, 30, 60], OrderMarks.Moments(0, 60).Select(OrderMarks.Tick)); var far = OrderMarks.Moments(60 * 30, 200 * 30); Assert.Equal(30, far.Length); Assert.Contains(60f, far); Assert.Equal(70, far[^1]); Assert.Equal("1:05", OrderMarks.Clock(65.9f));
    }
}
