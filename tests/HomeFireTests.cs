using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
/// <summary>The last fight of the campaign: a base, and waves that each follow a captain's flag.</summary>
public class HomeFireTests(ITestOutputHelper log)
{
    static readonly Scenario S = Campaign.All.First(s => s.Id == "home-fire");
    /// <summary>One package for everybody all the way, and whoever is idle goes back to the gathering point.</summary>
    static World Play(Package? p, bool plan, Recording? rec = null)
    {
        var w = S.Build(new Tuning()); rec?.Add(w); if (plan) w.Issue(new(0, OrderKind.Idle, [], Standing: [new() { Make = UnitKind.Worker, AtMinerals = 50, UpTo = 9 }, new() { Make = UnitKind.Rifle, AtMinerals = 50, UpTo = 60 }]));
        w.Issue(new(0, OrderKind.Idle, w.Units.Where(u => u.Team == 0 && (u.Kind.IsSoldier() || u.Kind == UnitKind.Barracks)).Select(u => u.Id).ToArray(), SetsPackage: true, Package: p));
        while (w.Winner < 0)
        {
            if (w.Tick % 30 == 1) { var idle = w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && u.Order.Kind == OrderKind.Idle).Select(u => u.Id).ToArray(); if (idle.Length > 0) w.Issue(new(0, OrderKind.Attack, idle, S.Rally!.Value)); }
            w.Step(); rec?.Add(w);
        }
        return w;
    }

    [Fact] public void BackingAwayFromEveryFlagLosesAndSoDoesStandingUpToEveryFlag() { Assert.Equal(1, Play(Packages.Kite(), true).Winner); Assert.Equal(1, Play(Packages.HoldTheLine(), true).Winner); }

    [Fact] public void ArmyThatNeverGrowsLoses() { Assert.Equal(1, Play(Packages.Kite(), false).Winner); Assert.Equal(1, Play(Packages.HoldTheLine(), false).Winner); }

    /// <summary>Knowing who comes is not knowing what to do: brawlers and runners each come under both flags.</summary>
    [Fact] public void EveryKindComesUnderBothFlags() => Assert.All(S.Squads.Where(q => q.Team == 1).GroupBy(q => q.Kind), g => Assert.Equal([Flag.Hound, Flag.Ram], g.Select(q => q.Captain).Distinct().Order()));

    [Fact] public void TheCardKnowsWhoWasTrained()
    {
        var rec = new Recording(); var w = Play(Packages.Kite(), true, rec); var story = Story.Of(rec, w.T, w.Winner, w.Protect); Assert.Equal(["Squad 1", "New squad"], story.Squads.Select(q => q.Name));
        // They did not exist yet when squad 1 fired its first shot, so nobody may say how many of them were gone by then.
        var card = new Inquest(S, w.T, w.Log, rec, rec.Frames.Count - 1, []).Hold(); log.WriteLine(string.Join(" / ", card.Lines)); Assert.All(card.Lines, l => Assert.DoesNotContain("quad 4", l));
    }
}
