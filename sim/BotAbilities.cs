using System.Numerics;
namespace Macrocraft.Sim;

// How the simulated player uses, and avoids, hooks, kegs, fields and medics. Same limits as the rest: it sees late and clicks a little off.
public sealed partial class HumanBot
{
    static bool HasAbility(UnitKind k) => k is UnitKind.Keg or UnitKind.Harpooner or UnitKind.Medic or UnitKind.Jammer;
    int _hookOf = -1; bool _hookSeen; readonly Dictionary<int, int> _claimed = new();

    Want? Ability(Squad q, float near)
    {
        if (!_p.Abilities || _w.Tick < q.UseAt) return null; if (OwnHorn(q) is { } blow) return blow;
        if (!HasAbility(q.Kind) || (q.Pkg >= 0 && !(q.Kind == UnitKind.Keg && _p.Ration))) return null; var s = Stats(q.Kind); var ids = Ids(q);
        switch (q.Kind)
        {
            case UnitKind.Harpooner:
            {
                Sight pick = default; float bs = float.MinValue; Vector2 from = default;
                foreach (var u in q.Us) if (u.Rest <= 0) foreach (var f in _v.Foes)
                {
                    var a = Now(u); var r = Now(f) - a; float d = r.Length(); if (d > s.Reach - .5f || d < 2 || f.Kind.IsBuilding() || f.Kind is UnitKind.Keg or UnitKind.Decoy || _claimed.GetValueOrDefault(f.Id) > _w.Tick) continue; var dir = r / d; bool clear = true;
                    foreach (var o in _v.Foes) { if (o.Id == f.Id) continue; var x = Now(o) - a; float along = Vector2.Dot(x, dir); if (along > 0 && along < d && MathF.Abs(x.X * dir.Y - x.Y * dir.X) < .9f) { clear = false; break; } }
                    if (!clear || Stats(f.Kind).FrontBlock > 0) continue; float v = Stats(f.Kind).Cost / Stats(f.Kind).Hp * 10 - f.Vel.Length() * .5f - d * .1f; if (v > bs) { bs = v; pick = f; from = a; }
                }
                if (bs == float.MinValue) return null; var at = Now(pick) + pick.Vel * (s.Prepare + Vector2.Distance(from, Now(pick)) / _w.T.HookSpeed);
                // One hook for each enemy, as fast as the hand goes. Nothing else until they have flown: another order would call them off.
                int who = pick.Id; return new(3.4f, new(0, OrderKind.Ability, ids, Slip(at)), n => { _claimed[who] = n + Ticks(1.5f); q.Throwing = n + Ticks(s.Prepare + .05f); q.Attacking = false; q.UseAt = n + Ticks(.15f); q.NextAt = Math.Max(q.NextAt, n + Ticks(s.Prepare + .1f)); });
            }
            case UnitKind.Keg:
            {
                if (_p.Ration) return SendOne(q, ids);
                // Points at a keg itself, once enough of them are round it.
                foreach (var u in q.Us) { int n = 0; foreach (var f in _v.Foes) if (Vector2.Distance(Now(f), Now(u)) < s.Splash * .8f) n++; if (n >= 3) return new(3.8f, new(0, OrderKind.Ability, [u.Id], Now(u)), t => q.UseAt = t + Ticks(.4f)); }
                return null;
            }
            case UnitKind.Medic:
            {
                // Onto whoever will fall soonest, going by how many enemies are on them. Before the lines meet, onto the friend in front.
                Sight best = default, now = default; float least = float.MaxValue, left = float.MaxValue;
                foreach (var m in _v.Mine)
                {
                    if (!m.Kind.IsSoldier() || m.Kind is UnitKind.Medic or UnitKind.Keg) continue; float hit = 0, close = float.MaxValue;
                    foreach (var f in _v.Foes) { var o = Stats(f.Kind); float gap = Vector2.Distance(Now(f), Now(m)) - o.Radius - Stats(m.Kind).Radius; close = MathF.Min(close, gap); if (gap < o.Range + .4f) hit += o.Damage / MathF.Max(.3f, o.Cooldown); }
                    float v = hit > 0 ? m.Hp / hit : 60 + MathF.Min(close, 60) + m.Share * 20; if (v < least) { least = v; best = m; } if (m.Id == q.Target) { left = v; now = m; }
                }
                if (best.Id == 0 || best.Id == now.Id || (now.Id != 0 && least > left * .55f)) return null; int id = best.Id;
                return new(3.1f, new(0, OrderKind.Ability, ids, Now(best), id), n => { q.Target = id; q.UseAt = n + Ticks(1.5f); });
            }
            case UnitKind.Jammer: return near < s.Reach && !q.Us.Exists(u => u.FieldUp) ? new(3.3f, new(0, OrderKind.Ability, ids), n => { q.UseAt = n + Ticks(3); q.NextAt = Math.Max(q.NextAt, n + Ticks(s.Prepare + .1f)); }) : null;
        }
        return null;
    }

