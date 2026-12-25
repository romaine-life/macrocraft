using System.Numerics;
namespace Macrocraft.Sim;

// Squads with a gate behind them: whether they were there when it mattered, and what would have happened if they had been.
public sealed partial class Inquest
{
    /// <summary>How far a squad with a gate behind it may go before it counts as having left.</summary>
    const float Leash = 5;

    /// <summary>How much farther from the gate it started by a squad is standing, on average. Null when it has no gate to look after or nobody left.</summary>
    float? FromGate(IEnumerable<Unit> squad)
    {
        var us = squad.ToList(); if (_s.Gates.Length == 0 || us.Count == 0) return null; var post = us.Aggregate(Vector2.Zero, (a, u) => a + u.Start) / us.Count;
        return _s.HasPost(post) && _s.GateNear(post) is { } gate ? us.Average(u => gate.Distance(u.Pos) - gate.Distance(u.Start)) : null;
    }

    /// <summary>A squad that had a gate behind it and was somewhere else when the first of them went through. The sentence says how far off it was and whom it had gone after.</summary>
    Suspect? OffPost(Facts f, int tag)
    {
        if (tag >= 0 && (WrongEnd(f, tag) ?? Spare(f, tag)) is { } end) return end; if (tag < 0 || f.Gone.GetValueOrDefault(tag) < Leash) return null; bool Ours(in UnitFrame u) => u.Team == 0 && u.Tag == tag && u.Kind.IsSoldier();
        var post = _rec.Frames[0].Units.Where(u => Ours(u)).Select(u => u.Pos).ToList() is { Count: > 0 } p0 ? p0.Aggregate(Vector2.Zero, (a, p) => a + p) / p0.Count : default; var gate = _s.GateNear(post)!.Value; var there = _rec.Frames[f.FirstAway].Units.Where(u => Ours(u)).ToList(); if (there.Count == 0) return null;
        // Whoever most of them were aiming at while they were away.
        var after = new Dictionary<UnitKind, int>(); for (int i = 0; i <= f.FirstAway; i += 5) { var us = _rec.Frames[i].Units; foreach (var u in us) if (Ours(u) && Vector2.Distance(u.Pos, post) > Leash && Array.Find(us, x => x.Id == u.Target) is { Id: > 0, Team: 1 } foe) after[foe.Kind] = after.GetValueOrDefault(foe.Kind) + 1; }
        string whom = after.Count == 0 ? "" : ", after " + (after.MaxBy(x => x.Value).Key is var k && _s.Squads.Where(q => q.Team == 1 && q.Kind == k).Sum(q => q.Count) == 1 ? RuleText.TypeName(k) : RuleText.TypeNames(k)); float far = there.Average(u => gate.Distance(u.Pos));
        // Staying takes being told to, or a package that stays by itself, or one that would on a shorter leash.
        var ways = new List<Change> { new(tag, -1, null, Hand.Goal), new(tag, -1, _ => null, Hand.Goal) }; foreach (var o in _offer) { ways.Add(new(tag, -1, _ => o)); if (Edits && Shorter(o) is { } tied) ways.Add(new(tag, -1, _ => tied, Hand.Goal)); }
        return new() { Kind = Fault.Goal, Tag = tag, Band = -1, Strayed = true, Ways = [.. ways], Much = x => x.Gone.GetValueOrDefault(tag), Say = () => $"{Who(f, tag)} had gone {far:0} away from the gate{whom}." };
    }

    /// <summary>The same package, but no farther from its spot than a squad may go before it counts as having left. Null if it keeps closer than that anyway, or has no such rule.</summary>
    static Package? Shorter(Package p)
    {
        if (!p.Attack.Exists(r => r.On && r.When.Exists(c => c.Kind == Cond.FarFromSpot && c.Value > Leash))) return null;
        var q = p.Clone(); foreach (var c in q.Attack.Concat(q.LeftAlone).SelectMany(r => r.When)) if (c.Kind == Cond.FarFromSpot) c.Value = MathF.Min(c.Value, Leash); return q;
    }

