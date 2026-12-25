using Macrocraft.Sim; using Xunit;
/// <summary>The short war: its bookkeeping, that every fight is even, and that nothing in it reads what only a person may read.</summary>
public class ShortWarTests
{
    static readonly Tuning T = new();
    public static IEnumerable<object[]> Armies => Enumerable.Range(0, ShortWar.Starts.Length).Select(i => new object[] { i });
    static Recording Empty => new();
    static Recording Played(ShortWar w) { var rec = new Recording(); var x = w.Fight(T).Build(T, 1, 0, q => q.Team == 0 ? w.Key(0) : q.Package); foreach (var g in x.Units.Where(u => u.Team == 0).GroupBy(u => u.Kind).ToList()) x.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), new(x.Map.Width - 10, x.Map.Height / 2))); while (x.Winner < 0) { x.Step(); rec.Add(x); } return rec; }
    /// <summary>A war in which the first rule on offer is always taken, wherever there is room.</summary>
    static ShortWar At(int start, int round) { var w = ShortWar.New(start); while (w.Round < round) { w.Win(Empty); var s = w.Spoils(); if (s.Count == 0) w.Leave(); else w.Take(s[0], w.Room(0) ? 0 : 1, 0); } return w; }

    [Theory, MemberData(nameof(Armies))]
    public void BothSidesBringTheSameArmyToTheSamePlaces(int start)
    {
        for (int r = 0; r < ShortWar.Fights; r++)
        {
            var w = At(start, r); var s = w.Fight(T); var a = s.Build(T); var b = w.Fight(T).Build(T);
            Assert.Equal(a.Units.Where(u => u.Team == 0).GroupBy(u => u.Kind).OrderBy(g => g.Key).Select(g => (g.Key, g.Count())), a.Units.Where(u => u.Team == 1).GroupBy(u => u.Kind).OrderBy(g => g.Key).Select(g => (g.Key, g.Count())));
            foreach (var u in a.Units.Where(u => u.Team == 0)) Assert.Contains(a.Units, e => e.Team == 1 && e.Kind == u.Kind && Math.Abs(e.Pos.X - (s.Width - u.Pos.X)) < .01f && Math.Abs(e.Pos.Y - u.Pos.Y) < .01f);
            // Asked for twice, it is the same fight.
            Assert.Equal(a.Units.Select(u => (u.Kind, u.Team, u.Pos)), b.Units.Select(u => (u.Kind, u.Team, u.Pos))); Assert.All(s.Squads.Where(q => q.Team == 0), q => { Assert.Null(q.Package); Assert.Equal(Flag.None, q.Captain); }); Assert.All(s.Squads.Where(q => q.Team == 1), q => Assert.NotNull(q.Package));
        }
    }

    [Theory, MemberData(nameof(Armies))]
    public void EveryRuleInEveryPackageIsReached(int start)
    {
        for (int r = 0; r < ShortWar.Fights; r++) foreach (var p in At(start, r).Packs(r).Values.Append(At(start, r).Key(0)).Append(At(start, r).Key(1))) for (int i = 0; i < p.Attack.Count; i++) Assert.True(RuleText.Reached(p.Attack, i), $"fight {r + 1}, {p.Name}: {RuleText.Describe(p.Attack, i)}");
    }

    [Theory, MemberData(nameof(Armies))]
    public void ThereIsSomethingToTakeAfterEveryWin(int start)
    {
        var w = ShortWar.New(start);
        for (int r = 0; r < ShortWar.Fights - 1; r++) { Assert.Empty(w.Spoils()); w.Win(Empty); Assert.True(w.Owed); var s = w.Spoils(); Assert.NotEmpty(s); w.Take(s[0], r % 2, 0); Assert.False(w.Owed); Assert.Equal(r + 1, w.Round); Assert.InRange(w.First.Count, 1, ShortWar.Places); Assert.InRange(w.Second.Count, 0, ShortWar.Places); }
        w.Win(Empty); Assert.True(w.Over && w.Won); Assert.Empty(w.Spoils());
    }

    [Fact]
    public void AFullKeyLosesTheRuleThatIsNamed()
    {
        var w = ShortWar.New(0); w.First.Clear(); w.First.AddRange(WarRules.Sort([new(Act.AimWeakest), new(Act.Chase, new Condition(Cond.Reloading)) { Value = 1.5f }, new(Act.Dodge, new Condition(Cond.ShellComing))])); Assert.False(w.Room(0));
        w.Win(Empty); var take = new Rule(Act.BackAway, new Condition(Cond.HealthBelow, 45)) { Value = 6 }; string out1 = RuleText.Describe(w.First[1]); var tried = w.With(0, take, 1); Assert.Equal(3, w.First.Count); w.Take(take, 0, 1);
        Assert.Equal(3, w.First.Count); Assert.DoesNotContain(w.First, r => RuleText.Describe(r) == out1); Assert.Equal(tried.ToJson(), w.Key(0).ToJson());
    }

    [Fact]
    public void TwoThingsToDoAtTheSameMomentDoNotShareAKey()
    {
        // The line owns "back away while reloading". Stepping closer while reloading takes its place on that key even though two are free, and stands beside it on the other.
        var w = ShortWar.New(0); w.Win(Empty); var step = w.Spoils().First(r => r.Do == Act.Chase); Assert.True(w.Room(0)); Assert.Equal(0, w.Clash(0, step)); Assert.Equal(-1, w.Clash(1, step)); Assert.DoesNotContain(w.With(0, step).Attack, r => r.Do == Act.BackAway);
        w.Take(step, 1); Assert.Contains(w.First, r => r.Do == Act.BackAway); Assert.Contains(w.Second, r => r.Do == Act.Chase);
    }

    [Fact]
    public void TheThirdLossEndsTheWarAndLeavesOneOfTheirRules()
    {
        var w = ShortWar.New(1); var s = w.Fight(T); w.Lose(Empty); w.Lose(Empty); Assert.False(w.Over); Assert.Equal(0, w.Round); Assert.Equal(s.Squads.Select(q => (q.Kind, q.Count, q.X, q.Y)), w.Fight(T).Squads.Select(q => (q.Kind, q.Count, q.X, q.Y)));
        w.Lose(Empty); Assert.True(w.Over); Assert.False(w.Won); Assert.NotNull(w.Gift); Assert.Contains(w.Packs(0).Values.SelectMany(p => p.Attack.Concat(p.Reflexes)), r => WarRules.Same(r, w.Gift!)); var next = ShortWar.New(1, 0, w.Gift); Assert.Contains(next.Second, r => WarRules.Same(r, w.Gift!));
    }

    [Fact]
    public void ASavedWarComesBackAsItWas()
    {
        var w = At(2, 4); w.Lose(Played(w)); var back = ShortWar.FromJson(w.ToJson(), out string trouble)!; Assert.Equal("", trouble); Assert.Equal(w.ToJson(), back.ToJson()); Assert.Equal(w.Seen, back.Seen); Assert.Equal(w.Key(0).ToJson(), back.Key(0).ToJson());
    }

    [Theory, InlineData("{"), InlineData("[]"), InlineData("{\"Start\":9}"), InlineData("{\"Round\":-1}"), InlineData("{\"First\":null}"), InlineData("{\"First\":[{\"Do\":\"Fly\"}]}"), InlineData("{\"First\":[{\"When\":null}]}")]
    public void ABrokenSaveBeginsANewWarAndSaysSo(string text) { var w = ShortWar.FromJson(text, out string trouble); Assert.NotNull(w); Assert.True(w!.Sound); Assert.Equal(0, w.Round); Assert.NotEqual("", trouble); }
    [Fact] public void NoSaveIsNoWar() { Assert.Null(ShortWar.FromJson("", out string trouble)); Assert.Equal("", trouble); }

    [Fact]
    public void TheLastOneKnowsOnlyWhatWasShown()
    {
        var w = At(0, 0); Assert.Empty(w.Seen); w.Win(Played(w)); Assert.NotEmpty(w.Seen); Assert.Equal("", w.Changed); w.Leave(); while (w.Round < ShortWar.Fights - 1) { w.Win(Empty); w.Leave(); } Assert.NotEqual("", w.Changed);
        // Rules on a key that was never pressed are news to them.
        var other = ShortWar.FromJson(w.ToJson(), out _)!; other.Second.Clear(); other.Second.Add(new(Act.AimWeakest)); Assert.Equal(w.Changed, other.Changed); Assert.Equal(w.Packs(6).Select(x => x.Value.ToJson()), other.Packs(6).Select(x => x.Value.ToJson()));
    }
}
