using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>Where a fight was decided. <see cref="Goal"/> says that something other than the last body decided it, so the place needs pointing out.</summary>
public readonly record struct Ending(Vector2 At, bool Goal);

public sealed partial class World
{
    /// <summary>
    /// The place that decided the fight, for the last look at it: the gate somebody got through, the end of the road, where the one to keep alive fell, the ring, whoever still stood when time ran out, or simply the last one to fall.
    /// Asked on the very step it was decided, with that step recorded. Null if no single place decided it.
    /// </summary>
    public Ending? EndedAt(Recording rec)
    {
        if (Winner < 0 || rec.Frames.Count < 2) return null; var now = rec.Frames[^1]; var was = rec.Frames[^2].Units; bool won = Winner == 0;
        Vector2? Fell(Func<UnitFrame, bool> which) { foreach (var e in now.Events) if (e.Kind == EvKind.Death) foreach (var u in was) if (u.Id == e.Unit && which(u)) return e.A; return null; }
        // Off the table without having died: at the end of its road.
        Vector2? Away(int team) { foreach (var u in was) if (u.Team == team && !Array.Exists(now.Units, x => x.Id == u.Id) && !Array.Exists(now.Events, e => e.Kind == EvKind.Death && e.Unit == u.Id)) return u.Pos; return null; }
        static Ending? By(Vector2? at, bool goal = true) => at is { } p ? new(p, goal) : null;
        if (FullBase) return By(Fell(u => u.Team == 1 - Winner && u.Kind.IsBuilding()), false);
        bool standing = Units.Exists(u => u.Team == 0 && !CannotWin(u.Kind)), kept = Protect == 0 || Get(Protect) != null;
        if (_goal is { } g)
        {
            if (!won && GotAway[1] > g.LetPast) { foreach (var e in now.Events) if (e.Kind == EvKind.Through) return By(g.GateNear(e.A)?.Middle); if (Away(1) is { } ran) return By(ran); }
            if (g.BringHome > 0 && (won ? Away(0) : Fell(u => u.Team == 0 && u.Carrying)) is { } walker) return By(walker);
            if (won && (_runaways || _hasTargets) && Fell(u => u.Team == 1 && (u.Carrying || _targets.Contains(u.Id))) is { } caught) return By(caught);
            if (g.Holds && (won || standing && kept)) return By(g.SpotAt(Time - Dt));
        }
        if (!won && !kept) return By(Fell(u => u.Id == Protect));
        // Time was up. Lost: whoever was still there. Won: what was held all that while.
        if (!won && standing) { if (Time < TimeLimit) return null; foreach (var u in Units) if (_targets.Contains(u.Id)) return By(u.Pos); return By(Thick(Units.Where(u => u.Team == 1 && !CannotWin(u.Kind)).Select(u => u.Pos).ToList())); }
        if (won && SurviveFor > 0 && Time >= SurviveFor && Units.Exists(u => u.Team == 1 && !CannotWin(u.Kind))) return By(Protect != 0 ? Get(Protect)?.Pos : _goal?.GateNear(Story.Action(rec, rec.Frames.Count - 1, 120, 0))?.Middle);
        return By(Fell(u => u.Team == 1 - Winner && !CannotWin(u.Kind)), false);
    }

    /// <summary>The middle of the biggest group among some points.</summary>
    static Vector2? Thick(List<Vector2> at)
    {
        Vector2? best = null; int most = 0;
        foreach (var p in at) { Vector2 sum = default; int n = 0; foreach (var q in at) if (Vector2.DistanceSquared(p, q) < 36) { sum += q; n++; } if (n > most) { most = n; best = sum / n; } }
        return best;
    }
}
