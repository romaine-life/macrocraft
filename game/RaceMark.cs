using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// How many soldiers better or worse this try stands than the player's best one did in the same second, in two words to the right of the balance of strength. While both are level there is nothing.
/// It keeps the race as well: it counts the try from its recording, and hands it to the save when it is over. A try that was taken over from a replay or a last chance is no race, and neither is any other kind of fight.
/// </summary>
public partial class RaceMark : Drawn
{
    const string Beaten = "Your best try yet";
    /// <summary>What <see cref="Race.Print"/> found, for each fight and tuning of this evening.</summary>
    static readonly Dictionary<string, string> Prints = new();
    RaceCount _count = new(); RaceLead? _lead; string _key = ""; string? _print; Task<string>? _asking; readonly CancellationTokenSource _stop = new(); bool _races, _kept, _best; string _says = "", _told = ""; string? _log = Main.Auto == null ? null : ""; float _in;

    public RaceMark(BattleScreen b) : base(b) { SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); OffsetBottom = 80; MouseFilter = MouseFilterEnum.Ignore; Theme = Ui.Theme; Modulate = Colors.Transparent; }

    public override void _Ready()
    {
        var s = B.Sc; _races = B.GetType() == typeof(BattleScreen) && (Campaign.All.Any(x => x.Id == s.Id) || ChallengesScreen.Has(s)) && Race.Fits(s); SetProcess(_races); if (!_races) return;
        var t = B.World.T.Clone(); _key = s.Id + " " + t.ToJson(); if (Prints.TryGetValue(_key, out var known)) { Known(known); return; }
        var stop = _stop.Token; _asking = Task.Run(() => { string p = ""; SideWork.For(1, _ => p = Race.Print(s, t, stop), stop); return p; }, stop);
    }
    /// <summary>The fight is played through once by itself on a thread, and that must be out before the screen goes: the game cannot close under it.</summary>
    public override void _ExitTree() { _stop.Cancel(); try { _asking?.Wait(2000); } catch (AggregateException) { } _asking = null; if (_races) Follow(); Report(); }
    /// <summary>A scripted game says once, in one line, what stood here and when.</summary>
    void Report() { if (_log is { Length: > 0 }) GD.Print($"auto: race in {B.Sc.Id}:{_log}"); _log = null; }

    /// <summary>Now it is certain which fight this is, so the old try can be looked up. The race is run again from the start, because the lead comes from every moment so far.</summary>
    void Known(string print) { _print = print; _count = new(); _lead = Profile.RaceFor(B.Sc.Id, print) is { } best ? new(best, B.World.T) : null; }

    void Follow()
    {
        if (B.TookOverAt != null || B.Trying) { _races = false; return; }
        while (_count.Read(B.Rec, B.EndTick)) _lead?.See(_count.Tick, _count.Now);
        if (B.Over && !_kept && _print != null) { _kept = true; _lead?.Settle(); _best = Profile.KeepRace(B.Sc.Id, _count.Done(_print)); }
    }

    public override void _Process(double d)
    {
        if (_asking is { IsCompleted: true } done) { _asking = null; if (done.IsCompletedSuccessfully) Known(Prints[_key] = done.Result); else GD.PushWarning("This try can't be compared with the last ones. " + done.Exception?.GetBaseException().Message); }
        if (_races) Follow();
        // Once it is over, whoever was ahead at this second but did not beat the old try would only be puzzled to read so.
        string says = !_races || B.Replaying ? "" : _best ? Beaten : _lead == null || _kept && _lead.Now > 0 ? "" : Race.Words(_lead.Shown);
        if (says != _told) { _told = says; if (_log != null) _log += $" {Hud.Clock(B.ClockTick * World.Dt)} (tick {B.ClockTick}) {(says == "" ? "nothing" : says)}."; }
        if (_kept) Report();
        if (says != "" && says != _says) { _says = says; QueueRedraw(); }
        // It comes and goes softly, because it is read out of the corner of the eye.
        float to = says == "" ? 0 : 1; if (_in == to) return; _in = Mathf.MoveToward(_in, to, (float)d * 5); Modulate = new(1, 1, 1, _in); QueueRedraw();
    }

    public override void _Draw()
    {
        // The plate of the bar ends 258 to the right of the middle.
        if (_in <= 0 || _says == "") return; float x = MathF.Round(Size.X / 2) + 266, w = Wide(_says, 20); Back(new(x, 10, w + 28, 38)); Text(new(x + 14, 36), _says, 20, _says.EndsWith("behind") ? Ui.Bad : Ui.Good);
    }
}
