using System.Numerics;
namespace Macrocraft.Sim;

// Captains. One soldier of a squad carries a flag and a horn. When he blows it, his whole squad charges, and then it is worn out.
// His flag shows what he waits for. A person can read a flag. A rule only sees what units do, so no rule piece may ever ask about one.

/// <summary>What a captain waits for before he blows his horn. Between them the two flags cover every way of standing.</summary>
public enum Flag { None, /* charges when you give ground */ Hound, /* charges when you stand your ground */ Ram, /* charges when he is told to; see OwnHorn.cs */ Own }

public sealed partial record Squad
{
    /// <summary>The flag of this block's captain, who walks in the middle of its last rank. None means it has no captain.</summary>
    public Flag Captain { get; init; }
    /// <summary>Blocks with the same number follow one captain: the one in whichever of them names a flag. Zero keeps a captain to his own block.</summary>
    public int Band { get; init; }
}

public sealed partial class Tuning
{
    /// <summary>How near your men have to be before a captain judges them, and for how long he watches first.</summary>
    public float HornReach = 7f, HornPatience = 1.4f;
    /// <summary>Seconds the horn is up before the charge starts, long enough to see it and press a key, and seconds before it can sound again.</summary>
    public float HornRaise = 1.2f, HornRest = 9f;
    /// <summary>Your men there are giving ground when at least the first share of them were moving away over the last second or so, and standing when fewer than the second were. In between he can't tell, and leaves things as they are.</summary>
    public float GivingGround = 0.4f, StandingGround = 0.25f;
    /// <summary>How far back he remembers how you moved, and how far once the horn is up, when he looks closer.</summary>
    public float GroundMemory = 0.8f, HornMemory = 0.27f;
    /// <summary>What a charge does, and what it costs them afterwards.</summary>
    public float ChargeTime = 3f, ChargeSpeed = 2f, ChargeReload = 1.5f, ChargeChase = 1.5f, ChargeGuard = 0.5f;
    public float WornTime = 3f, WornSpeed = 0.5f, WornReload = 0.4f;

    static readonly (string Label, float Min, float Max, float Step, string Field)[] HornFields =
    [
        ("Judges your men within", 2, 14, 0.5f, "HornReach"), ("Watches for (seconds)", 0, 5, 0.1f, "HornPatience"), ("Horn up before the charge (seconds)", 0, 3, 0.05f, "HornRaise"), ("Your own horn: up before the charge (seconds)", 0, 3, 0.05f, "HornLift"), ("Your own horn: from one blast to the next (seconds)", 2, 60, 0.5f, "HornBreath"), ("Your own horn: extra damage to units running away", 0, 8, 0.25f, "HornChase"), ("From one horn to the next (seconds)", 2, 40, 0.5f, "HornRest"), ("Changing his flag: how long it takes (seconds)", 0.2f, 4, 0.1f, "FlagChange"), ("Changing his flag: without a chance to charge for (seconds)", 1, 20, 0.5f, "FlagWait"),
        ("Giving ground: share moving back, at least", 0.1f, 0.9f, 0.05f, "GivingGround"), ("Standing your ground: share moving back, under", 0.05f, 0.9f, 0.05f, "StandingGround"), ("Remembers how you moved for (seconds)", 0.1f, 4, 0.1f, "GroundMemory"), ("The same while the horn is up", 0.03f, 4, 0.03f, "HornMemory"),
        ("Charge: how long (seconds)", 0.1f, 8, 0.1f, "ChargeTime"), ("Charge: speed", 1, 4, 0.1f, "ChargeSpeed"), ("Charge: reload speed", 1, 5, 0.1f, "ChargeReload"), ("Charge: extra damage to units running away", 0, 8, 0.25f, "ChargeChase"), ("Charge: share of damage shrugged off", 0, 1, 0.05f, "ChargeGuard"),
        ("Worn out: how long (seconds)", 0, 10, 0.1f, "WornTime"), ("Worn out: speed", 0.1f, 1, 0.05f, "WornSpeed"), ("Worn out: reload speed", 0.1f, 1, 0.05f, "WornReload"),
    ];
    void AddCaptainEntries(List<TuningEntry> list)
    {
        foreach (var (label, min, max, step, field) in HornFields) { var f = typeof(Tuning).GetField(field)!; list.Add(new("Captains", label, min, max, step, () => (float)f.GetValue(this)!, v => f.SetValue(this, v), (float)f.GetValue(Defaults)!)); }
    }
}

