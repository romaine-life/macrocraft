namespace Macrocraft.Sim;

/// <summary>What went wrong in a run that did not make it.</summary>
public enum Wrong { Nothing, TooFew, TooSlow, OutOfTime, Fooled, Shields, Goal, Helpless, Gate, Up, Hand, Shells, Guns, Blast, Hooks, Own }
/// <summary>What went wrong, which enemies did it, and when it began, in seconds.</summary>
public readonly record struct Mishap(Wrong What, UnitKind By, float At)
{
    /// <summary>In words, without the moment: "the brawlers got among you".</summary>
    public string Words => What switch
    {
        Wrong.TooFew => "won, but too few left", Wrong.TooSlow => "won, but too slowly", Wrong.OutOfTime => "ran out of time", Wrong.Fooled => "your shots went into decoys", Wrong.Shields => "their shields took your shots", Wrong.Goal => "still standing, but the goal was lost", Wrong.Helpless => "nobody left who can fight", Wrong.Gate => "too many got through the gate", Wrong.Own => "your own shells and blasts did it",
        Wrong.Up => $"the {Them} got among you", Wrong.Hand => $"the {Them} beat you up close", Wrong.Shells => "their shells kept landing on you", Wrong.Guns => $"the {Them} outshot you", Wrong.Blast => "their kegs blew up among you", Wrong.Hooks => "the harpooners dragged you in", _ => "",
    };
    string Them => RuleText.TypeNames(By);
    /// <summary>The moment says something only when a side was beaten.</summary>
    public bool Timed => What >= Wrong.Goal;
}

/// <summary>Watches one run and remembers only what it takes to say why it was lost: who hurt our side how much, and when it began to slide.</summary>
sealed class Blame
{
    readonly Dictionary<UnitKind, float> _by = new(); float _own; int _hits, _fooled, _shut; readonly List<float> _lead = new() { 0 }, _lost0 = new(), _lost1 = new(); float _s0 = -1, _s1, _top0 = 1, _top1 = 1; readonly Dictionary<int, (int Team, UnitKind Kind)> _who = new(); bool _close = true;

    public void See(World w)
    {
        float s0 = w.AwayStrength[0], s1 = w.AwayStrength[1]; bool ranged = false;
        foreach (var u in w.Units) { if (u.Fights && !u.S.Building) { if (u.Team == 0) s0 += u.S.Cost * u.HpShare; else s1 += u.S.Cost * u.HpShare; } if (_who.TryAdd(u.Id, (u.Team, u.Kind)) && u.Team == 0 && u.Kind is not (UnitKind.Brawler or UnitKind.Runner or UnitKind.Shieldbearer or UnitKind.Keg) && u.Kind.IsSoldier()) ranged = true; }
        if (ranged) _close = false; _top0 = MathF.Max(_top0, s0); _top1 = MathF.Max(_top1, s1); if (_s0 >= 0) { _lost0.Add(MathF.Max(0, _s0 - s0)); _lost1.Add(MathF.Max(0, _s1 - s1)); } (_s0, _s1) = (s0, s1);
        foreach (var e in w.Events)
        {
            if (e.Kind is not (EvKind.Hit or EvKind.Blocked) || !_who.TryGetValue(e.Unit, out var hit) || !_who.TryGetValue(e.Other, out var by)) continue;
            if (hit.Team == 0) { if (!hit.Kind.IsSoldier()) continue; if (by.Team == 0) _own += e.Value; else _by[by.Kind] = _by.GetValueOrDefault(by.Kind) + e.Value; }
            else if (by.Team == 0) { _hits++; if (hit.Kind == UnitKind.Decoy) _fooled++; else if (e.Kind == EvKind.Blocked) _shut++; }
        }
    }

    /// <summary>The same moment <see cref="Recording.TurningPoint"/> finds in a recorded fight, in seconds.</summary>
    float Turned()
    {
        int n = _lost0.Count; if (n < 9) return 0; var lead = new float[n + 1]; for (int i = 1; i <= n; i++) lead[i] = lead[i - 1] - _lost0[i - 1] / _top0 + _lost1[i - 1] / _top1;
        float best = lead.Max(), line = best - 0.12f * (best - lead[^1]); for (int i = n - 1; i > 0; i--) if (lead[i] >= line) return i * World.Dt; return 0;
    }

