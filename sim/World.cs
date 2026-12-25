using System.Numerics;
namespace Macrocraft.Sim;

public enum OrderKind { Idle, Move, Attack, AttackUnit, Hold, Ability, /* only ever waits in a queue: changes package when its turn comes */ Swap, /* only ever waits in a queue too: a worker puts up a building that is already paid for */ Build }
public enum Phase { Ready, Windup, Backswing }
public enum ShotAim { Normal, Straight, Ahead, /* like Ahead, but somebody who comes closer is expected to jump back, not to walk on */ JumpBack }

public struct Order
{
    public OrderKind Kind; public Vector2 Point; /* What was clicked, the same for the whole squad, while Point is this unit's own place. */ public Vector2 Spot; public int Target; public int Group; /* Patrol: goes to the back of the queue when done, instead of away. */ public bool Loop; public Package? Package;
    /// <summary>For a group on the march: the way to the spot from the middle of the group.</summary>
    public Vector2 Way;
}

/// <summary>An instruction from a player. The command log plus the scenario is a full replay.</summary>
public sealed record Command(int Team, OrderKind Kind, int[] Units, Vector2 Point = default, int Target = 0, bool Queue = false, bool SetsPackage = false, Package? Package = null, UnitKind? Train = null, List<StandingOrder>? Standing = null, bool? StandingOn = null, bool Loop = false, BuildPlan? Plan = null, UnitKind? Build = null, bool Cancel = false, bool Overtime = false, Doctrine? Learn = null, int Group = 0);

public enum EvKind { Shot, Hit, Blocked, ShellFired, ShellLanded, Death, Melee, PackageSet, Spawn, Mined, Blast, FuseLit, HookAimed, HookThrown, Hooked, HookMissed, FieldUp, FieldDown, MendStart, Built, HornRaised, HornLowered, HornBlown, Through, MendOut, FlagDown, FlagUp }
public readonly record struct Ev(EvKind Kind, Vector2 A, Vector2 B, int Unit, int Other, float Value);

public sealed partial class Unit
{
    public int Id, Team; public UnitKind Kind; public UnitStats S = null!;
    public Vector2 Pos, Prev, Vel, Start; public float Facing; public float Hp;
    public Order Order; public readonly List<Order> Queue = new();
    public Package? Package;
    public int Target; public Phase Phase; public float PhaseLeft, Reload; public float MovedSinceShot = 99;
    public ShotAim Aim; public Shell? Shell; public readonly List<Shell> Incoming = new(); public float Coin; public float EngagedFor, SinceEnemy = 99;
    public int AttackersNow;
    /// <summary>The rule in force this instant, for the inspector. Index -1 means built-in behaviour.</summary>
    public Part RulePart; public int RuleIndex = -1; public int AimIndex = -1;
    public int Tag;
    /// <summary>The last look around at which the other side saw this unit.</summary>
    internal int LastSeen;
    /// <summary>It has left the field alive, through a gate or at the end of its road.</summary>
    internal bool Gone;
    // This tick's decision.
    public Vector2? MoveTo; public Unit? Fire; public bool Straight; public Vector2 AwayDir; public int AwayTick = -99;
    public readonly List<(float Angle, int Tick, int From)> MeleeFrom = new();
    public bool Alive => Hp > 0;
    public float HpShare => Hp / S.Hp;
    // A decoy looks like a badly hurt lobber to every rule that inspects it.
    public UnitKind Looks => Kind == UnitKind.Decoy ? UnitKind.Lobber : Kind;
    public float LooksHp => Kind == UnitKind.Decoy ? 9 : Hp;
    public float LooksHpShare => Kind == UnitKind.Decoy ? 0.15f : HpShare;
    public bool Fights => S.Damage > 0;
    // Economy.
    public float Carry, WorkLeft; public int Job; public readonly List<UnitKind> Making = new(); public float MakeLeft; public Vector2 Rally;
}

