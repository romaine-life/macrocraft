namespace Macrocraft.Sim;

/// <summary>Plays the same varied starts with one number of one rule set to each value in its range.</summary>
public sealed class Sweep
{
    /// <summary>Which number: a rule's own (Cond is -1) or one of a condition's.</summary>
    public readonly record struct Spot(Part Part, int Rule, int Cond = -1, bool Within = false)
    {
        /// <summary>How close an enemy comes before a unit left alone does the same as on Attack.</summary>
        public static readonly Spot Alone = new(Part.LeftAlone, -1);
        public void Set(Package p, float v) { if (Rule < 0) { p.AloneWithin = v; return; } var r = p[Part][Rule]; if (Cond < 0) r.Value = v; else if (Within) r.When[Cond].Within = v; else r.When[Cond].Value = v; }
        public float Get(Package p) { if (Rule < 0) return p.AloneWithin; var r = p[Part][Rule]; return Cond < 0 ? r.Value : Within ? r.When[Cond].Within : r.When[Cond].Value; }
    }
    public readonly float[] Values; public readonly int Runs; readonly LabResult?[,] _r; readonly CancellationTokenSource _stop = new(); int _done, _played; public Task Work { get; }
    /// <summary>How many fights were really played. It ends below the total where values were given up early.</summary>
    public int Played => Volatile.Read(ref _played);
    public int Done => Volatile.Read(ref _done); public int Total => Values.Length * Runs; public bool Finished => Work.IsCompletedSuccessfully; public Exception? Error => Work.IsFaulted ? Work.Exception?.GetBaseException() : null;

    public Sweep(LabFight f, Tuning t, int[] squads, Spot spot, float[] values, int runs = 100) : this(values.Select(v => { var x = f.Snapshot(); foreach (int s in squads) spot.Set(x.Packages[s]!, v); return x; }).ToArray(), t, values, runs) { }
    /// <summary>The same for anything else that has values: one fight for each, as copies of their own.</summary>
    /// <param name="sure">With many values most are often hopeless. If this is one of them, every other one stops after a quarter of the starts when it is clearly worse than the best, and only this one always gets them all.</param>
    public Sweep(LabFight[] fights, Tuning t, float[] values, int runs = 100, int sure = -1)
    {
        Values = values; Runs = runs; _r = new LabResult?[values.Length, runs]; var tuning = t.Clone(); var opt = new ParallelOptions { MaxDegreeOfParallelism = Batch.Threads, CancellationToken = _stop.Token };
        // Start by start across all values, so the whole picture sharpens together.
        Work = Task.Run(() =>
        {
            var on = Enumerable.Range(0, values.Length).ToArray(); for (int s = 0; s < runs; s += 5)
            {
                if (sure >= 0 && s >= runs / 4) { float best = on.Max(v => Pass(v).Low); var good = on.Where(v => v == sure || Pass(v).High >= best).ToArray(); Interlocked.Add(ref _done, (on.Length - good.Length) * (runs - s)); on = good; }
                int from = s, n = on.Length * Math.Min(5, runs - s); Parallel.For(0, n, opt, i => { int v = on[i % on.Length], at = from + i / on.Length; _r[v, at] = fights[v].Run(tuning, (ulong)at + 1, null, _stop.Token); Interlocked.Increment(ref _done); Interlocked.Increment(ref _played); });
            }
        });
    }
    public void Cancel() => _stop.Cancel();

    /// <summary>Evenly spread values that fit the slider's steps, the present one among them.</summary>
    public static float[] Range(float min, float max, float step, float now, int most = 13)
    {
        int steps = Math.Max(1, (int)MathF.Round((max - min) / step)), n = Math.Min(most, steps + 1); var v = Enumerable.Range(0, n).Select(i => MathF.Round(min + MathF.Round((float)i * steps / Math.Max(1, n - 1)) * step, 4)).ToList();
        if (!v.Any(x => MathF.Abs(x - now) < step * .01f)) v.Add(now); return v.Distinct().Order().ToArray();
    }

    public IEnumerable<LabResult> At(int v) { for (int s = 0; s < Runs; s++) if (_r[v, s] is { } r) yield return r; }
    public (float Rate, float Low, float High, int N) Pass(int v)
    {
        int n = 0, k = 0; foreach (var r in At(v)) { n++; if (r.Passed) k++; } if (n == 0) return (0, 0, 1, 0); var (low, high) = Luck(k, n); return ((float)k / n, low, high, n);
    }
    /// <summary>Where the true rate most likely lies when this many of so many runs went well.</summary>
    public static (float Low, float High) Luck(int k, int n)
    {
        // Wilson's 95% range: sensible even near 0 and 100%.
        float p = (float)k / n, z = 1.96f, d = 1 + z * z / n, mid = (p + z * z / (2 * n)) / d, half = z * MathF.Sqrt(p * (1 - p) / n + z * z / (4f * n * n)) / d; return (MathF.Max(0, mid - half), MathF.Min(1, mid + half));
    }
    public float Health(int v) => At(v).Select(r => r.Health).DefaultIfEmpty(0).Average();

    /// <summary>
    /// Whether one value really did better than another. Both played the same starts, so only the starts where they came out differently count,
    /// and those have to lean one way by more than luck would.
    /// </summary>
    public bool Beats(int a, int b)
    {
        int up = 0, down = 0; for (int s = 0; s < Runs; s++) if (_r[a, s] is { } x && _r[b, s] is { } y && x.Passed != y.Passed) { if (x.Passed) up++; else down++; }
        return MoreThanLuck(up, down);
    }
    /// <summary>Of the starts that came out differently, whether clearly more went one way than the other.</summary>
    public static bool MoreThanLuck(int up, int down) => up - down > 2 * MathF.Sqrt(up + down) && up + down >= 5;
    /// <summary>The value with the best rate, by health left when several tie.</summary>
    public int Best => Enumerable.Range(0, Values.Length).MaxBy(v => (Pass(v).Rate, Health(v)));
    /// <summary>Every value that cannot be told apart from the best one.</summary>
    public int[] AsGood { get { int b = Best; return Enumerable.Range(0, Values.Length).Where(v => v == b || !Beats(b, v)).ToArray(); } }

    /// <summary>What the runs support saying, and no more.</summary>
    public string Verdict(float now, Func<float, string> say)
    {
        int b = Best; var good = AsGood; float top = Pass(b).Rate; int at = Array.FindIndex(Values, v => MathF.Abs(v - now) < .001f);
        if (top <= .02f) return "Hardly any run goes well at any value, so this number isn't what's wrong.";
        if (good.Length == Values.Length) return top >= .98f && Values.Select((_, i) => Pass(i).Rate).Min() >= .98f ? "Every value works here, so this number hardly matters in this fight." : "No value is clearly better than another. The differences here could be luck.";
        // Say a range only when the good values sit next to each other.
        bool run = good[^1] - good[0] == good.Length - 1; string which = good.Length == 1 ? $"{say(Values[b])} works best." : run ? $"Anything from {say(Values[good[0]])} to {say(Values[good[^1]])} works about equally well." : $"{say(Values[b])} did best, but {good.Length - 1} other {(good.Length == 2 ? "value is" : "values are")} too close to call.";
        return which + (at < 0 ? "" : good.Contains(at) ? $" You have {say(now)}, which is as good as any." : $" You have {say(now)}, which is worse.");
    }
}
