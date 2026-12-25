using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>What a mark on a squad's line stands for.</summary>
public enum MarkKind { Package, Move, Attack, Patrol, Click, Stop, Hold, Ability }

/// <summary>One thing the player did for one squad: a key, a click, or several quick clicks that meant the same.</summary>
public sealed class OrderMark
{
    /// <summary>Its number, which it keeps wherever it is moved to; which of the fight's squads it was for; and the tick it was given on.</summary>
    public readonly int No, Squad, Given;
    public MarkKind Kind { get; private set; } /* For a package key: the package as the player had it, or null for none. */ public Package? Package { get; private set; }
    /// <summary>What was done, in a few words: "move", "click the jammer", or the name of a package.</summary>
    public string Words { get; private set; } = ""; public int Clicks { get; private set; }
    /// <summary>A key does it all. Everything else ends in a click on the ground or on somebody.</summary>
    public bool IsKey => Kind is MarkKind.Package or MarkKind.Stop or MarkKind.Hold;

    /// <summary>Where it sent the squad, if it was not a key, and on whom, if it was a click on somebody.</summary>
    public Vector2? Where => IsKey || Shares.Count == 0 ? null : Shares[^1].Place; public int Target => IsKey ? 0 : _target;

    /// <summary>One squad's share of one entry in the log.</summary>
    /// <param name="Whole">Everybody the squad had left got it. At another moment it is for everybody it has then.</param>
    internal readonly record struct Share(int Entry, int[] Units, bool Whole, Vector2 Place);
    internal readonly List<Share> Shares = new(); int _last, _target; Vector2 _place; bool _after;
    internal OrderMark(int no, int squad, int given) { (No, Squad, Given) = (no, squad, given); }

    /// <summary>Clicks closer together than this, on nearly the same place, are one order: hands click more often than they decide.</summary>
    const int Quick = World.Rate; const float Near = 2.5f;
    /// <summary>Takes in one more entry of the log, if it says the same again or replaces what this mark said at the very same moment.</summary>
    internal bool Add(int tick, Command c, Share s, MarkKind kind, bool after, string words)
    {
        if (Shares.Count > 0)
        {
            bool same = kind == Kind && after == _after && kind switch { MarkKind.Package => ReferenceEquals(c.Package, Package) || c.Package?.ToJson() == Package?.ToJson(), MarkKind.Click => c.Target == _target, MarkKind.Stop or MarkKind.Hold => true, MarkKind.Ability => c.Target == _target && Vector2.Distance(s.Place, _place) <= Near && words == Words, _ => Vector2.Distance(s.Place, _place) <= Near };
            bool instead = tick == Given && !after && kind != MarkKind.Ability && Kind != MarkKind.Ability && Shares.TrueForAll(x => x.Units.All(s.Units.Contains)); if (!(same && tick - _last <= Quick) && !instead) return false;
        }
        Shares.Add(s); Clicks++; (_last, _target, _place, _after, Kind, Words, Package) = (tick, c.Target, s.Place, after, kind, words, c.Package); return true;
    }
}

/// <summary>
/// The orders of a fight that was played, as marks on a line for each squad, which can be moved to another moment or left out.
/// Whatever is not touched stays exactly as it was given, so with nothing moved the fight comes out the same to the last step.
/// </summary>
public sealed class OrderMarks
{
    /// <summary>By their number, which is the order they were given in. What a squad was given before the fight began is how it starts, and has no mark.</summary>
    public readonly IReadOnlyList<OrderMark> All; readonly Played _real; readonly Dictionary<int, int[]> _squads;
    OrderMarks(Played real, List<OrderMark> all, Dictionary<int, int[]> squads) { (_real, All, _squads) = (real, all, squads); }

