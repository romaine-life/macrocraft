using System.Numerics;
using Macrocraft.Sim;
using Xunit;
namespace Macrocraft.Tests;

/// <summary>A road on the table is a promise: somebody will come this way. These hold every fight to it.</summary>
public class RoadTests
{
    static readonly List<Scenario> Fights = Campaign.All.Concat(Challenges.All).ToList();
    public static TheoryData<string> Every() { var t = new TheoryData<string>(); foreach (var s in Fights) t.Add(s.Id); return t; }
    static Scenario Fight(string id) => Fights.First(s => s.Id == id);
    static IEnumerable<Squad> Coming(Scenario s) => s.Squads.Where(q => q.March != null || q.Team == 1 && q.Attack != null && q.Kind.IsSoldier() && q.Kind != UnitKind.Decoy);
    static float Off(Vector2 p, Vector2[][] roads) => roads.SelectMany(r => r).Select(x => Vector2.Distance(x, p)).DefaultIfEmpty(999).Min();

    [Theory, MemberData(nameof(Every))]
    public void RoadsGoRoundTheWalls(string id)
    {
        var s = Fight(id); var map = new Map(s.Width, s.Height, s.Walls);
        foreach (var p in Roads.Of(s).SelectMany(r => r)) if (p.X > 1 && p.Y > 1 && p.X < s.Width - 1 && p.Y < s.Height - 1) Assert.False(map.Blocked(p, .5f), $"A road runs into a wall at {p}");
    }

    [Theory, MemberData(nameof(Every))]
    public void EveryRoadLeadsToWhereSomebodyIsGoing(string id)
    {
        var s = Fight(id); var roads = Roads.Of(s); if (!Coming(s).Any()) { Assert.Empty(roads); return; }
        Assert.NotEmpty(roads); var goals = Coming(s).Select(q => q.March is { } m ? m[^1] : q.Attack!.Value).ToList();
        foreach (var r in roads) Assert.True(goals.Any(g => Vector2.Distance(g, r[^1]) < 2) || roads.Any(o => o != r && Off(r[^1], [o]) < 4), $"A road ends at {r[^1]}, where nobody is going");
    }

    [Theory, MemberData(nameof(Every))]
    public void WhoeverLiesInWaitIsNotGivenAway(string id)
    {
        var s = Fight(id); var roads = Roads.Of(s);
        foreach (var r in roads) Assert.Contains(Coming(s), q => Off(new(q.X, q.Y), [r]) < 3);
    }

    [Fact]
    public void AnAmbushHasNoRoad()
    {
        var s = new Scenario { Width = 40, Height = 30, Squads = { new(0, UnitKind.Rifle, 6, 8, 15), new(1, UnitKind.Brawler, 6, 30, 15), new(1, UnitKind.Decoy, 1, 30, 22) { Attack = new(8, 15) } } };
        Assert.Empty(Roads.Of(s));
    }

    [Fact]
    public void ARoadComesInFromTheEdgeAndRunsAllTheWayToTheGate()
    {
        var s = new Scenario { Width = 40, Height = 30, Walls = [new(18, 5, 2, 18)], Squads = { new(0, UnitKind.Rifle, 6, 8, 15), new(1, UnitKind.Brawler, 6, 34, 15) { Attack = new(1, 15) } } };
        var road = Assert.Single(Roads.Of(s)); Assert.True(road[0].X > 38, $"It starts at {road[0]}"); Assert.True(road[^1].X < 2.5f, $"It ends at {road[^1]}");
    }

    [Fact]
    public void TwoSquadsOnTheSameWayShareOneRoad()
    {
        var s = new Scenario { Width = 40, Height = 30, Squads = { new(0, UnitKind.Rifle, 6, 8, 15), new(1, UnitKind.Brawler, 6, 34, 14) { Attack = new(8, 15) }, new(1, UnitKind.Rifle, 6, 34, 16) { Attack = new(8, 15) } } };
        Assert.Single(Roads.Of(s));
    }
}
