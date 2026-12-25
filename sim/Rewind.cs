namespace Macrocraft.Sim;

public sealed partial class World
{
    /// <summary>Carries out waiting orders now instead of on the next step, so orders given while the clock waits for a plan show at once.</summary>
    public bool Flush()
    {
        if (_pending.Count == 0) return false;
        foreach (var c in _pending) { Log.Add((Tick, c)); Apply(c); }
        _pending.Clear(); return true;
    }

    /// <summary>
    /// The same fight, played again up to a moment from its order log. Orders given at that exact moment are left out,
    /// because from there on somebody new is in charge.
    /// </summary>
    public static World Rerun(Scenario s, Tuning tuning, IReadOnlyList<(int Tick, Command Cmd)> log, int tick)
    {
        var w = s.Build(tuning.Clone()); int i = 0;
        while (w.Tick < tick)
        {
            while (i < log.Count && log[i].Tick <= w.Tick) w.Issue(log[i++].Cmd);
            w.Step();
        }
        return w;
    }
}
