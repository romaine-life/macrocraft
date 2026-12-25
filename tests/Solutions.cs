using System.Numerics; using Macrocraft.Sim;
/// <summary>One worked answer per fight, to prove each can be won. Kept out of the game so it gives nothing away.</summary>
public static class Solutions
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Rule T(Act a, UnitKind k, params Condition[] w) => new(a, w) { Type = k };
    static Package P(params Rule[] r) => new() { Name = "Answer", Attack = r.ToList(), LeftAlone = r.Select(x => x.Clone()).ToList() };
    static Package WithReflex(Package p, params Rule[] r) { p = p.Clone(); p.Reflexes = r.ToList(); return p; }

    static readonly Package Flankers = P(T(Act.AimType, UnitKind.Rifle), R(Act.Shoot));
    static readonly Package AntiShield = P(R(Act.AimNearest), V(Act.BackAway, 4.5f, C(Cond.Reloading)), R(Act.Shoot));
    static readonly Package Forward = P(R(Act.AimNearest), V(Act.Chase, 1.5f, C(Cond.Reloading)), V(Act.BackAway, 1.5f, C(Cond.Reloading)), R(Act.Shoot));
    static readonly Package RiflesFirst = P(T(Act.AimType, UnitKind.Rifle), V(Act.Chase, 1.5f, C(Cond.Reloading)), V(Act.BackAway, 1.5f, C(Cond.Reloading)), R(Act.Shoot));
    static readonly Package Lobbed = P(T(Act.AimType, UnitKind.Lobber), V(Act.Chase, 1f, C(Cond.Reloading)), R(Act.Shoot));
    static readonly Rule DodgeStraight = R(Act.Dodge, C(Cond.ShellComing), C(Cond.EnemyAimedStraightInARow, 1));
    static readonly Package StandForRunners = P(T(Act.AimType, UnitKind.Runner, C(Cond.EnemyWithin, 5, UnitKind.Runner)), R(Act.AimNearest), V(Act.Chase, 0.1f, C(Cond.Reloading), C(Cond.EnemyWithin, 5, UnitKind.Runner)), V(Act.BackAway, 4.5f, C(Cond.Reloading), C(Cond.NoEnemyWithin, 5, UnitKind.Runner)), R(Act.Shoot));

    /// <summary>Shoots whatever comes, stepping to and fro, but never strays from its post.</summary>
    static Package Guard(float leash, params Rule[] first) => P([.. first, R(Act.BackToSpot, C(Cond.FarFromSpot, leash)), R(Act.HoldStill, C(Cond.NoEnemyWithin, 6)), V(Act.Chase, 1.5f, C(Cond.Reloading)), V(Act.BackAway, 1.5f, C(Cond.Reloading)), R(Act.Shoot)]);
    static readonly Package RunnersFirst = Guard(6, T(Act.AimType, UnitKind.Runner));

    public sealed record Step(float At, int Group, Package? Package, Vector2? Attack = null, Vector2? Move = null);
    public static readonly Dictionary<string, Step[]> For = new()
    {
        ["overrun"] = [new(0, 1, Packages.Kite())],
        ["ring"] = [new(0, 1, Packages.Encircle())],
        ["two-fronts"] = [new(0, 1, Packages.Kite()), new(0, 2, Packages.Guard())],
        ["change-of-plan"] = [new(0, 1, Packages.Kite()), new(17, 1, Packages.Press()), new(34, 1, StandForRunners)],
        ["short-leash"] = [new(0, 1, Packages.Guard())],
        ["pick-your-target"] = [new(0, 1, RiflesFirst, new(24, 17)), new(0, 2, Flankers, Move: new(34, 31)), new(6.5f, 2, Flankers, new(41, 18))],
        ["the-bet"] = [new(0, 1, WithReflex(Lobbed, R(Act.Dodge, C(Cond.ShellComing), C(Cond.EnemyAimedStraightInARow, 1))))],
        ["stop-running"] = [new(0, 1, WithReflex(RunnersFirst, R(Act.Dodge)))],
        ["false-face"] = [new(0, 1, RiflesFirst), new(0, 2, WithReflex(RunnersFirst, R(Act.Dodge)))],
        ["habits"] = [new(0, 1, WithReflex(Forward, DodgeStraight))],
        ["three-fronts"] = [new(0, 1, WithReflex(Packages.Guard(), R(Act.Dodge))), new(0, 2, Packages.Encircle()), new(0, 3, WithReflex(Packages.Press(), DodgeStraight))],
        ["home-fire"] = [new(0, 4, Packages.Kite()), new(0, 1, Packages.Kite())],
    };

    /// <summary>Plays a fight unattended: attack toward the enemy, and again toward whatever is left once idle. With a worked answer, a squad with a gate behind it stays at its post.</summary>
    public static World Run(Scenario s, ulong seed, float jitter, Func<Squad, Package?>? pick, Step[]? steps = null, Tuning? tuning = null, Action<World>? watch = null)
    {
        var w = s.Build(tuning ?? new Tuning(), seed, jitter, pick == null ? null : q => q.Team == 0 ? pick(q) : q.Package);
        var todo = (steps ?? []).ToList();
        if (s.Economy && steps != null) w.Issue(new(0, OrderKind.Idle, [], Standing: [new() { Make = UnitKind.Rifle, AtMinerals = 50, UpTo = 60 }]));
        while (w.Winner < 0)
        {
            foreach (var st in todo.Where(x => x.At <= w.Time).ToList())
            {
                todo.Remove(st); if (!w.StartGroups.TryGetValue(st.Group, out var g)) continue;
                w.Issue(new(0, OrderKind.Idle, g.ToArray(), SetsPackage: true, Package: st.Package));
                if (st.Move is { } mv) w.Issue(new(0, OrderKind.Move, g.ToArray(), mv));
                if (st.Attack is { } at) w.Issue(new(0, OrderKind.Attack, g.ToArray(), at));
            }
            if (w.Tick % 30 == 1)
                foreach (var g in w.StartGroups.Values)
                {
                    var us = g.Select(w.Get).Where(u => u != null && !u.S.Building && u.Order.Kind == OrderKind.Idle).ToList(); if (us.Count == 0 || (steps != null && w.MindPost(s, us!, w.Units.Where(u => u.Team == 1)))) continue;
                    var mid = us.Aggregate(Vector2.Zero, (a, u) => a + u!.Pos) / us.Count; var e = w.Units.Where(u => u.Team == 1).OrderBy(u => Vector2.Distance(u.Pos, mid)).FirstOrDefault();
                    var goal = s.Rally ?? e?.Pos; // with a base to guard, hold the gap instead of wandering off
                    if (goal is { } at) w.Issue(new(0, OrderKind.Attack, us.Select(u => u!.Id).ToArray(), at));
                }
            w.Step(); watch?.Invoke(w);
        }
        return w;
    }
}
