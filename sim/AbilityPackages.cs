namespace Macrocraft.Sim;

/// <summary>Packages for kegs, harpooners, medics and jammers, and for fighting them.</summary>
public static partial class Packages
{
    /// <param name="alone">Left alone, the same as Attack once an enemy is this close.</param>
    static Package P(string name, string note, float alone, params Rule[] r) => new() { Name = name, Note = note, Attack = r.ToList(), AloneWithin = alone };

    /// <summary>A sensible package for a kind of unit, for either side.</summary>
    public static Package Usual(UnitKind k, bool enemy) => k switch
    {
        UnitKind.Rifle => enemy ? Behind() : Kite(), UnitKind.Lobber => enemy ? Gunner() : Bombard(), UnitKind.Shieldbearer => enemy ? Wall() : Bulwark(), UnitKind.Decoy => Bait(), UnitKind.Keg => enemy ? ShortFuse() : RollIn(),
        UnitKind.Harpooner => enemy ? Fisher() : HookAndHaul(), UnitKind.Medic => enemy ? FieldMedic() : PatchUp(), UnitKind.Jammer => enemy ? Smother() : Blackout(), UnitKind.Brawler => enemy ? Chaser() : Encircle(), _ => Chaser(),
    };

    // ---- given to the player

    public static Package RollIn() => P("Roll in", "Kegs keep apart, head for the thickest crowd and go off in the middle of it.", 8,
        R(Act.AimCrowd), R(Act.LightFuse, C(Cond.EnemiesSeen, 3, null, 1.2f)), V(Act.Spread, 1.75f, C(Cond.NoEnemyWithin, 4)), R(Act.Shoot));
    public static Package HookAndHaul() => P("Hook and haul", "Waits for a clear line, then drags the most dangerous enemy over.", 8,
        R(Act.AimMostDangerous), R(Act.ThrowHookAhead, C(Cond.AbilityReady), C(Cond.TargetClear), C(Cond.TargetBeyond, 2)), R(Act.Shoot));
    public static Package PatchUp() => P("Patch up", "Stays with one friend until it is nearly well, then moves to whoever is worst off. Runs behind the squad when somebody gets close.", 14,
        R(Act.BackToSquad, C(Cond.EnemyWithin, 1.25f)), R(Act.MendWorst, C(Cond.MendingAbove, 85)), R(Act.MendSame), R(Act.MendWorst), R(Act.BackToSquad));
    /// <summary>For a squad with a captain of its own. It can tell that somebody is close, and nothing about who is still to come.</summary>
    public static Package SoundTheCharge() => new()
    {
        Name = "Sound the charge", Note = "Blows your captain's horn once somebody is close. Then everyone takes a different side of the same target.",
        Attack = { R(Act.BlowHorn, C(Cond.EnemyWithin, 3)), R(Act.AimWithSquad), R(Act.AimNearest), R(Act.Surround) }, AloneWithin = 6,
    };
    public static Package Blackout() => P("Blackout", "Walks with the squad and raises its field once enemies are inside it.", 10,
        R(Act.RaiseField, C(Cond.EnemyWithin, 9.5f)), V(Act.BackAway, 4, C(Cond.EnemyWithin, 2)), V(Act.Chase, 3));
    /// <summary>For rifles facing kegs or harpooners.</summary>
    public static Package LooseOrder()
    {
        var p = P("Loose order", "Shoots kegs first, keeps apart while they roll in, and steps out of the way of hooks.", 8,
            T(Act.AimType, UnitKind.Keg, C(Cond.EnemyWithin, 8, UnitKind.Keg)), R(Act.AimNearest), V(Act.BackAway, 5, C(Cond.Reloading), C(Cond.EnemyWithin, 5)), V(Act.Spread, 1.75f, C(Cond.Reloading)), R(Act.Shoot));
        p.Reflexes.Add(R(Act.Sidestep, C(Cond.HookComing))); return p;
    }

    // ---- the enemy's

    /// <summary>Rolls at the nearest thing, so one tough unit out in front takes the whole blast.</summary>
    public static Package ShortFuse() => P("Short fuse", "Rolls at whoever is nearest, all at once.", 14, R(Act.AimNearest), R(Act.Shoot));
    /// <summary>Throws straight, so anything walking sideways is safe, and it can be baited into throwing at nothing.</summary>
    public static Package Fisher() => P("Fisher", "Hooks whoever looks weakest, throwing straight at where they stand.", 14,
        R(Act.AimWeakest), R(Act.ThrowHook, C(Cond.TargetClear), C(Cond.TargetBeyond, 2)), R(Act.Shoot));
    /// <summary>Chases whoever is worst off, so spreading damage around keeps its beam weak.</summary>
    public static Package FieldMedic() => P("Field medic", "Always turns to whoever is hurt worst.", 14, R(Act.MendWorst), R(Act.BackToSquad));
    /// <summary>For brawlers or runners. They run past everybody else, so a squad standing in the way gets free hits.</summary>
    public static Package MedicsFirst() => P("Medics first", "Runs past everyone to get at your medics.", 14, T(Act.AimType, UnitKind.Medic), R(Act.AimNearest), R(Act.Shoot));
    /// <summary>Stays behind its fighters, close enough to cover them. It is fragile: with the packages off, one click on it wins the fight that waiting would lose.</summary>
    public static Package Smother() => P("Smother", "Raises its field as soon as two of you are near, and hides behind the others.", 14, R(Act.RaiseField, C(Cond.EnemiesSeen, 2, null, 9)), V(Act.BackAway, 4.5f), V(Act.Chase, 5));
}
