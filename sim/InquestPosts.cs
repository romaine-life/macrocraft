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
        if (tag < 0 || f.Gone.GetValueOrDefault(tag) < Leash) return null; bool Ours(in UnitFrame u) => u.Team == 0 && u.Tag == tag && u.Kind.IsSoldier();
        var post = _rec.Frames[0].Units.Where(u => Ours(u)).Select(u => u.Pos).ToList() is { Count: > 0 } p0 ? p0.Aggregate(Vector2.Zero, (a, p) => a + p) / p0.Count : default; var gate = _s.GateNear(post)!.Value; var there = _rec.Frames[f.FirstAway].Units.Where(u => Ours(u)).ToList(); if (there.Count == 0) return null;
        // Whoever most of them were aiming at while they were away.
        var after = new Dictionary<UnitKind, int>(); for (int i = 0; i <= f.FirstAway; i += 5) { var us = _rec.Frames[i].Units; foreach (var u in us) if (Ours(u) && Vector2.Distance(u.Pos, post) > Leash && Array.Find(us, x => x.Id == u.Target) is { Id: > 0, Team: 1 } foe) after[foe.Kind] = after.GetValueOrDefault(foe.Kind) + 1; }
        string whom = after.Count == 0 ? "" : ", after " + (after.MaxBy(x => x.Value).Key is var k && _s.Squads.Where(q => q.Team == 1 && q.Kind == k).Sum(q => q.Count) == 1 ? RuleText.TypeName(k) : RuleText.TypeNames(k)); float far = there.Average(u => gate.Distance(u.Pos));
        // Staying takes being told to, or a package that stays by itself, or one that would on a shorter leash.
        var ways = new List<Change> { new(tag, -1, null, Hand.Goal), new(tag, -1, _ => null, Hand.Goal) }; foreach (var o in _offer) { ways.Add(new(tag, -1, _ => o)); if (Edits && Shorter(o) is { } tied) ways.Add(new(tag, -1, _ => tied, Hand.Goal)); }
        return new() { Kind = Fault.Goal, Tag = tag, Band = -1, Ways = [.. ways], Much = x => x.Gone.GetValueOrDefault(tag), Say = () => $"{Who(f, tag)} had gone {far:0} away from the gate{whom}." };
    }

    /// <summary>The same package, but no farther from its spot than a squad may go before it counts as having left. Null if it keeps closer than that anyway, or has no such rule.</summary>
    static Package? Shorter(Package p)
    {
        if (!p.Attack.Exists(r => r.On && r.When.Exists(c => c.Kind == Cond.FarFromSpot && c.Value > Leash))) return null;
        var q = p.Clone(); foreach (var c in q.Attack.Concat(q.LeftAlone).SelectMany(r => r.When)) if (c.Kind == Cond.FarFromSpot) c.Value = MathF.Min(c.Value, Leash); return q;
    }

    /// <summary>Stays by the gate behind it: walks back when it has gone too far, and fights from there.</summary>
    static void Stay(Unit u)
    {
        if (Vector2.Distance(u.Pos, u.Start) > Leash) u.Order = new() { Kind = OrderKind.Move, Point = u.Start };
        else if (u.Order.Kind != OrderKind.Attack || u.Order.Point != u.Start) u.Order = new() { Kind = OrderKind.Attack, Point = u.Start };
    }
}
