using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

/// <summary>Whoever is one thing to the player stands on one button in the lab, and gets a package together.</summary>
public class BundleTests(ITestOutputHelper log)
{
    static readonly Tuning T = new(); static readonly List<Scenario> All = [.. Campaign.All, .. Challenges.All];
    public static TheoryData<string> Late => new(Drills.All.Where(d => d.Scenario.Squads.Any(q => q is { Team: 0, At: > 0, Package: null })).Select(d => d.Id));

    /// <summary>The first half of a squad got the package and the second half kept the old one, so the right answer looked wrong. Now it is picked once and solves the drill.</summary>
    [Theory, MemberData(nameof(Late))] public void InADrillWithReinforcementsTheRightPackageIsPickedOnce(string id)
    {
        var d = Drills.All.First(x => x.Id == id); var f = d.Fight(); var ours = f.Bundles().Where(b => d.Scenario.Squads[b[0]] is { Team: 0, Package: null }).ToList(); Assert.Single(ours); Assert.True(ours[0].Length > 1);
        foreach (int i in ours[0]) f.Packages[i] = d.Answer; var b = new Batch(f, T); b.Work.Wait(); int pass = b.Results!.Count(r => r.Passed); log.WriteLine($"{id}: {pass} of 100"); Assert.True(d.Solved(pass, f.Packages), $"{pass} of 100");
    }
    [Fact] public void ThereIsSuchADrill() => Assert.Contains(Drills.All, d => d.Scenario.Squads.Any(q => q is { Team: 0, At: > 0, Package: null }));

    /// <summary>One button for each gun, in the order of the row, was the answer to the riddle of the fight.</summary>
    [Fact] public void TheRowOfGunsIsOneThing()
    {
        var s = Campaign.All.First(x => x.Id == "false-face"); var guns = new LabFight(s).Bundles().Where(b => s.Squads[b[0]] is { Team: 1, Kind: UnitKind.Lobber or UnitKind.Decoy }).ToList(); Assert.Single(guns);
        Assert.Equal(10, guns[0].Length); Assert.Equal(UnitKind.Lobber, s.Squads[guns[0][0]].Kind); Assert.Equal(3, guns[0].Count(i => s.Squads[i].Kind == UnitKind.Lobber));
    }

    [Fact] public void NobodyIsLeftOutAndNoTwoWhoDifferAreOneThing()
    {
        foreach (var s in All.Concat(Drills.All.Select(d => d.Scenario)))
        {
            var f = new LabFight(s); var all = f.Bundles(); Assert.Equal(Enumerable.Range(0, f.Packages.Length), all.SelectMany(b => b).Order());
            foreach (var b in all.Where(b => b.Length > 1)) foreach (int i in b)
            {
                var (a, q) = (s.Squads[b[0]], s.Squads[i]); Assert.Equal(a.Team, q.Team); if (q.Kind == a.Kind) Assert.Equal(f.Packages[b[0]]?.ToJson(), f.Packages[i]?.ToJson()); else Assert.True(a.Team == 1 && a.Kind == UnitKind.Lobber && q.Kind == UnitKind.Decoy, s.Id);
                if (a.Team == 0) Assert.Equal(a.Group, q.Group); else Assert.Equal((a.At, a.Captain), (q.At, q.Captain));
            }
            Assert.All(new LabFight(s).Bundles(true), b => Assert.Single(b)); log.WriteLine($"{s.Id}: {f.Packages.Length} squads, {all.Length} buttons");
        }
    }
}
