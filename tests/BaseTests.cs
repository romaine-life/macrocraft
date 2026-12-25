using System.Numerics; using Macrocraft.Sim; using Xunit;
/// <summary>The base in a whole game: placing, paying, plans, and the enemy playing by the same rules.</summary>
public class BaseTests
{
    static World Empty(float money = 100, Action<Scenario>? change = null) { var s = Skirmish.Make(new BuildPlan(), "test"); change?.Invoke(s); var w = s.Build(new Tuning(), 1); w.Minerals[0] = money; return w; }
    static World Run(World w, float secs) { for (int i = 0; i < secs * 30 && w.Winner < 0; i++) w.Step(); return w; }
    static World Planned(float money, params PlanLine[] lines) { var w = Empty(money); w.SetPlan(0, new() { Lines = lines.ToList() }); return w; }
    static PlanLine Train(UnitKind k, int upTo, params PlanWhen[] w) => new(PlanAct.Train, w) { Make = k, UpTo = upTo };
    static PlanLine Build(UnitKind k, int upTo, params PlanWhen[] w) => new(PlanAct.Build, w) { Make = k, UpTo = upTo };
    static int Count(World w, UnitKind k, int team = 0) => w.Units.Count(u => u.Team == team && u.Kind == k);
    static void Place(World w, UnitKind k) => w.Issue(new(0, OrderKind.Idle, [], w.FindSpot(k, 0, Macrocraft.Sim.Place.NearHome)!.Value, Build: k));

    [Fact] public void ASideThatCanDoNothingAnyMoreHasLost()
    {
        World Alone(float money) { var w = Empty(money); foreach (var u in w.Units) if (u.Team == 0 && u.Kind == UnitKind.Worker) u.Hp = 0; return Run(w, 3); }
        var gone = Alone(49); Assert.Equal(1, gone.Winner); Assert.True(gone.Has(UnitKind.Depot, 0)); Assert.Equal(-1, Alone(50).Winner); // enough for one more worker
    }

    // ---- placing

    [Fact] public void ABuildingIsPaidForAtOnceAndPutUpByAWorker()
    {
        var w = Empty(500); Place(w, UnitKind.Barracks); w.Step(); Assert.Equal(350, w.Minerals[0]); Assert.False(w.Has(UnitKind.Barracks, 0));
        Run(w, w.T[UnitKind.Barracks].BuildTime + 12); Assert.True(w.Has(UnitKind.Barracks, 0)); Assert.Equal(6, w.Units.Count(u => u.Team == 0 && u.Kind == UnitKind.Worker && u.Job is 1 or 2 or 3));
    }
    [Fact] public void ABuildingThatWasNeverStartedIsRefundedInFull()
    {
        var w = Empty(500); Place(w, UnitKind.Barracks); w.Step(); w.Units.First(u => u.Plot != null).Hp = 0; float before = w.Minerals[0]; w.Step(); w.Step(); Assert.InRange(w.Minerals[0] - before, 150, 156); Assert.Empty(w.Bases[0].Plots);
    }
    static Unit Worker(World w) => w.Units.First(u => u.Team == 0 && u.Kind == UnitKind.Worker);
    static readonly Vector2[] Spots = [Skirmish.Home + new Vector2(5, 2), Skirmish.Home + new Vector2(9, 0), Skirmish.Home + new Vector2(7, -5)];
    [Theory, InlineData(true), InlineData(false)] public void OneWorkerPutsUpSeveralBuildingsOneAfterAnother(bool shift)
    {
        var w = Empty(400); var u = Worker(w); foreach (var at in Spots) { Assert.True(w.CanPlace(UnitKind.Tower, 0, at)); w.Issue(new(0, OrderKind.Idle, [u.Id], at, Queue: shift, Build: UnitKind.Tower)); w.Step(); }
        Assert.InRange(w.Minerals[0], 100, 101); Assert.Equal(3, w.CountOf(UnitKind.Tower, 0)); for (int i = 0; i < 70 * 30; i++) { w.Step(); Assert.All(w.Units.Where(x => x.Kind == UnitKind.Worker && x.Team == 0 && x != u), x => Assert.True(x.Job < 4)); }
        Assert.Equal(Spots, w.Units.Where(x => x.Kind == UnitKind.Tower && x.Ready).Select(x => x.Pos)); Assert.InRange(u.Job, 1, 3);
    }
    [Theory, InlineData(0), InlineData(8)] public void ABuilderSentToTheMineralsAfterwardsFinishesFirst(float wait)
    {
        // Eight seconds in it is at work on the building, before that it is on the way there.
        var w = Empty(400); var u = Worker(w); w.Issue(new(0, OrderKind.Idle, [u.Id], Spots[1], Build: UnitKind.Tower)); Run(w, .1f + wait); Assert.Equal(wait > 0 ? 5 : 4, u.Job);
        w.Issue(new(0, OrderKind.Move, [u.Id], w.MineralNodes[0], Queue: true)); for (int i = 0; i < 40 * 30; i++) { w.Step(); Assert.False(u.IsIdleWorker); } Assert.True(w.Has(UnitKind.Tower, 0)); Assert.InRange(u.Job, 1, 3);
    }
    [Fact] public void OrdersWaitTheirTurnBehindABuilding()
    {
        var w = Empty(400); var u = Worker(w); var far = Skirmish.Home + new Vector2(14, 6); w.Issue(new(0, OrderKind.Move, [u.Id], far)); w.Issue(new(0, OrderKind.Idle, [u.Id], Spots[0], Queue: true, Build: UnitKind.Tower)); w.Issue(new(0, OrderKind.Move, [u.Id], far, Queue: true));
        Run(w, 1); Assert.Equal(OrderKind.Move, u.Order.Kind); Assert.Equal(1, w.CountOf(UnitKind.Tower, 0)); float near = 99; for (int i = 0; i < 60 * 30 && !w.Has(UnitKind.Tower, 0); i++) { w.Step(); near = MathF.Min(near, Vector2.Distance(u.Pos, far)); } Assert.True(near < 1); Run(w, 15); Assert.True(Vector2.Distance(u.Pos, far) < 1); Assert.True(u.IsIdleWorker);
    }
    [Fact] public void AWorkerThatWalksSomewhereFirstStillMinesAfterwards()
    {
        var w = Empty(); var u = Worker(w); w.Issue(new(0, OrderKind.Move, [u.Id], Skirmish.Home + new Vector2(8, 4))); w.Issue(new(0, OrderKind.Move, [u.Id], w.MineralNodes[0], Queue: true)); Run(w, 12); Assert.InRange(u.Job, 1, 3); Assert.False(u.IsIdleWorker);
    }
    [Theory, MemberData(nameof(Enemies))] public void ASavedPlanStillHasThePackagesItNames(Level l, Opening o)
    {
        var plan = Skirmish.Enemy(l, o); var back = BuildPlan.FromJson(plan.ToJson()).With(Shelf.Shipped()); Assert.Equal(plan.Lines.Count, back.Lines.Count);
        for (int i = 0; i < plan.Lines.Count; i++) if (plan.Lines[i].Package != "") { Assert.Equal(plan.Lines[i].Package, back.Lines[i].Package); Assert.NotNull(back.Lines[i].Pack); Assert.Equal(plan.Lines[i].Package, back.Lines[i].Pack!.Name); if (!Shelf.Shipped().Any(p => p.Name == plan.Lines[i].Package)) Assert.Equal(plan.Lines[i].Pack!.ToJson(), back.Lines[i].Pack!.ToJson()); }
        // The player's own package of that name still comes first.
        if (plan.Lines.Find(x => x.Package != "") is { } named) { var mine = new Package { Name = named.Package }; Assert.Empty(back.With([mine]).Lines.First(x => x.Package == mine.Name).Pack!.Attack); }
    }
    public static IEnumerable<object[]> Enemies() => Enum.GetValues<Level>().SelectMany(l => Enum.GetValues<Opening>().Select(o => new object[] { l, o }));
    [Theory, InlineData(Level.Recruit, 210, 290), InlineData(Level.Sergeant, 100, 180), InlineData(Level.General, 100, 180)] public void ARushIsAtTheDoorWhenTheMenuSaysSo(Level l, float from, float to)
    {
        Assert.Contains(l == Level.Recruit ? "about four minutes" : "under three minutes", Skirmish.Describe(Opening.Rush, l));
        var w = Skirmish.Make(l, Opening.Rush).Build(new Tuning(), 1); w.SetPlan(0, Skirmish.ForPlayer()[0]); w.Bases[0].PlanOn = true; while (!w.UnderAttack(0) && w.Time < 400) w.Step(); Assert.InRange(w.Time, from, to);
    }
    [Fact] public void ADeletedPlanLeavesItsKeyToAnotherOne()
    {
        var all = Skirmish.ForPlayer(); string[] usual = ["Steady", "Greedy", "Rush"], small = ["Barracks only", "", ""]; string Keys(string[] names, string[] from) => string.Join(",", PlanKeys.Filled(names, from, all).Select(p => p?.Name ?? "-"));
        Assert.Equal("Steady,Greedy,Rush", Keys(usual, usual)); Assert.Equal("Steady,Greedy,Rush", Keys(["My steady", "Greedy", "Rush"], usual)); Assert.Equal("Rush,Greedy,Steady", Keys(["Rush", "Greedy", "Gone"], usual)); Assert.Equal("Steady,Greedy,Rush", Keys(["Gone", "Gone", "Gone too"], usual));
        // A key nobody ever put a plan on stays empty, also in a save with a list that is too short.
        Assert.Equal("Steady,-,Rush", Keys(["Steady", "", "Rush"], usual)); Assert.Equal("Steady,-,-", Keys(["Steady"], usual)); Assert.Equal("Barracks only,-,-", Keys(["Gone", "", ""], small)); Assert.Equal("Barracks only,-,-", Keys(["Barracks only", "Gone", ""], small));
    }
    [Fact] public void ChangingAPlanDoesNotSendItsScoutAgain()
    {
        BuildPlan Plan(params PlanLine[] more) => new() { Name = "Mine", Lines = [.. more, new(PlanAct.Scout)] }; var w = Empty(); w.Issue(new(0, OrderKind.Idle, [], Plan: Plan(), StandingOn: true)); Run(w, 2); Assert.Equal(1, w.Units.Count(u => u.Scouting)); Run(w, 100);
        w.Issue(new(0, OrderKind.Idle, [], Plan: Plan(new PlanLine(PlanAct.HideWorkers)), StandingOn: true)); for (int i = 0; i < 150; i++) { w.Step(); Assert.DoesNotContain(w.Units, u => u.Scouting); }
        // Another plan is another matter.
        var other = Plan(); other.Name = "Another"; w.Issue(new(0, OrderKind.Idle, [], Plan: other, StandingOn: true)); Run(w, 2); Assert.Equal(1, w.Units.Count(u => u.Scouting));
    }

