using System.Numerics;
namespace Macrocraft.Sim;

// The four units that do something other than hit: keg, harpooner, medic and jammer.
// World.cs and Brain.cs only call in here; everything the units do is in this file.

public sealed partial class UnitStats
{
    /// <summary>How far the ability reaches: a hook's rope, a medic's beam, a jammer's field.</summary>
    public float Reach;
    /// <summary>Seconds between uses.</summary>
    public float Rest;
    /// <summary>Seconds it takes to get going: aiming a hook, lighting a fuse, raising a field.</summary>
    public float Prepare;
}

public sealed partial class Tuning
{
    public float HookSpeed = 17f, HookWidth = 0.3f, HookDamage = 15f, HookDrag = 13f, HookDaze = 1f, FeintRest = 0.8f;
    /// <summary>How close to where it was sent a keg gets before its package takes over.</summary>
    public float KegTakeover = 6f;
    public float MendSlow = 2f, MendFast = 28f, MendWarmUp = 2.5f, FieldWalk = 0.8f;
    /// <summary>How much health a medic's bandages are good for, and how much of that comes back each second while it isn't mending. Without an end to them, two medics keep the last man on his feet for ever.</summary>
    public float MendSupply = 400f, MendRefill = 2f;

    void AddAbilityUnits()
    {
        Units[(int)UnitKind.Keg] = new() { Name = "Keg", BuildTime = 7, Hp = 40, Speed = 3.9f, Radius = 0.42f, Range = 0.2f, Damage = 40, Splash = 2.1f, Windup = 0.05f, Backswing = 0.1f, Cooldown = 1f, Threat = 5, Cost = 45, Prepare = 0.3f };
        Units[(int)UnitKind.Harpooner] = new() { Name = "Harpooner", BuildTime = 14, Hp = 110, Speed = 2.8f, Radius = 0.48f, Range = 0.5f, Damage = 12, Windup = 0.2f, Backswing = 0.3f, Cooldown = 1.1f, Threat = 4, Cost = 90, Reach = 8f, Rest = 5f, Prepare = 0.45f };
        Units[(int)UnitKind.Medic] = new() { Name = "Medic", BuildTime = 12, Hp = 60, Speed = 3.2f, Radius = 0.38f, Range = 3f, Damage = 0, Cooldown = 1f, Threat = 1, Cost = 75, Reach = 5f };
        Units[(int)UnitKind.Jammer] = new() { Name = "Jammer", BuildTime = 14, Hp = 55, Speed = 3.3f, Radius = 0.48f, Range = 3f, Damage = 0, Cooldown = 1f, Threat = 4, Cost = 100, Reach = 10f, Prepare = 0.8f };
    }

    void AddAbilityEntries(List<TuningEntry> list)
    {
        void S(UnitKind k, string label, float min, float max, float step, string field) { var f = typeof(UnitStats).GetField(field)!; var s = Units[(int)k]; list.Add(new(s.Name, label, min, max, step, () => (float)f.GetValue(s)!, v => f.SetValue(s, v), (float)f.GetValue(Defaults.Units[(int)k])!)); }
        void G(UnitKind k, string label, float min, float max, float step, string field) { var f = typeof(Tuning).GetField(field)!; list.Add(new(Units[(int)k].Name, label, min, max, step, () => (float)f.GetValue(this)!, v => f.SetValue(this, v), (float)f.GetValue(Defaults)!)); }
        S(UnitKind.Keg, "Fuse (seconds)", 0, 2, 0.05f, "Prepare"); G(UnitKind.Keg, "Sent: package takes over within", 0, 15, 0.5f, "KegTakeover");
        S(UnitKind.Harpooner, "Rope length", 2, 14, 0.25f, "Reach"); S(UnitKind.Harpooner, "Hook reload", 1, 20, 0.5f, "Rest"); S(UnitKind.Harpooner, "Hook aim time", 0.1f, 2, 0.05f, "Prepare");
        G(UnitKind.Harpooner, "Hook flight speed", 5, 40, 1, "HookSpeed"); G(UnitKind.Harpooner, "Hook width", 0.1f, 1.5f, 0.05f, "HookWidth"); G(UnitKind.Harpooner, "Hook damage", 0, 60, 1, "HookDamage"); G(UnitKind.Harpooner, "Drag speed", 4, 30, 1, "HookDrag"); G(UnitKind.Harpooner, "Daze after a hook (seconds)", 0, 3, 0.05f, "HookDaze"); G(UnitKind.Harpooner, "Rest after a fake throw", 0, 7, 0.1f, "FeintRest");
        S(UnitKind.Medic, "Beam length", 1, 10, 0.25f, "Reach"); G(UnitKind.Medic, "Mending when it starts (per second)", 0, 30, 0.5f, "MendSlow"); G(UnitKind.Medic, "Mending at its best (per second)", 0, 60, 0.5f, "MendFast"); G(UnitKind.Medic, "Seconds on one friend to reach its best", 0.1f, 8, 0.1f, "MendWarmUp"); G(UnitKind.Medic, "Bandages, enough to mend this much health", 50, 2000, 10, "MendSupply"); G(UnitKind.Medic, "Bandages that come back per second", 0, 20, 0.5f, "MendRefill");
        S(UnitKind.Jammer, "Field size", 1, 14, 0.25f, "Reach"); S(UnitKind.Jammer, "Seconds to raise the field", 0.1f, 4, 0.1f, "Prepare"); G(UnitKind.Jammer, "Walking speed with the field up", 0, 1, 0.05f, "FieldWalk");
    }
}

