using System.Numerics;
namespace Macrocraft.Sim;

// Rule pieces about places, friends, shared targets, habits and squads, and rules that are kept up for a while.
// Everything here goes by what the unit's side can see, or by what its player told it.

public sealed partial class Tuning
{
    /// <summary>How far somebody moves, without a pause, before it counts as backing away or as chasing.</summary>
    public float HabitStep = 1.1f;
    /// <summary>
    /// Only what happens this close to one of us, or within reach of whoever of the two reaches further, says anything about how they fight. Whoever turns back
    /// before that has dared nothing, so nobody is fooled by it.
    /// </summary>
    public float HabitNear = 7f;
    /// <summary>In one long go, every further stretch of this length counts as one more time.</summary>
    public float HabitAgain = 3f;
    /// <summary>Standing in a fight this long breaks a row of backing away.</summary>
    public float HabitStay = 2f;
    /// <summary>With nothing new for this long, a habit is forgotten.</summary>
    public float HabitForget = 12f;
    /// <summary>A squad still counts as fighting this long after the last hit, and so does a friend who was hit.</summary>
    public float FightLull = 2f;
    /// <summary>A squad that waits for another to start the fight begins to wait again once none of ours has hit anybody or been hit for this long.</summary>
    public float StartLull = 6f;
    /// <summary>How far ahead of a target a unit thinks when it wants to get in its way.</summary>
    public float CutOffLook = 2f;
    void AddRuleEntries(Action<string, float, float, float, string> add)
    {
        add("Moving this far counts as backing off or chasing", 0.4f, 4, 0.1f, "HabitStep"); add("It only counts with somebody this near", 2, 16, 0.5f, "HabitNear"); add("In one go, it counts again after every", 1, 10, 0.5f, "HabitAgain"); add("Standing this long breaks a row of back-offs", 0.5f, 8, 0.5f, "HabitStay");
        add("Habits are forgotten after (seconds)", 2, 60, 1, "HabitForget"); add("A fight is over this long after the last hit", 0.5f, 8, 0.5f, "FightLull"); add("Whoever waits for others to start waits again after", 1, 30, 1, "StartLull"); add("How far ahead to cut a target off (seconds)", 0, 5, 0.1f, "CutOffLook");
    }
}

public sealed partial class Unit
{
    /// <summary>Where its player last sent it: the spot that was clicked, the same for its whole squad, and its own place there. Before any order, where it started.</summary>
    public Vector2 Spot, Place; internal bool Sent;
    /// <summary>The nearest it has been to its place since it was sent there. Until it has been there, straying counts from here.</summary>
    public float SpotNearest;

    /// <summary>What it is keeping at: a rule from its Attack or Left alone part and, on top of that for as long as it lasts, a reflex.</summary>
    public Upkeep Keep, KeepReflex;
    /// <summary>The seconds left on the rule it is following, if that is one it keeps up.</summary>
    public float KeptFor => KeepReflex.Is(RulePart, RuleIndex) ? MathF.Max(0, KeepReflex.Left) : Keep.Is(RulePart, RuleIndex) ? MathF.Max(0, Keep.Left) : 0;

    /// <summary>When it was last hit and by whom, and whom it last hit and when.</summary>
    public int HitAt = -9999, HitBy, Struck, StruckAt = -9999;

    /// <summary>The block it arrived with, and the control groups it is in, one bit for each. Null until its player changes a group: then it is still in the one it started in.</summary>
    public int Arrived; internal int? Groups; int Given => Squad > 0 ? Squad : Tag;
    /// <summary>Which squad it belongs to: the smallest of its player's control groups that it is in, or if it is in none, whoever arrived with it.</summary>
    public int SquadKey => (Groups == null ? Given : OwnGroup) is > 0 and var g ? g : 1000 + Arrived; internal int OwnGroup;
    /// <summary>The number of its squad if its player has put it in a group that it did not start in, and otherwise zero.</summary>
    public int Numbered => Groups is { } g && (g & ~(1 << Given)) != 0 ? OwnGroup : 0;
    /// <summary>Whether it is in this control group.</summary>
    public bool In(int group) => (Held >> group & 1) == 1; int Held => Groups ?? (Given > 0 ? 1 << Given : 0);
    internal void Join(int group, bool on) => Groups = on ? Held | 1 << group : Held & ~(1 << group);

