using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>
/// One package for everything, written by hand by somebody who knows every rule and every fight. Hunts start from these, so a fight that one of them wins along with
/// most others is too easy to solve once and for all. When a hunt finds a better one, add it to <see cref="Found"/>.
/// </summary>
public static class Contenders
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Rule T(Act a, UnitKind k, params Condition[] w) => new(a, w) { Type = k };
    static Package P(string name, params Rule[] r) => new() { Name = name, Attack = r.ToList() };
    static Package S1(Package p) { p.Reflexes.Add(R(Act.Dodge, C(Cond.EnemyAimedStraightInARow, 1))); return p; }
    static Package D(Package p) { p.Reflexes.Add(R(Act.Dodge)); return p; }
    static Condition Re => C(Cond.Reloading);
    /// <summary>The plain ideas, with a dodge or a leash added.</summary>
    public static readonly List<Package> Plain =
    [
        D(P("Universal", T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), R(Act.Surround), V(Act.BackAway, 6.5f, Re))),
        P("Back 2", R(Act.AimNearest), V(Act.BackAway, 2, Re), R(Act.Shoot)), P("Back 3", R(Act.AimNearest), V(Act.BackAway, 3, Re), R(Act.Shoot)), P("Back 4.5", R(Act.AimNearest), V(Act.BackAway, 4.5f, Re), R(Act.Shoot)), P("Back 6", R(Act.AimNearest), V(Act.BackAway, 6, Re), R(Act.Shoot)),
        P("Stand", R(Act.AimNearest), R(Act.Shoot)), P("Step in", R(Act.AimNearest), V(Act.Chase, 1.5f, Re), R(Act.Shoot)), D(P("Step in+dodge", R(Act.AimNearest), V(Act.Chase, 1.5f, Re), R(Act.Shoot))), Packages.Press(), Packages.Encircle(),
        P("In front", R(Act.AimNearest), R(Act.GetInFront, Re), R(Act.Shoot)),
        P("In or back", R(Act.AimNearest), V(Act.Chase, 3, C(Cond.TargetPassing), Re), V(Act.BackAway, 5.75f, Re), R(Act.Shoot)),
        D(P("Strong/weak", T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), R(Act.Surround), V(Act.Chase, 1.5f, Re, C(Cond.WeOutnumber, 1f, null, 9)), V(Act.BackAway, 6.5f, Re), R(Act.Shoot))),
        D(P("By kind", R(Act.AimWithSquad), R(Act.Surround), V(Act.Chase, 1.5f, Re, C(Cond.EnemyWithin, 6, UnitKind.Runner)), V(Act.BackAway, 6.5f, Re, C(Cond.EnemyWithin, 9, UnitKind.Brawler)), V(Act.Chase, 1.5f, Re), R(Act.Shoot))),
        D(P("Super 1", T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), R(Act.BackToSpot, C(Cond.FarFromSpot, 9), C(Cond.NoEnemyWithin, 14, UnitKind.Lobber), C(Cond.NoEnemyWithin, 14, UnitKind.Shieldbearer)), R(Act.Surround), V(Act.Chase, 1.5f, Re, C(Cond.WeOutnumber, 1f, null, 9)), V(Act.BackAway, 6.5f, Re), R(Act.Shoot))),
        D(P("Super 2", T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), R(Act.BackToSpot, C(Cond.FarFromSpot, 9)), R(Act.Surround), V(Act.Chase, 1.5f, Re, C(Cond.WeOutnumber, 1f, null, 9)), V(Act.BackAway, 6.5f, Re), R(Act.Shoot))),
        D(P("Kite, 9 out", T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), R(Act.BackToSpot, C(Cond.FarFromSpot, 9)), R(Act.Surround), V(Act.BackAway, 6.5f, Re), R(Act.Shoot))),
        P("Press, 5 out", R(Act.AimNearest), R(Act.BackToSpot, C(Cond.FarFromSpot, 5)), V(Act.Chase, 1.5f, Re), V(Act.BackAway, 1.5f, Re), R(Act.Shoot)),
        P("Back 6, 8 out", R(Act.AimNearest), R(Act.BackToSpot, C(Cond.FarFromSpot, 8), Re), V(Act.BackAway, 6, Re), R(Act.Shoot)),
    ];
    static Condition Strong(float x = 1) => C(Cond.WeOutnumber, x, null, 9);
    static Condition Near(UnitKind k, float d) => C(Cond.EnemyWithin, d, k);
    static Condition No(float d, UnitKind? k = null) => C(Cond.NoEnemyWithin, d, k);
    /// <summary>Each with one idea about how to beat the gates.</summary>
    public static readonly List<Package> Clever =
    [
        // 1. Nothing out of reach is worth walking to, unless real shells are landing: decoys never fire.
        D(P("Let them come", T(Act.AimType, UnitKind.Lobber, C(Cond.EnemyAimedStraightInARow, 1)), T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), V(Act.Chase, 1.5f, C(Cond.EnemyAimedStraightInARow, 1), Re), R(Act.Shoot, C(Cond.EnemyAimedStraightInARow, 1)), R(Act.HoldStill, No(6.25f)), R(Act.Surround), V(Act.Chase, 1.5f, Re, Strong()), V(Act.BackAway, 6.5f, Re), R(Act.Shoot))),
        // 2. The same, but it goes to shields too, since those are slow to come.
        D(P("Come, or shields", R(Act.AimWithSquad), R(Act.HoldStill, No(6.25f), No(14, UnitKind.Shieldbearer), No(12, UnitKind.Lobber)), R(Act.Surround), V(Act.Chase, 1.5f, Re, Strong()), V(Act.BackAway, 6.5f, Re), R(Act.Shoot))),
        // 3. A rule for each kind of enemy.
        D(P("A rule each", T(Act.AimType, UnitKind.Runner, Near(UnitKind.Runner, 7)), T(Act.AimType, UnitKind.Rifle), R(Act.Surround), V(Act.Chase, 1.5f, Re, Near(UnitKind.Runner, 6)), V(Act.BackAway, 5.75f, Re, Near(UnitKind.Brawler, 9), C(Cond.TheyOutnumber, 1.05f, null, 9)), V(Act.BackAway, 4.5f, Re, Near(UnitKind.Shieldbearer, 5)), V(Act.Chase, 1.5f, Re), V(Act.BackAway, 1.5f, Re), R(Act.Shoot))),
        // 4. Reads the enemy's script: back off from whoever comes at me, step up to whoever walks past.
        D(P("Coming or passing", T(Act.AimType, UnitKind.Rifle), R(Act.AimNearest), R(Act.Surround), R(Act.GetInFront, C(Cond.TargetPassing), C(Cond.TargetWithin, 6), Re), V(Act.Chase, 1.5f, C(Cond.TargetPassing), Re), V(Act.Chase, 1.5f, Re, Strong()), V(Act.BackAway, 6.5f, Re, C(Cond.TargetComingAtMe)), V(Act.BackAway, 4.5f, Re), R(Act.Shoot))),
        // 5. Stays home for the first seconds of a fight, then goes.
        D(P("Wait, then go", T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), R(Act.Shoot, C(Cond.FightingFor, 18), Strong(1.5f)), R(Act.BackToSpot, C(Cond.FarFromSpot, 6), No(5)), R(Act.Surround), V(Act.Chase, 1.5f, Re, Strong()), V(Act.BackAway, 6.5f, Re), R(Act.Shoot))),
        // 6. Never leaves its post by more than eight, except for lobbers and shields.
        D(P("Post, with leave", T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), R(Act.BackToSpot, C(Cond.FarFromSpot, 8), No(14, UnitKind.Lobber), No(14, UnitKind.Shieldbearer)), R(Act.Surround), V(Act.Chase, 1.5f, Re, Strong()), V(Act.BackAway, 6.5f, Re), R(Act.Shoot))),
        // 7. Strong or weak, nothing else.
        D(P("Strong or weak", T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), R(Act.Surround), V(Act.Chase, 1.5f, Re, Strong(.9f)), V(Act.BackAway, 6.5f, Re), R(Act.Shoot))),
        // 8. Hovers at arm's length, like the best packages against the last balance pass.
        D(P("Arm's length", R(Act.AimWeakest), R(Act.HoldStill, No(6.25f), No(14, UnitKind.Lobber)), R(Act.Surround), V(Act.Chase, 2f, Re), V(Act.BackAway, 1.75f, Re), R(Act.Shoot))),
    ];
    static readonly Condition Straight = C(Cond.EnemyAimedStraightInARow, 1), Led = C(Cond.EnemyLedInARow, 1);
    static readonly Condition[] Quiet = [No(9, UnitKind.Brawler), No(9, UnitKind.Runner), No(9, UnitKind.Rifle), No(14, UnitKind.Shieldbearer)];
    static Rule[] Aims => [T(Act.AimType, UnitKind.Lobber, Straight), T(Act.AimType, UnitKind.Lobber, Led), T(Act.AimType, UnitKind.Runner, Near(UnitKind.Runner, 7)), T(Act.AimType, UnitKind.Brawler, Near(UnitKind.Brawler, 8)), T(Act.AimType, UnitKind.Rifle), R(Act.AimNearest)];
    static Rule[] Shelled => [V(Act.Chase, 1.5f, Straight, Re), R(Act.Shoot, Straight), V(Act.Chase, 1.5f, Led, Re), R(Act.Shoot, Led)];
    static Rule[] StrongWeak(float x) => [R(Act.Surround), V(Act.Chase, 1.5f, Re, C(Cond.TargetPassing)), V(Act.Chase, 1.5f, Re, Strong(x)), V(Act.BackAway, 6.5f, Re), R(Act.Shoot)];
    static Rule[] EachKind => [R(Act.Surround), V(Act.Chase, 1.5f, Re, Near(UnitKind.Runner, 7)), V(Act.BackAway, 5.75f, Re, Near(UnitKind.Brawler, 9), C(Cond.TheyOutnumber, 1.05f, null, 9)), V(Act.Chase, 1.5f, Re), R(Act.Shoot)];
    /// <summary>Reads the purpose of a fight from what gives it away: decoys never fire, shields hold roads, raiders walk past.</summary>
    public static readonly List<Package> Seers =
    [
        D(P("Seer A", [.. Aims, .. Shelled, R(Act.BackToSpot, [C(Cond.FarFromSpot, 5), .. Quiet]), .. StrongWeak(1)])),
        D(P("Seer B", [.. Aims, .. Shelled, R(Act.BackToSpot, C(Cond.FarFromSpot, 5), No(14, UnitKind.Shieldbearer)), .. StrongWeak(1)])),
        D(P("Seer C", [.. Aims, .. Shelled, R(Act.BackToSpot, [C(Cond.FarFromSpot, 5), .. Quiet]), .. EachKind])),
        D(P("Seer D", [.. Aims, .. Shelled, R(Act.BackToSpot, C(Cond.FarFromSpot, 4), C(Cond.TargetIs, 0, UnitKind.Lobber)), .. EachKind])),
        D(P("Seer E", [.. Aims, .. Shelled, R(Act.BackToSpot, C(Cond.FarFromSpot, 5), No(14, UnitKind.Shieldbearer)), .. EachKind])),
        D(P("Seer F", [.. Aims, .. Shelled, R(Act.HoldStill, Quiet), .. StrongWeak(.9f)])),
    ];
    static Condition Few(int n) => C(Cond.FewerEnemiesThan, n, UnitKind.Lobber, 14);
    static Rule[] Home(float leash, int few) => [R(Act.Shoot, Near(UnitKind.Lobber, 6)), R(Act.BackToSpot, C(Cond.FarFromSpot, leash), Near(UnitKind.Lobber, 14), Few(few))];
    /// <summary>
    /// The nastiest idea so far: one or two guns are a lure, so stay home for those, and three or more are the enemy, so go and get them.
    /// Then a rule for each kind of enemy.
    /// </summary>
    public static readonly List<Package> Counters =
    [
        D(P("Counter A", [T(Act.AimType, UnitKind.Runner, Near(UnitKind.Runner, 7)), T(Act.AimType, UnitKind.Rifle), .. Home(5, 3), R(Act.Surround), V(Act.Chase, 1.5f, Re, Near(UnitKind.Runner, 6)), V(Act.BackAway, 5.75f, Re, Near(UnitKind.Brawler, 9), Weak(1)), V(Act.BackAway, 5.75f, Re, Near(UnitKind.Shieldbearer, 7)), V(Act.Chase, 1.5f, Re), R(Act.Shoot)])),
        D(P("Counter B", [T(Act.AimType, UnitKind.Runner, Near(UnitKind.Runner, 7)), R(Act.AimNearest), .. Home(5, 3), R(Act.Surround), V(Act.Chase, 1.5f, Re, Near(UnitKind.Runner, 6)), V(Act.BackAway, 5.75f, Re, Near(UnitKind.Brawler, 9), Weak(1)), V(Act.Chase, 1.5f, Re), V(Act.BackAway, 1.5f, Re), R(Act.Shoot)])),
        D(P("Counter C", [T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), .. Home(5, 3), R(Act.Surround), V(Act.Chase, 1.5f, Re, Strong()), V(Act.BackAway, 6.5f, Re), R(Act.Shoot)])),
        D(P("Counter D", [R(Act.AimWithSquad), .. Home(4, 3), R(Act.Surround), V(Act.Chase, 1.5f, Re, Near(UnitKind.Runner, 6)), V(Act.BackAway, 6.5f, Re, Near(UnitKind.Brawler, 9), Weak(.95f)), V(Act.Chase, 1.5f, Re), R(Act.Shoot)])),
        new() { Name = "Counter E", Reflexes = { R(Act.Dodge, C(Cond.ShellComing)) }, Attack = [.. Home(5, 3), V(Act.BackAway, 5.5f, Near(UnitKind.Brawler, 12), Re, Weak(1)), R(Act.AimWeakest), V(Act.Chase, 1.75f, Re), V(Act.BackAway, 1.5f, Re), R(Act.Shoot)] },
    ];
    /// <summary>What the hunts found once the gates were in, newest last.</summary>
    public static readonly List<Package> Found =
    [
        new() { Name = "Found 1", Reflexes = { R(Act.Dodge, C(Cond.ShellComing)) }, Attack = { V(Act.BackAway, 5.5f, Near(UnitKind.Brawler, 12), Re), R(Act.AimWeakest), V(Act.Chase, 1.75f, Re), V(Act.BackAway, 1.5f, Re) } },
        new() { Name = "Found 2", Reflexes = { R(Act.Dodge, Straight) }, Attack = { R(Act.AimWeakest), V(Act.Chase, 1.5f, Re), R(Act.Shoot, Near(UnitKind.Runner, 9.75f)), V(Act.BackAway, 1.5f, C(Cond.HealthBelow, 50)) } },
        new() { Name = "Found 3", Reflexes = { R(Act.Dodge, Straight) }, Attack = { V(Act.BackAway, 2.5f, Re), V(Act.Chase, 1.5f, Near(UnitKind.Rifle, 7), Re), R(Act.AimWeakest), V(Act.BackAway, 4.5f, Re) } },
    ];
    static Condition Weak(float x = 1) => C(Cond.TheyOutnumber, x, null, 9);
    /// <summary>The best halves of the ones above, joined by hand after seeing which fights each one wins.</summary>
    public static readonly List<Package> Merged =
    [
        D(P("Merged A", T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), R(Act.Surround), V(Act.Chase, 1.5f, Re, Near(UnitKind.Runner, 6)), V(Act.BackAway, 6.5f, Re, Near(UnitKind.Brawler, 9), Weak(.95f)), V(Act.Chase, 1.5f, Re, Near(UnitKind.Rifle, 9)), V(Act.Chase, 1.5f, Re, Strong()), V(Act.Chase, 1.5f, Re, Near(UnitKind.Lobber, 14)), V(Act.BackAway, 6.5f, Re), R(Act.Shoot))),
        D(P("Merged B", T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), R(Act.Surround), V(Act.Chase, 1.5f, Re, Near(UnitKind.Runner, 6)), V(Act.Chase, 1.5f, Re, Near(UnitKind.Brawler, 9), Strong(1)), V(Act.BackAway, 6.5f, Re, Near(UnitKind.Brawler, 9)), V(Act.BackAway, 6.5f, Re, Near(UnitKind.Shieldbearer, 7)), V(Act.Chase, 1.5f, Re), R(Act.Shoot))),
        D(P("Merged C", R(Act.AimWithSquad), R(Act.Surround), V(Act.Chase, 1.5f, Re, Near(UnitKind.Runner, 6)), V(Act.BackAway, 6.5f, Re, Near(UnitKind.Brawler, 9), Weak(1)), V(Act.Chase, 1.5f, Re, Strong(1)), V(Act.BackAway, 5.75f, Re, Near(UnitKind.Shieldbearer, 9)), V(Act.Chase, 1.5f, Re), R(Act.Shoot))),
        D(P("Merged D", T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), R(Act.Surround), V(Act.Chase, 1.5f, Re, Near(UnitKind.Runner, 6)), V(Act.Chase, 1.5f, Re, C(Cond.TargetPassing), Near(UnitKind.Brawler, 9)), V(Act.BackAway, 6.5f, Re, Near(UnitKind.Brawler, 9)), V(Act.BackAway, 6.5f, Re, Near(UnitKind.Shieldbearer, 9)), V(Act.Chase, 1.5f, Re), R(Act.Shoot))),
        D(P("Merged E", T(Act.AimType, UnitKind.Rifle), R(Act.AimWithSquad), R(Act.Surround), V(Act.Chase, 1.5f, Re, Near(UnitKind.Runner, 6)), V(Act.BackAway, 6.5f, Re, Weak(1)), V(Act.Chase, 1.5f, Re, Near(UnitKind.Rifle, 9)), V(Act.BackAway, 6.5f, Re), R(Act.Shoot))),
        S1(P("Merged F", R(Act.AimWithSquad), R(Act.Surround), V(Act.Chase, 1.5f, Re, Near(UnitKind.Runner, 6)), V(Act.BackAway, 6.5f, Re, Near(UnitKind.Brawler, 9), Weak(1)), V(Act.Chase, 1.5f, Re, Strong(1)), V(Act.BackAway, 5.75f, Re, Near(UnitKind.Shieldbearer, 9)), V(Act.Chase, 1.5f, Re), R(Act.Shoot))),
    ];
    public static IEnumerable<Package> All => Plain.Concat(Clever).Concat(Seers).Concat(Merged).Concat(Found).Concat(Counters);
}