public sealed partial class Unit
{
    /// <summary>Seconds until the ability can be used again.</summary>
    public float AbilityLeft;
    /// <summary>Its package is switched off by a jammer.</summary>
    public bool Jammed;
    // Harpooner and whoever it caught.
    public float HookAim, Dazed, DragFor; public Vector2 HookDir; public Hook? Rope; public int HookedBy;
    // Keg.
    public float Fuse; public bool Blown;
    // Medic: who it is mending, for how long, and whether the beam is on right now.
    public int MendId; public float MendFor; public bool Mending;
    /// <summary>The health it has given out of its supply, and whether the bandages are used up. Then it has to wait until it has a few again.</summary>
    public float Used; public bool Out;
    // Jammer: whether it wants the field up, and how far up it is.
    public bool FieldWanted; public float Field;
    /// <summary>Busy with a hook, or caught by one: neither orders nor rules move it.</summary>
    public bool Helpless => HookAim > 0 || Rope != null || Caught;
    /// <summary>On somebody else's hook, or still dazed by it.</summary>
    public bool Caught => HookedBy != 0 || Dazed > 0;
}

public sealed class Hook { public int Team, From, Caught; public Vector2 Start, Pos, Dir; public float Left; }

public sealed partial class World
{
    public readonly List<Hook> Hooks = new();

    /// <summary>A side with only these left cannot win, so it has lost.</summary>
    internal static bool CannotWin(UnitKind k) => k is UnitKind.Decoy or UnitKind.Medic or UnitKind.Jammer;

    // ---------------------------------------------------------------- orders by hand

    void UseAbility(List<Unit> us, Command c)
    {
        // One press throws one hook or sends one keg, from whoever is best placed, so a squad does not spend them all at once.
        Unit? Nearest(Func<Unit, bool> can) { Unit? best = null; foreach (var u in us) if (can(u) && (best == null || Vector2.DistanceSquared(u.Pos, c.Point) < Vector2.DistanceSquared(best.Pos, c.Point))) best = u; return best; }
        if (Nearest(HornReady) is { } caller) { CallHorn(caller); return; }
        if (Nearest(u => u.Kind == UnitKind.Harpooner && u.AbilityLeft <= 0 && !u.Helpless) is { } thrower && c.Point != thrower.Pos) AimHook(thrower, c.Point);
        // A keg that is already on its way, to a spot or at the enemy, is only turned round when no other is left.
        if ((Nearest(u => u.Kind == UnitKind.Keg && u.Fuse <= 0 && !OnItsWay(u.Order.Kind)) ?? Nearest(u => u.Kind == UnitKind.Keg && u.Fuse <= 0)) is { } keg)
        {
            keg.Queue.Clear(); keg.Phase = Phase.Ready; Ordered(keg, OrderKind.Ability); if (Vector2.DistanceSquared(keg.Pos, c.Point) < 0.25f) Light(keg);
            keg.Order = new() { Kind = OrderKind.Ability, Group = _nextGroup++, Spot = c.Point, Point = Map.PushOut(c.Point, keg.S.Radius), Target = Get(c.Target) is { } foe && foe.Team != keg.Team ? foe.Id : 0 };
        }
        foreach (var u in us) switch (u.Kind)
        {
            case UnitKind.Jammer: u.Queue.Clear(); u.Order = default; u.FieldWanted = !u.FieldWanted; Ordered(u, c.Kind); break;
            case UnitKind.Medic: if (Get(c.Target) is { } f && f.Team == u.Team && f != u) { u.Queue.Clear(); u.Order = new() { Kind = OrderKind.Ability, Target = f.Id }; Ordered(u, c.Kind); } break;
        }
    }

