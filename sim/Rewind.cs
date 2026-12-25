namespace Macrocraft.Sim;

public sealed partial class World
{
    /// <summary>Carries out waiting orders now instead of on the next step, so orders given while the clock waits for a plan show at once.</summary>
    public bool Flush()
    {
        if (_pending.Count == 0) return false; int told = Events.Count; Begin(); _early.AddRange(Events.Skip(told)); Events.RemoveRange(told, Events.Count - told);
        foreach (var c in _pending) { Log.Add((Tick, c)); Apply(c); }
        _pending.Clear(); return true;
    }

    /// <summary>
    /// The same fight, played again up to a moment from its order log. Orders given at that exact moment are left out,
    /// because from there on somebody new is in charge.
    /// </summary>
    public static World Rerun(Scenario s, Tuning tuning, IReadOnlyList<(int Tick, Command Cmd)> log, int tick)
        => s.Build(tuning.Clone()).Follow(log, 0, tick);
    /// <summary>The same from a copy taken on the way, so that going back to a late moment of a long game takes no longer than to an early one.</summary>
    public static World Rerun(World from, IReadOnlyList<(int Tick, Command Cmd)> log, int tick) { var w = from.Fork(); return w.Follow(log, w.Log.Count, tick); }
    World Follow(IReadOnlyList<(int Tick, Command Cmd)> log, int i, int tick)
    {
        while (Tick < tick) { while (i < log.Count && log[i].Tick <= Tick) Issue(log[i++].Cmd); Step(); } return this;
    }

    /// <summary>
    /// Puts everybody on the package they have in a recorded moment and in the squad the player gave them, and the base on the plan it had. What was handed over while the clock stood still, such as the
    /// packages and squads a retry starts with, is in that moment already, but its orders carry the same tick, so <see cref="Rerun"/> leaves them out.
    /// </summary>
    /// <param name="log">The orders of the fight the moment is from.</param>
    public void Repack(Frame was, IReadOnlyList<(int Tick, Command Cmd)> log)
    {
        var then = was.Units.ToDictionary(u => u.Id, u => u.Package); bool Same(Package? a, Package? b) => ReferenceEquals(a, b) || a != null && b != null && a.ToJson() == b.ToJson();
        foreach (var g in Units.Where(u => then.TryGetValue(u.Id, out var p) && !Same(p, u.Package)).GroupBy(u => (u.Team, Package: then[u.Id])).ToList()) Issue(new(g.Key.Team, OrderKind.Idle, g.Select(u => u.Id).ToArray(), SetsPackage: true, Package: g.Key.Package));
        foreach (var (tick, c) in log) if (tick == Tick && (c.Group > 0 || c.Plan != null || c.Standing != null || c.StandingOn != null)) Issue(c);
        Flush();
    }
}
