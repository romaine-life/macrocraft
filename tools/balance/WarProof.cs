using System.Diagnostics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

// Is the short war a war? No single package may win too many of the seven fights, the right one has to win each of them,
// which rule is taken has to matter, and better players have to get further.
public static partial class WarReport
{
    /// <summary>A war of this army with one of the two last fights ahead: the one for somebody who gave ground and jumped, or the one for somebody who did neither.</summary>
    static ShortWar Shown(int army, bool ground) { var w = ShortWar.New(army); var h = new Habit { Shots = 9, Back = ground ? 1 : 0, Dodge = ground ? 1 : 0 }; for (int i = 0; i < ShortWar.Fights - 1; i++) w.Shown.Add(new() { [w.Main] = h }); w.Round = ShortWar.Fights - 1; return w; }
    /// <summary>The fights as columns. The last one comes twice, once for each habit it answers.</summary>
    static (string Name, Scenario S)[] Columns(int army, Tuning t) { var a = Shown(army, true); var b = Shown(army, false); string F(Flag f) => f switch { Flag.Hound => "+H", Flag.Ram => "+R", _ => "" }; return Enumerable.Range(0, 6).Select(i => ($"{i + 1} {ShortWar.Enemies[i].Id}{F(a.FlagOf(i))}", a.Fight(t, i))).Append(($"7 gave{F(a.FlagOf(6))}", a.Fight(t, 6))).Append(($"7 stood{F(b.FlagOf(6))}", b.Fight(t, 6))).ToArray(); }
    /// <summary>Every rule that can be owned before a fight, the army's own first. Distances can be changed at any time, so backing away comes in three sizes.</summary>
    static List<Rule> Pool(int army, int before)
    {
        var w = ShortWar.New(army); var l = new List<Rule> { w.Own }; for (int i = 0; i < Math.Min(before, 6); i++) foreach (var p in w.Packs(i).Values) foreach (var r in WarRules.Worth(p)) if (!l.Any(x => WarRules.Same(x, r))) l.Add(r);
        foreach (var r in l.Where(r => r.Do == Act.BackAway && r.When.Any(c => c.Kind == Cond.Reloading) && r.When.Count == 1).ToList()) foreach (float v in new[] { 3f, 4.5f, 5.75f }) if (v != r.Value) { var c = r.Clone(); c.Value = v; l.Add(c); } return l;
    }
    /// <summary>Whom to aim at, what to do and what to jump for, in every mix: at most one of each and a second thing to do, three rules in all.</summary>
    static List<List<Rule>> Mixes(List<Rule> pool)
    {
        var aims = pool.Where(r => r.IsAim).Cast<Rule?>().Prepend(null).ToList(); var reflexes = pool.Where(WarRules.IsReflex).Cast<Rule?>().Prepend(null).ToList(); var dos = pool.Where(r => !r.IsAim && !WarRules.IsReflex(r)).Cast<Rule?>().Prepend(null).ToList();
        return (from a in aims from d in dos from x in reflexes select new[] { a, d, x }.Where(r => r != null).Select(r => r!).ToList()).ToList();
    }
    static string Say(IEnumerable<Rule> l) => string.Join(" / ", l.Select(r => { var n = (Rule)r; string v = n.Value > 0 ? $" {n.Value:0.##}" : n.When.FirstOrDefault(c => c.Kind == Cond.HealthBelow) is { } c ? $" {c.Value}%" : ""; return n.Do + (n.Type == null ? "" : " " + n.Type) + v; })) is { Length: > 0 } s ? s : "nothing extra";

    sealed class Row { public List<Rule> A = [], B = []; public required Dictionary<UnitKind, Way> Ways; public int[] Of = []; public float[] Win = [], Left = [], Secs = []; public float Rate(int f) => Win[f] / Math.Max(1, Of[f]); public float Mean(int f) => Left[f] / Math.Max(1, Of[f]); }