public sealed class Shell
{
    public int Team, From, Victim; public Vector2 Src, Impact, VictimAt; public float Damage, Splash; public int Fired, Lands; public bool Ahead;
}

/// <summary>What one side has noticed about the other's habits with shells.</summary>
public sealed class Memory { public int Dodged, Held, Led, Straight; }

public sealed partial class World
{
    public const int Rate = 30; public const float Dt = 1f / Rate;
    public readonly Map Map; public readonly Tuning T;
    public readonly List<Unit> Units = new(); public readonly List<Shell> Shells = new(); public readonly List<Ev> Events = new();
    public readonly List<(int Tick, Command Cmd)> Log = new();
    public readonly Memory[] Mem = { new(), new() };
    readonly List<Command> _pending = new();
    readonly List<Unit>[] _seen = { new(), new() };
    /// <summary>Everyone who ever took part, by number: the dead, and those who left the field alive, as well. The first is number 1.</summary>
    readonly List<Unit> _byId = new();
    int _nextId = 1, _nextGroup = 1; ulong _rng;
    public int Tick; public float Time => Tick * Dt;
    public int Winner = -1;
    /// <summary>Survive this long to win; zero means destroy everything instead.</summary>
    public float SurviveFor; public float TimeLimit = 240;
    /// <summary>Losing this unit loses the fight.</summary>
    public int Protect;
    /// <summary>More enemies are still on their way, so an empty field is not a win yet.</summary>
    public bool MoreComing;
    public bool NoFog;

    public World(Map map, Tuning tuning, ulong seed = 1) { Map = map; T = tuning; _rng = seed * 0x9E3779B97F4A7C15UL + 0x1234567; }

    public float Rand() { _rng ^= _rng << 13; _rng ^= _rng >> 7; _rng ^= _rng << 17; return (_rng >> 40) / (float)(1 << 24); }

    public Unit Spawn(UnitKind kind, int team, Vector2 pos, Package? pkg = null, float facing = 0)
    {
        var u = new Unit { Id = _nextId++, Team = team, Kind = kind, S = StatsFor(kind, team), Pos = Map.PushOut(pos, T[kind].Radius), Facing = facing, Hp = StatsFor(kind, team).Hp, Package = pkg, Coin = Rand() };
        u.Prev = u.Start = u.Rally = u.Spot = u.Place = u.LookPos = u.Pos; Units.Add(u); _byId.Add(u); return u;
    }
    /// <summary>The unit with this number, if it is alive and on the field.</summary>
    public Unit? Get(int id) => GetAny(id) is { Alive: true, Gone: false } u ? u : null;
    public Unit? GetAny(int id) => (uint)(id - 1) < (uint)_byId.Count ? _byId[id - 1] : null;
    public IReadOnlyList<Unit> SeenBy(int team) => _seen[team];
    public void Issue(Command c) => _pending.Add(c);
    /// <summary>The package a unit will be on once every order given so far has been carried out. Between two steps that can be another one than now.</summary>
    public Package? PackageToBe(Unit u)
    {
        for (int i = _pending.Count - 1; i >= 0; i--) if (_pending[i] is { SetsPackage: true } c && c.Team == u.Team && !(c.Queue && MustWait(u)) && c.Units.Contains(u.Id)) return c.Package; return u.Package;
    }

    public static float Gap(Unit a, Unit b) => Vector2.Distance(a.Pos, b.Pos) - a.S.Radius - b.S.Radius;

