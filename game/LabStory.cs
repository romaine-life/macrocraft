using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

// What decided the run on screen, found by playing it again in the background. It waits until the score is in, so it never slows that down.
public partial class LabScreen
{
    Task<Story>? _asking; CancellationTokenSource? _stopAsking; Take? _askedFor; Story? _told; string _toldPrint = "";

    void Ask()
    {
        if (_askedFor != _a)
        {
            _stopAsking?.Cancel(); _asking = null; if (_running != null || _runningB != null || _job != null) return; _askedFor = _a; if (_a == null || _a.Result.Won || _a.Fork >= 0) return;
            // Straight from a battle, it is the same fight, so the answer is already known.
            if (_told != null && _seed == 0 && _a.Fight.Fingerprint() == _toldPrint) { _a.Why = _told; return; }
            if (_stopAsking == null) TreeExiting += () => _stopAsking?.Cancel();
            _stopAsking = new(); _asking = new Inquest(_a.Fight, _a.Tuning, _a.Seed, _a.Rec, Sc.Given.Concat(Ours(Sc).Select(i => _a.Fight.Packages[i]).OfType<Package>())).Start(_stopAsking.Token);
        }
        if (_asking is not { IsCompleted: true } j) return; _asking = null; if (j.IsFaulted) { GD.PushError(j.Exception!.ToString()); return; } if (!j.IsCompletedSuccessfully) return;
        // Whoever is looking at the moment it turned stays with it, should that be a little earlier or later than it seemed.
        bool there = !_play && _at == _a!.Turn; _a!.Why = j.Result; if (there) Turn();
    }
}
