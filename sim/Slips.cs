namespace Macrocraft.Sim;

/// <summary>
/// Mistakes that can be seen in a package before anybody fights, each said in one sentence beside its rule. Only what is certain is said,
/// because one wrong warning makes people stop reading the right ones.
/// </summary>
public static class Slips
{
    /// <param name="kind">Who will run the package, if that is known.</param>
    public static string Of(Package p, Part part, int i, UnitKind? kind, Tuning t)
    {
        var rules = p[part]; var r = rules[i]; if (!r.On || !RuleText.Reached(rules, i)) return "";
        if (Clash(r)) return "These can't both be true, so this rule is never followed.";
        return part == Part.Attack && kind is { } k ? NeverFires(p, i, k, t) : "";
    }

    /// <summary>Whether two of its conditions, or one of them and what its action needs, rule each other out.</summary>
    public static bool Clash(Rule r)
    {
        var all = r.When.ToList(); if (r.Do == Act.BackAway) all.Add(new(Cond.EnemyWithin, r.Value)); if (r.Do == Act.Chase && r.Value > 0) all.Add(new(Cond.TargetBeyond, r.Value));
        for (int a = 0; a < all.Count; a++) for (int b = 0; b < all.Count; b++) if (a != b && Against(all[a], all[b])) return true; return false;
    }
    static bool Against(Condition a, Condition b) => (a.Kind, b.Kind) switch
    {
        (Cond.WeaponReady, Cond.Reloading) or (Cond.SquadFighting, Cond.NoSquadFighting) => true,
        (Cond.EnemyWithin, Cond.NoEnemyWithin) => b.Value >= a.Value && (b.Type == null || b.Type == a.Type),
        (Cond.TargetWithin, Cond.TargetBeyond) or (Cond.HealthBelow, Cond.HealthAbove) => b.Value >= a.Value,
        (Cond.EnemiesSeen, Cond.FewerEnemiesThan) or (Cond.AlliesNear, Cond.FewerAlliesThan) => b.Value <= a.Value && b.Within >= a.Within && (b.Type == null || b.Type == a.Type),
        (Cond.TargetIs, Cond.TargetIs) => a.Type != b.Type,
        (Cond.WeOutnumber, Cond.TheyOutnumber) => a.Within == b.Within && a.Value * b.Value > 1.001f,
        _ => false,
    };

    static bool Attacks(Act a) => a is Act.Shoot or Act.ShootAhead or Act.ShootStraight or Act.ShootInRange or Act.Surround or Act.ThrowHook or Act.ThrowHookAhead;
    /// <summary>Backing away from everybody who comes into reach, before any rule that attacks.</summary>
    static string NeverFires(Package p, int i, UnitKind k, Tuning t)
    {
        var r = p.Attack[i]; float reach = t[k].Range; if (r.Do != Act.BackAway || t[k].Damage <= 0 || r.Value < reach || r.When.Any(c => c.Kind != Cond.Always && !(c.Kind == Cond.EnemyWithin && c.Type == null && c.Value >= reach))) return "";
        if (p.Attack.Take(i).Concat(p.Reflexes).Any(x => x.On && Attacks(x.Do))) return "";
        string who = RuleText.Up(RuleText.TypeNames(k)); return Words.Close(k, t) ? $"{who} have to get close to hit. With this they hardly ever do." : $"{who} reach {RuleText.Num(reach)}. Backing off at {RuleText.Num(r.Value)}, they hardly ever get to shoot.";
    }
}
