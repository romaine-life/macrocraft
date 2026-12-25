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
        Attack = { R(Act.AimNearest), V(Act.BackAway, range, C(Cond.Reloading)), R(Act.Shoot) }, AloneWithin = 6,
    };
    /// <summary>A Kite with its distance set far too short, for the player to fix.</summary>
    public static Package TimidKite() { var p = Kite(1.25f); p.Name = "Loose kite"; p.Note = "Backs off too late. Try a longer distance."; return p; }
    public static Package Press() => new()
    {
        Name = "Press", Note = "Step forward between shots. Clears recoil while closing in.",
        Attack = { R(Act.AimWeakest), V(Act.Chase, 1.5f, C(Cond.Reloading)), V(Act.BackAway, 1.5f, C(Cond.Reloading)), R(Act.Shoot) }, AloneWithin = 6,
    };
    public static Package Encircle() => new()
    {
        Name = "Encircle", Note = "Everyone takes a different side of the same target.",
        Attack = { R(Act.AimWithSquad), R(Act.AimNearest), R(Act.Surround) }, AloneWithin = 6,
    };
    public static Package Sidestep() => new()
    {
        Name = "Sidestep", Note = "Always jumps out of the way of a shell.",
        Attack = { R(Act.AimNearest), V(Act.Chase, 3, C(Cond.Reloading)), R(Act.Shoot) }, AloneWithin = 6,
        Reflexes = { R(Act.Dodge, C(Cond.ShellComing)) },
    };
    /// <summary>The two halves of a bet: the same package twice, and all there is between them is the reflex.</summary>
    public static Package AlwaysDodge() { var p = NeverDodge(); p.Name = "Always dodge"; p.Note = "Walks in shooting, and jumps out of the way of every shell."; p.Reflexes.Add(R(Act.Dodge, C(Cond.ShellComing))); return p; }
    public static Package NeverDodge() => new()
    {
        Name = "Never dodge", Note = "Walks in shooting, shells or no shells.",
        Attack = { R(Act.AimNearest), V(Act.Chase, 2.5f, C(Cond.Reloading)), R(Act.Shoot) }, AloneWithin = 6,
    };
    public static Package Bombard() => new()
    {
        Name = "Bombard", Note = "Shells the nearest enemy and keeps its distance.",
        Attack = { V(Act.BackAway, 6, C(Cond.Reloading)), R(Act.AimNearest), R(Act.ShootStraight) }, AloneWithin = 10,
    };
    public static Package Headhunter() => new()
    {
        Name = "Headhunter", Note = "Hits the most dangerous enemy in reach. Doesn't go looking for guns far away.",
        Attack = { R(Act.AimMostDangerous), V(Act.Chase, 2, C(Cond.Reloading)), R(Act.Shoot) }, AloneWithin = 6,
    };
    /// <summary>Has Left alone rules of its own: put somewhere, it holds that line and hits only what comes up to it.</summary>
    public static Package Bulwark() => new()
    {
        Name = "Bulwark", Note = "Walks in front and faces the guns.",
        Attack = { R(Act.AimNearest), R(Act.Shoot) }, LeftAlone = { R(Act.Shoot, C(Cond.EnemyWithin, 2)), R(Act.HoldStill) },
    };

    /// <summary>Everything the player owns once editing is unlocked.</summary>
    public static List<Package> Starter() => [Kite(), Press(), HoldTheLine(), FireAsYouGo(), Encircle(), Sidestep(), Bombard(), Headhunter(), Bulwark(), LooseOrder(), RollIn(), HookAndHaul(), PatchUp(), Blackout(), .. IdeasShipped()];

    // ---- the enemy's

    public static Package Chaser() => new() { Name = "Chaser", Note = "Runs at whoever is nearest.", Attack = { R(Act.AimNearest), R(Act.Shoot) }, AloneWithin = 8 };
    /// <summary>Has Left alone rules of its own, for the same reason as <see cref="Bulwark"/>.</summary>
    public static Package Wall() => new()
    {
        Name = "Moving wall", Note = "Closes in together, shields forward.",
        Attack = { R(Act.AimNearest), R(Act.Regroup, C(Cond.NoEnemyWithin, 5)), R(Act.Shoot) }, LeftAlone = { R(Act.Shoot, C(Cond.EnemyWithin, 3)), R(Act.HoldStill) },
    };
    /// <summary>
    /// A ring that nobody can pull apart. It lets people come and go, and hits only whoever steps right up to it. But touch one of them, and all of them come.
    /// When each of them set out as soon as somebody was near, they came one by one, and whoever turned back in front of them fought three at a time.
    /// It says itself how far is too far from the spot, so the usual leash does not count. With that one, those from the far side stopped halfway, and even Kite pulled them apart.
    /// </summary>
    public static Package BackToBack() => new()
    {
        Name = "Back to back", Note = "Waits in a ring. Touch one, and all of them come for you.",
        Attack = { R(Act.AimNearest), R(Act.Shoot) },
        LeftAlone = { R(Act.AimNearest), R(Act.Shoot, C(Cond.EnemyWithin, 2)), R(Act.Shoot, C(Cond.FriendAttacked, 14)), R(Act.BackToSpot, C(Cond.FarFromSpot, 1)), R(Act.HoldStill) },
    };
    public static Package Behind() => new()
    {
        Name = "Behind the wall", Note = "Shoots from behind the shields and backs off when rushed.",
        Attack = { R(Act.AimWeakest), V(Act.BackAway, 3, C(Cond.Reloading)), R(Act.Shoot) }, AloneWithin = 8,
    };
    /// <summary>Shells straight until you dodge twice in a row, then guesses ahead.</summary>
    public static Package Gunner() => new()
    {
        Name = "Gunner", Note = "Aims straight, but starts leading its shots once you keep dodging.",
        Attack = { R(Act.AimNearest), V(Act.BackAway, 4, C(Cond.Reloading)), R(Act.ShootAhead, C(Cond.EnemyDodgedInARow, 2)), R(Act.ShootStraight) }, AloneWithin = 11.5f,
    };
    public static Package Straight() => new()
    {
        Name = "Straight shooter", Note = "Always aims exactly where you are.",
        Attack = { R(Act.AimNearest), R(Act.ShootStraight) }, AloneWithin = 11.5f,
    };
    /// <summary>Always aims where you would jump back to, even while you walk at it. So walking on beats it, and jumping doesn't. The value of 1 asks for that.</summary>
    public static Package Guesser() => new()
    {
        Name = "Guesser", Note = "Always aims behind you, where you would jump.",
        Attack = { R(Act.AimNearest), V(Act.ShootAhead, 1) }, AloneWithin = 11.5f,
    };
    /// <summary>Hunts the squishiest thing it can see and gives up on a clump.</summary>
    public static Package Pack() => new()
    {
        Name = "Wolf pack", Note = "Dives stragglers, but shies away from four or more standing together.",
        Attack = { R(Act.AimWeakest), R(Act.Shoot) }, AloneWithin = 9,
    };
    public static Package Bait() => new()
    {
        Name = "Bait", Note = "Dances just out of reach, looking like a hurt lobber.",
        Attack = { V(Act.BackAway, 3.5f), V(Act.Chase, 5) }, AloneWithin = 8,
    };
    /// <summary>Stands where it was put: all looks.</summary>
    public static Package Canvas() => new() { Name = "Canvas", Note = "Stands still and looks like a hurt lobber.", LeftAlone = { R(Act.HoldStill) } };
    /// <summary>A gun crew that holds its fire until somebody is close, and then shells like a Gunner. It also fires at whoever is in reach once somebody attacks one of the guns, so nobody picks them off one at a time.</summary>
    public static Package QuietGun(float wakes = 7.5f) => new()
    {
        Name = "Quiet gun", Note = "Holds its fire until you come close, or attack one of the guns.", Attack = Gunner().Attack,
        LeftAlone = { R(Act.AimNearest), R(Act.ShootAhead, C(Cond.EnemyDodgedInARow, 2), C(Cond.EnemyWithin, wakes)), R(Act.ShootStraight, C(Cond.EnemyWithin, wakes)), R(Act.ShootStraight, C(Cond.FriendAttacked, 14), C(Cond.EnemyWithin, 10)), R(Act.HoldStill) },
    };
    /// <summary>
    /// Stays by the guns, whoever dances about in front of them. But touch one gun, and all of the guards come at once. It is what <see cref="BackToBack"/> does, for somebody who stands behind what he guards.
    /// When each of them ran at whoever came near, they came one by one, and whoever turned back in front of them could shoot them one by one too, at the end of their leash.
    /// </summary>
    public static Package GunGuard() => new()
    {
        Name = "Gun guard", Note = "Stays by the guns. Touch one of them, and all the guards come at once.", Attack = Chaser().Attack,
        LeftAlone = { R(Act.AimNearest), R(Act.Shoot, C(Cond.EnemyWithin, 4)), R(Act.Shoot, C(Cond.TargetedBy, 1)), R(Act.Shoot, C(Cond.FriendAttacked, 14)), R(Act.BackToSpot, C(Cond.FarFromSpot, 1)), R(Act.HoldStill) },
    };
}
