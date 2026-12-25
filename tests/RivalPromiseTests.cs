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
}