    /// <summary>How many times in a row it has backed away, or come after somebody who backed away, as the other side has seen it.</summary>
    public int Backed, Chased;
    internal int NearId, SeenAt = -9999, HabitAt; internal Vector2 LookPos; internal float Run, RunLull, Stood, Fled, Followed, FledLull; internal int RunCount, ChaseCount;
}

/// <summary>A rule that is being kept up: where it stands, whom it is about, and the seconds left.</summary>
public struct Upkeep
{
    public Rule? Rule; public Part Part; public int Index, About; public float Left;
    public readonly bool Is(Part part, int index) => Rule != null && Part == part && Index == index;
}

public sealed partial class World
{
    // ---------------------------------------------------------------- what every unit keeps track of

    /// <summary>Before a unit makes up its mind: where it was sent, who is near, and how long it still keeps at something.</summary>
    void Notice(Unit u, Unit? near)
    {
        u.NearId = near?.Id ?? 0;
        if (u.Order.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.AttackUnit)
        {
            var spot = u.Order.Spot != default ? u.Order.Spot : u.Order.Point; var place = u.Order.Kind == OrderKind.AttackUnit ? spot : u.Order.Point;
            if (!u.Sent || spot != u.Spot || place != u.Place) { u.Sent = true; u.Spot = spot; u.Place = place; u.SpotNearest = 999; }
        }
        // Once it has come to rest, its place is where it ended up standing among the others.
        else if (u.Sent) { u.Sent = false; if (Vector2.Distance(u.Pos, u.Place) < 4) { u.Place = u.Pos; u.SpotNearest = 0; } }
        if (u.SpotNearest > 0.5f) u.SpotNearest = MathF.Min(u.SpotNearest, Vector2.Distance(u.Pos, u.Place));
        Goes(u, ref u.Keep); Goes(u, ref u.KeepReflex);
    }

    /// <summary>The clock of a kept rule runs on whatever else happens, also while a reflex has the unit for a moment.</summary>
    void Goes(Unit u, ref Upkeep k)
    {
        if (k.Rule == null) return; k.Left -= Dt;
        if (k.Left <= 0 || u.Jammed || u.Package is not { } p || k.Index >= p[k.Part].Count || !ReferenceEquals(p[k.Part][k.Index], k.Rule)) { k = default; return; }
        // A rule about an enemy is about that one enemy, and it is over when they are gone.
        if (AboutTarget(k.Rule.Do)) { if (Seen(u, k.About) is { } prey) u.Target = prey.Id; else k = default; }
    }
    static void LetGo(Unit u) => u.Keep = u.KeepReflex = default;

    /// <summary>A new order ends whatever a unit was keeping up. Told to stop or hold, it has been sent to where it stands.</summary>
    static void Ordered(Unit u, OrderKind k) { LetGo(u); if (k is OrderKind.Idle or OrderKind.Hold) { u.Sent = false; u.Spot = u.Place = u.Pos; u.SpotNearest = 0; } }
    /// <summary>For an order to attack somebody, the spot is where that enemy stood when it was given.</summary>
    Vector2 SpotOf(Command c) => c.Kind == OrderKind.AttackUnit && Get(c.Target) is { } prey ? prey.Pos : c.Point;

    void Struck(Unit t, Unit? by)
    {
        t.HitAt = Tick; Fought(t); if (by == null || by.Team == t.Team) return;
        t.HitBy = by.Id; by.Struck = t.Id; by.StruckAt = Tick; Fought(by);
    }

    // ---------------------------------------------------------------- squads

    /// <summary>
    /// The player has changed a control group, and these are all who are in it now. A unit can be in several, and then the smallest of them is its squad:
    /// whoever puts the whole army on one more key still has the squads it is made of. They are counted when a group changes, so that losses never move anybody.
    /// </summary>
    void Regroup(Command c)
    {
        const int most = 32; Span<int> size = stackalloc int[most]; var on = c.Units.ToHashSet(); foreach (var u in Units) if (u.Team == c.Team) { u.Join(c.Group, on.Contains(u.Id)); if (u.Kind.IsSoldier()) for (int g = 1; g < most; g++) if (u.In(g)) size[g]++; }
        foreach (var u in Units) if (u.Team == c.Team) { u.OwnGroup = 0; for (int g = 1; g < most; g++) if (u.In(g) && (u.OwnGroup == 0 || size[g] < size[u.OwnGroup])) u.OwnGroup = g; }
    }

