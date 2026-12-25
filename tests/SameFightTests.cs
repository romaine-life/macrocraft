using System.Numerics; using System.Runtime.CompilerServices; using System.Text.RegularExpressions; using Macrocraft.Sim; using Xunit;

/// <summary>A fight comes out the same however it is worked out: with quick measuring or a plain sum, played on or copied half way, on this PC or another.</summary>
public class SameFightTests
{
    static int Bits(float f) => BitConverter.SingleToInt32Bits(f);
    static string State(World w) => string.Join("\n", w.Units.Select(u => $"{u.Id} {u.Kind} {Bits(u.Pos.X)} {Bits(u.Pos.Y)} {Bits(u.Hp)} {Bits(u.Facing)} {u.Phase} {u.Order.Kind} {u.Target} {u.RulePart} {u.RuleIndex} {u.AimIndex}"));
    static World Two(Package p)
    {
        var s = new Scenario { Width = 40, Height = 24, TimeLimit = 60 }; foreach (int team in new[] { 0, 1 }) foreach (var (k, y) in new[] { (UnitKind.Rifle, 8), (UnitKind.Brawler, 12), (UnitKind.Lobber, 16) }) s.Squads.Add(new(team, k, 5, team == 0 ? 10 : 30, y) { Package = p, Attack = team == 1 ? new(8, 12) : null });
        return s.Build(new Tuning(), 3);
    }

    [Theory, InlineData(1e14f), InlineData(2e15f), InlineData(float.MaxValue), InlineData(float.PositiveInfinity)]
    public void ADistanceWithoutEndMeansEverybody(float far)
    {
        static Package P(float d) => new()
        {
            Attack = { new(Act.AimCrowd) { Value = d }, new(Act.BackAway, new Condition(Cond.AlliesNear, 4, null, d), new Condition(Cond.Reloading)) { Value = 3 }, new(Act.Regroup, new Condition(Cond.TheyOutnumber, 2, null, d)), new(Act.Spread, new Condition(Cond.TargetCrowd, 9, null, d)) { Value = d }, new(Act.Shoot) },
        };
        var a = Two(P(500)); var b = Two(P(far)); while (a.Winner < 0) { a.Step(); b.Step(); Assert.Equal(State(a), State(b)); } Assert.True(a.Tick > 200);
    }

    [Fact] public void ACopyGoesOnWithTheRuleItsUnitsWereKeepingUp()
    {
        var p = new Package { Attack = { new(Act.AimNearest), new(Act.BackAway, new Condition(Cond.HealthBelow, 80)) { Value = 9, For = 4 }, new(Act.Shoot) } }; var w = Two(p); int copies = 0;
        while (w.Winner < 0)
        {
            w.Step(); if (w.Tick % 20 != 0 || w.Units.All(u => u.Keep.Rule == null)) continue; var on = w.Fork(); var one = w.Fork(); copies++; Assert.Equal(w.Units.Count(u => u.Keep.Rule != null), one.Units.Count(u => u.Keep.Rule != null));
            for (int i = 0; i < 45; i++) { on.Step(); one.Step(); if (i < 15) { w.Step(); Assert.Equal(State(w), State(on)); } Assert.Equal(State(on), State(one)); }
        }
        Assert.True(copies > 4);
    }

    /// <summary>Ready-made sums that round once or twice, whichever the processor likes. See sim/Exact.cs, which has one that does not.</summary>
    [Fact] public void NoRuleUsesASumThatGoesByTheProcessor() => Look();
    static void Look([CallerFilePath] string here = "")
    {
        var sim = Path.Combine(Path.GetDirectoryName(here)!, "..", "sim"); var bad = Directory.GetFiles(sim, "*.cs").Where(f => Path.GetFileName(f) != "Exact.cs").SelectMany(f => File.ReadLines(f).Select((l, i) => (l, At: $"{Path.GetFileName(f)}:{i + 1}")))
            .Where(x => Regex.IsMatch(x.l, @"\b(Vector\w*(<\w+>)?|float|double|MathF?|Matrix\w+|Quaternion)\.(Lerp|Transform|\w*Estimate)\(")).Select(x => x.At).ToList(); Assert.Empty(bad);
    }

    /// <summary>"The fight you played, with the same orders at the same moments": that goes for a matchup of your own as well, and for the round of a match fought again for practice.</summary>
    [Theory, InlineData(0ul), InlineData(5ul)] public void TheLabPlaysYourOwnFightFromWhereItStarted(ulong varied)
    {
        var t = new Tuning(); var s = Matchup.Default().Build().Scenario; s.Varied = varied; var w = s.Build(t); while (w.Tick < 20) w.Step(); w.Issue(new(0, OrderKind.Attack, w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(), new(35, 16))); while (w.Winner < 0) w.Step();
        var run = new LabRun(LabFight.AsPlayed(s, w.Log.ToArray(), w.Tick, t), t, 0); while (!run.Over && run.W.Tick < w.Tick) run.Step(); Assert.Equal(State(w), State(run.W));
    }
}
