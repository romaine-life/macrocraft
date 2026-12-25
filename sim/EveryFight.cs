using System.Diagnostics; using System.Globalization;
namespace Macrocraft.Sim;

/// <summary>
/// One package against a whole list of fights: every squad has it, each is told to attack once, and nobody steers. Every fight is played from a hundred
/// slightly different starts, the very ones the lab uses, so opening one of them in the lab shows the same number.
/// </summary>
public sealed class EveryFight
{
    /// <summary>Starts for each fight, and how many of them a package has to win for the fight to count as won.</summary>
    public const int Starts = 100, Enough = 50;

    /// <summary>
    /// Fights with a goal that rules can't see and a plain attack doesn't serve: a ring to stand in, somebody to walk home or to catch, one thing to destroy
    /// in time. A gate is no such goal, because a squad that has one behind it is told to attack from where it stands.
    /// </summary>
    public static bool NeedsOrders(Scenario s) => s.Holds || s.BringHome > 0 || s.Squads.Any(q => q.March != null || q.Target);

    /// <summary>A fight that is won by lasting, with no gate to stand in front of.</summary>
    public static bool StaysHome(Scenario s) => s.SurviveFor > 0 && s.Gates.Length == 0;
    /// <summary>
    /// The fight with this package on every squad and in every barracks. A base only keeps workers and rifles coming, so the number tells of the package and not of a build plan.
    /// Where a base has to last for a while, nobody is sent away from it: they fight whatever comes, as when the lab opens that fight.
    /// </summary>
    public static LabFight Setup(Scenario s, Package p)
    {
        var f = new LabFight(s, null, StaysHome(s) ? LabOrder.LeftAlone : LabOrder.Attack); for (int i = 0; i < s.Squads.Count; i++) if (s.Squads[i] is { Team: 0 } q && (q.Kind.IsSoldier() || q.Kind == UnitKind.Barracks)) f.Packages[i] = p;
        if (s.Economy) f.Plan = Skirmish.ForPlayer()[^1]; return f;
    }

    /// <summary>One fight of the list and how its starts went.</summary>
    public sealed class Row
    {
        public readonly Scenario Fight; internal readonly LabFight? Set; readonly sbyte[] _got; int _played, _won;
        internal Row(Scenario s, Package p, int starts, UInt128? known)
        {
            Fight = s; _got = new sbyte[starts]; Set = NeedsOrders(s) ? null : Setup(s, p).Snapshot(); if (known is { } had && Set != null) for (int i = 0; i < starts; i++) Note(i, (had >> i & 1) != 0);
        }
        /// <summary>The player has to give the orders here, so it is not played.</summary>
        public bool Yours => Set == null;
        public int Played => Volatile.Read(ref _played); public int Won => Volatile.Read(ref _won); public bool Done => !Yours && Played == _got.Length;
        /// <summary>Wins out of a hundred, as far as it is known yet.</summary>
        public int Rate => Played == 0 ? 0 : (int)MathF.Round(100f * Won / Played);
        internal void Note(int start, bool won) { _got[start] = (sbyte)(won ? 1 : -1); if (won) Interlocked.Increment(ref _won); Interlocked.Increment(ref _played); }
        /// <summary>Which starts were won, and which were played at all yet.</summary>
        public UInt128 Wins => Bits(1); public UInt128 Tried => Bits(1) | Bits(-1);
        UInt128 Bits(int what) { UInt128 b = 0; for (int i = 0; i < _got.Length; i++) if (_got[i] == what) b |= UInt128.One << i; return b; }
    }

    /// <summary>The package as it was when the list began. Whoever is still dragging one of its numbers gets results about this one, not about where the number is by then.</summary>
    public Package Package { get; }
    readonly CancellationTokenSource _stop = new(); int _done; readonly long _since = Stopwatch.GetTimestamp();
    public IReadOnlyList<Row> Rows { get; } public Task Work { get; } public int Each { get; } public int Done => Volatile.Read(ref _done); public int Total { get; }
    /// <summary>How much of the work is done, from 0 to 1. A long fight counts for more than a short one.</summary>
    public float Share { get; private set; } const int First = 8;
    public bool Finished => Work.IsCompletedSuccessfully; public Exception? Error => Work.IsFaulted && !_stop.IsCancellationRequested ? Work.Exception?.GetBaseException() : null; /// <summary>Seconds a finished list took.</summary>
    public double Took { get; private set; }
    /// <summary>Fights won, and fights that count.</summary>
    public int Won => Rows.Count(r => r.Done && r.Won * 100 >= Enough * Each); public int Of => Rows.Count(r => !r.Yours);

