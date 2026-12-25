namespace Macrocraft.Sim;

/// <summary>One kind of unit on one package, against every other kind for the same money, played on the side. The field guide shows it for packages that nobody measured beforehand, and for numbers the player has changed.</summary>
public sealed class StrengthRun
{
    /// <summary>Fights against each kind, half of them with the sides swapped.</summary>
    public const int Runs = 24;
    readonly CancellationTokenSource _stop = new(); readonly UnitKind[] _foes; readonly int[] _points, _played; int _done;
    public Task Work { get; } public int Done => Volatile.Read(ref _done); public int Total => _foes.Length * Runs; public bool Finished => Work.IsCompletedSuccessfully;

    public StrengthRun(UnitKind kind, Package package, Tuning t)
    {
        var tuning = t.Clone(); _foes = Strengths.Kinds.Where(k => k != kind).ToArray(); _points = new int[_foes.Length]; _played = new int[_foes.Length]; var ways = new LabFight[_foes.Length, 2]; package = package.Clone();
        // A few against everybody first, so that all the results sharpen together.
        Work = Task.Run(() =>
        {
            for (int f = 0; f < _foes.Length; f++) { var turned = Strengths.Setup(_foes[f], kind, tuning); turned.Theirs[0].Package = package.Clone(); ways[f, 0] = Strengths.Setup(kind, _foes[f], tuning, package).Build().Snapshot(); ways[f, 1] = turned.Build().Snapshot(); }
            SideWork.For(Total, i => { int f = i % _foes.Length, n = i / _foes.Length; Interlocked.Add(ref _points[f], Strengths.PlayOne(ways[f, 0], ways[f, 1], tuning, n, _stop.Token).Points); Interlocked.Increment(ref _played[f]); Interlocked.Increment(ref _done); }, _stop.Token);
        }, _stop.Token);
    }
    /// <summary>Wins in a hundred so far, or null before the first fight is over.</summary>
    public int? Wins(UnitKind foe) { int f = Array.IndexOf(_foes, foe); if (f < 0) return null; int n = Volatile.Read(ref _played[f]); return n == 0 ? null : Math.Clamp((int)MathF.Round(50f * Volatile.Read(ref _points[f]) / n), 0, 100); }
    public void Cancel() => _stop.Cancel();
}
