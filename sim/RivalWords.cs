namespace Macrocraft.Sim;

/// <summary>Turns a rule, or the difference between two packages, into something a person would say. Every number comes from the rule itself.</summary>
public static class RivalWords
{
    static string N(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    static string One(UnitKind? t) => t == null ? "one of you" : $"one of your {RuleText.TypeNames(t)}";
    static bool Shoots(UnitKind k) => k is UnitKind.Rifle or UnitKind.Lobber;
    public static string Army(RivalStage s) => List(s.Army.Select(a => a.Count == 1 ? $"1 {RuleText.TypeNoun(a.Kind)}" : $"{a.Count} {RuleText.TypeNames(a.Kind)}").ToList());
    public static string List(IReadOnlyList<string> l) => l.Count switch { 0 => "", 1 => l[0], _ => string.Join(", ", l.Take(l.Count - 1)) + " and " + l[^1] };
    public static string Cap(string s) => s == "" ? s : char.ToUpperInvariant(s[0]) + s[1..];

    static string When(UnitKind k, Condition c) => c.Kind switch
    {
        Cond.Reloading => Shoots(k) ? "between shots" : "between blows",
        Cond.EnemyWithin => $"when {One(c.Type)} is within {N(c.Value)}", Cond.NoEnemyWithin => $"while {(c.Type == null ? "none of you" : $"none of your {RuleText.TypeNames(c.Type)}")} is within {N(c.Value)}",
        Cond.HealthBelow => $"once below {N(c.Value)}% health", Cond.TargetHealthBelow => $"when their target is below {N(c.Value)}% health", Cond.TargetIs => $"when their target is {One(c.Type)}",
        Cond.TargetComingAtMe => "when their target is coming at them", Cond.TargetBeyond => $"when their target is farther than {N(c.Value)}", Cond.TargetWithin => $"when their target is within {N(c.Value)}",
        Cond.TheyOutnumber => $"when you're {N(c.Value)} times as strong nearby", Cond.WeOutnumber => $"when they're {N(c.Value)} times as strong nearby", Cond.FightingFor => $"once the fight has lasted {N(c.Value)} seconds",
        Cond.FewerAlliesThan => $"with fewer than {N(c.Value)} friends within {N(c.Within)}", Cond.Chance => $"about {N(c.Value)}% of the time, at random",
        Cond.EnemyDodgedInARow => c.Value == 1 ? "after you dodge a shell" : $"after you dodge {N(c.Value)} shells in a row", Cond.EnemyHeldInARow => c.Value == 1 ? "after you hold still for a shell" : $"after you hold still for {N(c.Value)} shells in a row",
        Cond.EnemyAimedStraightInARow => c.Value == 1 ? "if your last shell was aimed straight" : $"if your last {N(c.Value)} shells were aimed straight", Cond.ShellComing => "", _ => "when " + RuleText.Describe(c),
    };

    /// <summary>What a rule makes them do, as the end of a sentence starting "Their rifles now".</summary>
    public static string Phrase(UnitKind k, Rule r)
    {
        string go = Shoots(k) ? "shoot" : "go for", act = r.Do switch
        {
            Act.AimNearest => $"{go} whoever is nearest", Act.AimWeakest => $"{go} whoever has the least health", Act.AimWithSquad => "all pick the same target", Act.AimMostDangerous => $"{go} whatever looks most dangerous",
            Act.AimType => $"{go} your {RuleText.TypeNames(r.Type)} first", Act.AimFarthest => "shoot the farthest one they can reach", Act.AimFinishable => "finish off anyone one more hit would kill",
            Act.Shoot => Shoots(k) ? "keep shooting" : "go straight in", Act.ShootStraight => "aim right at you", Act.ShootAhead => "aim where you would dodge to", Act.BackAway => $"back away until {N(r.Value)} apart",
            Act.Chase => r.Value < .5f ? "run right up to their target" : $"close in to {N(r.Value)}", Act.HoldStill => "hold still", Act.Regroup => "gather up first", Act.BackToSquad => "fall back to the others",
            Act.Dodge => "jump out of the way of shells", Act.Surround => "spread around one target and hit it from every side", Act.Flank => "circle behind their target", Act.Spread => $"keep {N(r.Value)} apart from each other", _ => RuleText.DescribeAct(r),
        };
        var when = r.When.Where(c => c.Kind != Cond.Always).Select(c => When(k, c)).Where(s => s != "").ToList(); return when.Count == 0 ? act : act + " " + string.Join(", ", when);
    }

    /// <summary>A phrase for each rule. Several ways of picking a target in a row become one: this first, then that.</summary>
    static List<string> Phrases(UnitKind k, List<Rule> rules)
    {
        var l = new List<string>(); string go = Shoots(k) ? "shoot " : "go for "; bool aimed = false;
        foreach (var r in rules) { string s = Phrase(k, r); if (r.IsAim && aimed) l[^1] += ", then " + (s.StartsWith(go) ? s[go.Length..] : s); else l.Add(s); aimed = r.IsAim; } return l;
    }

    /// <summary>The rules one package has and the other lacks. Every rule not listed is the same in both.</summary>
    public static (List<Rule> Gone, List<Rule> Added) Diff(Package a, Package b) { var all = Merge(a, b); return (all.Where(x => x.Mark < 0).Select(x => x.Rule).ToList(), all.Where(x => x.Mark > 0).Select(x => x.Rule).ToList()); }

    /// <summary>Two packages laid over each other: -1 for a rule only the first has, 1 for one only the second has, 0 for one they share.</summary>
    public static List<(int Mark, Rule Rule)> Merge(Package a, Package b)
    {
        // Rules kept in the same order cancel out. A rule that only moved counts as gone from one place and added in another.
        List<(string S, Rule R)> All(Package p) => p.Attack.Select(r => ("A" + RuleText.Describe(r), r)).Concat(p.Reflexes.Select(r => ("R" + RuleText.Describe(r), r))).ToList(); var x = All(a); var y = All(b); var len = new int[x.Count + 1, y.Count + 1];
        for (int i = x.Count - 1; i >= 0; i--) for (int j = y.Count - 1; j >= 0; j--) len[i, j] = x[i].S == y[j].S ? len[i + 1, j + 1] + 1 : Math.Max(len[i + 1, j], len[i, j + 1]);
        var all = new List<(int, Rule)>(); int p = 0, q = 0;
        while (p < x.Count || q < y.Count) if (p < x.Count && q < y.Count && x[p].S == y[q].S) { all.Add((0, y[q].R)); p++; q++; } else if (q < y.Count && (p == x.Count || len[p, q + 1] > len[p + 1, q])) all.Add((1, y[q++].R)); else all.Add((-1, x[p++].R));
        return all;
    }

    /// <summary>What changed between two packages of one kind of unit, in a sentence or two.</summary>
    public static string Says(UnitKind k, Package a, Package b, bool over = false)
    {
        var (gone, added) = Diff(a, b); string who = "their " + RuleText.TypeNames(k); if (gone.Count + added.Count == 0) return "";
        var kept = added.Select(r => Phrase(k, r)).ToHashSet(); var now = Phrases(k, added); var was = gone.Select(r => Phrase(k, r)).Where(s => !kept.Contains(s)).ToList();
        if (over) return $"{who} threw everything out. Now they {List(Phrases(k, b.Attack))}";
        if (added.Count == 0) return $"{who} no longer {List(was)}"; if (was.Count == 0) return $"{who} now {List(now)}";
        return $"{who} now {List(now)}. They no longer {List(was)}";
    }
}