    /// <summary>For a keg: sent somewhere, or told to attack. Those are spent as far as the next press is concerned.</summary>
    public static bool OnItsWay(OrderKind k) => k is OrderKind.Ability or OrderKind.Attack or OrderKind.AttackUnit;

    /// <summary>A new order calls off a throw that is still being aimed. Seeing a throw that never comes is what a fake is.</summary>
    void CallOff(Unit u) { if (u.HookAim > 0) { u.HookAim = 0; u.AbilityLeft = T.FeintRest; } }

    void AimHook(Unit u, Vector2 at) { u.HookAim = MathF.Max(Dt, u.S.Prepare); u.HookDir = Dir(at - u.Pos); u.Phase = Phase.Ready; u.MoveTo = null; Events.Add(new(EvKind.HookAimed, u.Pos, at, u.Id, 0, u.S.Reach)); }
    /// <summary>A keg that was sent goes off at the first enemy it touches, or once it is there and somebody is near enough to be hurt. Until then it waits.</summary>
    void Roll(Unit u)
    {
        if (Get(u.Order.Target) is { } prey && Sees(u, prey)) u.Order.Point = prey.Pos;
        if (PickDefault(u, u.S.Range, true) is { } by) { u.Target = by.Id; u.Fire = by; return; }
        float d = Vector2.Distance(u.Pos, u.Order.Point);
        // The person says how many, when and where. The last few steps, whom to pick in the crowd and when to go off, are the package's.
        if (d < T.KegTakeover && !u.Jammed && u.Package is { Attack.Count: > 0 } && NearestSeen(u, T.KegTakeover) != null) { u.Order.Kind = OrderKind.Attack; u.MoveTo = u.Order.Point; return; }
        if (d >= 0.35f && !Settled(u, d)) u.MoveTo = u.Order.Point; else if (NearestSeen(u, u.S.Splash * 0.85f) != null) Light(u);
    }
    void Light(Unit u) { if (u.Fuse <= 0) { u.Fuse = MathF.Max(Dt, u.S.Prepare); Events.Add(new(EvKind.FuseLit, u.Pos, u.Pos, u.Id, 0, u.Fuse)); } }

    // ---------------------------------------------------------------- every tick

    void StepAbilities()
    {
        if (Hooks.Count > 0)
        {
            // Every hook flies before any of them catches, so in a duel whoever is listed first gains nothing.
            var landed = new List<(Hook Hook, Unit Hit)>(); foreach (var h in Hooks.ToArray()) if (Fly(h) is { } hit) landed.Add((h, hit));
            foreach (var (h, hit) in landed) Catch(h, hit, landed);
        }
        foreach (var u in Units)
        {
            if (u.AbilityLeft > 0) u.AbilityLeft -= Dt; if (u.Dazed > 0) u.Dazed -= Dt;
            if (u.HookAim > 0) { u.MoveTo = null; Turn(u, u.HookDir); if ((u.HookAim -= Dt) <= 0) Throw(u); }
            if (u.HookedBy != 0) Drag(u);
            if (u.Fuse > 0 && u.Alive && (u.Fuse -= Dt) <= 0) Blow(u);
            if (u.Kind == UnitKind.Medic) StepMend(u); else if (u.Kind == UnitKind.Jammer) StepField(u);
        }
        bool field = false; foreach (var u in Units) { u.Jammed = false; field |= u.Field >= 1; } if (!field) return;
        foreach (var u in Units)
        {
            if (u.Package == null || u.Kind == UnitKind.Jammer) continue;
            foreach (var j in Units) if (j.Field >= 1 && j.Alive && Vector2.DistanceSquared(j.Pos, u.Pos) <= j.S.Reach * j.S.Reach) { u.Jammed = true; break; }
        }
    }
    static void Turn(Unit u, Vector2 dir) => u.Facing = MathF.Atan2(dir.Y, dir.X);

