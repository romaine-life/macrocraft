namespace Macrocraft.Sim;

/// <summary>Plays the same varied starts again with one rule switched over at a time, to see what each rule is worth in this fight.</summary>
public sealed class Worth
{
    public enum Side { Helps, Hurts, Nothing }

    /// <summary>One rule: how it did as it stands, and how the same starts went with it switched over (a rule that is on is turned off, and the other way round).</summary>
    public sealed class Of
    {
        public required Part Part; public required int Rule; public required bool On; public required int Runs; public int As, Other; public float Left, LeftOther, Foes, FoesOther; public Side Verdict; public bool Clear;
        /// <summary>A few words for the rule's card.</summary>
        public string Label => Verdict switch
        {
            Side.Nothing => "Makes no difference",
            Side.Helps => Clear ? On ? $"Without it: {Share(Other)}" : $"With it: {Share(Other)}" : On ? "Helps a little" : "Would help a little",
            // A small loss is no reason to throw a rule out, and saying "hurts" sends people the wrong way.
            _ => Clear ? On ? $"Better without: {Share(Other)}" : $"Worse with it: {Share(Other)}" : "Hardly matters",
        };
        /// <summary>The numbers behind it.</summary>
        public string Tip(bool goal)
        {
            string how = $"The same {Runs} starts, played with this rule turned {(On ? "off" : "on")}: {Other} {(goal ? "met the goal" : "were won")}, instead of {As}.";
            return Verdict == Side.Nothing ? how + (Other == As ? "" : " That could be luck.") : Clear ? how : how + $" On average you had {LeftOther:0.0} left instead of {Left:0.0}, and they had {FoesOther:0.0} instead of {Foes:0.0}.";
        }
        string Share(int n) => $"{MathF.Round(100f * n / Runs):0}%";
    }

    readonly CancellationTokenSource _stop = new(); readonly Of?[] _of; int _ready; public Task Work { get; } public Exception? Error => Work.IsFaulted ? Work.Exception?.GetBaseException() : null;
    /// <summary>How many rules have been measured so far.</summary>
    public int Ready => Volatile.Read(ref _ready);
    public IEnumerable<Of> Known { get { for (int i = 0, n = Ready; i < n; i++) if (_of[i] is { } x) yield return x; } }

    /// <param name="tested">The runs the package already has, seeds 1 and up, with every rule as it stands.</param>
    /// <param name="places">Which places in the fight run the package.</param>
    public Worth(LabFight f, Tuning t, int[] places, IReadOnlyList<LabResult> tested)
    {
        var tuning = t.Clone(); var fight = f.Snapshot(); var p = fight.Packages[places[0]]!; var spots = Enum.GetValues<Part>().SelectMany(part => p[part].Select((_, i) => (part, i))).ToArray(); _of = new Of?[spots.Length]; var opt = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Batch.Threads * 2 / 3), CancellationToken = _stop.Token };
        Work = Task.Run(() =>
        {
            for (int k = 0; k < spots.Length; k++)
            {
                var (part, i) = spots[k]; var x = fight.Snapshot(); foreach (int s in places) { var r = x.Packages[s]![part][i]; r.On = !r.On; }
                var got = new LabResult[tested.Count]; Parallel.For(0, got.Length, opt, n => got[n] = x.Run(tuning, tested[n].Seed, null, _stop.Token)); _of[k] = Judge(part, i, p[part][i].On, tested, got); Volatile.Write(ref _ready, k + 1);
            }
        });
    }
    public void Cancel() => _stop.Cancel();

    /// <summary>Compares the two start by start. Only says what the runs can carry: first how often it worked, then, if that ties, who had more left.</summary>
    public static Of Judge(Part part, int rule, bool on, IReadOnlyList<LabResult> now, IReadOnlyList<LabResult> other)
    {
        var o = new Of { Part = part, Rule = rule, On = on, Runs = now.Count, As = now.Count(r => r.Passed), Other = other.Count(r => r.Passed), Left = Avg(now, r => r.Left), LeftOther = Avg(other, r => r.Left), Foes = Avg(now, r => r.EnemyLeft), FoesOther = Avg(other, r => r.EnemyLeft) };
        int up = 0, down = 0; for (int i = 0; i < now.Count; i++) if (now[i].Passed != other[i].Passed) { if (other[i].Passed) up++; else down++; }
        // For a rule that is on, doing better with it off means it hurts. For a rule that is off, doing better with it on means it would help.
        if (Sweep.MoreThanLuck(up, down)) return Say(true, true); if (Sweep.MoreThanLuck(down, up)) return Say(false, true);
        var d = now.Zip(other, (a, b) => Margin(b) - Margin(a)).ToArray(); float mean = d.Average(), spread = MathF.Sqrt(d.Sum(x => (x - mean) * (x - mean)) / Math.Max(1, d.Length - 1)); if (MathF.Abs(mean) >= Notable && MathF.Abs(mean) > 3 * spread / MathF.Sqrt(d.Length)) return Say(mean > 0, false);
        o.Verdict = Side.Nothing; return o;
        Of Say(bool switched, bool clear) { o.Verdict = switched == on ? Side.Hurts : Side.Helps; o.Clear = clear; return o; }
    }
    /// <summary>The smallest difference worth a word: a tenth of an army, or about one unit out of ten. Less is true but only distracts.</summary>
    const float Notable = .1f;
    /// <summary>How far ahead we ended, from minus one to one.</summary>
    static float Margin(LabResult r) => (float)r.Left / Math.Max(1, r.Started) - (float)r.EnemyLeft / Math.Max(1, r.EnemyStarted);
    static float Avg(IReadOnlyList<LabResult> l, Func<LabResult, float> f) => l.Count == 0 ? 0 : l.Average(f);
}
