using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

// How a fight ends on screen. The blow that decides it gets a second to itself: the table runs on at a quarter of its speed, all goes quiet but the last body
// or the gate giving way, and the view sinks towards the place. Then a breath of silence, the phrase of music, and the result slides in at the side.
// Everything the result needs is worked out from the first moment on, so none of this makes anybody wait longer for it.
public partial class BattleScreen
{
    const float Blow = 1, Breath = .34f, Slow = .25f;
    /// <summary>Keys and clicks this soon after the end were still meant for the fight.</summary>
    const float Late = .4f;
    V2? _clash; Vector2 _from; float _moved, _zoomed, _blow = -1, _since; bool _hushed; ulong _toldAt;

    /// <summary>The fight is decided, and its last blow is still being shown. The result waits.</summary>
    public bool LastBlow => _blow >= 0;
    /// <summary>The fight is over and its result is on screen.</summary>
    public bool Told => Over && !LastBlow;
    /// <summary>The player did not want to see the last blow out, so the result comes at once.</summary>
    public bool Hurried { get; private set; }

    void StrikeLast() { _blow = 0; Hurried = false; _acc = 0; Sfx.HoldPhrase(); }

    /// <returns>How fast the table runs just now, against its usual speed.</returns>
    float Ending(float dt)
    {
        if (!_ended || Replaying) { if (_hushed) { _hushed = false; Sfx.Still = 0; } return 1; }
        _hushed = true; if (_blow >= 0 && (_blow += dt) >= Blow + Breath) TellIt(true);
        if (_blow >= 0) { Sfx.Still = Math.Min(1, _blow / .09f); return Slow; }
        // Behind the result the table wakes up again, more quietly than before.
        _since += dt; Sfx.Still = Math.Max(.7f, 1 - _since); return Math.Min(1, Slow + _since * 1.3f);
    }

    void TellIt(bool phrase) { if (_blow < 0) return; _blow = -1; _since = 0; _toldAt = Time.GetTicksMsec(); Sfx.PlayPhrase(phrase); }

    /// <summary>Enter and the retry key never wait for the last blow. Any other key or click ends it too, once it can no longer have been meant for the fight.</summary>
    void Hurry(InputEvent ev)
    {
        if (_blow < 0 || ev is not (InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true })) return;
        bool on = ev is InputEventKey k && (k.Keycode is Key.Enter or Key.KpEnter || Keys.Map.Find(Keys.Name(k), k.CtrlPressed, k.ShiftPressed, k.AltPressed, KeyWhen.Fight).Id == "restart"); if (!on && _blow < Late) return;
        Hurried = true; _moved = 99; TellIt(!on);
    }

    /// <summary>Shows where the fight was decided, beside the result: a gate, a cart, whoever had to live, whoever was left when time ran out, or the last body to fall. Failing all that, the last clash.</summary>
    /// <param name="won">For fights with a judge of their own. When that one sees it differently, no single place decided it.</param>
    protected void Settle(bool? won = null)
    {
        bool good = won ?? World.Winner == 0; Aim = Cursor.None; var end = good == (World.Winner == 0) ? World.EndedAt(Rec) : null; _clash = end?.At ?? Sim.Story.Action(Rec, Rec.Frames.Count - 1, 120, 0, new(View.Focus.X, View.Focus.Y));
        _moved = 0; _from = View.Focus; _zoomed = View.Zoom; View.Slack = View.Zoom * .4f; View.Decided = end is { Goal: true } g ? g.At : null; View.DecidedWell = good; _base?.Close(); _hud.Refresh();
    }
    /// <summary>The camera is back at its usual height, for a replay or for playing on.</summary>
    void Unsettle() { _clash = null; View.Slack = View.Low = 0; if (_zoomed > 0) View.ZoomTo = _zoomed; _zoomed = 0; }

    /// <summary>Clicks and scrolling in the first moment were still meant for the fight, so they do not stop the camera yet.</summary>
    bool StillFighting => _clash != null && _moved < Late;
    /// <summary>Sets off gently, crosses the table and comes to rest, a little lower and closer than before.</summary>
    void LastLook(V2 at, float dt)
    {
        // Measured through the camera as it stands, so it stays right while the camera sinks.
        var g = View.Ground(ResultCard.Free(GetViewport().GetVisibleRect().Size)); var to = View.Kept(new(at.X + View.Focus.X - g.X, at.Y + View.Focus.Y - g.Y));
        _moved += dt; float t = Math.Min(1, _moved / Math.Clamp(.45f + _from.DistanceTo(to) * .017f, .7f, Blow)); View.Focus = t >= 1 && _moved < 50 ? View.Focus.Lerp(to, 1 - MathF.Exp(-dt * 6)) : _from.Lerp(to, t = t * t * (3 - 2 * t));
        View.Low = t; View.Zoom = View.ZoomTo = Mathf.Lerp(_zoomed, Math.Max(Math.Min(_zoomed, 14), Math.Min(25, _zoomed * .8f)), t);
    }

    // ---- what is left of the last try

    static readonly Dictionary<string, V2[]> Fell = new(); string Place => Sc.FullBase ? "" : Sc.Id + "|" + Sc.Title;
    /// <summary>Hangs the lamp over the table, and marks where the player's own fell the last time this fight was tried. A win wipes the chalk away.</summary>
    void Dress() { View.Chalk = Fell.GetValueOrDefault(Place, []); AddChild(new Lamp(View)); }
    void KeepChalk()
    {
        if (Place == "" || TookOverAt != null || !Started) return; if (World.Winner == 0) { Fell.Remove(Place); return; }
        var fell = Rec.Frames.Take(_endAt < 0 ? Rec.Frames.Count : _endAt + 1).SelectMany(f => f.Events).Where(e => e.Kind == EvKind.Death && e.Other == 0).Select(e => e.A).ToArray(); if (fell.Length > 0) Fell[Place] = fell;
    }
}
