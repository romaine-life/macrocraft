using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>What a side is told at the start of a lab fight. Nobody gives orders after that, so the package does the rest.</summary>
public enum LabOrder { Attack, LeftAlone }

/// <summary>How one lab fight went.</summary>
public sealed record LabResult(ulong Seed, bool Won, bool Passed, int Left, int Started, int EnemyLeft, int EnemyStarted, float Health, float Seconds);

/// <summary>What a drill asks for beyond winning.</summary>
public sealed record Goal(int KeepAlive = 0, float Within = 0)
{
    public bool Met(bool won, int left, float seconds) => won && left >= KeepAlive && (Within <= 0 || seconds <= Within);
}

/// <summary>One fight set up in the lab: a scenario, who runs which package, and what each side is told.</summary>
public sealed class LabFight
{
    public readonly Scenario Scenario; public readonly Goal Goal; public LabOrder Order;
    /// <summary>One entry for each of the scenario's squads, in the same order.</summary>
    public readonly Package?[] Packages;
    /// <summary>How far units may start from their usual place, and how late a side may set off, in the varied runs.</summary>
    public const float Shift = 0.6f;

    public LabFight(Scenario s, Goal? goal = null, LabOrder order = LabOrder.Attack)
    {
        Scenario = s; Goal = goal ?? new(); Order = order; Packages = s.Squads.Select(q => q.Package).ToArray();
    }
    /// <summary>A copy that is safe to run on another thread while the original is edited.</summary>
    public LabFight Snapshot()
    {
        // Each squad gets its own copy, so a unit's package also says which squad it is from.
        var f = new LabFight(Scenario, Goal, Order); for (int i = 0; i < Packages.Length; i++) f.Packages[i] = Packages[i]?.Clone(); return f;
    }
    /// <summary>Two fights with the same text play out the same.</summary>
    public string Fingerprint() => Order + "|" + string.Join("|", Packages.Select(p => { if (p == null) return "-"; var c = p.Clone(); c.Name = c.Note = ""; return c.ToJson(); }));

    Package? PackageFor(Squad s) { for (int i = 0; i < Packages.Length; i++) if (ReferenceEquals(Scenario.Squads[i], s)) return Packages[i]; return s.Package; }

    public World Build(Tuning t, ulong seed = 0, Action<Squad>? placed = null) => Scenario.Build(t, seed + 1, seed == 0 ? 0 : Shift, s => { placed?.Invoke(s); return PackageFor(s); });

    /// <summary>Plays the whole fight. Seed 0 is the fixed fight; any other seed shifts the start a little, always the same way.</summary>
    public LabResult Run(Tuning t, ulong seed = 0, Recording? rec = null, CancellationToken stop = default)
    {
        var r = new LabRun(this, t, seed); rec?.Add(r.W);
        while (!r.Over) { if ((r.W.Tick & 63) == 0) stop.ThrowIfCancellationRequested(); r.Step(); rec?.Add(r.W); }
        return r.Result();
    }
}

/// <summary>One lab fight in progress. The same fight, tuning and seed always play out the same, so any moment can be reached again by replaying up to it.</summary>
public sealed class LabRun
{
    public readonly LabFight Fight; public readonly ulong Seed; public readonly World W; readonly HashSet<int> _told = new(), _enemies = new(); readonly Queue<int> _placed = new(); int _known;
    /// <summary>Which of the scenario's squads each unit came with.</summary>
    public readonly Dictionary<int, int> SquadOf = new(); public bool Over => W.Winner >= 0;