public sealed partial class Unit
{
    /// <summary>Seconds of charge left, and seconds it stays worn out.</summary>
    public float Charge, Worn;
    /// <summary>The horn this unit follows, or null. It stays set when the captain falls, but then nobody blows it.</summary>
    public Horn? Horn;
    public bool IsCaptain => Horn is { } h && h.Captain == Id;
}

/// <summary>One captain's horn and everybody who follows it. It dies with him.</summary>
public sealed partial class Horn
{
    public int Team, Captain, Band; public Flag Flag; public readonly List<Unit> Men = new();
    /// <summary>How long your men have been near; seconds until a raised horn sounds; seconds until it can be raised again.</summary>
    public float Watched, Raise, Rest;
    /// <summary>How often it was blown.</summary>
    public int Blown;
    /// <summary>Which share of your men near him is giving ground, as he sees it now.</summary>
    public float Giving;
    /// <summary>How much of the last second or so each of them, by number, spent moving away from his men, 0 to 1. Every captain keeps that for himself: whoever leaves one of them may be walking straight at another.</summary>
    public readonly Dictionary<int, float> Gave = new();
    public bool Raised => Raise > 0;
}

/// <summary>What a flag means, in words for the player.</summary>
public static class Flags
{
    public static string Name(Flag f) => f switch { Flag.Hound => "Hound", Flag.Ram => "Ram", Flag.Own => "Horn", _ => "No flag" };
    /// <summary>The whole of it in one sentence: "Hound: charges when you give ground." A captain of your own waits for the enemy instead.</summary>
    public static string Says(Flag f, bool ours = false) => f switch { Flag.Hound => $"Hound: charges when {(ours ? "they" : "you")} give ground.", Flag.Ram => $"Ram: charges when {(ours ? "they stand their" : "you stand your")} ground.", Flag.Own => ours ? "Your captain: charges when you tell him to." : "Horn: charges when his package tells him to.", _ => "" };
}

public sealed partial class World
{
    public readonly List<Horn> Horns = new();

    void GiveHorn(Squad s, List<int> ids)
    {
        if (s.Captain == Flag.None && s.Band == 0) return;
        var h = s.Band == 0 ? null : Horns.Find(x => x.Team == s.Team && x.Band == s.Band); if (h == null) Horns.Add(h = new() { Team = s.Team, Band = s.Band });
        foreach (int id in ids) if (Get(id) is { } u) { u.Horn = h; h.Men.Add(u); }
        if (s.Captain == Flag.None || h.Captain != 0) return;
        int last = s.Count % s.PerRow == 0 ? Math.Min(s.PerRow, s.Count) : s.Count % s.PerRow; h.Flag = s.Captain; h.Turns = s.Turns && s.Captain is Flag.Hound or Flag.Ram; h.Captain = ids[^((last + 1) / 2)];
    }

    void StepCaptains()
    {
        if (Horns.Count == 0) return;
        foreach (var u in Units) if (u.Charge > 0) { if ((u.Charge -= Dt) <= 0) { u.Charge = 0; u.Worn = T.WornTime; } } else if (u.Worn > 0) u.Worn = MathF.Max(0, u.Worn - Dt);
        foreach (var h in Horns)
        {
            h.Men.RemoveAll(m => Get(m.Id) == null); if (h.Rest > 0) h.Rest -= Dt; if (h.Flag == Flag.None || Get(h.Captain) is not { } c) { h.Raise = 0; continue; }
            if (h.Flag == Flag.Own) { StepOwnHorn(h, c); continue; }
            var (near, giving) = Ground(h); h.Giving = giving; if (h.Turns && ChangesFlag(h, c)) continue;
            // A hook takes the horn out of his hands, as it does for a captain of your own.
            if (c.Caught) { if (h.Raised) { h.Raise = h.Watched = 0; Events.Add(new(EvKind.HornLowered, c.Pos, c.Pos, c.Id, (int)h.Flag, giving)); } continue; }
            // He stops to blow it, so there is a moment to pick him out.
            if (h.Raised)
            {
                c.MoveTo = null; c.Fire = null; if ((h.Raise -= Dt) > 0) continue; h.Raise = 0; h.Watched = 0;
                // He looks once more before he blows. Whoever changed their stance in time has called the charge off.
                if (near > 0 && (h.Flag == Flag.Hound ? giving < T.StandingGround : giving >= T.GivingGround)) Events.Add(new(EvKind.HornLowered, c.Pos, c.Pos, c.Id, (int)h.Flag, giving)); else Sound(h, c); continue;
            }
            if (near == 0) { h.Watched = MathF.Max(0, h.Watched - Dt); continue; }
            h.Watched += Dt; if (h.Watched < T.HornPatience || h.Rest > 0) continue;
            if (h.Flag == Flag.Hound ? giving < T.GivingGround : giving >= T.StandingGround) { h.Idle += Dt; continue; }
            h.Raise = MathF.Max(Dt, T.HornRaise); Events.Add(new(EvKind.HornRaised, c.Pos, c.Pos, c.Id, (int)h.Flag, h.Raise));
        }
    }

