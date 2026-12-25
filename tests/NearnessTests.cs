using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

/// <summary>Where a setup never wins, the lab says how near it came, so that a change for the better can be told from one for the worse.</summary>
public class NearnessTests(ITestOutputHelper log)
{
    static readonly Tuning T = new(); static Scenario Fight(string id) => Campaign.All.Concat(Challenges.All).First(s => s.Id == id);
    static Batch Many(LabFight f) { var b = new Batch(f, T); b.Work.Wait(); return b; }
    static LabFight Everybody(string id, Package? p, LabOrder order = LabOrder.Attack) { var s = Fight(id); var f = new LabFight(s, null, order); for (int i = 0; i < s.Squads.Count; i++) if (s.Squads[i].Team == 0 && s.Squads[i].Kind.IsSoldier()) f.Packages[i] = p; return f; }

    [Fact] public void OfTwoSetupsThatNeverWinTheNearerOneIsTold()
    {
        var bad = Many(Everybody("false-face", null)); var better = Many(Everybody("false-face", Packages.Press())); log.WriteLine($"{bad.PassRate:0%} with {bad.Near.Short}, {better.PassRate:0%} with {better.Near.Short}"); Assert.True(bad.Hopeless && better.Hopeless);
        int way = better.Nearer(bad); Assert.NotEqual(0, way); Assert.Equal(-way, bad.Nearer(better)); Assert.Equal(way > 0, better.Merit > bad.Merit); Assert.Equal(way > 0, better.Near.Got < bad.Near.Got); Assert.Equal(0, bad.Nearer(bad));
    }

    /// <summary>Two people who win now and then come before anybody who never does, however near he comes.</summary>
    [Fact] public void WinningCountsMoreThanComingNear() { var wins = Many(Everybody("overrun", Packages.Kite())); var never = Many(Everybody("overrun", null)); Assert.False(wins.Hopeless); Assert.True(never.Hopeless); Assert.True(wins.Merit > never.Merit); }

    /// <summary>Whoever gets through a gate was not beaten. If he counted as gone, letting them all through would look like nearly winning.</summary>
    [Theory, InlineData("short-leash"), InlineData("two-fronts")] public void WhoeverGotThroughIsStillLeft(string id)
    {
        var f = Everybody(id, null, LabOrder.LeftAlone); int all = f.Scenario.Squads.Where(q => q.Team == 1 && q.Kind != UnitKind.Decoy).Sum(q => q.Count); var lost = Enumerable.Range(0, 12).Select(i => f.Run(T, (ulong)i)).Where(r => r.GateLost).ToList(); Assert.NotEmpty(lost);
        Assert.All(lost, r => { Assert.Equal(Measure.Left, r.Near.In); Assert.Equal(all, r.Near.Of); Assert.True(r.Near.Got >= r.EnemyLeft + 1, $"{r.Near.Got} left, {r.EnemyLeft} on the field"); });
    }

    /// <summary>Every kind of goal is counted in what it is about, and a won run has all of it.</summary>
    [Theory, InlineData("home-fire", Measure.Time), InlineData("follow-the-ring", Measure.Ring), InlineData("stop-running", Measure.Time), InlineData("overrun", Measure.Left)] public void EveryGoalIsCountedInWhatItIsAbout(string id, Measure by)
    {
        var some = Enumerable.Range(0, 6).SelectMany(i => new[] { Everybody(id, Packages.Kite(), LabOrder.LeftAlone).Run(T, (ulong)i), Everybody(id, null).Run(T, (ulong)i) }).ToList(); Assert.All(some, r => { Assert.Equal(by, r.Near.In); Assert.Equal(r.Won, r.Near.Share >= 1); }); var lost = some.Find(r => !r.Won); if (lost != null) log.WriteLine(lost.Near.At(lost.Seconds) + " / " + lost.Near.Short);
    }
}
