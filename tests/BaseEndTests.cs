using System.Numerics; using Macrocraft.Sim; using Xunit;
/// <summary>A whole game has to come to an end, and everybody has to be told when it is time.</summary>
public class BaseEndTests
{
    static World Game(BuildPlan enemy) { var w = Skirmish.Make(enemy).Build(new Tuning(), 1); w.TimeLimit = 0; return w; }
    static void Run(World w, float secs) { float to = w.Time + secs; while (w.Time < to && w.Winner < 0) w.Step(); }
    static PlanWhen When(PlanCond c, float v = 0) => new(c, v);
    static BuildPlan Plan(params PlanLine[] l) => new() { Lines = l.ToList() };
    static List<Unit> Men(World w, int team, int many) => Enumerable.Range(0, many).Select(i => { var u = w.Spawn(UnitKind.Rifle, team, w.Bases[team].Front + new Vector2(i % 5, i / 5)); u.Squad = 1; return u; }).ToList();
    static void Empty(World w) { for (int i = 0; i < w.NodeLeft.Length; i++) w.NodeLeft[i] = 0; }

    [Fact] public void EveryEnemyGoesForItInTheEndWhateverItOpenedWith()
    {
        foreach (var l in Enum.GetValues<Level>()) foreach (var o in Enum.GetValues<Opening>()) { var p = Skirmish.Enemy(l, o); Assert.Contains(p.Lines, x => x.Do == PlanAct.AllOut && x.When.Any(w => w.Kind == PlanCond.After)); Assert.Contains(p.Lines, x => x.Do == PlanAct.AllOut && x.When.Any(w => w.Kind == PlanCond.Dry)); }
    }

    [Fact] public void OnceEverybodyGoesNobodyComesHome()
    {
        var w = Game(Plan(new(PlanAct.AllOut, When(PlanCond.After, 5)), new(PlanAct.BringHome, When(PlanCond.UnderAttack)) { Squad = 1 })); var men = Men(w, 1, 8); var late = Men(w, 1, 3); Run(w, 4); Assert.All(men, u => Assert.Null(u.Mission)); Assert.DoesNotContain(Finale.Everything, w.Finales());
        Run(w, 3); Assert.All(men.Concat(late), u => Assert.Equal(PlanAct.March, u.Mission)); Assert.Contains(Finale.Everything, w.Finales());
        // Somebody at their door changes nothing, and four new ones wait for the rest.
        var foe = w.Spawn(UnitKind.Rifle, 0, w.Bases[1].Home + new Vector2(-6, 3)); var fresh = Men(w, 1, 4); Run(w, 4); Assert.True(w.UnderAttack(1)); Assert.All(men.Where(u => u.Alive), u => Assert.Equal(PlanAct.March, u.Mission)); Assert.All(fresh.Where(u => u.Alive), u => Assert.Null(u.Mission));
        // Once most of them are dead, that is worth knowing.
        Assert.DoesNotContain(Finale.Broken, w.Finales()); foreach (var u in w.Units.Where(u => u.Mission != null).Skip(2)) u.Hp = 0; Run(w, 1); Assert.Contains(Finale.Broken, w.Finales());
    }

    [Fact] public void WithNothingLeftToMineOrToSpendTheWorkersGoTooAndTheGameEnds()
    {
        var w = Game(Plan(new PlanLine(PlanAct.AllOut, When(PlanCond.Dry, 5)))); w.SetPlan(0, Plan()); w.Minerals[0] = w.Minerals[1] = 0; foreach (var u in w.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Worker).Skip(1)) u.Hp = 0;
        Run(w, 5); Assert.DoesNotContain(w.Units, u => u.Team == 1 && u.Mission != null); Assert.False(w.LastMinerals(0)); Empty(w); Run(w, 5); Assert.Contains(Finale.TheirWorkers, w.Finales()); Assert.Contains(Finale.OursGone, w.Finales());
        Run(w, 600); Assert.Equal(1, w.Winner);
    }

    [Fact] public void WhenNobodyIsLeftOnEitherSideWhatStillStandsDecides()
    {
        var w = Game(Plan()); w.SetPlan(0, Plan()); w.Spawn(UnitKind.Tower, 0, w.Bases[0].Front); w.Spawn(UnitKind.Medic, 1, w.Bases[1].Front); w.Minerals[0] = w.Minerals[1] = 0; Run(w, 2); Assert.True(w.Winner < 0); foreach (var u in w.Units.Where(u => u.Kind == UnitKind.Worker)) u.Hp = 0; w.Minerals[0] = w.Minerals[1] = 0; Run(w, 3); Assert.Equal(0, w.Winner);
    }

    [Fact] public void AnEnemyWhoIsBeatenGivesUpAndNobodyElseDoes()
    {
        World Behind(int ours, int theirs, params PlanLine[] l) { var w = Game(Plan(l)); w.SetPlan(0, Plan()); Men(w, 0, ours); Men(w, 1, theirs); Run(w, 25); return w; }
        var w = Behind(40, 1, new PlanLine(PlanAct.GiveUp)); Assert.Equal(0, w.Winner); Assert.True(w.Bases[1].GaveUp); Assert.True(w.Has(UnitKind.Depot, 1));
        // Half as strong is no reason, nor is a plan without that line, and six workers against none is no army to give up to.
        Assert.Equal(-1, Behind(20, 14, new PlanLine(PlanAct.GiveUp)).Winner); Assert.Equal(-1, Behind(40, 1).Winner); var few = Game(Plan(new PlanLine(PlanAct.GiveUp))); few.Minerals[1] = 50; foreach (var u in few.Units.Where(u => u.Team == 1 && u.Kind == UnitKind.Worker)) u.Hp = 0; Run(few, 25); Assert.Equal(-1, few.Winner);
        foreach (var l in Enum.GetValues<Level>()) foreach (var o in Enum.GetValues<Opening>()) Assert.Single(Skirmish.Enemy(l, o).Lines, x => x.Do == PlanAct.GiveUp); Assert.All(Skirmish.ForPlayer(), p => Assert.DoesNotContain(p.Lines, x => x.Do == PlanAct.GiveUp));
    }

    [Fact] public void TheGameSaysWhatEachPlanDoesAboutBrawlersThisEarly()
    {
        var p = Skirmish.ForPlayer().ToDictionary(x => x.Name); Assert.Equal("Your plan answers with a tower, a barracks and rifles.", PlanText.Answer(p["Greedy"])); Assert.Equal("Your plan has a tower and soldiers coming.", PlanText.Answer(p["Steady"])); Assert.Equal("Your plan has soldiers coming.", PlanText.Answer(p["Rush"]));
        Assert.Null(PlanText.Answer(Plan(new PlanLine(PlanAct.Build) { Make = UnitKind.Depot, UpTo = 2 }, new PlanLine(PlanAct.Train) { Make = UnitKind.Rifle, UpTo = 9 })));
    }

    [Fact] public void TheGreedyPlanLooksAndIsReadyForARush()
    {
        foreach (var l in Enum.GetValues<Level>())
        {
            int Towers(Opening o) { var w = Game(Skirmish.Enemy(l, o)); w.SetPlan(0, Skirmish.ForPlayer().First(p => p.Name == "Greedy")); Run(w, 165); return w.Units.Count(u => u.Team == 0 && u.Kind == UnitKind.Tower); }
            Assert.True(Towers(Opening.Rush) > 0, $"no tower against a {l}'s rush"); Assert.True(Towers(Opening.Greedy) == 0, $"a tower against a greedy {l}");
        }
    }
}