    public void Step()
    {
        Events.Clear(); Events.AddRange(_early); _early.Clear(); Begin();
        foreach (var c in _pending) { Log.Add((Tick, c)); Apply(c); }
        _pending.Clear();
        if (Tick % 3 == 0) { Look(); Habits(); }
        foreach (var u in Units) u.AttackersNow = 0;
        foreach (var u in Units) if (u.Phase == Phase.Windup || u.Fire != null) { var t = Get(u.Target); if (t != null && Gap(u, t) <= u.S.Range + 0.5f) t.AttackersNow++; }
        Deciding(true); foreach (var u in Units) { u.MoveTo = null; u.Fire = null; if (!u.S.Building) Decide(u); } Deciding(false);
        StepEconomy();
        StepAbilities();
        StepCaptains();
        foreach (var u in Units) Weapon(u);
        Move();
        LandShells();
        BlowDeadKegs();
        for (int i = Units.Count - 1; i >= 0; i--) if (!Units[i].Alive)
        {
            var u = Units[i]; if (u.Kind == UnitKind.Worker) Bases[u.Team].WorkersLost++; else if (u.Kind.IsSoldier()) Bases[u.Team].SoldiersLost++; Events.Add(new(EvKind.Death, u.Pos, u.Pos, u.Id, u.Team, 0)); Units.RemoveAt(i); _march.Remove(u.Id);
        }
        Tick++;
        Judge(); if (Winner >= 0 && DecidedAt < 0) Decided();
    }

    /// <summary>What the fight itself does at the start of a step, before anybody's orders: arrivals, marches, squads sent on their way. Orders given while the clock stands still come after it too. A replay carries out all of them on the step, so in any other order it would be another fight.</summary>
    void Begin() { if (_begun == Tick) return; _begun = Tick; StepWaves(); BreakStandoff(); }
    int _begun = -1; /* What it had to tell when an order made it come early. That is told with the step it belongs to. */ readonly List<Ev> _early = new();

    void Judge()
    {
        if (Winner >= 0) return;
        if (FullBase) { JudgeBases(); return; }
        if (JudgeObjective() || Winner >= 0) return;
        bool a = false, b = false;
        foreach (var u in Units) { if (CannotWin(u.Kind)) continue; if (u.Team == 0) a = true; else b = true; }
        if (!a || (Protect != 0 && Get(Protect) == null)) Winner = 1;
        else if (!b && !MoreComing) Winner = 0;
        else if (SurviveFor > 0 && Time >= SurviveFor) Winner = 0;
        else if (Time >= TimeLimit) Winner = 1;
    }

    // ---------------------------------------------------------------- orders

    void Apply(Command c)
    {
        if (ApplyBase(c)) return;
        var us = new List<Unit>();
        foreach (int id in c.Units) if (Get(id) is { } u && u.Team == c.Team && !IsMarching(id)) us.Add(u);
        if (us.Count == 0) return;
        if (c.Train is { } make) { TrainAt(us, make); return; }
        if (c.SetsPackage)
        {
            // Queued behind other orders, the change waits for its turn: go there, then switch.
            foreach (var u in us) u.Chosen |= u.S.Building;
            foreach (var u in us) if (c.Queue && MustWait(u)) u.Queue.Add(new() { Kind = OrderKind.Swap, Package = c.Package }); else Take(u, c.Package);
            int now = c.Queue ? us.Count(u => !MustWait(u)) : us.Count; if (now > 0) Events.Add(new(EvKind.PackageSet, us[0].Pos, us[0].Pos, us[0].Id, now, 0)); return;
        }
        if (c.Group > 0) { foreach (var u in us) u.Regrouped = c.Group; return; }
        if (c.Kind == OrderKind.Ability) { UseAbility(us, c); return; }
        int group = _nextGroup++;
        var walkers = us.FindAll(u => !u.S.Building); Vector2 spot = c.Point, way = default; Vector2[] places = [];
        // A queued order starts from where the one before it ends.
        Vector2 Leaves(Unit u) => !c.Queue || u.Order.Kind is not (OrderKind.Move or OrderKind.Attack) ? u.Pos : u.Queue.FindLast(o => o.Kind is OrderKind.Move or OrderKind.Attack) is { Group: > 0 } last ? last.Point : u.Order.Point;
        if (walkers.Count > 0 && c.Kind is OrderKind.Move or OrderKind.Attack) places = Places(walkers, walkers.ConvertAll(Leaves).ToArray(), ref spot, out way);
        int at = 0;
        foreach (var u in us)
        {
            if (u.S.Building) { if (c.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.AttackUnit) u.Rally = c.Point; continue; }
            if (u.Hiding) u.Order = default; u.Hiding = u.Scouting = false; // Whoever is told to do something is done running away and looking around.
            var o = new Order { Kind = c.Kind, Target = c.Target, Group = group, Loop = c.Loop, Spot = SpotOf(c), Point = c.Point };
            if (places.Length > 0) { o.Point = places[at++]; o.Spot = spot; if (walkers.Count > 1) o.Way = way; }
            var back = o; if (c.Loop) { back.Point = back.Spot = Leaves(u); back.Way = default; }
            if (c.Queue && (MustWait(u) || u.Job >= 4)) { u.Queue.Add(o); if (c.Loop) u.Queue.Add(back); u.ByHand = true; continue; }
            if (u.Kind == UnitKind.Worker) Drop(u); u.Queue.Clear(); u.Order = o; u.Job = 0; u.Posted = false; CallOff(u); if (c.Loop) u.Queue.Add(back);
            // Sending a worker to the minerals puts it back to work.
            if (u.Kind == UnitKind.Worker && c.Kind == OrderKind.Move) PutToWork(u, c.Point);
            // A direct order always wins at once, even over a shot being aimed.
            if (u.Phase == Phase.Windup && c.Kind is OrderKind.Move or OrderKind.Idle) { u.Phase = Phase.Ready; u.Reload = 0; }
            if (c.Kind == OrderKind.AttackUnit) u.Target = c.Target;
            Ordered(u, c.Kind);
        }
    }

