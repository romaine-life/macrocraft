using System.Collections.Concurrent; using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>One package key, pressed once for one squad or for the whole army, that still wins a fight that was lost.</summary>
/// <param name="From">Pressing it at any moment from here to <paramref name="Last"/> wins. Taking over starts here.</param>
/// <param name="Last">The last moment it wins, with a third of a second to spare.</param>
/// <param name="Squad">The squad's number, or null for the whole army.</param>
/// <param name="HandsOff">It takes leaving those units to the package afterwards. With the player's later moves and keys for them it would not have won.</param>
public sealed record Chance(int From, int Last, int? Squad, Package? Package, bool HandsOff);

/// <summary>
/// Answers one question about a lost fight: when was the last moment that a single press of a package key would still have won it?
/// It goes back from the end, presses every key for every squad at every moment, and plays each of those fights out.
/// Everything else the player did stays the same; see <see cref="Echo"/> for what that means once the fight goes another way.
/// A press that works only by luck does not count: it has to win a third of a second sooner and later too, and when everybody is nudged a little.
/// </summary>
public sealed class LastChance
{
    /// <summary>A third of a second. Nobody hits a key more exactly than this in a fight.</summary>
    public const int Slack = 10;
    /// <summary>Moments are tried this far apart. Any stretch long enough to count has at least one of them in it.</summary>
    public const int Grid = 2 * Slack; const int Fine = Slack / 2;
    /// <summary>How many nudged copies are played, how many of them must be won, and how far everybody is moved.</summary>
    public const int Copies = 7, Enough = 5; const float Nudge = .2f;
    /// <summary>Taking over starts at most this long before the moment.</summary>
    const int Lead = 75;
    /// <summary>"Then hands off" is one more thing to understand, so it has to buy the player at least a second.</summary>
    const int Simpler = World.Rate; static int Worth(Chance c) => c.Last - (c.HandsOff ? Simpler : 0);
    /// <summary>Threads to search on. The game has the PC first.</summary>
    const int Threads = 4;

    /// <summary>One thing the player could have pressed, and how that went.</summary>
    public sealed class Try
    {
        public int? Squad; public Package? Package; public bool HandsOff; public Chance? Chance;
        /// <summary>The last moment looked at where it won at all, luck included. Minus one for never.</summary>
        public int LastWin = -1; internal int Until = int.MaxValue; internal readonly ConcurrentDictionary<int, bool> Won = new();
    }

    public readonly OrderBook Book; public readonly List<Try> Tries = new(); public int Fights; readonly List<World> _at = new(); CancellationToken _stop; Chance? _best; int _cap;
    public LastChance(OrderBook book) => Book = book;

    /// <summary>What to say when there was none. A press that wins by luck is not told as a chance, but it did win, so nobody may read that none would have.</summary>
    public const string None = "No single key press would have won this for sure.";

    /// <summary>The last chance there was, or null if no single key press would have won for sure. The same fight always gives the same answer.</summary>
    /// <param name="all">Finds the last moment for every key instead of stopping at the best.</param>
    /// <exception cref="InvalidOperationException">The fight cannot be played again the way it went, so there is no saying.</exception>
    public Chance? Look(CancellationToken stop = default, bool all = false) { try { return Find(stop, all); } finally { _at.Clear(); foreach (var t in Tries) t.Won.Clear(); } }

    Chance? Find(CancellationToken stop, bool all)
    {
        if (!Book.Read(stop) || Book.Winner != 1) throw new InvalidOperationException("The fight did not come out the way it was played.");
        _stop = stop; var s = Book.Fight; _cap = (int)MathF.Min(s.TimeLimit, s.SurviveFor > 0 ? s.SurviveFor : Book.End * World.Dt + 60) * World.Rate + 2; List();
        var w = s.Build(Book.Tuning); var echo = new Echo(Book, 0); while (w.Winner < 0) { if (w.Tick % Grid == 0) { stop.ThrowIfCancellationRequested(); _at.Add(w.Fork(w.Map)); } echo.Give(w); w.Step(); }
        var jobs = new List<(int Tick, Try Try)>(); for (int i = _at.Count - 1; i >= 0; i--) foreach (var t in Pressable(_at[i])) jobs.Add((i * Grid, t)); int next = -1;
        SideWork.For(Math.Min(SideWork.Threads, Threads), _ =>
        {
            var map = new Map(w.Map.Width, w.Map.Height, w.Map.Walls); int n;
            while ((n = Interlocked.Increment(ref next)) < jobs.Count)
            {
                var (tick, t) = jobs[n]; var beat = all ? Volatile.Read(ref t.Chance) : Volatile.Read(ref _best); int better = beat == null ? 0 : Worth(beat) + (t.HandsOff ? Simpler : 0); if (beat != null && tick + Grid <= better) continue;
                if (Wins(map, t, tick) && Sure(tick, (at, copy) => Wins(map, t, at, copy), better) is { } x) Keep(new(x.From, x.Last, t.Squad, t.Package, t.HandsOff), t);
            }
        }, stop);
        if (_best is { } f) _best = f with { From = Solid(f) };
        if (_best is { } b && !Holds(b)) throw new InvalidOperationException("The last chance did not hold when it was played from the start."); return _best;
    }

