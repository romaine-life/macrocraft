using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

// What decided a fight is found by playing it again in the background, many times. The result card waits for the answer, and the replay's mark and its sentence follow it.
public partial class BattleScreen
{
    Task<Story>? _asking; CancellationTokenSource? _stopAsking;
    /// <summary>The reason is still being worked out.</summary>
    public bool Asking => _asking != null;

    void Ask()
    {
        if (Sc.FullBase) return; _stopAsking = new(); _asking = new Inquest(Sc, World.T, World.Log, Rec, _endAt, Slots).Start(_stopAsking.Token); TreeExiting += _stopAsking.Cancel;
    }
    /// <summary>For scripted runs, which do not wait for a result card.</summary>
    void HearNow() { if (_asking is { } a) Task.WaitAny([a], 20000); Hear(); }
    void Hear()
    {
        // Taking over from the replay throws the ending away, and the reason for it.
        if (Story == null && _asking != null) { _stopAsking?.Cancel(); _asking = null; }
        if (_asking is { IsCompleted: true } a)
        {
            _asking = null; if (a.IsFaulted) GD.PushError(a.Exception!.ToString());
            else if (a.IsCompletedSuccessfully) Story = a.Result;
        }
    }
}