    /// <summary>A squad by a long gate that stood at one part of it while they came through at another. The sentence says which.</summary>
    Suspect? WrongEnd(Facts f, int tag)
    {
        if (f.Way.GetValueOrDefault(tag) is not { } way || way < Leash + 1 || f.Broken is not { } at || _s.GateNear(at) is not { } gate) return null; string? end = gate.EndAt(at);
        return new() { Kind = Fault.Goal, Tag = tag, Band = -1, Ways = [new(tag, -1, null, Hand.Goal), new(tag, -1, _ => null, Hand.Goal)], Much = x => x.Past(_end), Say = () => end == null ? $"{Who(f, tag)} was {way:0} away from where they came through." : $"They came through at the {end} end of the gate. {Who(f, tag)} was {way:0} away from there." };
    }

    /// <summary>A squad on another road that had beaten everyone there, and was not at a long gate when they came through.</summary>
    Suspect? Spare(Facts f, int tag)
    {
        if (f.Far.GetValueOrDefault(tag) is not { } far || far < Leash + 1 || f.LastBlow(tag) is not (>= 0 and var last) || f.BrokenAt - last < 3 * World.Rate) return null;
        return new() { Kind = Fault.Goal, Tag = tag, Band = -1, Ways = [new(tag, -1, null, Hand.Goal)], Much = x => x.Past(_end), Say = () => $"{Who(f, tag)} had nobody left to fight from {Story.Clock(last)} on, and was {far:0} away when they came through." };
    }

    /// <summary>
    /// Whoever has beaten everyone on its own road comes to help at a long gate: to the place they are running for where nobody stands in their way yet, or else to its middle.
    /// </summary>
    void Help(World w, Facts f, Unit u)
    {
        if (_s.Gates.FirstOrDefault(g => g.Long) is not { Long: true } gate || f.LastBlow(u.Tag) is not (>= 0 and var last) || w.Tick - last < World.Rate) return;
        Vector2? to = null; float soon = float.MaxValue; foreach (var e in w.SeenBy(0))
        {
            if (!e.Fights) continue; if (Vector2.Distance(e.Pos, u.Pos) < 13) return; if (gate.Distance(e.Pos) / e.S.Speed is var d && d >= soon || gate.Distance(e.Pos) > 36 || !w.Map.Clear(e.Pos, gate.Nearest(e.Pos), .1f) || gate.InTheWay(e.Pos, e.Vel) is not { } at) continue;
            if (!w.Units.Any(o => o.Team == 0 && o.Tag != u.Tag && o.Kind.IsSoldier() && Vector2.Distance(o.Pos, at) < 9)) { soon = d; to = at; }
        }
        var post = to ?? gate.Middle + Vector2.Normalize(new Vector2(_s.Width, _s.Height) / 2 - gate.Middle) * 6; if (u.Order.Kind != OrderKind.Attack || Vector2.Distance(u.Order.Point, post) > 3) u.Order = new() { Kind = OrderKind.Attack, Point = post };
    }

    /// <summary>
    /// Stays by the gate behind it: walks back when it has gone too far, and fights from there. By a long gate it goes where the first of them will come through, as soon as anybody
    /// on its side sees him coming.
    /// </summary>
    void Stay(World w, Unit u)
    {
        if (_s.GateNear(u.Start) is { Long: true } gate)
        {
            Vector2? to = null; float soon = float.MaxValue; foreach (var e in w.SeenBy(0)) if (e.Fights && gate.Distance(e.Pos) is < 36 and var d && d / e.S.Speed < soon && w.Map.Clear(e.Pos, gate.Nearest(e.Pos), .1f) && gate.InTheWay(e.Pos, e.Vel) is { } at) { soon = d / e.S.Speed; to = at; }
            var post = to ?? u.Start; if (u.Order.Kind != OrderKind.Attack || Vector2.Distance(u.Order.Point, post) > 3) u.Order = new() { Kind = OrderKind.Attack, Point = post }; return;
        }
        if (Vector2.Distance(u.Pos, u.Start) > Leash) u.Order = new() { Kind = OrderKind.Move, Point = u.Start };
        else if (u.Order.Kind != OrderKind.Attack || u.Order.Point != u.Start) u.Order = new() { Kind = OrderKind.Attack, Point = u.Start };
    }
}
