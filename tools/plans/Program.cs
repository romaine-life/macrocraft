using Macrocraft.Sim;
// dotnet run -c Release --project tools/plans -- watch Rush Greedy [seed]     one game, printed every 30 seconds
// dotnet run -c Release --project tools/plans -- table [runs]                 every opening against every other
System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
var opt = new ParallelOptions { MaxDegreeOfParallelism = 4 };
var all = new List<(string Name, Func<BuildPlan> Make)>(); foreach (var o in Enum.GetValues<Opening>()) foreach (var l in Enum.GetValues<Level>()) { var (o1, l1) = (o, l); all.Add(($"{o}-{l}", () => Skirmish.Enemy(l1, o1))); }
Func<BuildPlan> Find(string n) => all.First(x => x.Name.StartsWith(n, StringComparison.OrdinalIgnoreCase) && (n.Contains('-') || x.Name.EndsWith("Captain"))).Make;
switch (args.FirstOrDefault())
{
    case "watch":
    {
        var w = Skirmish.Versus(Find(args[1])(), Find(args[2])(), args.Length > 3 ? ulong.Parse(args[3]) : 1, .5f); var clock = System.Diagnostics.Stopwatch.StartNew(); int stuck = 0;
        while (w.Winner < 0)
        {
            w.Step(); foreach (var e in w.Events) if (e.Kind == EvKind.Built) Console.WriteLine($"  {PlanText.Clock(w.Time)} side {e.Other} finished {(e.Value > 0 ? "a doctrine" : w.GetAny(e.Unit)!.Kind)}");
            if (w.Tick % 900 == 0) for (int t = 0; t < 2; t++) Console.WriteLine($"{PlanText.Clock(w.Time)} {t} {w.Minerals[t],5:0} mined {w.Bases[t].Mined,5:0} people {w.People(t)}/{w.Room(t)}  " + string.Join(" ", w.Units.Where(u => u.Team == t).GroupBy(u => u.Kind).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}")) + $"  out {w.Units.Count(u => u.Team == t && u.Mission != null)}  [{string.Join(",", w.Bases[t].States.Select((s, i) => (s, i)).Where(x => x.s is LineState.Saving or LineState.Full or LineState.NoBuilding).Select(x => $"{x.i}:{x.s}"))}]");
        }
        Console.WriteLine($"winner {w.Winner} at {PlanText.Clock(w.Time)}, {clock.ElapsedMilliseconds} ms, stuck {stuck}"); return 0;
    }
    case "table":
    {
        int n = args.Length > 1 ? int.Parse(args[1]) : 10; string only = args.Length > 2 ? args[2] : "Captain"; var p = all.Where(x => x.Name.Contains(only)).ToList(); Console.WriteLine($"Share of {n} games won by the row, swapping sides.  Minutes in brackets.");
        foreach (var a in p) { Console.Write($"{a.Name,-18}"); foreach (var b in p) { int won = 0; float secs = 0; var gate = new object(); Parallel.For(0, n, opt, i => { bool swap = i % 2 == 1; var w = swap ? Skirmish.Versus(b.Make(), a.Make(), (ulong)i + 1, .6f) : Skirmish.Versus(a.Make(), b.Make(), (ulong)i + 1, .6f); while (w.Winner < 0) w.Step(); lock (gate) { secs += w.Time; if (w.Winner == (swap ? 1 : 0)) won++; } }); Console.Write($"  {b.Name[..5]} {won * 100 / n,3}% ({secs / n / 60:0.0})"); } Console.WriteLine(); }
        return 0;
    }
    case "levels":
    {
        int n = args.Length > 1 ? int.Parse(args[1]) : 12; foreach (var (hi, lo) in new[] { (Level.Captain, Level.Recruit), (Level.General, Level.Captain) }) foreach (var a in Enum.GetValues<Opening>()) { Console.Write($"{hi} {a,-7} beats {lo}:"); foreach (var b in Enum.GetValues<Opening>()) { int won = 0; float secs = 0; var gate = new object(); Parallel.For(0, n, opt, i => { bool swap = i % 2 == 1; var (x, y) = (Skirmish.Enemy(hi, a), Skirmish.Enemy(lo, b)); var w = swap ? Skirmish.Versus(y, x, (ulong)i + 1, .6f) : Skirmish.Versus(x, y, (ulong)i + 1, .6f); while (w.Winner < 0) w.Step(); lock (gate) { secs += w.Time; if (w.Winner == (swap ? 1 : 0)) won++; } }); Console.Write($"  {b} {won * 100 / n}% ({secs / n / 60:0.0})"); } Console.WriteLine(); }
        return 0;
    }
    case "packs":
    {
        // Which package suits each kind when nobody is steering: the same plan, with and without it.
        int n = args.Length > 1 ? int.Parse(args[1]) : 12; var known = Packages.Starter().Concat([Packages.Behind(), Packages.Wall(), Packages.Gunner(), Packages.Straight(), Packages.Chaser(), Packages.Pack()]).ToList();
        foreach (var (kind, plan) in new (UnitKind, Func<Package?, BuildPlan>)[] { (UnitKind.Rifle, p => Skirmish.Rush(p)), (UnitKind.Brawler, p => Skirmish.Rush(null, p)), (UnitKind.Shieldbearer, p => Skirmish.Steady(null, p)), (UnitKind.Lobber, p => Skirmish.Steady(null, null, p)) })
            foreach (var p in known) { int won = 0; Parallel.For(0, n, opt, i => { bool swap = i % 2 == 1; var w = swap ? Skirmish.Versus(plan(null), plan(p), (ulong)i + 1, .6f) : Skirmish.Versus(plan(p), plan(null), (ulong)i + 1, .6f); while (w.Winner < 0) w.Step(); if (w.Winner == (swap ? 1 : 0)) Interlocked.Increment(ref won); }); Console.WriteLine($"{kind,-13} {p.Name,-18} {won * 100 / n}%"); }
        return 0;
    }
    default: Console.WriteLine("watch A B [seed]   table [runs] [level]"); return 1;
}
