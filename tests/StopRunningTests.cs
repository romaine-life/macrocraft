using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
/// <summary>Fight 8, Stop running: neither walking nor standing gets the squad home in time, but the two in turn do, and so does dealing with the captain first.</summary>
public class StopRunningTests(ITestOutputHelper log)
{
    const int Copies = 16;
    static Scenario S => Campaign.All.First(s => s.Id == "stop-running");
    static readonly Vector2 Home = S.Rally!.Value;
    int Won(string what, Func<ulong, World> play) { int n = Enumerable.Range(1, Copies).AsParallel().Count(i => play((ulong)i).Winner == 0); log.WriteLine($"{what}: {n} of {Copies}"); return n; }

    /// <summary>One attack order home and no hand on the keyboard after it.</summary>
    static World Send(Package? p, ulong seed) => Solutions.Run(S, seed, .4f, null, [new(0, 1, p, Home)]);

    [Fact] public void OnePackageAllTheWayHomeIsNotEnough()
    {
        foreach (var p in S.Given.Append(Packages.Kite()).Append(Packages.Press()).Append(Packages.FireAsYouGo())) Assert.True(Won(p.Name, i => Send(p, i)) <= 4, p.Name);
        Assert.Equal(0, Won("no package", i => Send(null, i)));
    }
    /// <summary>Whoever beats the pack where it stands finds the runners at the gate.</summary>
    [Fact] public void StandingFirstIsTooLate() => Assert.True(Won("stand, then go", i => Solutions.Run(S, i, .4f, null, [new(0, 1, Packages.HoldTheLine(), new(34, 23)), new(12, 1, Packages.KeepMoving(), Home)])) <= 4);

    [Fact] public void HoldingTheOtherPackageWhileTheHornIsUpBringsThemHome() => Assert.True(Won("worked answer", i => Solutions.Run(S, i, .4f, null, Solutions.For[S.Id])) >= 12);

    /// <summary>The horn is all there is to be afraid of: without it the walk home wins by itself. That is what the loss card says, too.</summary>
    [Fact] public void WithoutAFlagWalkingHomeIsRight()
    {
        // A copy, since every test shares the campaign's own.
        var s = new Scenario(); foreach (var f in typeof(Scenario).GetFields().Where(f => !f.IsStatic)) f.SetValue(s, f.GetValue(S)); s.Squads = S.Squads.Select(q => q with { Captain = Flag.None }).ToList();
        Assert.True(Won("no flag", i => Solutions.Run(s, i, .4f, null, [new(0, 1, Packages.KeepMoving(), Home)])) >= 14);
    }
    /// <summary>The other way: everybody at the man with the flag, and home once he is down.</summary>
    [Fact] public void ShootingTheCaptainFirstIsAnotherWay()
    {
        World Play(ulong seed)
        {
            var s = S; var w = s.Build(new Tuning(), seed, .4f, q => q.Team == 0 ? null : q.Package); int[] us = w.StartGroups[1].ToArray(); int down = -1;
            while (w.Winner < 0)
            {
                if (w.Tick == 12) { w.Issue(new(0, OrderKind.Idle, us, SetsPackage: true, Package: Packages.HoldTheLine())); w.Issue(new(0, OrderKind.AttackUnit, us, default, w.Units.First(u => u.IsCaptain).Id)); }
                if (down < 0 && w.Tick > 12 && !w.Units.Any(u => u.IsCaptain)) down = w.Tick;
                if (down >= 0 && w.Tick == down + 13) { w.Issue(new(0, OrderKind.Idle, us, SetsPackage: true, Package: Packages.KeepMoving())); w.Issue(new(0, OrderKind.Attack, us, Home)); }
                w.Step();
            }
            return w;
        }
        Assert.True(Won("captain first", Play) >= 10);
    }
    /// <summary>The first loss points at the horn, and only the lesson after the second one says what to press.</summary>
    [Fact] public void TheFirstLossOnlyNudges() { Assert.Contains("horn", S.Nudge); foreach (string word in new[] { "hold", "stand", "stop", "captain" }) Assert.DoesNotContain(word, S.Nudge); Assert.DoesNotMatch(@"\b[QW]\b", S.Nudge); }

    /// <summary>Whoever stands in for the player, in the lab and on the menu, brings a squad home that is caught far from its gate.</summary>
    [Fact] public void StandInsBringThemHome()
    {
        var s = S; var w = s.Build(new Tuning(), 1, 0, q => q.Team == 0 ? Packages.KeepMoving() : q.Package); var us = w.Units.Where(u => u.Team == 0).ToList();
        Assert.False(s.HasPost(us[0].Start)); Assert.True(s.HasPost(Home)); Assert.Equal(Home, s.CaughtOut(us[0].Start)); Assert.Null(s.CaughtOut(Home));
        Assert.True(w.MindPost(s, us, w.Units.Where(u => u.Team == 1))); float before = us.Average(u => Vector2.Distance(u.Pos, Home)); for (int i = 0; i < 120; i++) w.Step();
        Assert.True(us.Where(u => u.Alive).Average(u => Vector2.Distance(u.Pos, Home)) < before - 3);
    }
}