    public Mishap Say(LabResult r, Goal g, float limit)
    {
        if (r.Passed) return default; if (r.Won) return new(r.Left < g.KeepAlive ? Wrong.TooFew : Wrong.TooSlow, default, r.Seconds); if (r.GateLost) return new(Wrong.Gate, default, r.Seconds); if (r.Left > 0) return new(r.Seconds >= limit - .1f ? Wrong.OutOfTime : _s0 <= 0 ? Wrong.Helpless : Wrong.Goal, default, r.Seconds);
        // Who did the harm matters less than where our own shots went, if most of them were wasted.
        float at = Turned(); if (_hits >= 10 && _fooled * 2 > _hits) return new(Wrong.Fooled, default, at); if (_hits >= 10 && _shut * 2 > _hits) return new(Wrong.Shields, default, at); if (_by.Count == 0 || _own > _by.Values.Max()) return new(Wrong.Own, default, at); var k = _by.MaxBy(x => x.Value).Key;
        return new(k switch { UnitKind.Brawler or UnitKind.Runner or UnitKind.Shieldbearer => _close ? Wrong.Hand : Wrong.Up, UnitKind.Lobber => Wrong.Shells, UnitKind.Keg => Wrong.Blast, UnitKind.Harpooner => Wrong.Hooks, _ => Wrong.Guns }, k, at);
    }
}

/// <summary>Failed runs that went wrong in the same way: how many now, how many before the last change, and around when.</summary>
public sealed record Pile(Wrong What, UnitKind By, int Now, int? Was, float At, IReadOnlyList<ulong> Runs)
{
    /// <summary>"52: the brawlers got among you, around 0:12", or "52, now 8: the brawlers got among you" after a change, which leaves no room for the moment.</summary>
    public string Words => $"{(Was is { } was && was != Now ? $"{was}, now {Now}" : $"{Now}")}: {(What == Wrong.Nothing ? "in other ways" : new Mishap(What, By, At).Words)}{(new Mishap(What, By, At).Timed && Now > 0 && (Was is not { } b || b == Now) ? $", around {(int)At / 60}:{(int)At % 60:00}" : "")}";

    /// <summary>The failed runs of a batch by what went wrong, the biggest pile first and at most this many. What a change has emptied stays in the list, to show what it did.</summary>
    public static List<Pile> Of(Batch now, Batch? was = null, int most = 4)
    {
        static Dictionary<(Wrong, UnitKind), List<LabResult>> Sort(Batch b) => b.Failures.GroupBy(r => (r.Mishap.What, r.Mishap.By)).ToDictionary(g => g.Key, g => g.OrderBy(r => r.Seed).ToList());
        static float Middle(List<LabResult> l) { var at = l.Select(r => r.Mishap.At).OrderBy(x => x).ToList(); return at.Count == 0 ? 0 : at[at.Count / 2]; }
        var a = Sort(now); var b = was == null ? null : Sort(was); var all = a.Keys.Union(b?.Keys.ToList() ?? []).Select(k => new Pile(k.Item1, k.Item2, a.GetValueOrDefault(k)?.Count ?? 0, b == null ? null : b.GetValueOrDefault(k)?.Count ?? 0, a.TryGetValue(k, out var l) ? Middle(l) : 0, a.GetValueOrDefault(k)?.Select(r => r.Seed).ToList() ?? [])).OrderByDescending(p => Math.Max(p.Now, p.Was ?? 0)).ThenBy(p => p.What).ThenBy(p => p.By).ToList();
        if (all.Count <= most) return all; var rest = all.Skip(most - 1).ToList(); return [.. all.Take(most - 1), new(Wrong.Nothing, default, rest.Sum(p => p.Now), b == null ? null : rest.Sum(p => p.Was ?? 0), 0, rest.SelectMany(p => p.Runs).Order().ToList())];
    }
}