    /// <summary>Whether what is given with Shift has to wait for this unit to finish something. Holding ground and staying with a friend never end by themselves, so there it happens at once, as it does without orders.</summary>
    public static bool MustWait(Unit u) => u.Order.Kind is not (OrderKind.Idle or OrderKind.Hold) && !(u.Kind == UnitKind.Medic && u.Order.Kind == OrderKind.Ability);
    static void Take(Unit u, Package? p) { u.Package = p; u.RuleIndex = u.AimIndex = -1; LetGo(u); }
    void SwapsDue(Unit u) { while (u.Queue.Count > 0 && u.Queue[0].Kind == OrderKind.Swap) { Take(u, u.Queue[0].Package); u.Queue.RemoveAt(0); Events.Add(new(EvKind.PackageSet, u.Pos, u.Pos, u.Id, 1, 1)); } }
    void Finish(Unit u)
    {
        if (u.Order.Loop) u.Queue.Add(u.Order);
        SwapsDue(u);
        if (u.Queue.Count > 0) { u.Order = u.Queue[0]; u.Queue.RemoveAt(0); if (u.Order.Kind == OrderKind.AttackUnit) u.Target = u.Order.Target; if (u.Kind == UnitKind.Worker) TakeUp(u); }
        else u.Order = default;
    }

    // ---------------------------------------------------------------- sight

    /// <summary>For the loss card: the player's rules can tell canvas from a real gun, as eyes can, and pass it by.</summary>
    public bool KnowsCanvas;
    void Look()
    {
        _seen[0].Clear(); _seen[1].Clear(); _look++; _eyes[0].FillEyes(Units, 0, NoFog); _eyes[1].FillEyes(Units, 1, NoFog);
        foreach (var e in Units)
        {
            if (KnowsCanvas && e.Team == 1 && e.Kind == UnitKind.Decoy) continue;
            foreach (int k in _eyes[1 - e.Team].Near(e.Pos, 0))
            {
                var u = Units[k]; if (u.Team == e.Team) continue;
                float d2 = Vector2.DistanceSquared(u.Pos, e.Pos);
                if (NoFog || (d2 <= u.S.Sight * u.S.Sight && (Map.Walls.Length == 0 || Map.Clear(u.Pos, e.Pos, 0)))) { _seen[u.Team].Add(e); e.LastSeen = _look; break; }
            }
        }
    }