    [Fact] public void WorkersRunFromSoldiersWhoeverStandsInFrontOfThem()
    {
        var w = Planned(0, new PlanLine(PlanAct.HideWorkers)); Run(w, 5); var at = Worker(w).Pos; var scout = w.Spawn(UnitKind.Worker, 1, at + new Vector2(1, 1)); var rifle = w.Spawn(UnitKind.Rifle, 1, at + new Vector2(4, 4)); rifle.Package = new() { Name = "Only stands" }; Run(w, 1.5f); Assert.Contains(w.Units, u => u.Hiding);
        // The soldier has gone. That a worker of theirs still hangs around is no reason to stay away.
        rifle.Hp = 0; for (int i = 0; i < 240; i++) { if (w.Get(scout.Id) != null && w.Units.FirstOrDefault(u => u.Hiding) is { } h) scout.Pos = scout.Prev = h.Pos + new Vector2(4, 0); w.Step(); } Assert.DoesNotContain(w.Units, u => u.Hiding);
    }

    [Fact] public void AnArmyAtTheirDepotDoesNotTurnRoundForSomebodyFarAway()
    {
        // Both of these see a rifle by their own depot, at the other end of the map. The packages used to send the whole squad after it, and once the depot in front of them was out of sight they came back, over and over.
        foreach (var pack in new[] { Packages.Kite(), Packages.Press() })
        {
            var w = Skirmish.Make(new BuildPlan()).Build(new Tuning(), 1); var depot = w.Units.First(u => u.Team == 1 && u.Kind == UnitKind.Depot); foreach (var u in w.Units) if (u.Kind == UnitKind.Worker) u.Hp = 0; w.Minerals[1] = 500;
            var men = Enumerable.Range(0, 6).Select(i => { var u = w.Spawn(UnitKind.Rifle, 0, depot.Pos + new Vector2(-12, i - 3)); u.Package = pack; return u; }).ToList(); var spy = w.Spawn(UnitKind.Rifle, 1, w.Bases[0].Home + new Vector2(10, 0)); spy.Package = new() { Name = "Only stands" }; w.Issue(new(1, OrderKind.Hold, [spy.Id]));
            w.Issue(new(0, OrderKind.Attack, men.Select(u => u.Id).ToArray(), depot.Pos)); float full = depot.Hp; for (int i = 0; i < 12 * 30; i++) w.Step(); Assert.True(w.Sees(0, spy)); Assert.True(depot.Hp < full * .9f, $"{pack.Name}: {depot.Hp:0} of {full:0} left"); Assert.All(men, u => Assert.True(Vector2.Distance(u.Pos, depot.Pos) < 14));
        }
    }

    [Fact] public void OneBrawlerDoesNotStopAWholeMineralLine()
    {
        // Seven workers fought him, the other four ran, and the next one found a base without a mineral. So a barracks near their base beat a General who grew first, every time.
        for (ulong seed = 1; seed < 4; seed++)
        {
            var w = Skirmish.Versus(new BuildPlan(), Skirmish.Enemy(Level.General, Opening.Greedy), seed, .6f); while (w.Time < 50) w.Step(); float before = w.Bases[1].Mined; while (w.Time < 75) w.Step(); before = w.Bases[1].Mined - before; int had = Count(w, UnitKind.Worker, 1);
            var foe = w.Spawn(UnitKind.Brawler, 0, w.Bases[1].Home + new Vector2(-13, 6)); w.Issue(new(0, OrderKind.Attack, [foe.Id], w.Bases[1].Home)); float from = w.Bases[1].Mined; int fought = 0, hid = 0;
            for (int i = 0; i < 20 * 30; i++) { w.Step(); int now = w.Units.Count(u => u.Fending); fought = Math.Max(fought, now); if (now > 0) hid = Math.Max(hid, w.Units.Count(u => u.Hiding)); }
            string how = $"seed {seed}: {fought} fought, {hid} hid meanwhile, {had - Count(w, UnitKind.Worker, 1)} fell, {w.Bases[1].Mined - from:0} brought in instead of {before * .8f:0}"; Assert.True(fought > 3 && !foe.Alive, how); Assert.True(hid == 0, how); Assert.True(had - Count(w, UnitKind.Worker, 1) <= 2, how); Assert.True(w.Bases[1].Mined - from > before * .2f, how);
        }
    }

    // ---- the first rifles

