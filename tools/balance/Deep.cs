using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>Two searches for fights that must not be solved by one package: a fast hunt for the package that wins most of them, and what each squad of one fight can do with.</summary>
public static class Deep
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Condition No(float d) => C(Cond.NoEnemyWithin, d);
    static Condition Re => C(Cond.Reloading);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Rule T(Act a, UnitKind k, params Condition[] w) => new(a, w) { Type = k };
    static Package P(string name, params Rule[] r) => new() { Name = name, Attack = r.ToList() };
    static Package D(Package p) { p.Reflexes.Add(R(Act.Dodge)); return p; }

    /// <summary>A package of its own for each squad: tries every mix from a short list and shows which packages work on which road.</summary>
    public static void Mixes(string id)
    {
        var s = Campaign.All.First(x => x.Id == id); var t = new Tuning(); var groups = s.Squads.Where(q => q.Team == 0 && q.Kind.IsSoldier()).Select(q => (q.Group, q.Kind)).Distinct().ToArray();
        Package Named(string n, Package p) { p = p.Clone(); p.Name = n; return p; }
        var guard = Packages.Guard(5); guard.Reflexes.Add(R(Act.Dodge)); guard.Name = "Guard+dodge"; var stay = D(P("Stay put", R(Act.AimNearest), R(Act.HoldStill, No(5.5f)), V(Act.Chase, 1.5f, Re), V(Act.BackAway, 1.5f, Re), R(Act.Shoot)));
        var kiteHome = D(P("Kite, 5 out", R(Act.AimNearest), R(Act.BackToSpot, C(Cond.FarFromSpot, 5), No(5)), V(Act.BackAway, 4.5f, Re), R(Act.Shoot)));
        List<Package> shooters = [Named("Kite", Packages.Kite()), Named("Press", Packages.Press()), guard, stay, kiteHome, .. Solutions.For[id].Where(x => x.Package != null).Select((x, i) => Named($"Answer {i + 1}", x.Package!)), .. Contenders.Plain.Where(p => p.Name is "Universal" or "Strong/weak" or "Step in+dodge"), .. Contenders.Merged.Where(p => p.Name is "Merged A" or "Merged D"), .. Contenders.Found.Take(2), .. Contenders.Counters.Where(p => p.Name is "Counter B")], melee = [Packages.Encircle(), Named("Rush", P("", R(Act.AimWeakest), R(Act.Shoot))), Named("Runners at rifles", P("", T(Act.AimType, UnitKind.Rifle), R(Act.Shoot)))];
        IEnumerable<Package[]> All(int g) { if (g == groups.Length) { yield return new Package[groups.Length]; yield break; } foreach (var rest in All(g + 1)) foreach (var p in groups[g].Kind == UnitKind.Rifle ? shooters : melee) { var c = (Package[])rest.Clone(); c[g] = p; yield return c; } }
        var mixes = All(0).ToList(); bool Win(Package[] m, int k) => Runner.Alone(s, t, q => { int i = Array.FindIndex(groups, x => x.Group == q.Group); return i < 0 ? null : m[i]; }, k == 0 ? 1 : (ulong)k, k == 0 ? 0 : .4f).Win;
        // Three shifted copies first; only mixes that win two of them get the full dozen.
        var first = Runner.Map(mixes, m => Enumerable.Range(0, 4).Count(k => Win(m, k))); var good = mixes.Where((_, i) => first[i] >= 3).ToList();
        var full = Runner.Map(good, m => (M: m, Fixed: Win(m, 0), Share: Enumerable.Range(1, 12).Count(k => Win(m, k)) / 12f)).Where(x => x.Share >= .5f).OrderByDescending(x => x.Share).ToList();
        Console.WriteLine($"{id}: {full.Count} of {mixes.Count} mixes win at least half the shifted copies; {full.Count(x => x.M.Distinct().Count() == 1)} of those use one package for everybody"); for (int g = 0; g < groups.Length; g++) Console.WriteLine($"  squad {groups[g].Group} can use: " + string.Join(", ", full.GroupBy(x => x.M[g].Name).Select(x => $"{x.Key} ({x.Max(y => y.Share) * 100:0}%)")));
        foreach (var x in full.Take(8)) Console.WriteLine($"    {(x.Fixed ? "W" : "-")} {x.Share * 100,3:0}%  " + string.Join("  /  ", x.M.Select(p => p.Name)));
    }

    /// <summary>
    /// A faster hunt for one package that wins everything. It starts from every package known, hand-written ones included, plays the long base fight last,
    /// and drops a candidate as soon as it cannot come within two of the best. With copies, a fight counts as won when most of the fixed fight and its shifted copies are.
    /// </summary>
    public static void Hunt(double seconds, int copies)
    {
        var t = new Tuning(); var fights = Campaign.All.OrderBy(s => s.Id == "home-fire" ? 1 : 0).ToList(); int n = fights.Count, tried = 0, best = 0; var lost = new int[n]; var gate = new object(); var clock = System.Diagnostics.Stopwatch.StartNew();
        var seeds = Search.Shipped().Concat(Contenders.All).Concat(Champions.All).Concat(Solutions.For.Values.SelectMany(x => x).Select(x => x.Package!).Where(p => p != null)).Distinct().ToList();
        var queue = new Queue<Package>(seeds); var pool = new List<(Package P, int Wins, float V, string Key)>();
        Runner.Everyone(() =>
        {
            while (clock.Elapsed.TotalSeconds < seconds)
            {
                Package p; int[] order; int floor;
                lock (gate)
                {
                    if (queue.Count > 0) p = queue.Dequeue();
                    else
                    {
                        var r = new Random(tried * 7919 + 17 + copies);
                        if (pool.Count == 0 || r.Next(20) == 0) p = Genes.Fresh(r); else { var a = pool[r.Next(pool.Count)]; var b = pool[r.Next(pool.Count)]; p = Genes.Vary(r, (a.V > b.V ? a : b).P, r.Next(2) == 0 ? seeds : pool.Select(x => x.P).ToList()); }
                    }
                    tried++; floor = best - 2; order = Enumerable.Range(0, n - 1).OrderByDescending(i => lost[i]).Append(n - 1).ToArray();
                }
                int wins = 0, losses = 0; float v = 0; var key = new char[n]; bool dropped = false;
                foreach (int i in order)
                {
                    int won = 0; float m = 0; for (int k = 0; k <= copies; k++) { var o = Runner.Alone(fights[i], t, _ => p, k == 0 ? 1 : (ulong)(k + 40), k == 0 ? 0 : .4f); if (o.Win) won++; m += o.Margin; }
                    bool ok = won * 2 > copies + 1; key[i] = ok ? '1' : '0'; v += (ok ? 1 : 0) + (won + m) / (copies + 1) * .25f;
                    if (ok) wins++; else { losses++; Interlocked.Increment(ref lost[i]); if (n - losses < floor) { dropped = true; break; } }
                }
                if (dropped) continue;
                lock (gate)
                {
                    string kk = new(key); int same = pool.FindIndex(x => x.Key == kk); if (same >= 0) { if (pool[same].V < v) pool[same] = (p, wins, v, kk); } else pool.Add((p, wins, v, kk));
                    if (pool.Count > 40) pool.Remove(pool.MinBy(x => x.V)); best = Math.Max(best, wins);
                }
            }
        });
        Console.WriteLine($"{tried} packages tried in {clock.Elapsed.TotalSeconds:0}s, {(copies == 0 ? "on the fixed fights" : $"each fight as it is and {copies} shifted copies, most of them to be won")}\n");
        foreach (var x in pool.OrderByDescending(x => x.Wins).ThenByDescending(x => x.V).Take(4))
        {
            var fixedOnes = Runner.Map(fights, s => Runner.Alone(s, t, _ => x.P).Win); var shifted = fights.Select(s => Runner.Sturdy(s, t, _ => x.P, 12)).ToArray();
            Console.WriteLine($"{x.P.Name}: {fixedOnes.Count(w => w)} fixed, {shifted.Count(f => f >= .5f)} shifted"); foreach (var l in Genes.Words(x.P, "    ")) Console.WriteLine(l);
            Console.WriteLine("  " + string.Join("  ", fights.Select((s, i) => $"{s.Id} {(fixedOnes[i] ? "W" : "-")}{shifted[i] * 100:0}")) + "\n");
        }
        Console.WriteLine("Lost most often: " + string.Join(", ", fights.Select((s, i) => (s.Id, lost[i])).OrderByDescending(x => x.Item2).Select(x => $"{x.Id} {x.Item2}")) + $"\n{Runner.Fights} fights in {clock.Elapsed.TotalSeconds:0}s");
    }
}
