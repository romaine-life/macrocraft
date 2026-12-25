using System.Diagnostics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>Tries hard to break the design: hunts for one package that wins every fight, and for answers to each fight.</summary>
public static class Search
{
    /// <summary>One package per control group.</summary>
    public sealed record Setup(int[] Groups, Package[] Packs)
    {
        public Package? For(int group) { int i = Array.IndexOf(Groups, group); return Packs[i < 0 ? 0 : i]; }
        public bool Single => Packs.All(p => ReferenceEquals(p, Packs[0]));
    }
    public sealed record Answer(Scenario Fight, Setup? Best, bool Wins, float Sturdy, bool SingleWins, List<(string Style, Setup Example, float Sturdy)> Styles, int Tried);

    /// <summary>Every shipped package, the player's and the enemy's, found by reflection so new ones join by themselves.</summary>
    public static List<Package> Shipped() => typeof(Packages).GetMethods().Where(m => m.IsStatic && m.ReturnType == typeof(Package) && m.GetParameters().All(p => p.HasDefaultValue)).Select(m => (Package)m.Invoke(null, m.GetParameters().Select(p => p.DefaultValue).ToArray())!).ToList();

    static float Score(Outcome o) => (o.Win ? 1 : 0) + o.Margin * .5f;

    /// <summary>What the player's units mostly did, so that two winners with different numbers but the same idea count once.</summary>
    static string Style(Scenario s, Tuning t, Setup x)
    {
        var n = new Dictionary<(int, string), int>(); var total = new Dictionary<int, int>();
        Runner.Alone(s, t, q => x.For(q.Group), watch: w =>
        {
            foreach (var u in w.Units) if (u.Team == 0 && u.Package is { } p && u.RuleIndex >= 0 && u.RuleIndex < p[u.RulePart].Count)
            {
                var a = p[u.RulePart][u.RuleIndex].Do; string name = a switch { Act.Shoot or Act.ShootStraight => "shoot", Act.ShootAhead => "shoot ahead", Act.BackAway or Act.BackToStart or Act.BackToSquad => "back away", Act.Chase => "close in", Act.HoldStill => "hold", Act.Continue => "push on", _ => a.ToString().ToLowerInvariant() };
                n[(u.Tag, name)] = n.GetValueOrDefault((u.Tag, name)) + 1; total[u.Tag] = total.GetValueOrDefault(u.Tag) + 1;
            }
        });
        return string.Join(" / ", total.Keys.OrderBy(k => k).Select(g => string.Join("+", n.Where(e => e.Key.Item1 == g && e.Value >= total[g] * .15f).Select(e => e.Key.Item2).OrderBy(a => a))));
    }

    public static Answer Solve(Scenario s, Tuning t, double seconds, int salt = 1)
    {
        var clock = Stopwatch.StartNew(); var ship = Shipped(); int tried = 0, gen = 0;
        var groups = s.Squads.Where(q => q.Team == 0 && (q.Kind < UnitKind.Worker || q.Kind == UnitKind.Barracks)).Select(q => q.Group).Distinct().ToArray();
        // The real fight counts most; two shifted copies steer the search away from flukes.
        float Rate(Setup x) { float v = Score(Runner.Alone(s, t, q => x.For(q.Group))) * 2; for (ulong j = 1; j <= 2; j++) v += Score(Runner.Alone(s, t, q => x.For(q.Group), 100 + j, .4f)); return v / 4; }
        Setup One(Package p) => new(groups, groups.Select(_ => p).ToArray());
        var pool = new List<(Setup X, float V)>(); var todo = ship.Select(One).ToList();
        while (true)
        {
            var v = Runner.Map(todo, Rate); tried += todo.Count; for (int i = 0; i < todo.Count; i++) pool.Add((todo[i], v[i]));
            // Keep the best, but also the best of each two-way split between single packages and mixed ones, or the mix takes over.
            pool = pool.Where(p => p.X.Single).OrderByDescending(p => p.V).Take(30).Concat(pool.Where(p => !p.X.Single).OrderByDescending(p => p.V).Take(30)).ToList();
            if (clock.Elapsed.TotalSeconds >= seconds) break;
            gen++; todo = new(); var packs = pool.SelectMany(p => p.X.Packs).Distinct().Concat(ship).ToList();
            for (int i = 0; i < Runner.Threads * 6; i++)
            {
                var r = new Random(salt * 1000003 + gen * 1009 + i); if (r.Next(12) == 0) { todo.Add(One(Genes.Fresh(r))); continue; }
                var a = pool[r.Next(pool.Count)]; var b = pool[r.Next(pool.Count)]; var parent = (a.V > b.V ? a : b).X;
                if (groups.Length > 1 && r.Next(3) > 0)
                {
                    var set = parent.Packs.ToArray(); int g = r.Next(set.Length); set[g] = r.Next(3) == 0 ? packs[r.Next(packs.Count)] : Genes.Vary(r, set[g], packs); todo.Add(new(groups, set));
                }
                else todo.Add(One(Genes.Vary(r, parent.Packs[r.Next(parent.Packs.Length)], packs)));
            }
        }
        var winners = pool.Where(p => Runner.Alone(s, t, q => p.X.For(q.Group)).Win).OrderByDescending(p => p.V).ToList();
        var styles = new List<(string, Setup, float)>();
        foreach (var g in winners.GroupBy(p => Style(s, t, p.X)))
        {
            var top = g.First().X; float st = Runner.Sturdy(s, t, q => top.For(q.Group)); if (st >= .5f) styles.Add((g.Key, top, st));
        }
        styles = styles.OrderByDescending(x => x.Item3).ToList();
        var best = styles.Count > 0 ? styles[0].Item2 : winners.Count > 0 ? winners[0].X : pool.OrderByDescending(p => p.V).First().X;
        return new(s, best, winners.Count > 0, styles.Count > 0 ? styles[0].Item3 : Runner.Sturdy(s, t, q => best.For(q.Group)), winners.Any(p => p.X.Single), styles, tried);
    }

