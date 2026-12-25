namespace Macrocraft.Sim;

/// <summary>Tries one kind of unit with one package against a range of enemies that cost about the same, beside the same units with no package at all.</summary>
public sealed class AllRound
{
    /// <summary>What each side may spend, in minerals.</summary>
    public const int Budget = 400, Runs = 40;
    /// <param name="Name">As in "Weak against ...".</param>
    public sealed record Foe(string Id, string Name, params (UnitKind Kind, float Share, Package? P)[] Units);
    public static readonly IReadOnlyList<Foe> Foes =
    [
        new("kite", "rifles that back off", (UnitKind.Rifle, 1, Packages.Kite())),
        new("press", "rifles that step in", (UnitKind.Rifle, 1, Packages.Press())),
        new("brawlers", "brawlers that surround", (UnitKind.Brawler, 1, Packages.Encircle())),
        new("runners", "runners", (UnitKind.Runner, 1, Packages.Chaser())),
        new("shields", "shieldbearers", (UnitKind.Shieldbearer, 1, Packages.Wall())),
        new("lobbers", "lobbers", (UnitKind.Lobber, 1, Packages.Gunner())),
        new("wall", "rifles behind shields", (UnitKind.Shieldbearer, .5f, Packages.Wall()), (UnitKind.Rifle, .5f, Packages.Behind())),
        new("screen", "lobbers behind brawlers", (UnitKind.Brawler, .5f, Packages.Chaser()), (UnitKind.Lobber, .5f, Packages.Gunner())),
        new("kegs", "kegs with brawlers", (UnitKind.Keg, .5f, Packages.Usual(UnitKind.Keg, true)), (UnitKind.Brawler, .5f, Packages.Chaser())),
        new("hooks", "harpooners with brawlers", (UnitKind.Harpooner, .5f, Packages.Usual(UnitKind.Harpooner, true)), (UnitKind.Brawler, .5f, Packages.Chaser())),
        new("jammer", "brawlers under a jammer", (UnitKind.Jammer, .25f, Packages.Usual(UnitKind.Jammer, true)), (UnitKind.Brawler, .75f, Packages.Chaser())),
    ];

    public sealed class Row
    {
        public required Foe Foe; public required Matchup Fight; internal LabFight With = null!, Bare = null!; internal LabResult?[] Got = [], Base = [];
        public int N => Got.Count(x => x != null); public float Rate => Share(Got); public float BareRate => Share(Base); 
        static float Share(LabResult?[] l) { int n = 0, k = 0; foreach (var r in l) if (r != null) { n++; if (r.Won) k++; } return n == 0 ? 0 : (float)k / n; }
        /// <summary>How many more fights in a hundred the package wins than no package, when that is more than luck. Zero otherwise.</summary>
        public int Gain { get { int up = 0, down = 0; for (int i = 0; i < Got.Length; i++) if (Got[i] is { } a && Base[i] is { } b && a.Won != b.Won) { if (a.Won) up++; else down++; } return Sweep.MoreThanLuck(up, down) || Sweep.MoreThanLuck(down, up) ? (int)MathF.Round((Rate - BareRate) * 100) : 0; } }
    }

    readonly CancellationTokenSource _stop = new(); int _done; public IReadOnlyList<Row> Rows { get; } public UnitKind Kind { get; } public Task Work { get; } public int Done => Volatile.Read(ref _done); public int Total => Rows.Count * Each * 2; public int Each { get; } public bool Finished => Work.IsCompletedSuccessfully; public Exception? Error => Work.IsFaulted ? Work.Exception?.GetBaseException() : null;