    static int Table(int only, int starts, float secs)
    {
        var t = new Tuning(); bool good = true; foreach (int army in Enumerable.Range(0, ShortWar.Starts.Length).Where(i => only < 0 || i == only)) good &= One(army, t, starts, only < 0 ? secs / ShortWar.Starts.Length : secs); return good ? 0 : 1;
    }
    static bool One(int army, Tuning t, int starts, float secs)
    {
        var clock = Stopwatch.StartNew(); long fights = Runner.Fights; var cols = Columns(army, t); int F = cols.Length; var w = ShortWar.New(army); var kinds = w.Army(6).Select(a => a.Kind).ToArray(); var others = kinds.Skip(1).ToArray(); var pool = Pool(army, 6);
        Row New(List<Rule> a, List<Rule> b) { var pa = WarRules.Package("First", a); var pb = WarRules.Package("Second", b); return new() { A = a, B = b, Ways = kinds.ToDictionary(k => k, k => Way.Of(others.Contains(k) ? pb : pa)), Of = new int[F], Win = new float[F], Left = new float[F], Secs = new float[F] }; }
        // Everybody else runs nothing extra, or the main squad's package, at first; other pairs are tried around the best of these.
        var rows = Mixes(pool).SelectMany(m => m.Count == 0 || others.Length == 0 ? [New(m, [])] : new[] { New(m, []), New(m, m) }).ToList();
        void Play1(IEnumerable<(Row R, int F)> what) { var jobs = what.ToList(); var got = Runner.Map(jobs, j => Play(cols[j.F].S, t, j.R.Ways, (ulong)(j.R.Of[j.F] + 1))); for (int i = 0; i < jobs.Count; i++) { var (r, f) = jobs[i]; if (got[i].Win) r.Win[f]++; r.Left[f] += got[i].Left; r.Secs[f] += got[i].Secs; r.Of[f]++; } }
        IEnumerable<(Row, int)> All(IEnumerable<Row> l) => l.SelectMany(r => Enumerable.Range(0, F).Select(f => (r, f)));
        // The last fight is the one that answers what this package shows.
        int Seventh(Row r) => r.Ways[w.Main].First is { } p && (army == 1 ? p.Reflexes.Any(x => x.Do == Act.Dodge) : p.Attack.Any(x => x.Do == Act.BackAway && x.When.Any(c => c.Kind == Cond.Reloading))) ? 6 : 7;
        IEnumerable<int> Seven(Row r) => Enumerable.Range(0, 6).Append(Seventh(r)); int Won(Row r) => Seven(r).Count(f => r.Rate(f) >= .5f); float Sum(Row r) => Seven(r).Sum(r.Rate); List<Row> Best(IEnumerable<Row> l, int n) => l.OrderByDescending(Sum).ThenByDescending(r => Seven(r).Sum(f => r.Mean(f))).Take(n).ToList();
        var owned = Enumerable.Range(0, F).Select(f => Pool(army, Math.Min(f, 6))).ToArray(); bool Own(int f, List<Rule> l) => l.All(x => owned[f].Any(y => WarRules.Same(x, y))); List<Row> Top(int f, int n) => rows.Where(r => Own(f, r.A) && Own(f, r.B)).OrderByDescending(r => (r.Win[f] + .5f) / (r.Of[f] + 1)).ThenByDescending(r => r.Mean(f)).Take(n).ToList();
        Play1(All(rows)); Play1(All(Best(rows, 14)).Concat(Enumerable.Range(0, F).SelectMany(f => Top(f, 5).Select(r => (r, f)))).Distinct());
        var more = Best(rows, 4).SelectMany(r => Best(rows, 40).Select(x => x.A).Where(a => a.Count > 0 && !ReferenceEquals(a, r.A)).Distinct().Take(3).Select(b => New(r.A, b))).ToList(); if (more.Count > 0) { Play1(All(more)); Play1(All(more)); rows.AddRange(more); }
        Play1(All(Best(rows, 6).Where(r => r.Of.Min() < 3)));
        // From here on the best pairs play all seven, and the best answers to each fight only that one.
        double lap = 1; int done = 0; while (clock.Elapsed.TotalSeconds + lap < secs) { double b = clock.Elapsed.TotalSeconds; var next = All(Best(rows, 3)).Concat(Enumerable.Range(0, F).SelectMany(f => Top(f, 2).Select(r => (r, f)))).Distinct().Where(x => x.Item1.Of[x.Item2] < starts).ToList(); if (next.Count == 0) break; Play1(next); lap = clock.Elapsed.TotalSeconds - b; done++; }
        string Cells(Func<int, float> v) => string.Concat(Enumerable.Range(0, F).Select(f => $"{100 * v(f),10:0}")); var right = Enumerable.Range(0, F).Select(f => Top(f, 1).First()).ToArray(); var best = Best(rows.Where(r => r.Of.Min() >= 3), 4);
        Console.WriteLine($"\n{ShortWar.Starts[army].Name}: {Troop.List(w.Army(0))}{string.Concat(Enumerable.Range(1, 6).Select(i => w.News(i)).Where(x => x != "").Select(x => "; " + x))}. Wins in 100, nobody steering.\n{"",-56}{string.Concat(cols.Select(c => $"{c.Name,10}"))}  won of 7, starts");
        foreach (var r in best) Console.WriteLine($"{"  " + Say(r.A) + (r.B.Count > 0 ? "  AND  " + Say(r.B) : ""),-56}{Cells(r.Rate)}   {Won(r)} ({Sum(r):0.0}), {r.Of.Min()}");
        Console.WriteLine($"{"  the right choice, with rules owned by then",-56}{Cells(f => right[f].Rate(f))}\n{"  army left with it",-56}{Cells(f => right[f].Mean(f))}\n{"  seconds",-56}{string.Concat(Enumerable.Range(0, F).Select(f => $"{right[f].Secs[f] / right[f].Of[f],10:0}"))}\n{"  starts",-56}{string.Concat(Enumerable.Range(0, F).Select(f => $"{right[f].Of[f],10}"))}");
        for (int f = 0; f < F; f++) Console.WriteLine($"    {cols[f].Name,-10} {Say(right[f].A) + (right[f].B.Count > 0 ? "  AND  " + Say(right[f].B) : "")}");
        int most = best.Max(Won); float least = Enumerable.Range(0, F).Min(f => right[f].Rate(f)); Console.WriteLine($"  The best pair that never swaps wins {most} of 7 (at most 4 wanted). The right choice wins every fight at least {100 * least:0}% of the time (75 wanted). {rows.Count} pairs, {Runner.Fights - fights} fights in {clock.Elapsed.TotalSeconds:0}s"); return most <= 4 && least >= .75f;
    }