    /// <summary>Whether a unit's side sees this enemy. The same as looking for it in <see cref="SeenBy"/>, without the search.</summary>
    bool Sees(Unit u, Unit e) => Sees(u.Team, e);
    public bool Sees(int team, Unit e) => e.Team != team && e.LastSeen == _look;
    int _look = 1;

    Unit? NearestSeen(Unit u, float within, UnitKind? type = null, bool threatsOnly = false, bool worthIt = false)
    {
        Unit? best = null; float bd = within; var seen = _seen[u.Team]; var gaps = Gaps(u);
        for (int i = 0; i < gaps.Length; i++)
        {
            if (!(gaps[i] <= bd)) continue; var e = seen[i];
            if (!e.Alive || (type != null && e.Looks != type) || (threatsOnly && e.S.Threat < 0.3f) || (worthIt && TooFar(u, e))) continue;
            bd = gaps[i]; best = e;
        }
        return best;
    }

    // ---------------------------------------------------------------- weapons

    void Weapon(Unit u)
    {
        if (u.Incoming.Count > 0) { ForgetLanded(u); u.Shell = Pressing(u); }
        if (u.Reload > 0)
            u.Reload -= Dt * Hands(u) * (u.S.PlantedReload < 1 && u.MovedSinceShot < T.RecoilClearDistance ? u.S.PlantedReload : 1);
        if (u.Phase != Phase.Ready)
        {
            u.PhaseLeft -= Dt;
            var t = Get(u.Target);
            if (u.Phase == Phase.Windup)
            {
                if (t == null) { u.Phase = Phase.Ready; u.Reload = 0; }
                else
                {
                    Face(u, t.Pos);
                    if (u.PhaseLeft <= 0) { Release(u, t); u.Phase = Phase.Backswing; u.PhaseLeft = u.S.Backswing; u.MovedSinceShot = 0; u.Coin = Rand(); }
                }
            }
            else if (u.PhaseLeft <= 0 || u.MoveTo != null) u.Phase = Phase.Ready;
        }
        if (u.Phase == Phase.Ready && u.Fire != null && u.Reload <= 0 && u.Fights && CanHit(u, u.Fire) && Face(u, u.Fire.Pos))
        {
            u.Target = u.Fire.Id; u.Phase = Phase.Windup; u.PhaseLeft = u.S.Windup; u.Reload = u.S.Cooldown; u.MoveTo = null;
        }
    }

    void ForgetLanded(Unit u) { foreach (var s in u.Incoming) if (s.Lands <= Tick) { u.Incoming.RemoveAll(x => x.Lands <= Tick); return; } }

    /// <summary>The shell to worry about: the next to land among those the unit still stands under, or else the next to land.</summary>
    static Shell? Pressing(Unit u)
    {
        Shell? best = null; bool under = false;
        foreach (var s in u.Incoming) { bool us = UnderShell(u, s); if (best == null || (us && !under) || (us == under && s.Lands < best.Lands)) { best = s; under = us; } }
        return best;
    }
    static bool UnderShell(Unit u, Shell s) => Vector2.Distance(u.Pos, s.VictimAt) <= s.Splash + u.S.Radius + 0.2f;

    bool CanHit(Unit u, Unit t)
    {
        float g = Gap(u, t);
        if (g > u.S.Range + 0.05f || g < u.S.MinRange) return false;
        return u.S.Range < 2 || u.S.ShellSpeed > 0 || Map.Walls.Length == 0 || Map.Clear(u.Pos, t.Pos, 0);
    }

    bool Face(Unit u, Vector2 p)
    {
        float want = MathF.Atan2(p.Y - u.Pos.Y, p.X - u.Pos.X), d = Wrap(want - u.Facing);
        float max = (u.S.FrontBlock > 0 ? T.ShieldTurnRate : T.TurnRate) * MathF.PI / 180 * Dt;
        u.Facing = Wrap(u.Facing + Math.Clamp(d, -max, max));
        return MathF.Abs(d) < 0.9f;
    }
    static float Wrap(float a) { while (a > MathF.PI) a -= MathF.Tau; while (a < -MathF.PI) a += MathF.Tau; return a; }