    /// <summary>
    /// Fights beyond the campaign: mixed armies at strengths where a plain attack-move loses but some known package wins,
    /// so failing one is always the package's fault and never the matchup's.
    /// </summary>
    public static List<Scenario> Matchups(Tuning t, int want, IReadOnlyList<Package> known)
    {
        UnitKind[] mine = [UnitKind.Rifle, UnitKind.Brawler, UnitKind.Lobber, UnitKind.Runner, UnitKind.Shieldbearer]; var made = new List<Scenario>();
        Package Theirs(Random r, UnitKind k) => k switch { UnitKind.Rifle => r.Next(2) == 0 ? Packages.Behind() : Packages.Kite(), UnitKind.Lobber => r.Next(3) switch { 0 => Packages.Gunner(), 1 => Packages.Guesser(), _ => Packages.Straight() }, UnitKind.Shieldbearer => Packages.Wall(), UnitKind.Brawler when r.Next(2) == 0 => Packages.Encircle(), _ => Packages.Chaser() };
        for (int i = 0; made.Count < want && i < want * 6; i++)
        {
            var r = new Random(9000 + i); var a = mine[i % 5]; var a2 = mine[r.Next(5)]; var b = mine[(i / 5 + i) % 5]; var b2 = mine[r.Next(5)]; var pb = Theirs(r, b); var pb2 = Theirs(r, b2);
            Scenario Make(float strength)
            {
                int N(UnitKind k, float cost) => Math.Clamp((int)MathF.Round(cost / t[k].Cost), 1, 16);
                var s = new Scenario { Id = $"mix{i}: {a}+{a2} v {b}+{b2}", Width = 48, Height = 32, TimeLimit = 90 };
                s.Squads.Add(new(0, a, N(a, 300), 12, 14) { Group = 1 }); if (a2 != a) s.Squads.Add(new(0, a2, N(a2, 150), 9, 19) { Group = 2 });
                s.Squads.Add(new(1, b, N(b, 300 * strength), 36, 15) { Attack = new(12, 15), Delay = 1, Package = pb }); if (b2 != b) s.Squads.Add(new(1, b2, N(b2, 150 * strength), 39, 19) { Attack = new(12, 17), Delay = 1, Package = pb2 }); return s;
            }
            // Raise the enemy's strength until only good packages still win.
            var tries = Runner.Map(Enumerable.Range(0, 12).Select(k => .6f + k * .12f).ToList(), x => { var s = Make(x); return (S: s, Plain: Runner.Alone(s, t, _ => null).Win, Wins: known.Count(p => Runner.Alone(s, t, _ => p).Win)); });
            var fit = tries.Where(x => !x.Plain && x.Wins > 0).OrderBy(x => x.Wins).FirstOrDefault(); if (fit.S != null) made.Add(fit.S);
        }
        return made;
    }

    sealed record Rated(Package P, Outcome[] Got, float V) { public int Wins(int from, int to) => Got[from..to].Count(o => o.Win); }

