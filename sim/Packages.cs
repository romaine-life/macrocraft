namespace Macrocraft.Sim;

/// <summary>The packages that ship with the game, both the player's and the enemy's.</summary>
public static class Packages
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };

    public static Package Kite(float range = 4.5f) => new()
    {
        Name = "Kite", Note = "Shoot, back off while reloading, shoot again.",
        Attack = { R(Act.AimNearest), V(Act.BackAway, range, C(Cond.Reloading)), R(Act.Shoot) },
        LeftAlone = { R(Act.AimNearest), V(Act.BackAway, range, C(Cond.Reloading)), R(Act.Shoot, C(Cond.EnemyWithin, 6)) },
    };
    public static Package Press() => new()
    {
        Name = "Press", Note = "Step forward between shots. Clears recoil while closing in.",
        Attack = { R(Act.AimWeakest), V(Act.Chase, 2.5f, C(Cond.Reloading)), R(Act.Shoot) },
        LeftAlone = { R(Act.Shoot, C(Cond.EnemyWithin, 6)) },
    };
    public static Package Encircle() => new()
    {
        Name = "Encircle", Note = "Each brawler takes a different side of the same target.",
        Attack = { R(Act.AimWithSquad), R(Act.AimNearest), R(Act.Surround) },
        LeftAlone = { R(Act.AimNearest), R(Act.Surround, C(Cond.EnemyWithin, 5)) },
    };
}