    void Release(Unit u, Unit t)
    {
        if (u.Kind == UnitKind.Keg) { Blow(u); return; }
        if (u.S.ShellSpeed > 0)
        {
            float flight = MathF.Max(0.3f, Vector2.Distance(u.Pos, t.Pos) / u.S.ShellSpeed);
            var impact = t.Pos;
            bool ahead = u.Aim is ShotAim.Ahead or ShotAim.JumpBack;
            if (ahead)
            {
                // Whoever stands still is expected to jump back. So is somebody coming closer, by a gunner who counts on that. Anybody else on the move is led.
                bool jump = t.Vel.LengthSquared() <= 0.5f || (u.Aim == ShotAim.JumpBack && Vector2.Dot(Dir(t.Vel), Dir(u.Pos - t.Pos)) > 0.5f);
                impact += jump ? Dir(t.Pos - u.Pos) * T.DodgeGuess : t.Vel * flight * 0.8f;
            }
            var s = new Shell { Team = u.Team, From = u.Id, Victim = t.Id, Src = u.Pos, Impact = Map.Clamp(impact, 0.1f), VictimAt = t.Pos, Damage = u.S.Damage, Splash = u.S.Splash, Fired = Tick, Lands = Tick + (int)(flight * Rate), Ahead = ahead };
            Shells.Add(s); Events.Add(new(EvKind.ShellFired, u.Pos, s.Impact, u.Id, t.Id, flight));
            foreach (var v in Units) if (v.Team != u.Team && Vector2.Distance(v.Pos, t.Pos) < u.S.Splash + 0.4f) { v.Incoming.Add(s); v.Shell = Pressing(v); v.Coin = Rand(); }
            return;
        }
        if (Gap(u, t) > u.S.Range + 1.2f) return; // slipped away during the swing
        if (u.S.Range >= 2)
        {
            var (hit, blocked) = InTheWay(u, t, Units);
            Events.Add(new(EvKind.Shot, u.Pos, hit.Pos, u.Id, hit.Id, 0));
            Hurt(hit, u, u.S.Damage * (blocked ? 1 - hit.S.FrontBlock : 1) * (u.Charge > 0 ? Fury(u, hit) : 1), blocked);
            return;
        }
        float ang = MathF.Atan2(u.Pos.Y - t.Pos.Y, u.Pos.X - t.Pos.X);
        ForgetBlows(t, u.Id);
        t.MeleeFrom.Add((ang, Tick, u.Id));
        Events.Add(new(EvKind.Melee, u.Pos, t.Pos, u.Id, t.Id, 0));
        bool front = t.S.FrontBlock > 0 && Shielded(t, u.Pos);
        Hurt(t, u, u.S.Damage * (1 + u.S.SurroundBonus * (Sides(t) - 1)) * (front ? 1 - t.S.FrontBlock : 1) * Fury(u, t), front);
    }

    /// <summary>Whom a shot straight at somebody hits, and whether a shield takes it. A shieldbearer facing the shooter catches shots meant for whoever stands behind it.</summary>
    (Unit Hit, bool Blocked) InTheWay(Unit u, Unit t, List<Unit> among)
    {
        var hit = t; bool blocked = false; var dir = Dir(t.Pos - u.Pos); float len = Vector2.Distance(u.Pos, t.Pos), best = float.MaxValue;
        foreach (var g in among)
        {
            if (g.Team == u.Team || g.S.FrontBlock <= 0) continue;
            var r = g.Pos - u.Pos; float along = Vector2.Dot(r, dir);
            if (along <= 0 || along > len + 0.01f || MathF.Abs(r.X * dir.Y - r.Y * dir.X) > g.S.Radius + 0.1f || !Shielded(g, u.Pos)) continue;
            if (along < best) { best = along; hit = g; blocked = true; }
        }
        return (hit, blocked);
    }
    /// <summary>What the next shot or blow at somebody would take off him, as far as this unit's side can see. Nothing, if somebody else's shield would catch it. Shells and kegs come over any shield.</summary>
    float Takes(Unit u, Unit t)
    {
        if (u.S.ShellSpeed > 0 || u.Kind == UnitKind.Keg) return u.S.Damage; var (hit, blocked) = u.S.Range >= 2 ? InTheWay(u, t, _seen[u.Team]) : (t, t.S.FrontBlock > 0 && Shielded(t, u.Pos));
        return hit != t ? 0 : u.S.Damage * (blocked ? 1 - t.S.FrontBlock : 1);
    }

