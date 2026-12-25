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

    /// <summary>Two keys and a pair of eyes: every half second each squad of rifles gets Hold the line if the nearest captain in sight carries a hound, and a Kite that backs off further if it is a ram. Everybody else keeps the usual package.</summary>
    static void ReadFlags(World w)
    {
        if (w.Tick % 15 != 2) return; var seen = w.SeenBy(0).Where(u => u.IsCaptain).ToList(); if (seen.Count == 0) return;
        foreach (var g in w.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Rifle).GroupBy(u => u.Tag))
        {
            var mid = g.Aggregate(System.Numerics.Vector2.Zero, (a, u) => a + u.Pos) / g.Count(); var c = seen.MinBy(u => System.Numerics.Vector2.Distance(u.Pos, mid))!; var p = c.Horn!.Flag == Flag.Hound ? Packages.HoldTheLine() : Packages.Kite(5.75f); if (c.Horn.Flag == Flag.Ram) p.Name = "Long kite";
            if (g.First().Package?.Name != p.Name) w.Issue(new(0, OrderKind.Idle, g.Select(u => u.Id).ToArray(), SetsPackage: true, Package: p));
        }
    }

    /// <summary>The first ten rounds, each under many draws of the flags, with an army that never lost anybody: how often does one package win, and how often does somebody who reads the flags?</summary>
    static void FlagTable(int start, int draws, float more)
    {
        var t = new Tuning(); t.EndlessStart *= more; t.EndlessMore *= more; t.EndlessFaster *= more; var clock = Stopwatch.StartNew(); Func<UnitKind, Package?> With(Package p) => k => k == UnitKind.Rifle ? p : Packages.Usual(k, false);
        var ways = new List<(string Name, Func<UnitKind, Package?> Pick, Action<World>? Eyes)> { ("Kite, whatever comes", With(Packages.Kite()), null), ("Hold the line, whatever comes", With(Packages.HoldTheLine()), null), ("reads the flags", With(Packages.Kite()), ReadFlags) };
        ways.AddRange(Champions.All.Take(4).Select((p, i) => ($"all-round package {i + 1}", (Func<UnitKind, Package?>)(_ => p), (Action<World>?)null)));
        var jobs = ways.SelectMany((w, i) => Enumerable.Range(1, 10).SelectMany(r => Enumerable.Range(1, draws).Select(d => (W: i, Round: r, Draw: d)))).ToList();
        var got = Runner.Map(jobs, j => { var run = EndlessRun.New(start, j.Draw); while (run.Round < j.Round) { run.Round++; run.Owed = true; run.Take(run.Round % 3, t); } return Runner.Alone(run.Fight(t), t, q => ways[j.W].Pick(q.Kind), (ulong)j.Draw, .3f, ways[j.W].Eyes).Win; });
        Console.WriteLine($"{EndlessRun.Starts[start].Name}: share of {draws} draws won in each round, with nobody lost before it, against {more:0.0#} times the enemies\n{"",-32}{string.Concat(Enumerable.Range(1, 10).Select(r => $"{r,5}"))}{"all",7}");
        for (int i = 0; i < ways.Count; i++) { var mine = jobs.Zip(got).Where(x => x.First.W == i).ToList(); Console.WriteLine($"{ways[i].Name,-32}{string.Concat(Enumerable.Range(1, 10).Select(r => $"{mine.Where(x => x.First.Round == r).Average(x => x.Second ? 100 : 0),5:0}"))}{mine.Average(x => x.Second ? 100 : 0),7:0}"); }
        Console.WriteLine($"{clock.Elapsed.TotalSeconds:0}s");
    }

    /// <summary>Whole runs, each with its own flags, and the same runs with every flag taken away: how many rounds does each way of playing beat?</summary>
    static void FlagRuns(int start, int runs, float money)
    {
        var t = new Tuning(); if (money > 0) t.EndlessStart = money; Console.WriteLine($"first round worth {t.EndlessStart:0}"); var clock = Stopwatch.StartNew(); Func<UnitKind, Package?> With(Package p) => k => k == UnitKind.Rifle ? p : Packages.Usual(k, false);
        var ways = new List<(string Name, Func<UnitKind, Package?> Pick, Action<World>? Eyes)> { ("Kite, whatever comes", With(Packages.Kite()), null), ("Long kite, whatever comes", With(Packages.Kite(5.75f)), null), ("Hold the line, whatever comes", With(Packages.HoldTheLine()), null), ("reads the flags", With(Packages.Kite()), ReadFlags) };
        ways.AddRange(Champions.All.Take(3).Select((p, i) => ($"all-round package {i + 1}", (Func<UnitKind, Package?>)(_ => p), (Action<World>?)null)));
        int One((int W, bool Flags, int Seed) j)
        {
            var run = EndlessRun.New(start, j.Seed); ulong n = (ulong)j.Seed * 100;
            while (!run.Over && run.Round <= 25)
            {
                var s = run.Fight(t); if (!j.Flags) for (int i = 0; i < s.Squads.Count; i++) s.Squads[i] = s.Squads[i] with { Captain = Flag.None, Band = 0 };
                World? end = null; run.Begin(); var o = Runner.Alone(s, t, q => ways[j.W].Pick(q.Kind), n++, .3f, w => { ways[j.W].Eyes?.Invoke(w); end = w; }); if (o.Win) { run.Win(end!); run.Take(run.Round % 3, t); }
            }
            return run.Beaten;
        }
        var jobs = ways.SelectMany((_, i) => new[] { true, false }.SelectMany(f => Enumerable.Range(1, runs).Select(s => (W: i, Flags: f, Seed: s)))).ToList(); var got = jobs.Zip(Runner.Map(jobs, One)).ToList();
        Console.WriteLine($"{EndlessRun.Starts[start].Name}: rounds beaten in a run of three tries, average of {runs} (fewest to most)\n{"",-32}{"with flags",18}{"without",18}");
        for (int i = 0; i < ways.Count; i++) { string Col(bool f) { var x = got.Where(g => g.First.W == i && g.First.Flags == f).Select(g => g.Second).ToList(); return $"{x.Average():0.0} ({x.Min()} to {x.Max()})"; } Console.WriteLine($"{ways[i].Name,-32}{Col(true),18}{Col(false),18}"); }
        Console.WriteLine($"{clock.Elapsed.TotalSeconds:0}s");
    }

    public static void Run(string[] args)
    {
        if (args.Contains("flagruns")) { FlagRuns(int.TryParse(args.FirstOrDefault(a => a.Length == 1 && char.IsDigit(a[0])), out int with) ? with : 0, 12, float.TryParse(args.FirstOrDefault(a => a.StartsWith('s'))?[1..], out float money) ? money : 0); return; }
        if (args.Contains("flags")) { FlagTable(int.TryParse(args.FirstOrDefault(a => a.Length == 1 && char.IsDigit(a[0])), out int army) ? army : 0, 12, float.TryParse(args.FirstOrDefault(a => a.StartsWith('x'))?[1..], out float more) ? more : 1); return; }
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
