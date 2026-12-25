using System.Numerics; using Macrocraft.Sim;
/// <summary>One worked answer per fight, to prove each can be won. Kept out of the game so it gives nothing away.</summary>
public static class Solutions
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Rule T(Act a, UnitKind k, params Condition[] w) => new(a, w) { Type = k };
    static Package P(params Rule[] r) => new() { Name = "Answer", Attack = r.ToList(), AloneWithin = Package.UsualAlone };
    static Package WithReflex(Package p, params Rule[] r) { p = p.Clone(); p.Reflexes = r.ToList(); return p; }

    static readonly Package Flankers = P(T(Act.AimType, UnitKind.Rifle), R(Act.Shoot));
    /// <summary>Shield breaker with one word changed: rifle in place of shieldbearer.</summary>
    public static readonly Package OneWord = GoFor(Packages.ShieldBreaker(), UnitKind.Rifle);
    static Package GoFor(Package p, UnitKind kind) { foreach (var r in p.Attack.Concat(p.LeftAlone)) if (r.Do == Act.AimType) r.Type = kind; return p; }
    static readonly Package AntiShield = P(R(Act.AimNearest), V(Act.BackAway, 5, C(Cond.Reloading)), R(Act.Shoot));
    static readonly Package Forward = P(R(Act.AimNearest), V(Act.Chase, 1.5f, C(Cond.Reloading)), V(Act.BackAway, 1.5f, C(Cond.Reloading)), R(Act.Shoot));
    static readonly Package RiflesFirst = P(T(Act.AimType, UnitKind.Rifle), V(Act.Chase, 1.5f, C(Cond.Reloading)), V(Act.BackAway, 1.5f, C(Cond.Reloading)), R(Act.Shoot));
    static readonly Package Lobbed = P(T(Act.AimType, UnitKind.Lobber), V(Act.Chase, 1f, C(Cond.Reloading)), R(Act.Shoot));
    static readonly Rule DodgeStraight = R(Act.Dodge, C(Cond.ShellComing), C(Cond.EnemyAimedStraightInARow, 1));

    /// <summary>Shoots whatever comes, stepping to and fro, but never strays from its post.</summary>
    static Package Guard(float leash, params Rule[] first) => P([.. first, R(Act.BackToSpot, C(Cond.FarFromSpot, leash)), R(Act.HoldStill, C(Cond.NoEnemyWithin, 6)), V(Act.Chase, 1.5f, C(Cond.Reloading)), V(Act.BackAway, 1.5f, C(Cond.Reloading)), R(Act.Shoot)]);
    static readonly Package GunsFirst = P(T(Act.AimType, UnitKind.Lobber), R(Act.Shoot));
    static readonly Package RunnersFirst = Guard(6, T(Act.AimType, UnitKind.Runner));

    /// <summary>The whole army as it is at that moment, and the barracks, so that whoever joins later carries the same.</summary>
    const int Everybody = 0;
    /// <param name="Kill">A hand that stays on the squad for the whole fight: each time half of it has been dark for a second and a half, it clicks on the nearest one of this kind.</param>
    /// <param name="Hook">Its harpooners throw by hand at that kind whenever the line is clear, and go for that kind and nobody else while there is one.</param>
    /// <param name="Horn">The package held down for as long as an enemy horn is up or a charge is on, by a player who hears it just under half a second late.</param>
    public sealed record Step(float At, int Group, Package? Package, Vector2? Attack = null, Vector2? Move = null, UnitKind? Kill = null, UnitKind? Hook = null, Package? Horn = null);
    public static readonly Dictionary<string, Step[]> For = new()
    {
        ["overrun"] = [new(0, 1, Packages.Kite())],
        ["ring"] = [new(0, 1, Packages.Encircle())],
        // Whoever stands in for the player walks idle guards back to the middle, so at the south end they are told again until the runners are there.
        ["two-fronts"] = [new(0, 1, Packages.Kite()), new(8, 2, null, new(5, 39.5f)), new(22.5f, 2, null, new(5, 56.5f)), new(25, 2, null, new(5, 56.5f)), new(28, 1, Packages.Kite(), new(6, 39.5f)),
            new(36.5f, 2, null, new(5, 56.5f)), new(37, 1, Packages.Kite(), new(6, 39.5f)), new(38.5f, 2, null, new(5, 56.5f)), new(40.5f, 2, null, new(5, 56.5f))],
        ["change-of-plan"] = [new(0, 1, Packages.Kite()), new(14, 1, Packages.HoldTheLine()), new(42, 1, Packages.Kite())],
        ["short-leash"] = [new(0, 1, Packages.Guard())],
        ["pick-your-target"] = [new(0, 1, Packages.Press(), new(29, 17)), new(0, 2, OneWord, new(33, 17))],
        ["the-bet"] = [new(0, 1, Packages.AlwaysDodge(), new(56, 7)), new(0, 2, Packages.NeverDodge(), new(56, 27)), new(10, 2, Packages.AlwaysDodge()), new(11.5f, 1, Packages.NeverDodge())],
        ["stop-running"] = [new(0, 1, Packages.KeepMoving(), new(6, 8), Horn: Packages.HoldTheLine())],
        ["false-face"] = [new(0, 1, WithReflex(Packages.Kite(), DodgeStraight)), new(0, 2, null, Hook: UnitKind.Lobber), new(0, 3, WithReflex(Packages.Kite(), DodgeStraight))],
        // Over the line until they fire, back until the shells have landed, three times. Then their eyes are shut.
        ["habits"] = [new(0, 1, Packages.Press(), Move: new(29, 16)), new(2.2f, 1, Packages.Press(), Move: new(12, 16)), new(3.5f, 1, Packages.Press(), Move: new(29, 16)), new(4.9f, 1, Packages.Press(), Move: new(12, 16)), new(6.2f, 1, Packages.Press(), Move: new(29, 16)), new(7.5f, 1, Packages.Press(), Move: new(12, 16)), new(8.7f, 1, Packages.Press(), new(36, 16))],
        ["three-fronts"] = [new(0, 1, WithReflex(Packages.Guard(), R(Act.Dodge))), new(0, 2, Packages.Press(), Kill: UnitKind.Jammer), new(0, 3, GunsFirst), new(60, 2, Packages.Press(), new(40, 6))],
        // By the flag: hold for a hound, back away for a ram. Everybody, and forward to the gap each time.
        ["home-fire"] = [.. new (float At, Package P)[] { (22, Packages.HoldTheLine()), (47, Packages.Kite()), (71, Packages.Kite()), (99, Packages.HoldTheLine()), (121, Packages.HoldTheLine()), (148, Packages.Kite()), (158, Packages.HoldTheLine()) }.Select(x => new Step(x.At, Everybody, x.P, new(31, 21)))],
    };

    /// <summary>Plays a fight unattended: attack toward the enemy, and again toward whatever is left once idle. With a worked answer, a squad with a gate behind it stays at its post.</summary>
    public static World Run(Scenario s, ulong seed, float jitter, Func<Squad, Package?>? pick, Step[]? steps = null, Tuning? tuning = null, Action<World>? watch = null)
    {
        var w = s.Build(tuning ?? new Tuning(), seed, jitter, pick == null ? null : q => q.Team == 0 ? pick(q) : q.Package);
        var todo = (steps ?? []).ToList(); var clicks = todo.Where(x => x.Kill != null).ToDictionary(x => x, _ => 0); var hook = new Dictionary<int, UnitKind>(); var hooked = new Dictionary<int, int>();
        var ear = new Dictionary<int, (Step Step, List<int> Squad)>(); const int late = 13; bool held = false; var heard = new Queue<bool>();
        if (s.Economy && steps != null) w.Issue(new(0, OrderKind.Idle, [], Standing: [new() { Make = UnitKind.Rifle, AtMinerals = 50, UpTo = 60 }]));
        while (w.Winner < 0)
        {
            foreach (var st in todo.Where(x => x.At <= w.Time).ToList())
            {
                todo.Remove(st); var g = st.Group == Everybody ? w.Units.Where(u => u.Team == 0 && (u.Kind.IsSoldier() || u.Kind == UnitKind.Barracks)).Select(u => u.Id).ToList() : w.StartGroups.GetValueOrDefault(st.Group); if (g == null) continue;
                if (st.Hook is { } fish) hook[st.Group] = fish; else hook.Remove(st.Group);
                if (st.Horn != null) ear[st.Group] = (st, g); else ear.Remove(st.Group);
                w.Issue(new(0, OrderKind.Idle, g.ToArray(), SetsPackage: true, Package: st.Package));
                if (st.Move is { } mv) w.Issue(new(0, OrderKind.Move, g.ToArray(), mv));
                if (st.Attack is { } at) w.Issue(new(0, OrderKind.Attack, g.ToArray(), at));
            }
            foreach (var (st, lit) in clicks)
            {
                var us = w.StartGroups[st.Group].Select(w.Get).Where(u => u != null).Select(u => u!).ToList(); if (us.Count(u => u.Jammed) * 2 < Math.Max(1, us.Count)) { clicks[st] = w.Tick; continue; }
                if (w.Tick - lit < 45 || us.Any(u => u.Order.Kind == OrderKind.AttackUnit)) continue; var prey = w.SeenBy(0).Where(u => u.Kind == st.Kill).MinBy(u => Vector2.Distance(u.Pos, us[0].Pos));
                if (prey != null) w.Issue(new(0, OrderKind.AttackUnit, us.Select(u => u.Id).ToArray(), prey.Pos, prey.Id));
            }
            if (w.Tick % 8 == 1) foreach (var (n, k) in hook) ChallengeSolutions.ThrowByHand(w, w.StartGroups[n], u => u.Kind == k, hooked);
            heard.Enqueue(w.Horns.Any(h => h.Raised) || w.Units.Any(u => u.Team == 1 && u.Charge > 0));
            if (heard.Count > late && heard.Dequeue() is var up && up != held) { held = up; foreach (var (st, squad) in ear.Values) w.Issue(new(0, OrderKind.Idle, squad.ToArray(), SetsPackage: true, Package: up ? st.Horn : st.Package)); }
            if (w.Tick % 30 == 1)
                foreach (var (n, g) in w.StartGroups)
                {
                    var us = g.Select(w.Get).Where(u => u != null && !u.S.Building && u.Order.Kind == OrderKind.Idle).ToList(); if (us.Count == 0 || (steps != null && w.MindPost(s, us!, w.Units.Where(u => u.Team == 1)))) continue;
                    var mid = us.Aggregate(Vector2.Zero, (a, u) => a + u!.Pos) / us.Count; var e = w.Units.Where(u => u.Team == 1).OrderBy(u => (hook.TryGetValue(n, out var k) && u.Kind != k ? 1000 : 0) + Vector2.Distance(u.Pos, mid)).FirstOrDefault();
                    var goal = s.Rally ?? e?.Pos; // with a base to guard, hold the gap instead of wandering off
                    if (goal is { } at) w.Issue(new(0, OrderKind.Attack, us.Select(u => u!.Id).ToArray(), at));
                }
            w.Step(); watch?.Invoke(w);
        }
        return w;
    }
}