    void Throw(Unit u)
    {
        u.HookAim = 0; u.AbilityLeft = u.S.Rest; u.Rope = new() { Team = u.Team, From = u.Id, Start = u.Pos, Pos = u.Pos, Dir = u.HookDir, Left = u.S.Reach + u.S.Radius };
        Hooks.Add(u.Rope); Events.Add(new(EvKind.HookThrown, u.Pos, u.Pos + u.HookDir * u.S.Reach, u.Id, 0, 0));
    }

    /// <summary>Moves a hook along and says whom it reached.</summary>
    Unit? Fly(Hook h)
    {
        var from = Get(h.From); if (from == null) { Hooks.Remove(h); return null; }
        if (h.Caught != 0) { if (Get(h.Caught) is { } c && c.HookedBy == h.From) h.Pos = c.Pos; else { Hooks.Remove(h); from.Rope = null; } return null; }
        float step = MathF.Min(T.HookSpeed * Dt, h.Left); Unit? hit = null; float best = float.MaxValue;
        foreach (var e in Units)
        {
            if (e.Team == h.Team || !e.Alive) continue; var r = e.Pos - h.Pos; float along = Vector2.Dot(r, h.Dir), reach = e.S.Radius + T.HookWidth;
            if (MathF.Abs(r.X * h.Dir.Y - r.Y * h.Dir.X) > reach || along < 0 || along - e.S.Radius > step || along >= best) continue; best = along; hit = e;
        }
        var next = h.Pos + h.Dir * step; bool wall = Map.Walls.Length > 0 && !Map.Clear(h.Pos, next, 0); h.Left -= step; h.Pos = next;
        if (hit != null && !wall) return hit;
        if (wall || h.Left <= 0) { Events.Add(new(EvKind.HookMissed, h.Pos, h.Start, h.From, 0, 0)); Hooks.Remove(h); from.Rope = null; }
        return null;
    }

    void Catch(Hook h, Unit hit, List<(Hook Hook, Unit Hit)> landed)
    {
        var from = GetAny(h.From)!; void End() { Hooks.Remove(h); from.Rope = null; }
        // A raised shield turns the hook aside.
        if (hit.S.FrontBlock > 0 && Shielded(hit, h.Start)) { Events.Add(new(EvKind.Blocked, hit.Pos, h.Start, hit.Id, h.From, 0)); End(); return; }
        Hurt(hit, from, T.HookDamage, false); Events.Add(new(EvKind.Hooked, hit.Pos, from.Pos, hit.Id, from.Id, 0));
        if (hit.S.Building) { End(); return; }
        // Being caught drops the victim's own rope, unless that caught someone at the very same moment. Then the two pull each other in.
        CallOff(hit); if (hit.Rope != null && !landed.Exists(l => l.Hook == hit.Rope)) { Hooks.Remove(hit.Rope); hit.Rope = null; }
        h.Caught = hit.Id; h.Pos = hit.Pos; hit.HookedBy = h.From; hit.DragFor = 0; hit.Phase = Phase.Ready; hit.MoveTo = null; hit.Fire = null; hit.Shell = null; hit.Incoming.Clear();
    }

    void Drag(Unit u)
    {
        var by = Get(u.HookedBy); u.MoveTo = null; u.Fire = null; u.DragFor += Dt;
        if (by == null || Gap(u, by) <= 0.15f || u.DragFor > 1.5f) { u.HookedBy = 0; u.Dazed = T.HookDaze; if (by != null) by.Rope = null; Hooks.RemoveAll(h => h.Caught == u.Id); return; }
        u.Pos += Dir(by.Pos - u.Pos) * MathF.Min(T.HookDrag * Dt, Gap(u, by));
    }

    void Blow(Unit k)
    {
        if (k.Blown) return; k.Blown = true; k.Hp = 0; Events.Add(new(EvKind.Blast, k.Pos, k.Pos, k.Id, k.Team, k.S.Splash));
        // It hurts friends as much as enemies, so where it goes off matters to both sides.
        foreach (var u in Units)
        {
            if (u == k || !u.Alive) continue; float d = Vector2.Distance(u.Pos, k.Pos) - u.S.Radius * 0.5f;
            if (d <= k.S.Splash) Hurt(u, u.Team == k.Team ? null : k, k.S.Damage * (d <= k.S.Splash * 0.55f ? 1 : 0.5f), false);
        }
    }
    /// <summary>A keg that is shot goes off where it stands, and may set off the next one.</summary>
    void BlowDeadKegs() { for (bool more = true; more;) { more = false; for (int i = 0; i < Units.Count; i++) if (Units[i] is { Kind: UnitKind.Keg, Alive: false, Blown: false } k) { Blow(k); more = true; } } }

