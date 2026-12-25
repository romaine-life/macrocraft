using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>Makes and varies packages at random, from exactly the pieces the in-game editor offers.</summary>
public static class Genes
{
    /// <summary>Everything about a package that can matter in a fight. Two with the same text fight the same, whatever they are called.</summary>
    public static string Text(Package p) { var c = p.Clone(); c.Name = c.Note = ""; return c.ToJson(); }

    public const int MaxRules = 10, MaxConditions = 3;
    // The units with abilities join in once a fight has them. Before that, a rule about one would only waste tries.
    static readonly UnitKind[] Kinds = [UnitKind.Rifle, UnitKind.Brawler, UnitKind.Lobber, UnitKind.Runner, UnitKind.Shieldbearer, UnitKind.Decoy,
        .. new[] { UnitKind.Keg, UnitKind.Harpooner, UnitKind.Medic, UnitKind.Jammer }.Where(k => Campaign.All.Concat(Challenges.All).Concat(Challenges.Drafts).Any(s => s.Squads.Any(q => q.Kind == k)))];
    static readonly Cond[] Conds = Enum.GetValues<Cond>().Where(c => c != Cond.Always).ToArray();
    // The pieces that matter most often come up more often; nothing is left out.
    static readonly Cond[] Common = [Cond.Reloading, Cond.WeaponReady, Cond.EnemyWithin, Cond.NoEnemyWithin, Cond.TargetIs, Cond.TargetWithin, Cond.HealthBelow, Cond.EnemiesSeen];
    static readonly Act[] Aims = Enum.GetValues<Act>().Where(a => new Rule(a).IsAim).ToArray(), Dos = Enum.GetValues<Act>().Where(a => !new Rule(a).IsAim).ToArray();
    static readonly Act[] CommonDos = [Act.Shoot, Act.BackAway, Act.Chase, Act.Surround, Act.Spread, Act.HoldStill, Act.ShootAhead];

    static T Pick<T>(Random r, IReadOnlyList<T> l) => l[r.Next(l.Count)];
    static float Num(Random r, RuleText.Info i) => i.Step <= 0 ? 0 : r.Next(3) == 0 ? i.Default : i.Min + r.Next((int)((i.Max - i.Min) / i.Step) + 1) * i.Step;
    static float Nudge(Random r, RuleText.Info i, float v) => i.Step <= 0 ? v : Math.Clamp(v + (r.Next(2) == 0 ? -1 : 1) * r.Next(1, 5) * i.Step * (r.Next(4) == 0 ? 4 : 1), i.Min, i.Max);

    static Condition Condition(Random r)
    {
        var k = r.Next(3) > 0 ? Pick(r, Common) : Pick(r, Conds); var i = RuleText.Conds[k]; bool typed = RuleText.HasKind(i);
        return new(k, Num(r, i), typed && (k == Cond.TargetIs || r.Next(3) > 0) ? Pick(r, Kinds) : null, i.WithinDefault > 0 ? 3 + r.Next(10) : 0);
    }
    static Rule Rule(Random r, bool reflex = false)
    {
        var a = reflex && r.Next(3) > 0 ? Act.Dodge : r.Next(3) == 0 ? Pick(r, Aims) : r.Next(3) > 0 ? Pick(r, CommonDos) : Pick(r, Dos); int n = r.Next(0, 3);
        var rule = new Rule(a, Enumerable.Range(0, n).Select(_ => Condition(r)).ToArray()) { Value = Num(r, RuleText.Acts[a]), Type = RuleText.HasKind(RuleText.Acts[a]) ? Pick(r, Kinds) : null };
        // A few rules are kept up for a while, once their condition has been met.
        if (n > 0 && RuleText.CanKeep(a) && r.Next(8) == 0) rule.For = Num(r, RuleText.Keep);
        if (reflex && !rule.When.Any(c => c.Kind == Cond.ShellComing)) rule.When.Insert(0, new(Cond.ShellComing)); return rule;
    }
    public static Package Fresh(Random r)
    {
        var p = new Package { Name = "Found", AloneWithin = Num(r, RuleText.Alone) }; int n = r.Next(2, 7); for (int i = 0; i < n; i++) p.Attack.Add(Rule(r));
        p.Attack.Add(new(Act.Shoot)); if (r.Next(3) == 0) p.Reflexes.Add(Rule(r, true)); return p;
    }