    /// <summary>Every key for every squad and for the whole army, and the same again with hands off for as long as there was a later move or key to leave out.</summary>
    void List()
    {
        var packs = Book.Keys.DistinctBy(Book.Says).Append(null).ToList();
        foreach (int? squad in Book.Numbers.Append(OrderBook.Loose).Select(x => (int?)x).Append(null)) { int hands = Book.LastHands(squad); foreach (bool off in new[] { false, true }) if (!off || hands >= 0) foreach (var p in packs) Tries.Add(new() { Squad = squad, Package = p, HandsOff = off, Until = off ? hands + 2 * Grid : int.MaxValue }); }
    }
    /// <summary>Which presses could make a difference at this moment: somebody has to be there, and two squads that are the same people count once.</summary>
    IEnumerable<Try> Pressable(World w)
    {
        var now = new OrderBook.Names(); now.Read(w); var seen = new HashSet<string>(); int? squad = -99; bool ok = false;
        foreach (var t in Tries) { if (t.Squad != squad) { squad = t.Squad; var us = Book.Living(w, squad, now); ok = us.Count > 0 && seen.Add(string.Join(",", us.Select(u => u.Id).Order())); } if (ok && w.Tick <= t.Until) yield return t; }
    }

    /// <summary>Whether this press at this tick wins. A copy above zero has everybody nudged a little, always the same way.</summary>
    bool Wins(Map map, Try t, int tick, int copy = 0)
    {
        if (tick < 0 || tick >= Book.End || tick > t.Until) return false; if (t.Won.TryGetValue(tick * (Copies + 1) + copy, out bool known)) return known;
        var w = _at[Math.Clamp((copy == 0 ? tick : tick - Slack) / Grid, 0, _at.Count - 1)].Fork(map); if (copy > 0) Shift(w, copy); var echo = new Echo(Book, w.Tick, t.HandsOff); Interlocked.Increment(ref Fights); bool on = true;
        while (on && w.Winner < 0 && w.Tick < _cap)
        {
            echo.Give(w); if (w.Tick == tick) { if (Press(w, t.Squad, t.Package) is { } c) { w.Issue(c); echo.Took(c); } else on = false; }
            w.Step(); if ((w.Tick & 63) == 0) _stop.ThrowIfCancellationRequested();
        }
        bool won = on && w.Winner == 0; t.Won[tick * (Copies + 1) + copy] = won; if (won && copy == 0) lock (t) t.LastWin = Math.Max(t.LastWin, tick); return won;
    }

    /// <summary>The first moment from which every single one up to the last wins. In a wild fight the odd one in between does not, and somebody who finds the key has to win with it.</summary>
    int Solid(Chance c)
    {
        var t = Tries.Find(t => t.Squad == c.Squad && ReferenceEquals(t.Package, c.Package) && t.HandsOff == c.HandsOff)!; int next = c.Last + 1, first = c.From;
        SideWork.For(Math.Min(SideWork.Threads, Threads), _ => { var map = new Map(Book.Fight.Width, Book.Fight.Height, Book.Fight.Walls); int at; while ((at = Interlocked.Decrement(ref next)) >= Volatile.Read(ref first)) if (!Wins(map, t, at)) lock (t) first = Math.Max(first, at + 1); }, _stop);
        return first;
    }

