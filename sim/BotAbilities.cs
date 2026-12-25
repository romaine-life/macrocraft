using System.Numerics;
namespace Macrocraft.Sim;

// How the simulated player uses, and avoids, hooks, kegs, fields and medics. Same limits as the rest: it sees late and clicks a little off.
public sealed partial class HumanBot
{
    static bool HasAbility(UnitKind k) => k is UnitKind.Keg or UnitKind.Harpooner or UnitKind.Medic or UnitKind.Jammer;
    int _hookOf = -1; bool _hookSeen;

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
                    var a = Now(u); var r = Now(f) - a; float d = r.Length(); if (d > s.Reach - .5f || d < 2.5f || f.Kind.IsBuilding()) continue; var dir = r / d; bool clear = true;
                    foreach (var o in _v.Foes) { if (o.Id == f.Id) continue; var x = Now(o) - a; float along = Vector2.Dot(x, dir); if (along > 0 && along < d && MathF.Abs(x.X * dir.Y - x.Y * dir.X) < .9f) { clear = false; break; } }
                    if (!clear || Stats(f.Kind).FrontBlock > 0) continue; float v = Stats(f.Kind).Threat * 2 - f.Vel.Length() - d * .2f; if (v > bs) { bs = v; pick = f; from = a; }
                }
                if (bs == float.MinValue) return null; var at = Now(pick) + pick.Vel * (s.Prepare + Vector2.Distance(from, Now(pick)) / _w.T.HookSpeed);
                // Hands off until it has flown: another order would call it off.
                return new(3.4f, new(0, OrderKind.Ability, ids, Slip(at)), n => { q.UseAt = n + Ticks(s.Prepare + .5f); q.NextAt = Math.Max(q.NextAt, n + Ticks(s.Prepare + .1f)); });
            }
            case UnitKind.Keg:
            {
                var there = q.Us.Where(u => { int n = 0; foreach (var f in _v.Foes) if (Vector2.Distance(Now(f), Now(u)) < s.Splash * .8f) n++; return n >= 3; }).Select(u => u.Id).ToArray();
                return there.Length == 0 ? null : new(3.8f, new(0, OrderKind.Ability, there), n => q.UseAt = n + Ticks(.4f));
            }
            case UnitKind.Jammer: return near < s.Reach + 2 && !q.Us.Exists(u => u.FieldUp) ? new(3.3f, new(0, OrderKind.Ability, ids), n => { q.UseAt = n + Ticks(3); q.NextAt = Math.Max(q.NextAt, n + Ticks(s.Prepare + .1f)); }) : null;
        }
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