    /// <summary>Plays the fight through once, as it really went, to see whom each order reached.</summary>
    public static OrderMarks Of(LabFight f, Tuning t)
    {
        var real = f.Played?.Real ?? f.Played ?? throw new ArgumentException("Nobody played this fight."); var all = new List<OrderMark>(); var last = new Dictionary<(int Squad, bool Package), OrderMark>(); int i = 0;
        // With the packages as they were then, whatever has been changed since.
        var r = new LabRun(new LabFight(f.Scenario, null, LabOrder.AsPlayed) { Played = real }, t.Clone(), 0) { Handed = (_, _, _) => { } };
        while (i < real.Log.Count && !r.Over) { for (; i < real.Log.Count && real.Log[i].Tick <= r.W.Tick; i++) Read(real.Log[i].Tick, real.Log[i].Cmd); r.Step(); }
        return new(real, all, r.SquadOf.GroupBy(x => x.Value).ToDictionary(g => g.Key, g => g.Select(x => x.Key).Order().ToArray()));

        void Read(int tick, Command c)
        {
            if (c.Team != 0 || (c.SetsPackage && tick == 0) || new OrderBook.Line(tick, c, [], default).ForBase) return;
            foreach (var g in c.Units.Where(id => r.W.Get(id) is { } u && u.Kind.IsSoldier() && r.SquadOf.ContainsKey(id)).GroupBy(id => r.SquadOf[id]))
            {
                var us = g.ToArray(); var one = r.W.Get(us[0])!; var foe = c.Target != 0 ? r.W.GetAny(c.Target) : null; bool after = c.Queue && us.Any(id => r.W.Get(id)!.Order.Kind != OrderKind.Idle);
                var kind = c.SetsPackage ? MarkKind.Package : c.Kind switch { OrderKind.Move => MarkKind.Move, OrderKind.Attack => c.Loop ? MarkKind.Patrol : MarkKind.Attack, OrderKind.AttackUnit => MarkKind.Click, OrderKind.Hold => MarkKind.Hold, OrderKind.Ability => MarkKind.Ability, _ => MarkKind.Stop };
                var share = new OrderMark.Share(i, us, r.W.Units.TrueForAll(u => !u.Alive || r.SquadOf.GetValueOrDefault(u.Id, -1) != g.Key || us.Contains(u.Id)), kind == MarkKind.Click && foe != null ? foe.Pos : c.Point);
                string words = (after ? "then " : "") + kind switch
                {
                    MarkKind.Package => c.Package?.Name ?? "Manual", MarkKind.Click => $"click {(foe == null ? "an enemy" : foe.IsCaptain ? "the captain" : "the " + foe.Kind.ToString().ToLowerInvariant())}",
                    MarkKind.Ability => one.Kind switch { UnitKind.Keg => "send a keg", UnitKind.Harpooner => "throw a hook", UnitKind.Medic => "stay with a friend", _ => one.FieldWanted ? "lower the field" : "raise the field" }, _ => kind.ToString().ToLowerInvariant()
                };
                if (last.TryGetValue((g.Key, c.SetsPackage), out var m) && m.Add(tick, c, share, kind, after, words)) continue;
                all.Add(last[(g.Key, c.SetsPackage)] = m = new(all.Count, g.Key, tick)); m.Add(tick, c, share, kind, after, words);
            }
        }
    }

    /// <summary>Where a mark stands with these changes: its tick, or minus one if it is left out.</summary>
    public int At(int no, IReadOnlyDictionary<int, int>? moves) => moves != null && moves.TryGetValue(no, out int to) ? to : All[no].Given;

    /// <summary>The orders with some of the marks at other moments, or left out.</summary>
    /// <param name="moves">By the number of a mark: the tick it is to be given on, or minus one for never.</param>
    public Played With(IReadOnlyDictionary<int, int>? moves)
    {
        var to = (moves ?? new Dictionary<int, int>()).Where(x => x.Value != All[x.Key].Given).ToDictionary(x => x.Key, x => x.Value); if (to.Count == 0) return _real;
        var taken = new Dictionary<int, HashSet<int>>(); var log = new List<(int Tick, int Entry, Command Cmd, bool Moved)>();
        foreach (var (no, tick) in to) foreach (var s in All[no].Shares)
        {
            if (!taken.TryGetValue(s.Entry, out var gone)) taken[s.Entry] = gone = new(); gone.UnionWith(s.Units); if (tick < 0) continue;
            var (was, c) = _real.Log[s.Entry]; log.Add((Math.Max(0, was + tick - All[no].Given), s.Entry, c with { Units = s.Whole ? _squads[All[no].Squad] : s.Units, Point = c.Kind == OrderKind.AttackUnit ? s.Place : c.Point }, true));
        }
        // An order to two squads of which one is moved stays where it was for the other.
        for (int i = 0; i < _real.Log.Count; i++) { var (tick, c) = _real.Log[i]; if (!taken.TryGetValue(i, out var gone)) log.Add((tick, i, c, false)); else if (c.Units.Where(id => !gone.Contains(id)).ToArray() is { Length: > 0 } rest) log.Add((tick, i, c with { Units = rest }, false)); }
        var now = log.OrderBy(x => x.Tick).ThenBy(x => x.Entry).ToList(); return new(now.Select(x => (x.Tick, x.Cmd)).ToArray(), _real.End) { Real = _real, Moves = to, Moved = Enumerable.Range(0, now.Count).Where(i => now[i].Moved).ToHashSet() };
    }
    /// <summary>Which squad is handed which package on which tick, by these orders.</summary>
    internal IEnumerable<(int Squad, Package Package, int Tick)> Handed(Played p) => p.Log.Where(x => x.Cmd is { Team: 0, SetsPackage: true, Package: not null }).SelectMany(x => _squads.Where(s => x.Cmd.Units.Any(s.Value.Contains)).Select(s => (s.Key, x.Cmd.Package!, x.Tick)));
    /// <summary>What an order comes to at another moment. Nobody can click on an enemy who is dead or out of sight by then, so that becomes an attack on the place where they stood.</summary>
    internal static Command Fits(World w, Command c) => c.Kind == OrderKind.AttackUnit && !(w.Get(c.Target) is { } foe && w.SeenBy(0).Contains(foe)) ? c with { Kind = OrderKind.Attack, Target = 0 } : c;

