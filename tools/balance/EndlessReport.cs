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

    public static void Run(string[] args)
    {
        var t = new Tuning(); var clock = Stopwatch.StartNew(); var ways = new List<(string Name, Func<UnitKind, Package?> Pick)> { ("attack-move, no packages", _ => null), ("the usual package for each kind", k => Packages.Usual(k, false)) }; ways.AddRange(Champions.All.Select((p, i) => ($"all-round package {i + 1}", (Func<UnitKind, Package?>)(_ => p))));
        if (args.Contains("trace")) { for (int s = 0; s < 3; s++) { Console.WriteLine(EndlessRun.Starts[s].Name); Play(s, ways[args.Contains("plain") ? 0 : 1].Pick, -1, t, true); } return; }
        string[] offers = ["guns", "muscle", "odd", "turns"]; Console.WriteLine($"Rounds beaten in one run of three tries, nobody steering\n{"",-34}{string.Concat(EndlessRun.Starts.Select(s => $"{s.Name,-26}"))}\n{"always taking",-34}{string.Concat(Enumerable.Repeat(string.Concat(offers.Select(o => $"{o,-6}")) + "  ", 3))}");
        var jobs = ways.SelectMany((w, i) => Enumerable.Range(0, 12).Select(j => (W: i, Start: j / 4, Offer: j % 4 == 3 ? -1 : j % 4))).ToList(); var got = Runner.Map(jobs, j => Play(j.Start, ways[j.W].Pick, j.Offer, t, false));
        for (int i = 0; i < ways.Count; i++) Console.WriteLine($"{ways[i].Name,-34}{string.Concat(Enumerable.Range(0, 12).Select(j => $"{got[i * 12 + j],-6}{(j % 4 == 3 ? "  " : "")}"))}");
        Console.WriteLine($"{clock.Elapsed.TotalSeconds:0}s");
    }
}
