namespace Macrocraft.Sim;

/// <summary>One line in which a package is not the same as the one it was made from: changed, new, taken out or moved.</summary>
/// <param name="Rule">Its place in the package now, or minus one if it was taken out.</param>
/// <param name="From">The package it was made from, or null for one written from nothing: then every line of it is one.</param>
/// <param name="Was">Its place in that one, or minus one if it is new.</param>
public sealed record OwnLine(Package Package, Part Part, int Rule, Package? From, int Was)
{
    /// <summary>It is the one line that says from where on Left alone is the same as Attack.</summary>
    public bool Alone { get; private init; }
    /// <summary>The line as it stands now, word for word. For one that was taken out, how it stood.</summary>
    public string Words => Alone ? RuleText.DescribeAlone(Package).TrimEnd('.') : Rule >= 0 ? RuleText.Describe(Package[Part], Rule) : RuleText.Describe(From![Part], Was);
    /// <summary>How it stood in the original. Null if it is new.</summary>
    public string? WordsThen => Alone ? From is { AloneLikeAttack: true } f ? RuleText.DescribeAlone(f).TrimEnd('.') : null : Was >= 0 ? RuleText.Describe(From![Part], Was) : null;
    /// <summary>The line was taken out, or switched off.</summary>
    public bool Gone => !Alone && (Rule < 0 || !Package[Part][Rule].On && (Was < 0 || From![Part][Was].On));
    static string Says(Rule r) => new Package { Attack = { r } }.ToJson();

    /// <summary>The same package with nothing but this line as it was in the original.</summary>
    public Package PutBack()
    {
        var p = Package.Clone(); if (Alone) { var was = From!.Clone(); (p.AloneWithin, p.LeftAlone) = (was.AloneWithin, was.LeftAlone); return p; }
        var list = p[Part]; if (Rule >= 0 && Was >= 0) { var old = From![Part][Was].Clone(); if (Says(old) != Says(list[Rule])) { list[Rule] = old; return p; } list.RemoveAt(Rule); list.Insert(Math.Min(Was, list.Count), old); return p; }
        if (Rule >= 0) list.RemoveAt(Rule); else list.Insert(Math.Min(Was, list.Count), From![Part][Was].Clone()); return p;
    }

    /// <summary>The same package with several of its lines as they were in the original. One that was only moved stays where it is.</summary>
    public static Package PutBack(Package own, IReadOnlyList<OwnLine> lines)
    {
        var p = own.Clone(); foreach (var l in lines.Where(l => l.Alone)) { var was = l.From!.Clone(); (p.AloneWithin, p.LeftAlone) = (was.AloneWithin, was.LeftAlone); }
        foreach (var part in lines.Where(l => !l.Alone).GroupBy(l => l.Part))
        {
            var list = p[part.Key]; foreach (var l in part) if (l.Rule >= 0 && l.Was >= 0) list[l.Rule] = l.From![l.Part][l.Was].Clone();
            foreach (var l in part.Where(l => l.Was < 0).OrderByDescending(l => l.Rule)) list.RemoveAt(l.Rule); foreach (var l in part.Where(l => l.Rule < 0).OrderBy(l => l.Was)) list.Insert(Math.Min(l.Was, list.Count), l.From![l.Part][l.Was].Clone());
        }
        return p;
    }
    /// <summary>It says the same as before and only stands in another place.</summary>
    public bool Moved => !Alone && Rule >= 0 && Was >= 0 && Says(Package[Part][Rule]) == Says(From![Part][Was]);