    /// <summary>Drops blows older than a second and a half, and any from this one attacker, who is about to strike again.</summary>
    void ForgetBlows(Unit t, int from = 0) { var l = t.MeleeFrom; int n = 0; for (int i = 0; i < l.Count; i++) if (Tick - l[i].Tick <= 45 && l[i].From != from) l[n++] = l[i]; l.RemoveRange(n, l.Count - n); }

    /// <summary>How many of six directions the unit has been struck from in the last second and a half.</summary>
    public int Sides(Unit t)
    {
        int bits = 0;
        foreach (var m in t.MeleeFrom) if (Tick - m.Tick <= 45) bits |= 1 << ((int)((m.Angle + MathF.PI) / MathF.Tau * 6) % 6);
        return BitOperations.PopCount((uint)bits);
    }

    static bool Fleeing(Unit t, Unit from) => t.Vel.LengthSquared() > 1 && Vector2.Dot(Dir(t.Vel), Dir(t.Pos - from.Pos)) > 0.3f;

    bool Shielded(Unit g, Vector2 from) => MathF.Abs(Wrap(MathF.Atan2(from.Y - g.Pos.Y, from.X - g.Pos.X) - g.Facing)) <= T.ShieldArc * MathF.PI / 180;

    void Hurt(Unit t, Unit? by, float dmg, bool blocked)
    {
        if (!t.Alive) return; if (t.Charge > 0) dmg *= 1 - T.ChargeGuard;
        t.Hp -= dmg; DamageBy[by?.Team ?? 1 - t.Team] += dmg; Struck(t, by); if (by != null && by.Team != t.Team) Sting(t);
        Events.Add(new(blocked ? EvKind.Blocked : EvKind.Hit, t.Pos, by?.Pos ?? t.Pos, t.Id, by?.Id ?? 0, dmg));
    }
    public readonly float[] DamageBy = new float[2];

    void LandShells()
    {
        for (int i = Shells.Count - 1; i >= 0; i--)
        {
            var s = Shells[i]; if (s.Lands > Tick) continue;
            Shells.RemoveAt(i); Events.Add(new(EvKind.ShellLanded, s.Impact, s.Src, s.From, s.Victim, s.Splash));
            var by = GetAny(s.From);
            foreach (var u in Units)
            {
                if (u.Team == s.Team) continue;
                float d = Vector2.Distance(u.Pos, s.Impact) - u.S.Radius * 0.5f;
                if (d <= s.Splash) Hurt(u, by, s.Damage * (d <= s.Splash * 0.55f ? 1 : 0.5f), false);
            }
            var v = GetAny(s.Victim) is { Gone: false } x ? x : null; var m = Mem[s.Team]; var dm = Mem[1 - s.Team];
            if (v != null) { if (Vector2.Distance(v.Pos, s.VictimAt) > 0.9f) { m.Dodged++; m.Held = 0; } else { m.Held++; m.Dodged = 0; } }
            if (s.Ahead) { dm.Led++; dm.Straight = 0; } else { dm.Straight++; dm.Led = 0; }
        }
    }

    // ---------------------------------------------------------------- movement

    static Vector2 Dir(Vector2 v) { float l = v.Length(); return l < 1e-5f ? default : v / l; }
    internal static Vector2 Towards(Vector2 v) => Dir(v);

