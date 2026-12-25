using System.Globalization; using Macrocraft.Sim;

/// <summary>
/// Reads an edited package from one line: the name of a package, and what somebody changed in it. For `Balance.dll lazy` and for tests of fights that ask for a rule of the player's own.
/// "Long leash; 20 -> 6" puts a number, a kind of unit or a rule piece in the place of another, wherever it stands, and "attack 3 = 6" sets the number (or the kind) in the third rule alone.
/// "+ attack 3 ..." puts one more rule in third place, "- attack 2" takes the second away, "reflex 1 if ..." gives the first one more condition, and "alone within 8" is the one line of Left alone.
/// The names of rule pieces are the ones in sim/Package.cs.
/// </summary>
public static class Edits
{
    /// <summary>One package, or several where the line stands for a whole slider ("20 -> *"). Each is named after its line.</summary>
    /// <param name="more">Packages to look among besides those that come with the game and those of the fight.</param>
    /// <exception cref="FormatException">Says what is wrong with the line.</exception>
    public static List<Package> Read(Scenario s, string line, IEnumerable<Package>? more = null)
    {
        if (line.Contains("[M")) { var (p, problem) = ShareText.Read(line); return p == null ? throw new FormatException(problem) : [p]; }
        var known = Shelf.Everything().Concat(more ?? []).Concat(s.Given).GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);
        return Slider(known, line).Select(x => { var p = Edited(known, x); p.Name = x; return p; }).ToList();
    }
    /// <summary>One edited package.</summary>
    public static Package One(Scenario s, string line) => Read(s, line)[0];

    /// <summary>"20 -> *" and "attack 3 = *" stand for every value that the slider of that number has.</summary>
    static IEnumerable<string> Slider(Dictionary<string, Package> known, string text)
    {
        if (!text.TrimEnd().EndsWith("*")) return [text]; string head = text.TrimEnd()[..^1], last = head.Split(';')[^1]; if (!known.TryGetValue(text.Split(';')[0].Trim(), out var p)) return [text]; RuleText.Info? of = null;
        if (last.Contains('=')) { var words = last.Split([' ', '='], StringSplitOptions.RemoveEmptyEntries); of = Numbers(p[PartOf(words[0], last)][int.Parse(words[1]) - 1]).Select(x => x.Of).FirstOrDefault(); }
        else if (float.TryParse(last.Split("->")[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float now)) of = Enum.GetValues<Part>().SelectMany(x => p[x]).SelectMany(Numbers).Where(x => x.Now == now).Select(x => x.Of).FirstOrDefault() ?? (p.AloneWithin == now ? RuleText.Alone : null);
        if (of == null) throw new FormatException($"There is no slider for \"{last.Trim()}*\".");
        // At most twenty steps, evenly along the slider.
        float step = MathF.Max(of.Step, MathF.Ceiling((of.Max - of.Min) / 20 / of.Step) * of.Step); return Enumerable.Range(0, (int)((of.Max - of.Min) / step + 1.01f)).Select(i => head + (of.Min + i * step).ToString("0.##", CultureInfo.InvariantCulture)).ToList();
    }
    /// <summary>The numbers of a rule that have a slider: the one in what it does, and those in its conditions.</summary>
    static IEnumerable<(float Now, RuleText.Info Of, Action<float> Set)> Numbers(Rule r)
    {
        if (RuleText.Acts[r.Do] is { Max: > 0 } act) yield return (r.Value, act, v => r.Value = v); foreach (var c in r.When) if (RuleText.Conds[c.Kind] is { Max: > 0 } cond) yield return (c.Value, cond, v => c.Value = v);
    }
    static Part PartOf(string word, string change) => word.TrimEnd(':').ToLowerInvariant() switch { "attack" => Part.Attack, "alone" => Part.LeftAlone, "reflex" or "reflexes" => Part.Reflexes, _ => throw new FormatException($"\"{change}\": a change begins with attack, alone or reflex, or has -> in it.") };

    static Package Edited(Dictionary<string, Package> known, string text)
    {
        var all = text.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries); if (!known.TryGetValue(all[0], out var from)) throw new FormatException($"No package called {all[0]}. There are: {string.Join(", ", known.Keys)}"); var p = from.Clone();
        foreach (string change in all.Skip(1))
        {
            if (change.IndexOf("->") is var arrow and > 0) { if (!Swap(p, change[..arrow].Trim(), change[(arrow + 2)..].Trim())) throw new FormatException($"There is no {change[..arrow].Trim()} in {all[0]}."); continue; }
            var words = change.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList(); bool goes = words[0] == "-"; if (words[0] is "+" or "-") words.RemoveAt(0); string Next() { if (words.Count == 0) throw new FormatException($"\"{change}\" stops too early."); string x = words[0]; words.RemoveAt(0); return x; }
            var part = PartOf(Next(), change);
            if (part == Part.LeftAlone) { if (words.FirstOrDefault() == "within") { p.Alone(F(words[1])); continue; } p.AloneByItself(); }
            int n = words.Count > 0 && int.TryParse(words[0].TrimEnd(':'), out int at) ? at : 0; if (n > 0) words.RemoveAt(0); var rules = p[part]; Rule Old() => n >= 1 && n <= rules.Count ? rules[n - 1] : throw new FormatException($"\"{change}\": {part} has {rules.Count} rules.");
            if (words.FirstOrDefault() == "=") { words.RemoveAt(0); string to = Next(); var old = Old(); if (float.TryParse(to, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) { var numbers = Numbers(old).ToList(); if (numbers.Count == 0) throw new FormatException($"\"{change}\": that rule has no number."); numbers[0].Set(v); } else if (old.When.Find(c => c.Type != null) is { } typed && old.Type == null) typed.Type = Kind(to); else old.Type = Kind(to); continue; }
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
    static float F(string x) => float.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : throw new FormatException($"\"{x}\" is not a number or a kind of unit.");
    static UnitKind Kind(string x) => Enum.TryParse<UnitKind>(x, true, out var k) && !char.IsDigit(x[0]) ? k : throw new FormatException($"No unit called {x}.");
    static T Named<T>(string x) where T : struct, Enum => Enum.TryParse<T>(x, true, out var v) && !char.IsDigit(x[0]) ? v : throw new FormatException($"No rule piece called {x}. There are: {string.Join(", ", Enum.GetNames<T>())}");
    /// <summary>Puts another number, unit or rule piece in the place of the first one like it, everywhere that very piece stands.</summary>
    static bool Swap(Package p, string a, string b)
    {
        bool any = false; if (p.AloneLikeAttack && float.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out float alone) && alone == p.AloneWithin) { p.Alone(F(b)); any = true; }
        foreach (var part in Enum.GetValues<Part>()) foreach (var r in p[part])
        {
            if (float.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out float n)) { if (r.Value == n && n != 0) { r.Value = F(b); any = true; } foreach (var c in r.When) if (c.Value == n && n != 0) { c.Value = F(b); any = true; } }
            else if (Enum.TryParse<UnitKind>(a, true, out var k)) { var to = Kind(b); if (r.Type == k) { r.Type = to; any = true; } foreach (var c in r.When) if (c.Type == k) { c.Type = to; any = true; } }
            else if (Enum.TryParse<Act>(a, true, out var act)) { if (r.Do == act) { r.Do = Named<Act>(b); any = true; } } else { var cond = Named<Cond>(a); foreach (var c in r.When) if (c.Kind == cond) { c.Kind = Named<Cond>(b); any = true; } }
        }
        return any;
    }
}
