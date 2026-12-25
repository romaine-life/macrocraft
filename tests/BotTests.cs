using System.Numerics; using Macrocraft.Sim; using Xunit;
public class BotTests
{
    static Scenario Fight(string id) => Campaign.All.First(s => s.Id == id);
    public static IEnumerable<object[]> Skills => BotSkill.All.Select(k => new object[] { k.Name });
    static BotSkill Skill(string n) => BotSkill.All.First(k => k.Name == n);
    static readonly BotPlan Busy = new() { Step = StepWay.Back, Focus = FocusOn.Weakest };
    /// <summary>The same hands, but they turn back on purpose first, wherever they are.</summary>
    static readonly BotPlan Sly = Busy with { Feints = 3, Dare = 1, Retreat = 1.5f, Again = 2 };
    /// <summary>And in the better rhythm: attack again before the weapons are loaded.</summary>
    static readonly BotPlan Quick = Busy with { Stride = .15f, Linger = 0, Focus = FocusOn.Nearest };

    static IEnumerable<HumanBot> Plays(BotSkill k)
    {
        foreach (var s in Campaign.All) foreach (var (plan, seed) in new[] { (Busy, 1), (Busy, 2), (Sly, 1), (Quick, 1) }) { HumanBot.Play(s, new Tuning(), k, plan, seed, out var b); yield return b; }
    }

    [Theory, MemberData(nameof(Skills))] public void ActsOnlyOnWhatItSawAReactionTimeAgo(string name)
    {
        var k = Skill(name); int least = (int)MathF.Round((k.React - k.ReactSpread) * World.Rate);
        foreach (var b in Plays(k)) Assert.All(b.Deeds.Where(d => d.InfoTick > 0), d => Assert.True(d.Tick - d.InfoTick >= least));
    }

    [Theory, MemberData(nameof(Skills))] public void NeverFasterThanItsHands(string name)
    {
        var k = Skill(name); int window = 10 * World.Rate; float cap = k.Apm / 6 + HumanBot.Burst + .01f;
        foreach (var b in Plays(k))
        {
            var d = b.Deeds.Where(x => !x.BeforeStart).ToList(); Assert.NotEmpty(d);
            for (int i = 0, j = 0, sum = 0; i < d.Count; i++) { sum += d[i].Cost; while (d[i].Tick - d[j].Tick >= window) sum -= d[j++].Cost; Assert.True(sum <= cap, $"{sum} actions in ten seconds"); }
        }
    }

    [Theory, MemberData(nameof(Skills))] public void OnlyOrdersSquadsItIsLookingAt(string name)
    {
        foreach (var b in Plays(Skill(name))) Assert.All(b.Deeds, d => Assert.True(Vector2.Distance(d.Focus, d.SquadAt) <= HumanBot.Screen));
    }

    [Fact] public void LookingAwayTakesTimeAndBothFrontsGetVisited()
    {
        HumanBot.Play(Fight("two-fronts"), new Tuning(), BotSkill.Good, Busy, 1, out var b); var d = b.Deeds.Where(x => !x.BeforeStart).ToList(); int moves = 0;
        for (int i = 1; i < d.Count; i++) if (d[i].Focus != d[i - 1].Focus) { moves++; Assert.True(d[i].Tick - d[i - 1].Tick >= 12, "looked, took it in and acted in under 0.4 s"); }
        Assert.True(moves > 0);
    }

    [Fact] public void DoesNotReactToAnEnemyBeforeItCouldHaveSeenIt()
    {
        // The second fight is the same until an extra wave appears; the hands must match for a reaction time after that.
        Scenario Make(bool extra) { var s = new Scenario { Squads = { new(0, UnitKind.Rifle, 6, 14, 15) { Group = 1 }, new(1, UnitKind.Brawler, 3, 38, 15) { Attack = new(12, 15) } } }; s.Squads.Add(new(1, UnitKind.Brawler, 5, 16, 22) { At = extra ? 6 : 60 }); return s; }
        List<(int, OrderKind, Vector2)> Log(bool extra) { var w = HumanBot.Play(Make(extra), new Tuning(), BotSkill.Good, new(), 3); return w.Log.Where(x => x.Cmd.Team == 0 && x.Tick < 6 * World.Rate + 6).Select(x => (x.Tick, x.Cmd.Kind, x.Cmd.Point)).ToList(); }
        Assert.Equal(Log(false), Log(true));
    }

    [Fact] public void SameSeedSameHands()
    {
        foreach (var s in Campaign.All)
        {
            var a = HumanBot.Play(s, new Tuning(), BotSkill.Good, Busy, 7); var b = HumanBot.Play(s, new Tuning(), BotSkill.Good, Busy, 7);
            Assert.Equal(a.Tick, b.Tick); Assert.Equal(a.Log.Count, b.Log.Count); Assert.Equal(a.Units.Select(u => (u.Id, u.Pos, u.Hp)), b.Units.Select(u => (u.Id, u.Pos, u.Hp)));
        }
    }

    [Fact] public void OrdersGoToWholeSquads()
    {
        foreach (var s in Campaign.All)
        {
            var w = HumanBot.Play(s, new Tuning(), BotSkill.Expert, Busy, 2);
            foreach (var (_, c) in w.Log.Where(x => x.Cmd.Team == 0)) Assert.Single(c.Units.Select(id => w.GetAny(id)!).Select(u => (u.Tag, u.Kind)).Distinct());
        }
    }

    [Fact] public void SkilledHandsBeatPlainAttackMove()
    {
        // The bot must be a fair opponent, not a strawman: eight rifles against five brawlers lose on attack-move and win on good micro.
        var s = new Scenario { Width = 44, Height = 30, Squads = { new(0, UnitKind.Rifle, 8, 14, 15) { Group = 1 }, new(1, UnitKind.Brawler, 5, 37, 15) { Attack = new(12, 15), Delay = 2 } } };
        var plain = s.Build(new Tuning()); plain.Issue(new(0, OrderKind.Attack, plain.StartGroups[1].ToArray(), new(37, 15))); while (plain.Winner < 0) plain.Step();
        Assert.Equal(1, plain.Winner);
        Assert.True(Enumerable.Range(1, 20).Count(i => HumanBot.Play(s, new Tuning(), BotSkill.Good, new() { Focus = FocusOn.Weakest }, i).Winner == 0) >= 14);
    }

    [Fact] public void StandsItsGroundWhenItMeansTo()
    {
        // A player who has decided to stand and shoot never walks away, not even from an enemy that is touching the squad.
        // Nor does a captain's flag change their mind: whoever reads it steps toward a hound.
        var stand = new BotPlan { Step = StepWay.None, Room = 0, Dodge = false, Swing = false, ReadsFlags = false };
        foreach (var id in new[] { "overrun", "stop-running", "two-fronts" })
        {
            var w = HumanBot.Play(Fight(id), new Tuning(), BotSkill.Good, stand, 1);
            Assert.DoesNotContain(w.Log, x => x.Cmd.Team == 0 && x.Cmd.Kind == OrderKind.Move);
        }
    }
}