    // ---------------------------------------------------------------- whole wars

    enum Who { OneKey, Casual, Good, WorstRule }
    /// <summary>
    /// A whole war. One key: takes the first rule on offer, and everybody is on the first key. Casual: takes any rule, tries one key for the main squad and the other one after a loss.
    /// Good: looks at the picture of the next fight for every rule and key, once each, and for every way of dealing out the two keys. The last one plays like the good one, but always takes the rule that looks worst.
    /// </summary>
    static (int Beaten, bool Won, int Asked) War(int army, Who who, int salt, Tuning t)
    {
        var w = ShortWar.New(army); var r = new Random(salt * 977 + (int)who * 31 + army); ulong seed = (ulong)(salt * 1000 + 100); Dictionary<UnitKind, int>? deal = null; int asked = 0;
        Dictionary<UnitKind, Way> Ways(Package a, Package b, Dictionary<UnitKind, int> d) => d.ToDictionary(x => x.Key, x => Way.Of(x.Value == 0 ? a : b));
        IEnumerable<Dictionary<UnitKind, int>> Deals(UnitKind[] ks) => Enumerable.Range(0, 1 << ks.Length).Select(m => ks.Select((k, i) => (k, v: m >> i & 1)).ToDictionary(x => x.k, x => x.v)).Where(d => ks.Length < 3 || d[ks[1]] == d[ks[2]] || d[ks[0]] == d[ks[1]]);
        float Look(Scenario s, Package a, Package b, Dictionary<UnitKind, int> d, int looks) { float x = 0; for (int i = 0; i < looks; i++) { asked++; var e = Play(s, t, Ways(a, b, d), (ulong)(salt * 7 + i + 1)); x += (e.Win ? 1 : 0) + e.Left; } return x / looks; }
        while (!w.Over)
        {
            var s = w.Fight(t); var ks = w.Army(w.Round).Select(a => a.Kind).ToArray(); var a0 = w.Key(0); var b0 = w.Key(1);
            if (who == Who.OneKey) deal = ks.ToDictionary(k => k, _ => 0);
            else if (who == Who.Casual) { if (deal == null || deal.Count != ks.Length) deal = ks.ToDictionary(k => k, _ => r.Next(2)); }
            else deal ??= Deals(ks).OrderByDescending(d => Look(s, a0, b0, d, 2)).First();
            var eyes = new Spectator(0, t); var end = Play(s, t, Ways(a0, b0, deal), seed++, null, eyes);
            if (!end.Win)
            {
                w.Lose(); if (who == Who.Casual) { var k = r.Next(3) == 0 ? ks[r.Next(ks.Length)] : ks[0]; deal[k] = 1 - deal[k]; }
                else if (who != Who.OneKey) { var last = deal; deal = Deals(ks).Where(d => d.Any(x => last[x.Key] != x.Value)).OrderByDescending(d => Look(s, a0, b0, d, 2)).First(); } continue;
            }
            w.Win(eyes.Habits()); if (w.Over) break; var spoils = w.Spoils(); if (spoils.Count == 0) { w.Leave(); deal = null; continue; }
            if (who == Who.OneKey) w.Take(spoils[0], 0, ShortWar.Places - 1);
            else if (who == Who.Casual) { int key = r.Next(2); if (!w.Room(key)) key = 1 - key; w.Take(spoils[r.Next(spoils.Count)], key, r.Next(ShortWar.Places)); }
            else
            {
                // Watches the next fight once with each rule on each key, the main squad on that key and the rest on either.
                var next = Peek(w, t); var nk = w.Army(w.Round + 1).Select(a => a.Kind).ToArray(); var tries = new List<(Rule R, int Key, int Gone, float V)>();
                foreach (var rule in spoils) foreach (int key in new[] { 0, 1 }) foreach (int gone in w.Room(key) || w.Clash(key, rule) >= 0 ? [-1] : who == Who.Good ? [r.Next(3), 2] : new[] { 2 })
                { var pa = key == 0 ? w.With(0, rule, gone) : w.Key(0); var pb = key == 1 ? w.With(1, rule, gone) : w.Key(1); float v = new[] { key, 1 - key }.Max(o => Look(next, pa, pb, nk.ToDictionary(k => k, k => k == nk[0] ? key : o), 1)); tries.Add((rule, key, gone, v + r.NextSingle() * .02f + (w.Room(key) ? .05f : 0))); }
                var pick = who == Who.WorstRule ? tries.GroupBy(x => x.R).MinBy(g => g.Max(x => x.V))!.MaxBy(x => x.V) : tries.MaxBy(x => x.V); w.Take(pick.R, pick.Key, pick.Gone);
            }
            deal = null;
        }
        return (w.Won ? ShortWar.Fights : w.Round, w.Won, asked);
    }
    /// <summary>The fight after the one just won, before a rule has been taken for it.</summary>
    static Scenario Peek(ShortWar w, Tuning t) { int r = w.Round; bool owed = w.Owed; w.Round++; w.Owed = false; var s = w.Fight(t); w.Round = r; w.Owed = owed; return s; }

