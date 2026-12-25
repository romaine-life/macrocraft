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

    /// <summary>Two rounds that look alike to the rival: two rifles walk out, and the other six are somewhere they can't see. Wherever that is, it makes no difference to what the rival thinks.</summary>
    [Fact] public void WhatTheyNeverSawTeachesThemNothing()
    {
        var saw = new List<Habit>(); foreach (var to in new Vector2?[] { null, new(2, 2) })
        {
            var s = At("rusk", 0).Scenario(); var w = s.Build(T, 1, 0, q => RivalMatch.First(q.Kind)); var mine = w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(); var away = mine.Skip(2).ToArray(); var them = new RivalLeader(1, s); var eyes = new Spectator(0, T); eyes.See(Glimpse.Of(w));
            w.Issue(new(0, OrderKind.Attack, mine.Take(2).ToArray(), new(s.Width * .7f, s.Height / 2))); w.Issue(to is { } p ? new(0, OrderKind.Move, away, p) : new(0, OrderKind.Hold, away));
            int seen = 0; while (w.Winner < 0 && !w.SeenBy(1).Any(u => away.Contains(u.Id))) { them.Act(w); w.Step(); if (w.SeenBy(1).Any(u => away.Contains(u.Id))) break; eyes.See(Glimpse.Of(w)); seen = Math.Max(seen, w.SeenBy(1).Count); } Assert.Equal(2, seen); saw.Add(eyes.Habits()[UnitKind.Rifle]);
        }
        log.WriteLine($"came {saw[0].Came:0.00} and {saw[1].Came:0.00}, shots {saw[0].Shots} and {saw[1].Shots}"); Assert.True(saw[0].Shots > 0); Assert.InRange(saw[0].Came, .35f, 1); Assert.Equal(saw[0].Came, saw[1].Came, .02f);
    }

    /// <summary>When nobody changes anything the next round is still another fight, while the same round is always the same one, also in a match that has been put away and picked up again.</summary>
    [Fact] public void TheNextRoundIsNeverTheSameFightAgain()
    {
        foreach (var who in Rivals.All)
        {
            var m = At(who.Id, 2); foreach (var u in m.StageAt(m.Played).Army) m.Theirs[u.Kind] = RivalMatch.First(u.Kind); string End(RivalMatch x, int round) { var rec = new Recording(); RivalFight.Play(x.ScenarioAt(round), T, RivalMatch.First, x.Theirs.GetValueOrDefault, 0, rec: rec); var f = rec.Frames[^1]; return $"{rec.Frames.Count} frames, {string.Join(" ", f.Units.Select(u => $"{u.Id}:{u.Hp}"))}"; }
            var ends = Enumerable.Range(m.Played, 3).Select(r => End(m, r)).ToList(); Assert.Equal(3, ends.Distinct().Count()); Assert.Equal(ends[1], End(RivalMatch.FromJson(m.ToJson())!, m.Played + 1));
            for (int r = 0; r < 9; r++) { var w = m.ScenarioAt(r).Build(T); foreach (var a in w.Units) foreach (var b in w.Units) if (a.Id < b.Id) Assert.True(Vector2.Distance(a.Pos, b.Pos) > a.S.Radius + b.S.Radius, $"{who.Name}, round {r + 1}: two units stand in each other"); }
        }
    }

    /// <summary>The page that edits packages makes a copy of one that comes with the game, and the player may give any of their own another name. A squad keeps its package through both.</summary>
    [Fact] public void ASquadKeepsItsPackageUnderAnotherName()
    {
        var m = At("fen", 2); m.Yours[UnitKind.Rifle] = m.Yours[UnitKind.Medic] = "Kite"; m.Yours[UnitKind.Lobber] = "Press"; Assert.True(m.Renamed("Kite", "My kite")); Assert.Equal("My kite", m.Yours[UnitKind.Rifle]); Assert.Equal("My kite", m.Yours[UnitKind.Medic]); Assert.Equal("Press", m.Yours[UnitKind.Lobber]); Assert.False(m.Renamed("Kite", "Another"));
    }

    /// <summary>Nobody has to beat them all in a round: when the time is up, whoever has more left takes it. And a rival who gives up stops the clock, which is not the time running out.</summary>
    [Fact] public void TheBarNeverAsksForMoreThanARoundTakes()
    {
        var w = At("rusk", 0).Scenario().Build(T); w.TimeLimit = w.Time + 5; while (w.Winner < 0) { Assert.Equal("", w.GoalText()); w.Step(); } Assert.Equal("", w.GoalText());
    }
}
