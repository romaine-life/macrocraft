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
        var groups = s.Squads.Where(q => q.Team == 0 && (q.Kind.IsSoldier() || q.Kind == UnitKind.Barracks)).Select(q => q.Group).Distinct().ToArray();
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
        foreach (var g in winners.GroupBy(p => Style(s, t, p.X)).Take(12))
        {
            var top = g.First().X; float st = Runner.Sturdy(s, t, q => top.For(q.Group)); if (st < .5f) continue;
            for (int k = 0; k < top.Packs.Length; k++) { int at = k; var old = top.Packs[k]; Setup With(Package p) => new(groups, top.Packs.Select((x, i) => i == at || ReferenceEquals(x, old) ? p : x).ToArray()); top = With(Prune(old, p => { var y = With(p); return Runner.Alone(s, t, q => y.For(q.Group)).Win && Enumerable.Range(1, 3).All(j => Runner.Alone(s, t, q => y.For(q.Group), (ulong)j, .4f).Win); })); }
            // Without the dead rules, two answers may turn out to be the same one.
            string style = Style(s, t, top); if (styles.All(x => x.Item1 != style)) styles.Add((style, top, Runner.Sturdy(s, t, q => top.For(q.Group))));
        }
        styles = styles.Where(x => x.Item3 >= .5f).OrderByDescending(x => x.Item3).ToList();
        var best = styles.Count > 0 ? styles[0].Item2 : winners.Count > 0 ? winners[0].X : pool.OrderByDescending(p => p.V).First().X;
        return new(s, best, winners.Count > 0, styles.Count > 0 ? styles[0].Item3 : Runner.Sturdy(s, t, q => best.For(q.Group)), winners.Any(p => p.X.Single), styles, tried);
    }

    /// <summary>
    /// Fights beyond the campaign: mixed armies at strengths where a plain attack-move loses but some known package wins,
    /// so failing one is always the package's fault and never the matchup's.
    /// </summary>
    public static List<Scenario> Matchups(Tuning t, int want, IReadOnlyList<Package> known)
    {
        UnitKind[] mine = [UnitKind.Rifle, UnitKind.Brawler, UnitKind.Lobber, UnitKind.Runner, UnitKind.Shieldbearer]; var made = new List<Scenario>(); var ideas = known.GroupBy(Genes.Text).Select(g => (P: g.First(), Times: g.Count())).ToList();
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
            // Raise the enemy's strength until only good packages still win. Rounding turns some strengths into the same fight, and where a plain attack wins there is no need to ask the packages.
            var steps = Enumerable.Range(0, 12).Select(k => Make(.6f + k * .12f)).DistinctBy(s => string.Join(",", s.Squads.Select(q => q.Count))).ToList(); var plain = Runner.Map(steps, s => Runner.Alone(s, t, _ => null).Win); var hard = steps.Where((_, k) => !plain[k]).ToList();
            var wins = Runner.Map(hard.SelectMany(s => ideas.Select(p => (S: s, p.P, p.Times))).ToList(), x => Runner.Alone(x.S, t, _ => x.P).Win ? x.Times : 0).Chunk(ideas.Count).Select(c => c.Sum()).ToList();
            var fit = hard.Zip(wins, (s, w) => (S: s, Wins: w)).Where(x => x.Wins > 0).OrderBy(x => x.Wins).FirstOrDefault(); if (fit.S != null) made.Add(fit.S);
        }
        return made;
    }

    /// <summary>Drops every rule and condition that makes no difference, so what is left can be read. Good means as good as before.</summary>
    static Package Prune(Package p, Func<Package, bool> good)
    {
        for (bool cut = true; cut;)
        {
            cut = false; var smaller = new List<Package>();
            for (int l = 0; l < 2; l++)
                for (int i = 0; i < (l == 0 ? p.Attack : p.Reflexes).Count; i++)
                {
                    var q = p.Clone(); (l == 0 ? q.Attack : q.Reflexes).RemoveAt(i); smaller.Add(q);
                    for (int c = 0; c < (l == 0 ? p.Attack : p.Reflexes)[i].When.Count; c++) { q = p.Clone(); (l == 0 ? q.Attack : q.Reflexes)[i].When.RemoveAt(c); smaller.Add(q); }
                }
            var ok = Runner.Map(smaller, good); int at = Array.IndexOf(ok, true); if (at >= 0) { p = smaller[at]; cut = true; }
        }
        return p;
    }

    static Package P(string name, params Rule[] r) => new() { Name = name, Attack = r.ToList(), AloneWithin = Package.UsualAlone };
    /// <summary>The plain ideas every fight should pull between, stripped to their simplest form.</summary>
    static List<Package> Ideas()
    {
        Condition reload = new(Cond.Reloading); Rule near = new(Act.AimNearest), shoot = new(Act.Shoot);
        Rule V(Act a, float v) => new(a, reload) { Value = v };
        var l = new List<Package> { P("Stand", near, shoot), P("Back 3", near, V(Act.BackAway, 3), shoot), P("Back 4.5", near, V(Act.BackAway, 4.5f), shoot), P("Back 6", near, V(Act.BackAway, 6), shoot), P("Back 9", near, V(Act.BackAway, 9), shoot), P("Step in 1.5", near, V(Act.Chase, 1.5f), shoot), P("Rifles first, in", new Rule(Act.AimType) { Type = UnitKind.Rifle }, V(Act.Chase, 1.5f), shoot), P("Surround", near, new(Act.Surround)), P("Flee", new Rule(Act.BackAway) { Value = 12 }, shoot) };
        foreach (var p in new[] { l[2], l[5] }) { var q = p.Clone(); q.Name += " + dodge"; q.Reflexes.Add(new(Act.Dodge, new Condition(Cond.ShellComing))); l.Add(q); }
        var u = P("All-rounder", new Rule(Act.AimType) { Type = UnitKind.Rifle }, V(Act.BackAway, 5.75f), shoot); u.Reflexes.Add(new(Act.Dodge)); l.Add(u); return l;
    }

    /// <summary>How simple and shipped packages do in each fight when every unit has one and nobody touches the keyboard.</summary>
    public static void Ship(string[] only)
    {
        bool quick = only.Contains("quick"); only = only.Where(x => x != "quick").ToArray(); var t = new Tuning(); var all = Campaign.All.Where(s => only.Length == 0 || only.Contains(s.Id)).ToList();
        Console.WriteLine($"Columns: {string.Join(", ", all.Select((s, i) => $"{i + 1} {s.Id}"))}\nW is a win and a digit how near a loss came (9 is close); then the share of shifted copies won.\n");
        Console.WriteLine($"{"package",-19}{"wins",5}{"shifted",8}  {string.Concat(all.Select((s, i) => $"{i + 1,8}"))}");
        void Row(string name, Func<Scenario, ulong, float, Outcome> play)
        {
            var got = Runner.Map(all.SelectMany(s => Enumerable.Range(0, 13).Select(k => (s, k))).ToList(), x => play(x.s, x.k == 0 ? 1 : (ulong)x.k, x.k == 0 ? 0 : .4f)).Chunk(13).ToArray();
            Console.WriteLine($"{name,-19}{got.Count(g => g[0].Win),5}{got.Count(g => g.Skip(1).Count(o => o.Win) >= 6),8}  {string.Concat(got.Select(g => $"{(g[0].Win ? "W" : ((int)Math.Min(9, g[0].Margin * 20)).ToString()),3}{g.Skip(1).Count(o => o.Win) / 12f,5:P0}"))}".Replace(" %", "%"));
        }
        Row("(worked answer)", (s, seed, jitter) => { var w = Solutions.Run(s, seed, jitter, null, Solutions.For[s.Id]); return new(w.Winner == 0, 0, w.Time); });
        Row("(untouched)", (s, seed, jitter) => Runner.Untouched(s, t, seed, jitter)); for (int g = 0; g < 2; g++) { int n = g; Row(n == 0 ? "(1st given, alone)" : "(2nd given, alone)", (s, seed, jitter) => Runner.Untouched(s, t, seed, jitter, _ => s.Given.ElementAtOrDefault(n))); }
        // Nobody presses a key at the very first moment: here the twelve copies are the same fight, begun a quarter of a second later each time.
        for (int g = 0; g < 2; g++) { int n = g; Row(n == 0 ? "(1st given, later)" : "(2nd given, later)", (s, k, jitter) => Runner.Alone(s, t, _ => s.Given.ElementAtOrDefault(n), 1, 0, null, jitter == 0 ? 0 : k * .25f)); } Row("(no package)", (s, seed, jitter) => Runner.Alone(s, t, _ => null, seed, jitter));
        for (int g = -1; g < 2; g++) { int n = g; Row(n < 0 ? "(all together)" : n == 0 ? "(together, 1st)" : "(together, 2nd)", (s, seed, jitter) => Runner.Alone(s, t, _ => n < 0 ? null : s.Given.ElementAtOrDefault(n), seed, jitter, together: true)); }
        foreach (var p in quick ? all.SelectMany(s => s.Given).DistinctBy(p => p.Name) : Ideas().Concat(Champions.All).Concat(Packages.Starter()).Concat([Packages.Behind(), Packages.Gunner()])) Row(p.Name, (s, seed, jitter) => Runner.Alone(s, t, _ => p, seed, jitter));
    }

    sealed record Rated(Package P, Outcome[] Got, float V) { public readonly int Wins = Got.Count(o => o.Win); public readonly string Key = string.Concat(Got.Select(o => o.Win ? '1' : '0')); }

    static void Answers(List<Scenario> fights, Tuning t, double seconds, List<Answer> answers)
    {
        Console.WriteLine($"{"fight",-18}{"solved",-8}{"sturdy",7}  {"one package",-12}{"different answers",18}  best answer");
        foreach (var s in fights)
        {
            var a = Solve(s, t, seconds / fights.Count); answers.Add(a);
            Console.WriteLine($"{s.Id,-18}{(a.Wins ? "yes" : "NO"),-8}{a.Sturdy,7:P0}  {(a.SingleWins ? "enough" : "not found"),-12}{a.Styles.Count,18}  {(a.Styles.Count > 0 ? a.Styles[0].Style : "-")}");
        }
        foreach (var a in answers) { Console.WriteLine($"\n{a.Fight.Id}: {a.Styles.Count} different answers from {a.Tried} tried"); foreach (var (style, x, st) in a.Styles.Take(3)) { Console.WriteLine($"  {style} ({st:P0} of shifted copies)"); foreach (var g in x.Groups.Zip(x.Packs).DistinctBy(z => z.Second)) { if (!x.Single) Console.WriteLine($"    group {g.First}:"); foreach (var l in Genes.Words(g.Second, "      ")) Console.WriteLine(l); } } }
        Console.WriteLine("\nsturdy: share of slightly shifted copies the best answer also wins. different answers: winners whose units spend their time on different things and that win at least half the shifted copies.\none package: whether giving every squad the same package was enough to win.");

    }

    public static void Fights(double seconds, string[] only)
    {
        var fights = Campaign.All.Where(s => only.Length == 0 || only.Contains(s.Id)).ToList(); Console.WriteLine($"The best answer to each fight, unattended with a plain attack order ({seconds:0}s of searching)\n"); Answers(fights, new(), seconds, new());
    }

    /// <summary>How many fights one package for everybody may win at most. Set by the lead on 2026-12-24.</summary>
    public const int FixedGoal = 7, ShiftedGoal = 6;

    /// <param name="harder">Hunt over the harder fights instead of the campaign. There the bar is half of them.</param>
    public static void Run(double seconds, bool answersToo = true, bool harder = false)
    {
        var t = new Tuning(); var sw = Stopwatch.StartNew(); var fights = (harder ? Challenges.All : Campaign.All).ToList(); int fixedGoal = harder ? fights.Count / 2 : FixedGoal, shiftedGoal = harder ? fights.Count / 2 : ShiftedGoal;
        var answers = new List<Answer>(); if (answersToo) { Console.WriteLine($"The best answer to each fight, unattended with a plain attack order ({seconds * .45:0}s of searching)\n"); Answers(fights, t, seconds * .45, answers); } else seconds /= .55;
        // Every idea found so far seeds the hunt, and so do the worked answers and Kites of every length.
        var known = Shipped().Concat(Contenders.All).Concat(Champions.All).Concat(Solutions.For.Values.SelectMany(x => x).Select(x => x.Package!).Concat(harder ? ChallengeSolutions.For.Values.SelectMany(x => x).Select(x => x.Package!) : []).Where(p => p != null)).Concat(Enumerable.Range(4, 9).Select(k => Packages.Kite(k * .75f))).Concat(answers.SelectMany(a => a.Best!.Packs)).Concat(answers.SelectMany(a => a.Styles.SelectMany(x => x.Example.Packs))).Distinct().ToList();
        Console.WriteLine($"\nOne package for every unit in all {fights.Count} fights ({seconds * .55:0}s of searching)\n"); var hunt = Stopwatch.StartNew();
        // Hardest fights first, so a candidate that cannot reach the worst of the pool is dropped early.
        int nc = fights.Count; var lost = new int[nc]; var order = Enumerable.Range(0, nc).ToArray(); var pool = new List<Rated>(); int tried = 0; float bar = 0; var gate = new object(); var queue = new Queue<Package>(known);
        // Breeding makes the same package again now and then, and its fights would only come out the same again.
        var played = new System.Collections.Concurrent.ConcurrentDictionary<(int Fight, string Package), Outcome>(); Outcome Play(int i, Package p, string text) => played.GetOrAdd((i, text), _ => Runner.Alone(fights[i], t, _ => p));
        Rated? Rate(Package p)
        {
            var got = new Outcome[nc]; float v = 0; int left = nc; string text = Genes.Text(p);
            foreach (int i in order) { got[i] = Play(i, p, text); if (!got[i].Win) Interlocked.Increment(ref lost[i]); v += Score(got[i]); if (v + --left * 1.5f < bar) return null; }
            return new(p, got, v);
        }
        Runner.Everyone(() =>
        {
            while (true)
            {
                Package p;
                lock (gate)
                {
                    if (queue.Count > 0) p = queue.Dequeue();
                    else
                    {
                        if (hunt.Elapsed.TotalSeconds >= seconds * .55) return;
                        var r = new Random(tried * 7001 + 13);
                        if (pool.Count == 0 || r.Next(15) == 0) p = Genes.Fresh(r); else { var a = pool[r.Next(pool.Count)]; var b = pool[r.Next(pool.Count)]; p = Genes.Vary(r, (a.V > b.V ? a : b).P, r.Next(2) == 0 ? known : pool.Select(x => x.P).ToList()); }
                    }
                    tried++;
                }
                var got = Rate(p); if (got == null) continue;
                lock (gate)
                {
                    // One seat per pattern of wins and losses keeps different ideas alive.
                    string key = got.Key; int same = pool.FindIndex(x => x.Key == key); if (same >= 0) { if (pool[same].V < got.V) pool[same] = got; } else pool.Add(got);
                    if (pool.Count > 60) { pool.Remove(pool.MinBy(x => x.V)!); bar = pool.Min(x => x.V); }
                    order = Enumerable.Range(0, nc).OrderByDescending(i => lost[i]).ToArray();
                }
            }
        });
        var top = pool.OrderByDescending(p => p.Wins).ThenByDescending(p => p.V).Take(3).ToList(); var best = top[0];
        top = top.Select(x => { var p = Prune(x.P, q => { string text = Genes.Text(q); for (int i = 0; i < nc; i++) if (x.Got[i].Win && !Play(i, q, text).Win) return false; return true; }); string last = Genes.Text(p); return new Rated(p, fights.Select((_, i) => Play(i, p, last)).ToArray(), x.V); }).OrderByDescending(x => x.Wins).ToList(); best = top[0]; int shiftedBest = 0;
        var extra = Matchups(t, 16, known);
        foreach (var x in top)
        {
            var other = Runner.Map(extra, s => Runner.Alone(s, t, _ => x.P).Win); var sturdy = fights.Select(s => Runner.Sturdy(s, t, _ => x.P, 12)).ToArray(); shiftedBest = Math.Max(shiftedBest, sturdy.Count(v => v >= .5f));
            Console.WriteLine($"{(x == best ? "Best" : "Next")}: wins {x.Wins} of {nc} fights (and {sturdy.Count(v => v >= .5f)} of {nc} when they are slightly shifted), and {other.Count(w => w)} of {extra.Count} generated ones that are known to be winnable"); foreach (var l in Genes.Words(x.P, "    ")) Console.WriteLine(l);
            Console.WriteLine("  wins:  " + string.Join(", ", fights.Where((_, i) => x.Got[i].Win).Select((s, _) => $"{s.Id}"))); Console.WriteLine("  loses: " + string.Join(", ", fights.Where((_, i) => !x.Got[i].Win).Select(s => s.Id)) + "\n");
        }
        Console.WriteLine("How often each fight beat a package that got as far as it: " + string.Join(", ", fights.Select((s, i) => $"{s.Id} {lost[i]}")));
        Console.WriteLine($"{(best.Wins < nc ? "PASS" : "FAIL")}: the best package found wins {best.Wins} of {nc} fights. A hunt can only show that a strong package exists, never that none does: {tried} packages tried.");
        Console.WriteLine($"{(best.Wins <= fixedGoal && shiftedBest <= shiftedGoal ? "GOAL MET" : "GOAL NOT MET")}: the goal is at most {fixedGoal} fixed fights and {shiftedGoal} shifted ones; the packages above reach {best.Wins} and {shiftedBest}.");
        Console.WriteLine($"{(answersToo ? $"{answers.Count(a => a.Wins)} of {nc} fights solved unattended. " : "")}{Runner.Fights} fights in {sw.Elapsed.TotalSeconds:0}s on {Runner.Threads} threads.");
    }
}
