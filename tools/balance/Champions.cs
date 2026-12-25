using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>
/// The strongest single packages any search has found, against several versions of the numbers. Each new hunt starts from them,
/// so an old hole cannot quietly reopen. Which version each one beat is in the comment above it.
/// </summary>
public static class Champions
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Rule T(Act a, UnitKind t, params Condition[] w) => new(a, w) { Type = t };
    static Package P(string name, Rule[] reflexes, params Rule[] attack) => new() { Name = name, Attack = attack.ToList(), AloneWithin = Package.UsualAlone, Reflexes = reflexes.ToList() };
    static Condition Reload => C(Cond.Reloading);
    static Condition Shell => C(Cond.ShellComing);
    static Condition Near(UnitKind k, float d) => C(Cond.EnemyWithin, d, k);
    static Rule[] Always => [R(Act.Dodge)];

    public static readonly List<Package> All =
    [
        // Against the numbers on main on 2026-12-24 at 5:15 PM: 11, 11, 10 and 11 of 12.
        // Melee units surround; for shooters that rule does nothing, so they fall through to the kite below it.
        P("Champion 1", Always, T(Act.AimType, UnitKind.Rifle, C(Cond.WeaponReady)), R(Act.Surround), V(Act.BackAway, 5.75f, Reload)),
        P("Champion 2", Always, T(Act.AimType, UnitKind.Rifle), R(Act.Surround), V(Act.BackAway, 5.75f, Near(UnitKind.Shieldbearer, 11), Reload), V(Act.Chase, 3, Near(UnitKind.Rifle, 5), Reload), V(Act.BackAway, 6, Reload)),
        P("Champion 3", Always, R(Act.AimWithSquad), R(Act.Surround), V(Act.BackAway, 5.75f, Reload)),
        P("Champion 4", Always, R(Act.AimWeakest), V(Act.Chase, 6), R(Act.Surround), V(Act.BackAway, 8, Reload)),
        // The same numbers, except that Surround also moves shooters: 11 and 10 of 12. These do not lean on that loophole.
        P("Champion 5", [V(Act.BackAway, 4.5f, Reload), R(Act.Dodge)], V(Act.BackAway, 6, Near(UnitKind.Shieldbearer, 5), Reload), R(Act.AimWeakest), V(Act.Chase, 2.25f, Reload)),
        P("Champion 6", [R(Act.Dodge, C(Cond.EnemyAimedStraightInARow, 1))], V(Act.BackAway, 3, Reload), V(Act.Chase, 1.5f, Near(UnitKind.Rifle, 7), Reload), R(Act.AimWeakest), V(Act.BackAway, 4.5f, Reload), R(Act.Shoot)),
        // Against the unfinished retune (rifles hit harder up close): 9, 8, 9 and 9 of 12.
        P("Champion 7", [R(Act.Shoot, C(Cond.EnemiesSeen, 7, UnitKind.Runner, 7))], V(Act.BackAway, 3.5f, Reload), V(Act.BackAway, 4.5f, Near(UnitKind.Brawler, 12), Reload), R(Act.AimWeakest), V(Act.Chase, 2, Reload), R(Act.Shoot)),
        P("Champion 8", [R(Act.Dodge, C(Cond.EnemyAimedStraightInARow, 1))], R(Act.AimWeakest), V(Act.Chase, 1.5f, Reload), R(Act.Shoot, Near(UnitKind.Runner, 9.75f)), V(Act.BackAway, 1.5f, C(Cond.HealthBelow, 50)), V(Act.BackAway, 1.75f, Reload)),
        P("Champion 9", [R(Act.Dodge, Shell, C(Cond.EnemiesSeen, 3, null, 12))], R(Act.AimWeakest, Near(UnitKind.Shieldbearer, 4.25f)), V(Act.Chase, 1.5f, Near(UnitKind.Shieldbearer, 5), Reload), V(Act.BackAway, 1, Reload), R(Act.Shoot, Near(UnitKind.Shieldbearer, 5)), V(Act.BackAway, 5.25f, Reload)),
        P("Champion 10", Always, T(Act.AimType, UnitKind.Rifle), V(Act.BackAway, 5.75f, Reload)),
        P("Champion 11", [R(Act.Dodge, Shell), R(Act.HoldStill, Shell, Reload)], V(Act.BackAway, 5.5f, Near(UnitKind.Brawler, 12), Reload), R(Act.AimWeakest), V(Act.Chase, 1.75f, Reload), V(Act.BackAway, 1.5f, Reload)),
        // From hunts partway through the unfinished retune. On its final numbers they win 7 and 8 of 12 shifted fights.
        P("Champion 12", [], V(Act.BackAway, 4.5f, Near(UnitKind.Runner, 6), Reload), R(Act.Shoot, Near(UnitKind.Runner, 6)), R(Act.AimWeakest, C(Cond.EnemyWithin, 1)), V(Act.BackAway, 4, Reload), V(Act.BackAway, 1), V(Act.Chase, 1.5f, Reload)),
        P("Champion 13", [V(Act.BackAway, 1.5f, Near(UnitKind.Brawler, 6.75f)), R(Act.Dodge, C(Cond.EnemyAimedStraightInARow, 1))], V(Act.BackAway, 4.5f, Reload), T(Act.AimType, UnitKind.Rifle), V(Act.Chase, 1.25f, Reload)),
        // Against main at 5:39 PM: 10 and 9 of 12. The second hovers between 2 and 3.5 away, and comes closest to winning both
        // the fight where brawlers chase you and the rebuilt one where they go for a depot.
        P("Champion 14", Always, R(Act.AimWeakest), R(Act.Surround), V(Act.BackAway, 6, Reload)),
        P("Champion 15", [], V(Act.BackAway, 3.5f, Reload), R(Act.AimWeakest), V(Act.Chase, 2, Reload)),
    ];
}