    /// <summary>The key press itself, or null if it would change nothing.</summary>
    Command? Press(World w, int? squad, Package? p)
    {
        w.Flush(); var now = new OrderBook.Names(); now.Read(w); var us = Book.Living(w, squad, now);
        return us.TrueForAll(u => Book.Same(u.Package, p)) ? null : new(0, OrderKind.Idle, us.Select(u => u.Id).ToArray(), SetsPackage: true, Package: p);
    }

    /// <summary>Nudges everybody a little, always the same way for the same copy at the same moment.</summary>
    internal static void Shift(World w, int copy)
    {
        var r = new Random(copy * 7919 + w.Tick); foreach (var u in w.Units) if (!u.S.Building) u.Pos = u.Prev = w.Map.PushOut(u.Pos + new Vector2(r.NextSingle() - .5f, r.NextSingle() - .5f) * 2 * Nudge, u.S.Radius); for (int i = 0; i < copy; i++) w.Rand();
    }

    /// <summary>
    /// Starting from a tick that wins, finds how long before and after it the same press still does, and the last moment that is no fluke:
    /// it wins a third of a second to either side, at every single moment in the third of a second before, and in most of the nudged copies. From there back it wins all the way to From.
    /// </summary>
    /// <param name="wins">Whether pressing at this tick wins. The second number is a nudged copy, or zero for the fight as it was.</param>
    /// <param name="better">Moments before this one are of no interest.</param>
    public static (int From, int Last)? Sure(int tick, Func<int, int, bool> wins, int better = 0)
    {
        int hi = tick, lo = tick; while (hi - tick < 2 * Grid && wins(hi + Fine, 0)) hi += Fine; while (lo > 0 && hi - lo < Lead + 2 * Slack && wins(Math.Max(0, lo - Fine), 0)) lo = Math.Max(0, lo - Fine);
        // Before the fight starts there is no such thing as too early.
        for (int m = hi - Slack; m >= better && (m >= lo + Slack || lo == 0); m -= Fine)
        {
            int won = 0; for (int c = 1; c <= Copies && won < Enough && won + Copies - c + 1 >= Enough; c++) if (wins(m, c)) won++;
            if (won >= Enough && Enumerable.Range(Math.Max(0, m - Slack), Math.Min(m, Slack)).All(at => wins(at, 0))) return (Math.Max(lo, m - Lead), m);
        }
        return null;
    }

    void Keep(Chance found, Try t) { lock (Tries) { if (t.Chance == null || found.Last > t.Chance.Last) Volatile.Write(ref t.Chance, found); if (_best == null || Better(found, _best)) Volatile.Write(ref _best, found); } }
    /// <summary>Later is better, but one without conditions is worth a second. Between equals: without conditions, then one squad rather than all, then the first key. So threads finishing in another order change nothing.</summary>
    bool Better(Chance a, Chance b) => Worth(a) != Worth(b) ? Worth(a) > Worth(b) : Rank(a) < Rank(b);
    int Rank(Chance c) => (c.HandsOff ? 10000 : 0) + Tries.FindIndex(t => t.Squad == c.Squad && ReferenceEquals(t.Package, c.Package) && t.HandsOff == c.HandsOff);

    // ---------------------------------------------------------------- trying it

    /// <summary>The fight as it stood when the chance began, played from the start, with the player's later orders ready to go on by themselves.</summary>
    public (World World, Echo Echo) Open(Chance c)
    {
        var w = World.Rerun(Book.Fight, Book.Tuning, Book.Log, c.From); var e = new Echo(Book, c.From, c.HandsOff); e.Give(w); w.Flush(); return (w, e);
    }
    /// <summary>The key press that wins, ready to be given.</summary>
    public Command? Answer(World w, Chance c) => Press(w, c.Squad, c.Package);
    /// <summary>Presses the key the way the player will, playing the fight from the start: at the first moment, with the clock standing still, and at the last. Both have to win.</summary>
    /// <param name="moments">Other moments to press it at instead.</param>
    public bool Holds(Chance c, params int[] moments)
    {
        foreach (int at in moments.Length > 0 ? moments : [c.From, c.Last])
        {
            var (w, e) = Open(c); while (w.Tick < at && w.Winner < 0) { w.Step(); e.Give(w); } if (w.Winner >= 0 || Answer(w, c) is not { } press) return false;
            w.Issue(press); e.Took(press); w.Flush(); while (w.Winner < 0) { w.Step(); e.Give(w); _stop.ThrowIfCancellationRequested(); } if (w.Winner != 0) return false;
        }
        return true;
    }
}
