using System.Text.RegularExpressions;
namespace Macrocraft.Sim;

/// <summary>Enemies that arrive together.</summary>
/// <param name="At">Seconds into the fight.</param>
public sealed record Wave(float At, List<(UnitKind Kind, int Count)> Who)
{
    /// <summary>Squads that turn up this many seconds apart or less are one wave to whoever is facing them.</summary>
    public const float Together = 3;
    public float Strength(Tuning t) => Who.Sum(q => t[q.Kind].Damage > 0 ? t[q.Kind].Cost * q.Count : 0);
    public string Name => string.Join(" and ", Who.Select(q => RuleText.TypeNames(q.Kind)).Distinct());

    public static List<Wave> Of(Scenario s)
    {
        var all = new List<Wave>(); float last = -99;
        foreach (var q in s.Squads.Where(q => q.Team == 1).OrderBy(q => MathF.Max(0, q.At))) { float at = MathF.Max(0, q.At); if (all.Count == 0 || at - last > Together) all.Add(new(at, new())); all[^1].Who.Add((q.Kind, q.Count)); last = at; }
        return all;
    }
    /// <summary>The fight's own briefing says this kind of enemy is coming.</summary>
    public bool ToldBy(Scenario s) => Who.All(q => Regex.IsMatch(s.Brief + " " + s.Hint, $@"\b{RuleText.TypeNoun(q.Kind)}s?\b", RegexOptions.IgnoreCase));
}

/// <summary>Keeps count of the enemy's waves, and of what the player may know about the ones still to come: what the briefing said, and what has been seen, now or in an earlier try.</summary>
public sealed class WaveWatch
{
    public readonly List<Wave> All; readonly Scenario _s; readonly Dictionary<int, int> _waveOf = new();
    /// <summary>How many have arrived, and how many the player has ever laid eyes on.</summary>
    public int Here { get; private set; } public int Seen { get; private set; }
    public WaveWatch(Scenario s, int seenBefore = 0) { _s = s; All = Wave.Of(s); Seen = seenBefore; }
    /// <summary>One wave, or everything there from the start, is just a fight.</summary>
    public bool Any => All.Count > 1;
    public int Coming => All.Count - Here;

    /// <summary>For a replay, which jumps about: how many had arrived by then.</summary>
    public void At(int tick) => Here = All.Count(w => w.At <= tick * World.Dt + .001f);

    public void See(Frame f)
    {
        At(f.Tick);
        for (int i = 0; i < f.Units.Length; i++)
        {
            var u = f.Units[i]; if (u.Team != 1) continue; if (!_waveOf.TryGetValue(u.Id, out int w)) _waveOf[u.Id] = w = Here;
            if (f.Seen[i] && w > Seen) Seen = w;
        }
    }
    public bool Knows(int wave) => wave < Seen || All[wave].ToldBy(_s);

    /// <summary>"Wave 1 of 3, rifles next".</summary>
    public string Say()
    {
        if (!Any) return ""; if (Here == All.Count) return $"Wave {Here} of {Here}, the last"; string next = Knows(Here) ? All[Here].Name : "";
        return Here == 0 ? $"{All.Count} waves to come{(next == "" ? "" : $", {next} first")}" : $"Wave {Here} of {All.Count}, {(next == "" ? Coming == 1 ? "one more to come" : "more to come" : next + " next")}";
    }

    /// <summary>
    /// Strength still on its way, for the balance bar. A wave the player knows nothing about counts as an average one,
    /// so the bar is never empty while more is coming, and never gives away how big it will be.
    /// </summary>
    public float Strength(Tuning t)
    {
        if (!Any || Coming == 0) return 0; var known = Enumerable.Range(0, All.Count).Where(i => i < Here || Knows(i)).Select(i => All[i].Strength(t)).ToList(); float guess = known.Count > 0 ? known.Average() : t[UnitKind.Rifle].Cost * 6;
        return Enumerable.Range(Here, Coming).Sum(i => Knows(i) ? All[i].Strength(t) : guess);
    }
}
