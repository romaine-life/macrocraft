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
    /// Strength still on its way, for the balance bar. A wave the player knows nothing about counts as an average one of those that are known,
    /// so its size is never given away. Decoys can't fight and say nothing about what comes after them. While they are all there is to go by,
    /// everything unknown together counts as much as the player's own army.
    /// </summary>
    public float Strength(Tuning t)
    {
        if (!Any || Coming == 0) return 0; bool Met(int i) => i < Here || Knows(i); var all = Enumerable.Range(0, All.Count).ToList(); var known = all.Where(Met).Select(i => All[i].Strength(t)).Where(x => x > 0).ToList();
        float ours = _s.Squads.Where(q => q.Team == 0 && t[q.Kind].Damage > 0).Sum(q => t[q.Kind].Cost * q.Count), guess = known.Count > 0 ? known.Average() : (ours > 0 ? ours : t[UnitKind.Rifle].Cost * 6) / Math.Max(1, all.Count(i => !Met(i)));
        return Enumerable.Range(Here, Coming).Sum(i => Knows(i) ? All[i].Strength(t) : guess);
    }

    /// <summary>While anything is still coming it has at least this much of the bar, however little it is. Otherwise a big army would look as if it had won.</summary>
    public const float Least = .06f;
    /// <summary>How the balance bar is divided, in shares of its length: ours, theirs that are here, and theirs still on their way.</summary>
    public (float Ours, float Theirs, float Late) Shares(float ours, float theirs, Tuning t)
    {
        float more = Strength(t), here = ours + theirs, late = !Any || Coming == 0 ? 0 : MathF.Max(Least, more / MathF.Max(1, here + more)), us = here > 0 ? ours / here : .5f;
        return (us * (1 - late), (1 - us) * (1 - late), late);
    }
}
