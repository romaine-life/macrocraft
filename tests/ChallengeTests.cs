using System.Numerics; using Macrocraft.Sim; using Xunit;
public class ChallengeTests
{
    public static IEnumerable<object[]> Ids => Challenges.All.Select(s => new object[] { s.Id });
    static Scenario Fight(string id) => Challenges.All.First(s => s.Id == id);

    [Theory, MemberData(nameof(Ids))] public void HasAWorkedAnswer(string id) => Assert.Equal(0, ChallengeSolutions.Run(Fight(id), ChallengeSolutions.For[id]).Winner);
    [Theory, MemberData(nameof(Ids))] public void IsLostWithoutThinking(string id) => Assert.Equal(1, ChallengeSolutions.Run(Fight(id), []).Winner);
    [Theory, MemberData(nameof(Ids))] public void SaysWhatItIsAbout(string id) { var s = Fight(id); Assert.All(new[] { s.Title, s.Brief, s.Hint, s.Lesson }, x => Assert.NotEmpty(x)); if (s.HasObjective || s.SurviveFor > 0) Assert.NotEmpty(s.Build(new Tuning()).GoalText()); Assert.True(s.Given.Count <= 4); }
    [Fact] public void NamesAreNotSharedWithTheCampaign() => Assert.Empty(Challenges.All.Select(s => s.Id).Intersect(Campaign.All.Select(s => s.Id)));

    static World Play(Scenario s) { var w = s.Build(new Tuning()); while (w.Winner < 0) w.Step(); return w; }
    static readonly Vector2[] Road = [new(20, 15), new(40, 15)];

    [Fact] public void ThePorterWalksHomeByItselfAndTakesNoOrders()
    {
        var s = new Scenario { BringHome = 1, Squads = { new(0, UnitKind.Worker, 1, 6, 15) { Porter = true, March = Road }, new(1, UnitKind.Rifle, 1, 44, 2) { Package = new() } } };
        var w = s.Build(new Tuning()); w.Issue(new(0, OrderKind.Move, [w.Units[0].Id], new(2, 2))); Assert.Contains("porter", w.GoalText()); while (w.Winner < 0) w.Step(); Assert.Equal(0, w.Winner); Assert.Equal(1, w.GotAway[0]);
    }
    [Fact] public void LosingThePorterLosesTheFight()
    {
        var w = Play(new Scenario { BringHome = 1, Squads = { new(0, UnitKind.Worker, 1, 6, 15) { Porter = true, March = Road }, new(0, UnitKind.Rifle, 5, 6, 28), new(1, UnitKind.Brawler, 6, 14, 15) { Attack = new(6, 15) } } });
        Assert.Equal(1, w.Winner); Assert.Contains(w.Units, u => u.Team == 0);
    }
    [Theory, InlineData(2, 1), InlineData(3, 0)] public void OnlySoManyMayGetPast(int spare, int winner)
    {
        var w = Play(new Scenario { LetPast = spare, Squads = { new(0, UnitKind.Rifle, 1, 4, 28), new(1, UnitKind.Runner, 3, 44, 5) { March = [new(20, 5), new(4, 5)] } } });
        Assert.Equal(winner, w.Winner);
    }
    [Fact] public void BurningTheTargetWinsWhoeverIsLeft()
    {
        Scenario Make(float limit) => new() { TimeLimit = limit, Squads = { new(0, UnitKind.Rifle, 12, 30, 15) { Attack = new(40, 15) }, new(1, UnitKind.Depot, 1, 40, 15) { Target = true }, new(1, UnitKind.Rifle, 1, 4, 2) { Package = new() } } };
        var w = Play(Make(60)); Assert.Equal(0, w.Winner); Assert.Contains(w.Units, u => u.Team == 1); Assert.Equal(1, Play(Make(4)).Winner);
    }

    // ---- a ring to hold

    static Scenario Ring(params Vector2[] spots) => new() { Spots = spots, SpotEvery = 5, SpotSize = 4, HoldFor = 8, TimeLimit = 20, Squads = { new(0, UnitKind.Rifle, 4, 10, 10) { Group = 1 }, new(1, UnitKind.Rifle, 1, 44, 30) { Package = new() } } };