    /// <summary>How many of the other side are near a captain's men, and which share of them has been moving away.</summary>
    (int Near, float Giving) Ground(Horn h)
    {
        float giving = 0; int near = 0;
        foreach (var u in Units)
        {
            if (u.Team == h.Team || !u.Kind.IsSoldier()) continue; Unit? m = null; float bd = T.HornReach; foreach (var x in h.Men) { float g = Gap(u, x); if (g <= bd) { bd = g; m = x; } }
            if (m == null) continue; bool back = u.Vel.LengthSquared() > .5f && Vector2.Dot(Dir(u.Vel), Dir(u.Pos - m.Pos)) > .3f;
            float gave = h.Gave.GetValueOrDefault(u.Id); gave += ((back ? 1 : 0) - gave) * MathF.Min(1, Dt / MathF.Max(Dt, h.Raised ? T.HornMemory : T.GroundMemory)); h.Gave[u.Id] = gave; giving += gave; near++;
        }
        return (near, near == 0 ? 0 : giving / near);
    }

    void Sound(Horn h, Unit c)
    {
        h.Blown++; h.Spent = true; h.Idle = 0; h.Rest = h.Flag == Flag.Own ? T.HornBreath : T.HornRest; Events.Add(new(EvKind.HornBlown, c.Pos, c.Pos, c.Id, (int)h.Flag, T.ChargeTime));
        foreach (var m in h.Men) { m.Charge = T.ChargeTime; m.Worn = 0; }
    }

    /// <summary>Keeps one side's horns down for the next step. For working out what a charge was worth.</summary>
    public void Hush(int team) { foreach (var h in Horns) if (h.Team == team) { h.Raise = 0; h.Rest = MathF.Max(h.Rest, .5f); } }

    float Vigour(Unit u) => u.Charge > 0 ? T.ChargeSpeed : u.Worn > 0 ? T.WornSpeed : 1;
    float Hands(Unit u) => u.Charge > 0 ? T.ChargeReload : u.Worn > 0 ? T.WornReload : 1;
    /// <summary>Swings without breaking stride: runners always, anyone else with a blade while charging.</summary>
    static bool OnTheRun(Unit u) => u.S.HitsOnTheRun || (u.Charge > 0 && u.S.Range < 2);
    /// <summary>How much harder one unit hits another that is running from it. Runners always punish running, and so does anyone who is charging.</summary>
    float Fury(Unit u, Unit t) { float more = u.S.ChaseBonus + (u.Charge <= 0 ? 0 : u.Horn?.Flag == Flag.Own ? T.HornChase : T.ChargeChase); return more > 0 && Fleeing(t, u) ? 1 + more : 1; }

