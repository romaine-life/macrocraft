using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
/// <summary>The simulated player turns back on purpose: up to the edge of their reach, round, and again, and then in for good. That its hands stay human while it does so is checked with everything else in BotTests.</summary>
public class BotFeintTests(ITestOutputHelper log)
{
    static Scenario Fight(string id) => Campaign.All.First(s => s.Id == id);
    static readonly BotPlan Plain = new() { Step = StepWay.None, Dodge = false }, Sly = Plain with { Feints = 5, Dare = 2, Retreat = 2.5f };
    static World Play(Scenario s, BotPlan plan, int seed, Action<World>? each = null, BotSkill? hands = null)
    {
        var w = s.Build(new Tuning(), 1, 0, q => q.Team == 0 ? null : q.Package); var bot = new HumanBot(s, hands ?? BotSkill.Good, plan, seed); while (w.Winner < 0) { bot.Act(w); w.Step(); each?.Invoke(w); } return w;
    }

    /// <summary>Gunners who watch stop believing it, and it goes in while they rest. Without the trick it never sees their eyes shut.</summary>
    [Fact] public void PutsGunnersWhoWatchToRest()
    {
        foreach (var hands in BotSkill.All)
        {
            int fooled = 0; for (int seed = 1; seed <= 6; seed++) if (Fooled(seed)) fooled++; Assert.True(fooled >= 4, $"{hands.Name} fooled them {fooled} times in 6"); // Now and then the shells win.
            Play(Fight("habits"), Plain, 1, w => Assert.False(Rest(w)), hands);
            bool Fooled(int seed)
            {
                float shut = -1, near = -1; Play(Fight("habits"), Sly, seed, w => { if (shut < 0 && Rest(w)) shut = w.Time; if (shut > 0 && near < 0 && Rest(w) && w.Units.Any(u => u.Team == 0 && w.Units.Any(e => e.Team == 1 && World.Gap(u, e) < 5.5f))) near = w.Time; }, hands);
                log.WriteLine($"{hands.Name} {seed}: shut at {shut:0.0}, there at {near:0.0}"); return shut is > 3 and < 14 && near >= shut && near < shut + 6;
            }
        }
        static bool Rest(World w) => w.Units.Where(u => u.Team == 1).ToList() is { Count: > 0 } g && g.All(u => World.OffGuard(u) > 0);
    }

    /// <summary>Most enemies don't care. Then it has turned back for nothing, as often as its plan says and no more, and fights.</summary>
    [Fact] public void GoesInForGoodWhenNobodyIsFooled()
    {
        // Eight rifles against two of the guns that don't watch, so nothing but the plan ever sends them back.
        var s = new Scenario { Width = 50, Height = 32, ClearDay = true, Squads = { new(0, UnitKind.Rifle, 8, 14, 16) { Group = 1, PerRow = 4 }, new(1, UnitKind.Lobber, 2, 36, 16) { Package = Packages.Watcher(99) } } };
        foreach (int times in new[] { 1, 2, 4 })
        {
            var w = Play(s, Sly with { Feints = times }, 1); var orders = w.Log.Where(x => x.Cmd.Team == 0 && !x.Cmd.SetsPackage).ToList(); int back = 0; bool away = false;
            foreach (var (_, c) in orders) { bool now = c.Kind == OrderKind.Move && c.Point.X < 20; if (now && !away) back++; away = now; }
            Assert.Equal(times, back); Assert.Equal(OrderKind.Attack, orders[^1].Cmd.Kind); Assert.Equal(0, w.Winner);
        }
    }

    /// <summary>It is one more thing a plan may hold. A plan without it stays without it, whatever else changes, so nothing it could do before is lost.</summary>
    [Fact] public void OnlyAPlanThatHasTheTrickKeepsTryingItOut()
    {
        var r = new Random(1); var p = new BotPlan(); for (int i = 0; i < 300; i++) { p = p.Mutate(r, [101], 2); Assert.Equal(0, p.Feints); }
        var sly = p.Feigning(r); var seen = new HashSet<(int, float, float, int)>(); for (int i = 0; i < 300; i++) { sly = sly.Mutate(r, [101], 2); Assert.InRange(sly.Feints, 1, 6); seen.Add((sly.Feints, sly.Dare, sly.Retreat, sly.Again)); } Assert.True(seen.Count > 40);
        Assert.Contains("turns back up to", sly.Words([])); Assert.DoesNotContain("turns back", p.Words([]));
    }
}
