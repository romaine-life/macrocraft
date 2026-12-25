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
        Cond.FewerAlliesThan => $"when fewer than {N(c.Value)} friends are within {N(c.Within)}", Cond.Chance => $"about {N(c.Value)}% of the time, at random",
        Cond.EnemyDodgedInARow => c.Value == 1 ? "after you dodge a shell" : $"after you dodge {N(c.Value)} shells in a row", Cond.EnemyHeldInARow => c.Value == 1 ? "after you hold still for a shell" : $"after you hold still for {N(c.Value)} shells in a row",
        Cond.EnemyAimedStraightInARow => c.Value == 1 ? "if your last shell was aimed straight" : $"if your last {N(c.Value)} shells were aimed straight", Cond.ShellComing or Cond.HookComing or Cond.AbilityReady or Cond.TargetClear => "", // goes without saying
        Cond.EnemiesSeen => $"once {N(c.Value)} {(c.Type == null ? "of you" : "of your " + RuleText.TypeNames(c.Type))} are within {N(c.Within)}", Cond.MendingAbove => $"once the one they're mending is above {N(c.Value)}% health",
        _ => "when " + RuleText.Describe(c),
    };

    /// <summary>What a rule makes them do, as the end of a sentence starting "Their rifles now".</summary>
    public static string Phrase(UnitKind k, Rule r)
    {
        string go = Shoots(k) ? "shoot" : "go for", act = r.Do switch
        {
            Act.AimNearest => $"{go} whoever is nearest", Act.AimWeakest => $"{go} whoever has the least health", Act.AimWithSquad => "all pick the same target", Act.AimMostDangerous => $"{go} whatever looks most dangerous",
            Act.AimType => $"{go} your {RuleText.TypeNames(r.Type)} first", Act.AimFarthest => "shoot the farthest one they can reach", Act.AimFinishable => "finish off anyone one more hit would kill",
            Act.Shoot => Shoots(k) ? "keep shooting" : k == UnitKind.Keg ? "roll straight in" : "go straight in", Act.AimCrowd => "head for the thickest crowd", Act.LightFuse => "light the fuse", Act.ThrowHook => "throw a hook straight at their target", Act.ThrowHookAhead => "throw a hook where their target is heading", Act.Sidestep => "step out of the way of hooks",
            Act.MendWorst => "mend whoever is hurt worst", Act.MendNearest => "mend whoever is nearest", Act.MendSame => "stay with the one they're mending", Act.MendType => $"mend hurt {RuleText.TypeNames(r.Type)} first", Act.ShootStraight => "aim right at you", Act.ShootAhead => r.Value > 0 ? "aim behind you, where you would jump" : "aim where you would dodge to", Act.BackAway => $"back away until {N(r.Value)} apart",
            Act.Chase => r.Value < .5f ? "run right up to their target" : $"close in to {N(r.Value)}", Act.HoldStill => "hold still", Act.Regroup => "gather up first", Act.BackToSquad => "fall back to the others",
            Act.Dodge => "jump out of the way of shells", Act.Surround => "spread around one target and hit it from every side", Act.Flank => "circle behind their target", Act.Spread => $"keep {N(r.Value)} apart from each other", _ => RuleText.DescribeAct(r),
        };
        var when = r.When.Where(c => c.Kind != Cond.Always).Select(c => When(k, c)).Where(s => s != "").ToList(); return when.Count == 0 ? act : act + " " + string.Join(", ", when);
    }

    /// <summary>A phrase for each rule. Several ways of picking a target or a patient in a row become one: this first, then that.</summary>
    static List<string> Phrases(UnitKind k, List<Rule> rules)
    {
        var l = new List<string>(); string last = "";
        for (int i = 0; i < rules.Count; i++)
        {
            var r = rules[i]; if (i + 2 < rules.Count && r.Do == Act.MendWorst && r.When.Count == 1 && r.When[0].Kind == Cond.MendingAbove && rules[i + 1].Do == Act.MendSame && rules[i + 2].Do == Act.MendWorst) { l.Add($"stay with one friend until they're above {N(r.When[0].Value)}% health, then mend whoever is hurt worst"); i += 2; last = ""; continue; }
            string s = Phrase(k, r), sort = r.IsAim ? Go(k) : r.Do is Act.MendWorst or Act.MendNearest or Act.MendType ? "mend " : ""; if (sort != "" && sort == last) l[^1] += (rules[i - 1].Do switch { Act.AimWithSquad => ", starting with ", Act.AimFarthest or Act.AimFinishable => ", and otherwise ", _ => ", then " }) + (s.StartsWith(sort) ? s[sort.Length..] : s); else l.Add(s); last = sort;
        }
        return l;
    }
    static string Go(UnitKind k) => Shoots(k) ? "shoot " : "go for ";

    /// <summary>One rule traded for another of its kind, said in one breath: "back away until 5 apart between shots instead of 3".</summary>
    static string? Instead(UnitKind k, Rule was, Rule now)
    {
        string a = Phrase(k, was), b = Phrase(k, now), go = Go(k); if (was.IsAim && now.IsAim) return a.StartsWith(go) && b.StartsWith(go) ? $"{b} instead of {a[go.Length..]}" : null;
        // The same rule, held back by a condition it did not have, or let loose from one.
        static bool Has(Rule r, Condition c) => r.When.Any(x => RuleText.Describe(x) == RuleText.Describe(c)); string All(List<Condition> l) => string.Join(", ", l.Select(c => When(k, c)).Where(s => s != ""));
        if (was.Do == now.Do && was.Type == now.Type)
        {
            var more = now.When.Where(c => !Has(was, c)).ToList(); var less = was.When.Where(c => !Has(now, c)).ToList(); string only = All(more), once = All(less);
            if (less.Count == 0 && only != "") return was.Value == now.Value ? $"{a} only {only}" : $"{Phrase(k, new Rule(now.Do) { Value = now.Value, Type = now.Type, When = was.When })} instead of {N(was.Value)}, and only {only}";
            if (more.Count == 0 && once != "" && was.Value == now.Value) return $"{b}, and not only {once}";
        }
        bool same = was.When.Count == now.When.Count && was.When.Zip(now.When).All(z => z.First.Kind == z.Second.Kind && z.First.Type == z.Second.Type); if (!same) return null;
        if (was.Do != now.Do) return !was.When.Select(RuleText.Describe).SequenceEqual(now.When.Select(RuleText.Describe)) ? null : (was.Do, now.Do) switch { (Act.ThrowHook, Act.ThrowHookAhead) => "throw their hooks where a target is heading instead of straight at it", (Act.ThrowHookAhead, Act.ThrowHook) => "throw their hooks straight at a target instead of where it is heading", (Act.ShootStraight, Act.ShootAhead) => b + " instead of right at you", _ => null };
        static List<(float V, string Unit)> Numbers(Rule r) => r.When.SelectMany(c => new[] { (c.Value, c.Kind is Cond.HealthBelow or Cond.TargetHealthBelow or Cond.Chance or Cond.MendingAbove ? "%" : ""), (c.Within, "") }).Prepend((r.Value, "")).ToList();
        var other = Numbers(was).Zip(Numbers(now)).Where(z => z.First.V != z.Second.V).ToList(); return was.Type == now.Type && other.Count == 1 ? $"{b} instead of {N(other[0].First.V)}{other[0].First.Unit}" : null;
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

    public static string Name(UnitKind k, bool one) => one ? RuleText.TypeNoun(k) : RuleText.TypeNames(k);
    /// <summary>What changed between two packages of one kind of unit, in a sentence or two.</summary>
    /// <param name="one">There is only one of them: "their medic will now fall back" instead of "their medics now fall back".</param>
    public static string Says(UnitKind k, Package a, Package b, bool over = false, bool stolen = false, bool one = false)
    {
        if (stolen) return $"their {Name(k, one)} now {(one ? "copies" : "copy")} yours. They {List(Phrases(k, b.Attack.Concat(b.Reflexes).ToList()))}";
        var (gone, added) = Diff(a, b); string who = "their " + Name(k, one), will = one ? "will " : ""; if (gone.Count + added.Count == 0) return "";
        var kept = added.Select(r => Phrase(k, r)).ToHashSet(); var now = Phrases(k, added); var was = gone.Select(r => Phrase(k, r)).Where(s => !kept.Contains(s)).ToList();
        if (!over && gone.Count == 1 && added.Count == 1 && Instead(k, gone[0], added[0]) is { } swap) return $"{who} {will}now {swap}";
        if (over) return $"{who} threw everything out. Now they {List(Phrases(k, b.Attack))}";
        if (added.Count == 0) return $"{who} {will}no longer {List(was)}"; if (was.Count == 0) return $"{who} {will}now {List(now)}";
        return $"{who} {will}now {List(now)}. They no longer {List(was)}";
    }

    /// <summary>What the player changed between two rounds, by the names of their own packages. Empty if nothing.</summary>
    public static string Yours(Dictionary<UnitKind, Package?> was, Dictionary<UnitKind, Package?> now, Func<UnitKind, bool> one)
    {
        static string All(Package p) => string.Join("|", p.Attack.Concat(p.LeftAlone).Concat(p.Reflexes).Select(RuleText.Describe)) + p.AloneWithin; var l = new List<string>();
        foreach (var (k, p) in now.OrderBy(x => x.Key)) if (was.TryGetValue(k, out var old)) if (p == null) { if (old != null) l.Add($"ran your {Name(k, one(k))} by hand"); } else if (old == null) l.Add($"gave your {Name(k, one(k))} {p.Name}"); else if (All(old) != All(p)) l.Add(old.Name == p.Name ? $"edited {p.Name}" : $"gave your {Name(k, one(k))} {p.Name} instead of {old.Name}");
        return l.Count == 0 ? "" : $"You {List(l.Distinct().ToList())}.";
    }
}
