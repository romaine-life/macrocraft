using System.Collections.Concurrent;
namespace Macrocraft.Sim;

/// <summary>One time the player gave somebody another package. A key that was held and let go is one change, and so is a key that was hit twice.</summary>
/// <param name="Squads">The squads it changed, by the numbers they had then.</param>
/// <param name="Who">Whom it was for, in words. Empty when there is only one squad it could have been.</param>
public sealed record PackageChange(int Tick, Package? Package, int[] Squads, string Who)
{
    /// <summary>Everybody it changed. Their numbers may have been given to others by the end.</summary>
    public IReadOnlySet<int> Units { get; internal init; } = new HashSet<int>();
    /// <summary>The orders in the book that belong to it.</summary>
    internal readonly HashSet<int> Lines = new();
    /// <summary>The shooting had begun for them, so it was a change of plan. Before that it is only how they went in.</summary>
    public bool Late { get; internal set; }
    public string Name => Package?.Name ?? "Manual"; public string InWords => $"{Name}{Who} at {Story.Clock(Tick)}";
}

/// <summary>What won a fight: a sentence that says what it was, and one that says what was tried to prove it.</summary>
/// <param name="Named">The changes it is about, first one first. Empty when it is about something else.</param>
public sealed record WonWith(string What, string Proof, IReadOnlyList<PackageChange> Named) { public string Text => $"{What} {Proof}"; /// <summary>The moment to look at, or -1 if there is no single one.</summary>
    public int At => Named.Count > 0 ? Named[0].Tick : -1; }

/// <summary>
/// Answers one question about a fight that was won: what won it? It takes away one change of package at a time, plays the fight again, and sees whether it is lost.
/// Everything else the player did stays the same; see <see cref="Echo"/> for what that means once the fight goes another way.
/// What is only true in the one fight that was played does not count. When everybody is nudged a little, it has to be won with the change and lost without it, in most of the copies.
/// If no change decided it, the packages as a whole are taken away, and then what the player did by hand. If that proves nothing either, it says nothing.
/// </summary>
public sealed class WonBy(OrderBook book)
{
    /// <summary>At most this many changes are tried, the latest ones.</summary>
    public const int Most = 12;
    /// <summary>Seconds after which it gives up. Nobody waits for it, but by then the player has read the card.</summary>
    public const float Patience = 3;
    const int Slack = LastChance.Slack, Copies = LastChance.Copies, Enough = LastChance.Enough, Threads = 4;

    /// <summary>The same fight without some of its orders.</summary>
    /// <param name="Bare">Nobody has a package, not even the one they came with.</param>
    sealed record Without(IReadOnlySet<int> Lines, int From, bool Bare = false) { public bool Lost, Open; /// <summary>The tick at which it is not played any further.</summary>
        public int Cap; }

    public readonly OrderBook Book = book; /// <summary>Everything that was a change, also before the shooting began.</summary>
    public readonly List<PackageChange> Changes = new();
    public int Fights; /// <summary>There was not enough time.</summary>
    public bool GaveUp { get; private set; } /// <summary>The fight did not come out the way it was played, so there is no saying.</summary>
    public bool Differs { get; private set; }
    readonly Dictionary<int, World> _at = new(); readonly ConcurrentDictionary<(int, int), int> _with = new(); readonly ConcurrentBag<Map> _maps = new(); readonly List<string> _wentIn = new(); CancellationToken _stop; int _cap, _limit;

    /// <summary>What won the fight, or null if nothing could be proven. The same fight always gives the same answer, unless time runs out.</summary>
    public WonWith? Look(CancellationToken stop = default, float seconds = Patience)
    {
        using var late = new CancellationTokenSource(TimeSpan.FromSeconds(seconds)); using var either = CancellationTokenSource.CreateLinkedTokenSource(stop, late.Token); _stop = either.Token;
        try { return Find(); } catch (OperationCanceledException) when (!stop.IsCancellationRequested) { GaveUp = true; return null; } finally { _at.Clear(); _maps.Clear(); }
    }