    // ---------------------------------------------------------------- every moment

    /// <summary>The moments worth trying for an order, in seconds: whole seconds before and after where it stands, which is one of them itself.</summary>
    public static float[] Moments(int now, int end, int most = 30)
    {
        int before = now / World.Rate, after = Math.Max(0, (end - now) / World.Rate); if (before + after >= most) { after = Math.Min(after, Math.Max(most / 3, most - 1 - before)); before = Math.Min(before, most - 1 - after); }
        return Enumerable.Range(-before, before + after + 1).Select(k => now / (float)World.Rate + k).ToArray();
    }
    public static int Tick(float seconds) => (int)MathF.Round(seconds * World.Rate); public static string Clock(float seconds) => $"{(int)(seconds + .001f) / 60}:{(int)(seconds + .001f) % 60:00}";

    /// <summary>Plays the same varied starts with one order given at each of these moments, and everything else as it stands.</summary>
    /// <param name="seconds">The moments. One below zero stands for leaving the order out, and has to come first.</param>
    public Sweep Try(LabFight f, Tuning t, int no, float[] seconds, int runs = 100)
    {
        int now = At(no, f.Played!.Moves);
        return new(seconds.Select(s => { var x = f.Snapshot(); x.Give(this, new Dictionary<int, int>(f.Played.Moves) { [no] = s < 0 ? -1 : Tick(s) }); return x; }).ToArray(), t, seconds, runs, Array.FindIndex(seconds, s => s < 0 ? now < 0 : Tick(s) == now), true);
    }

    /// <summary>What trying every moment showed, and no more than that: when it wins, how that compares with when it was given, and with leaving it out.</summary>
    /// <param name="now">The moment it is given at, in seconds. Below zero, it is left out now.</param>
    public string Verdict(Sweep s, int no, float now)
    {
        string what = All[no].IsKey ? "key" : "click"; int n = s.Values.Length, first = s.Values[0] < 0 ? 1 : 0, at = Array.FindIndex(s.Values, v => MathF.Abs(v - now) < .001f), best = Enumerable.Range(first, n - first).MaxBy(v => (s.Pass(v).Rate, s.Health(v))); var won = Enumerable.Range(0, n).Select(v => (int)MathF.Round(s.Pass(v).Rate * 100)).ToArray(); var good = s.AsGood;
        bool gone = now < 0; string you = gone ? "It is left out now" : $"{(Tick(now) == All[no].Given ? "You gave it" : "You have it")} at {Clock(now)}"; if (first == 1 && s.Beats(0, best)) return $"Leaving this {what} out wins {won[0]} of 100, more than giving it at any moment. {you}{(at < 0 || gone ? "" : $", which wins {won[at]}")}.";
        if (won.Max() <= 2) return $"Hardly any run goes well at any moment, so the moment of this {what} isn't what decides the fight."; if (won.Min() >= 98) return first == 1 ? $"It goes well at any moment, and without this {what} too." : $"This {what} works at any moment here, so it hardly matters when you give it.";
        if (won.Min() == won.Max()) return $"This {what} makes no difference here: any moment wins {won[0]} of 100{(first == 1 ? ", and so does leaving it out" : "")}.";
        if (good.Length == n) return "No moment is clearly better than another. The differences here could be luck.";
        // The best moment, with its neighbours for as long as they do about as well.
        int from = best, to = best; while (from > first && won[from - 1] >= won[best] - 5) from--; while (to < n - 1 && won[to + 1] >= won[best] - 5) to++;
        string when = from == to ? $"at {Clock(s.Values[from])}" : to == from + 1 ? $"at {Clock(s.Values[from])} or {Clock(s.Values[to])}" : $"from {Clock(s.Values[from])} to {Clock(s.Values[to])}";
        return $"This {what} {when} wins {won[from..(to + 1)].Min()}{(from == to ? "" : " or more")} of 100." + (at < 0 ? "" : at >= from && at <= to ? $" {you}, which is as good as any." : $" {you}, which wins {won[at]}{(good.Contains(at) ? ". That could still be luck" : "")}.") + (first == 0 || gone ? "" : $" Without it: {won[0]}%{(good.Contains(0) ? ", about as good" : "")}.");
    }
}
