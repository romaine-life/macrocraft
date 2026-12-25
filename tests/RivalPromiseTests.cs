using Macrocraft.Sim; using System.Numerics; using Xunit; using Xunit.Abstractions;
/// <summary>What a match against a rival promises: that it can always be played on, that the right side gets the round, and that they learn only from what they saw.</summary>
public class RivalPromiseTests(ITestOutputHelper log)
{
    static readonly Tuning T = new(); static RivalPromiseTests() => SideWork.Threads = Math.Max(1, Environment.ProcessorCount); static Rule R(Act a, params Condition[] when) => new(a, when);
    /// <summary>A match with a certain army on the table, and nothing learned or tried out yet.</summary>
    static RivalMatch At(string who, int army) { var m = RivalMatch.Start(who, 1, T); while (m.Played < army * m.StageRounds) m.Finish(-1, new()); return m; }

    /// <summary>Before the first round they think about the round before it, which there never was. With new units every round that used to be army number -1.</summary>
    [Fact] public void NewUnitsEveryRoundIsASettingLikeAnyOther()
    {
        foreach (var who in Rivals.All) foreach (int every in new[] { 1, 2, 9 })
        {
            var m = RivalMatch.FromJson(RivalMatch.Start(who.Id, 1, new Tuning { RivalStage = every }).ToJson())!; Assert.True(m.Pondering); Assert.Equal(who.Stages[0].Army.Select(a => a.Kind), m.NewAt(0));
            for (int i = 0; i < 4; i++) { _ = new RivalMind(m, T); Assert.Equal(who.Stages[Math.Min(i / every, 2)], m.StageAt(m.Played)); m.Finish(-1, new()); }
        }
    }

    /// <summary>A medic can't win a fight, however healthy it is and however little is left of the other side.</summary>
    [Fact] public void ARoundNeverGoesToASideWithOnlyAMedicLeft()
    {
        foreach (int side in new[] { 0, 1 })
        {
            var w = At("fen", 2).Scenario().Build(T); var medic = w.Units.First(u => u.Team == side && u.Kind == UnitKind.Medic); var foe = w.Units.First(u => u.Team != side && u.Kind == UnitKind.Rifle); foe.Hp *= .1f; w.Units.RemoveAll(u => u != medic && u != foe);
            Assert.Equal(1 - side, RivalFight.Judge(w)); Assert.False(RivalFight.BothStand(w)); w.Units.Remove(foe); Assert.Equal(-1, RivalFight.Judge(w)); Assert.False(RivalFight.BothStand(w));
        }
        Assert.True(RivalFight.BothStand(At("fen", 2).Scenario().Build(T)));
    }

    /// <summary>The stand-in for a strong player gets more health. That must not look like a stronger army to a rule that asks who is stronger, because in a real round it won't.</summary>
    [Fact] public void ExtraHealthInPracticeSetsOffNoRuleAboutStrength()
    {
        var m = At("rusk", 0); var careful = new Package { Name = "Careful", Attack = [new Rule(Act.BackAway, new Condition(Cond.TheyOutnumber, 1.5f)) { Value = 9 }, R(Act.AimNearest), R(Act.Shoot)] }; careful.LeftAlone = careful.Attack.Select(r => r.Clone()).ToList();
        foreach (float tough in new[] { .6f, 1, 1.6f, 2.4f })
        {
            var rec = new Recording(); RivalFight.Play(m.Scenario(), T, RivalMatch.First, _ => careful, 3, tough: tough, rec: rec); int hurt = rec.Frames.FindIndex(f => f.Units.Any(u => u.Hp < u.MaxHp)); Assert.True(hurt > 0); var you = rec.Frames[0].Units.First(u => u.Team == 0);
            Assert.Equal(T[UnitKind.Rifle].Hp * tough, you.Hp, .01f); Assert.Equal(you.Hp, you.MaxHp, .01f); Assert.DoesNotContain(rec.Frames.Take(hurt), f => f.Units.Any(u => u.Team == 1 && u.Rule == 0));
        }
    }
}