    WonWith? Find()
    {
        if (!Book.Read(_stop)) { Differs = true; return null; } if (Book.Winner != 0) return null;
        var s = Book.Fight; _limit = (int)((s.SurviveFor > 0 ? s.SurviveFor : s.TimeLimit) * World.Rate) + 2; _cap = Math.Min(_limit, s.SurviveFor > 0 ? _limit : Book.End + 60 * World.Rate); Walk();

        var changes = Changes.Where(c => c.Late).ToList(); var each = changes.TakeLast(Most).Select(c => Leave(c.Lines)).ToList();
        var together = changes.Count > 1 ? Leave(changes.SelectMany(c => c.Lines)) : null;
        var packs = Leave(Book.Lines.Select((l, i) => (l, i)).Where(x => IsPackage(x.l)).Select(x => x.i), true); if (_wentIn.Count == 0 && packs.Lines.Count == 0) packs = null;
        var hands = Leave(Book.Lines.Select((l, i) => (l, i)).Where(x => x.l.Cmd.Team == 0 && x.l.Hands && !x.l.Cmd.SetsPackage).Select(x => x.i)); if (hands.Lines.Count == 0) hands = null;

        // First the fight just as it was. Most of these are won all the same, and then there is nothing more to ask.
        var all = each.Append(together).Append(packs).Append(hands).OfType<Without>().ToList(); Each(all.Count, i => Try(all[i], _cap));
        // Some are not over a minute later: nobody dies any more, and only the clock will end them. That is lost too, but it takes longer to see.
        var open = each.Append(together).OfType<Without>().Where(x => x.Open).ToList(); Each(open.Count, i => Try(open[i], _limit));
        var sure = Sure(each); var won = changes.TakeLast(Most).Where((_, i) => sure[i]).ToList();
        if (won.Count == 1) return new($"{won[0].InWords} won this.", "Without it you lose.", won);
        if (won.Count == 2) return new($"{won[0].InWords} and {won[1].InWords} won this.", "Without either one you lose.", won);
        if (won.Count > 2) return new($"{Count(won.Count)} package changes won this.", "Leave out any one and you lose.", won);
        if (Holds(together)) return new("Your package changes won this together.", "No single one decided it.", changes);
        if (Holds(packs))
        {
            var names = _wentIn.Concat(changes.Select(c => c.Package?.Name)).OfType<string>().Distinct().ToList();
            return names.Count == 1 ? new($"{names[0]} won this.", "The same orders without it lose.", []) : new($"{(names.Count == 2 ? $"{names[0]} and {names[1]}" : "Your packages")} won this.", "The same orders without them lose.", []);
        }
        return Holds(hands) ? new("Your own orders won this.", packs == null ? "Attacking alone loses." : "The packages alone lose.", []) : null;
    }
    static string Count(int n) => n switch { 3 => "Three", 4 => "Four", 5 => "Five", 6 => "Six", 7 => "Seven", 8 => "Eight", 9 => "Nine", 10 => "Ten", 11 => "Eleven", _ => "Twelve" };

    // ---------------------------------------------------------------- what the player did

    static bool IsPackage(OrderBook.Line l) => l.Cmd.Team == 0 && l.Cmd.SetsPackage && !l.ForBase;
    /// <summary>The order that gives back what a squad had before a held package key. The game marks it when the key comes up.</summary>
    public static bool GivesBack(Command c) => c.SetsPackage && c.Loop;
    /// <summary>The orders that gave something back, and the held keys that were over with it. That is more than one if the next key was down already when the first came up. Such an order is left out only together with all of them.</summary>
    readonly List<(int Line, HashSet<PackageChange> Over)> _back = new();
    static int Before(int tick) => Math.Max(0, tick - Slack); Without Leave(IEnumerable<int> lines, bool bare = false) { var set = lines.ToHashSet(); foreach (var (line, over) in _back) if (over.All(c => c.Lines.IsSubsetOf(set))) set.Add(line); return new(set, bare || set.Count == 0 ? 0 : Before(set.Min(i => Book.Lines[i].Tick)), bare); }

