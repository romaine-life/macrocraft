using System.Numerics; using Macrocraft.Sim; using Xunit;
/// <summary>"What if" and "Why?" in the lab have to start from exactly what happened, or whatever they show is about another fight.</summary>
public class WhatIfTests
{
    static readonly Tuning T = new();
    static object See(Frame f) => string.Join(";", f.Units.Select(u => $"{u.Id} {u.Pos.X:R},{u.Pos.Y:R} {u.Hp:R} {u.Package?.Name} {u.Part}{u.Rule}/{u.Aim} {u.Kept:R}"));
    /// <summary>What the lab does for a "What if": the same fight from the start, and at one moment the packages change hands.</summary>
    static Recording Play(LabFight f, ulong seed = 0, int at = -1, LabFight? now = null, Action<LabRun>? watch = null)
    {
        var r = new LabRun(f.Snapshot(), T, seed); var to = now?.Snapshot(); var rec = new Recording(); rec.Add(r.W); while (!r.Over) { if (r.W.Tick == at && to != null) r.Swap(to.Packages); r.Step(); rec.Add(r.W); watch?.Invoke(r); } return rec;
    }
    static void Same(Recording was, Recording now, string where)
    {
        for (int i = 0; i < Math.Min(was.Frames.Count, now.Frames.Count); i++) if (!Equals(See(was.Frames[i]), See(now.Frames[i]))) Assert.Fail($"{where}: not the same any more at {i / 30f:0.00} seconds.\nit was {See(was.Frames[i])}\nit is  {See(now.Frames[i])}");
        Assert.Equal(was.Frames.Count, now.Frames.Count);
    }

