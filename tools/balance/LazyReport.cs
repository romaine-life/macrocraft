using System.Diagnostics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>The best that somebody does who never opens the package editor, and how much one edited package changes that. For fights that ask for a rule of the player's own.</summary>
public static class LazyReport
{
    public const float Most = .35f, WithEdit = .85f;
    public const string Help = """
        lazy <fight> [tries]                        the best that somebody does who never opens the package editor. PASS is under 35 %.
        lazy <fight> with "<package>" [for <squad>] the same plain orders with one edited package, and beside it the package as it was
            <package> is a name, or a package as text ("Kite [M1:...]"), or a name with changes after it. The names of the rule pieces are in sim/Package.cs:
              "Long leash; 20 -> 6"                                                                a number, a kind of unit or a rule piece in place of another
              "Shield breaker; shieldbearer -> rifle"
              "Never dodge; + reflex Dodge if ShellComing and EnemyAimedStraightInARow 1"          one more rule, at the top
              "Hold the line; + attack 3 BackAway 4.5 if Reloading and TargetIs Brawler"           one more rule in third place
              "Always dodge; reflex 1 if EnemyAimedStraightInARow 1"                               one more condition for a rule
              "Kite; - attack 2; alone within 8"                                                   a rule less; left alone like Attack, once somebody is within 8
          shelf                                     also what the lists offer besides: packages no fight hands out, and those of beaten enemies
          wide 0.5 | wide 3                         look less hard and quicker, or harder and slower
        """;

    public static int Run(string[] args)
    {
        var s = args.Length == 0 ? null : Play.Fights().FirstOrDefault(x => x.Id == args[0]); if (s == null) { Console.WriteLine(Help); return 1; }
        var clock = Stopwatch.StartNew(); int tries = 40; float wide = 1; bool shelf = false; Package? edit = null; int squad = 0;
        for (int i = 1; i < args.Length; i++) switch (args[i])
        {
            case "with": if (++i >= args.Length) { Console.WriteLine(Help); return 1; } edit = Read(s, args[i], out string wrong); if (edit == null) { Console.WriteLine(wrong); return 1; } break;
            case "for": squad = int.Parse(args[++i]); break; case "shelf": shelf = true; break; case "wide": wide = float.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break; default: tries = int.Parse(args[i]); break;
        }
        var packs = shelf ? LazyPlayer.OnShelf(s) : LazyPlayer.OnKeys(s); if (edit != null) return With(s, packs, edit, squad, tries, wide, clock);
        var me = new LazyPlayer(s, packs); Console.WriteLine($"{s.Id}: the best that somebody does who never opens the package editor. On the keys: {string.Join(", ", packs.Select(p => p.Name))}.");
        var all = me.Search(tries, null, true, wide); var best = all[0];
        Console.WriteLine($"\n{(best.Share < Most ? "PASS" : "FAIL")}  {best.Share:P0} of {best.Of} fresh tries. PASS is under {Most:P0}, aim for under 20 %.\n"); foreach (var f in all.DistinctBy(f => Idea(f.Plan)).Take(6)) Console.WriteLine($"  {f.Share,5:P0}  {me.Words(f.Plan)}");
        Console.WriteLine($"\n{me.Fights} fights in {clock.Elapsed.TotalSeconds:0}s."); return best.Share < Most ? 0 : 2;
    }
    /// <summary>Plans that only differ in a second here or there are one idea.</summary>
    static string Idea(LazyPlayer.Plan p) => string.Join(' ', p.Jobs.Select(j => $"{j.Pack},{j.Told}")) + p.Swap + p.Who + p.To;

    static Package? Read(Scenario s, string text, out string wrong)
    {
        wrong = ""; if (text.Contains("[M")) { var (p, problem) = ShareText.Read(text); wrong = problem; return p; }
        try { return Edited(Play.Known(s), text); } catch (FormatException e) { wrong = e.Message; return null; }
    }