    static int Wars(int only, int wars)
    {
        var t = new Tuning(); Console.WriteLine($"Fights won of 7, {wars} wars each, two losses allowed, nobody steering, no luck of the draw but a slightly shifted start for every try\n{"",-14}{"one key",12}{"casual",12}{"good",12}{"worst rule",12}");
        foreach (int army in Enumerable.Range(0, ShortWar.Starts.Length).Where(i => only < 0 || i == only))
        {
            var jobs = Enum.GetValues<Who>().SelectMany(p => Enumerable.Range(1, wars).Select(i => (Who: p, Salt: i))).ToList(); var got = Runner.Map(jobs, j => War(army, j.Who, j.Salt, t)); var by = jobs.Zip(got).GroupBy(x => x.First.Who).ToDictionary(g => g.Key, g => g.Select(x => x.Second).ToList());
            Console.WriteLine($"{ShortWar.Starts[army].Name,-14}{string.Concat(Enum.GetValues<Who>().Select(p => $"{$"{by[p].Average(x => x.Beaten):0.0} ({100 * by[p].Count(x => x.Won) / wars}%)",12}"))}"); foreach (var p in Enum.GetValues<Who>()) Console.WriteLine($"    {p,-10} ended after {string.Join(" ", Enumerable.Range(0, 8).Select(n => $"{n}:{by[p].Count(x => x.Beaten == n)}"))}");
        }
        Console.WriteLine($"In brackets: whole wars won. {Runner.Fights} fights"); return 0;
    }
}
