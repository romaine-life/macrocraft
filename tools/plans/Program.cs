using Macrocraft.Sim;
// dotnet run -c Release --project tools/plans -- watch Rush Greedy [seed]     one game, printed every 30 seconds
// dotnet run -c Release --project tools/plans -- table [runs]                 every opening against every other
System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
var opt = new ParallelOptions { MaxDegreeOfParallelism = 4 };
var all = new List<(string Name, Func<BuildPlan> Make)>(); foreach (var o in Enum.GetValues<Opening>()) foreach (var l in Enum.GetValues<Level>()) { var (o1, l1) = (o, l); all.Add(($"{o}-{l}", () => Skirmish.Enemy(l1, o1))); }
Func<BuildPlan> Find(string n) => all.First(x => x.Name.StartsWith(n, StringComparison.OrdinalIgnoreCase) && (n.Contains('-') || x.Name.EndsWith("Sergeant"))).Make;
// Make-believe people. The army lines stand in for their hands.
var ours = Skirmish.ForPlayer(); PlanLine Go(int many) => new(PlanAct.March, new PlanWhen(PlanCond.Waiting, many)) { Squad = 1 }; PlanLine Back() => new(PlanAct.BringHome, new PlanWhen(PlanCond.UnderAttack)) { Squad = 1 };
BuildPlan Led(BuildPlan p, params PlanLine[] army) { var c = p.Clone(); foreach (var l in c.Lines) if (l.Package != "") l.Pack = p.Lines.First(x => x.Make == l.Make && x.Do == PlanAct.SendNew).Pack; c.Lines.AddRange(army); return c; }
var people = new (string Name, Func<BuildPlan, BuildPlan> Make, int Every)[] { ("sends 12 soldiers at a time, never looks back", p => Led(p, Go(12)), 0), ("defends, attacks with 16, overtime once a minute", p => Led(p, Back(), Go(16)), 1800), ("defends, attacks with 20, overtime whenever it can", p => Led(p, Back(), Go(20)), 15), ("goes at once with 6, later with 16, overtime once a minute", p => Led(p, new PlanLine(PlanAct.March, Waiting(6), Early(300)) { Squad = 1 }, Back(), Go(16)), 1800), ("stays at home until the game says to go", p => Led(p, Back()), 1800) };
// They do what the game tells them: once it says that the big attack is broken, that nobody is left or that the last minerals are gone, they go with everything.
void Listen(World w) { if (w.Tick % 30 == 0 && w.Bases[0].Plan is { } p && p.Lines[0].Do != PlanAct.AllOut && w.Finales().Any(f => f is not (Finale.Everything or Finale.TheirWorkers))) p.Lines.Insert(0, new(PlanAct.AllOut)); }
// Somebody who looks: rifles hold the line against a hound, and step back from a ram. Everybody else keeps the package they came with.
bool reads = args.Contains("read"); args = args.Where(x => x != "read").ToArray(); var stand = Packages.HoldTheLine(); var back = Packages.Kite();
void Look(World w, int team)
{
    if (w.Tick % 15 != 0) return; foreach (var g in w.Units.Where(u => u.Team == team && u.Kind == UnitKind.Rifle).GroupBy(u => { var h = w.Horns.Where(x => x.Team != team && w.Get(x.Captain) is { } c && w.Sees(team, c) && x.Men.Any(m => World.Gap(m, u) < 14)).OrderBy(x => x.Men.Min(m => World.Gap(m, u))).FirstOrDefault(); return h?.Flag ?? Flag.None; }))
    { if (g.Key == Flag.None) continue; var p = g.Key == Flag.Hound ? stand : back; var ids = g.Where(u => u.Package?.Name != p.Name).Select(u => u.Id).ToArray(); if (ids.Length > 0) w.Issue(new(team, OrderKind.Idle, ids, SetsPackage: true, Package: p)); }
}
PlanWhen Seen(float k, UnitKind? t = null) => new(PlanCond.Seen, k, t); PlanWhen After(float s) => new(PlanCond.After, s); PlanWhen Early(float s) => new(PlanCond.Before, s); PlanWhen Have(float k, UnitKind? t = null) => new(PlanCond.Have, k, t); PlanWhen Waiting(int k) => new(PlanCond.Waiting, k);
PlanLine Train(UnitKind k, int up, params PlanWhen[] w) => new(PlanAct.Train, w) { Make = k, UpTo = up }; PlanLine Build(UnitKind k, int up, Place at, params PlanWhen[] w) => new(PlanAct.Build, w) { Make = k, UpTo = up, Where = at };
int Workshop(BuildPlan p) => p.Lines.FindIndex(l => l.Do == PlanAct.Build && l.Make == UnitKind.Workshop); int Orders(BuildPlan p) => p.Lines.FindIndex(l => PlanText.IsArmyOrder(l.Do));
void Packs(BuildPlan p, Func<UnitKind, Package?> f) { foreach (var l in p.Lines) if (l.Do == PlanAct.SendNew) { l.Pack = f(l.Make); l.Package = l.Pack?.Name ?? ""; } }
// Small changes to an enemy's plan, to see what they do.
var variants = new (string Name, Action<BuildPlan> Do)[]
{
    ("as it is", _ => { }), ("no overtime", Rest), ("overtime 60", p => Often(p, 60)), ("overtime 90", p => Often(p, 90)), ("no captain", Plain), ("captain 4:00", p => { Plain(p); Flagged(p, 240); }),
    ("usual packages", p => Packs(p, k => Packages.Usual(k, true))), ("no runners, harpooners or jammers", p => p.Lines.RemoveAll(l => l.Do is PlanAct.Train or PlanAct.SendNew && l.Make is UnitKind.Runner or UnitKind.Harpooner or UnitKind.Jammer)),
};
void Rest(BuildPlan p) => p.Lines.RemoveAll(l => l.Do == PlanAct.Overtime); void Plain(BuildPlan p) => p.Lines.RemoveAll(l => l.Do == PlanAct.Captain); void Often(BuildPlan p, int s) => p.Lines.First(l => l.Do == PlanAct.Overtime).UpTo = s;
void Flagged(BuildPlan p, float after) => p.Lines.Add(new(PlanAct.Captain, After(after)) { Squad = 1 });
void Front(BuildPlan p) { foreach (var l in p.Lines) if (l.Make == UnitKind.Tower) l.Where = Place.Front; }
void Four(BuildPlan p) => p.Lines.Insert(p.Lines.FindIndex(l => l.Do == PlanAct.Build && l.Make == UnitKind.Tower), Build(UnitKind.Tower, 4, Place.Front, Have(2, UnitKind.Depot)));
void NoDepot(BuildPlan p) => p.Lines.RemoveAll(l => l.Make == UnitKind.Depot && l.UpTo == 2 && l.When.Any(w => w.Kind == PlanCond.Seen));
void Before(BuildPlan p, int n) { foreach (var l in p.Lines) if (l.Make == UnitKind.Depot && l.UpTo == 2) foreach (var w in l.When) if (w.Kind == PlanCond.Have) w.Value = n; }
void KeepUp(BuildPlan p) { p.Lines.Insert(2, Train(UnitKind.Rifle, 16, new PlanWhen(PlanCond.Outnumbered, 1), After(150))); foreach (int t in new[] { 175, 270, 365, 460 }) p.Lines.Insert(2, new(PlanAct.Scout, After(t))); }
void Retreat(BuildPlan p) => p.Lines.Insert(Orders(p), new(PlanAct.BringHome, new PlanWhen(PlanCond.Outnumbered, 2)) { Squad = 1 });
void Strike(BuildPlan p) => p.Lines.Insert(Orders(p) + 2, new(PlanAct.March, new PlanWhen(PlanCond.Stronger, 1.5f), Waiting(8)) { Squad = 1 });
// "me2-Steady" is the second of them with the Steady plan, "Steady-General+3" is a General's with the third change below.
Func<BuildPlan> Someone(string n) => n.Contains('+') ? () => { var p = Find(n.Split('+')[0])(); variants[int.Parse(n.Split('+')[1])].Do(p); return p; } : n.StartsWith("me") ? () => people[n[2] - '1'].Make(ours.First(p => p.Name == n[4..])) : Find(n);
switch (args.FirstOrDefault())
{
    case "brief":
    {
        // One line a minute for each side: what it earned, what it left unspent, and what its army is worth.
        var w = Skirmish.Versus(Someone(args[1])(), Someone(args[2])(), args.Length > 3 ? ulong.Parse(args[3]) : 1, .6f); int every = args[1].StartsWith("me") ? people[args[1][2] - '1'].Every : 0; var lost = new float[2]; Console.WriteLine($"==== {args[1]} (0) against {args[2]} (1)");
        while (w.Winner < 0)
        {
            if (reads) Look(w, 0); if (w.Tick % 300 == 0) foreach (var h in w.Horns) if (h.Team == 1 && w.Get(h.Captain) is { } c) Console.WriteLine($"      {PlanText.Clock(w.Time)} a {h.Flag} with {h.Men.Count} at {c.Pos.X:0},{c.Pos.Y:0}, seen {w.Sees(0, c)}, rifles: {string.Join(", ", w.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Rifle).GroupBy(u => u.Package?.Name).Select(g => $"{g.Count()} {g.Key}"))}");
            if (every > 0 && w.Tick % every == 0) foreach (var u in w.Units) if (u.Team == 0 && u.S.Building && (u.Making.Count > 0 || u.Kind == UnitKind.Depot) && u.OvertimeWait <= 0) w.Issue(new(0, OrderKind.Idle, [u.Id], Overtime: true));
            var worth = w.Units.Where(u => u.Kind.IsSoldier()).ToDictionary(u => u.Id, u => (u.Team, u.S.Cost)); w.Step(); foreach (var e in w.Events) { if (e.Kind == EvKind.Death && worth.TryGetValue(e.Unit, out var x)) lost[x.Team] += x.Cost; if (e.Kind == EvKind.Built && (e.Value > 0 || w.GetAny(e.Unit)!.Kind is UnitKind.Depot or UnitKind.Workshop)) Console.WriteLine($"      {PlanText.Clock(w.Time)} side {e.Other} finished {(e.Value > 0 ? "a doctrine" : w.GetAny(e.Unit)!.Kind)}"); }
            if (w.Tick % 1800 == 0) for (int t = 0; t < 2; t++) { int N(UnitKind k) => w.Units.Count(u => u.Team == t && u.Kind == k); var army = w.Units.Where(u => u.Team == t && u.Kind.IsSoldier()).ToList(); Console.WriteLine($"{PlanText.Clock(w.Time),5} {t} mined {w.Bases[t].Mined,5:0} unspent {w.Minerals[t],4:0} fed {w.People(t),2}/{w.Room(t),2} workers {N(UnitKind.Worker),2} depots {N(UnitKind.Depot)} barracks {N(UnitKind.Barracks)} towers {N(UnitKind.Tower)}  army {army.Sum(u => u.S.Cost),4:0} ({string.Join(" ", army.GroupBy(u => u.Kind).OrderBy(g => g.Key).Select(g => $"{g.Count()}{g.Key.ToString()[..2]}"))}), {army.Count(u => u.Mission != null)} out{(army.Any(u => u.Mission != null) ? $" near {army.Where(u => u.Mission != null).Average(u => u.Pos.X):0},{army.Where(u => u.Mission != null).Average(u => u.Pos.Y):0}" : "")}, lost {lost[t]:0}"); }
        }
        Console.WriteLine($"winner {w.Winner} at {PlanText.Clock(w.Time)}"); return 0;
    }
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
        // The third number shakes every unit's health and damage by up to that share, differently each game, to see what survives a change of numbers.
        int n = args.Length > 1 ? int.Parse(args[1]) : 10; string only = args.Length > 2 ? args[2] : "Sergeant"; float shake = args.Length > 3 ? float.Parse(args[3]) : 0; var p = all.Where(x => x.Name.Contains(only)).ToList(); Console.WriteLine($"Share of {n} games won by the first, swapping sides, unit numbers shaken by {shake * 100:0}%. Minutes in brackets.");
        for (int x = 0; x < p.Count; x++) for (int y = x + 1; y < p.Count; y++) { var (a, b) = (p[x], p[y]); var (won, mins, longest) = Play(n, a.Make, b.Make, shake); Console.WriteLine($"{a.Name,-16} against {b.Name,-16} {won * 100 / n,3}%  ({mins:0.0}, longest {longest:0.0})"); }
        return 0;
    }
    case "levels":
    {
        int n = args.Length > 1 ? int.Parse(args[1]) : 12; float shake = args.Length > 2 ? float.Parse(args[2]) : 0;
        foreach (var (hi, lo) in new[] { (Level.Sergeant, Level.Recruit), (Level.General, Level.Sergeant) }.Where(x => args.Length < 4 || x.Item1.ToString() == args[3])) foreach (var a in Enum.GetValues<Opening>()) { Console.Write($"{hi} {a,-7} beats {lo}:"); foreach (var b in Enum.GetValues<Opening>()) { var (won, mins, _) = Play(n, () => Skirmish.Enemy(hi, a), () => Skirmish.Enemy(lo, b), shake); Console.Write($"  {b} {won * 100 / n}% ({mins:0.0})"); } Console.WriteLine(); }
        return 0;
    }
    case "packs":
    {
        // Which package suits each kind when nobody is steering: the same plan, with and without it.
        int n = args.Length > 1 ? int.Parse(args[1]) : 8; var known = args.Length > 3 ? args[3].Split(',').Select(x => Packages.Starter().Concat([Packages.Behind(), Packages.Wall(), Packages.Gunner(), Packages.Chaser()]).First(p => p.Name.Replace(" ", "") == x)).ToList() : Packages.Starter().Concat([Packages.Behind(), Packages.Wall(), Packages.Gunner(), Packages.Chaser()]).ToList(); var kinds = args.Length > 2 ? [Enum.Parse<UnitKind>(args[2], true)] : new[] { UnitKind.Rifle, UnitKind.Brawler, UnitKind.Shieldbearer, UnitKind.Lobber };
        foreach (var kind in kinds) foreach (var p in known) { var (won, _, _) = Play(n, () => Skirmish.Steady(k => k == kind ? p : Packages.Usual(k, true)), () => Skirmish.Steady(k => k == kind ? null : Packages.Usual(k, true)), 0); Console.WriteLine($"{kind,-13} {p.Name,-18} {won * 100 / n}%"); }
        return 0;
    }
    case "sets":
    {
        // Whole sets of packages against the Sergeant's, with the same plan on both sides.
        int n = args.Length > 1 ? int.Parse(args[1]) : 8; Func<UnitKind, Package?> cap = k => Packages.Usual(k, true); Package? With(UnitKind k, params (UnitKind K, Package P)[] x) { foreach (var (kk, p) in x) if (kk == k) return p; return cap(k); }
        var sets = new (string Name, Func<UnitKind, Package?> F)[]
        {
            ("player's usual", k => Packages.Usual(k, false)), ("veteran rifles", k => With(k, (UnitKind.Rifle, Skirmish.Veteran()))), ("kite rifles", k => With(k, (UnitKind.Rifle, Packages.Kite()))), 
            ("encircle brawlers", k => With(k, (UnitKind.Brawler, Packages.Encircle()))), ("veteran, encircling shields", k => With(k, (UnitKind.Rifle, Skirmish.Veteran()), (UnitKind.Shieldbearer, Packages.Encircle()), (UnitKind.Medic, Packages.PatchUp()))),
        };
        foreach (var (name, f) in sets) { Console.Write($"{name,-34}"); foreach (var make in new[] { (Func<Func<UnitKind, Package?>, BuildPlan>)Skirmish.Rush, Skirmish.Steady }) { var (won, mins, _) = Play(n, () => make(f), () => make(cap), 0); Console.Write($"  {make(cap).Name} {won * 100 / n,3}% ({mins:0.0})"); } Console.WriteLine(); }
        return 0;
    }
    case "hands":
    {
        // The same plan on both sides. One side also has somebody ordering overtime: the moment it is possible, or only once a minute.
        int n = args.Length > 1 ? int.Parse(args[1]) : 12; float pay = args.Length > 2 ? float.Parse(args[2]) : new Tuning().OvertimePay;
        foreach (var (name, every) in new[] { ("never missing a beat", 15), ("about once a minute", 1800) }) { Console.Write($"Overtime by hand, {name}, against the same plan without (deliveries x{pay}):"); foreach (var o in Enum.GetValues<Opening>()) { var (won, mins, _) = Play(n, () => Skirmish.Enemy(Level.Sergeant, o), () => Skirmish.Enemy(Level.Sergeant, o), .1f, every, pay); Console.Write($"  {o} {won * 100 / n}% ({mins:0.0})"); } Console.WriteLine(); }
        return 0;
    }
    case "players":
    {
        // Make-believe people with the plans that come with the game, against every level. The army lines stand in for their hands.
        int n = args.Length > 1 ? int.Parse(args[1]) : 12; string only = args.Length > 2 ? args[2] : "";
        foreach (var (name, make, every) in people) { Console.WriteLine(name); foreach (var p in ours.Take(3)) { Console.Write($"  {p.Name,-7}"); foreach (var l in Enum.GetValues<Level>()) { if (!l.ToString().StartsWith(only)) continue; Console.Write($"  {l}:"); foreach (var o in Enum.GetValues<Opening>()) { var (won, mins, _) = Play(n, () => make(p), () => Skirmish.Enemy(l, o), 0, every); Console.Write($" {won * 100 / n,3}% ({mins:0.0})"); } } Console.WriteLine(); } }
        Console.WriteLine("(against Rush, Greedy and Steady, in that order)"); return 0;
    }
    case "tune":
    {
        // Small changes to a General's plans, each played against make-believe people. The numbers are how often the General wins.
        int n = args.Length > 1 ? int.Parse(args[1]) : 12; var which = args.Length > 2 ? args[2].Split(',') : ["Rush", "Greedy", "Steady"]; var foes = new[] { "me1-Steady", "me2-Steady", "me2-Rush", "me3-Steady", "me4-Rush" };
        foreach (var o in which.Select(Enum.Parse<Opening>)) { Console.WriteLine($"General's {o} against {string.Join(", ", foes)}"); foreach (var (name, change) in variants) { Console.Write($"  {name,-28}"); int sum = 0; foreach (var f in foes) { var (won, mins, _) = Play(n, () => { var p = Skirmish.Enemy(Level.General, o); change(p); return p; }, Someone(f), 0, -people[f[2] - '1'].Every); sum += won; Console.Write($" {won * 100 / n,3}%"); } Console.WriteLine($"   {sum * 100 / n / foes.Length,3}% in all"); } }
        return 0;
    }
    case "answers":
    {
        // Is there a way to beat it? One enemy against every shipped plan, going out with so many soldiers at a time, overtime once a minute.
        int n = args.Length > 2 ? int.Parse(args[2]) : 12; int[] many = [6, 9, 12, 16, 22, 30]; foreach (string who in args.Length > 1 ? args[1].Split(',') : ["Rush-General", "Greedy-General", "Steady-General"])
        {
            Console.WriteLine($"{who}: how often a person wins, going out with {string.Join(", ", many)}"); foreach (var p in ours.Take(3)) { Console.Write($"  {p.Name,-7}"); foreach (int go in many) { var (won, mins, _) = Play(n, () => Led(p, go < 12 ? [new PlanLine(PlanAct.March, Waiting(go), Early(300)) { Squad = 1 }, Back(), Go(16)] : [Back(), Go(go)]), Someone(who), 0, 1800); Console.Write($"  {won * 100 / n,3}% ({mins:0.0})"); } Console.WriteLine(); }
        }
        return 0;
    }
    case "siege":
    {
        // The same army marches on a base where the same army stands ready. Who is left, in minerals, for each pair of package sets.
        int n = args.Length > 1 ? int.Parse(args[1]) : 12; var army = new (UnitKind K, int N)[] { (UnitKind.Rifle, 9), (UnitKind.Brawler, 2), (UnitKind.Shieldbearer, 2), (UnitKind.Lobber, 1), (UnitKind.Medic, 1) };
        var sets = new (string Name, Func<UnitKind, Package?> F)[] { ("player's", k => Packages.Usual(k, false)), ("Sergeant's", k => Packages.Usual(k, true)), ("General's", k => Skirmish.Enemy(Level.General, Opening.Steady).Lines.First(l => l.Do == PlanAct.SendNew && l.Make == k).Pack), ("none", _ => null) };
        foreach (var (towers, where) in new[] { (0, Place.Front), (3, Place.AtMinerals), (2, Place.Front), (3, Place.Front) }) foreach (var (an, af) in sets.Take(3)) foreach (var (dn, df) in sets.Take(3))
        {
            float a = 0, d = 0; int broke = 0; var gate = new object(); Parallel.For(0, n, opt, i =>
            {
                var w = Skirmish.Make(new BuildPlan()).Build(new Tuning(), (ulong)i + 1, .6f); w.SetPlan(0, new() { Lines = { new(PlanAct.March, new PlanWhen(PlanCond.Waiting, 1)) } }); w.SetPlan(1, new() { Lines = { new(PlanAct.BringHome, new PlanWhen(PlanCond.UnderAttack)), new(PlanAct.March, new PlanWhen(PlanCond.Waiting, 99)) } }); foreach (var u in w.Units.Where(u => u.Team == 1)) w.Bases[0].Met[u.Id] = 0;
                foreach (int t in new[] { 0, 1 }) { int j = 0; foreach (var (k, c) in army) for (int q = 0; q < c; q++, j++) { var u = w.Spawn(k, t, w.Bases[t].Front + new System.Numerics.Vector2(j % 4 - 1.5f, j / 4 - 1.5f) * 1.1f, (t == 0 ? af : df)(k)); u.Squad = 1; } }
                for (int q = 0; q < towers; q++) w.Spawn(UnitKind.Tower, 1, w.FindSpot(UnitKind.Tower, 1, where)!.Value);
                while (w.Winner < 0 && w.Time < 200 && Enumerable.Range(0, 2).All(t => w.Units.Any(u => u.Team == t && u.Kind.IsSoldier()))) w.Step(); float Left(int t) => w.Units.Where(u => u.Team == t && u.Kind.IsSoldier()).Sum(u => u.S.Cost * u.HpShare);
                lock (gate) { a += Left(0) / n; d += Left(1) / n; if (Left(0) > Left(1)) broke++; }
            });
            Console.WriteLine($"{towers} towers {PlanText.Name(where),-15}  {an,-10} attack {dn,-10} attackers win {broke * 100 / n,3}%  left {a,4:0} against {d,4:0}");
        }
        return 0;
    }
    // Soldiers who are meant to be on the march and get nowhere, though nobody is near them.
    case "stuck":
    {
        int n = args.Length > 1 ? int.Parse(args[1]) : 3; foreach (var l in new[] { Level.Sergeant, Level.General }) foreach (var a in Enum.GetValues<Opening>()) foreach (var b in Enum.GetValues<Opening>())
        {
            float worst = 0, sum = 0; string who = ""; for (int g = 0; g < n; g++)
            {
                var w = Skirmish.Versus(Skirmish.Enemy(l, a), Skirmish.Enemy(l, b), (ulong)(g + 1), .6f); var at = new Dictionary<int, (System.Numerics.Vector2 P, float T)>();
                while (w.Winner < 0 && w.Time < 900)
                {
                    w.Step(); if (w.Tick % 30 != 0) continue; foreach (var u in w.Units)
                    {
                        if (u.Mission == null || w.Units.Any(e => e.Team != u.Team && System.Numerics.Vector2.Distance(e.Pos, u.Pos) < 14) || !at.TryGetValue(u.Id, out var was) || System.Numerics.Vector2.Distance(u.Pos, was.P) > 1.5f) { at[u.Id] = (u.Pos, w.Time); continue; }
                        float still = w.Time - was.T; if (still > 12) sum += 1; if (still > worst) { worst = still; who = $"{u.Kind} at {u.Pos.X:0.0},{u.Pos.Y:0.0} until {PlanText.Clock(w.Time)}, seed {g + 1}, team {u.Team}"; }
                    }
                }
            }
            Console.WriteLine($"{l} {a} against {b}: stood still for up to {worst:0} s ({who}), {sum / n:0} soldier-seconds a game");
        }
        return 0;
    }
    case "memory":
    {
        var w = Skirmish.Versus(Skirmish.Enemy(Level.Sergeant, Opening.Steady), Skirmish.Enemy(Level.Sergeant, Opening.Steady), 1, .6f); var rec = new Recording(); long before = GC.GetTotalMemory(true);
        while (w.Winner < 0 && w.Time < 900) { w.Step(); rec.Add(w); if (w.Tick % 5400 == 0) Console.WriteLine($"{PlanText.Clock(w.Time)}  {w.Units.Count} units  {(GC.GetTotalMemory(true) - before) / 1048576} MB recorded"); }
        var clock = System.Diagnostics.Stopwatch.StartNew(); Story.Of(rec, w.T, w.Winner, w.Protect); Console.WriteLine($"working out how it went took {clock.ElapsedMilliseconds} ms"); return 0;
    }
    // "pairs 6 Greedy-General Greedy-Sergeant Greedy-General+1 Greedy-Sergeant": how often the first of each two wins.
    case "pairs":
    {
        int n = int.Parse(args[1]); for (int i = 2; i + 1 < args.Length; i += 2) { var (won, mins, longest) = Play(n, Someone(args[i]), Someone(args[i + 1]), .1f, args[i].StartsWith("me") ? -people[args[i][2] - '1'].Every : 0); Console.WriteLine($"{args[i],-20} against {args[i + 1],-18} {won * 100 / n,3}%  ({mins:0.0}, longest {longest:0.0})"); }
        return 0;
    }
    case "late":
    {
        // "late Rush-Sergeant Steady-Sergeant 1 900": who is where, and doing what, in a game that will not end.
        var w = Skirmish.Versus(Someone(args[1])(), Someone(args[2])(), ulong.Parse(args[3]), .6f); var luck = new Random(int.Parse(args[3]) * 31 + 7); for (int t = 0; t < 2; t++) w.Minerals[t] += luck.Next(0, 6) * 10; while (w.Winner < 0 && w.Time < float.Parse(args[4])) w.Step();
        Console.WriteLine($"{PlanText.Clock(w.Time)} winner {w.Winner}, all out {w.Bases[0].AllOut / World.Rate} and {w.Bases[1].AllOut / World.Rate}"); foreach (var u in w.Units.Where(u => u.Kind != UnitKind.Worker).OrderBy(u => u.Team).ThenBy(u => u.Kind)) Console.WriteLine($"{u.Team} {u.Kind,-12} hp {u.Hp:0} at {u.Pos.X:0.0},{u.Pos.Y:0.0} {u.Order.Kind} {u.Order.Point.X:0.0},{u.Order.Point.Y:0.0} {u.Mission} wave {u.Wave} fires {u.Fire != null}");
        return 0;
    }
    case "fair": case "ladder": case "mirrors": case "people": case "tricks": return Whole.Report(args); case "trace": return Whole.Trace(args); case "quitting": return Whole.Quitting(args.Length > 1 ? int.Parse(args[1]) : 1);
    default: Console.WriteLine("watch A B [seed]   table [runs] [level] [shake]   levels [runs] [shake]   packs [runs] [kind]   sets [runs]   hands [runs]   players [runs]   stuck [runs]   memory   late A B seed seconds\nfair|ladder|mirrors|people|tricks [runs] [only]: whether whole games are fair, how long they last, and what cheap tricks do"); return 1;
}
(int Won, float Mins, float Longest) Play(int n, Func<BuildPlan> a, Func<BuildPlan> b, float shake, int hands = 0, float pay = 0)
{
    int won = 0; float secs = 0, longest = 0; var gate = new object();
    Parallel.For(0, n, opt, i =>
    {
        bool swap = i % 2 == 1; ulong seed = (ulong)i + 1; var t = new Tuning(); if (shake > 0) { var rng = new Random(i / 2 * 77 + 5); foreach (var u in t.Units) { u.Hp *= 1 + shake * (float)(rng.NextDouble() * 2 - 1); u.Damage *= 1 + shake * (float)(rng.NextDouble() * 2 - 1); } }
        if (pay > 0) t.OvertimePay = pay; var w = swap ? Skirmish.Versus(b(), a(), seed, .6f, t) : Skirmish.Versus(a(), b(), seed, .6f, t); // Nobody plays the same opening to the second twice, so each side starts with a little more or less money.
        var luck = new Random(i * 31 + 7); for (int t2 = 0; t2 < 2; t2++) w.Minerals[t2] += luck.Next(0, 6) * 10; while (w.Winner < 0) { if (reads) Look(w, swap ^ hands < 0 ? 1 : 0); if (hands != 0 && w.Tick % Math.Abs(hands) == 0) foreach (var u in w.Units) if (u.Team == (swap ^ hands < 0 ? 1 : 0) && u.S.Building && (u.Making.Count > 0 || u.Kind == UnitKind.Depot) && u.OvertimeWait <= 0) w.Issue(new(u.Team, OrderKind.Idle, [u.Id], Overtime: true)); w.Step(); }
        lock (gate) { secs += w.Time; longest = Math.Max(longest, w.Time); if (w.Winner == (swap ? 1 : 0)) won++; }
    });
    return (won, secs / n / 60, longest / 60);
}
