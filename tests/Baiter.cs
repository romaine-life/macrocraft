using System.Numerics; using Macrocraft.Sim;

/// <summary>
/// A careful person against a captain, played with orders anybody could give: 90 a minute, one to the squad and one to the bait in turn, and everything seen a third of a second late.
/// One unit does what the flag is waiting for while the others stay out of the captain's sight, so the charge goes after that one alone.
/// Then everybody strikes while the enemy is worn out and the horn has to rest, and after that takes the stance the flag can't punish.
/// </summary>
public static class Baiter
{
    const int Late = 10, Beat = 10;

    /// <param name="strike">What the squad carries while the horn rests.</param>
    /// <param name="after">What it carries once the horn can sound again.</param>
    public static World Play(World w, Package strike, Package after, Action<World>? watch = null)
    {
        var seen = new Queue<(Vector2[] Foes, bool Charging, Flag Flag)>(); int blown = -1, bait = 0, turn = 0; Package? carries = null; bool go = false;
        while (w.Winner < 0)
        {
            var c = w.Units.Find(u => u.IsCaptain && u.Team == 1); seen.Enqueue((w.SeenBy(0).Select(u => u.Pos).ToArray(), w.Units.Any(u => u.Team == 1 && u.Charge > 0), c?.Horn!.Flag ?? Flag.None));
            if (seen.Count > Late) seen.Dequeue(); var v = seen.Peek(); if (v.Charging && blown < 0) blown = w.Tick;
            if (w.Tick % Beat == 0 && v.Foes.Length > 0) Order(v.Foes, v.Flag);
            w.Step(); watch?.Invoke(w);
        }
        return w;

        void Order(Vector2[] foes, Flag flag)
        {
            var men = w.Units.Where(u => u.Team == 0 && u.Alive).ToList(); if (men.Count == 0) return; turn++; float since = (w.Tick - blown) * World.Dt, over = w.T.ChargeTime - Late * World.Dt, rested = w.T.HornRest - .8f;
            Vector2 Mid(List<Unit> l) => l.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / l.Count; float Room(Vector2 p) => foes.Min(f => Vector2.Distance(f, p));
            // Out of reach of him, and with room to go on: that is where to run. The bait also runs away from the squad.
            Vector2 Away(Vector2 from, Vector2? shun, float far) => Enumerable.Range(0, 24).Select(i => w.Map.Clamp(from + far * new Vector2(MathF.Cos(i * MathF.PI / 12), MathF.Sin(i * MathF.PI / 12)), 2)).MaxBy(p => MathF.Min(Room(p), 14) + (shun is { } s ? MathF.Min(Vector2.Distance(p, s), 12) * .6f : 0) - .15f * Vector2.Distance(p, new(w.Map.Width / 2, w.Map.Height / 2)));
            if (flag == Flag.None || blown >= 0 && since >= over)
            {
                // One press for the package, the next one to send them in.
                var want = blown >= 0 && since < rested ? strike : after; var all = men.Select(u => u.Id).ToArray(); if (!ReferenceEquals(carries, want)) { w.Issue(new(0, OrderKind.Idle, all, SetsPackage: true, Package: want)); carries = want; go = true; return; }
                if (go || turn % 4 == 0) w.Issue(new(0, OrderKind.Attack, all, foes.MinBy(f => Vector2.Distance(f, Mid(men))))); go = false; return;
            }
            var one = men.Find(u => u.Id == bait); if (one == null && blown < 0) bait = (one = men.MinBy(u => Room(u.Pos))!).Id; var squad = men.Where(u => u != one).ToList();
            if (turn % 2 == 0 && squad.Count > 0) { var ids = squad.Select(u => u.Id).ToArray(); if (squad.Min(u => Room(u.Pos)) < 11) w.Issue(new(0, OrderKind.Move, ids, Away(Mid(squad), one?.Pos, 6))); else w.Issue(new(0, OrderKind.Hold, ids)); return; }
            if (one == null) return; float d = Room(one.Pos); int[] lone = [one.Id];
            if (blown >= 0 || flag == Flag.Hound && d < 6.7f) w.Issue(new(0, OrderKind.Move, lone, Away(one.Pos, squad.Count > 0 ? Mid(squad) : null, 5)));
            else if (d < 6.7f) w.Issue(new(0, OrderKind.Hold, lone)); else w.Issue(new(0, OrderKind.Move, lone, foes.MinBy(f => Vector2.Distance(f, one.Pos))));
        }
    }
}