    // A rule sees a charge once it has begun. A raised horn is for people: it only goes up against the wrong stance, so "do the opposite when it goes up" would call off every charge under either flag.
    bool HoldsHorns(Unit u, Condition c, Unit? t)
    {
        if (c.Kind == Cond.TargetWorn) return t != null && OffGuard(t) > 0;
        if (c.Kind == Cond.EnemyCharging) foreach (var e in _seen[u.Team]) if (e is { Alive: true, Charge: > 0 } && Gap(u, e) <= c.Value) return true; return false;
    }
    string NowHorns(Unit u, Condition c, Unit? t)
    {
        if (c.Kind == Cond.TargetWorn) return t == null ? "it has no target" : OffGuard(t) > 0 ? $"for {MathF.Max(.1f, OffGuard(t)):0.0} more seconds" : "it's ready for a fight";
        Unit? near = null; float bd = float.MaxValue; foreach (var e in _seen[u.Team]) if (e is { Alive: true, Charge: > 0 } && Gap(u, e) < bd) { bd = Gap(u, e); near = e; } return near == null ? "nobody is charging" : $"the nearest is {D(bd)} away";
    }
}

public static partial class Packages
{
    /// <summary>The opposite of Kite, for enemies who are waiting for you to back off.</summary>
    public static Package HoldTheLine() => new()
    {
        Name = "Hold the line", Note = "All shoot the weakest, shuffle apart between shots, and never give ground.",
        Attack = { R(Act.AimWeakest), V(Act.Chase, 1.5f, C(Cond.Reloading)), V(Act.Spread, 2, C(Cond.Reloading)), R(Act.Shoot) },
        AloneWithin = 6,
    };
}

// ---------------------------------------------------------------- what the screen needs to know

public partial struct UnitFrame
{
    /// <summary>The flag this unit follows while its captain lives. For people to read: rules never see it.</summary>
    public Flag Flag;
    /// <summary>He is the captain, who carries the flag and the horn.</summary>
    public bool Captain;
    /// <summary>The captain this unit follows while he lives, by id, or 0.</summary>
    public int Leader;
    /// <summary>The horn of this unit's squad is up. It runs from just above 0 to 1, when the charge starts, and is 0 when no horn is up.</summary>
    public float Horn;
    /// <summary>Seconds of the charge left, and seconds it stays worn out after one. Zero when it isn't.</summary>
    public float Charging, WornOut;
    /// <summary>Seconds until its own captain can blow again.</summary>
    public float HornRest;
    /// <summary>The captain is changing his flag: from just above 0 to 1, when the other one is up. The flag itself changes halfway. 0 when he isn't.</summary>
    public float Turning;
    internal void FillHorn(Unit u, World w)
    {
        Charging = u.Charge; WornOut = World.OffGuard(u); if (u.Horn is not { } h || w.Get(h.Captain) == null) return;
        Flag = h.Flag; Leader = h.Captain; Captain = h.Captain == u.Id; HornRest = MathF.Max(0, h.Rest); Turning = h.Turning > 0 ? 1 - Share(h.Turning, w.T.FlagChange) * .99f : 0; Horn = h.Raised ? 1 - Share(h.Raise, h.Flag == Flag.Own ? w.T.HornLift : w.T.HornRaise) * .99f : 0;
    }
}

/// <summary>One living captain and the state of his horn.</summary>
public struct HornFrame
{
    public int Captain, Team; public Flag Flag; public Vector2 Pos;
    /// <summary>Seconds until the charge while the horn is up, seconds of the charge left, and seconds until he can raise the horn again. Zero when there is nothing to wait for.</summary>
    public float Raise, Charge, Rest; /// <summary>Seconds until the other flag is up while he is changing it, or 0.</summary>
    public float Turning;
    /// <summary>How many seconds the charge has lasted so far.</summary>
    public float Charged;
    /// <summary>How long he has been watching the men near him, from 0 to 1, when he has seen enough to judge them.</summary>
    public float Watched;
}

public sealed partial class Frame
{
    public HornFrame[] Horns = [];
    void AddHorns(World w)
    {
        if (w.Horns.Count == 0) return; var all = new List<HornFrame>();
        foreach (var h in w.Horns) if (w.Get(h.Captain) is { } c) all.Add(new() { Captain = c.Id, Team = h.Team, Flag = h.Flag, Pos = c.Pos, Raise = MathF.Max(0, h.Raise), Charge = c.Charge, Charged = c.Charge > 0 ? w.T.ChargeTime - c.Charge : 0, Rest = MathF.Max(0, h.Rest), Turning = h.Turning, Watched = Math.Clamp(h.Watched / MathF.Max(World.Dt, w.T.HornPatience), 0, 1) });
        Horns = all.ToArray();
    }
}
