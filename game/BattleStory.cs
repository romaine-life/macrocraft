using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

// What decided a fight is found by playing it again in the background, many times. The result card waits for the answer, and the replay's mark and its sentence follow it.
public partial class BattleScreen
{
    Task<Story>? _asking; CancellationTokenSource? _stopAsking;
    /// <summary>The reason is still being worked out.</summary>
    public bool Asking => _asking != null;
    /// <summary>What to try next, for the result and for the next try.</summary>
    public string? Advice => Handed && Sc.Lesson != "" ? Rec.Named(Sc.Lesson) : Say(Story?.Advice);
    string? Say(string? found) => found != null && _firstLoss && Sc.Nudge != "" && Story is not { Fooled: true } ? Rec.Named(Sc.Nudge) : found;

    /// <summary>Called when a fight ends, once the plain facts are in.</summary>
    protected void Ask()
    {
        if (Sc.FullBase) return; _stopAsking = new(); _asking = LateAdvice.Started(new Inquest(Sc, World.T, World.Log, Rec, _endAt, Slots.Concat(Spare)).Start(_stopAsking.Token));
    }
    /// <summary>The player goes on before the reason is known. After a loss the search does too, for the advice.</summary>
    public void PassOn() { if (_asking == null || _stopAsking == null || !Profile.Counts(this) || World.Winner == 0 || Handed && Sc.Lesson != "") return; LateAdvice.Wait(Sc, _asking, _stopAsking, Say); _asking = null; _stopAsking = null; }
    /// <summary>For scripted runs, which do not wait for a result card.</summary>
    void HearNow() { if (_asking is { } a) Task.WaitAny([a], 20000); Hear(); }
    void Hear()
    {
        // Taking over from the replay throws the ending away, and the reason for it.
        if (Story == null && _asking != null) { _stopAsking?.Cancel(); _asking = null; }
        if (_asking is { IsCompleted: true } a)
        {
            _asking = null; if (a.IsFaulted) GD.PushError(a.Exception!.ToString());
            else if (a.IsCompletedSuccessfully) { Story = a.Result; Profile.Ended(this); }
        }
    }
}

/// <summary>What a result says about how the fight went. Until the reason is known it says that it is being looked for. Every result uses this one, so they all say the same.</summary>
public partial class WhyLines : VBoxContainer
{
    readonly BattleScreen _b; bool _waiting; /// <summary>The last word is in.</summary>
    public event Action? Known;
    public WhyLines(BattleScreen b) { _b = b; CustomMinimumSize = new(0, 62); }
    /// <summary>After a win that is being looked into, what won it takes the place of the lines that only count. One step later, because a parent takes no other children while its own are getting ready.</summary>
    public override void _Ready() { Tell(); if (_b.Winning != null) Callable.From(() => { if (IsInstanceValid(this) && IsInsideTree()) WonByLine.InPlaceOf(this, _b); }).CallDeferred(); }
    public override void _Process(double d) { if (_waiting && !_b.Asking) Tell(); }
    void Tell()
    {
        if (_b.Story is not { } s) return; this.Clear(); _waiting = _b.Asking; if (_waiting && !s.Won) { AddChild(Ui.Label("Playing it again to see what decided it...", 21, Ui.Dim)); return; }
        for (int i = 0; i < s.Lines.Count; i++) AddChild(Ui.Label(s.Lines[i], i == 0 ? 22 : 19, null, true)); if (!_waiting && s.Line is { } line) AddChild(new FollowedPlate(_b, line)); if (!_waiting) Known?.Invoke();
    }
}
