using System.Diagnostics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>The best that somebody does who never opens the package editor, and how much one edited package changes that. For fights that ask for a rule of the player's own.</summary>
public static class LazyReport
{
    public const float Most = .35f, WithEdit = .85f;
    public const string Help = """
        lazy <fight> [tries]                        the best that somebody does who never opens the package editor: any package they have on any squad, one plain
                                                    order each, one change of package at any moment. PASS is under 35 %.
        lazy <fight> with "<package>" [for <squad>] plain orders with one edited package and no change later on, beside the package as it was
        lazy <fight> with "<one>" with "<another>"  a line for each of them
            <package> is a name, or a package as text ("Kite [M1:...]"), or a name with changes after it. The names of the rule pieces are in sim/Package.cs:
              "Long leash; 20 -> 6"                                                                a number, a kind of unit or a rule piece in place of another
              "Long leash; 20 -> *"                                                                every value on the slider of that number, a line for each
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
        var clock = Stopwatch.StartNew(); int tries = 40; float wide = 1; bool shelf = false; var edits = new List<Package>(); int squad = 0;
        for (int i = 1; i < args.Length; i++) switch (args[i])
        {
            case "with": if (++i >= args.Length) { Console.WriteLine(Help); return 1; } foreach (string text in Slider(s, args[i])) { if (Read(s, text, out string wrong) is not { } edit) { Console.WriteLine(wrong); return 1; } if (!text.Contains("[M")) edit.Name = text; edits.Add(edit); } break;
            case "for": squad = int.Parse(args[++i]); break; case "shelf": shelf = true; break; case "wide": wide = float.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break; default: tries = int.Parse(args[i]); break;
        }
        var packs = shelf ? LazyPlayer.OnShelf(s) : LazyPlayer.OnKeys(s); if (edits.Count > 0) return With(s, packs, edits, squad, tries, wide, clock);
        var me = new LazyPlayer(s, packs); Console.WriteLine($"{s.Id}: the best that somebody does who never opens the package editor. On the keys: {string.Join(", ", packs.Select(p => p.Name))}.");
        var all = me.Search(tries, wide: wide); var best = all[0];
        Console.WriteLine($"\n{(best.Share < Most ? "PASS" : "FAIL")}  {best.Share:P0} of {best.Of} fresh tries. PASS is under {Most:P0}, aim for under 20 %.\n"); foreach (var f in all.DistinctBy(f => Idea(f.Plan)).Take(6)) Console.WriteLine($"  {f.Share,5:P0}  {me.Words(f.Plan)}");
        Console.WriteLine($"\n{me.Fights} fights in {clock.Elapsed.TotalSeconds:0}s."); return best.Share < Most ? 0 : 2;
    }
    /// <summary>Plans that only differ in a second here or there are one idea.</summary>
    static string Idea(LazyPlayer.Plan p) => string.Join(' ', p.Jobs.Select(j => $"{j.Pack},{j.Told},{j.Mark}")) + p.Cue + p.Who + p.To;

    /// <summary>"20 -> *" stands for every value that the slider of that number has.</summary>
    static IEnumerable<string> Slider(Scenario s, string text)
    {
        if (!text.TrimEnd().EndsWith("-> *")) return [text]; string head = text.TrimEnd()[..^1]; var known = Play.Known(s); if (!known.TryGetValue(text.Split(';')[0].Trim(), out var p) || !float.TryParse(head.Split(';')[^1].Split("->")[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float now)) return [text];
        foreach (var part in Enum.GetValues<Part>()) foreach (var r in p[part])
        {
            RuleText.Info? of = r.Value == now && RuleText.Acts[r.Do].Max > 0 ? RuleText.Acts[r.Do] : r.When.Find(c => c.Value == now && RuleText.Conds[c.Kind].Max > 0) is { } c0 ? RuleText.Conds[c0.Kind] : null; if (of == null) continue;
            // At most twenty steps, evenly along the slider.
            float step = MathF.Max(of.Step, MathF.Ceiling((of.Max - of.Min) / 20 / of.Step) * of.Step); return Enumerable.Range(0, (int)((of.Max - of.Min) / step + 1.01f)).Select(i => head + (of.Min + i * step).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
        }
        return [text];
    }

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

    /// <summary>The plainest orders there are: every squad gets its package and the same single order.</summary>
    static List<LazyPlayer.Job> Plain(LazyPlayer me)
    {
        var l = new List<LazyPlayer.Job> { new(0, LazyPlayer.Told.Nothing), new(0, LazyPlayer.Told.Hold), new(0, LazyPlayer.Told.Attack) }; for (int m = 0; m < me.Marks.Count; m++) if (me.Squads.Length == 1 || !me.Marks[m].Name.StartsWith("where squad")) l.Add(new(0, LazyPlayer.Told.Attack, m)); return l;
    }

    static int With(Scenario s, List<Package> packs, List<Package> edits, int squad, int tries, float wide, Stopwatch clock)
    {
        var first = new LazyPlayer(s, packs); int on = squad == 0 ? -1 : Array.IndexOf(first.Squads, squad); if (squad != 0 && on < 0) { Console.WriteLine($"There is no squad {squad}. Squads: {string.Join(", ", first.Squads)}"); return 1; } var plain = Plain(first); long fights = 0; bool many = edits.Count > 1; float best = 0;
        Console.WriteLine($"{s.Id} with an edited package{(squad == 0 ? "" : $" for squad {squad}")}. Plain orders only, and no package changed later on.{(many ? $"\n\n  {"best",5}{"plainest",10}{"as it was",11}   the edit, and the best plain orders for it" : "")}");
        foreach (var edit in edits)
        {
            // The one it was made from: the same name, or else whichever of them reads most like it.
            static IEnumerable<string> Rules(Package p) => Enum.GetValues<Part>().SelectMany(x => p[x].Select(r => $"{x} {r.Do} {RuleText.Describe(r)}").Concat(p[x].Select(r => $"{x} {r.Do}"))); string name = edit.Name.Split(';')[0];
            var was = packs.Find(p => p.Name == name) ?? packs.MaxBy(p => Rules(p).Intersect(Rules(edit)).Count())!; var mine = edit.Clone(); mine.Name = $"{was.Name} as edited"; int at = packs.Count, old = packs.IndexOf(was); var me = new LazyPlayer(s, packs.Append(mine));
            var found = me.Search(tries, at, on, false, wide * (many ? .35f : .6f))[0]; LazyPlayer.Plan Before(LazyPlayer.Plan p) => p with { Jobs = p.Jobs.Select(j => j.Pack == at ? j with { Pack = old } : j).ToArray() };
            // The plainest there is, everybody alike: once with the edit for everybody (or for its squad), and once as the packages were handed round in the best plan.
            LazyPlayer.Plan Same(LazyPlayer.Job o, bool all) => new(found.Plan.Jobs.Select((j, i) => o with { Pack = all && (on < 0 || i == on) ? at : j.Pack }).ToArray()); var rows = plain.SelectMany(o => new[] { Same(o, false), Same(o, true), Before(Same(o, false)) }).Append(Before(found.Plan)).ToList();
            var got = me.InTurn(rows, tries, 300000); fights += me.Fights; float Share(int i, int k) => got[i * 3 + k].Share; int top = Enumerable.Range(0, plain.Count).MaxBy(i => MathF.Max(Share(i, 0), Share(i, 1))); float plainest = MathF.Max(Share(top, 0), Share(top, 1)); best = MathF.Max(best, found.Share);
            if (many) { Console.WriteLine($"  {found.Share,5:P0}{plainest,10:P0}{got[^1].Share,11:P0}   {edit.Name}   ->   {me.Words(found.Plan)}"); continue; }
            Console.WriteLine(); foreach (var line in Sentences(mine)) Console.WriteLine("  " + line);
            Console.WriteLine($"\n  {found.Share,5:P0} with the edit          {me.Words(found.Plan)}\n  {got[^1].Share,5:P0} with {was.Name} as it was, the very same orders\n"); bool two = me.Squads.Length > 1 && found.Plan.Jobs.Any(j => j.Pack != at);
            Console.WriteLine($"  {"the plainest orders",-52}{(two ? "handed round as above" : "with the edit"),22}{(two ? "the edit for " + (on < 0 ? "everybody" : $"squad {squad}") : ""),22}{"as it was",12}");
            for (int i = 0; i < plain.Count; i++) Console.WriteLine($"  {me.Does(plain[i]),-52}{Share(i, 0),22:P0}{(two ? Share(i, 1).ToString("P0") : ""),22}{Share(i, 2),12:P0}"); Console.WriteLine($"\n  The plainest orders win up to {plainest:P0}; aim for about {WithEdit:P0}.");
        }
        if (many) Console.WriteLine($"\n  best: the best plain orders found, squad by squad. plainest: everybody gets the same single order. as it was: the best orders again with the package unedited.");
        Console.WriteLine($"\n{fights} fights in {clock.Elapsed.TotalSeconds:0}s."); return best >= WithEdit ? 0 : 2;
    }
    static IEnumerable<string> Sentences(Package p)
    {
        foreach (var part in Enum.GetValues<Part>()) if (part == Part.LeftAlone && p.AloneLikeAttack) yield return "Left alone: " + RuleText.DescribeAlone(p); else for (int i = 0; i < p[part].Count; i++) yield return $"{part}: {RuleText.Describe(p[part], i)}";
    }
}
