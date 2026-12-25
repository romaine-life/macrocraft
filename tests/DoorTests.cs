using Macrocraft.Sim; using Xunit;
/// <summary>Which ways to play stand open on the main menu, for somebody new, somebody halfway, and somebody with an older save.</summary>
public sealed class DoorTests
{
    static readonly (string Name, int Parts)[] All = [(Doors.Lab, 1), (Doors.Rival, 1), (Doors.Endless, 2), (Doors.War, 2), (Doors.Harder, 3), (Doors.Skirmish, 3)];
    /// <summary>The doors of somebody who has won these fights, counted from 1, and can also play those.</summary>
    static Doors With(IEnumerable<int> won, IEnumerable<int>? also = null, IEnumerable<string>? been = null, bool everything = false)
    {
        var w = won.ToHashSet(); var can = (also ?? []).ToHashSet(); return new(Enumerable.Range(1, 12).Select(i => i == 1 || everything || w.Contains(i) || w.Contains(i - 1) || can.Contains(i)).ToArray(), Enumerable.Range(1, 12).Select(w.Contains).ToArray(), (been ?? []).ToHashSet(), everything);
    }
    static IEnumerable<int> First(int n) => Enumerable.Range(1, n);
    static string[] Open(Doors d) => All.Where(x => d.Open(x.Name, x.Parts)).Select(x => x.Name).ToArray(); static string[] New(Doors d) => All.Where(x => d.New(x.Name, x.Parts)).Select(x => x.Name).ToArray();

    [Fact] public void ANewSaveOpensOnlyTheCampaign()
    {
        Assert.Empty(Open(With([]))); for (int n = 1; n < 4; n++) Assert.Empty(Open(With(First(n))));
        Assert.True(With([]).Open("Something from the start", 0)); Assert.False(With([]).New("Something from the start", 0));
    }
    [Fact] public void TheLabAndTheRivalOpenWithFightFive() { string[] two = [Doors.Lab, Doors.Rival]; for (int n = 4; n < 8; n++) { Assert.Equal(two, Open(With(First(n)))); Assert.Equal(two, New(With(First(n)))); } }
    [Fact] public void AFightLeftForLaterOpensTheSameDoors()
    {
        // Fight 4 was lost often enough, so fight 5 can be played without it. The same for 8 and 9.
        Assert.Equal([Doors.Lab, Doors.Rival], Open(With(First(3), [5]))); Assert.Equal([Doors.Lab, Doors.Rival, Doors.Endless, Doors.War], Open(With([1, 2, 3, 5, 6, 7], [9])));
    }
    [Fact] public void ThreeLossesInFightFourOpenTheLab()
    {
        // The same with the campaign's own rule for what can be played, because that is what the menu asks.
        var ids = Campaign.All.Select(f => f.Id).ToList(); Doors After(int losses) { var won = ids.Take(3).ToHashSet(); var road = new Progress(ids, won, new Dictionary<string, Unwon> { [ids[3]] = new() { Lost = losses } }); return new(ids.Select((_, i) => road.Open(i)).ToArray(), ids.Select(won.Contains).ToArray(), new HashSet<string>()); }
        Assert.Empty(Open(After(Progress.Enough - 1))); Assert.Equal([Doors.Lab, Doors.Rival], Open(After(Progress.Enough)));
    }
    [Fact] public void EndlessAndTheShortWarOpenWithFightNine() { for (int n = 8; n < 12; n++) Assert.Equal([Doors.Lab, Doors.Rival, Doors.Endless, Doors.War], Open(With(First(n)))); }
    [Fact] public void HarderFightsAndSkirmishNeedTheLastFightWon()
    {
        // Being able to play the last fight is not enough.
        Assert.DoesNotContain(Doors.Skirmish, Open(With(First(11), [12]))); Assert.Equal(All.Select(x => x.Name), Open(With(First(12))));
    }
    [Fact] public void ADoorThatWasUsedStaysOpenAndIsNoLongerNew()
    {
        foreach (var (name, _) in All) { var d = With([], been: [name]); Assert.Equal([name], Open(d)); Assert.Empty(New(d)); }
        Assert.Equal([Doors.Rival], New(With(First(4), been: [Doors.Lab])));
    }
    [Fact] public void AfterOpeningEverythingEverythingIsOpenAndNothingIsNew() { foreach (int n in new[] { 0, 4, 12 }) { var d = With(First(n), everything: true); Assert.Equal(All.Select(x => x.Name), Open(d)); Assert.Empty(New(d)); } }
    [Fact] public void WhatWasUsedInAnOlderSaveStaysOpen()
    {
        string[] fights = ["overrun", "ring"]; string harder = Challenges.All[0].Id; Assert.Empty(Doors.Before(false, "", false, false, fights)); Assert.Empty(Doors.Before(false, null, false, false, []));
        Assert.Equal([Doors.Endless], Doors.Before(true, "", false, false, fights)); Assert.Equal([Doors.Skirmish], Doors.Before(false, "Recruit", false, false, fights)); Assert.Equal([Doors.Lab], Doors.Before(false, "", true, false, fights)); Assert.Equal([Doors.Rival], Doors.Before(false, "", false, true, fights));
        Assert.Equal([Doors.Harder], Doors.Before(false, "", false, false, [.. fights, harder])); Assert.Equal(5, Open(With([], been: Doors.Before(true, "Recruit", true, true, [harder]))).Length);
    }
    [Fact] public void TheMenuSaysWhichFightADoorOpensAfter() => Assert.Equal([0, 4, 8, 12], Enumerable.Range(0, 4).Select(With([]).After));
}
