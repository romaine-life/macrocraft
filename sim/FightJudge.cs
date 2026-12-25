using System.Numerics;
namespace Macrocraft.Sim;

public enum Fit { TooEasy, Right, TooHard }

/// <summary>What the game thinks of a fight after playing it many times.</summary>
/// <param name="Says">One or two sentences for the player.</param>
/// <param name="Does">What the button that puts it right says, or nothing.</param>
/// <param name="Better">The fight after that button.</param>
/// <param name="Plain">Share of slightly different starts won by an attack order and nothing else.</param>
/// <param name="Alone">The same with the best of the packages it hands out on every squad.</param>
/// <param name="Hands">Share won by a good player who has found out what works.</param>
public sealed record Ruling(Fit Fit, string Says, string Does, Scenario? Better, float Plain, float Alone, float Hands, int Fights);

/// <summary>Says whether a fight the player made is too easy, too hard or about right, by playing it: with one attack order, with each package it hands out, and with a simulated good player who tries things until something works.</summary>
public sealed class FightJudge
{
    /// <summary>Slightly different starts for each question. The first is the fight as it stands.</summary>
    const int Starts = 9; const int MostWins = 4; /* Won more often than this with one order, it is too easy. */
    static readonly int[] Steps = [1, 2, 3, 4, 6, 8, 11, 15];

    readonly Scenario _s; readonly Tuning _t; readonly CancellationToken _stop; int _fights, _ways;
    /// <summary>Roughly how far along it is, from 0 to 1.</summary>
    public float Done { get; private set; }
    public FightJudge(Scenario s, Tuning t, CancellationToken stop = default) { _s = FightMaker.Copy(s); _t = t.Clone(); _stop = stop; }