    public static Package Vary(Random r, Package from, IReadOnlyList<Package> pool)
    {
        var p = from.Clone(); p.Name = "Found"; int n = r.Next(3) == 0 ? 3 : r.Next(1, 3);
        for (int k = 0; k < n; k++)
        {
            if (p.AloneLikeAttack && r.Next(12) == 0) { p.AloneWithin = Nudge(r, RuleText.Alone, p.AloneWithin); continue; }
            var l = p.Reflexes.Count > 0 && r.Next(6) == 0 ? p.Reflexes : p.Attack; if (l.Count == 0) { l.Add(Rule(r)); continue; }
            int at = r.Next(l.Count); var rule = l[at];
            switch (r.Next(12))
            {
                case 0: l.Insert(at, Rule(r, l == p.Reflexes)); break;
                case 1: if (l.Count > 1) l.RemoveAt(at); break;
                case 2: int to = r.Next(l.Count); l.RemoveAt(at); l.Insert(to, rule); break;
                case 3: rule.When.Add(Condition(r)); break;
                case 4: if (rule.When.Count > 0) rule.When.RemoveAt(r.Next(rule.When.Count)); break;
                case 5 when rule.For > 0: rule.For = r.Next(4) == 0 ? 0 : Nudge(r, RuleText.Keep, rule.For); break;
                case 5: case 6: rule.Value = Nudge(r, RuleText.Acts[rule.Do], rule.Value); break;
                case 7: case 8:
                    if (rule.When.Count == 0) { rule.Value = Nudge(r, RuleText.Acts[rule.Do], rule.Value); break; }
                    var c = Pick(r, rule.When); var i = RuleText.Conds[c.Kind]; if (c.Within > 0 && r.Next(2) == 0) c.Within = Math.Clamp(c.Within + r.Next(-3, 4), 1, 14); else c.Value = Nudge(r, i, c.Value);
                    if (c.Type != null && r.Next(3) == 0) c.Type = Pick(r, Kinds); break;
                case 9: l[at] = Rule(r, l == p.Reflexes); break;
                case 10: // borrow a rule from another package
                    var donor = Pick(r, pool).Attack; if (donor.Count > 0) l.Insert(at, Pick(r, donor).Clone()); break;
                case 11: // "against this kind of enemy, do what that package does; otherwise carry on"
                    var other = Pick(r, pool); var kind = Pick(r, Kinds); float reach = 3 + r.Next(10); var block = other.Attack.Where(x => x.When.Count < MaxConditions).Select(x => { var y = x.Clone(); y.When.Insert(0, new(Cond.EnemyWithin, reach, kind)); return y; });
                    p.Attack.InsertRange(0, block); if (p.Reflexes.Count == 0) p.Reflexes.AddRange(other.Reflexes.Select(x => x.Clone())); break;
            }
        }
        foreach (var x in p.Attack.Concat(p.Reflexes)) if (x.When.Count > MaxConditions) x.When.RemoveRange(MaxConditions, x.When.Count - MaxConditions);
        if (p.Attack.Count > MaxRules) p.Attack.RemoveRange(MaxRules, p.Attack.Count - MaxRules);
        if (p.Reflexes.Count > 3) p.Reflexes.RemoveRange(3, p.Reflexes.Count - 3);
        return p;
    }

    public static IEnumerable<string> Words(Package p, string pad)
    {
        foreach (var r in p.Reflexes.Where(x => x.On)) yield return pad + "reflex: " + RuleText.Describe(r);
        int i = 1; foreach (var r in p.Attack.Where(x => x.On)) yield return $"{pad}{i++}. {RuleText.Describe(r)}";
        if (p.AloneLikeAttack) yield return $"{pad}left alone: {RuleText.DescribeAlone(p)}"; else { i = 1; foreach (var r in p.LeftAlone.Where(x => x.On)) yield return $"{pad}left alone {i++}. {RuleText.Describe(r)}"; }
    }
}
