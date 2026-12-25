namespace Macrocraft.Sim;

/// <summary>What the goal of a fight is counted in.</summary>
public enum Measure { Left, Time, Ring, Way, Target }

/// <summary>How near a run came to its goal, in whatever that goal is counted in: who was left to beat, how long it held, how far the porter got.</summary>
/// <param name="Got">How much of it there was at the end. For <see cref="Measure.Left"/> and <see cref="Measure.Target"/> less is better.</param>
/// <param name="Of">All of it.</param>
public readonly record struct Near(Measure In, float Got, float Of)
{
    /// <summary>From nothing at all to the whole goal.</summary>
    public float Share => Of <= 0 ? 0 : Math.Clamp(In is Measure.Left or Measure.Target ? 1 - Got / Of : Got / Of, 0, 1);
    /// <summary>The same with the goal reached.</summary>
    public Near Whole() => this with { Got = In is Measure.Left or Measure.Target ? 0 : Of };
    static string Clock(float s) => OrderMarks.Clock(s); static string N(float x) => MathF.Abs(x - MathF.Round(x)) < .05f ? $"{x:0}" : $"{x:0.0}";
    /// <summary>What one run came to: "3 of theirs left at 0:41".</summary>
    public string At(float seconds) => In switch { Measure.Time => $"it held until {Clock(Got)} of {Clock(Of)}", Measure.Ring => $"the ring held for {Got:0} of {Of:0} seconds", Measure.Way => $"{Got * 100:0}% of the way", Measure.Target => $"{MathF.Max(1, Got * 100):0}% of it still standing at {Clock(seconds)}", _ => $"{N(Got)} of theirs left at {Clock(seconds)}" };
    /// <summary>For a list, beside a percentage: "8.4 left".</summary>
    public string Short => In switch { Measure.Time => $"to {Clock(Got)}", Measure.Ring => $"{N(Got)} of {Of:0} s", Measure.Way => $"{Got * 100:0}% there", Measure.Target => $"{Got * 100:0}% left", _ => $"{N(Got)} left" };
    /// <summary>What the number is, for a line of its own, and the number: "Theirs left", "8.4".</summary>
    public (string What, string Much) Line => In switch { Measure.Time => ("Held until", Clock(Got)), Measure.Ring => ("Ring held", $"{N(Got)} of {Of:0} s"), Measure.Way => ("Of the way", $"{Got * 100:0}%"), Measure.Target => ("Still standing", $"{Got * 100:0}%"), _ => ("Theirs left", N(Got)) };
}

public sealed partial class World
{
    /// <summary>How near our side has come to winning, for a fight whose goal is not simply to beat them all. Null for one where it is.</summary>
    internal Near? GoalNear => _goal is { Holds: true } r ? new(Measure.Ring, MathF.Min(HeldSeconds, r.HoldFor), r.HoldFor) : _goal is { BringHome: > 0 } b ? new(Measure.Way, GotAway[0] >= b.BringHome ? 1 : _walked, 1)
        : SurviveFor > 0 ? new(Measure.Time, MathF.Min(Time, SurviveFor), SurviveFor) : _hasTargets ? new(Measure.Target, Units.Where(u => _targets.Contains(u.Id)).Sum(u => u.HpShare) / Math.Max(1, _targets.Count), 1) : null;
}

public sealed partial class LabRun
{
    /// <summary>How near this run came. Whoever got through a gate or ran away was not beaten, and neither was whoever had yet to come.</summary>
    Near HowNear()
    {
        var near = W.GoalNear ?? new Near(Measure.Left, 0, Fight.Scenario.Squads.Where(q => q.Team == 1 && q.Kind != UnitKind.Decoy && !q.Kind.IsBuilding()).Sum(q => q.Count)); if (W.Winner == 0) return near.Whole(); if (near.In != Measure.Left) return near;
        int beaten = _enemies.Count(id => W.GetAny(id) is { Alive: false }); return near with { Got = Math.Max(0, near.Of - beaten) };
    }
}

public sealed partial class Batch
{
    /// <summary>Below this many wins of a hundred the rate says little, and how near the lost ones came says more.</summary>
    public const float Few = .1f; public bool Hopeless => PassRate < Few;
    /// <summary>How well a run did, for putting them in order: how near to the goal, and then how many of ours were left.</summary>
    static float Rank(LabResult r) => (r.Passed ? 1 : r.Near.Share) + .1f * r.Left / Math.Max(1, r.Started);
    /// <summary>The lost run that came nearest to the goal.</summary>
    public LabResult? Closest => Failures.MaxBy(Rank);
    /// <summary>How near the runs came on average.</summary>
    public Near Near => Results is { Count: > 0 } all ? all[0].Near with { Got = Avg(r => r.Passed ? r.Near.Whole().Got : r.Near.Got) } : default;
    /// <summary>For telling which of several setups is the best: by how often they win, and among those that hardly ever do by how near they come.</summary>
    public float Merit => Hopeless ? Avg(Rank) * .09f : PassRate + 1;
    /// <summary>Whether these runs came nearer than others of the same starts (above zero), less near (below zero), or no more so than luck would have it.</summary>
    public int Nearer(Batch than)
    {
        var was = than.Results.ToDictionary(r => r.Seed, Rank); var d = Results.Where(r => was.ContainsKey(r.Seed)).Select(r => Rank(r) - was[r.Seed]).ToArray(); if (d.Length < 10) return 0;
        float mean = d.Average(), spread = MathF.Sqrt(d.Sum(x => (x - mean) * (x - mean)) / (d.Length - 1)); return MathF.Abs(mean) < .01f || MathF.Abs(mean) <= 3 * spread / MathF.Sqrt(d.Length) ? 0 : MathF.Sign(mean);
    }
}