    // ---- medic

    static bool Hurting(Unit f) => f.Alive && f.Hp < f.S.Hp - 0.01f;
    public static bool CanBeMended(UnitKind k) => k != UnitKind.Keg && !k.IsBuilding();
    bool CanMend(Unit u, Unit? f) => !u.Out && f != null && f != u && f.Team == u.Team && CanBeMended(f.Kind) && Hurting(f);

    void StepMend(Unit u)
    {
        // Told by hand to stay with a friend, it warms up the beam before that friend is hurt. No rule does that: it takes seeing who will be hit next.
        var f = Get(u.MendId); bool told = f != null && u.Order.Kind == OrderKind.Ability && u.Order.Target == f.Id && f.Kind != UnitKind.Keg;
        u.Mending = !u.Helpless && !u.Out && (told || CanMend(u, f)) && Gap(u, f!) <= u.S.Reach + 0.2f; if (!u.Mending) { u.MendFor = 0; u.Used = MathF.Max(0, u.Used - T.MendRefill * Dt); if (u.Used <= T.MendSupply * .85f) u.Out = false; return; }
        if (u.MendFor <= 0) Events.Add(new(EvKind.MendStart, u.Pos, f!.Pos, u.Id, f.Id, 0));
        u.MendFor += Dt; float give = MathF.Min(MathF.Min(f!.S.Hp - f.Hp, T.MendSupply - u.Used), Dt * Exact.Between(T.MendSlow, T.MendFast, MathF.Min(1, u.MendFor / MathF.Max(.01f, T.MendWarmUp)))); f.Hp += give; if ((u.Used += give) >= T.MendSupply - .001f) { u.Used = T.MendSupply; u.Out = true; Events.Add(new(EvKind.MendOut, u.Pos, u.Pos, u.Id, 0, 0)); }
        if (u.MoveTo == null) Face(u, f.Pos);
    }
    /// <summary>Points the beam at a friend, walking over if it is out of reach. The beam starts weak on each new friend.</summary>
    bool Mend(Unit u, Unit? f)
    {
        if (!CanMend(u, f)) return false; if (u.MendId != f!.Id) { u.MendId = f.Id; u.MendFor = 0; }
        if (Gap(u, f) > u.S.Reach) u.MoveTo = f.Pos; return true;
    }
    Unit? Patient(Unit u, float within, bool worst, UnitKind? type = null)
    {
        Unit? best = null; float bs = float.MaxValue;
        foreach (var f in Units) { if (!CanMend(u, f) || (type != null && f.Kind != type)) continue; float g = Gap(u, f); if (g > within) continue; float s = worst ? f.HpShare * 100 + g * .01f : g; if (s < bs) { bs = s; best = f; } }
        return best;
    }
    const float MendSearch = 9;

    // ---- jammer

    void StepField(Unit u)
    {
        // It has to stand still while the field goes up. After that it can walk, slowly.
        if (u.HookedBy != 0) u.FieldWanted = false; if (u.FieldWanted && u.Field < 1) u.MoveTo = null;
        if (!u.FieldWanted) { if (u.Field >= 1) Events.Add(new(EvKind.FieldDown, u.Pos, u.Pos, u.Id, 0, u.S.Reach)); u.Field = 0; return; }
        if (u.Field >= 1) return; u.Field += Dt / MathF.Max(Dt, u.S.Prepare); if (u.Field >= 1) { u.Field = 1; Events.Add(new(EvKind.FieldUp, u.Pos, u.Pos, u.Id, 0, u.S.Reach)); }
    }

    float Pace(Unit u) => (u.Field > 0 ? u.S.Speed * T.FieldWalk : u.S.Speed) * Vigour(u);

    // ---------------------------------------------------------------- built-in behaviour, when no rule applies

