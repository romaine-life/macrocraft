using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>Packages that once beat nearly every fight. Each new hunt starts from them, so an old hole cannot quietly reopen.</summary>
public static class Champions
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null) => new(k, v, t);
    static Rule R(Act a, float v, UnitKind? t, params Condition[] w) => new(a, w) { Value = v, Type = t };
    static Package P(string name, params Rule[] r) => new() { Name = name, Attack = r.ToList(), Reflexes = { R(Act.Dodge, 0, null) } };

    public static readonly List<Package> All =
    [
        // 2026-12-24, 11 of 12: melee surrounds, shooters (for whom that rule did nothing) kite.
        P("Champion 1", R(Act.AimType, 0, UnitKind.Rifle, C(Cond.WeaponReady)), R(Act.Surround, 0, null), R(Act.BackAway, 5.75f, null, C(Cond.Reloading))),
        P("Champion 2", R(Act.AimType, 0, UnitKind.Rifle), R(Act.Surround, 0, null), R(Act.BackAway, 5.75f, null, C(Cond.EnemyWithin, 11, UnitKind.Shieldbearer), C(Cond.Reloading)), R(Act.Chase, 3, null, C(Cond.EnemyWithin, 5, UnitKind.Rifle), C(Cond.Reloading)), R(Act.BackAway, 6, null, C(Cond.Reloading))),
        P("Champion 3", R(Act.AimWithSquad, 0, null), R(Act.Surround, 0, null), R(Act.BackAway, 5.75f, null, C(Cond.Reloading))),
        P("Champion 4", R(Act.AimWeakest, 0, null), R(Act.Chase, 6, null), R(Act.Surround, 0, null), R(Act.BackAway, 8, null, C(Cond.Reloading))),
    ];
}