    /// <summary>A package with changes written after its name, as in "Hold the line; + attack 3 BackAway 4.5 if Reloading and TargetIs Brawler". The names of rule pieces are the ones in sim/Package.cs.</summary>
    static Package Edited(Dictionary<string, Package> known, string text)
    {
        var all = text.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries); if (!known.TryGetValue(all[0], out var from)) throw new FormatException($"No package called {all[0]}. There are: {string.Join(", ", known.Keys)}"); var p = from.Clone();
        foreach (string change in all.Skip(1))
        {
            if (change.IndexOf("->") is var arrow and > 0) { if (!Swap(p, change[..arrow].Trim(), change[(arrow + 2)..].Trim())) throw new FormatException($"There is no {change[..arrow].Trim()} in {all[0]}."); continue; }
            var words = change.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList(); bool goes = words[0] == "-"; if (words[0] is "+" or "-") words.RemoveAt(0); string Next() { if (words.Count == 0) throw new FormatException($"\"{change}\" stops too early."); string x = words[0]; words.RemoveAt(0); return x; }
            string where = Next().TrimEnd(':').ToLowerInvariant(); var part = where switch { "attack" => Part.Attack, "alone" => Part.LeftAlone, "reflex" or "reflexes" => Part.Reflexes, _ => throw new FormatException($"\"{change}\": a change begins with attack, alone or reflex, or has -> in it.") };
            if (part == Part.LeftAlone) { if (words.FirstOrDefault() == "within") { p.Alone(F(words[1])); continue; } p.AloneByItself(); }
            int n = words.Count > 0 && int.TryParse(words[0].TrimEnd(':'), out int at) ? at : 0; if (n > 0) words.RemoveAt(0); var rules = p[part]; Rule Old() => n >= 1 && n <= rules.Count ? rules[n - 1] : throw new FormatException($"\"{change}\": {part} has {rules.Count} rules.");
            if (goes) { rules.Remove(Old()); continue; } if (words.FirstOrDefault() == "if") { words.RemoveAt(0); Old().When.AddRange(Conditions()); continue; }
            var r = new Rule(Named<Act>(Next())); while (words.Count > 0 && words[0] != "if") { string x = Next(); if (x == "for") r.For = F(Next()); else if (Enum.TryParse<UnitKind>(x, true, out var k) && !char.IsDigit(x[0])) r.Type = k; else r.Value = F(x); } if (words.Count > 0) { words.RemoveAt(0); r.When.AddRange(Conditions()); }
            var info = RuleText.Acts[r.Do]; if (info.Max > 0 && r.Value == 0) r.Value = info.Default; rules.Insert(n > 0 ? Math.Min(n - 1, rules.Count) : 0, r);
            List<Condition> Conditions()
            {
                var l = new List<Condition>(); while (words.Count > 0) { if (words[0] == "and") { words.RemoveAt(0); continue; } var kind = Named<Cond>(Next()); var c = new Condition(kind, RuleText.Conds[kind].Default, null, RuleText.Conds[kind].WithinDefault); while (words.Count > 0 && words[0] != "and") { string x = Next(); if (x == "within") c.Within = F(Next()); else if (Enum.TryParse<UnitKind>(x, true, out var k) && !char.IsDigit(x[0])) c.Type = k; else c.Value = F(x); } l.Add(c); } return l;
            }
        }
        return p;
    }
    static float F(string x) => float.TryParse(x, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : throw new FormatException($"\"{x}\" is not a number or a kind of unit.");
    static T Named<T>(string x) where T : struct, Enum => Enum.TryParse<T>(x, true, out var v) && !char.IsDigit(x[0]) ? v : throw new FormatException($"No rule piece called {x}. There are: {string.Join(", ", Enum.GetNames<T>())}");
    /// <summary>Puts another number, unit or rule piece in the place of the first one like it, everywhere that very piece stands.</summary>
    static bool Swap(Package p, string a, string b)
    {
        bool any = false; foreach (var part in Enum.GetValues<Part>()) foreach (var r in p[part])
        {
            if (float.TryParse(a, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float n)) { if (r.Value == n && n != 0) { r.Value = F(b); any = true; } foreach (var c in r.When) if (c.Value == n && n != 0) { c.Value = F(b); any = true; } }
            else if (Enum.TryParse<UnitKind>(a, true, out var k)) { var to = Enum.TryParse<UnitKind>(b, true, out var x) ? x : throw new FormatException($"No unit called {b}."); if (r.Type == k) { r.Type = to; any = true; } foreach (var c in r.When) if (c.Type == k) { c.Type = to; any = true; } }
            else if (Enum.TryParse<Act>(a, true, out var act)) { if (r.Do == act) { r.Do = Named<Act>(b); any = true; } } else { var cond = Named<Cond>(a); foreach (var c in r.When) if (c.Kind == cond) { c.Kind = Named<Cond>(b); any = true; } }
        }
        return any;
    }

    static int With(Scenario s, List<Package> packs, Package edit, int squad, int tries, float wide, Stopwatch clock)
    {
        // The one it was made from: the same name, or else whichever of them reads most like it.
        static IEnumerable<string> Rules(Package p) => Enum.GetValues<Part>().SelectMany(x => p[x].Select(r => $"{x} {r.Do} {RuleText.Describe(r)}").Concat(p[x].Select(r => $"{x} {r.Do}")));
        var was = packs.Find(p => p.Name == edit.Name) ?? packs.MaxBy(p => Rules(p).Intersect(Rules(edit)).Count())!; var mine = edit.Clone(); mine.Name = $"{was.Name} as edited"; int at = packs.Count; var me = new LazyPlayer(s, packs.Append(mine)); int old = packs.IndexOf(was);
        var here = me.Squads.Select((g, i) => (g, i)).Where(x => squad == 0 || x.g == squad).Select(x => x.i).ToArray(); if (here.Length == 0) { Console.WriteLine($"There is no squad {squad}. Squads: {string.Join(", ", me.Squads)}"); return 1; }
        Func<LazyPlayer.Plan, bool> Has(int pack, int not) => p => p.Jobs.All(j => j.Pack != not) && (squad != 0 ? here.All(i => p.Jobs[i].Pack == pack) : p.Jobs.Any(j => j.Pack == pack));
        Console.WriteLine($"{s.Id} with {was.Name} edited{(squad == 0 ? "" : $", for squad {squad}")}. Plain orders only, and no package changed later on.\n"); foreach (var line in Sentences(mine)) Console.WriteLine("  " + line);
        var with = me.Search(tries, Has(at, -9), false, wide); var without = me.Search(tries, Has(old, at), false, wide);
        Console.WriteLine($"\n  {with[0].Share,5:P0} with the edit    {me.Words(with[0].Plan)}\n  {without[0].Share,5:P0} as it was        {me.Words(without[0].Plan)}");
        // The plainest there is, everybody alike, with whoever carries it in the best plan.
        LazyPlayer.Plan Same(LazyPlayer.Plan p, LazyPlayer.Told told, int mark) => new(p.Jobs.Select(j => new LazyPlayer.Job(j.Pack, told, mark)).ToArray()); var orders = new List<(string, LazyPlayer.Told, int)> { ("the key and nothing else", LazyPlayer.Told.Nothing, -1), ("hold (H)", LazyPlayer.Told.Hold, -1), ("attack click at whoever is nearest", LazyPlayer.Told.Attack, -1) };
        for (int m = 0; m < me.Marks.Count; m++) orders.Add(($"attack click at {me.Marks[m].Name}", LazyPlayer.Told.Attack, m)); var before = with[0].Plan with { Jobs = with[0].Plan.Jobs.Select(j => j.Pack == at ? j with { Pack = old } : j).ToArray() };
        var rows = orders.SelectMany(o => new[] { Same(with[0].Plan, o.Item2, o.Item3), Same(before, o.Item2, o.Item3) }).ToList(); var got = rows.Select(p => p).ToList(); var share = me.Fresh(rows, tries, 300000).ToDictionary(f => f.Plan.Key, f => f.Share);
        Console.WriteLine($"\n  {"the plainest orders",-46}{"with the edit",14}{"as it was",12}"); for (int i = 0; i < orders.Count; i++) Console.WriteLine($"  {orders[i].Item1,-46}{share[rows[i * 2].Key],14:P0}{share[rows[i * 2 + 1].Key],12:P0}");
        Console.WriteLine($"\n{me.Fights} fights in {clock.Elapsed.TotalSeconds:0}s."); return with[0].Share >= WithEdit ? 0 : 2;
    }
    static IEnumerable<string> Sentences(Package p)
    {
        foreach (var part in Enum.GetValues<Part>()) if (part == Part.LeftAlone && p.AloneLikeAttack) yield return "Left alone: " + RuleText.DescribeAlone(p); else for (int i = 0; i < p[part].Count; i++) yield return $"{part}: {RuleText.Describe(p[part], i)}";
    }
}