    public static void Run(double seconds)
    {
        var t = new Tuning(); var sw = Stopwatch.StartNew(); var fights = Campaign.All.ToList();
        Console.WriteLine($"Part 1: the best answer to each fight, unattended with a plain attack order ({seconds * .45:0}s of searching)\n");
        Console.WriteLine($"{"fight",-18}{"solved",-8}{"sturdy",7}  {"one package",-12}{"different answers",18}  best answer");
        var answers = new List<Answer>();
        foreach (var s in fights)
        {
            var a = Solve(s, t, seconds * .45 / fights.Count); answers.Add(a);
            Console.WriteLine($"{s.Id,-18}{(a.Wins ? "yes" : "NO"),-8}{a.Sturdy,7:P0}  {(a.SingleWins ? "enough" : "not found"),-12}{a.Styles.Count,18}  {(a.Styles.Count > 0 ? a.Styles[0].Style : "-")}");
        }
        Console.WriteLine("\nsturdy: share of slightly shifted copies the best answer also wins. different answers: winners whose units spend their time on different things and that win at least half the shifted copies.\none package: whether giving every squad the same package was enough to win.");

        var known = Shipped().Concat(answers.SelectMany(a => a.Best!.Packs)).Concat(answers.SelectMany(a => a.Styles.SelectMany(x => x.Example.Packs))).Distinct().ToList();
        var extra = Matchups(t, 16, known); var all = fights.Concat(extra).ToList(); int nc = fights.Count, n = all.Count;
        Console.WriteLine($"\nPart 2: one package for every unit in all {nc} campaign fights and {extra.Count} generated ones (each generated fight is known to be winnable)\n");
        // Give up on a candidate as soon as it cannot reach the worst of the pool.
        Rated Rate(Package p, float floor)
        {
            var got = new Outcome[n]; float v = 0;
            for (int i = 0; i < n; i++) { got[i] = Runner.Alone(all[i], t, _ => p); v += Score(got[i]) * (i < nc ? 1.5f : 1); float left = 0; for (int j = i + 1; j < n; j++) left += j < nc ? 2.25f : 1.5f; if (v + left < floor) break; }
            return new(p, got, v);
        }
        var pool = new List<Rated>(); var todo = known.ToList(); int tried = 0, gen = 0; float bar = 0; var rng = new Random(77);
        while (true)
        {
            var rated = Runner.Map(todo, p => Rate(p, bar)); tried += todo.Count; pool.AddRange(rated);
            pool = pool.OrderByDescending(p => p.V).DistinctBy(p => (p.Wins(0, nc), p.Wins(nc, n), MathF.Round(p.V, 3))).Take(48).ToList(); if (pool.Count == 48) bar = pool[^1].V;
            if (sw.Elapsed.TotalSeconds >= seconds) break;
            gen++; todo = new(); var packs = pool.Select(p => p.P).Concat(known).ToList();
            for (int i = 0; i < Runner.Threads * 4; i++)
            {
                var r = new Random(gen * 7001 + i); if (r.Next(15) == 0) { todo.Add(Genes.Fresh(r)); continue; }
                var a = pool[r.Next(pool.Count)]; var b = pool[r.Next(pool.Count)]; todo.Add(Genes.Vary(r, (a.V > b.V ? a : b).P, packs));
            }
        }
        var best = pool.OrderByDescending(p => p.Wins(0, n)).ThenByDescending(p => p.V).First(); var camp = pool.OrderByDescending(p => p.Wins(0, nc)).ThenByDescending(p => p.V).First();
        void Tell(string what, Rated x)
        {
            Console.WriteLine($"{what}: wins {x.Wins(0, nc)} of {nc} campaign fights and {x.Wins(nc, n)} of {extra.Count} generated ones"); foreach (var l in Genes.Words(x.P, "    ")) Console.WriteLine(l);
            Console.WriteLine("  wins:  " + string.Join(", ", all.Where((_, i) => x.Got[i].Win).Select(s => s.Id))); Console.WriteLine("  loses: " + string.Join(", ", all.Where((_, i) => !x.Got[i].Win).Select(s => s.Id)) + "\n");
        }
        Tell("Best all-rounder", best); if (camp != best) Tell("Best in the campaign", camp);
        bool none = camp.Wins(0, nc) < nc;
        Console.WriteLine(none ? $"PASS: no single package won all {nc} campaign fights in {tried} packages tried." : $"FAIL: one package won all {nc} campaign fights.");
        Console.WriteLine($"{answers.Count(a => a.Wins)} of {nc} fights solved unattended. {Runner.Fights} fights in {sw.Elapsed.TotalSeconds:0}s on {Runner.Threads} threads.");
    }
}