    /// <summary>Units that live by their ability: medics stay with their friend, and harpooners fight whoever was pulled in instead of chasing.</summary>
    bool OwnWay(Squad q, bool contact, in Sight nearest, out Want? way)
    {
        way = null; if (!_p.Abilities) return false;
        // Kegs that are being rationed wait where they are, for as long as there is somebody to wait beside.
        if (q.Kind == UnitKind.Keg && _p.Ration && Company() is not null) { if (q.Target != -1) way = new(2.6f, new(0, OrderKind.Hold, Ids(q)), n => { q.Target = -1; q.Attacking = false; q.NextAt = n + Ticks(.5f); }); return true; }
        if (q.Pkg >= 0) return false;
        if (q.Kind == UnitKind.Medic) { foreach (var m in _v.Mine) if (m.Id == q.Target) return true; return false; }
        if (q.Kind != UnitKind.Harpooner || !contact) return false;
        if (!q.Attacking || Idle(q)) way = Strike(q, 2.4f, nearest, false, n => q.NextAt = n + Ticks(.8f)); return true;
    }

    /// <summary>The middle of the biggest squad that is not kegs, or null when only kegs are left.</summary>
    Vector2? Company() { Squad? most = null; foreach (var o in _squads.Values) if (o.Kind != UnitKind.Keg && o.Kind.IsSoldier() && Stats(o.Kind).Damage > 0 && o.Us.Count > (most?.Us.Count ?? 0)) most = o; return most?.Mid; }

    /// <summary>One keg into the middle of a crowd that has come close, and a look at what it did before the next. The rest wait.</summary>
    Want? SendOne(Squad q, int[] ids)
    {
        var home = Company() ?? q.Mid; Vector2 sum = default; int n = 0, all = 0; foreach (var f in _v.Foes) { if (!f.Kind.IsSoldier()) continue; all++; if (Vector2.Distance(Now(f), home) < 10) { sum += Now(f); n++; } }
        if (n == 0 || n < Math.Min(3, all)) return null; sum /= n; Sight on = default; float bd = float.MaxValue; foreach (var f in _v.Foes) if (f.Kind.IsSoldier() && Vector2.Distance(Now(f), sum) is var d && d < bd) { bd = d; on = f; }
        return new(3.8f, new(0, OrderKind.Ability, ids, Now(on), on.Id), t => { q.UseAt = t + Around(.8f); q.Target = -1; });
    }

    /// <summary>Their own captain's horn. Not while the enemy's is up or his men are charging; at once when those are worn out; otherwise when enough of the squad is right on somebody who can be hurt.</summary>
    Want? OwnHorn(Squad q)
    {
        bool ready = false; foreach (var u in q.Us) ready |= u.HornReady; if (!ready) return null; int close = 0; bool worn = false;
        int crowd = 0; foreach (var f in _v.Foes) { if (f.HornUp || f.Charging) return null; if (f.Kind.IsSoldier() && f.Kind != UnitKind.Decoy && Vector2.Distance(Now(f), q.Mid) < 8) crowd++; } if (crowd < _p.HornCount) return null;
        foreach (var u in q.Us)
        {
            bool on = false; foreach (var f in _v.Foes)
            {
                if (!f.Kind.IsSoldier() || f.Kind is UnitKind.Decoy or UnitKind.Keg) continue; float g = Vector2.Distance(Now(u), Now(f)) - Stats(q.Kind).Radius - Stats(f.Kind).Radius; if (f.Worn && g < 5) worn = true;
                if (g < _p.HornNear && (Stats(f.Kind).FrontBlock <= 0 || Vector2.Dot(f.Looks, Dir(Now(u) - Now(f))) < .2f)) on = true;
            }
            if (on) close++;
        }
        return worn || close * 5 >= q.Us.Count * 2 ? new(4.4f, new(0, OrderKind.Ability, Ids(q), q.Mid), t => q.UseAt = t + Ticks(1)) : null;
    }

    /// <summary>A squad whose package has been switched off is told by hand to kill the jammer.</summary>
    Want? Unjam(Squad q)
    {
        if (!_p.Abilities || q.Pkg < 0 || _w.Tick < q.UseAt || q.Us.Count(u => u.Jammed) * 2 < q.Us.Count) return null;
        foreach (var f in _v.Foes) if (f.Kind == UnitKind.Jammer && Vector2.Distance(Now(f), q.Mid) < 16) return new(4.2f, new(0, OrderKind.AttackUnit, Ids(q), Now(f), f.Id), n => { q.UseAt = n + Ticks(1.6f); q.NextAt = Math.Max(q.NextAt, n + Ticks(1)); });
        return null;
    }

    /// <summary>Step out of the way of a hook that is being aimed, if it is noticed in time.</summary>
    Want? HookDodge(Squad q)
    {
        foreach (var f in _v.Foes)
        {
            if (!f.Aiming) continue; var side = new Vector2(-f.AimDir.Y, f.AimDir.X); bool ours = false;
            foreach (var u in q.Us) { var r = Now(u) - f.Pos; float along = Vector2.Dot(r, f.AimDir); if (along > 0 && along < Stats(f.Kind).Reach + 1 && MathF.Abs(Vector2.Dot(r, side)) < .9f) { ours = true; break; } }
            if (!ours) continue; int id = f.Id * 1000 + _w.Tick / Ticks(3); if (_hookOf != id) { _hookOf = id; _hookSeen = _r.NextSingle() < _k.Notice; } if (!_hookSeen) continue;
            if (Vector2.Dot(q.Mid - f.Pos, side) < 0) side = -side; return Go(q, 4, q.Mid + side * 2.5f, n => { _hookSeen = false; q.MoveNext = false; q.NextAt = n + Around(.5f); });
        }
        return null;
    }
}
