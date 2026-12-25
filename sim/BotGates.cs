using System.Numerics;
namespace Macrocraft.Sim;

// How the simulated player looks after a gate that is too long to hold from one spot. It does what a person does who watches the small map:
// see which end they are running for, get there first, and go back to the middle afterwards.
public sealed partial class HumanBot
{
    /// <summary>Where each squad was last sent to cut somebody off.</summary>
    readonly Dictionary<int, Vector2> _cut = new();
    /// <summary>Squads without a gate of their own that have had their fight.</summary>
    readonly HashSet<int> _met = new();
    Gate? LongGate(Squad q) => _p.Goal && _s.Gates.Length > 0 && _s.HasPost(q.Home) && _s.GateNear(q.Home) is { Long: true } g ? g : null;

    /// <summary>The places at the gate they are running for, the soonest first, each a few steps in front of it.</summary>
    List<Vector2> Threatened(Gate g)
    {
        var all = new List<(float In, Vector2 At)>();
        foreach (ref readonly var f in Each(_v.Foes))
        {
            if (f.Kind == UnitKind.Decoy || !f.Kind.IsSoldier() || g.Distance(f.Pos) > 36 || !_w.Map.Clear(f.Pos, g.Nearest(f.Pos), .1f) || g.InTheWay(f.Pos, f.Vel) is not { } to) continue;
            all.Add((g.Distance(f.Pos) / MathF.Max(1, Stats(f.Kind).Speed), to));
        }
        var spots = new List<Vector2>(); foreach (var (_, at) in all.OrderBy(x => x.In)) if (spots.TrueForAll(s => Vector2.Distance(s, at) > 6)) spots.Add(at);
        return spots;
    }

    /// <summary>A squad by a long gate goes where they are running for. When they come in two places, whoever has nothing else to do takes the other one.</summary>
    Want? CutOff(Squad q)
    {
        if (!_p.Goal || q.Key >= 8000) return null; var own = LongGate(q); var gate = own; if (gate == null) foreach (var o in _squads.Values) gate ??= LongGate(o); if (gate is not { } g) return null;
        var spots = Threatened(g); foreach (ref readonly var f in Each(_v.Foes)) if (own == null && Vector2.Distance(f.Pos, q.Mid) < 13) { _met.Add(q.Key); return null; } // Its own fight first.
        // Whoever is done with its own fight comes to stand by the gate as well: the next ones may well come in two places.
        if (spots.Count == 0 && own == null) { var by = g.Middle + Dir(new Vector2(_s.Width, _s.Height) / 2 - g.Middle) * 6; return !_met.Contains(q.Key) || Vector2.Distance(q.Mid, by) < 5 || (_cut.TryGetValue(q.Key, out var to2) && to2 == by && !Idle(q)) ? null : Send(q, 2.4f, by); }
        if (spots.Count == 0) { _cut.Remove(q.Key); return Vector2.Distance(q.Mid, q.Home) < 3 || (q.Attacking && !Idle(q)) ? null : Send(q, 2.6f, q.Home); }
        // Those who look after the gate take the place nearest to them. The others take one that nobody looks after yet, or help where there is only one.
        Vector2 Near(Squad o) => spots.MinBy(at => Vector2.DistanceSquared(o.Mid, at)); var to = Near(q);
        if (own == null && spots.Count > 1) { var kept = _squads.Values.Where(o => o.Us.Count > 0 && o.Key < 8000 && LongGate(o) != null).Select(Near).ToList(); if (spots.Where(at => !kept.Contains(at)).ToList() is { Count: > 0 } open) to = open.MinBy(at => Vector2.DistanceSquared(q.Mid, at)); }
        if (Vector2.Distance(q.Mid, to) < 3 || (_cut.TryGetValue(q.Key, out var was) && Vector2.Distance(was, to) < 4 && q.Attacking && !Idle(q))) return null;
        return Send(q, 3.4f, to);
        Want Send(Squad s, float pri, Vector2 to) => new(pri, new(0, OrderKind.Attack, Ids(s), _w.Map.Clamp(Slip(to), .5f)), n => { _cut[s.Key] = to; s.Attacking = true; s.MoveNext = false; s.NextAt = n + Ticks(.5f); });
    }

    /// <summary>Red dots running for the gate on the small map make anybody look.</summary>
    float Alarm(Squad q) => LongGate(q) is { } g && Threatened(g) is { Count: > 0 } s && s.TrueForAll(at => Vector2.Distance(at, q.Mid) > 5) ? 3.6f : 0;
}