    /// <summary>Goes through the fight as it was: finds the changes, and keeps a copy of it from shortly before everything that may be left out.</summary>
    void Walk()
    {
        var keep = Book.Lines.Where(l => IsPackage(l) || l.Cmd.Team == 0 && l.Hands).Select(l => Before(l.Tick)).Append(0).ToHashSet(); int i = 0; var w = Book.Fight.Build(Book.Tuning); var echo = new Echo(Book, 0);
        var met = new HashSet<int>(); /* everybody who has hit somebody or been hit */ var by = new Dictionary<int, List<PackageChange>>(); /* What each unit was changed to, one after the other. A key that comes up goes back along this. */ var now = new Dictionary<int, Package?>();
        while (w.Winner < 0)
        {
            if (keep.Contains(w.Tick)) { _stop.ThrowIfCancellationRequested(); _at[w.Tick] = w.Fork(w.Map); }
            now.Clear(); for (; i < Book.Lines.Count && Book.Lines[i].Tick <= w.Tick; i++) if (IsPackage(Book.Lines[i])) See(i, Book.Lines[i].Cmd);
            echo.Give(w); w.Step(); foreach (var e in w.Events) if (e.Kind is EvKind.Hit or EvKind.Blocked) { Meet(e.Unit); Meet(e.Other); }
        }
        // Soldiers without a number count as one more squad.
        IEnumerable<int> SquadsOf(int id) => Book.At(w.Tick).Where(g => g.Value.Contains(id)).Select(g => g.Key).DefaultIfEmpty(OrderBook.Loose); bool Met(int squad) => met.Any(id => SquadsOf(id).Contains(squad)); Package? On(Unit u) => now.TryGetValue(u.Id, out var p) ? p : u.Queue.FindLastIndex(o => o.Kind == OrderKind.Swap) is var q and >= 0 ? u.Queue[q].Package : u.Package;
        void Meet(int id)
        {
            if (met.Contains(id) || w.GetAny(id) is not { Team: 0 } u || !u.Kind.IsSoldier()) return;
            foreach (int g in SquadsOf(id)) if (!Met(g)) foreach (var x in w.Units) if (x.Team == 0 && x.Package is { } p && SquadsOf(x.Id).Contains(g) && !_wentIn.Contains(p.Name)) _wentIn.Add(p.Name); met.Add(id);
        }
        void See(int at, Command c)
        {
            var us = c.Units.Select(id => w.Get(id)).OfType<Unit>().Where(u => u.Team == 0 && u.Kind.IsSoldier()).ToList(); var changed = us.Where(u => !Book.Same(On(u), c.Package)).ToList(); bool late = changed.Any(u => SquadsOf(u.Id).Any(Met));
            if (GivesBack(c) && changed.Where(u => by.ContainsKey(u.Id)).ToList() is { Count: > 0 } held)
            {
                var over = new HashSet<PackageChange>(); foreach (var u in held) { var x = by[u.Id]; int n = x.Take(x.Count - 1).ToList().FindLastIndex(y => Book.Same(y.Package, c.Package)) + 1; over.UnionWith(x.Skip(n)); if (n > 0) x.RemoveRange(n, x.Count - n); else by.Remove(u.Id); }
                foreach (var h in over) h.Late |= late; _back.Add((at, over));
            }
            // Hitting a key again changes nothing. It belongs to the press before it, or leaving that one out would only make it later.
            else if (changed.Count == 0) foreach (var u in us) { if (by.TryGetValue(u.Id, out var x)) x[^1].Lines.Add(at); }
            else
            {
                var x = new PackageChange(Book.Lines[at].Tick, c.Package, changed.SelectMany(u => SquadsOf(u.Id)).Where(g => g != OrderBook.Loose).Distinct().Order().ToArray(), Who(w, changed, u => Book.Same(On(u), c.Package))) { Late = late, Units = changed.Select(u => u.Id).ToHashSet() }; x.Lines.Add(at); Changes.Add(x);
                foreach (var u in changed) if (by.TryGetValue(u.Id, out var all)) all.Add(x); else by[u.Id] = [x];
            }
            foreach (var u in us) now[u.Id] = c.Package;
        }
    }