    static List<Unit> EarlyRifles(World w, int many)
    {
        var us = Enumerable.Range(0, many).Select(i => w.Spawn(UnitKind.Rifle, 0, w.Bases[1].Front + Vector2.Normalize(w.Bases[1].Front - w.Bases[1].Home) * 16 + new Vector2(i, 0))).ToList(); foreach (var u in us) u.Package = Packages.Usual(UnitKind.Rifle, false);
        w.Issue(new(0, OrderKind.Attack, us.Select(u => u.Id).ToArray(), w.Bases[1].Home)); return us;
    }
    [Fact] public void WorkersNeverRunAfterSomebodyWhoShootsAndStepsBack()
    {
        // One such rifle shot twenty-three of them, and none of them ever reached him. So they get out of his way, and a tower goes up. Only against a brawler do they fight.
        var w = Skirmish.Versus(new BuildPlan(), Skirmish.Enemy(Level.Sergeant, Opening.Greedy), 1, .6f); while (w.Time < 70) w.Step(); var us = EarlyRifles(w, 1); for (int i = 0; i < 40 * 30 && us[0].Alive; i++) { w.Step(); Assert.DoesNotContain(w.Units, u => u.Fending); } Assert.False(us[0].Alive); Assert.True(w.Has(UnitKind.Tower, 1));
        w = Skirmish.Versus(new BuildPlan(), Skirmish.Enemy(Level.Sergeant, Opening.Greedy), 1, .6f); while (w.Time < 70) w.Step(); var foe = w.Spawn(UnitKind.Brawler, 0, w.Bases[1].Home + new Vector2(-13, 6)); w.Issue(new(0, OrderKind.Attack, [foe.Id], w.Bases[1].Home)); bool met = false; for (int i = 0; i < 15 * 30; i++) { w.Step(); met |= w.Units.Exists(u => u.Fending); } Assert.True(met);
    }
    [Fact] public void TheSoldiersAtHomeGoForAnIntruderTogether()
    {
        // Each used to wait until somebody came close to him, and three rifles beat four, one after the other.
        var w = Planned(0, new PlanLine(PlanAct.March, new PlanWhen(PlanCond.Waiting, 50)), new PlanLine(PlanAct.BringHome, new PlanWhen(PlanCond.UnderAttack))); var post = w.Bases[0].Front; var mine = Enumerable.Range(0, 4).Select(i => w.Spawn(UnitKind.Rifle, 0, post + new Vector2(i * 3, 0))).ToList();
        foreach (var u in mine) { u.Squad = 1; u.Package = Packages.Behind(); } Run(w, 2); var at = post + new Vector2(-9, 0); var foe = w.Spawn(UnitKind.Rifle, 1, at); foe.Hp = 1e4f; foe.Order = new() { Kind = OrderKind.Hold }; Run(w, 1.2f); Assert.All(mine, u => Assert.Equal(OrderKind.Attack, u.Order.Kind));
        Run(w, 3); Assert.All(mine, u => Assert.True(Vector2.Distance(u.Pos, at) < 9, $"{Vector2.Distance(u.Pos, at):0.0} away"));
    }
    [Fact] public void WorkersRunOnWhenSomebodyComesAfterThem()
    {
        // They used to run nine steps and stand there until all of them were dead.
        var plan = new BuildPlan(); plan.Lines.Add(new(PlanAct.HideWorkers)); var w = Skirmish.Versus(new BuildPlan(), plan, 1, .6f); Run(w, 5); var us = Enumerable.Range(0, 2).Select(i => w.Spawn(UnitKind.Brawler, 0, w.Bases[1].Front + new Vector2(i, 0))).ToList();
        for (int i = 0; i < 60 * 30; i++) { if (i % 30 == 0 && w.Units.Where(u => u.Team == 1 && u.Kind == UnitKind.Worker).MinBy(u => Vector2.Distance(u.Pos, us[0].Pos)) is { } prey) w.Issue(new(0, OrderKind.Attack, us.Select(u => u.Id).ToArray(), prey.Pos)); w.Step(); } Assert.True(Count(w, UnitKind.Worker, 1) >= 5, $"{Count(w, UnitKind.Worker, 1)} of 6 left");
    }
    [Fact] public void WhoeverPutsUpWhatSavesTheBaseAgainstAFewStaysAtIt()
    {
        // With everybody running, the tower or the barracks that would have saved them was never finished. Against many it would not save anybody.
        foreach (var kind in new[] { UnitKind.Tower, UnitKind.Barracks }) foreach (int many in new[] { 1, 6 })
        {
            var plan = new BuildPlan(); plan.Lines.Add(new(PlanAct.HideWorkers)); plan.Lines.Add(new(PlanAct.Build, new PlanWhen(PlanCond.UnderAttack)) { Make = kind, Where = kind == UnitKind.Tower ? Macrocraft.Sim.Place.AtMinerals : Macrocraft.Sim.Place.NearHome });
            var w = Skirmish.Versus(new BuildPlan(), plan, 1, .6f); w.Minerals[1] = w.T[kind].Cost; for (int i = 0; i < 5; i++) w.Spawn(UnitKind.Worker, 1, w.Bases[1].Home + new Vector2(-3, i - 2)); Run(w, 5); var us = Enumerable.Range(0, many).Select(i => w.Spawn(UnitKind.Rifle, 0, w.Bases[1].Home + new Vector2(-9, i))).ToList(); foreach (var u in us) u.Package = Packages.Usual(u.Kind, false);
            for (int i = 0; i < 40 * 30 && w.Winner < 0; i++) { if (i % 30 == 0) w.Issue(new(0, OrderKind.Attack, us.Select(u => u.Id).ToArray(), w.Units.Where(u => u.Team == 1 && u.Kind == UnitKind.Worker).MinBy(u => Vector2.Distance(u.Pos, us[0].Pos))?.Pos ?? w.Bases[1].Home)); w.Step(); }
            Assert.True(many == 1 == w.Has(kind, 1), $"{kind} against {many}: {Count(w, UnitKind.Worker, 1)} of 11 workers left, {w.CountOf(kind, 1)} begun");
        }
    }
    public static IEnumerable<object[]> ReadyForRifles => new[] { (Level.Sergeant, Opening.Rush), (Level.Sergeant, Opening.Greedy), (Level.General, Opening.Rush), (Level.General, Opening.Greedy), (Level.General, Opening.Steady) }.Select(x => new object[] { x.Item1, x.Item2 });
    [Theory, MemberData(nameof(ReadyForRifles))] public void TheFirstThreeRiflesDoNotEmptyTheMineralLine(Level l, Opening o)
    {
        // Barracks first, and three rifles straight at the workers: that won nearly nine games in ten.
        int held = 0; string all = ""; for (ulong seed = 1; seed <= 3; seed++)
        {
            var plan = new BuildPlan(); plan.Lines.AddRange([new(PlanAct.Train) { Make = UnitKind.Worker, UpTo = 8 }, new(PlanAct.Build) { Make = UnitKind.Barracks }, new(PlanAct.Train) { Make = UnitKind.Rifle, UpTo = 3 }, new(PlanAct.Train) { Make = UnitKind.Worker, UpTo = 11 }]);
            var w = Skirmish.Versus(plan, Skirmish.Enemy(l, o), seed, .6f); w.Bases[0].Suits = true; int had = 0; while (w.Time < 200 && w.Winner < 0) { w.Step(); if (w.Tick % 30 != 0) continue; var us = w.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Rifle).ToList(); if (had == 0 && us.Count < 3) continue; had = Math.Max(had, Count(w, UnitKind.Worker, 1)); w.Issue(new(0, OrderKind.Attack, us.Select(u => u.Id).ToArray(), w.Bases[1].Home)); }
            int left = Count(w, UnitKind.Worker, 1); held += left >= had - 4 ? 1 : 0; all += $"seed {seed}: {left} of {had} workers left, and {Count(w, UnitKind.Rifle)} of three rifles. ";
        }
        Assert.True(held >= 2, all);
    }

    // ---- nothing but workers

    [Theory, MemberData(nameof(Enemies))] public void SixWorkersSentAcrossAtTheStartDoNotWin(Level l, Opening o)
    {
        // Everybody goes for their workers, then for whatever is left. New ones follow as soon as there is money.
        var w = Skirmish.Make(l, o).Build(new Tuning(), 1); var them = w.Bases[1].Home; while (w.Winner < 0 && w.Time < 180)
        {
            w.Step(); if (w.Tick % 10 != 0) continue; if (w.Units.FirstOrDefault(u => u.Team == 0 && u.Kind == UnitKind.Depot) is { Making.Count: 0 } home && w.Minerals[0] >= 50) w.Issue(new(0, OrderKind.Idle, [home.Id], Train: UnitKind.Worker));
            foreach (var u in w.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Worker).ToList())
                if (Vector2.Distance(u.Pos, them) > 14) { if (u.Order.Kind != OrderKind.Move) w.Issue(new(0, OrderKind.Move, [u.Id], them)); }
                else if (w.Units.Where(e => e.Team == 1).MinBy(e => Vector2.Distance(e.Pos, u.Pos) + (e.S.Building ? 99 : 0)) is { } prey && u.Order.Target != prey.Id) w.Issue(new(0, OrderKind.AttackUnit, [u.Id], prey.Pos, prey.Id));
        }
        if (w.Winner != 1) { Assert.NotEqual(0, w.Winner); Assert.True(w.CountOf(UnitKind.Worker, 1) >= 5, $"{w.CountOf(UnitKind.Worker, 1)} workers left"); } // Whoever has nobody left after this has lost already.
    }
    [Fact] public void WorkersWhoOnlyRunAboutInTheirBaseKeepNobodyBusy()
    {
        var w = Skirmish.Make(Level.Recruit, Opening.Greedy).Build(new Tuning(), 1); var at = w.Bases[1].Home; var us = Enumerable.Range(0, 2).Select(i => w.Spawn(UnitKind.Worker, 0, at + new Vector2(-6, i))).ToList();
        for (int i = 0; i < 600; i++) { if (i % 60 == 0) w.Issue(new(0, OrderKind.Move, us.Select(u => u.Id).ToArray(), at + new Vector2(i % 120 == 0 ? -6 : -3, 6))); w.Step(); Assert.DoesNotContain(w.Units, u => u.Fending); }
        // Three get chased, but only until it turns out that they do nothing.
        us.Add(w.Spawn(UnitKind.Worker, 0, at + new Vector2(-6, 6))); Run(w, 2); Assert.Contains(w.Units, u => u.Fending); for (int i = 0; i < 900; i++) { if (i % 60 == 0) w.Issue(new(0, OrderKind.Move, us.Select(u => u.Id).ToArray(), at + new Vector2(i % 120 == 0 ? -6 : -3, 6))); w.Step(); if (i > 300) Assert.DoesNotContain(w.Units, u => u.Fending); } w.Units.First(u => u.Id == us[2].Id).Hp = 0; us.RemoveAt(2);
        // One blow, and somebody comes. Once the two are gone, everybody goes back to work.
        w.Issue(new(0, OrderKind.AttackUnit, us.Select(u => u.Id).ToArray(), at, w.Units.First(u => u.Team == 1 && u.Kind == UnitKind.Worker).Id)); Run(w, 12); Assert.Contains(w.Units, u => u.Fending); Assert.True(w.UnderAttack(1)); Run(w, 40);
        Assert.DoesNotContain(w.Units, u => us.Contains(u)); Assert.DoesNotContain(w.Units, u => u.Fending); Assert.All(w.Units.Where(u => u.Team == 1 && u.Kind == UnitKind.Worker), u => Assert.True(u.Job > 0));
    }

    // ---- towers at the enemy's door

    static Vector2 Door(World w) => w.Bases[1].Home + new Vector2(-6, 5);
    [Fact] public void NoTowerGoesUpBesideAnEnemysDepot()
    {
        // Nobody has seen the depot yet, so the order is taken. The worker sees it, and the money comes back.
        var w = Skirmish.Make(new BuildPlan(), "test").Build(new Tuning(), 1); Assert.True(w.CanPlace(UnitKind.Tower, 0, Door(w))); w.Issue(new(0, OrderKind.Idle, [Worker(w).Id], Door(w), Build: UnitKind.Tower)); w.Step(); Assert.Single(w.Bases[0].Plots); Run(w, 45);
        Assert.DoesNotContain(w.Units, u => u.Kind == UnitKind.Tower); Assert.Equal(0, w.Bases[0].Spent); Assert.Equal(UnitKind.Tower, w.Bases[0].Refused.Kind); Assert.True(w.Bases[0].Refused.Tick > 0); Assert.False(w.CanPlace(UnitKind.Tower, 0, Door(w))); Assert.True(w.CanPlace(UnitKind.Barracks, 0, Door(w)));
        // From a little further off the depot is out of sight, but whoever has been turned away knows why, and is not sent again.
        var off = w.Bases[1].Home + Vector2.Normalize(new(-6, 5)) * 15; w = Skirmish.Make(new BuildPlan(), "test").Build(new Tuning(), 1); w.Issue(new(0, OrderKind.Idle, [Worker(w).Id], off, Build: UnitKind.Tower)); Run(w, 45); Assert.True(w.Bases[0].Refused.Tick > 0); Assert.False(w.CanPlace(UnitKind.Tower, 0, off)); Assert.Equal(0, w.Bases[0].Spent);
        // At every place where a base can stand there is room for towers of one's own.
        foreach (var s in w.BaseSites) Assert.All(w.BaseSites.Where(o => o != s), o => Assert.True(Vector2.Distance(s, o) > w.T.TowersKeepOff + 10));
    }
    [Fact] public void ATowerShootsWhoeverItCanHit()
    {
        // The nearest enemy is behind a wall, and a scout sees him. The tower goes for the other one, who stands in the open.
        var s = new Scenario { Width = 70, Height = 40, FullBase = true, Economy = true, Minerals = { new(5, 5) }, Walls = [new(22, 14, 1.2f, 12)], Squads = { new(0, UnitKind.Rifle, 1, 26, 26) } }; var w = s.Build(new Tuning()); w.Spawn(UnitKind.Depot, 0, new(8, 20)); w.Spawn(UnitKind.Depot, 1, new(62, 20));
        var tower = w.Spawn(UnitKind.Tower, 0, new(20, 20)); var open = w.Spawn(UnitKind.Decoy, 1, new(20, 26)); var hidden = w.Spawn(UnitKind.Decoy, 1, new(24.4f, 20)); foreach (var u in w.Units) { u.Hp = 1e6f; if (!u.S.Building) u.Order = new() { Kind = OrderKind.Hold }; }
        int shots = 0; bool seen = false; while (w.Time < 10) { w.Step(); seen |= w.SeenBy(0).Contains(hidden); shots += w.Events.Count(e => e.Kind == EvKind.Shot && e.Unit == tower.Id && e.Other == open.Id); } Assert.True(seen); Assert.True(World.Gap(tower, hidden) < World.Gap(tower, open)); Assert.InRange(shots, 5, 20);
    }
    [Fact] public void ATowerThatShootsAtABaseIsAnAttackOnIt()
    {
        var w = Skirmish.Make(new BuildPlan(), "test").Build(new Tuning(), 1); Run(w, 1); Assert.False(w.UnderAttack(1)); w.Spawn(UnitKind.Tower, 0, Door(w)); Run(w, 1); Assert.True(w.UnderAttack(1));
    }

    [Fact] public void APlaceThatIsTakenGivesAwayNothingUntilSomebodyIsThere()
    {
        var w = Empty(400); var at = w.BaseSites.MinBy(s => Vector2.Distance(s, w.Bases[1].Home) is var d && d > 5 ? d : 999); w.Spawn(UnitKind.Depot, 1, at); w.Step(); Assert.True(w.CanPlace(UnitKind.Depot, 0, at)); Assert.False(w.CanPlace(UnitKind.Depot, 1, at)); Assert.False(w.CanPlace(UnitKind.Depot, 0, at, true));
        var u = Worker(w); u.Pos = u.Prev = at + new Vector2(0, -13); w.Issue(new(0, OrderKind.Idle, [u.Id], at, Build: UnitKind.Depot)); w.Step(); Assert.Equal(0, w.Minerals[0]); Run(w, 12); Assert.Equal(400 + w.Bases[0].Mined, w.Minerals[0], 1); Assert.Equal(0, w.Bases[0].Spent);
        Assert.Equal(UnitKind.Depot, w.Bases[0].Refused.Kind); Assert.True(w.Bases[0].Refused.Tick > 0); Assert.Empty(w.Bases[0].Plots); Assert.False(w.CanPlace(UnitKind.Depot, 0, at));
    }
    [Fact] public void AWorkerCalledAwayWithItsHandsFullStillBringsThatIn()
    {
        var w = Empty(); var u = Worker(w); foreach (var x in w.Units) if (x.Kind == UnitKind.Worker && x != u) x.Hp = 0; while (u.Carry == 0) w.Step(); w.Issue(new(0, OrderKind.Move, [u.Id], u.Pos + new Vector2(3, 3))); Run(w, 2); float dug = w.NodeLeft.Sum(), had = w.Minerals[0], load = u.Carry; Assert.True(load > 0);
        w.Issue(new(0, OrderKind.Move, [u.Id], w.MineralNodes[0])); while (u.Carry > 0) { w.Step(); Assert.True(w.Time < 60); } Assert.Equal(had + load, w.Minerals[0]); Assert.Equal(dug, w.NodeLeft.Sum());
    }
    [Fact] public void ABuilderSentElsewhereGivesBackTheMoneyForEverythingItHadNotStarted()
    {
        var w = Empty(400); w.Minerals[1] = 0; var u = Worker(w); foreach (var at in Spots) w.Issue(new(0, OrderKind.Idle, [u.Id], at, Queue: true, Build: UnitKind.Tower)); w.Step(); Assert.Equal(300, w.Bases[0].Spent);
        w.Issue(new(0, OrderKind.Move, [u.Id], Skirmish.Home + new Vector2(8, 4))); w.Step(); Assert.Equal(0, w.Bases[0].Spent); Assert.Empty(w.Bases[0].Plots); foreach (var at in Spots) Assert.True(w.CanPlace(UnitKind.Tower, 0, at));
        foreach (var at in Spots) w.Issue(new(0, OrderKind.Idle, [u.Id], at, Queue: true, Build: UnitKind.Tower)); w.Step(); Assert.Equal(300, w.Bases[0].Spent); u.Hp = 0; w.Step(); w.Step(); Assert.Equal(0, w.Bases[0].Spent); Assert.Empty(w.Bases[0].Plots);
    }
    [Fact] public void WithEveryWorkerBusyABuildingWaitsForOneOfThem()
    {
        var w = Empty(2000); var far = Skirmish.Home + new Vector2(16, 6); w.Issue(new(0, OrderKind.Move, w.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Worker).Select(u => u.Id).ToArray(), far)); Run(w, 1); Assert.All(w.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Worker), u => Assert.Equal(OrderKind.Move, u.Order.Kind));
        w.Issue(new(0, OrderKind.Idle, [], Spots[0], Build: UnitKind.Tower)); w.Step(); Assert.Equal(1, w.CountOf(UnitKind.Tower, 0)); Run(w, 45); Assert.True(w.Has(UnitKind.Tower, 0));
    }
    [Fact] public void ABuildingTakenDownHalfwayGivesMostOfItBack()
    {
        var w = Empty(500); Place(w, UnitKind.Barracks); Run(w, 12); var b = w.Units.First(u => u.Kind == UnitKind.Barracks && u.Team == 0); Assert.False(b.Ready); float before = w.Minerals[0]; w.Issue(new(0, OrderKind.Idle, [b.Id], Cancel: true)); w.Step(); Assert.InRange(w.Minerals[0] - before, 112, 120); Assert.Null(w.Get(b.Id));
    }
    [Fact] public void NothingFitsOnTopOfSomethingElse()
    {
        var w = Empty(); Assert.False(w.CanPlace(UnitKind.Barracks, 0, Skirmish.Home)); Assert.False(w.CanPlace(UnitKind.Barracks, 0, w.MineralNodes[0])); Assert.False(w.CanPlace(UnitKind.Tower, 0, new(28, 55))); Assert.False(w.CanPlace(UnitKind.Barracks, 0, new(-5, 5)));
        Assert.True(w.CanPlace(UnitKind.Depot, 0, w.BaseSites[1]));
    }
    [Fact] public void EveryDepotSiteHasMineralsAndFits() { var w = Empty(); foreach (var p in w.BaseSites) { Assert.Equal(6, w.MineralNodes.Count(m => Vector2.Distance(m, p) < 10)); if (!w.Units.Any(u => u.Kind == UnitKind.Depot && u.Pos == p)) Assert.True(w.CanPlace(UnitKind.Depot, 0, p)); } }
    [Fact] public void AWorkshopNeedsABarracks() { var w = Empty(500); Place(w, UnitKind.Workshop); w.Step(); Assert.Equal(500, w.Minerals[0]); Assert.Empty(w.Bases[0].Plots); }

    [Fact] public void SoldiersStartWithAPackageThatSuitsThemUntilYouChooseOne()
    {
        var w = Empty(2000); Place(w, UnitKind.Barracks); Run(w, 40); var b = w.Units.First(u => u.Kind == UnitKind.Barracks && u.Team == 0); void Go(UnitKind k) { w.Issue(new(0, OrderKind.Idle, [b.Id], Train: k)); Run(w, 25); }
        Go(UnitKind.Brawler); Assert.Equal(Packages.Usual(UnitKind.Brawler, false).Name, w.Units.Single(u => u.Kind == UnitKind.Brawler).Package!.Name);
        w.Issue(new(0, OrderKind.Idle, [b.Id], SetsPackage: true)); Go(UnitKind.Rifle); Assert.Null(w.Units.Single(u => u.Kind == UnitKind.Rifle).Package);
        var kite = Packages.Kite(); w.Issue(new(0, OrderKind.Idle, [b.Id], SetsPackage: true, Package: kite)); Go(UnitKind.Runner); Assert.Same(kite, w.Units.Single(u => u.Kind == UnitKind.Runner).Package);
        // A second barracks does as the first one was told.
        Place(w, UnitKind.Barracks); Run(w, 40); Assert.All(w.Units.Where(u => u.Kind == UnitKind.Barracks && u.Team == 0), x => Assert.Same(kite, x.Package));
    }
    [Fact] public void TheEnemysPlansSayEverythingOnce() { foreach (var l in Enum.GetValues<Level>()) foreach (var o in Enum.GetValues<Opening>()) { var p = Skirmish.Enemy(l, o); var bought = p.Lines.Where(x => x.Do is PlanAct.Train or PlanAct.Build).Select(PlanText.Describe).ToList(); if (l == Level.Recruit) Assert.Equal(bought.Distinct().Count(), bought.Count); } }

    [Fact] public void NoPlanCountsHalfASoldier()
    {
        // "1.5 times as strong" is fine, "7.7 of the squad" is not.
        PlanCond[] shares = [PlanCond.Stronger, PlanCond.Outnumbered]; var all = Skirmish.ForPlayer().Concat(Enum.GetValues<Level>().SelectMany(l => Enum.GetValues<Opening>().Select(o => Skirmish.Enemy(l, o))));
        foreach (var p in all) foreach (var l in p.Lines) Assert.True(l.UpTo % 1 == 0 && l.When.All(w => shares.Contains(w.Kind) || w.Value % 1 == 0), $"{p.Name}: {PlanText.Describe(l)}");
    }

    // ---- limits and money

    [Fact] public void DepotsLimitHowManyPeopleThereCanBe() { var w = Planned(9999, Train(UnitKind.Worker, 60)); w.T.PeoplePerDepot = 10; Run(w, 60); Assert.Equal(10, w.People(0)); Assert.Equal(LineState.Full, w.Bases[0].States[0]); }
    [Fact] public void MineralsRunOutAndEveryOneIsAccountedFor()
    {
        var w = Empty(0, s => s.NodeSize = 9); Run(w, 60); Assert.All(Enumerable.Range(0, w.MineralNodes.Count).Where(i => Vector2.Distance(w.MineralNodes[i], Skirmish.Home) < 10), i => Assert.Equal(0, w.NodeLeft[i]));
        // What left the ground is in the bank or on somebody's back. With home empty, workers walk to the next patches by themselves.
        float gone = w.NodeLeft.Sum(n => 9 - n), carried = w.Units.Sum(u => u.Carry); Assert.Equal(gone, w.Bases[0].Mined + w.Bases[1].Mined + carried, .01f); Assert.True(w.Bases[0].Mined > 54);
    }
    [Fact] public void OvertimePaysMoreAndThenNeedsARest()
    {
        var a = Empty(); var b = Empty(); var depot = b.Units.First(u => u.Kind == UnitKind.Depot && u.Team == 0); void Go() => b.Issue(new(0, OrderKind.Idle, [depot.Id], Overtime: true)); Go(); Run(a, 9.5f); Run(b, 9.5f); Assert.Equal(a.Bases[0].Mined * b.T.OvertimePay, b.Bases[0].Mined, .01f);
        Run(b, 2); Assert.True(depot.OvertimeLeft <= 0); Go(); b.Step(); Assert.True(depot.OvertimeLeft <= 0); Run(b, 20); Go(); b.Step(); Assert.True(depot.OvertimeLeft > 0);
    }
    [Fact] public void OnlyOneDoctrineEver()
    {
        var w = Empty(2000); Place(w, UnitKind.Barracks); Run(w, 40); Place(w, UnitKind.Workshop); Run(w, 45); int shop = w.Units.First(u => u.Kind == UnitKind.Workshop && u.Team == 0).Id; float range = w.T[UnitKind.Rifle].Range;
        w.Issue(new(0, OrderKind.Idle, [shop], Learn: Doctrine.LongBarrels)); Run(w, w.T.DoctrineTime + 1); Assert.Equal(Doctrine.LongBarrels, w.Knows(0)); float money = w.Minerals[0]; w.Issue(new(0, OrderKind.Idle, [shop], Learn: Doctrine.HeavyPlates)); w.Step(); Assert.Equal(Doctrine.LongBarrels, w.Knows(0)); Assert.True(w.Minerals[0] >= money);
        w.Issue(new(0, OrderKind.Idle, [w.Units.First(u => u.Kind == UnitKind.Barracks && u.Team == 0).Id], Train: UnitKind.Rifle)); Run(w, 12); Assert.Equal(range + w.T.LongBarrels, w.Units.First(u => u.Kind == UnitKind.Rifle).S.Range); Assert.Equal(range, w.T[UnitKind.Rifle].Range);
    }

    // ---- plans

    [Fact] public void TheFirstLineThatIsDueHoldsOnToTheMoney() { var w = Planned(60, Build(UnitKind.Barracks, 1), Train(UnitKind.Worker, 20)); while (w.CountOf(UnitKind.Barracks, 0) == 0) { w.Step(); Assert.Equal(6, w.CountOf(UnitKind.Worker, 0)); } Run(w, 30); Assert.True(w.CountOf(UnitKind.Worker, 0) > 6); }
    [Fact] public void LinesThatAreNotDueLetTheNextOneGo() { var w = Planned(100, Train(UnitKind.Worker, 20, new PlanWhen(PlanCond.After, 500)), Train(UnitKind.Rifle, 5), Train(UnitKind.Worker, 8)); Run(w, 25); Assert.Equal(8, Count(w, UnitKind.Worker)); Assert.Equal([LineState.NotYet, LineState.NoBuilding, LineState.Done], w.Bases[0].States); }
    [Fact] public void ABuildingNobodyFindsAPlaceForLeavesTheMoneyToTheLinesBelow()
    {
        // Every good place for a depot is taken at some point, whatever the plan would like.
        var w = Planned(9999, Build(UnitKind.Depot, 99), Train(UnitKind.Worker, 60)); Run(w, 90); w.Minerals[0] = 60; int had = w.CountOf(UnitKind.Worker, 0); Assert.Equal(LineState.NoPlace, w.Bases[0].States[0]); Assert.True(had < 60);
        Run(w, 3); Assert.True(w.CountOf(UnitKind.Worker, 0) > had); Assert.Equal("no good place left", PlanText.Say(w.Bases[0].States[0], w.Bases[0].Plan!.Lines[0]));
    }
    [Fact] public void ALineSaysWhatItReallyWaitsFor()
    {
        // Everybody is on an errand, so there is nobody to build or to go and look.
        var w = Planned(500, Build(UnitKind.Barracks, 1), new PlanLine(PlanAct.Scout), Build(UnitKind.Workshop, 1)); foreach (var u in w.Units) if (u.Team == 0 && u.Kind == UnitKind.Worker) u.Hiding = true; w.Step(); var s = w.Bases[0];
        Assert.Equal(["no worker is free", "no worker is free", "needs a barracks"], s.Plan!.Lines.Select((l, i) => PlanText.Say(s.States[i], l)));
    }
    [Fact] public void NewUnitsGoWhereThePlanSends() { var p = Packages.Kite(); var w = Planned(400, Build(UnitKind.Barracks, 1), Train(UnitKind.Rifle, 1), new(PlanAct.SendNew) { Make = UnitKind.Rifle, Squad = 3, Package = "Kite", Pack = p }); Run(w, 55); var r = w.Units.Single(u => u.Kind == UnitKind.Rifle); Assert.Equal(3, r.Squad); Assert.Same(p, r.Package); }
    [Fact] public void AScoutLooksAndComesBackToWork()
    {
        var w = Planned(0, new PlanLine(PlanAct.Scout), Train(UnitKind.Rifle, 9, new PlanWhen(PlanCond.Seen, 1, UnitKind.Depot))); w.Step(); var u = w.Units.Single(x => x.Scouting); Assert.Equal(LineState.NotYet, w.Bases[0].States[1]);
        Run(w, 45); Assert.NotEqual(LineState.NotYet, w.Bases[0].States[1]); Run(w, 45); Assert.False(u.Scouting); Assert.InRange(u.Job, 1, 3); Assert.True(Vector2.Distance(u.Pos, Skirmish.Home) < 15);
    }
    [Fact] public void AttacksAreNoticedAndSoIsBeatingThemOff()
    {
        var w = Empty(); Assert.False(w.UnderAttack(0)); var foe = w.Spawn(UnitKind.Brawler, 1, Skirmish.Home + new Vector2(8, 0)); Run(w, 1); Assert.True(w.UnderAttack(0)); Assert.False(w.BeatenOff(0)); foe.Hp = 0; Run(w, 6); Assert.False(w.UnderAttack(0)); Assert.True(w.BeatenOff(0)); Run(w, 40); Assert.False(w.BeatenOff(0));
    }
    [Fact] public void AScoutInTroubleIsNoAttackOnTheBase()
    {
        // It used to be, and every soldier ran to the enemy's base one at a time to save the scout.
        var w = Planned(0, new PlanLine(PlanAct.Scout), new PlanLine(PlanAct.March, new PlanWhen(PlanCond.Waiting, 50)), new PlanLine(PlanAct.BringHome, new PlanWhen(PlanCond.UnderAttack))); var home = w.Bases[0].Front; var mine = w.Spawn(UnitKind.Rifle, 0, home, null); mine.Squad = 1;
        for (int i = 0; i < 3; i++) w.Spawn(UnitKind.Rifle, 1, w.Bases[1].Front + new Vector2(0, i)); w.Step(); var scout = w.Units.Single(u => u.Scouting); bool met = false;
        for (int i = 0; i < 60 * 30; i++) { w.Step(); Assert.False(w.UnderAttack(0)); met |= w.Sees(0, w.Units.First(u => u.Team == 1 && u.Kind == UnitKind.Rifle)); } Assert.True(met); Assert.True(Vector2.Distance(mine.Pos, home) < 9);
        // A worker who is shot at beside the minerals is another matter.
        w.Spawn(UnitKind.Rifle, 1, w.MineralNodes[0] + new Vector2(0, 2)); Run(w, 1); Assert.True(w.UnderAttack(0));
    }
    [Fact] public void AnArmyLedByAPlanStandsBetweenItsDepots()
    {
        var w = Planned(400, Build(UnitKind.Depot, 2), new PlanLine(PlanAct.March, new PlanWhen(PlanCond.Waiting, 50))); var us = Enumerable.Range(0, 4).Select(i => { var u = w.Spawn(UnitKind.Rifle, 0, w.Bases[0].Front + new Vector2(i, 0), null); u.Squad = 1; return u; }).ToList(); Run(w, 5); Assert.All(us, u => Assert.True(Vector2.Distance(u.Pos, w.Bases[0].Front) < 9));
        Run(w, 90); var depots = w.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Depot).ToList(); Assert.Equal(2, depots.Count); float[] far = depots.Select(d => us.Average(u => Vector2.Distance(u.Pos, d.Pos))).ToArray(); Assert.True(MathF.Abs(far[0] - far[1]) < 9, $"{far[0]} and {far[1]}"); Assert.True(far.Max() < 26);
    }
    [Fact] public void ComparingArmiesTakesSomebodyWhoLooked()
    {
        var w = Planned(0, Train(UnitKind.Rifle, 9, new PlanWhen(PlanCond.Outnumbered, 1)), Train(UnitKind.Rifle, 9, new PlanWhen(PlanCond.Stronger, 1.5f))); LineState[] S() { Run(w, 1); return w.Bases[0].States; } var at = w.Bases[0].Front; var mine = w.Spawn(UnitKind.Rifle, 0, at, null); var far = w.Spawn(UnitKind.Rifle, 1, w.Bases[1].Front);
        Assert.Equal([LineState.NotYet, LineState.NotYet], S()); var foes = Enumerable.Range(0, 2).Select(i => w.Spawn(UnitKind.Rifle, 1, at + new Vector2(i, -6))).ToList(); foreach (var f in foes) f.S = w.T[UnitKind.Rifle].Clone(); Assert.NotEqual(LineState.NotYet, S()[0]); Assert.Equal(LineState.NotYet, S()[1]);
    }
    [Fact] public void WorkersRunFromSoldiersAndGoBackWhenItIsQuiet()
    {
        var w = Planned(0, new PlanLine(PlanAct.HideWorkers)); var foe = w.Spawn(UnitKind.Brawler, 1, w.MineralNodes[0] + new Vector2(2, 0)); Run(w, 1); Assert.Contains(w.Units, u => u.Hiding); Assert.DoesNotContain(w.Units, u => u.Team == 0 && u.IsIdleWorker); foe.Hp = 0; Run(w, 12); Assert.DoesNotContain(w.Units, u => u.Hiding); Assert.DoesNotContain(w.Units, u => u.Team == 0 && u.IsIdleWorker);
        // Stopping the plan while they hide does not leave them there.
        foe = w.Spawn(UnitKind.Brawler, 1, w.MineralNodes[0] + new Vector2(2, 0)); Run(w, 1); Assert.Contains(w.Units, u => u.Hiding); w.Issue(new(0, OrderKind.Idle, [], StandingOn: false)); foe.Hp = 0; Run(w, 12); Assert.DoesNotContain(w.Units, u => u.Hiding); Assert.DoesNotContain(w.Units, u => u.Team == 0 && u.IsIdleWorker);
    }

    /// <summary>Six workers that have just run from a brawler at their minerals, with a plan that tells them to.</summary>
    static (World W, Unit Foe, List<Unit> Hiding) Scared(float money = 0) { var w = Planned(money, new PlanLine(PlanAct.HideWorkers)); var foe = w.Spawn(UnitKind.Brawler, 1, w.MineralNodes[0] + new Vector2(2, 0)); Run(w, 1.5f); var all = w.Units.Where(u => u.Hiding).ToList(); Assert.True(all.Count >= 4); return (w, foe, all); }
    [Fact] public void WorkersComeOutOfHidingInAFightWithoutAWholeBaseToo()
    {
        var s = Campaign.All.First(x => x.Id == "home-fire"); var w = new Scenario { Width = s.Width, Height = s.Height, Minerals = s.Minerals, SurviveFor = 90, Economy = true, Squads = { new(0, UnitKind.Depot, 1, 8, 21), new(0, UnitKind.Worker, 6, 11, 21) } }.Build(new Tuning()); w.SetPlan(0, new() { Lines = { new(PlanAct.HideWorkers) } }); Assert.False(w.FullBase);
        var foe = w.Spawn(UnitKind.Brawler, 1, w.MineralNodes[0] + new Vector2(2, 0)); Run(w, 3); Assert.Contains(w.Units, u => u.Hiding); foe.Hp = 0; w.MoreComing = true; Run(w, 12); Assert.DoesNotContain(w.Units, u => u.Hiding); Assert.DoesNotContain(w.Units, u => u.Team == 0 && u.IsIdleWorker);
    }
    [Fact] public void AHidingWorkerDoesWhatItIsTold()
    {
        var (w, foe, all) = Scared(150); var spot = new Vector2(13, 16); w.Issue(new(0, OrderKind.Move, [all[0].Id], spot)); w.Issue(new(0, OrderKind.Move, [all[1].Id], spot, Queue: true)); w.Issue(new(0, OrderKind.Idle, [all[2].Id], w.FindSpot(UnitKind.Barracks, 0, Macrocraft.Sim.Place.NearHome)!.Value, Build: UnitKind.Barracks)); w.Step(); foe.Hp = 0;
        Run(w, 25); Assert.All(all.Take(2), u => Assert.True(Vector2.Distance(u.Pos, spot) < 3, u.Pos.ToString())); Run(w, 15); Assert.True(w.Has(UnitKind.Barracks, 0)); Assert.Empty(w.Bases[0].Plots); Assert.Equal(1, w.CountOf(UnitKind.Barracks, 0));
    }
    [Fact] public void AScoutThatIsToldToBuildAndThenSentElsewhereGivesTheMoneyBack()
    {
        var w = Planned(300, new PlanLine(PlanAct.Scout)); Run(w, 5); var u = w.Units.Single(x => x.Scouting); w.Issue(new(0, OrderKind.Idle, [u.Id], u.Pos + new Vector2(4, 0), Build: UnitKind.Tower)); w.Step(); Assert.Equal(1, w.CountOf(UnitKind.Tower, 0)); Assert.Equal(100, w.Bases[0].Spent);
        w.Issue(new(0, OrderKind.Move, [u.Id], u.Pos + new Vector2(-6, 0))); Run(w, 1); Assert.Equal(0, w.CountOf(UnitKind.Tower, 0)); Assert.Equal(0, w.Bases[0].Spent);
    }

    static IEnumerable<BuildPlan> Shipped() => Skirmish.ForPlayer().Concat(Enum.GetValues<Level>().SelectMany(l => Enum.GetValues<Opening>().Select(o => Skirmish.Enemy(l, o))));
    [Fact] public void PlansSurviveSaving() { foreach (var p in Shipped()) { var q = BuildPlan.FromJson(p.ToJson()); Assert.Equal(p.Name, q.Name); Assert.Equal(p.Lines.Select(PlanText.Describe), q.Lines.Select(PlanText.Describe)); } }
    [Fact] public void EveryPieceHasWords()
    {
        Assert.All(Enum.GetValues<PlanCond>(), c => Assert.True(PlanText.Conds.ContainsKey(c))); Assert.All(Enum.GetValues<PlanAct>(), a => Assert.True(PlanText.Acts.ContainsKey(a)));
        foreach (var l in Shipped().SelectMany(p => p.Lines)) { string s = PlanText.Describe(l); Assert.DoesNotContain("{", s); Assert.True(char.IsUpper(s[0])); }
    }
    [Fact] public void ThePlayersPlansNeverMoveTheArmy() => Assert.DoesNotContain(Skirmish.ForPlayer().SelectMany(p => p.Lines), l => PlanText.IsArmyOrder(l.Do));

    // ---- whole games

    [Fact] public void TheEnemyStartsWithExactlyWhatYouDo()
    {
        foreach (var l in Enum.GetValues<Level>()) foreach (var o in Enum.GetValues<Opening>())
        {
            var w = Skirmish.Make(l, o).Build(new Tuning(), 1); Assert.Equal(w.Minerals[0], w.Minerals[1]); Assert.Equal(w.Room(0), w.Room(1)); foreach (var k in Enum.GetValues<UnitKind>()) { Assert.Equal(Count(w, k), Count(w, k, 1)); Assert.Equal(w.Bases[0].Stats![(int)k].Hp, w.Bases[1].Stats![(int)k].Hp); }
            foreach (var m in w.MineralNodes) Assert.Contains(w.MineralNodes, n => Vector2.Distance(n, new Vector2(100, 64) - m) < .01f);
        }
    }
    [Fact] public void TheSameGameTwiceIsTheSame()
    {
        World Go() => Run(Skirmish.Versus(Skirmish.Enemy(Level.General, Opening.Steady), Skirmish.Enemy(Level.Sergeant, Opening.Rush), 3, .6f), 200); var (a, b) = (Go(), Go()); Assert.Equal(a.Minerals, b.Minerals); Assert.Equal(a.Units.Select(u => (u.Id, u.Kind, u.Pos, u.Hp)), b.Units.Select(u => (u.Id, u.Kind, u.Pos, u.Hp)));
    }
    [Fact] public void WhenPlansPlayEachOtherNeitherSideGetsHelpTheOtherDoesNot()
    {
        // The Recruit's plans name no packages, so whatever its soldiers carry here was given to them.
        var w = Skirmish.Versus(Skirmish.Enemy(Level.Recruit, Opening.Steady), Skirmish.Enemy(Level.Recruit, Opening.Steady)); Run(w, 200); foreach (int t in new[] { 0, 1 }) { var all = w.Units.Where(u => u.Team == t && u.Kind.IsSoldier()).ToList(); Assert.NotEmpty(all); Assert.All(all, u => Assert.Null(u.Package)); }
    }
    [Fact] public void ARushAgainstNothingEndsTheGame() { var w = Skirmish.Versus(Skirmish.Enemy(Level.Sergeant, Opening.Rush), new BuildPlan(), 1); Run(w, 600); Assert.Equal(0, w.Winner); Assert.False(w.Has(UnitKind.Depot, 1)); }
    [Fact] public void TheLastDepotDecides() { var w = Empty(); w.Units.First(u => u.Kind == UnitKind.Depot && u.Team == 0).Hp = 0; w.Step(); Assert.Equal(1, w.Winner); }
    [Fact] public void TakingOverAReplayOfAWholeGameLandsOnTheSameMoment()
    {
        // Somebody goes to scout: a plan that kept in mind by itself that they have left would not send them the second time.
        var plan = Skirmish.ForPlayer()[0].Clone(); plan.Lines.Insert(0, new(PlanAct.Scout, new PlanWhen(PlanCond.After, 30)));
        var s = Skirmish.Make(Level.Sergeant, Opening.Greedy); var w = s.Build(new Tuning(), 1); w.Issue(new(0, OrderKind.Idle, [], Plan: plan, StandingOn: true)); Run(w, 20); var early = w.Fork(); Run(w, 25); Assert.Contains(w.Units, u => u.Scouting); var out_ = Frame.Of(w); Run(w, 20); w.Issue(new(0, OrderKind.Move, [Worker(w).Id], Skirmish.Home + new Vector2(8, 0))); Run(w, 25); var later = Frame.Of(w); Run(w, 5);
        // From the start, and from a copy taken on the way.
        foreach (var f in new[] { out_, later }) foreach (var again in new[] { World.Rerun(s, w.T, w.Log, f.Tick), World.Rerun(early, w.Log, f.Tick) }) { Assert.Equal(f.Units.Select(u => (u.Id, u.Pos)), again.Units.Select(u => (u.Id, u.Pos))); Assert.NotNull(Moment.Of(s, w.T, w.Log, f)); }
        Run(early, 25); Assert.Equal(out_.Units.Select(u => (u.Id, u.Pos)), early.Units.Select(u => (u.Id, u.Pos)));
    }