    /// <summary>What these units do without a package. True when that settles it.</summary>
    bool OwnTrade(Unit u)
    {
        if (u.Kind == UnitKind.Jammer) return u.FieldWanted && u.Order.Kind is OrderKind.Idle or OrderKind.Hold;
        if (u.Kind == UnitKind.Keg && u.Order.Kind == OrderKind.Ability) { Roll(u); return true; }
        if (u.Kind != UnitKind.Medic) return false;
        if (u.Order.Kind == OrderKind.Ability) { var f = Get(u.Order.Target); if (f == null) { Finish(u); return false; } if (u.MendId != f.Id) { u.MendId = f.Id; u.MendFor = 0; } if (Gap(u, f) > u.S.Reach * 0.7f) u.MoveTo = f.Pos; return true; }
        if (u.Order.Kind == OrderKind.Move) return false;
        float look = u.Order.Kind == OrderKind.Hold ? u.S.Reach : u.S.Reach + 3;
        if (Mend(u, Patient(u, look, false))) return true;
        if (u.Order.Kind != OrderKind.Attack || NearestSeen(u, u.S.Sight) == null) return u.Order.Kind != OrderKind.Attack;
        // Going in with an attack, it walks with the fighters and not ahead of them.
        Unit? lead = null; float bd = float.MaxValue; foreach (var o in Units) if (o.Team == u.Team && o.Fights && o.Kind.IsSoldier() && Gap(u, o) < bd) { bd = Gap(u, o); lead = o; }
        if (lead == null) return false; if (bd > 1.2f) u.MoveTo = lead.Pos; return true;
    }

    // ---------------------------------------------------------------- rule pieces

    /// <summary>The hook that would hit this unit if it stayed where it is, being aimed or already flying.</summary>
    bool HookAtMe(Unit u, out Vector2 start, out Vector2 dir)
    {
        float wide = u.S.Radius + T.HookWidth + 0.3f; start = dir = default;
        foreach (var h in Hooks) if (h.Team != u.Team && h.Caught == 0 && InWay(h.Pos, h.Dir, h.Left)) { start = h.Pos; dir = h.Dir; return true; }
        foreach (var e in _seen[u.Team]) if (e.HookAim > 0 && InWay(e.Pos, e.HookDir, e.S.Reach + e.S.Radius)) { start = e.Pos; dir = e.HookDir; return true; }
        return false;
        bool InWay(Vector2 a, Vector2 d, float len) { var r = u.Pos - a; float along = Vector2.Dot(r, d); return along > -0.2f && along < len + wide && MathF.Abs(r.X * d.Y - r.Y * d.X) < wide; }
    }

    int Crowd(int team, Unit t, float within)
    {
        int n = 0; var seen = _seen[team]; foreach (int k in (_deciding ? _foes[team] : _foes[team].Fill(seen)).Near(t.Pos, MathF.Abs(within))) if (seen[k] is var e && e != t && e.Alive && Vector2.DistanceSquared(e.Pos, t.Pos) <= within * within) n++; return n;
    }

    Unit? PickCrowd(Unit u)
    {
        Unit? best = null; float bs = float.MinValue; float size = u.S.Splash > 0 ? u.S.Splash : 2;
        var seen = _seen[u.Team]; for (int i = 0; i < seen.Count; i++) { var e = seen[i]; if (!e.Alive || e.S.Building || TooFar(u, e)) continue; float s = CrowdAt(u.Team, i, size) * 2 - Gap(u, e) * 0.4f + (e.Id == u.Target ? 0.8f : 0); if (s > bs) { bs = s; best = e; } }
        return best;
    }

    bool HoldsMore(Unit u, Condition c, Unit? t)
    {
        float v = c.Value;
        switch (c.Kind)
        {
            case Cond.AbilityReady: return u.AbilityLeft <= 0 && !u.Helpless;
            case Cond.TargetClear:
            {
                if (t == null) return false; var r = t.Pos - u.Pos; float len = r.Length(); var d = Dir(r);
                foreach (var e in _seen[u.Team]) { if (e == t || !e.Alive) continue; var q = e.Pos - u.Pos; float along = Vector2.Dot(q, d); if (along > 0 && along < len && MathF.Abs(q.X * d.Y - q.Y * d.X) < e.S.Radius + T.HookWidth) return false; }
                return Map.Walls.Length == 0 || Map.Clear(u.Pos, t.Pos, 0);
            }
            case Cond.HookComing: return HookAtMe(u, out _, out _);
            case Cond.HooksSpent: { bool any = false; foreach (var e in _seen[u.Team]) if (e.Kind == UnitKind.Harpooner && e.Alive) { any = true; if (e.AbilityLeft <= 0) return false; } return any; }
            case Cond.TargetCrowd: return t != null && Crowd(u.Team, t, c.Within) >= v;
            case Cond.FriendHurt: foreach (var f in Units) if (CanMend(u, f) && f.HpShare * 100 < v && Gap(u, f) <= c.Within) return true; return false;
            case Cond.MendingAbove: return u.Mending && Get(u.MendId) is { } m && m.HpShare * 100 > v;
        }
        return false;
    }

