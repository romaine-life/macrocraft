namespace Macrocraft.Sim;

/// <summary>The packages that ship with the game, both the player's and the enemy's.</summary>
public static partial class Packages
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Rule T(Act a, UnitKind k, params Condition[] w) => new(a, w) { Type = k };

    // ---- given to the player

    public static Package Kite(float range = 4.5f) => new()
    {
        Name = "Kite", Note = "Shoot, back off while reloading, shoot again.",
        Attack = { R(Act.AimNearest), V(Act.BackAway, range, C(Cond.Reloading)), R(Act.Shoot) },
        LeftAlone = { R(Act.AimNearest), V(Act.BackAway, range, C(Cond.Reloading)), R(Act.Shoot, C(Cond.EnemyWithin, 6)) },
    };
    /// <summary>A Kite with its distance set far too short, for the player to fix.</summary>
    public static Package TimidKite() { var p = Kite(1.25f); p.Name = "Loose kite"; p.Note = "Backs off too late. Try a longer distance."; return p; }
    public static Package Press() => new()
    {
        Name = "Press", Note = "Step forward between shots. Clears recoil while closing in.",
        Attack = { R(Act.AimWeakest), V(Act.Chase, 1.5f, C(Cond.Reloading)), V(Act.BackAway, 1.5f, C(Cond.Reloading)), R(Act.Shoot) },
        LeftAlone = { R(Act.Shoot, C(Cond.EnemyWithin, 6)) },
    };
    public static Package Encircle() => new()
    {
        Name = "Encircle", Note = "Everyone takes a different side of the same target.",
        Attack = { R(Act.AimWithSquad), R(Act.AimNearest), R(Act.Surround) },
        LeftAlone = { R(Act.AimNearest), R(Act.Surround, C(Cond.EnemyWithin, 5)) },
    };
    public static Package Sidestep() => new()
    {
        Name = "Sidestep", Note = "Always jumps out of the way of a shell.",
        Attack = { R(Act.AimNearest), V(Act.Chase, 3, C(Cond.Reloading)), R(Act.Shoot) },
        LeftAlone = { R(Act.Shoot, C(Cond.EnemyWithin, 6)) },
        Reflexes = { R(Act.Dodge, C(Cond.ShellComing)) },
    };
    public static Package Bombard() => new()
    {
        Name = "Bombard", Note = "Shells the nearest enemy and keeps its distance.",
        Attack = { V(Act.BackAway, 6, C(Cond.Reloading)), R(Act.AimNearest), R(Act.ShootStraight) },
        LeftAlone = { R(Act.AimNearest), R(Act.ShootStraight, C(Cond.EnemyWithin, 10)) },
    };
    public static Package Headhunter() => new()
    {
        Name = "Headhunter", Note = "Goes for whatever looks most dangerous.",
        Attack = { R(Act.AimMostDangerous), V(Act.Chase, 2, C(Cond.Reloading)), R(Act.Shoot) },
        LeftAlone = { R(Act.AimMostDangerous), R(Act.Shoot, C(Cond.EnemyWithin, 6)) },
    };
    public static Package Bulwark() => new()
    {
        Name = "Bulwark", Note = "Walks in front and faces the guns.",
        Attack = { R(Act.AimNearest), R(Act.Shoot) }, LeftAlone = { R(Act.Shoot, C(Cond.EnemyWithin, 2)), R(Act.HoldStill) },
    };

    /// <summary>Everything the player owns once editing is unlocked.</summary>
    public static List<Package> Starter() => [Kite(), Press(), HoldTheLine(), FireAsYouGo(), Encircle(), Sidestep(), Bombard(), Headhunter(), Bulwark(), LooseOrder(), RollIn(), HookAndHaul(), PatchUp(), Blackout(), .. IdeasShipped()];

    // ---- the enemy's

    public static Package Chaser() => new() { Name = "Chaser", Note = "Runs at whoever is nearest.", Attack = { R(Act.AimNearest), R(Act.Shoot) } };
    public static Package Wall() => new()
    {
        Name = "Moving wall", Note = "Closes in together, shields forward.",
        Attack = { R(Act.AimNearest), R(Act.Regroup, C(Cond.NoEnemyWithin, 5)), R(Act.Shoot) }, LeftAlone = { R(Act.Shoot, C(Cond.EnemyWithin, 3)), R(Act.HoldStill) },
    };
    public static Package Behind() => new()
    {
        Name = "Behind the wall", Note = "Shoots from behind the shields and backs off when rushed.",
        Attack = { R(Act.AimWeakest), V(Act.BackAway, 3, C(Cond.Reloading)), R(Act.Shoot) }, LeftAlone = { R(Act.AimWeakest), V(Act.BackAway, 3, C(Cond.Reloading)), R(Act.Shoot, C(Cond.EnemyWithin, 7)) },
    };
    /// <summary>Shells straight until you dodge twice in a row, then guesses ahead.</summary>
    public static Package Gunner() => new()
    {
        Name = "Gunner", Note = "Aims straight, but starts leading its shots once you keep dodging.",
        Attack = { R(Act.AimNearest), V(Act.BackAway, 4, C(Cond.Reloading)), R(Act.ShootAhead, C(Cond.EnemyDodgedInARow, 2)), R(Act.ShootStraight) },
        LeftAlone = { R(Act.AimNearest), R(Act.ShootAhead, C(Cond.EnemyDodgedInARow, 2), C(Cond.EnemyWithin, 10)), R(Act.ShootStraight, C(Cond.EnemyWithin, 10)) },
    };
    public static Package Straight() => new()
    {
        Name = "Straight shooter", Note = "Always aims exactly where you are.",
        Attack = { R(Act.AimNearest), R(Act.ShootStraight) }, LeftAlone = { R(Act.AimNearest), R(Act.ShootStraight, C(Cond.EnemyWithin, 10)) },
    };
    /// <summary>Always guesses ahead, so standing still beats it.</summary>
    public static Package Guesser() => new()
    {
        Name = "Guesser", Note = "Always aims where it thinks you will dodge.",
        Attack = { R(Act.AimNearest), R(Act.ShootAhead) }, LeftAlone = { R(Act.AimNearest), R(Act.ShootAhead, C(Cond.EnemyWithin, 10)) },
    };
    /// <summary>Hunts the squishiest thing it can see and gives up on a clump.</summary>
    public static Package Pack() => new()
    {
        Name = "Wolf pack", Note = "Dives stragglers, but shies away from four or more standing together.",
        Attack = { R(Act.AimWeakest), R(Act.Shoot) }, LeftAlone = { R(Act.AimWeakest), R(Act.Shoot, C(Cond.EnemyWithin, 9)) },
    };
    public static Package Bait() => new()
    {
        Name = "Bait", Note = "Dances just out of reach, looking like a hurt lobber.",
        Attack = { V(Act.BackAway, 3.5f), V(Act.Chase, 5) }, LeftAlone = { V(Act.BackAway, 3.5f) },
    };
}