    /// <summary>Whom a change was for, the way the player thinks of them.</summary>
    string Who(World w, List<Unit> changed, Func<Unit, bool> had)
    {
        var ids = changed.Select(u => u.Id).ToHashSet(); var mine = w.Units.Where(u => u.Team == 0 && u.Alive && u.Kind.IsSoldier()).ToList(); var squads = Book.At(w.Tick).Where(g => g.Value.Any(id => w.GetAny(id) is { Team: 0 } u && u.Kind.IsSoldier())).ToList();
        bool Left(Unit u) => !ids.Contains(u.Id) && !had(u); bool several = squads.Count > 1 || mine.Any(u => !squads.Exists(g => g.Value.Contains(u.Id)));
        if (!several) return mine.Exists(Left) ? " for part of your squad" : "";
        var touched = squads.Where(g => g.Value.Overlaps(ids)).OrderBy(g => g.Key).ToList(); var whole = touched.Where(g => !mine.Exists(u => g.Value.Contains(u.Id) && Left(u))).ToList();
        if (whole.Count > 0 && changed.TrueForAll(u => whole.Exists(g => g.Value.Contains(u.Id)))) return whole.Count == 1 ? $" for squad {whole[0].Key}" : !mine.Exists(Left) ? " for everyone" : $" for squads {string.Join(", ", whole.SkipLast(1).Select(g => g.Key))} and {whole[^1].Key}";
        return !mine.Exists(Left) ? " for everyone" : touched.Count == 1 && changed.TrueForAll(u => touched[0].Value.Contains(u.Id)) ? $" for part of squad {touched[0].Key}" : " for some of your units";
    }

    // ---------------------------------------------------------------- playing it again

    /// <summary>On a few threads and no more, because the game has the PC first.</summary>
    void Each(int count, Action<int> work) { int next = -1; SideWork.For(Math.Min(count, Math.Min(SideWork.Threads, Threads)), _ => { int i; while ((i = Interlocked.Increment(ref next)) < count) { _stop.ThrowIfCancellationRequested(); work(i); } }, _stop); }
    /// <summary>Which of them lose the fight for certain: just as it was, and when everybody is nudged a little, while the same nudged fights are won with nothing left out.</summary>
    bool[] Sure(IReadOnlyList<Without> all)
    {
        var good = new int[all.Count * 2]; var bad = new int[all.Count * 2]; var jobs = all.SelectMany((x, i) => Enumerable.Range(1, Copies).SelectMany(c => new[] { (x, c, At: i * 2, With: false), (x, c, At: i * 2 + 1, With: true) })).Where(j => j.x.Lost).OrderBy(j => j.c).ToList();
        bool In(int i) => Volatile.Read(ref good[i]) >= Enough; bool Out(int i) => Volatile.Read(ref bad[i]) > Copies - Enough;
        // Once enough of them agree, or too many do not, the rest cannot change the answer.
        Each(jobs.Count, n => { var (x, c, at, with) = jobs[n]; if (!In(at) && !Out(at) && !Out(at ^ 1)) Interlocked.Increment(ref (Play(x, c, with) == (with ? 0 : 1) ? good : bad)[at]); });
        return all.Select((x, i) => x.Lost && In(i * 2) && In(i * 2 + 1)).ToArray();
    }
    bool Holds(Without? x) { if (x is { Open: true }) Try(x, _limit); return x is { Lost: true } && Sure([x])[0]; }
    void Try(Without x, int cap) { x.Cap = cap; int winner = Play(x, 0, false); x.Lost = winner == 1; x.Open = winner < 0 && cap < _limit; }