    [Fact] public void StandingInTheRingWinsWithoutKillingAnyone()
    {
        var w = Play(Ring(new Vector2(10, 10))); Assert.Equal(0, w.Winner); Assert.Contains(w.Units, u => u.Team == 1); Assert.Equal(8, w.HeldSeconds, 1); Assert.Equal(8, w.Time, 1);
    }
    [Fact] public void TheRingMovesOnAndCountsOnlyWhereItIs()
    {
        var s = Ring(new Vector2(10, 10), new Vector2(40, 10)); Assert.Equal(new Vector2(10, 10), s.SpotAt(4.9f)); Assert.Equal(new Vector2(40, 10), s.SpotAt(5.1f)); Assert.Equal(new Vector2(10, 10), s.SpotAt(10.1f)); Assert.Equal(1, s.SpotMovesIn(4)!.Value, 3);
        // Standing still holds it every other five seconds: 5 by second 5, 8 by second 13.
        var w = Play(s); Assert.Equal(0, w.Winner); Assert.Equal(13, w.Time, 1);
    }
    [Fact] public void TheFightIsLostOnceThereIsNoTimeLeftToHoldIt()
    {
        var w = Play(Ring(new Vector2(40, 10))); Assert.Equal(1, w.Winner); Assert.Equal(12, w.Time, 1); Assert.Equal(0, w.HeldSeconds); Assert.Contains(w.Units, u => u.Team == 0);
    }
    [Fact] public void EnoughOfThoseStillAliveMustStandInTheRing()
    {
        var s = Ring(new Vector2(10, 10)); Assert.Equal(2, s.NeededInRing(4)); Assert.Equal(3, s.NeededInRing(5)); Assert.Equal(1, s.NeededInRing(1));
        var w = s.Build(new Tuning()); w.Issue(new(0, OrderKind.Move, w.StartGroups[1].Take(3).ToArray(), new(10, 28))); while (w.Time < 6) w.Step(); Assert.False(w.Held);
        w = s.Build(new Tuning()); w.Issue(new(0, OrderKind.Move, w.StartGroups[1].Take(2).ToArray(), new(10, 28))); while (w.Time < 6) w.Step(); Assert.True(w.Held);
    }
    [Fact] public void KillingEveryoneDoesNotHoldTheRing()
    {
        var s = Ring(new Vector2(40, 30)); s.TimeLimit = 60; s.HoldFor = 20; s.Squads[1] = new(1, UnitKind.Runner, 1, 14, 10) { Package = new() }; var w = s.Build(new Tuning()); while (w.Winner < 0 && w.Time < 30) w.Step();
        Assert.DoesNotContain(w.Units, u => u.Team == 1); Assert.Equal(-1, w.Winner); while (w.Winner < 0) w.Step(); Assert.Equal(1, w.Winner);
    }

    // ---- a gate to keep shut

    [Theory, InlineData(1, 1), InlineData(2, 0)] public void WhoeverReachesTheGateIsThrough(int spare, int winner)
    {
        var w = Play(new Scenario { Gates = [new(3, 14, 4, 4)], LetPast = spare, SurviveFor = 20, Squads = { new(0, UnitKind.Rifle, 1, 40, 2) { Package = new() }, new(1, UnitKind.Runner, 2, 30, 16) { Attack = new(5, 16) }, new(1, UnitKind.Rifle, 1, 44, 30) { Package = new() } } });
        Assert.Equal(winner, w.Winner); Assert.Equal(2, w.GotAway[1]);
    }

    // ---- one line for each

    [Fact] public void EveryGoalSaysWhatItIsAndHowItWent()
    {
        foreach (var s in Challenges.All.Where(s => s.HasObjective))
        {
            var w = s.Build(new Tuning()); Assert.InRange(w.GoalText().Length, 10, 95); var rec = new Recording(); rec.Add(w); while (w.Winner < 0) { w.Step(); rec.Add(w); }
            var story = Story.Of(rec, w.T, w.Winner, w.Protect); w.TellGoal(story); Assert.DoesNotContain(story.Lines, l => l.StartsWith("Time ran out with") && l.Contains("enem")); Assert.NotEmpty(story.Lines);
        }
    }

