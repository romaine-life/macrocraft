using System.Numerics;
namespace Macrocraft.Sim;

// What a unit does when it has no orders: it guards the spot where it stopped. It wakes when an enemy comes close or hits it, goes after it a
// short way, and walks back when there is nobody left to fight. The same goes for both sides, with a package or without one.

public sealed partial class Unit
{
    /// <summary>Where it stopped when it ran out of orders. Left alone, it guards this spot.</summary>
    public Vector2 Post;
    /// <summary>Has a post at all; close enough to an enemy to act; on its way back to the post.</summary>
    public bool Posted, Roused, GoingBack;
    /// <summary>When it, or an idle friend beside it, was last hit.</summary>
    internal int StungAt = -9999;
}

public sealed partial class Tuning
{
    /// <summary>How much farther than it notices enemies an idle unit goes after them, measured from its post.</summary>
    public float IdleChase = 4f;
    /// <summary>Once roused, an idle unit keeps going until the enemy is this much farther away than what roused it, so it does not dither on the line.</summary>
    public float IdlePatience = 1f;
    /// <summary>Hit from farther away than it notices enemies, an idle unit and those beside it stay awake this many seconds. Longer than a lobber takes between shells.</summary>
    public float IdleSting = 4f;
    /// <summary>When nobody on either side has moved or fired for this many seconds, an enemy wave comes looking.</summary>
    public float Standoff = 8f;
    void AddIdleEntries(Action<string, float, float, float, string> add)
    {
        add("Idle units chase this much farther", 0, 20, 0.5f, "IdleChase"); add("Idle units let go this much later", 0, 6, 0.25f, "IdlePatience");
        add("Seconds a hit from afar keeps idle units awake", 0, 15, 0.5f, "IdleSting");
        add("Seconds of nothing before the enemy comes looking", 1, 60, 1, "Standoff");
    }
}

public sealed partial class World
{
    /// <summary>The package says "the same as Attack" and nothing has switched it off.</summary>
    static bool LikeAttack(Unit u) => !u.Jammed && u.Package is { AloneLikeAttack: true };
    float Notices(Unit u) => LikeAttack(u) ? u.Package!.AloneWithin : T.AutoAcquire;

    /// <summary>Keeps track of the spot an idle unit guards, and of whether somebody has come close enough to rouse it.</summary>
    void StandGuard(Unit u)
    {
        if (u.Order.Kind != OrderKind.Idle) { u.Posted = u.Roused = u.GoingBack = false; return; }
        if (!u.Posted) { u.Posted = true; u.Post = u.Pos; u.Roused = u.GoingBack = false; }
        u.Roused = !LikeAttack(u) || Stung(u) || SomebodyNear(u, u.Package!, u.Roused);
    }
    bool Stung(Unit u) => Tick - u.StungAt < T.IdleSting * Rate;
    /// <summary>A hit wakes the idle unit that took it and its idle friends within three steps, so a squad answers a lobber together.</summary>
    void Sting(Unit t) { if (t.Order.Kind == OrderKind.Idle) foreach (var f in Units) if (f.Team == t.Team && f.Order.Kind == OrderKind.Idle && Vector2.DistanceSquared(f.Pos, t.Pos) < 9) f.StungAt = Tick; }
    bool SomebodyNear(Unit u, Package p, bool roused) => NearestSeen(u, p.AloneWithin + (roused ? T.IdlePatience : 0)) != null;

