namespace Macrocraft.Sim;

// Money that lies about is the first thing a good player looks at, so the game looks at it too.

/// <summary>Why minerals are piling up.</summary>
public enum Slack { None, /* no plan runs, and nothing is being made */ NobodyRuns, /* nobody more can be fed */ DepotsFull, /* more comes in than the base can spend */ TooSlow }

public sealed partial class Tuning
{
    /// <summary>With this many minerals in the bank and nobody spending them, the game says so.</summary>
    public float IdleMoney = 250;
}

public sealed partial class World
{
    /// <summary>Whether a side has minerals lying about that should be at work, and why.</summary>
    public Slack Unspent(int team)
    {
        if (Minerals[team] < T.IdleMoney) return Slack.None; var s = Bases[team]; bool can = false, busy = s.Plots.Count > 0, feeding = s.Plots.Any(p => p.Kind == UnitKind.Depot);
        foreach (var u in Units) if (u.Team == team && u.S.Building) { can |= u.Ready && MadeBy(u.Kind).Length > 0; busy |= !u.Ready || u.Making.Count > 0 || u.Learning != null; feeding |= !u.Ready && u.Kind == UnitKind.Depot; }
        if (!can) return Slack.None; if (People(team) >= Room(team)) return feeding ? Slack.None : Slack.DepotsFull;
        if (!busy && (s.Plan == null || !s.PlanOn)) return Slack.NobodyRuns; return Minerals[team] >= T.IdleMoney * 2.4f ? Slack.TooSlow : Slack.None;
    }
}

/// <summary>What a press on a plan key does.</summary>
public enum PlanPress { Starts, AlreadyRuns, NothingThere, Stops, NoneRuns }

/// <summary>Starting a plan and stopping one are different keys, so a press can never do the opposite of what was meant.</summary>
public static class PlanKeys
{
    /// <summary>The plan on each of the three keys. One that has been deleted leaves its key to the plan that usually sits there, or to another of the usual ones, so nobody finds their base standing still.</summary>
    public static BuildPlan?[] Filled(IReadOnlyList<string> names, IReadOnlyList<string> usual, List<BuildPlan> all)
    {
        BuildPlan? Find(string? n) => string.IsNullOrEmpty(n) ? null : all.Find(p => p.Name == n); var on = Enumerable.Range(0, 3).Select(i => Find(names.ElementAtOrDefault(i))).ToArray();
        for (int i = 0; i < 3; i++) if (on[i] == null && !string.IsNullOrEmpty(names.ElementAtOrDefault(i))) on[i] = usual.Skip(i).Take(1).Concat(usual).Select(Find).FirstOrDefault(p => p != null && !on.Contains(p)); return on;
    }

    /// <summary>Which plan runs once a key has been pressed. As a key, minus one is the one that stops plans. As an answer, it means the player runs the base.</summary>
    public static (int Runs, PlanPress What) Press(int runs, int key, bool filled) =>
        key < 0 ? (-1, runs < 0 ? PlanPress.NoneRuns : PlanPress.Stops) : !filled ? (runs, PlanPress.NothingThere) : key == runs ? (runs, PlanPress.AlreadyRuns) : (key, PlanPress.Starts);
}