    static string Told(World w, Recording rec) { var s = Story.Of(rec, w.T, w.Winner, w.Protect); w.TellGoal(s); return s.Lines[0]; }
    static (World W, Recording Rec) Recorded(Scenario s) { var w = s.Build(new Tuning()); var rec = new Recording(); rec.Add(w); while (w.Winner < 0) { w.Step(); rec.Add(w); } return (w, rec); }
    [Fact] public void AnEscortWonByFightingSaysSo()
    {
        // Two brawlers against eight rifles, far from the end of the road: beaten long before the porter is there.
        Scenario Make(float limit, params Squad[] who) => new() { TimeLimit = limit, BringHome = 1, Squads = [new(0, UnitKind.Worker, 1, 6, 15) { Porter = true, March = [new(20, 15), new(90, 15)] }, .. who], Width = 100 };
        var (w, rec) = Recorded(Make(240, new(0, UnitKind.Rifle, 8, 9, 15), new(1, UnitKind.Brawler, 2, 24, 15) { Attack = new(6, 15) })); Assert.Equal(0, w.Winner); Assert.Equal(0, w.GotAway[0]); var porter = w.Units.First(u => u.Kind == UnitKind.Worker);
        string s = Told(w, rec); Assert.DoesNotContain("got there", s); Assert.Equal($"You beat them all with the porter still on its way. It had {MathF.Round(porter.HpShare * 100):0}% of its health left.", s);
        // Out of time is not killed.
        (w, rec) = Recorded(Make(5, new Squad(1, UnitKind.Rifle, 1, 90, 2) { Package = new() })); Assert.Equal(1, w.Winner); Assert.Contains(w.Units, u => u.Kind == UnitKind.Worker); s = Told(w, rec); Assert.DoesNotContain("killed", s); Assert.StartsWith("Time ran out with the porter ", s);
        (w, rec) = Recorded(Make(240, new Squad(1, UnitKind.Rifle, 6, 18, 15) { Package = new() })); Assert.Equal(1, w.Winner); Assert.StartsWith("The porter was killed ", Told(w, rec));
    }
    /// <summary>On screen the world goes on for a moment after the end. The goal line, and whatever is told later, keep to how it stood when the fight was decided.</summary>
    [Fact] public void TheGoalLineStopsWithTheFight()
    {
        var escape = new Scenario { LetPast = 0, Squads = { new(0, UnitKind.Rifle, 1, 4, 28), new(1, UnitKind.Worker, 1, 12, 5) { March = [new(4, 5)] }, new(1, UnitKind.Worker, 3, 16, 5) { March = [new(4, 5)] } } };
        var burn = new Scenario { TimeLimit = 18, Squads = { new(0, UnitKind.Rifle, 12, 32, 15) { Attack = new(40, 15) }, new(1, UnitKind.Depot, 1, 40, 15) { Target = true }, new(1, UnitKind.Rifle, 1, 4, 2) { Package = new() } } };
        foreach (var (s, winner, says) in new[] { (Ring(new Vector2(10, 10)), 0, "12 seconds to spare"), (Ring(new Vector2(40, 10)), 1, ""), (escape, 1, ""), (burn, 0, "") })
        {
            var (w, rec) = Recorded(s); Assert.Equal(winner, w.Winner); string line = w.GoalText(), told = Told(w, rec); float spare = w.SpareSeconds; bool risk = w.GoalAtRisk; Assert.Contains(says, line); Assert.Contains(says, told); Assert.False(winner == 0 && risk, line);
            for (int i = 0; i < 4 * World.Rate; i++) { w.Step(); Assert.Equal(line, w.GoalText()); Assert.Equal(risk, w.GoalAtRisk); } Assert.Equal(spare, w.SpareSeconds); Assert.Equal(told, Told(w, rec));
        }
    }

    [Fact] public void ASquadSentToOnePointSettlesThere()
    {
        for (int n = 2; n <= 12; n++)
        {
            var w = new Scenario { Squads = { new(0, UnitKind.Rifle, n, 6, 10) { Group = 1 }, new(1, UnitKind.Rifle, 1, 44, 30) { Package = new() } } }.Build(new Tuning(), 3, 2.5f); var ids = w.StartGroups[1].ToArray();
            foreach (int id in ids) w.Issue(new(0, OrderKind.Attack, [id], new(20, 10))); while (w.Time < 14) w.Step(); Assert.All(ids, id => Assert.Equal(OrderKind.Idle, w.Get(id)!.Order.Kind));
        }
    }
}
