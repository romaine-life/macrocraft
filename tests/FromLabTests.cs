using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

/// <summary>What the lab says about the real start is what happens in the real fight.</summary>
public class FromLabTests(ITestOutputHelper log)
{
    static readonly Tuning T = new(); public static IEnumerable<object[]> Fights => Campaign.All.Select(s => new object[] { s.Id });
    /// <summary>Everybody with the package that suits their kind, as the lab deals them out, and in a fight with a base a plan that keeps units coming.</summary>
    static LabFight Bench(Scenario s, LabOrder order) { var f = new LabFight(s, null, order); f.Deal([.. s.Given, .. Packages.Starter()]); if (s.Economy) f.Plan = Skirmish.ForPlayer()[^1].With([.. Packages.Starter()]); return f; }

    /// <summary>
    /// "Fight it yourself with these": the squads begin with the packages from the lab, given like a key press before the start, and the base with its plan. With the orders of the lab's own player,
    /// or with none where nobody is told anything, the fight then ends the same, to the step and to the last one standing.
    /// </summary>
    [Theory, MemberData(nameof(Fights))] public void TheRealFightEndsTheWayTheLabSaid(string id)
    {
        var s = Campaign.All.First(x => x.Id == id); foreach (var order in new[] { LabOrder.Attack, LabOrder.LeftAlone })
        {
            var f = Bench(s, order); var lab = new LabRun(f.Snapshot(), T, 0); while (!lab.Over) lab.Step(); var said = lab.Result();
            var keys = f.Packages.OfType<Package>().DistinctBy(p => p.Name).ToArray(); var w = s.Build(T.Clone()); foreach (var (p, ids) in LastTry.Deal(w, f.Taken(T, _ => -1), keys)) w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: p)); if (f.Plan != null) w.Issue(new(0, OrderKind.Idle, [], Plan: f.Suit(f.Plan))); w.Flush();
            foreach (var u in w.Units.Where(u => u.Team == 0)) Assert.Equal(lab.Fight.Build(T).GetAny(u.Id)?.Package?.Name, u.Package?.Name); int i = 0; var told = lab.W.Log; while (w.Winner < 0) { while (i < told.Count && told[i].Tick <= w.Tick) w.Issue(told[i++].Cmd); w.Step(); }
            log.WriteLine($"{s.Title}, {order}: {(said.Won ? "won" : "lost")} at {said.Seconds:0.0} with {said.Left} left"); Assert.Equal((said.Won, said.Seconds, said.Left, said.EnemyLeft), (w.Winner == 0, w.Time, w.Units.Count(u => u.Team == 0 && u.Kind.IsSoldier()), w.Units.Count(u => u.Team == 1 && u.Kind != UnitKind.Decoy)));
        }
    }
}