    public Ruling Rule()
    {
        var (plain, alone, best) = Unsteered(_s); Done = .3f; bool easy = plain > MostWins; var hands = easy ? (Rate: 1f, Plans: new List<BotPlan>()) : ByHand(_s, Plans(_s), true); Done = .6f; var kind = FightMaker.Most(_s, _t);
        Ruling R(Fit f, string says, string does = "", Scenario? better = null) { Done = 1; return new(f, says, does, better, plain / (float)Starts, alone / (float)Starts, hands.Rate, _fights); }
        if (easy)
        {
            string says = plain == Starts ? "Too easy. Attack-move wins." : "Too easy. Attack-move wins more often than not."; if (kind is not { } k) return R(Fit.TooEasy, says);
            foreach (int n in Steps) { Done = MathF.Min(.97f, Done + .05f); if (FightMaker.More(_s, k, n) is not { } m) break; if (Unsteered(m, true).Plain > MostWins / 2) continue; if (ByHand(m, Plans(m), false).Rate <= 0) break; return R(Fit.TooEasy, $"{says} Give them {Count(n, k, "more ")}.", $"Give them {Count(n, k, "more ", true)}", m); }
            // More of them doesn't help, or helps so much that nobody wins. Then it is your side that has too much.
            if (FightMaker.Most(_s, _t, 0) is { } o) foreach (int n in Steps) { Done = MathF.Min(.97f, Done + .05f); if (FightMaker.More(_s, o, -n, 0) is not { } m) break; if (Unsteered(m, true).Plain > MostWins / 2) continue; if (ByHand(m, Plans(m), false).Rate <= 0) break; return R(Fit.TooEasy, $"{says} Take {Count(n, o)} from your side.", $"Take away {Count(n, o, "", true)} of yours", m); }
            return R(Fit.TooEasy, says);
        }
        if (hands.Rate <= 0 && alone == 0)
        {
            string says = $"Too hard. The game tried {_ways} ways to play it, and none won.";
            if (kind is { } k && Fewest(n => FightMaker.More(_s, k, -n)) is var (gone, m)) return R(Fit.TooHard, $"{says} Take away {Count(gone, k)}.", $"Take away {Count(gone, k, "", true)}", m);
            // Taking away the most of what they have doesn't do it. Then your side needs help.
            if (FightMaker.Most(_s, _t, 0) is { } o && Fewest(n => FightMaker.More(_s, o, n, 0)) is var (come, h)) return R(Fit.TooHard, $"{says} Give yourself {Count(come, o, "more ")}.", $"Give yourself {Count(come, o, "more ", true)}", h);
            return R(Fit.TooHard, says);
        }
        string start = plain == 0 ? "Attack-move loses" : $"Attack-move wins only {Times(plain)} in {Starts}"; int tens = Math.Clamp((int)MathF.Round(hands.Rate * 10), 1, 10);
        if (alone >= Starts - 1 && best != null) return R(Fit.Right, $"About right, and on the easy side. {start}, but {best} wins it with nobody steering.");
        if (hands.Rate < .25f) return R(Fit.Right, hands.Rate <= 0 ? $"Hard, but it can be won: {best} did it {Times(alone)} in {Starts}." : $"Hard, but it can be won. {start}, and a good player wins {Times(tens)} in 10.");
        return R(Fit.Right, $"About right. {start}, and a good player wins {(tens == 10 ? "every time" : Times(tens) + " in 10")}.");
    }
    static string Times(int n) => n == 1 ? "once" : $"{n} times";
    /// <summary>The smallest step that lets somebody win without handing it to an attack order. Halving finds it in three or four looks instead of eight.</summary>
    (int N, Scenario S)? Fewest(Func<int, Scenario?> step)
    {
        int lo = 0, hi = Steps.Length - 1; (int, Scenario)? good = null;
        while (lo <= hi)
        {
            int i = (lo + hi) / 2, n = Steps[i]; Done = MathF.Min(.97f, Done + .05f); if (step(n) is not { } m) { hi = i - 1; continue; }
            var (plain, alone, _) = Unsteered(m); if (plain == 0 && alone < 2 && ByHand(m, Plans(m), false).Rate < .3f) { lo = i + 1; continue; } hi = i - 1; if (plain <= MostWins) good = (n, m);
        }
        return good;
    }
    static string Count(int n, UnitKind k, string more = "", bool digits = false) => $"{(digits || n > 12 ? n.ToString() : Words[n])} {more}{(n == 1 ? RuleText.TypeNoun(k) : RuleText.TypeNames(k))}";
    static readonly string[] Words = ["no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve"];

    /// <summary>Wins out of <see cref="Starts"/> with one attack order for each squad: as the squads start, and with the best of the packages.</summary>
    (int Plain, int Alone, string? Best) Unsteered(Scenario s, bool plainOnly = false)
    {
        var tries = new List<Package?> { null }; if (!plainOnly) tries.AddRange(s.Given.Take(FightMaker.MostGiven)); var won = new int[tries.Count];
        SideWork.For(tries.Count * Starts, i => { if (AttackMove(s, tries[i / Starts], i % Starts)) Interlocked.Increment(ref won[i / Starts]); }, _stop);
        int best = 0; for (int i = 1; i < won.Length; i++) if (best == 0 || won[i] > won[best]) best = i; return (won[0], best == 0 ? 0 : won[best], best == 0 ? null : tries[best]!.Name);
    }