    readonly Dictionary<(int Team, int Squad), (int Since, int Last)> _fights = new(); int _arrivals;
    void Fought(Unit u)
    {
        if (u.S.Building || u.Kind == UnitKind.Worker) return; var k = (u.Team, u.SquadKey);
        _fights[k] = (_fights.TryGetValue(k, out var f) && Tick - f.Last <= T.FightLull * Rate ? f.Since : Tick, Tick);
    }
    /// <summary>How long another squad of the same side has been fighting, the longest if there are several. Below zero when none is.</summary>
    float OthersFight(Unit u)
    {
        float best = -1; foreach (var (k, f) in _fights) if (k.Team == u.Team && k.Squad != u.SquadKey && Tick - f.Last <= T.FightLull * Rate) best = MathF.Max(best, (Tick - f.Since) * Dt); return best;
    }

    /// <summary>
    /// The squad that this unit could still leave the first move to, or zero. There is none once any of ours is in a fight, its own squad too, so whoever
    /// lies in wait comes out when it is attacked itself. And nobody waits for a squad that is dead, or that has nobody to fight with.
    /// </summary>
    int YetToStart(Unit u)
    {
        if (Started(u.Team) != 0) return 0; int own = u.SquadKey;
        foreach (var o in Units) if (o.Team == u.Team && o.Alive && (o.Fights || o.Kind == UnitKind.Decoy) && !o.S.Building && o.Kind != UnitKind.Worker && o.SquadKey != own) return o.SquadKey; return 0;
    }
    /// <summary>A squad of this side that has hit somebody or been hit lately, or zero.</summary>
    int Started(int team) { foreach (var (k, f) in _fights) if (k.Team == team && Tick - f.Last <= T.StartLull * Rate) return k.Squad; return 0; }
    static string SquadName(int key) => key is > 0 and <= 10 ? $"squad {key % 10}" : "another squad";

    // ---------------------------------------------------------------- habits

    /// <summary>
    /// Counts how each enemy in sight behaves, every time a side looks around. Backing away: it moves off, away from the nearest of us. Chasing: one of
    /// us moves off and it comes along. A pause starts the next time, and so does every few steps of one long go. Standing in a fight for a while breaks
    /// the first row, and letting us go breaks the second.
    /// </summary>
    void Habits()
    {
        for (int side = 0; side < 2; side++) foreach (var e in _seen[side])
        {
            if (!e.Alive || e.S.Building || e.S.Threat < 0.3f) continue; bool before = Tick - e.SeenAt <= 3; e.SeenAt = Tick;
            if (Tick - e.HabitAt > T.HabitForget * Rate) e.Backed = e.Chased = 0;
            if (!before || Get(e.NearId) is not { } n || n.Team == e.Team) { e.Run = e.Fled = e.Followed = e.Stood = 0; e.RunCount = e.ChaseCount = 0; continue; }
            var off = Dir(e.Pos - n.Pos); var step = e.Pos - e.LookPos; float back = Vector2.Dot(step, off), ours = -Vector2.Dot(n.Pos - n.LookPos, off); const float look = 3 * Dt;
            bool close = Gap(e, n) <= MathF.Max(T.HabitNear, MathF.Max(e.S.Range, n.S.Range));
            if (back > 0.05f && back > step.Length() * 0.5f && (close || e.Run > 0))
            {
                e.Run += back; e.RunLull = 0; if (e.Run >= T.HabitStep + e.RunCount * T.HabitAgain) { e.RunCount++; e.Backed++; e.Chased = 0; e.Stood = 0; e.HabitAt = Tick; }
            }
            else { e.RunLull += look; if (e.RunLull > 0.15f) { e.Run = 0; e.RunCount = 0; } if (close && e.Backed > 0) { e.Stood += look; if (e.Stood >= T.HabitStay) { e.Backed = 0; e.Stood = 0; } } }
            if (ours > 0.05f && (close || e.Fled > 0))
            {
                e.Fled += ours; e.Followed += MathF.Max(0, -back); e.FledLull = 0;
                if (e.Fled >= T.HabitStep + e.ChaseCount * T.HabitAgain && e.Followed >= e.Fled * 0.5f) { e.ChaseCount++; e.Chased++; e.Backed = 0; e.HabitAt = Tick; }
                else if (e.ChaseCount == 0 && e.Fled >= T.HabitStep * 2 && e.Followed < e.Fled * 0.25f) e.Chased = 0;
            }
            else { e.FledLull += look; if (e.FledLull > 0.15f) { e.Fled = e.Followed = 0; e.ChaseCount = 0; } }
        }
        foreach (var u in Units) u.LookPos = u.Pos;
    }

