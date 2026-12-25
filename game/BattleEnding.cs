using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

// How a fight ends on screen. The blow that decides it gets a second to itself: the table runs on at a quarter of its speed, all goes quiet but the last body
// or the gate giving way, and the view sinks towards the place. Then a breath of silence, the phrase of music, and the result slides in at the side.
// After a win, whoever is left comes together beside it and cheers.
// Everything the result needs is worked out from the first moment on, so none of this makes anybody wait longer for it.
public partial class BattleScreen
{
    const float Blow = 1, Breath = .34f, Slow = .25f;
    /// <summary>Keys and clicks this soon after the end were still meant for the fight.</summary>
    const float Late = .4f;
    V2? _clash; Vector2 _from; float _moved, _zoomed, _blow = -1, _since; (float Low, float Zoom) _lookFrom, _lookTo; bool _hushed, _well, _atGoal; ulong _toldAt;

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

    void TellIt(bool phrase) { if (_blow < 0) return; _blow = -1; _since = 0; _toldAt = Time.GetTicksMsec(); Sfx.PlayPhrase(phrase); if (_well) Gather(); }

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
        _moved = 0; _from = View.Focus; _zoomed = View.Zoom; _lookFrom = (0, _zoomed); _lookTo = (1, Math.Max(Math.Min(_zoomed, 14), Math.Min(25, _zoomed * .8f))); _well = good; _atGoal = end is { Goal: true }; Stand = null; View.Slack = View.Zoom * .4f; View.Decided = end is { Goal: true } g ? g.At : null; View.DecidedWell = good; _base?.Close(); _hud.Refresh();
    }
    /// <summary>Where the winners stand together for the last picture.</summary>
    public V2? Stand { get; private set; }
    /// <summary>How far a commander's big card reaches in from the left once their last fight is won. The winners stand between it and the result.</summary>
    public float TakenLeft; float _taken;
    /// <summary>Their commander has left the table: the view comes to rest on the winners again.</summary>
    public void BackToWinners() { if (Stand is { } at && Over && !Replaying) { _clash = at; _from = View.Focus; _moved = 49; } }
    /// <summary>A win belongs to whoever is left. They come together where most of them are, turn round to the player and cheer, and the view goes down to them. Where a place decided the fight, that place stays in the picture, and they cheer where they stand.</summary>
    void Gather()
    {
        var us = Now.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).ToList(); if (us.Count == 0) return; if (_atGoal || Sc.FullBase || Now.Units.Any(u => u.Team == 1 && u.Kind.IsSoldier())) { View.Parade([], Hurried); return; } // nobody turns his back on an enemy who still stands
        var thick = us.MinBy(u => us.Sum(o => MathF.Min(10, V2.Distance(u.Pos, o.Pos)))).Pos; bool Way(V2 a, V2 b) { for (int i = 1; i < 10; i++) if (World.Map.Blocked(V2.Lerp(a, b, i / 10f), .3f)) return false; return true; }
        var near = us.Where(u => V2.Distance(u.Pos, thick) < 11 && Way(u.Pos, thick)).OrderBy(u => V2.Distance(u.Pos, thick)).Take(45).ToList(); const float Side = 1.3f, Deep = 1.45f;
        int wide = Math.Clamp((int)MathF.Ceiling(MathF.Sqrt(near.Count * 1.5f)), 1, 9), rows = (near.Count + wide - 1) / wide; V2 half = new((wide - 1) * Side / 2 + Side / 4, (rows - 1) * Deep / 2);
        // The nearest ground with room for all of them, and better with nobody lying on it or in front of it.
        bool Room(V2 c) { for (int r = 0; r < rows; r++) for (int i = 0; i < wide; i++) { var p = Place(c, r, i, wide); if (p.X < 1 || p.Y < 1 || p.X > Sc.Width - 1 || p.Y > Sc.Height - 1 || World.Map.Blocked(p, .6f)) return false; } return true; }
        V2 Place(V2 c, int row, int i, int of) => c + new V2((i - (of - 1) / 2f) * Side + (row % 2 == 0 ? -Side / 4 : Side / 4), half.Y - row * Deep);
        V2? best = null; float cost = float.MaxValue; for (int y = -7; y <= 7; y++) for (int x = -7; x <= 7; x++) { var c = thick + new V2(x, y); float k = new V2(x, y).Length() * .3f + View.Lying(c - half - new V2(1, .6f), c + half + new V2(1, 2.6f)); if (k < cost && Room(c)) { cost = k; best = c; } }
        if (best is not { } at) { View.Parade([], Hurried); return; }
        // Whoever is lowest on the screen comes to the front, a captain to the middle of it, and nobody crosses the whole row.
        var line = near.OrderByDescending(u => u.Captain).ThenByDescending(u => u.Pos.Y).Chunk(wide).ToList(); var spots = new List<(int, V2)>();
        for (int r = 0; r < line.Count; r++) { var row = line[r].OrderBy(u => u.Pos.X).ToList(); int lead = row.FindIndex(u => u.Captain); if (r == 0 && lead >= 0) { var c = row[lead]; row.RemoveAt(lead); row.Insert(row.Count / 2, c); } for (int i = 0; i < row.Count; i++) spots.Add((row[i].Id, Place(at, r, i, row.Count))); }
        View.Parade(spots, Hurried); Stand = at; if (_clash == null) return; // the player is looking somewhere else
        // As near as they all fit into the middle of what the result leaves free, and never less than half as big again as in the fight.
        var v = GetViewport().GetVisibleRect().Size; float room = ResultCard.Free(v).X * 2 * .55f / (half.X * 2 + 1.4f); _clash = at; _from = View.Focus; _moved = Hurried ? 99 : 0; _lookFrom = (View.Low, View.Zoom); _lookTo = (2.3f, Math.Clamp(View.PixelsPerUnit * View.Zoom / room, 10, Math.Max(10, _zoomed / 1.5f)));
    }

    /// <summary>The camera is back at its usual height, for a replay or for playing on.</summary>
    void Unsettle() { _clash = Stand = null; _well = false; View.Slack = View.Low = 0; if (_zoomed > 0) View.ZoomTo = _zoomed; _zoomed = 0; }

    /// <summary>Clicks and scrolling in the first moment were still meant for the fight, so they do not stop the camera yet.</summary>
    bool StillFighting => _clash != null && _moved < Late;
    /// <summary>Sets off gently, crosses the table and comes to rest, a little lower and closer than before.</summary>
    void LastLook(V2 at, float dt)
    {
        // Measured through the camera as it stands, so it stays right while the camera sinks.
        _taken = Mathf.Lerp(_taken, TakenLeft, 1 - MathF.Exp(-dt * 5)); var g = View.Ground(ResultCard.Free(GetViewport().GetVisibleRect().Size) + new Vector2(_taken / 2, 0)); var to = View.Kept(new(at.X + View.Focus.X - g.X, at.Y + View.Focus.Y - g.Y));
        _moved += dt; float t = Math.Min(1, _moved / Math.Clamp(.45f + _from.DistanceTo(to) * .017f, .7f, Blow)); View.Focus = t >= 1 && _moved < 50 ? View.Focus.Lerp(to, 1 - MathF.Exp(-dt * 6)) : _from.Lerp(to, t = t * t * (3 - 2 * t));
        View.Low = Mathf.Lerp(_lookFrom.Low, _lookTo.Low, t); View.Zoom = View.ZoomTo = Mathf.Lerp(_lookFrom.Zoom, _lookTo.Zoom, t);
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
