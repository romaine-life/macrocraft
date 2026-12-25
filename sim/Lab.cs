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
        var f = new LabFight(Scenario, Goal, Order); var done = new Dictionary<Package, Package>(ReferenceEqualityComparer.Instance);
        for (int i = 0; i < Packages.Length; i++) f.Packages[i] = Packages[i] is not { } p ? null : done.TryGetValue(p, out var c) ? c : done[p] = p.Clone();
        return f;
    }
    /// <summary>Two fights with the same text play out the same.</summary>
    public string Fingerprint() => Order + "|" + string.Join("|", Packages.Select(p => { if (p == null) return "-"; var c = p.Clone(); c.Name = c.Note = ""; return c.ToJson(); }));

    Package? PackageFor(Squad s) { for (int i = 0; i < Packages.Length; i++) if (ReferenceEquals(Scenario.Squads[i], s)) return Packages[i]; return s.Package; }

    public World Build(Tuning t, ulong seed = 0) => Scenario.Build(t, seed + 1, seed == 0 ? 0 : Shift, PackageFor);

    /// <summary>Plays the whole fight. Seed 0 is the fixed fight; any other seed shifts the start a little, always the same way.</summary>
    public LabResult Run(Tuning t, ulong seed = 0, Recording? rec = null, CancellationToken stop = default)
    {
        var w = Build(t, seed); var told = new HashSet<int>(); var enemies = new HashSet<int>(); rec?.Add(w);
        while (w.Winner < 0)
        {
            if ((w.Tick & 63) == 0) stop.ThrowIfCancellationRequested();
            if (w.Tick % 15 == 0)
            {
                Lead(w, told);
                foreach (var u in w.Units) if (u.Team == 1 && u.Kind != UnitKind.Decoy) enemies.Add(u.Id);
            }
            w.Step(); rec?.Add(w);
        }
        var mine = w.Units.Where(u => u.Team == 0 && Soldier(u)).ToList(); int left = mine.Count, there = w.Units.Count(u => u.Team == 1 && u.Kind != UnitKind.Decoy);
        foreach (var u in w.Units) if (u.Team == 0 && Soldier(u)) told.Add(u.Id);
        return new(seed, w.Winner == 0, Goal.Met(w.Winner == 0, left, w.Time), left, told.Count, there, enemies.Count, told.Count == 0 ? 0 : mine.Sum(u => u.HpShare) / told.Count, w.Time);
    }
    static bool Soldier(Unit u) => u.Kind < UnitKind.Worker;

    /// <summary>Stands in for the player: sends each unit to attack once, and again only if everyone has run out of things to do.</summary>
    void Lead(World w, HashSet<int> told)
    {
        var mine = w.Units.Where(u => u.Team == 0 && Soldier(u)).ToList(); var fresh = mine.Where(u => told.Add(u.Id)).ToList();
        if (Order != LabOrder.Attack || mine.Count == 0) return;
        bool idle = w.SeenBy(0).Count == 0 && mine.All(u => u.Order.Kind == OrderKind.Idle); if (idle) fresh = mine; if (fresh.Count == 0) return;
        var mid = Middle(mine.Select(u => u.Pos)); var foe = w.Units.Where(u => u.Team == 1).OrderBy(u => Vector2.DistanceSquared(u.Pos, mid)).FirstOrDefault();
        var to = foe?.Pos ?? (Scenario.Squads.Where(s => s.Team == 1).Select(s => new Vector2(s.X, s.Y)).Append(mid).First());
        if (foe == null && idle) return;
        w.Issue(new(0, OrderKind.Attack, fresh.Select(u => u.Id).ToArray(), to));
    }
    static Vector2 Middle(IEnumerable<Vector2> ps) { Vector2 m = default; int n = 0; foreach (var p in ps) { m += p; n++; } return n == 0 ? m : m / n; }
}

/// <summary>Many varied runs of one fight, played on background threads.</summary>
public sealed class Batch
{
    readonly LabResult?[] _r; readonly CancellationTokenSource _stop = new(); int _done;
    public readonly LabFight Fight; public readonly Tuning Tuning; public int Count => _r.Length; public int Done => Volatile.Read(ref _done); public Task Work { get; }
    public bool Finished => Work.IsCompletedSuccessfully; public Exception? Error => Work.IsFaulted ? Work.Exception?.GetBaseException() : null;

    public Batch(LabFight f, Tuning t, int count = 100)
    {
        Fight = f.Snapshot(); Tuning = t.Clone(); _r = new LabResult?[count];
        // Leave a couple of cores for drawing.
        var opt = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 3), CancellationToken = _stop.Token };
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