    bool DoMore(Unit u, Rule r, Unit? t)
    {
        switch (r.Do)
        {
            case Act.ThrowHook: case Act.ThrowHookAhead:
            {
                if (u.Kind != UnitKind.Harpooner || t == null || u.AbilityLeft > 0 || u.Helpless || Gap(u, t) > u.S.Reach - 0.3f) return false;
                var at = t.Pos; if (r.Do == Act.ThrowHookAhead) at += t.Vel * (u.S.Prepare + Vector2.Distance(u.Pos, t.Pos) / T.HookSpeed);
                if (Vector2.Distance(u.Pos, at) > u.S.Reach + u.S.Radius + t.S.Radius) return false; // They will be out of reach by then.
                AimHook(u, at); return true;
            }
            case Act.Sidestep:
            {
                if (!HookAtMe(u, out var start, out var dir)) return false; var side = new Vector2(-dir.Y, dir.X); if (Vector2.Dot(u.Pos - start, side) < 0) side = -side;
                if (Map.Blocked(u.Pos + side * 1.2f, u.S.Radius)) side = -side; u.MoveTo = u.Pos + side * 2; return true;
            }
            case Act.LightFuse: if (u.Kind != UnitKind.Keg) return false; Light(u); if (t != null) u.MoveTo = t.Pos; return true;
            case Act.MendWorst: return u.Kind == UnitKind.Medic && Mend(u, Patient(u, MendSearch, true));
            case Act.MendNearest: return u.Kind == UnitKind.Medic && Mend(u, Patient(u, MendSearch, false));
            case Act.MendType: return u.Kind == UnitKind.Medic && Mend(u, Patient(u, MendSearch, true, r.Type));
            case Act.MendSame: return u.Kind == UnitKind.Medic && Mend(u, Get(u.MendId));
            case Act.RaiseField: if (u.Kind != UnitKind.Jammer || u.Field >= 1) return false; u.FieldWanted = true; return true;
            case Act.LowerField: if (u.Kind != UnitKind.Jammer || !u.FieldWanted) return false; u.FieldWanted = false; return true;
            case Act.BlowHorn: return CallHorn(u);
        }
        return false;
    }
}

// ---------------------------------------------------------------- what the screen needs to know

public partial struct UnitFrame
{
    /// <summary>The friend being mended, or zero.</summary>
    public int Mends; /// <summary>A medic's bandages, from 1 for all of them down to 0.</summary>
    public float Bandages; public float Warmth, Field, Reach, AbilityLeft, Rest, HookAim, Fuse; public bool Jammed, Dazed, Thrown; public Vector2 HookDir;
    static float Share(float a, float b) => b <= 0 ? 0 : Math.Clamp(a / b, 0, 1);
    internal void Fill(Unit u, World w)
    {
        Mends = u.Mending ? u.MendId : 0; Warmth = Share(u.MendFor, w.T.MendWarmUp); Field = u.Field; Reach = u.Kind == UnitKind.Keg ? u.S.Splash : u.S.Reach; AbilityLeft = Share(u.AbilityLeft, u.S.Rest); HookDir = u.HookDir; Rest = u.S.Rest; Thrown = u.Rope != null; Bandages = u.Out ? 0 : 1 - Share(u.Used, w.T.MendSupply);
        HookAim = u.HookAim > 0 ? 1 - Share(u.HookAim, u.S.Prepare) * .99f : 0; Fuse = u.Fuse > 0 ? 1 - Share(u.Fuse, u.S.Prepare) * .99f : 0; Jammed = u.Jammed; Dazed = u.HookedBy != 0 || u.Dazed > 0;
    }
}
public struct HookFrame { public int From, Team; public Vector2 Pos; public bool Caught; }
public sealed partial class Frame
{
    public HookFrame[] Hooks = [];
    void AddHooks(World w) { if (w.Hooks.Count > 0) Hooks = w.Hooks.Select(h => new HookFrame { From = h.From, Team = h.Team, Pos = h.Pos, Caught = h.Caught != 0 }).ToArray(); }
}