    /// <summary>One attack order and no hands. With a ring to hold, the order is to go and stand in it.</summary>
    bool AttackMove(Scenario s, Package? p, int start)
    {
        Interlocked.Increment(ref _fights); var ps = s.Squads.Select(q => q.Team == 0 && q.Kind.IsSoldier() && p != null && LabFight.Fit(p, q.Kind) >= 0 ? p : q.Package).ToArray();
        if (!s.Holds) return new LabFight(s).With(ps).Run(_t, (ulong)start, null, _stop).Won;
        var w = s.Build(_t, (ulong)start + 1, start == 0 ? 0 : LabFight.Shift, q => ps[s.Squads.FindIndex(x => ReferenceEquals(x, q))]);
        while (w.Winner < 0)
        {
            if (w.Tick % 15 == 0) { _stop.ThrowIfCancellationRequested(); var at = s.SpotAt(w.Time); var off = w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && u.Order.Kind == OrderKind.Idle && Vector2.Distance(u.Pos, at) > s.SpotSize * .8f).Select(u => u.Id).ToArray(); if (off.Length > 0) w.Issue(new(0, OrderKind.Attack, off, at)); }
            w.Step();
        }
        return w.Winner == 0;
    }

    // ------------------------------------------------------------------ a good player

    static int[] Keys(Scenario s) => s.Squads.Where(q => q.Team == 0 && q.Kind.IsSoldier()).Select(q => HumanBot.KeyOf(q.Group, q.Kind, false)).Distinct().ToArray();
    /// <summary>What a person would try first: each package or none, giving ground, standing or closing in.</summary>
    static List<BotPlan> Plans(Scenario s)
    {
        var all = new List<BotPlan>(); var keys = Keys(s); int given = Math.Min(FightMaker.MostGiven, s.Given.Count);
        for (int g = -1; g < given; g++) foreach (var step in new[] { StepWay.Back, StepWay.None, StepWay.Forward })
            all.Add(new() { Goal = s.HasObjective, Step = step, Use = g < 0 ? new Dictionary<int, PackageUse>() : keys.ToDictionary(k => k, _ => new PackageUse(g)) });
        all.Add(all[0] with { Focus = FocusOn.Dangerous }); all.Add(all[0] with { Together = false }); all.Add(all[0] with { Wait = true });
        // With a base, what comes out of it matters as much as how it fights.
        if (s.Economy) foreach (var train in World.FromBarracks.Take(4)) foreach (bool first in new[] { false, true }) all.Add(all[0] with { Train = train, BaseFirst = first });
        return all;
    }
    static float Score(World w, float strength) => w.Winner == 0 ? 1 : .8f * (1 - Math.Clamp(w.Units.Where(u => u.Team == 1 && u.Kind.IsSoldier()).Sum(u => u.S.Cost * u.HpShare) / MathF.Max(1, strength), 0, 1));

    /// <summary>Tries every plan, changes the best ones a little and tries again, then plays the best of all ten times. Returns how often that one won.</summary>
    /// <param name="hard">Keep looking when nothing has won yet.</param>
    (float Rate, List<BotPlan> Plans) ByHand(Scenario s, List<BotPlan> plans, bool hard)
    {
        float strength = s.Squads.Where(q => q.Team == 1 && q.Kind.IsSoldier()).Sum(q => q.Count * _t[q.Kind].Cost); var keys = Keys(s); int given = Math.Min(FightMaker.MostGiven, s.Given.Count); var tried = new List<(BotPlan P, float V)>(); var next = plans; var r = new Random(7);
        for (int round = 0; round < (hard ? 4 : 2); round++)
        {
            if (hard) _ways += next.Count;
            var got = new float[next.Count]; var now = next; SideWork.For(now.Count, i => { Interlocked.Increment(ref _fights); got[i] = Score(HumanBot.Play(s, _t, BotSkill.Good, now[i], 100 + i), strength); }, _stop); tried.AddRange(now.Zip(got)); tried = tried.OrderByDescending(x => x.V).Take(6).ToList();
            // A few plans that win are enough to go on. Otherwise the most promising ones are changed a little.
            if (tried.Count(x => x.V >= 1) >= (hard ? 3 : 1)) break; next = Enumerable.Range(0, 20).Select(i => tried[i % tried.Count].P.Mutate(r, keys, given, s.Economy)).ToList();
        }
        var best = tried.Where(x => x.V >= 1).Take(3).Select(x => x.P).ToList(); if (best.Count == 0) return (0, best); const int each = 10; var won = new int[best.Count];
        SideWork.For(best.Count * each, i => { Interlocked.Increment(ref _fights); if (HumanBot.Play(s, _t, BotSkill.Good, best[i / each], 500 + i % each).Winner == 0) Interlocked.Increment(ref won[i / each]); }, _stop); return (won.Max() / (float)each, best);
    }
}