    /// <summary>
    /// Every line in which one package differs from another, from the top. A line that was changed is found by its place among the ones that stayed: whatever was taken out and put in between the same two neighbours is one line that was changed.
    /// Left alone that is the same as Attack in both has no lines of its own.
    /// </summary>
    public static List<OwnLine> Between(Package? was, Package now)
    {
        var all = new List<OwnLine>();
        foreach (var part in Enum.GetValues<Part>())
        {
            if (part == Part.LeftAlone && now.AloneLikeAttack) { if (was != null && was.AloneWithin != now.AloneWithin) all.Add(new(now, part, 0, was, 0) { Alone = true }); continue; } List<Rule> a = was == null ? [] : part == Part.LeftAlone && was.AloneLikeAttack ? was.Clone().AloneByItself()[part] : was[part], b = now[part]; if (was != null && !ReferenceEquals(a, was[part])) { was = was.Clone().AloneByItself(); a = was[part]; }
            string[] x = a.Select(Says).ToArray(), y = b.Select(Says).ToArray(); var same = new int[x.Length + 1, y.Length + 1]; for (int i = x.Length - 1; i >= 0; i--) for (int j = y.Length - 1; j >= 0; j--) same[i, j] = x[i] == y[j] ? same[i + 1, j + 1] + 1 : Math.Max(same[i + 1, j], same[i, j + 1]);
            var outs = new List<int>(); var ins = new List<int>(); int p = 0, q = 0;
            while (p < x.Length || q < y.Length) { if (p < x.Length && q < y.Length && x[p] == y[q]) { Between(); p++; q++; } else if (q >= y.Length || p < x.Length && same[p + 1, q] >= same[p, q + 1]) outs.Add(p++); else ins.Add(q++); } Between();
            void Between()
            {
                // The likest go together: first those that do the same thing, then the rest in their order.
                foreach (int j in ins.ToList()) if (outs.FindIndex(i => a[i].Do == b[j].Do) is var k and >= 0) { all.Add(new(now, part, j, was, outs[k])); outs.RemoveAt(k); ins.Remove(j); }
                foreach (int j in ins.ToList()) { int k = outs.FindIndex(i => a[i].IsAim == b[j].IsAim); all.Add(new(now, part, j, was, k < 0 ? -1 : outs[k])); if (k >= 0) outs.RemoveAt(k); } foreach (int i in outs) all.Add(new(now, part, -1, was, i)); outs.Clear(); ins.Clear();
            }
        }
        // One that is only in another place now was taken out here and put in there.
        foreach (var o in all.Where(l => l.Rule < 0).ToList()) if (all.Find(l => l.Was < 0 && l.Part == o.Part && Says(l.Package[l.Part][l.Rule]) == Says(o.From![o.Part][o.Was])) is { } there) { all.Remove(o); all[all.IndexOf(there)] = there with { Was = o.Was }; }
        return all.OrderBy(l => l.Part).ThenBy(l => l.Rule >= 0 ? l.Rule : l.Was).ToList();
    }

    /// <summary>The words of a line, and which of them are not as they were: a number that was dragged, a kind of unit that was picked, a condition that was added. With nothing to compare it to, all of it is new and nothing stands out.</summary>
    public List<(string Text, bool New)> Marked()
    {
        if (Gone || WordsThen is not { } then || then == Words) return [(Words, false)]; string[] a = then.Split(' '), b = Words.Split(' '); static string Bare(string w) => w.TrimEnd(',', '.').ToLowerInvariant();
        var same = new int[a.Length + 1, b.Length + 1]; for (int i = a.Length - 1; i >= 0; i--) for (int j = b.Length - 1; j >= 0; j--) same[i, j] = Bare(a[i]) == Bare(b[j]) ? same[i + 1, j + 1] + 1 : Math.Max(same[i + 1, j], same[i, j + 1]);
        var all = new List<(string Text, bool New)>(); void Add(string w, bool fresh) { if (all.Count > 0 && all[^1].New == fresh) all[^1] = (all[^1].Text + " " + w, fresh); else all.Add((w, fresh)); } int p = 0, q = 0;
        while (q < b.Length) { if (p < a.Length && Bare(a[p]) == Bare(b[q])) { Add(b[q++], false); p++; } else if (p >= a.Length || same[p, q + 1] >= same[p + 1, q]) Add(b[q++], true); else p++; }
        return all;
    }
}