    static readonly Command Nothing = new(0, OrderKind.Idle, []);
    /// <summary>Plays the fight out from a third of a second before the first thing that may be left out, and says who won. A copy above zero has everybody nudged there, always the same way, whether anything is left out or not.</summary>
    int Play(Without x, int copy, bool with)
    {
        if (with && _with.TryGetValue((x.From, copy), out int known)) return known;
        if (!_maps.TryTake(out var map)) map = new(Book.Fight.Width, Book.Fight.Height, Book.Fight.Walls); var w = _at[x.From].Fork(map); var echo = new Echo(Book, w.Tick, leave: with ? null : x.Lines); Interlocked.Increment(ref Fights);
        // From a nudge on it is another fight, so every order is given by what it meant.
        if (copy > 0) { LastChance.Shift(w, copy); echo.Took(Nothing); }
        for (int cap = with ? _cap : x.Cap; w.Winner < 0 && w.Tick < cap;)
        {
            echo.Give(w); if (x.Bare && !with && w.Units.Where(u => u.Team == 0 && u.Package != null).Select(u => u.Id).ToArray() is { Length: > 0 } on) w.Issue(new(0, OrderKind.Idle, on, SetsPackage: true));
            w.Step(); if ((w.Tick & 63) == 0) _stop.ThrowIfCancellationRequested();
        }
        _maps.Add(map); if (with) _with[(x.From, copy)] = w.Winner; return w.Winner;
    }
}

/// <summary>Which packages a squad was on, one after the other, read from a recording: for its row on the result and its strip in the replay.</summary>
public static class PackageRuns
{
    /// <param name="From">The first frame of it.</param><param name="To">The first frame after it.</param>
    public readonly record struct Run(int From, int To, Package? Package) { public string Name => Package?.Name ?? "Manual"; }

    /// <summary>What most of the squad was on at every moment, for as long as somebody of it was alive.</summary>
    public static List<Run> Of(Recording rec, Func<UnitFrame, bool> ours, int end = int.MaxValue)
    {
        var all = new List<Run>(); var n = new Dictionary<string, (int N, Package? P)>(); end = Math.Min(end, rec.Frames.Count);
        for (int i = 0; i < end; i++)
        {
            n.Clear(); foreach (var u in rec.Frames[i].Units) if (u.Team == 0 && ours(u)) { string k = u.Package?.Name ?? ""; n[k] = (n.GetValueOrDefault(k).N + 1, u.Package); }
            if (n.Count == 0) continue; var most = n.Count == 1 ? n.First().Value.P : n.OrderByDescending(x => x.Value.N).ThenBy(x => all.Count > 0 && x.Key == (all[^1].Package?.Name ?? "") ? 0 : 1).First().Value.P;
            if (all.Count > 0 && all[^1].To == i && all[^1].Package?.Name == most?.Name) all[^1] = all[^1] with { To = i + 1 }; else all.Add(new(i, i + 1, most));
        }
        return all;
    }

    /// <summary>"Kite, then Press at 0:15": what a squad was on when the shooting began, and what it was given after that. Shorter ways to say it follow, for where there is less room.</summary>
    /// <param name="began">The package it had when the shooting began, by name. Empty for none.</param>
    public static string[] Words(Recording rec, int tag, out string began)
    {
        var ids = new HashSet<int>(); int met = -1; for (int i = 0; i < rec.Frames.Count && met < 0; i++) { foreach (var u in rec.Frames[i].Units) if (u.Team == 0 && u.Tag == tag && u.Kind.IsSoldier()) ids.Add(u.Id); foreach (var e in rec.Frames[i].Events) if (e.Kind is EvKind.Hit or EvKind.Blocked && (ids.Contains(e.Unit) || ids.Contains(e.Other))) { met = i; break; } }
        var runs = Of(rec, u => u.Tag == tag && u.Kind.IsSoldier()); began = ""; if (runs.Count == 0) return ["Manual"]; int first = met < 0 ? runs.Count - 1 : Math.Max(0, runs.FindLastIndex(r => r.From <= met)), more = runs.Count - first - 2; string a = runs[first].Name; began = runs[first].Package?.Name ?? ""; if (more < 0) return [a];
        string b = runs[first + 1].Name, at = Story.Clock(rec.Frames[runs[first + 1].From].Tick), rest = more > 0 ? $" and {more} more" : ""; return [$"{a}, then {b} at {at}{rest}", $"{a}, then {b}{rest}", $"{a} and {more + 1} more"];
    }
}
