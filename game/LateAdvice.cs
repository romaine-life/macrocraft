using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// Finding out what decided a loss takes a second or two, and many players are back in the fight before that. The search then goes on here,
/// and its advice reaches the new try as soon as there is any. Only for the last loss: an older reason is of no use to anybody.
/// </summary>
public partial class LateAdvice : Node
{
    // The game may be closed at any moment, and no search may still be running while the engine is taken apart. By then each has been told to stop.
    static Task? _last; static LateAdvice() => ((SceneTree)Engine.GetMainLoop()).Root.TreeExiting += () => { if (_last is { } t) Task.WaitAny([t], 1000); };
    /// <summary>Every search for a reason is named here when it starts, wherever it ends up.</summary>
    public static Task<Story> Started(Task<Story> search) { _last = search; return search; }

    static LateAdvice? _now; readonly Scenario _s; readonly Task<Story> _search; readonly CancellationTokenSource _stop; readonly Func<string?, string?> _say;
    LateAdvice(Scenario s, Task<Story> search, CancellationTokenSource stop, Func<string?, string?> say) { _s = s; _search = search; _stop = stop; _say = say; ProcessMode = ProcessModeEnum.Always; }

    /// <summary>The advice for this fight is still being worked out.</summary>
    public static bool For(Scenario s) => _now != null && _now._s.Id == s.Id;
    /// <param name="say">How the fight would have put it: after a first loss it may only nudge.</param>
    public static void Wait(Scenario s, Task<Story> search, CancellationTokenSource stop, Func<string?, string?> say) { Drop(); Main.I.AddChild(_now = new(s, search, stop, say)); }
    /// <summary>This fight has been played to its end again, so the old reason is about nothing any more.</summary>
    public static void Forget(Scenario s) { if (For(s)) Drop(); }
    static void Drop() { if (_now is not { } old) return; _now = null; old._stop.Cancel(); if (IsInstanceValid(old)) old.QueueFree(); }
    public override void _Process(double dt)
    {
        if (_now != this || !_search.IsCompleted) return; _now = null; QueueFree();
        if (_search.IsCompletedSuccessfully) Profile.Lost(_s, _say(_search.Result.Advice)); else if (_search.IsFaulted) GD.PushError(_search.Exception!.ToString());
    }
    public override void _ExitTree() => _stop.Cancel();
}