    public LabRun(LabFight f, Tuning t, ulong seed) { Fight = f; Seed = seed; W = f.Build(t, seed, s => _placed.Enqueue(f.Scenario.Squads.FindIndex(x => ReferenceEquals(x, s)))); Sort(); }
    void Sort()
    {
        // Squads arrive before anything is trained, in the order they were placed. A trained unit counts with whoever shares its package.
        foreach (var u in W.Units) if (u.Id > _known) { _known = u.Id; int at = _placed.Count > 0 ? _placed.Dequeue() : u.Package == null ? -1 : Array.FindIndex(Fight.Packages, p => ReferenceEquals(p, u.Package)); if (at >= 0) SquadOf[u.Id] = at; }
    }
    public void Step()
    {
        if (W.Tick % 15 == 0) { Lead(); foreach (var u in W.Units) if (u.Team == 1 && u.Kind != UnitKind.Decoy) _enemies.Add(u.Id); }
        W.Step(); Sort();
    }
    /// <summary>Hands every squad a different package from here on.</summary>
    public void Swap(Package?[] now)
    {
        foreach (var u in W.Units) if (SquadOf.TryGetValue(u.Id, out int s)) { u.Package = now[s]; u.RuleIndex = u.AimIndex = -1; }
        for (int i = 0; i < now.Length; i++) Fight.Packages[i] = now[i];
    }
    public LabResult Result()
    {
        var mine = W.Units.Where(u => u.Team == 0 && Soldier(u)).ToList(); int left = mine.Count, there = W.Units.Count(u => u.Team == 1 && u.Kind != UnitKind.Decoy); foreach (var u in mine) _told.Add(u.Id);
        return new(Seed, W.Winner == 0, Fight.Goal.Met(W.Winner == 0, left, W.Time), left, _told.Count, there, _enemies.Count, _told.Count == 0 ? 0 : mine.Sum(u => u.HpShare) / _told.Count, W.Time);
    }
    static bool Soldier(Unit u) => u.Kind.IsSoldier();

    /// <summary>Stands in for the player: sends each unit to attack once, and again only if everyone has run out of things to do.</summary>
    void Lead()
    {
        var mine = W.Units.Where(u => u.Team == 0 && Soldier(u)).ToList(); var fresh = mine.Where(u => _told.Add(u.Id)).ToList();
        if (Fight.Order != LabOrder.Attack || mine.Count == 0) return;
        bool idle = W.SeenBy(0).Count == 0 && mine.All(u => u.Order.Kind == OrderKind.Idle); if (idle) fresh = mine; if (fresh.Count == 0) return;
        var mid = Middle(mine.Select(u => u.Pos)); var foe = W.Units.Where(u => u.Team == 1).OrderBy(u => Vector2.DistanceSquared(u.Pos, mid)).FirstOrDefault();
        var to = foe?.Pos ?? (Fight.Scenario.Squads.Where(s => s.Team == 1).Select(s => new Vector2(s.X, s.Y)).Append(mid).First());
        if (foe == null && idle) return;
        W.Issue(new(0, OrderKind.Attack, fresh.Select(u => u.Id).ToArray(), to));
    }
    static Vector2 Middle(IEnumerable<Vector2> ps) { Vector2 m = default; int n = 0; foreach (var p in ps) { m += p; n++; } return n == 0 ? m : m / n; }
}

/// <summary>Many varied runs of one fight, played on background threads.</summary>
public sealed class Batch
{
    /// <summary>Leaves a few cores for drawing.</summary>
    public static int Threads = Math.Max(1, Environment.ProcessorCount - 3);
    readonly LabResult?[] _r; readonly CancellationTokenSource _stop = new(); int _done;
    public readonly LabFight Fight; public readonly Tuning Tuning; public int Count => _r.Length; public int Done => Volatile.Read(ref _done); public Task Work { get; }
    public bool Finished => Work.IsCompletedSuccessfully; public Exception? Error => Work.IsFaulted ? Work.Exception?.GetBaseException() : null;

    public Batch(LabFight f, Tuning t, int count = 100)
    {
        Fight = f.Snapshot(); Tuning = t.Clone(); _r = new LabResult?[count];
        var opt = new ParallelOptions { MaxDegreeOfParallelism = Threads, CancellationToken = _stop.Token };
        Work = Task.Run(() => Parallel.For(0, count, opt, i => { _r[i] = Fight.Run(Tuning, (ulong)i + 1, null, _stop.Token); Interlocked.Increment(ref _done); }));
    }
    public void Cancel() => _stop.Cancel();

