namespace Macrocraft.Sim;

/// <summary>Short words for what a unit is doing this instant, and a rule's sentence said the way that kind of unit would. Fights and replays label units with these.</summary>
public static class Words
{
    /// <summary>Whether a kind fights at arm's length, so it hits rather than shoots.</summary>
    public static bool Close(UnitKind k, Tuning t) => t[k].Damage > 0 && t[k].Range < 1.5f;

    /// <summary>A rule's sentence for a kind that has no gun.</summary>
    public static string For(string s, bool close) => !close ? s : s.Replace("my last shot", "my last blow").Replace("my next shot", "my next blow").Replace("shoot", "hit");

    /// <summary>One or two words, because dozens of these can be on screen in one fight.</summary>
    public static string Short(Act a, bool close = false) => a switch
    {
        Act.Shoot or Act.ShootInRange => close ? "hit" : "shoot", Act.BackToSpot => "go back", Act.ShootAhead => "shoot ahead", Act.ShootStraight => "shoot straight", Act.Chase => "close in", Act.BackAway => "back away", Act.BackToSquad => "back to squad", Act.BackToStart => "run home",
        Act.HoldStill => "hold still", Act.Dodge => "dodge", Act.Surround => "surround", Act.Regroup => "wait for squad", Act.Spread => "spread out", Act.Flank => "circle behind", Act.GetInFront => "cut off", Act.Continue => "keep going",
        Act.ThrowHook => "throw hook", Act.ThrowHookAhead => "hook ahead", Act.Sidestep => "step aside", Act.LightFuse => "light fuse", Act.MendWorst or Act.MendNearest or Act.MendType or Act.MendSame => "mend", Act.RaiseField => "raise field", Act.LowerField => "lower field", Act.BlowHorn => "blow horn",
        Act.AimNearest or Act.AimWeakest or Act.AimMostDangerous or Act.AimType or Act.AimWithSquad or Act.AimFarthest or Act.AimFinishable or Act.AimCrowd or Act.AimAttackers or Act.AimShared or Act.AimNearSpot or Act.AimNearBase => "aim", _ => a.ToString().ToLowerInvariant()
    };

    /// <summary>The same for a rule. A guess that counts on a jump back shoots behind people, not ahead of them.</summary>
    public static string Short(Rule r, bool close = false) => r is { Do: Act.ShootAhead, Value: > 0 } ? "shoot behind" : Short(r.Do, close);

    /// <summary>What this unit is up to: the rule it is following, or what it was told if no rule is in charge. Empty when there is nothing worth saying.</summary>
    public static string Doing(UnitFrame u, Tuning t)
    {
        if (u.Kind.IsBuilding() || u.Kind == UnitKind.Worker && u.Order == OrderKind.Idle) return ""; // Workers with no orders are mining.
        if (u.Package != null && u.Rule >= 0 && u.Rule < u.Package[u.Part].Count)
        {
            var rule = u.Package[u.Part][u.Rule];
            // Told to shoot, but still walking there: saying "shoot" would hide the very thing that goes wrong.
            return rule.Do is Act.Shoot or Act.ShootAhead or Act.ShootStraight && u.Phase == Phase.Ready && u.Vel.LengthSquared() > .1f ? "move in" : Short(rule, Close(u.Kind, t));
        }
        return u.Order switch { OrderKind.Move => "go where told", OrderKind.Hold => "hold", OrderKind.Idle => u.Package == null ? "no orders" : "", _ => u.Package == null ? "attack" : "" };
    }

    /// <summary>The distances in a rule that are measured from where the unit was sent.</summary>
    public static IEnumerable<float> SpotDistances(Rule r) { foreach (var c in r.When) if (c.Kind is Cond.EnemyNearSpot or Cond.FarFromSpot) yield return c.Value; }

    /// <summary>The distances from the unit to somebody that a rule talks about, so they can be drawn on the ground.</summary>
    public static IEnumerable<float> Distances(Rule r)
    {
        if (r.Do is Act.BackAway or Act.Chase && r.Value > 0) yield return r.Value;
        foreach (var c in r.When) if (c.Kind is Cond.EnemyWithin or Cond.NoEnemyWithin or Cond.TargetWithin or Cond.TargetBeyond or Cond.FriendWithin or Cond.FriendAttacked or Cond.EnemyCharging) yield return c.Value;
    }
}