[Fact] public void AnArmyLedByAPlanCanFollowACaptain()
    {
        World Go(ulong seed, int men, float after)
        {
            var w = Skirmish.Make(new BuildPlan(), "test").Build(new Tuning(), seed); w.SetPlan(0, new() { Lines = { new(PlanAct.March, new PlanWhen(PlanCond.Waiting, 1)), new(PlanAct.Captain, new PlanWhen(PlanCond.After, after)) } });
            for (int i = 0; i < men; i++) w.Spawn(UnitKind.Rifle, 0, w.Bases[0].Front + new Vector2(i % 4, i / 4)).Squad = 1; return Run(w, 2);
        }
        Assert.Empty(Go(1, 8, 300).Horns); Assert.Empty(Go(1, 4, 0).Horns); var h = Assert.Single(Go(1, 8, 0).Horns); Assert.Equal(8, h.Men.Count); Assert.NotEqual(Flag.None, h.Flag); Assert.Contains(h.Men, m => m.IsCaptain);
        // Which flag it is cannot be known before it comes into view.
        Assert.Equal(2, Enumerable.Range(1, 12).Select(i => Go((ulong)i, 8, 0).Horns[0].Flag).Distinct().Count());
        // Once he has fallen, the next to march out follow a new one.
        var g = Go(1, 8, 0); g.Get(g.Horns[0].Captain)!.Hp = 0; for (int i = 0; i < 7; i++) g.Spawn(UnitKind.Rifle, 0, g.Bases[0].Front + new Vector2(i % 4, i / 4)).Squad = 1; Run(g, 2); Assert.Contains(g.Horns, x => g.Get(x.Captain) != null && x.Men.Count == 7);
    }
    [Fact] public void OnlyAnEnemysPlanCallsOvertime()
    {
        var w = Planned(0, new PlanLine(PlanAct.Overtime) { UpTo = 60 }); Run(w, 1); var d = w.Units.First(u => u.Team == 0 && u.Kind == UnitKind.Depot); Assert.True(d.OvertimeLeft > 0); Run(w, 40); Assert.True(d.OvertimeLeft <= 0); Run(w, 22); Assert.True(d.OvertimeLeft > 0);
        Assert.Contains(PlanAct.Overtime, Skirmish.Enemy(Level.General, Opening.Steady).Lines.Select(l => l.Do)); Assert.DoesNotContain(PlanAct.Overtime, Skirmish.Enemy(Level.Sergeant, Opening.Steady).Lines.Select(l => l.Do));
    }
    [Fact] public void APlansKeyNeverStopsThatPlan()
    {
        for (int runs = -1; runs < 3; runs++) for (int key = 0; key < 3; key++)
        {
            var (now, what) = PlanKeys.Press(runs, key, true); Assert.Equal(key, now); Assert.Equal(runs == key ? PlanPress.AlreadyRuns : PlanPress.Starts, what);
            Assert.Equal((key, PlanPress.AlreadyRuns), PlanKeys.Press(now, key, true)); Assert.Equal((runs, PlanPress.NothingThere), PlanKeys.Press(runs, key, false));
        }
        // Stopping is a key of its own.
        Assert.Equal((-1, PlanPress.Stops), PlanKeys.Press(1, -1, false)); Assert.Equal((-1, PlanPress.NoneRuns), PlanKeys.Press(-1, -1, false));
        var keys = new KeyMap(); Assert.DoesNotContain(keys["byhand"], Enumerable.Range(1, 3).Select(i => keys["plan" + i])); Assert.Empty(keys.Clashes("byhand"));
    }
    [Fact] public void MineralsNobodySpendsAreNoticed()
    {
        // A base that nobody runs is noticed long before the first rush arrives.
        var w = Empty(100); Assert.Equal(Slack.None, w.Unspent(0)); while (w.Unspent(0) == Slack.None && w.Time < 200) w.Step(); Assert.Equal(Slack.NobodyRuns, w.Unspent(0)); Assert.InRange(w.Time, 15, 75);
        // Somebody in training is enough, until there is far too much.
        var d = w.Units.First(u => u.Team == 0 && u.Kind == UnitKind.Depot); w.Issue(new(0, OrderKind.Idle, [d.Id], Train: UnitKind.Worker)); w.Minerals[0] = 400; w.Step(); Assert.Equal(Slack.None, w.Unspent(0)); w.Minerals[0] = 900; Assert.Equal(Slack.TooSlow, w.Unspent(0));
        // So is a plan, even while it holds on to its money.
        w = Empty(300); w.SetPlan(0, new() { Lines = { Build(UnitKind.Depot, 2) } }); Assert.Equal(Slack.None, w.Unspent(0));
        // Nobody more can be fed, unless a depot is on its way.
        w = Empty(300); for (int i = 0; w.People(0) < w.Room(0); i++) w.Spawn(UnitKind.Rifle, 0, w.Bases[0].Front + new Vector2(i % 5, i / 5)); Assert.Equal(Slack.DepotsFull, w.Unspent(0)); w.Minerals[0] = 1000; Place(w, UnitKind.Depot); w.Step(); w.Minerals[0] = 300; Assert.Equal(Slack.None, w.Unspent(0));
        // Without anything that trains people there is nothing to say.
        var f = new Scenario { Id = "t", Width = 40, Height = 30 }; f.Squads.Add(new(0, UnitKind.Rifle, 3, 10, 10)); var x = f.Build(new Tuning()); x.Minerals[0] = 900; Assert.Equal(Slack.None, x.Unspent(0));
    }
    [Fact] public void TheSteadyPlanHasALookAtThem()
    {
        var w = Skirmish.Make(Level.Recruit, Opening.Greedy).Build(new Tuning(), 1); w.Issue(new(0, OrderKind.Idle, [], Plan: Skirmish.ForPlayer()[0].Clone(), StandingOn: true)); Run(w, 70); Assert.Empty(w.Bases[0].Met); Run(w, 60);
        Assert.True(w.Bases[0].MetKinds.GetValueOrDefault(UnitKind.Depot) > 0);
    }

    [Fact] public void AnEarlyLookTellsWhatTheyAreUpTo()
    {
        var wrong = new List<string>();
        foreach (var l in Enum.GetValues<Level>()) foreach (var o in Enum.GetValues<Opening>())
        {
            var w = Skirmish.Make(l, o).Build(new Tuning(), 1); w.Issue(new(0, OrderKind.Idle, [], Plan: Skirmish.ForPlayer()[0].Clone(), StandingOn: true)); var told = new HashSet<Tell>(); while (w.Time < 140) { w.Step(); told.UnionWith(w.Tells(0)); }
            // Better ones have had a look as well. If they are greedy they put up a tower at the sight of the first rifles, and then a tower is what there is to see.
            bool growing = told.Overlaps([Tell.Growing, Tell.SecondDepot]) || l != Level.Recruit && o == Opening.Greedy && told.Contains(Tell.Tower);
            if (told.Contains(Tell.Coming) != (o == Opening.Rush) || growing != (o == Opening.Greedy)) wrong.Add($"{l} {o}: {string.Join(", ", told)}");
        }
        Assert.Empty(wrong);
    }

    [Fact] public void ASaveFromBeforeSergeantsHadThatNameStillCounts()
    {
        Assert.Equal("Sergeant", Skirmish.Renamed("Captain")); Assert.Equal(Skirmish.Id(Level.Sergeant), Skirmish.Renamed("skirmish-captain")); foreach (var o in Enum.GetValues<Opening>()) Assert.Equal(Skirmish.Enemy(Level.Sergeant, o).Name, Skirmish.Renamed($"Captain's {o.ToString().ToLowerInvariant()}"));
        foreach (string s in new[] { "Recruit", "General", "skirmish-general", "home-fire", "", "General's rush", "My captain's rush" }) Assert.Equal(s, Skirmish.Renamed(s));
    }
}
