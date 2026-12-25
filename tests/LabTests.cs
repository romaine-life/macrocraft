using System.Diagnostics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
public class LabTests(ITestOutputHelper log)
{
    static readonly Tuning T = new();
    public static IEnumerable<object[]> DrillIds => Drills.All.Select(d => new object[] { d.Id });
    static Batch Many(LabFight f, int n = 100) { var b = new Batch(f, T, n); b.Work.Wait(); return b; }

    [Theory, MemberData(nameof(DrillIds))] public void StarterFailsAndAnswerPasses(string id)
    {
        var d = Drills.All.First(x => x.Id == id); var bad = d.Fight(); var good = d.Fight(d.Answer); var b = Many(bad); var g = Many(good);
        log.WriteLine($"{d.Title}: starting package {b.PassRate:0%}, answer {g.PassRate:0%} of 100 varied runs");
        Assert.False(bad.Run(T).Passed, "the starting package already passes"); Assert.True(good.Run(T).Passed, "the answer does not pass");
        Assert.True(b.PassRate <= .5f, $"starting package passes {b.PassRate:0%}"); Assert.True(g.PassRate >= Drills.Sturdy, $"answer passes {g.PassRate:0%}");
    }

    [Fact] public void ALossCanBeOpenedAgainExactly()
    {
        var f = Drills.All.First(d => d.Id == "focus").Fight(); var b = Many(f); var loss = b.Failures[0]; var rec = new Recording();
        Assert.Equal(loss, f.Run(T, loss.Seed, rec)); Assert.Equal(1, rec.Frames[^1].Winner);
        int at = rec.TurningPoint(); Assert.InRange(at, 1, rec.Frames.Count - 2); Assert.Contains(rec.Frames[at].Units, u => u.Team == 0 && u.Rule >= 0);
    }

    [Fact] public void VariedRunsDiffer() { var b = Many(Drills.All[0].Fight(Drills.All[0].Answer), 20); Assert.True(b.Results.Select(r => r.Seconds).Distinct().Count() > 5); Assert.Equal(20, b.Results.Count); }

    [Fact] public void EditingDuringABatchDoesNotChangeIt()
    {
        var d = Drills.All[0]; var p = d.Answer.Clone(); var f = d.Fight(p); var b = new Batch(f, T); p.Attack.Clear(); b.Work.Wait(); Assert.Equal(Many(d.Fight(d.Answer)).Results, b.Results);
    }

    [Fact] public void ABatchCanBeStopped() { var b = new Batch(Drills.All[0].Fight(), T, 100000); b.Cancel(); Assert.ThrowsAny<Exception>(() => b.Work.Wait(5000)); Assert.False(b.Finished); }

    [Fact] public void EveryCampaignFightRunsInTheLab()
    {
        foreach (var s in Campaign.All) foreach (var o in Enum.GetValues<LabOrder>())
        { var f = new LabFight(s, null, o); for (int i = 0; i < f.Packages.Length; i++) if (s.Squads[i].Team == 0) f.Packages[i] = s.Given.FirstOrDefault(); var r = f.Run(T); Assert.True(r.Started > 0, s.Id); log.WriteLine($"{s.Title} {o}: {(r.Won ? "won" : "lost")} {r.Left}/{r.Started} in {r.Seconds:0}s"); }
    }

    [Fact] public void PackagesCanBeSwappedForOneSquadOnly()
    {
        var s = new Scenario { Squads = { new(0, UnitKind.Rifle, 4, 10, 10), new(0, UnitKind.Rifle, 4, 10, 10), new(1, UnitKind.Brawler, 2, 30, 10) } }; var f = new LabFight(s); f.Packages[1] = Packages.Kite();
        var w = f.Build(T); Assert.Equal(4, w.Units.Count(u => u.Package == f.Packages[1])); Assert.Equal(6, w.Units.Count(u => u.Package == null));
    }

    [Fact] public void EveryRulePieceCanBeChosen()
    {
        var cs = RuleGuide.Conditions.SelectMany(g => g.Pieces).Select(p => p.Kind).ToList(); var acts = RuleGuide.Aims.Concat(RuleGuide.Actions).SelectMany(g => g.Pieces).Select(p => p.Kind).ToList();
        Assert.Equal(Enum.GetValues<Cond>().Where(c => c != Cond.Always).Order(), cs.Order()); Assert.Equal(Enum.GetValues<Act>().Order(), acts.Order());
        foreach (var c in cs) Assert.DoesNotContain("{", RuleText.Describe(RuleGuide.New(c))); foreach (var a in acts) Assert.DoesNotContain("{", RuleText.DescribeAct(RuleGuide.New(a)));
        Assert.All(RuleGuide.Aims.SelectMany(g => g.Pieces), p => Assert.True(new Rule(p.Kind).IsAim)); Assert.All(RuleGuide.Actions.SelectMany(g => g.Pieces), p => Assert.False(new Rule(p.Kind).IsAim));
    }

    [Fact] public void RuleUseAddsUp()
    {
        var d = Drills.All[0]; var f = d.Fight(d.Answer); var rec = new Recording(); f.Run(T, 0, rec); var use = RuleUse.Of(rec, d.Answer);
        Assert.Equal(1, use.Where(x => !d.Answer[x.Key.Part][x.Key.Rule].IsAim).Sum(x => x.Value), .001f);
    }

    [Fact] public void AHundredFightsAreQuick() { var sw = Stopwatch.StartNew(); Many(Drills.All[0].Fight(Drills.All[0].Answer)); log.WriteLine($"100 fights in {sw.ElapsedMilliseconds} ms"); Assert.True(sw.ElapsedMilliseconds < 5000); }

    [Fact] public void AMatchupSurvivesSavingAndAlwaysEnds()
    {
        foreach (var g in Enum.GetValues<Ground>())
        {
            var m = Matchup.Default(); m.Ground = g; m.Ours.Add(new() { Kind = UnitKind.Lobber, Count = 3, Package = Packages.Bombard() }); m.TheirOrder = LabOrder.LeftAlone;
            var a = m.Build().Run(T); var b = Matchup.FromJson(m.ToJson()).Build().Run(T); Assert.Equal(a, b); Assert.Equal(11, a.Started); Assert.Equal(6, a.EnemyStarted);
        }
        Assert.Equal(8, Matchup.FromJson("not a matchup").Ours[0].Count);
    }

    [Fact] public void TheTurningPointComesBeforeTheEndAndWhileBothSidesFight()
    {
        foreach (var d in Drills.All) { var rec = new Recording(); d.Fight().Run(T, 0, rec); int at = rec.TurningPoint(); Assert.InRange(at, 1, rec.Frames.Count - 2); Assert.True(rec.Frames[at].Strength0 > 0 && rec.Frames[at].Strength1 > 0, d.Id); }
    }

    [Fact] public void SharedPathsDoNotChangeAResult()
    {
        // The same walled fight, alone and then after a hundred others have filled the shared paths.
        var m = Matchup.Default(); m.Ground = Ground.Choke; var f = m.Build(); var before = f.Run(T, 7); Many(f); Assert.Equal(before, f.Run(T, 7)); Assert.Equal(before, Many(f).Results.First(r => r.Seed == 7));
    }
}