    /// <param name="known">Wins from earlier with the same rules and the same numbers, by fight. Those are not played again.</param>
    public EveryFight(Package p, IEnumerable<Scenario> fights, Tuning t, IReadOnlyDictionary<string, UInt128>? known = null, int starts = Starts)
    {
        Each = starts; Package = p.Clone(); var tuning = t.Clone(); Rows = fights.Select(s => new Row(s, p, starts, starts == Starts && known != null && known.TryGetValue(s.Id, out var had) ? had : null)).ToList(); var play = Rows.Where(r => r is { Yours: false, Done: false }).OrderByDescending(r => Long(r.Fight)).ToList(); Total = play.Count * starts; int next = -1; float whole = play.Sum(r => Long(r.Fight)) * starts, done = 0; var gate = new object();
        // A few starts of every fight first, so that every line soon says something. Then the short fights to their end, which is most of the list in a fraction of the time, and the long ones last.
        var order = play.SelectMany(r => Enumerable.Range(0, starts).Select(i => (Row: r, Start: i))).OrderBy(x => x.Start < First ? -1 : Long(x.Row.Fight)).ThenBy(x => x.Start).ToArray();
        var opt = new ParallelOptions { MaxDegreeOfParallelism = Batch.Threads, CancellationToken = _stop.Token };
        Work = Task.Run(() =>
        {
            Parallel.For(0, Batch.Threads, opt, _ => { int i; while ((i = Interlocked.Increment(ref next)) < Total) { _stop.Token.ThrowIfCancellationRequested(); var (r, s) = order[i]; r.Note(s, r.Set!.Run(tuning, (ulong)s + 1, null, _stop.Token).Won); Interlocked.Increment(ref _done); lock (gate) { done += Long(r.Fight); Share = done / whole; } } });
            Took = Stopwatch.GetElapsedTime(_since).TotalSeconds;
        });
    }
    public void Cancel() => _stop.Cancel();
    /// <summary>Roughly how much work a fight is.</summary>
    static float Long(Scenario s) => s.Squads.Sum(q => q.Count) * (s.SurviveFor > 0 ? s.SurviveFor : 40);

    // ------------------------------------------------------------------ comparing

    public static int Count(UInt128 wins) => (int)UInt128.PopCount(wins);
    /// <summary>Whether a fight counts as won.</summary>
    public static bool Good(UInt128 wins) => Count(wins) >= Enough;
    /// <summary>
    /// Whether a fight goes differently now. Both lists played the same starts, so only the starts that came out differently count, and those have to lean one way by more than luck would.
    /// A fight that is won now and was not before, or the other way round, has always changed, because the number at the top has changed with it.
    /// </summary>
    public static bool Changed(UInt128 was, UInt128 now) { int up = Count(now & ~was), down = Count(was & ~now); return Good(was) != Good(now) || Sweep.MoreThanLuck(up, down) || Sweep.MoreThanLuck(down, up); }
    /// <summary>The same while the list is still being played, judged by the starts there are so far. It asks for more, because a fight that moves to the top should not have to go back.</summary>
    public static bool Plainly(UInt128 was, UInt128 now, UInt128 tried) { int up = Count(now & ~was), down = Count(was & tried & ~now), all = up + down; return all >= 8 && Math.Abs(up - down) > 3 * MathF.Sqrt(all); }
    /// <summary>As text, for the save.</summary>
    public static string Text(UInt128 wins) => wins.ToString("x", CultureInfo.InvariantCulture);
    public static bool Read(string text, out UInt128 wins) => UInt128.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out wins);

    /// <summary>Changes whenever the numbers of the game or the game itself do, after which old results say nothing any more. How fast a fight is shown makes no difference to it.</summary>
    public static string Game(Tuning t) { var c = t.Clone(); c.GameSpeed = 1; return typeof(World).Module.ModuleVersionId.ToString("N")[..12] + c.ToJson(); }
}
