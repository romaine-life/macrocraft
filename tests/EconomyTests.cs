using System.Numerics; using Macrocraft.Sim; using Xunit;
public class EconomyTests
{
    static World Base() { var s = Campaign.All.First(x => x.Id == "home-fire"); var c = new Scenario { Width = s.Width, Height = s.Height, Minerals = s.Minerals, StartMinerals = 100, SurviveFor = 999, TimeLimit = 999, Economy = true, Squads = s.Squads.Where(q => q.Team == 0).Append(new(1, UnitKind.Depot, 1, 60, 5)).ToList() }; return c.Build(new Tuning()); }

    [Fact] public void WorkersBringMoneyHome() { var w = Base(); for (int i = 0; i < 30 * 60; i++) w.Step(); Assert.InRange(w.Minerals[0], 180, 400); }

    [Fact] public void StandingOrdersSpendItAndStopAtTheLimit()
    {
        var w = Base(); w.Issue(new(0, OrderKind.Idle, [], Standing: [new() { Make = UnitKind.Rifle, AtMinerals = 100, UpTo = 8 }]));
        for (int i = 0; i < 30 * 90; i++) { w.Step(); Assert.True(w.CountOf(UnitKind.Rifle, 0) <= 8); } Assert.Equal(8, w.Units.Count(u => u.Kind == UnitKind.Rifle));
    }

    [Fact] public void CannotTrainWithoutMoney()
    {
        var w = Base(); var b = w.Units.First(u => u.Kind == UnitKind.Barracks); for (int i = 0; i < 6; i++) w.Issue(new(0, OrderKind.Idle, [b.Id], Train: UnitKind.Rifle));
        w.Step(); Assert.Equal(2, b.Making.Count); Assert.True(w.Minerals[0] >= 0);
    }

    [Fact] public void NewUnitsArriveWithTheirBarracksPackage()
    {
        var w = Base(); var b = w.Units.First(u => u.Kind == UnitKind.Barracks); var p = Packages.Kite(); w.Issue(new(0, OrderKind.Idle, [b.Id], SetsPackage: true, Package: p)); w.Issue(new(0, OrderKind.Idle, [b.Id], Train: UnitKind.Brawler));
        for (int i = 0; i < 30 * 13; i++) w.Step(); Assert.Same(p, w.Units.First(u => u.Kind == UnitKind.Brawler).Package);
    }
}
public class CampaignTests
{
    public static IEnumerable<object[]> Ids => Campaign.All.Select(s => new object[] { s.Id });
    [Theory, MemberData(nameof(Ids))] public void HasAWorkedAnswer(string id) => Assert.Equal(0, Solutions.Run(Campaign.All.First(s => s.Id == id), 1, 0, null, Solutions.For[id]).Winner);
    [Theory, MemberData(nameof(Ids))] public void IsLostWithoutThinking(string id) => Assert.Equal(1, Solutions.Run(Campaign.All.First(s => s.Id == id), 1, 0, _ => null).Winner);
}