    /// <summary>
    /// How many times in a row "they" have done it: at least half of the enemy fighters around a unit have done it that often. Somebody in the rear,
    /// with nobody around him, goes by the nearest of them and whoever is with him, so a whole battery makes up its mind at once.
    /// </summary>
    int Habit(Unit u, bool chased)
    {
        Span<int> n = stackalloc int[7]; int all = 0; float near = float.MaxValue; foreach (var e in _seen[u.Team]) if (e.Alive && !e.S.Building && e.S.Threat >= 0.3f) near = MathF.Min(near, Gap(u, e)); if (near == float.MaxValue) return 0; float reach = near > 12 ? near + 3 : 12;
        foreach (var e in _seen[u.Team]) if (e.Alive && !e.S.Building && e.S.Threat >= 0.3f && Gap(u, e) <= reach) { all++; n[Math.Min(6, chased ? e.Chased : e.Backed)]++; }
        int had = 0; for (int k = 6; k > 0; k--) { had += n[k]; if (had * 2 >= all && had > 0) return k; } return 0;
    }

    // ---------------------------------------------------------------- places and friends

    float NearSpot(Unit u, Unit e) => Vector2.Distance(e.Pos, u.Spot) - e.S.Radius;
    /// <summary>How close an enemy is to the nearest building of ours, or far beyond everything when there is none.</summary>
    float NearBase(int team, Unit e) { float d = 999; foreach (var b in Units) if (b.Team == team && b.S.Building && b.Alive) d = MathF.Min(d, Gap(e, b)); return d; }
    bool HasBase(int team) { foreach (var b in Units) if (b.Team == team && b.S.Building) return true; return false; }

    Unit? Closest(Unit u, UnitKind? type, bool home)
    {
        if (home && !HasBase(u.Team)) return null; Unit? best = null; float bd = float.MaxValue;
        foreach (var e in _seen[u.Team]) { if (!e.Alive || (type != null && e.Looks != type) || (e.S.Building && !e.Fights && type != e.Kind)) continue; float d = home ? NearBase(u.Team, e) : NearSpot(u, e); if (d < bd) { bd = d; best = e; } }
        return best;
    }

    static bool Mine(Unit u, Unit o, UnitKind? type) => o != u && o.Team == u.Team && !o.S.Building && (type == null || o.Kind == type);
    Unit? NearestFriend(Unit u, UnitKind? type) { Unit? best = null; float bd = float.MaxValue; foreach (var o in Units) if (Mine(u, o, type)) { float d = Gap(u, o); if (d < bd) { bd = d; best = o; } } return best; }
    /// <summary>Hit a moment ago, being aimed at, or with a shell on its way.</summary>
    bool UnderAttack(Unit f) => Tick - f.HitAt <= T.FightLull * Rate || f.AttackersNow > 0 || f.Incoming.Count > 0;
    Unit? FriendInTrouble(Unit u, float within, UnitKind? type) { Unit? best = null; float bd = within; foreach (var o in Units) if (Mine(u, o, type)) { float d = Gap(u, o); if (d <= bd && UnderAttack(o)) { bd = d; best = o; } } return best; }