    /// <summary>A fight by hand: everybody walks out on one package, with another waiting behind that walk (Shift and a package key). It says when the first of them switched.</summary>
    static (LabFight F, Recording Rec, int Switched) Queued(Scenario s, OrderKind walk = OrderKind.Attack)
    {
        var first = s.Given[0].Clone(); var then = (s.Given.Count > 1 ? s.Given[1] : Packages.Press()).Clone(); then.Name = "Then"; var w = s.Build(T.Clone()); var ids = w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).Select(u => u.Id).ToArray(); var mid = ids.Aggregate(Vector2.Zero, (a, id) => a + w.Get(id)!.Pos) / ids.Length; var rec = new Recording(); rec.Add(w); int at = -1;
        w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: first)); w.Issue(new(0, walk, ids, mid + new Vector2(9, 0)));
        while (w.Winner < 0) { if (w.Tick == 30) { w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: then, Queue: true)); w.Issue(new(0, OrderKind.Attack, ids, mid + new Vector2(20, 0), Queue: true)); } w.Step(); rec.Add(w); if (at < 0 && w.Units.Any(u => u.Package == then)) at = w.Tick; }
        return (LabFight.AsPlayed(s, w.Log.ToArray(), w.Tick, T), rec, at);
    }
    /// <summary>Fights of their own, so that nothing here depends on how the real ones are balanced. There is time to walk before anybody meets.</summary>
    static IEnumerable<Scenario> Fights
    {
        get
        {
            Scenario Field(string id, params Squad[] who) { var s = new Scenario { Id = id, Title = id, Width = 64, Height = 32, TimeLimit = 90, Given = { Packages.Kite(), Packages.Press() } }; s.Squads.AddRange(who); return s; }
            yield return Field("rifles", new(0, UnitKind.Rifle, 8, 8, 16), new(1, UnitKind.Brawler, 7, 50, 16) { Package = Packages.Chaser(), Attack = new(8, 16) });
            yield return Field("two squads", new(0, UnitKind.Rifle, 6, 8, 12) { Group = 1 }, new(0, UnitKind.Lobber, 3, 8, 20) { Group = 2 }, new(1, UnitKind.Runner, 7, 50, 12) { Package = Packages.Usual(UnitKind.Runner, true), Attack = new(8, 12) }, new(1, UnitKind.Rifle, 4, 54, 20) { Package = Packages.Kite(), Attack = new(8, 20) });
            yield return Field("with medics", new(0, UnitKind.Brawler, 7, 8, 16), new(0, UnitKind.Medic, 2, 5, 16), new(1, UnitKind.Rifle, 6, 50, 16) { Package = Packages.Kite(), Attack = new(8, 16) });
        }
    }

    [Fact] public void WithNothingChangedItIsWhatReallyHappened()
    {
        foreach (var s in Fights)
        {
            var (f, _, at) = Queued(s); Assert.True(at > 32, $"{s.Id}: the switch did not wait"); var was = Play(f);
            foreach (int k in new[] { 1, 20, 40, at - 5, at + 2, at + 60 }) if (k > 0 && k < was.Frames.Count - 1) Same(was, Play(f, 0, k, f), $"{s.Id}, from {k / 30f:0.0} seconds, switched at {at / 30f:0.0}");
        }
    }

    /// <summary>Packages with a rule that is kept up for a while once it has been followed.</summary>
    static IEnumerable<(string, LabFight)> Keepers()
    {
        foreach (var p in new[] { Packages.CatchBreath(), Packages.NotFooled() }) { var m = Matchup.Default(); m.Ours[0].Package = p; yield return (p.Name, m.Build()); }
        var kept = Packages.Kite(); kept.Name = "Kept reflex"; kept.Reflexes.Add(new(Act.BackAway, new Condition(Cond.EnemyWithin, 1.5f), new Condition(Cond.HealthBelow, 60)) { Value = 5, For = 2 }); var n = Matchup.Default(); n.Ours[0].Package = kept; yield return (kept.Name, n.Build());
    }
    [Fact] public void ARuleThatIsBeingKeptUpGoesOn()
    {
        int busy = 0; foreach (var (name, f) in Keepers()) for (ulong seed = 0; seed < 12; seed++)
        {
            var was = Play(f, seed); foreach (int k in Enumerable.Range(1, 9).Select(i => was.Frames.Count * i / 10)) { if (was.Frames[k].Units.Any(u => u.Team == 0 && u.Kept > 0)) busy++; Same(was, Play(f, seed, k, f), $"{name}, start {seed}, from {k / 30f:0.0} seconds"); }
        }
        Assert.True(busy > 5, $"only {busy} moments had somebody keeping at something");
    }

    [Fact] public void AnEditedPackageStillWaitsItsTurn()
    {
        foreach (var s in Fights)
        {
            // One change in the editor reaches every squad that is to get the package.
            var (f, _, at) = Queued(s, OrderKind.Move); var now = f.Snapshot(); var then = now.Packages.Where(p => p?.Name == "Then").ToList(); Assert.NotEmpty(then); foreach (var p in then) { p!.Name = "Edited"; p.Attack.Insert(0, new(Act.HoldStill)); p.LeftAlone.Insert(0, new(Act.HoldStill)); }
            var was = Play(f); int from = at - 12; var rec = Play(f, 0, from, now); int count = Math.Min(was.Frames.Count, rec.Frames.Count);
            // Until its turn comes, nothing is different. From then on it is the edited one, for everybody and to the end.
            for (int i = 0; i < at; i++) Assert.Equal(See(was.Frames[i]), See(rec.Frames[i]));
            for (int i = 0; i < rec.Frames.Count; i++) foreach (var u in rec.Frames[i].Units) if (u.Team == 0) Assert.True(u.Package?.Name != "Then", $"{s.Id}: unit {u.Id} runs the package as it was before the edit, {i / 30f:0.0} seconds in");
            for (int i = 0; i < count && i <= at + 5; i++) Assert.Equal(was.Frames[i].Units.Count(u => u.Package?.Name == "Then"), rec.Frames[i].Units.Count(u => u.Package?.Name == "Edited"));
        }
    }

    [Fact] public void WhoeverIsTrainedLaterGetsTheEditedPackageToo()
    {
        var sc = Skirmish.Make(Level.Recruit, Opening.Steady); sc.StartMinerals = 900; var kite = Packages.Kite(); var f = new LabFight(sc, null, LabOrder.LeftAlone) { Plan = new() { Name = "Rifles", Lines = { new(PlanAct.Build) { Make = UnitKind.Barracks, UpTo = 1 }, new(PlanAct.Train) { Make = UnitKind.Rifle, UpTo = 6 }, new(PlanAct.SendNew) { Make = UnitKind.Rifle, Squad = 1, Package = kite.Name, Pack = kite } } } };
        var now = f.Snapshot(); now.Packages[Assert.Single(f.Trained).Place]!.Name = "Edited"; List<Unit> Rifles(LabRun r) => r.W.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Rifle).ToList();
        var r = new LabRun(f.Snapshot(), T, 0); while (Rifles(r).Count < 2 && r.W.Tick < 200 * 30) r.Step(); Assert.Equal(2, Rifles(r).Count); r.Swap(now.Packages); while (Rifles(r).Count < 5 && r.W.Tick < 300 * 30) r.Step(); Assert.True(Rifles(r).Count >= 5, "nobody new was trained"); Assert.All(Rifles(r), u => Assert.Equal("Edited", u.Package?.Name));
    }

    /// <summary>What the base does by itself can be changed as well, from that moment on. Going back to how it was played means what the player had told it by then.</summary>
    [Fact] public void OtherStandingOrdersCountFromThatMomentOn()
    {
        BuildPlan Only(UnitKind k) => new() { Name = k.ToString(), Lines = { new(PlanAct.Build) { Make = UnitKind.Barracks, UpTo = 1 }, new(PlanAct.Train) { Make = k, UpTo = 6 } } };
        var sc = Skirmish.Make(Level.Recruit, Opening.Steady); sc.StartMinerals = 900; var w = sc.Build(T.Clone()); w.Issue(new(0, OrderKind.Idle, [], Plan: Only(UnitKind.Rifle), StandingOn: true)); while (w.Tick < 900) w.Step(); var played = LabFight.AsPlayed(sc, w.Log.ToArray(), w.Tick, T);
        // Everybody who ever left the barracks counts. New units are sent forward one by one, and some of them have fallen before the next is ready.
        var seen = new HashSet<int>(); string Next(LabRun r, int n) { var made = new List<UnitKind>(); foreach (var u in r.W.Units) seen.Add(u.Id); while (made.Count < n && !r.Over && r.W.Tick < 400 * 30) { r.Step(); foreach (var u in r.W.Units) if (seen.Add(u.Id) && u.Team == 0 && u.Kind.IsSoldier()) made.Add(u.Kind); } return string.Join(" ", made); }
        var r = new LabRun(played.Snapshot(), T, 0); Assert.Equal("Rifle", Next(r, 1)); var same = new LabRun(played.Snapshot(), T, 0); while (same.W.Tick < r.W.Tick) same.Step();
        same.Swap(played.Snapshot()); for (int i = 0; i < 300; i++) { r.Step(); same.Step(); Assert.Equal(See(Frame.Of(r.W)), See(Frame.Of(same.W))); }
        // Two of the old kind may still be in the barracks when the orders change.
        var now = played.Snapshot(); now.Plan = Only(UnitKind.Brawler); r.Swap(now); Assert.EndsWith("Brawler Brawler", Next(r, 5)); r.Swap(played.Snapshot()); Assert.EndsWith("Rifle Rifle", Next(r, 5));
    }

    /// <summary>The lab asks with copies of the packages, as they are in the editor. Unchanged, they must give the reason for what the unit really did.</summary>
    [Fact] public void WhyIsAboutTheRulesAUnitIsRunning()
    {
        void Check(LabFight f, ulong seed, string where, int at = -9)
        {
            var rec = Play(f, seed); int every = Math.Max(7, rec.Frames.Count / 25); foreach (int i in Enumerable.Range(1, rec.Frames.Count - 1).Where(i => i % every == 1 || i > at - 2 && i < at + 3))
            {
                var think = Moment.Of(f, T, seed, i, f.Snapshot().Packages); foreach (var u in rec.Frames[i].Units)
                {
                    if (!think.TryGetValue(u.Id, out var th)) continue; string say = $"{where}, start {seed}, {i / 30f:0.0} seconds, {u.Kind} {u.Id}"; Assert.True(u.Package?.Name == th.Package?.Name, $"{say}: is on {u.Package?.Name}, explained with {th.Package?.Name}"); if (u.Package != null) Assert.True(u.Rule == th.Follow && (u.Rule < 0 || u.Part == th.FollowPart), $"{say}: did {u.Part} {u.Rule}, explained {th.FollowPart} {th.Follow}: {th.Doing}");
                }
            }
        }
        foreach (var s in Fights) { var (f, _, at) = Queued(s); Check(f, 0, s.Id, at); } foreach (var (name, f) in Keepers()) for (ulong seed = 0; seed < 6; seed++) Check(f, seed, name);
    }
}