    /// <summary>A package that says itself how far a unit may stray has the last word, so the number the player set is the one that counts.</summary>
    static bool OwnLeash(Unit u) => !u.Jammed && u.Package is { } p && p[p.AloneLikeAttack ? Part.Attack : Part.LeftAlone].Exists(r => r.On && r.Do == Act.BackToSpot && r.When.Exists(c => c.Kind == Cond.FarFromSpot));
    /// <summary>Beyond the end of the leash: this far from its post an idle unit goes after nobody. Under fire it reaches as far as it sees.</summary>
    bool OffLeash(Unit u, Unit e) => u.Posted && u.Order.Kind == OrderKind.Idle && !OwnLeash(u) && Vector2.Distance(e.Pos, u.Post) - e.S.Radius is var d && d > Notices(u) + T.IdleChase && !(Stung(u) && d <= u.S.Sight);
    /// <summary>
    /// Left alone, a unit has no interest in anybody who is off the leash, unless it can hit them from where it stands. In a whole game nobody has any in somebody at the other end of the map, whom only friends there can see:
    /// armies in front of a depot kept turning round for one rifle by their own base, and coming back once the depot was out of sight.
    /// </summary>
    bool TooFar(Unit u, Unit e) => FullBase && Gap(u, e) > u.S.Sight + 2 || OffLeash(u, e) && !CanHit(u, e);
    /// <summary>
    /// What a package does with a unit nobody commands: its Attack rules once somebody is close enough, or a list of its own. Until then (<paramref name="far"/>)
    /// only the rules that look elsewhere are read: at its spot, its base, its friends and the other squads.
    /// </summary>
    bool Alone(Unit u, Package p, bool far)
    {
        var part = p.AloneLikeAttack ? Part.Attack : Part.LeftAlone; if (p[part].Count == 0 || (far && !SeesFar(p[part])) || !Run(u, p[part], part, false, far)) return false;
        StayNear(u); return true;
    }
    /// <summary>
    /// A rule that follows its target stops at the end of the leash, even while the target stays just in reach. Shooting and backing away go on,
    /// and so does a rule that sends the unit elsewhere on purpose, such as to an enemy near its base.
    /// </summary>
    void StayNear(Unit u)
    {
        if (u.Order.Kind != OrderKind.Idle || u.RuleIndex < 0 || u.MoveTo is not { } to || Get(u.Target) is not { } e || !OffLeash(u, e) || u.Package is not { } p) return;
        var rules = p[u.RulePart]; if (!AboutTarget(rules[u.RuleIndex].Do) || Abroad(rules[u.RuleIndex]) || (u.AimIndex >= 0 && Abroad(rules[u.AimIndex]))) return;
        if (Vector2.Dot(to - u.Pos, e.Pos - u.Pos) > 0) u.MoveTo = null;
    }
    static bool Abroad(Rule r) => SeesFar(r) || r.Do is Act.AimAttackers or Act.AimNearSpot or Act.AimNearBase;

    /// <summary>The target a rule means before any Aim rule has picked one: the one it had, or else the nearest.</summary>
    Unit? Handy(Unit u)
    {
        if (Get(u.Target) is { } k && k.Team != u.Team && Sees(u, k) && Gap(u, k) < u.S.Sight + 2 && !TooFar(u, k)) return k;
        return NearestSeen(u, 99, null, true, true) ?? NearestSeen(u, 99, null, false, true);
    }

    /// <summary>Nobody to fight here, so back to its post. Being nudged a little doesn't count, and if a friend has taken the spot, next to it will do.</summary>
    void GoBack(Unit u)
    {
        float d = Vector2.Distance(u.Pos, u.Post); if (d < (u.GoingBack ? 0.15f : 1f)) { u.GoingBack = false; return; }
        if (d < 2.6f) foreach (var o in Units) if (o != u && o.Team == u.Team && o.Order.Kind == OrderKind.Idle && o.MoveTo == null && Gap(u, o) < 0.08f && Vector2.Distance(o.Pos, u.Post) < d) { u.Post = u.Pos; u.GoingBack = false; return; }
        u.GoingBack = true; u.MoveTo = u.Post;
    }

    // ---------------------------------------------------------------- when both sides wait for the other

    /// <summary>Everybody who came in a wave with somewhere to go. The others hold a place, and are left to hold it.</summary>
    readonly HashSet<int> _sent = new(); int _nothing;
    /// <summary>
    /// The last few of each side can lose sight of each other, or stop just too far apart to care, and then both stand there until the clock calls it a loss.
    /// So when nobody has done anything for a while, whoever came in a wave goes for the nearest of the player's units.
    /// Fights about something else than killing everyone end by themselves, so there nobody goes looking.
    /// </summary>
    void BreakStandoff()
    {
        if (_sent.Count == 0 || FullBase || SurviveFor > 0 || _goal != null || Tick % Rate != 0) return;
        bool quiet = _waves.Count == 0 && Units.All(u => u.S.Building || (u.Order.Kind is OrderKind.Idle or OrderKind.Hold && u.MoveTo == null && u.Phase == Phase.Ready && u.Reload <= 0));
        if (!quiet || ++_nothing < T.Standoff) { if (!quiet) _nothing = 0; return; }
        _nothing = 0; var all = Units.Where(u => _sent.Contains(u.Id)).ToList(); if (all.Count == 0) return; Vector2 mid = default; foreach (var u in all) mid += u.Pos / all.Count;
        if (Units.Where(u => u.Team == 0 && !u.S.Building).MinBy(u => (Vector2.DistanceSquared(u.Pos, mid), u.Id)) is { } prey) Apply(new(1, OrderKind.Attack, all.Select(u => u.Id).ToArray(), prey.Pos));
    }
}