    void Move()
    {
        // Everyone steps at once: a unit sees where the others stood, not where those listed before it have already gone.
        foreach (var u in Units) { u.Prev = u.Pos; u.Was = u.Vel; }
        _moving.Fill(Units);
        for (int me = 0; me < Units.Count; me++)
        {
            var u = Units[me]; u.Vel = default;
            if (OnTheRun(u) && u.Phase != Phase.Ready && Get(u.Target) is { } prey && Vector2.Distance(u.Pos, prey.Prev) - u.S.Radius - prey.S.Radius > 0.05f && u.Order.Kind is not (OrderKind.Move or OrderKind.Hold)) { u.MoveTo = prey.Prev; if (_traffic.Tick == Tick) _traffic.See(me, u); }
            if (u.MoveTo is not { } to || (u.Phase == Phase.Windup && !OnTheRun(u)) || u.S.Speed <= 0) { if (u.S.FrontBlock > 0 && u.Phase != Phase.Windup) FaceThreat(u); continue; }
            var next = Map.Next(u.Pos, to, u.S.Radius); var d = next - u.Pos; float dist = d.Length();
            if (dist < 0.02f) continue;
            var dir = d / dist;
            float pace = Pace(u);
            dir = Steer(u, me, dir, dist, ref pace);
            u.Vel = dir * MathF.Min(pace, dist / Dt);
            u.Pos += u.Vel * Dt;
            if (u.S.FrontBlock > 0) FaceThreat(u); else Face(u, u.Pos + dir);
        }
        // Pushing apart depends a little on who is pushed first, so the list is read backwards every other time.
        int last = Units.Count - 1;
        for (int it = 0; it < 3; it++)
        {
            bool back = ((Tick + it) & 1) != 0, pushed = false; _moving.Fill(Units, back);
            for (int i = 0; i <= last; i++)
                for (int j = _moving.Touching(i, i + 1); j <= last; j = _moving.Touching(i, j + 1))
                {
                    var a = Units[back ? last - i : i]; var b = Units[back ? last - j : j]; float min = a.S.Radius + b.S.Radius; var d = b.Pos - a.Pos;
                    if (MathF.Abs(d.X) >= min || MathF.Abs(d.Y) >= min) continue;
                    float l2 = d.LengthSquared(); if (l2 >= min * min) continue;
                    if (Ghost(a) && Ghost(b) && a.Team == b.Team) continue;
                    float l = MathF.Sqrt(l2); var n = l < 1e-4f ? new Vector2(1, 0) : d / l;
                    float wa = Weight(a), wb = Weight(b), push = (min - l) * 0.8f;
                    a.Pos -= n * push * (wb / (wa + wb)); b.Pos += n * push * (wa / (wa + wb)); _moving.Put(i, a.Pos); _moving.Put(j, b.Pos); pushed = true;
                }
            if (!pushed) break; // everyone stands clear, so another round would change nothing
        }
        foreach (var u in Units)
        {
            u.Pos = Map.PushOut(u.Pos, u.S.Radius);
            u.MovedSinceShot += Vector2.Distance(u.Pos, u.Prev);
            if (u.MeleeFrom.Count > 0) ForgetBlows(u);
        }
    }
    // Workers hauling minerals pass through each other, as in every good RTS.
    static bool Ghost(Unit u) => u.Kind == UnitKind.Worker && u.Job != 0;
    static float Weight(Unit u) => u.S.Building ? 10000 : u.Phase == Phase.Windup || u.Fire != null ? 6 : u.MoveTo != null ? 1.5f : u.Order.Kind == OrderKind.Hold ? 6 : 0.7f;

    void FaceThreat(Unit u)
    {
        var e = Get(u.Target); if (e == null || Gap(u, e) > 9) e = NearestSeen(u, 9);
        if (e != null) Face(u, e.Pos); else if (u.Vel != default) Face(u, u.Pos + u.Vel);
    }
}