    // Asked by every unit about every enemy it sees, so in a big fight it must neither go through everybody each time nor make any garbage. The blows and shells of the last moments stay the same while units decide, but for a shell that a unit forgets when its own turn comes.
    readonly List<(int On, bool Shell, int Next)> _blows = new(); int[] _lastBlow = new int[64], _aiming = new int[64]; int _blowsAt = -1;
    /// <summary>For each number of a unit, where in <c>_blows</c> to begin with those it has just hit or shelled. Zero for nobody.</summary>
    int[] Blows()
    {
        if (_deciding && _blowsAt == Tick) return _lastBlow; _blowsAt = _deciding ? Tick : -1; _blows.Clear(); _blows.Add(default); if (_lastBlow.Length <= _byId.Count) _lastBlow = new int[_byId.Count * 2]; else Array.Clear(_lastBlow); float lull = T.FightLull * Rate;
        foreach (var u in Units) { if (Tick - u.StruckAt <= lull && u.Struck > 0) Add(u.Id, u.Struck, false); if (Tick - u.HitAt <= lull) Add(u.HitBy, u.Id, false); foreach (var s in u.Incoming) Add(s.From, u.Id, true); }
        return _lastBlow; void Add(int by, int on, bool shell) { _blows.Add((on, shell, _lastBlow[by])); _lastBlow[by] = _blows.Count - 1; }
    }
    /// <summary>How many others on its side are aiming at each enemy, by the number of the enemy. It lasts until the next unit asks.</summary>
    int[] Aiming(Unit u)
    {
        if (_aiming.Length <= _byId.Count) _aiming = new int[_byId.Count * 2]; else Array.Clear(_aiming);
        foreach (var o in Units) if (o != u && o.Team == u.Team && o.Fights && Get(o.Target) is { } e && Gap(o, e) <= o.S.Range + 4) _aiming[e.Id]++; return _aiming;
    }

    /// <summary>Somebody it can hit from where it stands: its target if that will do, or else the nearest.</summary>
    Unit? InReach(Unit u, Unit? t)
    {
        if (!u.Fights) return null; if (t != null && t.Alive && Sees(u, t) && CanHit(u, t)) return t; Unit? best = null; float bd = float.MaxValue; var seen = _seen[u.Team]; var gaps = Gaps(u);
        for (int i = 0; i < gaps.Length; i++) { if (!(gaps[i] < bd)) continue; var e = seen[i]; if (e.Alive && (!e.S.Building || e.Fights) && CanHit(u, e)) { bd = gaps[i]; best = e; } } return best;
    }

    // ---------------------------------------------------------------- the pieces

    bool HoldsWords(Unit u, Condition c, Unit? t)
    {
        float v = c.Value;
        switch (c.Kind)
        {
            case Cond.EnemyNearSpot: foreach (var e in _seen[u.Team]) if (e.Alive && (c.Type == null || e.Looks == c.Type) && NearSpot(u, e) <= v) return true; return false;
            // On its way there it may still be led off by no more than this, counted from the nearest it has got.
            case Cond.FarFromSpot: return Vector2.Distance(u.Pos, u.Place) > (u.SpotNearest <= v ? v : u.SpotNearest + v);
            case Cond.EnemyNearBase: if (!HasBase(u.Team)) return false; foreach (var e in _seen[u.Team]) if (e.Alive && (c.Type == null || e.Looks == c.Type) && NearBase(u.Team, e) <= v) return true; return false;
            case Cond.FriendWithin: foreach (var o in Units) if (Mine(u, o, c.Type) && Gap(u, o) <= v) return true; return false;
            case Cond.FriendAttacked: return FriendInTrouble(u, v, c.Type) != null;
            case Cond.TheyBackedOff: return Habit(u, false) >= v;
            case Cond.TheyChased: return Habit(u, true) >= v;
            case Cond.SquadFighting: return OthersFight(u) >= v;
            case Cond.NoSquadFighting: return YetToStart(u) != 0;
            case Cond.TargetPassing: return t != null && PassesBy(u, t);
        }
        return false;
    }

