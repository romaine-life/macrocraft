namespace Macrocraft.Sim;

/// <summary>Packages for kegs, harpooners, medics and jammers, and for fighting them.</summary>
public static partial class Packages
{
    static Package Both(string name, string note, params Rule[] r) => new() { Name = name, Note = note, Attack = r.ToList(), LeftAlone = r.Select(x => x.Clone()).ToList() };

    /// <summary>A sensible package for a kind of unit, for either side.</summary>
    public static Package Usual(UnitKind k, bool enemy) => k switch
    {
        UnitKind.Rifle => enemy ? Behind() : Kite(), UnitKind.Lobber => enemy ? Gunner() : Bombard(), UnitKind.Shieldbearer => enemy ? Wall() : Bulwark(), UnitKind.Decoy => Bait(), UnitKind.Keg => enemy ? ShortFuse() : RollIn(),
        UnitKind.Harpooner => enemy ? Fisher() : HookAndHaul(), UnitKind.Medic => enemy ? FieldMedic() : PatchUp(), UnitKind.Jammer => enemy ? Smother() : Blackout(), UnitKind.Brawler => enemy ? Chaser() : Encircle(), _ => Chaser(),
    };

    // ---- given to the player

    public static Package RollIn() => Both("Roll in", "Kegs keep apart, head for the thickest crowd and go off in the middle of it.",
        R(Act.AimCrowd), R(Act.LightFuse, C(Cond.EnemiesSeen, 3, null, 1.2f)), V(Act.Spread, 1.75f, C(Cond.NoEnemyWithin, 4)), R(Act.Shoot));
    public static Package HookAndHaul() => Both("Hook and haul", "Waits for a clear line, then drags the most dangerous enemy over.",
        R(Act.AimMostDangerous), R(Act.ThrowHookAhead, C(Cond.AbilityReady), C(Cond.TargetClear), C(Cond.TargetBeyond, 2)), R(Act.Shoot));
    public static Package PatchUp() => Both("Patch up", "Stays with one friend until it is nearly well, then moves to whoever is worst off. Runs behind the squad when somebody gets close.",
        R(Act.BackToSquad, C(Cond.EnemyWithin, 1.25f)), R(Act.MendWorst, C(Cond.MendingAbove, 85)), R(Act.MendSame), R(Act.MendWorst), R(Act.BackToSquad));
    public static Package Blackout() => Both("Blackout", "Walks with the squad and raises its field once enemies are inside it.",
        R(Act.RaiseField, C(Cond.EnemyWithin, 9.5f)), V(Act.BackAway, 4, C(Cond.EnemyWithin, 2)), V(Act.Chase, 3));
    /// <summary>For rifles facing kegs or harpooners.</summary>
    public static Package LooseOrder()
    {
        var p = Both("Loose order", "Shoots kegs first, keeps apart while they roll in, and steps out of the way of hooks.",
            T(Act.AimType, UnitKind.Keg, C(Cond.EnemyWithin, 8, UnitKind.Keg)), R(Act.AimNearest), V(Act.BackAway, 5, C(Cond.Reloading), C(Cond.EnemyWithin, 5)), V(Act.Spread, 1.75f, C(Cond.Reloading)), R(Act.Shoot));
        p.Reflexes.Add(R(Act.Sidestep, C(Cond.HookComing))); return p;
    }

    // ---- the enemy's

    /// <summary>Rolls at the nearest thing, so one tough unit out in front takes the whole blast.</summary>
    public static Package ShortFuse() => Both("Short fuse", "Rolls at whoever is nearest, all at once.", R(Act.AimNearest), R(Act.Shoot));
    /// <summary>Throws straight, so anything walking sideways is safe, and it can be baited into throwing at nothing.</summary>
    public static Package Fisher() => Both("Fisher", "Hooks whoever looks weakest, throwing straight at where they stand.",
        R(Act.AimWeakest), R(Act.ThrowHook, C(Cond.TargetClear), C(Cond.TargetBeyond, 2)), R(Act.Shoot));
    /// <summary>Chases whoever is worst off, so spreading damage around keeps its beam weak.</summary>
    public static Package FieldMedic() => Both("Field medic", "Always turns to whoever is hurt worst.", R(Act.MendWorst), R(Act.BackToSquad));
    /// <summary>For brawlers or runners. They run past everybody else, so a squad standing in the way gets free hits.</summary>
    public static Package MedicsFirst() => Both("Medics first", "Runs past everyone to get at your medics.", T(Act.AimType, UnitKind.Medic), R(Act.AimNearest), R(Act.Shoot));
    /// <summary>Stays behind its fighters, close enough to cover them. It is fragile: with the packages off, one click on it wins the fight that waiting would lose.</summary>
    public static Package Smother() => Both("Smother", "Raises its field as soon as two of you are near, and hides behind the others.", R(Act.RaiseField, C(Cond.EnemiesSeen, 2, null, 9)), V(Act.BackAway, 4.5f), V(Act.Chase, 5));
}
