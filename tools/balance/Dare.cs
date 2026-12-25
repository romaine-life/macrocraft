using System.Diagnostics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>One package in every fight, as the packages page counts it ("Every fight"), but worked out the plain way, one start after another. The two have to agree.</summary>
public static class Dare
{
    public static int Run(string[] args, int starts)
    {
        var known = Champions.All.Concat(Play.Fights().SelectMany(s => s.Given)).Concat(Search.Shipped()).GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);
        var t = new Tuning(); var all = Campaign.All.Concat(Challenges.All).ToList(); var fights = all.Where(s => args.Contains(s.Id)).ToList(); if (fights.Count == 0) fights = args.Contains("campaign") ? Campaign.All.ToList() : all;
        var packs = args.Contains("everyone") ? known.Values.ToList() : args.Where(a => known.ContainsKey(a)).Select(a => known[a]).ToList(); if (packs.Count == 0) { Console.WriteLine($"Name a package, or \"everyone\". There are: {string.Join(", ", known.Keys)}"); return 1; }
        var play = fights.Where(s => !EveryFight.NeedsOrders(s)).ToList(); bool brief = packs.Count > 3; var rows = new List<(string Name, int Won, string Line)>();
        foreach (var p in packs)
        {
            var sw = Stopwatch.StartNew(); var cpu = Process.GetCurrentProcess().TotalProcessorTime; var jobs = play.SelectMany(s => Enumerable.Range(1, starts).Select(i => (S: s, Seed: (ulong)i))).ToList(); var set = play.ToDictionary(s => s, s => EveryFight.Setup(s, p).Snapshot());
            var got = Runner.Map(jobs, j => set[j.S].Run(t, j.Seed)); var wins = got.Chunk(starts).Select(c => c.Count(r => r.Won)).ToArray(); double secs = sw.Elapsed.TotalSeconds, work = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalSeconds; int won = wins.Count(w => w * 100 >= EveryFight.Enough * starts);
            if (brief) { rows.Add((p.Name, won, string.Concat(wins.Select(w => $"{100 * w / starts,4}")))); continue; }
            // The tool's own stand-in for a player leads a little differently: it sees only what the side sees.
            var own = Runner.Map(jobs, j => Runner.Alone(j.S, t, _ => p, j.Seed + 1, LabFight.Shift)).Chunk(starts).Select(c => c.Count(o => o.Win)).ToArray();
            Console.WriteLine($"\n{p.Name}: wins {won} of {play.Count}   ({starts} starts each, {jobs.Count} fights in {secs:0.0} s on {Runner.Threads} threads, {work:0} s of processor time)\n{"",-22}{"lab",5}{"own stand-in",14}{"seconds a fight",17}");
            for (int i = 0; i < play.Count; i++) Console.WriteLine($"{play[i].Title,-22}{wins[i],5}{own[i],14}{got.Skip(i * starts).Take(starts).Average(r => r.Seconds),17:0}"); foreach (var s in fights.Except(play)) Console.WriteLine($"{s.Title,-22}  needs your orders");
        }
        if (brief) { Console.WriteLine($"{"",-20}{"won",4}  {string.Join(", ", play.Select((s, i) => $"{i + 1} {s.Title}"))}"); foreach (var (name, won, line) in rows.OrderByDescending(r => r.Won)) Console.WriteLine($"{name,-20}{won,4}  {line}"); } return 0;
    }
}
