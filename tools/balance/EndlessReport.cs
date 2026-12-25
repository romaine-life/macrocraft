using System.Diagnostics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>How far simple ways of playing get in the endless mode. None of them steer, so a person who does should get further.</summary>
public static class EndlessReport
{
    /// <param name="offer">Which of the three groups always joins, or -1 to take turns.</param>
    static int Play(int start, Func<UnitKind, Package?> pick, int offer, Tuning t, bool tell, int most = 40)
    {
        var run = EndlessRun.New(start); ulong seed = 1;
        while (!run.Over && run.Round <= most)
        {
            var s = run.Fight(t); World? end = null; string army = Troop.List(run.Army); run.Begin(); var o = Runner.Alone(s, t, q => pick(q.Kind), seed++, seed > 2 ? .3f : 0, w => end = w);
            if (tell) Console.WriteLine($"  {s.Title,-32} {(o.Win ? "won " : "LOST")} {end!.Time,4:0}s  {run.Tries + (o.Win ? 1 : 0)} tries | {army}  against  {Troop.List(EndlessRounds.Enemies(s))}");
            if (o.Win) { run.Win(end!); run.Take(offer < 0 ? run.Round % 3 : offer, t); }
        }
        return run.Beaten;
    }

    /// <summary>
    /// A simulated person with the usual package for each kind on hand. The rounds are the same in every run, so they are given a little practice at each one first,
    /// and then have the tries the run has left. Nobody is as patient as this, but nobody's hands are as slow to learn either.
    /// </summary>
    static int Person(int start, int offer, Tuning t, bool tell, int most, int seed)
    {
        var run = EndlessRun.New(start); var r = new Random(seed); int fight = seed * 100000; var liked = new List<BotPlan>();
        while (!run.Over && run.Round <= most)
        {
            var kinds = run.Army.Select(a => a.Kind).ToList(); var usual = kinds.Select(k => Packages.Usual(k, false)).ToList(); var s = Runner.Offering(run.Fight(t), usual); var keys = Runner.Keys(s); int n = s.Given.Count;
            int Of(Package p) => s.Given.FindIndex(g => string.Join("|", Genes.Words(g, "")) == string.Join("|", Genes.Words(p, "")));
            var each = new Dictionary<int, PackageUse>(); foreach (var (k, p) in kinds.Zip(usual)) { each[HumanBot.KeyOf(EndlessRun.Number(k), k, false)] = new(Of(p)); each[HumanBot.KeyOf(EndlessRun.Number(k), k, true)] = new(Of(p)); }
            var own = new BotPlan { Use = each }; var plans = new List<BotPlan> { own, own with { Wait = true }, own with { Dodge = false }, own with { Wait = true, Dodge = false } }; for (int k = 0; k < 4; k++) { int which = k; plans.Add(new() { Use = keys.ToDictionary(x => x, _ => new PackageUse(which)) }); }
            plans.AddRange(liked); if (s.HasObjective) plans = plans.SelectMany(p => new[] { p with { Goal = true }, p }).ToList(); var worth = new Dictionary<BotPlan, (float Sum, int N)>(new ByRef());
            void Try(IReadOnlyList<BotPlan> ps, int times) { var jobs = ps.SelectMany(p => Enumerable.Range(0, times).Select(_ => (p, fight++))).ToList(); var got = Runner.Map(jobs, j => Runner.Bot(s, t, BotSkill.Good, j.p, j.Item2)); for (int i = 0; i < jobs.Count; i++) { var (sum, c) = worth.GetValueOrDefault(jobs[i].p); worth[jobs[i].p] = (sum + (got[i].Win ? 1 : 0) + got[i].Margin * .5f, c + 1); } }
            List<BotPlan> Best(int k) => worth.OrderByDescending(x => x.Value.Sum / x.Value.N).Take(k).Select(x => x.Key).ToList();
            Try(plans, 1); Try(Best(4).SelectMany(p => new[] { p.Mutate(r, keys, n), p.Mutate(r, keys, n) }).ToList(), 1); Try(Best(4), 3); var best = Best(1)[0]; liked = Best(2);
            string army = Troop.List(run.Army); run.Begin(); var w = HumanBot.Play(s, t, BotSkill.Good, best, fight++); bool win = w.Winner == 0;
            if (tell) Console.WriteLine($"  {s.Title,-32} {(win ? "won " : "LOST")} {w.Time,4:0}s  {run.Tries + (win ? 1 : 0)} tries | {army}  against  {Troop.List(EndlessRounds.Enemies(s))}");
            if (win) { run.Win(w); run.Take(offer < 0 ? run.Round % 3 : offer, t); }
        }
        return run.Beaten;
    }

    public static void Run(string[] args)
    {
        if (args.Contains("player"))
        {
            // One starting army per run of the tool, since a whole run takes a while: "endless player 0", 1 or 2.
            int s = int.TryParse(args.FirstOrDefault(a => a.Length == 1 && char.IsDigit(a[0])), out int x) ? x : 0; var c = Stopwatch.StartNew(); Console.WriteLine($"{EndlessRun.Starts[s].Name}, a simulated person who practises each round first"); int beaten = Person(s, -1, new Tuning(), true, 14, 1); Console.WriteLine($"  beat {beaten} rounds. {c.Elapsed.TotalSeconds:0}s"); return;
        }
        var t = new Tuning(); var clock = Stopwatch.StartNew(); var ways = new List<(string Name, Func<UnitKind, Package?> Pick)> { ("attack-move, no packages", _ => null), ("the usual package for each kind", k => Packages.Usual(k, false)) }; ways.AddRange(Champions.All.Select((p, i) => ($"all-round package {i + 1}", (Func<UnitKind, Package?>)(_ => p))));
        if (args.Contains("trace")) { for (int s = 0; s < 3; s++) { Console.WriteLine(EndlessRun.Starts[s].Name); Play(s, ways[args.Contains("plain") ? 0 : 1].Pick, -1, t, true); } return; }
        string[] offers = ["guns", "muscle", "odd", "turns"]; Console.WriteLine($"Rounds beaten in one run of three tries, nobody steering\n{"",-34}{string.Concat(EndlessRun.Starts.Select(s => $"{s.Name,-26}"))}\n{"always taking",-34}{string.Concat(Enumerable.Repeat(string.Concat(offers.Select(o => $"{o,-6}")) + "  ", 3))}");
        var jobs = ways.SelectMany((w, i) => Enumerable.Range(0, 12).Select(j => (W: i, Start: j / 4, Offer: j % 4 == 3 ? -1 : j % 4))).ToList(); var got = Runner.Map(jobs, j => Play(j.Start, ways[j.W].Pick, j.Offer, t, false));
        for (int i = 0; i < ways.Count; i++) Console.WriteLine($"{ways[i].Name,-34}{string.Concat(Enumerable.Range(0, 12).Select(j => $"{got[i * 12 + j],-6}{(j % 4 == 3 ? "  " : "")}"))}");
        Console.WriteLine($"{clock.Elapsed.TotalSeconds:0}s");
    }
}
