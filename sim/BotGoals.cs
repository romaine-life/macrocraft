using System.Numerics;
namespace Macrocraft.Sim;

// How the simulated player handles fights that are about something other than killing everyone.
public sealed partial class HumanBot
{
    /// <summary>The enemy that matters most to this squad right now: the building to burn, the thief nearest to getting away, or whoever is nearest the porter.</summary>
    Sight? Mark(Squad q)
    {
        if (!_p.Goal || !_s.HasObjective || _s.Holds) return null; Sight? best = null; float bs = float.MaxValue;
        var porter = Porter(); bool thieves = _s.Gates.Length > 0 || _s.Routes.Any(r => r.Team == 1); var gate = _s.HasPost(q.Home) ? _s.GateNear(q.Home) : null; if (_s.Gates.Length > 0 && gate == null) return null;
        foreach (var f in _v.Foes)
        {
            // Painted canvas can't hurt the porter and wants nothing at a gate, and a person can see that it is canvas.
            if (f.Kind == UnitKind.Decoy) continue;
            bool target = _w.IsTarget(f.Id), runs = _w.IsMarching(f.Id); float d = Vector2.Distance(Now(f), q.Mid);
            float s = target ? d - 100 : thieves ? gate is { } g ? g.Distance(Now(f)) + d * .3f : runs ? d : 999 : porter is { } p ? Vector2.Distance(Now(f), p) + d * .3f : 999;
            if (s < bs && s < 900) { bs = s; best = f; }
        }
        return best;
    }

    Vector2? Porter() { foreach (var m in _v.Mine) if (m.Kind == UnitKind.Worker && _w.IsMarching(m.Id)) return Now(m); return null; }

    /// <summary>Where to be when nothing is in view: by the porter, or on the way to the building.</summary>
    Vector2? Errand(Squad q)
    {
        if (!_p.Goal || !_s.HasObjective) return null; if (_s.Holds) return _s.SpotAt(_w.Time); if (Porter() is { } p) return p + Dir(p - q.Mid) * 2; if (Mark(q) is { } m) return Now(m);
        foreach (var x in _s.Squads) if (x.Target) return new(x.X, x.Y); return null;
    }

    /// <summary>With nobody allowed past, a player who waits does it in front of the ring. A squad with a gate behind it waits where it starts.</summary>
    Vector2? Post() { if (!_p.Goal || !_p.Wait) return null; if (_s.Holds) return _s.SpotAt(_w.Time); foreach (var q in _s.Squads) if (q.Team == 1 && q.March is { Length: > 1 } m) return m[^1] + Dir(m[^2] - m[^1]) * 4; return null; }

    /// <summary>With a ring to hold: walks the squad back into it whenever too many have drifted out, fighting or not.</summary>
    Want? Steer(Squad q)
    {
        if (!_p.Goal || !_s.Holds || q.Key >= 9900) return null; var at = _s.SpotAt(_w.Time); int off = 0; foreach (var u in q.Us) if (Vector2.Distance(Now(u), at) > _s.SpotSize * .92f) off++;
        return off * 3 < q.Us.Count ? null : Go(q, 3.7f, at, n => q.NextAt = n + Around(.7f));
    }

    /// <summary>A squad that runs a package and has a gate behind it is left to its rules. It is only sent back to its place once it has wandered off.</summary>
    bool Minds(Squad q, out Want? want)
    {
        want = null; if (!_p.Goal || q.Pkg < 0 || !_s.HasPost(q.Home)) return false;
        if (Vector2.Distance(q.Mid, q.Home) > 6) want = new(3.2f, new(0, OrderKind.Attack, Ids(q), q.Home), n => { q.Attacking = true; q.NextAt = n + Around(2); });
        return true;
    }

    /// <summary>
    /// A squad caught far from the gate it has to look after goes home first: on foot if the plan is to wait for them there, else fighting its way back. Whoever reads flags stands
    /// and shoots while a hound's horn is up or his men are charging, and whoever aims for the captain deals with him before setting off.
    /// </summary>
    bool Homeward(Squad q, bool contact, in Sight nf, out Want? want)
    {
        want = null; if (!_p.Goal || _s.CaughtOut(q.Home) is not { } home) return false; if (Vector2.Distance(q.Mid, home) < 4) { q.Home = home; q.Stands = q.Walking = false; return false; }
        bool captain = false, horn = false; foreach (ref readonly var f in Each(_v.Foes)) if (f.Flag == Flag.Hound && Vector2.Distance(Now(f), q.Mid) < 12) { captain |= f.Captain; horn |= f.HornUp || f.Charging; }
        if (contact && ((_p.ReadsFlags && horn) || (_p.Focus == FocusOn.Captain && captain)))
        {
            q.Walking = false; if (q.Pkg < 0) return false; // by hand it is an ordinary fight from here on
            bool pick = _p.Focus == FocusOn.Captain && captain; if (q.Stands && !pick && !Idle(q)) return true;
            want = Strike(q, 3.5f, nf, pick, n => { q.Stands = true; q.NextAt = n + Around(.6f); }); return true;
        }
        if (q.Walking && !Idle(q)) return true;
        want = _p.Wait ? Go(q, 3.4f, home, n => { q.Walking = true; q.Stands = false; q.NextAt = n + Around(.3f); })
            : new(3.4f, new(0, OrderKind.Attack, Ids(q), _w.Map.Clamp(Slip(home), .5f)), n => { q.Walking = q.Attacking = true; q.Stands = false; q.NextAt = n + Around(.3f); });
        return true;
    }

    readonly HashSet<int> _round = new();
    /// <summary>Walks a squad round the edge of the map to the building, ignoring everyone on the way.</summary>
    Want? Detour(Squad q)
    {
        if (!_p.Goal || _p.Side == 0 || _round.Contains(q.Key) || (_p.SideOf != 0 && q.Key / 100 != _p.SideOf)) return null;
        Vector2? end = null; foreach (var x in _s.Squads) if (x.Target) end = new(x.X, x.Y); if (end is not { } e) return null;
        var via = new Vector2(e.X - 12, _p.Side < 0 ? 4 : _s.Height - 4); if (Vector2.Distance(q.Mid, via) < 4) { _round.Add(q.Key); return null; }
        return Go(q, 3.4f, via, n => q.NextAt = n + Ticks(4));
    }
}