    /// <summary>The live value behind one of these conditions, in words.</summary>
    string NowWords(Unit u, Condition c, Unit? t)
    {
        string Row(int n) => n == 0 ? "none so far" : n == 6 ? "6 or more in a row" : $"{n} in a row so far";
        switch (c.Kind)
        {
            case Cond.EnemyNearSpot: return Closest(u, c.Type, false) is { } e ? $"the closest is {D(NearSpot(u, e))} from there" : "none in sight";
            case Cond.FarFromSpot: { float d = Vector2.Distance(u.Pos, u.Place); return u.SpotNearest > c.Value ? $"it's {D(d)} away and hasn't been there yet, but it has been as near as {D(u.SpotNearest)}" : $"it's {D(d)} from there"; }
            case Cond.EnemyNearBase: return !HasBase(u.Team) ? "there is no base here" : Closest(u, c.Type, true) is { } b ? $"the closest is {D(NearBase(u.Team, b))} from it" : "none in sight";
            case Cond.FriendWithin: return NearestFriend(u, c.Type) is { } f ? $"the nearest is {D(Gap(u, f))} away" : "there are none";
            case Cond.FriendAttacked: return FriendInTrouble(u, c.Value, c.Type) is { } h ? $"one {D(Gap(u, h))} away is" : NearestFriend(u, c.Type) == null ? "there are none" : "nobody that near is";
            case Cond.TheyBackedOff: return Row(Habit(u, false));
            case Cond.TheyChased: return Row(Habit(u, true));
            case Cond.SquadFighting: { float s = OthersFight(u); return s < 0 ? "none is" : $"for {s:0.0} seconds so far"; }
            case Cond.NoSquadFighting: return Started(u.Team) is var by && by == u.SquadKey ? "we are in it already" : by != 0 ? $"{SquadName(by)} is in it already" : YetToStart(u) is var o && o != 0 ? $"{SquadName(o)} hasn't met the enemy yet" : "there is no other squad";
            case Cond.TargetPassing: return t == null ? "it has no target" : PassesBy(u, t) ? "it is" : t.Vel.LengthSquared() <= 1 ? "it's standing still" : "it's coming this way";
        }
        return "";
    }

    Unit? PickMore(Unit u, Rule r)
    {
        if (r.Do is Act.AimNearSpot or Act.AimNearBase) return Closest(u, null, r.Do == Act.AimNearBase);
        Unit? best = null; float bs = float.MaxValue; var aiming = r.Do == Act.AimShared ? Aiming(u) : null;
        foreach (var e in _seen[u.Team])
        {
            if (!e.Alive || (e.S.Building && !e.Fights) || FullBase && TooFar(u, e)) continue; float s = Gap(u, e) - (e.Id == u.Target ? 0.35f : 0); if (s >= bs) continue;
            if (aiming != null ? aiming[e.Id] >= r.Value : !AttacksMy(u, e, r.Type)) continue;
            bs = s; best = e;
        }
        return best;
    }
    /// <summary>Whether an enemy is attacking a friend nearby. Asked about its own kind, a unit counts itself as one of them.</summary>
    bool AttacksMy(Unit u, Unit e, UnitKind? type)
    {
        bool Near(Unit? o) => o != null && (Mine(u, o, type) || (o == u && type == u.Kind)) && Gap(u, o) <= 14;
        // A canvas gun points at whoever is in a lobber's reach, and to a rule that is a lobber at work.
        if (e.Kind == UnitKind.Decoy) { float reach = T[UnitKind.Lobber].Range; foreach (int k in Around(e, reach)) if (Gap(e, Units[k]) <= reach && Near(Units[k])) return true; return false; }
        if ((e.Phase == Phase.Windup || e.Fire != null) && Near(Get(e.Target))) return true;
        for (int i = Blows()[e.Id]; i > 0; i = _blows[i].Next) if (Get(_blows[i].On) is { } o && Near(o) && (!_blows[i].Shell || ShellFrom(e, o))) return true; return false;
    }
    static bool ShellFrom(Unit e, Unit f) { foreach (var s in f.Incoming) if (s.From == e.Id) return true; return false; }

    bool DoWords(Unit u, Rule r, Unit? t)
    {
        switch (r.Do)
        {
            // It never walks to anybody and never waits for the weapon, so whatever comes next goes on between shots.
            case Act.ShootInRange: { if (u.Reload > 0 || InReach(u, t) is not { } e) return false; u.Target = e.Id; u.Fire = e; u.Aim = ShotAim.Straight; return true; }
            case Act.BackToSpot:
            {
                float d = Vector2.Distance(u.Pos, u.Place); if (d < 0.7f) return false;
                // Near enough, and a friend who has stopped is standing in the way.
                if (d < 2.6f) foreach (var o in Units) if (o != u && o.Team == u.Team && o.MoveTo == null && Gap(u, o) < 0.08f && Vector2.Distance(o.Pos, u.Place) < d) return false;
                u.MoveTo = u.Place; return true;
            }
            case Act.GetInFront: return GetInFront(u, t);
        }
        return false;
    }