/// <summary>Packages somebody might try against captains: every way of standing, every use of what a rule can see of a charge, and the best one a search came up with.</summary>
public static class CaptainWays
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Package P(string name, params Rule[] attack) => new() { Name = name, Attack = attack.ToList() };
    static Condition Reload => C(Cond.Reloading);

    public static readonly List<Package> All =
    [
        P("Stand", R(Act.AimNearest), R(Act.Shoot)), Packages.Press(), Packages.HoldTheLine(), P("Kite 3", R(Act.AimNearest), V(Act.BackAway, 3, Reload), R(Act.Shoot)), Packages.Kite(), P("Kite 5.75", R(Act.AimNearest), V(Act.BackAway, 5.75f, Reload), R(Act.Shoot)), P("Kite 8", R(Act.AimNearest), V(Act.BackAway, 8, Reload), R(Act.Shoot)),
        // One package for both flags, written by hand.
        P("Kite, run at horn", R(Act.AimNearest), V(Act.BackAway, 14, C(Cond.EnemyCharging, 14)), V(Act.BackAway, 5.75f, Reload), R(Act.Shoot)),
        P("Kite, stand at horn", R(Act.AimNearest), R(Act.Shoot, C(Cond.EnemyCharging, 14)), V(Act.BackAway, 5.75f, Reload), R(Act.Shoot)),
        P("Hold, run at horn", R(Act.AimWeakest), V(Act.BackAway, 14, C(Cond.EnemyCharging, 14)), V(Act.Chase, 1.5f, Reload), V(Act.Spread, 2, Reload), R(Act.Shoot)),
        P("Hold, hit the worn", R(Act.AimWeakest), V(Act.BackAway, 5.75f, C(Cond.TargetWorn), Reload), V(Act.Chase, 1.5f, Reload), V(Act.Spread, 2, Reload), R(Act.Shoot)),
        P("Only the chased run", R(Act.AimNearest), V(Act.BackAway, 5.75f, Reload, C(Cond.TargetedBy, 1)), V(Act.Spread, 2, Reload), R(Act.Shoot)),
        P("Kite by coin", R(Act.AimNearest), V(Act.BackAway, 5.75f, Reload, C(Cond.Chance, 50)), V(Act.Spread, 2, Reload), R(Act.Shoot)),
        // The best of 238 that a search tried against 10 brawlers under a hound.
        P("Found by a search", R(Act.AimWeakest), V(Act.Chase, 0, Reload), V(Act.Spread, 2, Reload), R(Act.Shoot)),
        // Baiting by rule: everybody keeps out of his sight until they are worn out. In the second one whoever is being chased runs under his nose first.
        P("Keep away, hit the worn", R(Act.AimNearest), V(Act.BackAway, 5.75f, Reload, C(Cond.TargetWorn)), R(Act.Shoot, C(Cond.TargetWorn)), V(Act.BackAway, 12, C(Cond.EnemyWithin, 12)), R(Act.Shoot)),
        P("One runs, the rest wait", R(Act.AimNearest), V(Act.BackAway, 5.75f, Reload, C(Cond.TargetWorn)), R(Act.Shoot, C(Cond.TargetWorn)), V(Act.BackAway, 6, C(Cond.TargetedBy, 1)), V(Act.BackAway, 12, C(Cond.EnemyWithin, 12)), R(Act.Shoot)),
        P("Kite 2 s, then hold", R(Act.AimWeakest), V(Act.Chase, 1.5f, Reload, C(Cond.FightingFor, 4)), V(Act.Spread, 2, Reload, C(Cond.FightingFor, 4)), V(Act.BackAway, 5.75f, Reload), R(Act.Shoot)),
    ];
}