    public AllRound(UnitKind kind, Package p, Tuning t, int runs = Runs)
    {
        Kind = kind; Each = runs; var tuning = t.Clone(); Rows = Foes.Select(f => new Row { Foe = f, Fight = Setup(kind, p, f, tuning), With = Setup(kind, p, f, tuning).Build().Snapshot(), Bare = Setup(kind, null, f, tuning).Build().Snapshot(), Got = new LabResult?[runs], Base = new LabResult?[runs] }).ToList();
        var opt = new ParallelOptions { MaxDegreeOfParallelism = Batch.Threads, CancellationToken = _stop.Token };
        // A few starts for everybody first, so the whole list sharpens together.
        Work = Task.Run(() => { for (int from = 0; from < Total; from += Rows.Count * 8) Parallel.For(from, Math.Min(Total, from + Rows.Count * 8), opt, i => { var r = Rows[i / 2 % Rows.Count]; int s = i / 2 / Rows.Count; (i % 2 == 0 ? r.Got : r.Base)[s] = (i % 2 == 0 ? r.With : r.Bare).Run(tuning, (ulong)s + 1, null, _stop.Token); Interlocked.Increment(ref _done); }); });
    }
    public void Cancel() => _stop.Cancel();

    static int Count(UnitKind k, float spend, Tuning t) => Math.Clamp((int)MathF.Round(spend / Math.Max(1, t[k].Cost)), 1, Matchup.MaxCount);
    /// <summary>Units that cannot win a fight by themselves bring a few rifles along.</summary>
    static bool Helper(UnitKind k) => k is UnitKind.Decoy or UnitKind.Medic or UnitKind.Jammer;
    public static Matchup Setup(UnitKind kind, Package? p, Foe f, Tuning t)
    {
        var m = new Matchup(); float share = Helper(kind) ? .3f : 1; m.Ours.Add(new() { Kind = kind, Count = Count(kind, Budget * share, t), Package = p }); if (Helper(kind)) m.Ours.Add(new() { Kind = UnitKind.Rifle, Count = Count(UnitKind.Rifle, Budget * (1 - share), t), Package = Packages.Kite() });
        foreach (var (k, s, q) in f.Units) m.Theirs.Add(new() { Kind = k, Count = Count(k, Budget * s, t), Package = q?.Clone() }); return m;
    }

    /// <summary>What the whole list adds up to, in a sentence or two.</summary>
    /// <param name="table">Leaves out what can be read off the list itself.</param>
    public string Verdict(bool table = false)
    {
        var strong = Rows.Where(r => r.Rate >= .75f).OrderByDescending(r => r.Rate).ToList(); var weak = Rows.Where(r => r.Rate <= .25f).OrderBy(r => r.Rate).ToList(); var gain = Rows.MaxBy(r => r.Gain)!; var cost = Rows.MinBy(r => r.Gain)!; var l = new List<string>();
        l.Add(strong.Count == Rows.Count ? "It beats everyone here." : weak.Count == Rows.Count ? "It loses to everyone here." : string.Join(" ", new[] { strong.Count == 0 ? "" : $"Strong against {Names(strong)}.", weak.Count == 0 ? "" : $"Weak against {Names(weak)}." }.Where(x => x != "")) is { Length: > 0 } s ? s : "Nothing here is a sure win or a sure loss for it."); if (table && strong.Count < Rows.Count && weak.Count < Rows.Count) l.Clear();
        if (gain.Gain >= 15) l.Add($"It helps most against {gain.Foe.Name}: {gain.Gain} more wins in a hundred than with no package."); else if (cost.Gain > -15) l.Add("So far it does about as well as no package at all."); if (cost.Gain <= -15) l.Add($"Against {cost.Foe.Name} you would do better with no package."); return string.Join(" ", l);
    }
    static string Names(List<Row> l) { var n = l.Take(3).Select(r => r.Foe.Name).ToList(); if (l.Count > 3) return string.Join(", ", n) + $" and {l.Count - 3} more"; return n.Count == 1 ? n[0] : string.Join(", ", n.Take(n.Count - 1)) + " and " + n[^1]; }

    /// <summary>The kind of unit a package was most likely written for.</summary>
    public static UnitKind For(Package p) => RuleGuide.Kinds.OrderByDescending(k => LabFight.Fit(p, k)).First();
}