    List<LabResult>? _all;
    public List<LabResult> Results => _all != null && _all.Count == Count ? _all : _all = _r.Where(x => x != null).Select(x => x!).ToList();
    public float PassRate => Avg(r => r.Passed ? 1 : 0); public float WinRate => Avg(r => r.Won ? 1 : 0);
    public float Left => Avg(r => r.Left); public float Seconds => Avg(r => r.Seconds);
    public List<LabResult> Failures => Results.Where(r => !r.Passed).ToList();
    float Avg(Func<LabResult, float> f) { var r = Results; return r.Count == 0 ? 0 : r.Average(f); }
}

/// <summary>How much each rule was used in a recorded fight, as a share of the time units spent under orders from the package.</summary>
public static class RuleUse
{
    public static Dictionary<(Part Part, int Rule), float> Of(Recording rec, Package p)
    {
        var n = new Dictionary<(Part, int), float>(); float all = 0;
        foreach (var f in rec.Frames) foreach (var u in f.Units)
        {
            if (!ReferenceEquals(u.Package, p) || u.Rule < 0) continue; all++;
            n[(u.Part, u.Rule)] = n.GetValueOrDefault((u.Part, u.Rule)) + 1; if (u.Aim >= 0) n[(u.Part, u.Aim)] = n.GetValueOrDefault((u.Part, u.Aim)) + 1;
        }
        foreach (var k in n.Keys.ToList()) n[k] /= Math.Max(1, all); return n;
    }
}

/// <summary>Goes back to one moment of a fight and asks every unit what it was thinking.</summary>
public static class Moment
{
    /// <param name="frame">Which recorded frame to explain. Its decisions were made in the step that led to it.</param>
    /// <param name="now">Packages to judge that moment by, one per squad, or null for the ones that were really in use.</param>
    public static Dictionary<int, Thinking> Of(LabFight f, Tuning t, ulong seed, int frame, Package?[]? now = null, int swapAt = -1, Package?[]? swap = null, CancellationToken stop = default)
    {
        var r = new LabRun(f.Snapshot(), t, seed); frame = Math.Max(1, frame);
        while (r.W.Tick < frame - 1 && !r.Over) { if ((r.W.Tick & 63) == 0) stop.ThrowIfCancellationRequested(); if (r.W.Tick == swapAt && swap != null) r.Swap(swap); r.Step(); }
        if (r.W.Tick == swapAt && swap != null) r.Swap(swap);
        return Listen(r.W, r.Step, u => now != null && r.SquadOf.TryGetValue(u.Id, out int s) ? now[s] : u.Package);
    }
    /// <summary>The same for a fight that was played by hand, from its list of orders.</summary>
    public static Dictionary<int, Thinking>? Of(Scenario sc, Tuning t, IReadOnlyList<(int Tick, Command Cmd)> log, Frame shown, Func<Unit, Package?>? now = null)
    {
        var w = sc.Build(t); int at = 0; void Next() { while (at < log.Count && log[at].Tick <= w.Tick) w.Issue(log[at++].Cmd); w.Step(); }
        int frame = Math.Max(1, shown.Tick); while (w.Tick < frame - 1) Next(); var got = Listen(w, Next, now ?? (u => u.Package));
        // Say nothing rather than something wrong if the replay did not come out the same.
        if (shown.Tick == 0) return got; if (w.Units.Count != shown.Units.Length) return null; for (int i = 0; i < w.Units.Count; i++) if (w.Units[i].Id != shown.Units[i].Id || Vector2.DistanceSquared(w.Units[i].Pos, shown.Units[i].Pos) > 1e-6f) return null; return got;
    }
    static Dictionary<int, Thinking> Listen(World w, Action step, Func<Unit, Package?> with) { var d = new Dictionary<int, Thinking>(); w.Watching = (u, near) => d[u.Id] = w.Think(u, near, with(u)); step(); w.Watching = null; return d; }
}
