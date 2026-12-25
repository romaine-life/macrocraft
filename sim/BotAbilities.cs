using System.Numerics;
namespace Macrocraft.Sim;

// How the simulated player uses, and avoids, hooks, kegs, fields and medics. Same limits as the rest: it sees late and clicks a little off.
public sealed partial class HumanBot
{
    static bool HasAbility(UnitKind k) => k is UnitKind.Keg or UnitKind.Harpooner or UnitKind.Medic or UnitKind.Jammer;
    int _hookOf = -1; bool _hookSeen; readonly Dictionary<int, int> _claimed = new();

    Want? Ability(Squad q, float near)
    {
        if (!_p.Abilities || !HasAbility(q.Kind) || q.Pkg >= 0 || _w.Tick < q.UseAt) return null; var s = Stats(q.Kind); var ids = Ids(q);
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
                int who = pick.Id; return new(3.4f, new(0, OrderKind.Ability, ids, Slip(at)), n => { _claimed[who] = n + Ticks(1.5f); q.Attacking = false; q.UseAt = n + Ticks(.15f); q.NextAt = Math.Max(q.NextAt, n + Ticks(s.Prepare + .1f)); });
            }
            case UnitKind.Keg:
            {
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
        way = null; if (!_p.Abilities || q.Pkg >= 0) return false;
        if (q.Kind == UnitKind.Medic) { foreach (var m in _v.Mine) if (m.Id == q.Target) return true; return false; }
        if (q.Kind != UnitKind.Harpooner || !contact) return false;
        if (!q.Attacking || Idle(q)) way = Strike(q, 2.4f, nearest, false, n => q.NextAt = n + Ticks(.8f)); return true;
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