    /// <summary>On the move, and not toward this unit.</summary>
    static bool PassesBy(Unit u, Unit t) => t.Vel.LengthSquared() > 1 && Vector2.Dot(Dir(t.Vel), Dir(u.Pos - t.Pos)) <= 0.7f;
    /// <summary>Walks to where the target will be by the time this unit can get there, so that it is in the way.</summary>
    bool GetInFront(Unit u, Unit? t)
    {
        if (t == null || t.Vel.LengthSquared() < 1 || (Vector2.Dot(Dir(t.Vel), Dir(u.Pos - t.Pos)) > 0.9f && Gap(u, t) < 1)) return false;
        float lead = MathF.Min(Vector2.Distance(u.Pos, t.Pos) / MathF.Max(0.1f, u.S.Speed), T.CutOffLook);
        u.MoveTo = Map.Clamp(t.Pos + t.Vel * lead + Dir(t.Vel) * (u.S.Radius + t.S.Radius + 0.2f), u.S.Radius); return true;
    }

    // ---------------------------------------------------------------- looking farther than the unit itself

    /// <summary>
    /// Whether a rule is about more than the enemies around the unit, so that it counts even with nobody in sight. A guard whose work is done goes back,
    /// and whoever looks after a friend goes to help before the attacker is in its own sight.
    /// </summary>
    public static bool SeesFar(Rule r) { if (r.Do is Act.BackToSpot or Act.AimAttackers) return true; foreach (var c in r.When) if (c.Kind is Cond.EnemyNearSpot or Cond.FarFromSpot or Cond.EnemyNearBase or Cond.FriendAttacked or Cond.SquadFighting or Cond.NoSquadFighting) return true; return false; }

    static bool SeesFar(List<Rule> rules) { foreach (var r in rules) if (r.On && SeesFar(r)) return true; return false; }

    // ---------------------------------------------------------------- keeping at it

    Unit? Seen(Unit u, int id) => Get(id) is { } t && Sees(u, t) ? t : null;
    static bool AboutTarget(Act a) => a is Act.Shoot or Act.ShootAhead or Act.ShootStraight or Act.Chase or Act.Surround or Act.Flank or Act.GetInFront;
    static void KeepAt(Unit u, Rule r, Part part, int i) { var k = new Upkeep { Rule = r, Part = part, Index = i, Left = r.For, About = u.Target }; if (part == Part.Reflexes) u.KeepReflex = k; else u.Keep = k; }
    static Rule? KeptIn(Unit u, Part part) => part == Part.Reflexes ? u.KeepReflex.Rule : u.Keep.Rule;
    /// <summary>
    /// Carries on with the rule a unit is keeping up, whatever its conditions say by now. A reflex goes first for as long as it is kept up, and then the
    /// rule it interrupted has the rest of its own time.
    /// </summary>
    bool StillAt(Unit u) => (u.KeepReflex.Rule != null && StillAt(u, u.KeepReflex)) || (u.Keep.Rule != null && StillAt(u, u.Keep));
    /// <summary>
    /// With nothing to do for a moment the unit stands its ground and shoots whoever is in range, instead of going back to what the rule took it away
    /// from. False when a reflex it keeps up has nothing to do and there is an order to move.
    /// </summary>
    bool StillAt(Unit u, Upkeep k)
    {
        var r = k.Rule!; var t = Seen(u, k.About);
        if (k.Part == Part.Reflexes) { if (u.Order.Kind is OrderKind.Move or OrderKind.Hold) return false; } // the reflexes were just read, and there was nothing to do
        else if (Do(u, r, t)) { u.RulePart = k.Part; u.RuleIndex = k.Index; return true; }
        if (r.Do != Act.HoldStill && InReach(u, t) is { } e) { u.Target = e.Id; u.Fire = e; u.Aim = ShotAim.Straight; }
        u.RulePart = k.Part; u.RuleIndex = k.Index; return true;
    }
}

public partial struct UnitFrame
{
    /// <summary>Seconds left of the rule it is following, if that is one it keeps up, or zero.</summary>
    public float Kept;
    /// <summary>Where its player last sent it.</summary>
    public Vector2 Spot;
}
