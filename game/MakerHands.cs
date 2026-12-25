using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

// What the mouse does to the table. Everything on it can be dragged, and so can the table itself.
public partial class MakerScreen
{
    enum Hold { None, Pan, Squad, Tip, Wall, WallCorner, Draw, Gate, GateCorner, Ring, RingEdge, Way }
    /// <summary>Something out of the tray that is not on the table yet.</summary>
    public readonly record struct InHand(What What, UnitKind Kind = default, int Team = 0);
    Hold _hold; int _at, _corner; V2 _off, _fixed; bool _moved, _along; Vector2 _downAt, _mouse; InHand? _hand; Thing _hover;
    /// <summary>For the marks: what is being drawn right now, what is in the hand, and what the mouse is on.</summary>
    public Wall? Drawing { get; private set; } public InHand? Hand => _hand; public Thing Hover => _hover; public V2 MouseOn => _view.Ground(_mouse); public bool Busy => _hold != Hold.None && _moved;

    /// <summary>The mouse is over the table itself, not over a panel.</summary>
    public bool OnTable(Vector2 p) => Modal.Top == null && !_plates.Any(c => c.IsVisibleInTree() && c.GetGlobalRect().HasPoint(p));
    static V2 Snap(V2 p) { var s = D.Now; p = FightMaker.Half(p); return new(Math.Clamp(p.X, .5f, s.Width - .5f), Math.Clamp(p.Y, .5f, s.Height - .5f)); }
    static V2 Edgewise(V2 p) { var s = D.Now; p = FightMaker.Half(p); return new(Math.Clamp(p.X, 0, s.Width), Math.Clamp(p.Y, 0, s.Height)); }
    /// <summary>What is in the hand, shown where it would stand.</summary>
    Squad? Ghost => _hand is { What: What.Squad } h && OnTable(_mouse) ? FightMaker.New(D.Now, h.Kind, h.Team, Snap(MouseOn)) : null;

    void Take(InHand? h) { _hand = h; _along = h != null; _dirty = true; if (h != null) { Sfx.Play("click"); GetViewport().GuiReleaseFocus(); } }
    public void Pick(Thing t) { if (D.On == t) return; D.On = t; _stale = true; Light(); }

    // ------------------------------------------------------------------ what is where

    bool Near(V2 w, Vector2 p, float px = 17) => _view.Screen(w).DistanceTo(p) < px;
    static bool In(Wall w, V2 g, float more = 0) => g.X > w.X - more && g.X < w.X + w.W + more && g.Y > w.Y - more && g.Y < w.Y + w.H + more;
    public static V2[] Corners(Wall w) => [new(w.X, w.Y), new(w.X + w.W, w.Y), new(w.X + w.W, w.Y + w.H), new(w.X, w.Y + w.H)];
    static Wall Area(Gate g) => new(g.X, g.Y, g.W, g.H);
    /// <summary>The handle on the edge of a ring that makes it bigger.</summary>
    public static V2 Grip(V2 ring) => ring + new V2(D.Now.SpotSize * .7071f, D.Now.SpotSize * .7071f);

    /// <summary>What a press at this point of the screen would take hold of.</summary>
    (Thing T, Hold H, int Corner) Under(Vector2 p)
    {
        var s = D.Now; var g = _view.Ground(p); var on = D.On;
        // The handles of what is picked lie on top of everything else.
        if (on.What == What.Squad && s.Squads[on.At] is var q) { if (q.Attack is { } a && Near(a, p, 20)) return (on, Hold.Tip, 0); if (q.March is { } m) for (int i = 0; i < m.Length; i++) if (Near(m[i], p, 20)) return (on, Hold.Way, i); }
        if (on.What == What.Wall) { var c = Corners(s.Walls[on.At]); for (int i = 0; i < 4; i++) if (Near(c[i], p)) return (on, Hold.WallCorner, i); }
        if (on.What == What.Gate) { var c = Corners(Area(s.Gates[on.At])); for (int i = 0; i < 4; i++) if (Near(c[i], p)) return (on, Hold.GateCorner, i); }
        if (on.What == What.Ring && Near(Grip(s.Spots[on.At]), p)) return (on, Hold.RingEdge, 0);
        // A miniature stands up from the ground, so its middle is what counts, a little above where its feet are.
        int best = -1; float near = 1; for (int i = 0; i < _frame.Units.Length; i++) { ref var u = ref _frame.Units[i]; if (_squadOf[i] < 0 || _squadOf[i] >= s.Squads.Count) continue; float d = _view.Screen(u.Pos, .45f).DistanceTo(p) / MathF.Max(13, u.Radius * 1.55f * _view.PixelsPerUnit); if (d < near) { near = d; best = _squadOf[i]; } }
        if (best >= 0) return (new(What.Squad, best), Hold.Squad, 0);
        for (int i = 0; i < s.Squads.Count; i++) if (s.Squads[i].Attack is { } to && s.Squads[i].Team == 1 && Near(to, p)) return (new(What.Squad, i), Hold.Tip, 0);
        for (int i = s.Walls.Length - 1; i >= 0; i--) if (In(s.Walls[i], g, .3f)) return (new(What.Wall, i), Hold.Wall, 0);
        for (int i = 0; i < s.Gates.Length; i++) if (In(Area(s.Gates[i]), g, .3f)) return (new(What.Gate, i), Hold.Gate, 0);
        for (int i = 0; i < s.Spots.Length; i++) if (V2.Distance(s.Spots[i], g) < s.SpotSize) return (new(What.Ring, i), Hold.Ring, 0);
        return (default, Hold.Pan, 0);
    }

    // ------------------------------------------------------------------ press, drag, let go

    /// <summary>What is in the hand is followed everywhere, and so is a drag, so one that ends over a panel still ends.</summary>
    public override void _Input(InputEvent e)
    {
        if (e is InputEventMouseMotion m) { _mouse = m.Position; if (_hand is { What: What.Squad }) _dirty = true; if (_hold != Hold.None) Move(m.Position); else if (Modal.Top == null) Point(m.Position); return; }
        if (Modal.Top != null || e is not InputEventMouseButton b) return; _mouse = b.Position;
        if (b.ButtonIndex == MouseButton.Left && !b.Pressed && _hold != Hold.None) { Up(b.Position); return; }
        if (b.ButtonIndex is MouseButton.Middle or MouseButton.Right && !b.Pressed && _hold == Hold.Pan) { _hold = Hold.None; return; }
        if (_hand is not { } h) return; bool table = OnTable(b.Position);
        if (b.ButtonIndex == MouseButton.Right && b.Pressed) { Take(null); GetViewport().SetInputAsHandled(); }
        else if (b.ButtonIndex != MouseButton.Left) return;
        // Dragged straight out of the tray. A plain click there leaves it in the hand for the next click instead.
        else if (!b.Pressed) { if (_along && table) Put(h, b.Position, b.ShiftPressed); _along = false; }
        else if (table) { if (h.What is What.Wall or What.Gate) Begin(h.What, b.Position); else Put(h, b.Position, b.ShiftPressed); GetViewport().SetInputAsHandled(); }
        else Take(null);
    }
    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true } b) return; GetViewport().GuiReleaseFocus();
        switch (b.ButtonIndex)
        {
            case MouseButton.Left: Down(b.Position); break;
            case MouseButton.Middle or MouseButton.Right: _hold = Hold.Pan; _downAt = b.Position; _moved = true; _off = _view.Ground(b.Position); break;
            case MouseButton.WheelUp: _view.ZoomTo = MathF.Max(13, _view.ZoomTo * .87f); break; case MouseButton.WheelDown: _view.ZoomTo = MathF.Min(Farthest, _view.ZoomTo * 1.15f); break;
        }
        AcceptEvent();
    }
    void Point(Vector2 p) { var t = _hand == null && OnTable(p) ? Under(p).T : default; if (t == _hover) return; _hover = t; MouseDefaultCursorShape = t.What == What.Nothing ? CursorShape.Arrow : CursorShape.PointingHand; Light(); }

    void Down(Vector2 p)
    {
        var (t, h, corner) = Under(p); _downAt = p; _moved = false; (_hold, _corner, _at) = (h, corner, t.At); var g = _view.Ground(p); var s = D.Now; if (h == Hold.Pan) { _off = g; return; } if (D.On != t) { Sfx.Play("click", .5f); Pick(t); }
        _off = g - h switch { Hold.Squad => new(s.Squads[t.At].X, s.Squads[t.At].Y), Hold.Tip => s.Squads[t.At].Attack!.Value, Hold.Way => s.Squads[t.At].March![corner], Hold.Wall => new(s.Walls[t.At].X, s.Walls[t.At].Y), Hold.Gate => new(s.Gates[t.At].X, s.Gates[t.At].Y), Hold.Ring => s.Spots[t.At], _ => g };
        if (h is Hold.WallCorner or Hold.GateCorner) _fixed = Corners(h == Hold.WallCorner ? s.Walls[t.At] : Area(s.Gates[t.At]))[(corner + 2) % 4];
    }

    void Move(Vector2 p)
    {
        // A click that slips by a few pixels moves nothing.
        if (!_moved) { if (p.DistanceTo(_downAt) < 6) return; _moved = true; if (_hold is not (Hold.Pan or Hold.Draw)) D.Mark(); }
        var g = _view.Ground(p); var s = D.Now; var to = Snap(g - _off);
        switch (_hold)
        {
            case Hold.Pan: _view.Focus += new Vector2(_off.X - g.X, _off.Y - g.Y); _view.PlaceCamera(0); return;
            case Hold.Draw: Drawing = Box(_fixed, Edgewise(g)); return;
            case Hold.Squad: var q = s.Squads[_at]; if (q.X == to.X && q.Y == to.Y) return; s.Squads[_at] = q with { X = to.X, Y = to.Y, Facing = q is { Team: 1, Attack: { } a } ? FightMaker.Toward(to, a) : q.Facing }; break;
            case Hold.Tip: Aim(_at, to); break;
            case Hold.Way: s.Squads[_at] = s.Squads[_at] with { March = s.Squads[_at].March!.Select((x, i) => i == _corner ? to : x).ToArray() }; break;
            case Hold.Wall: { var w = s.Walls[_at]; to = FightMaker.Half(g - _off); SetWall(w with { X = Math.Clamp(to.X, 0, s.Width - w.W), Y = Math.Clamp(to.Y, 0, s.Height - w.H) }); break; }
            case Hold.Gate: { var w = s.Gates[_at]; to = FightMaker.Half(g - _off); SetGate(w with { X = Math.Clamp(to.X, 0, s.Width - w.W), Y = Math.Clamp(to.Y, 0, s.Height - w.H) }); break; }
            case Hold.WallCorner: SetWall(Box(_fixed, Edgewise(g))); break;
            case Hold.GateCorner: { var w = Box(_fixed, Edgewise(g)); SetGate(new(w.X, w.Y, w.W, w.H)); break; }
            case Hold.Ring: { var was = s.Spots[_at]; s.Spots = s.Spots.Select((x, i) => i == _at ? to : x).ToArray(); Follow(was, to); break; }
            case Hold.RingEdge: s.SpotSize = Math.Clamp(MathF.Round(V2.Distance(g, s.Spots[_at]) * 2) / 2, 2, 14); break;
        }
        _dirty = true;
    }
    static Wall Box(V2 a, V2 b) => new(MathF.Min(a.X, b.X), MathF.Min(a.Y, b.Y), MathF.Max(.5f, MathF.Abs(a.X - b.X)), MathF.Max(.5f, MathF.Abs(a.Y - b.Y)));
    void SetWall(Wall w) => D.Now.Walls = D.Now.Walls.Select((x, i) => i == _at ? w : x).ToArray();
    void SetGate(Gate g) { var was = D.Now.Gates[_at].Middle; D.Now.Gates = D.Now.Gates.Select((x, i) => i == _at ? g : x).ToArray(); Follow(was, g.Middle); }
    /// <summary>Whoever was sent exactly to the gate or the ring goes along when it moves.</summary>
    static void Follow(V2 was, V2 now) { for (int i = 0; i < D.Now.Squads.Count; i++) if (D.Now.Squads[i].Attack is { } a && V2.Distance(a, was) < .6f) Aim(i, now); }
    static void Aim(int i, V2 to) { var q = D.Now.Squads[i]; D.Now.Squads[i] = q with { Attack = to, Facing = q.Team == 1 ? FightMaker.Toward(new(q.X, q.Y), to) : q.Facing }; }

    void Up(Vector2 p)
    {
        var was = _hold; _hold = Hold.None; if (was == Hold.Pan) { if (!_moved) Pick(default); return; }
        if (was == Hold.Draw) { var w = Drawing; Drawing = null; if (_hand is { } h) { _hand = null; Put(h, _downAt, false, _moved && w is { W: >= .5f, H: >= .5f } and not { W: < 1, H: < 1 } ? w : null); } return; }
        if (!_moved) return;
        // Dropped back into the tray, it is gone.
        if (_tray.GetGlobalRect().HasPoint(p)) Remove(true); else Changed(); Sfx.Play("click", .5f);
    }

    /// <summary>Starts drawing a wall or a gate from corner to corner.</summary>
    void Begin(What w, Vector2 p) { _hold = Hold.Draw; _downAt = p; _moved = false; _fixed = Edgewise(_view.Ground(p)); Drawing = new(_fixed.X, _fixed.Y, .5f, .5f); }

    /// <summary>Puts what was in the hand on the table and picks it, so its card is there at once.</summary>
    void Put(InHand h, Vector2 where, bool another, Wall? drawn = null)
    {
        var s = D.Now; var g = Snap(_view.Ground(where)); if (!another) _hand = null; if (Full(h.What) is { } no) { Tell(no); return; } D.Mark();
        switch (h.What)
        {
            case What.Squad: var q = FightMaker.New(s, h.Kind, h.Team, g); q = q with { Count = Math.Min(q.Count, Room(0)) }; s.Squads.Add(q.Package is { } p && Secret(p) ? q with { Package = Packages.Usual(h.Kind, false) } : q); Pick(new(What.Squad, s.Squads.Count - 1)); break;
            case What.Wall: { var w = drawn ?? FightMaker.NewWall(g); s.Walls = [.. s.Walls, w with { X = Math.Clamp(w.X, 0, s.Width - w.W), Y = Math.Clamp(w.Y, 0, s.Height - w.H) }]; Pick(new(What.Wall, s.Walls.Length - 1)); break; }
            case What.Gate: { var w = drawn ?? Area(FightMaker.NewGate(g)); FightMaker.AddGate(s, new(Math.Clamp(w.X, 0, s.Width - w.W), Math.Clamp(w.Y, 0, s.Height - w.H), w.W, w.H)); Pick(new(What.Gate, s.Gates.Length - 1)); break; }
            case What.Ring: FightMaker.AddRing(s, g); Pick(new(What.Ring, s.Spots.Length - 1)); break;
        }
        Sfx.Play("order"); Changed();
    }
    /// <summary>How many a squad of this size may have, with everybody else that is there.</summary>
    static int Room(int now) => Math.Clamp(FightMaker.MostTogether - FightMaker.Total(D.Now) + now, 1, FightMaker.MostUnits);
    static string? Full(What w) => w switch { What.Squad when D.Now.Squads.Count >= FightMaker.MostSquads => $"{FightMaker.MostSquads} squads is as many as a table takes.", What.Squad when FightMaker.Total(D.Now) >= FightMaker.MostTogether => $"{FightMaker.MostTogether} units is as many as a table takes.", What.Wall when D.Now.Walls.Length >= FightMaker.MostWalls => $"{FightMaker.MostWalls} walls is as many as a table takes.", What.Gate when D.Now.Gates.Length >= FightMaker.MostGates => $"{FightMaker.MostGates} gates is as many as a fight can have.", What.Ring when D.Now.Spots.Length >= FightMaker.MostSpots => $"A ring can move between {FightMaker.MostSpots} places at most.", _ => null };

    // ------------------------------------------------------------------ the same by key or button

    /// <param name="marked">The change has already been marked, because it began as a drag.</param>
    public void Remove(bool marked = false)
    {
        var s = D.Now; int i = D.On.At; if (D.On.What == What.Nothing) return; if (!marked) D.Mark();
        switch (D.On.What)
        {
            case What.Squad: s.Squads.RemoveAt(i); break; case What.Wall: s.Walls = s.Walls.Where((_, n) => n != i).ToArray(); break; case What.Gate: s.Gates = s.Gates.Where((_, n) => n != i).ToArray(); if (s.Gates.Length == 0) s.LetPast = 0; break;
            case What.Ring: s.Spots = s.Spots.Where((_, n) => n != i).ToArray(); if (s.Spots.Length == 0) s.HoldFor = 0; break;
        }
        D.On = default; _hover = default; Changed(); Sfx.Play("click", .5f);
    }
    /// <summary>A second one beside the first.</summary>
    public void Double()
    {
        var s = D.Now; int i = D.On.At; if (D.On.What == What.Nothing) return; if (Full(D.On.What) is { } no) { Tell(no); return; } D.Mark();
        switch (D.On.What)
        {
            case What.Squad: { var q = s.Squads[i]; var at = Snap(new(q.X, q.Y + (q.Y > s.Height - 7 ? -5 : 5))); s.Squads.Add(q with { X = at.X, Y = at.Y, Count = Math.Min(q.Count, Room(0)), Group = q.Team == 0 && q.Group > 0 ? FightMaker.FreeKey(s) : q.Group, Band = 0 }); Pick(new(What.Squad, s.Squads.Count - 1)); break; }
            case What.Wall: { var w = s.Walls[i]; s.Walls = [.. s.Walls, w with { X = Math.Clamp(w.X + w.W + 2, 0, s.Width - w.W) }]; Pick(new(What.Wall, s.Walls.Length - 1)); break; }
            case What.Gate: { var g = s.Gates[i]; s.Gates = [.. s.Gates, g with { Y = Math.Clamp(g.Y + g.H + 2, 0, s.Height - g.H) }]; Pick(new(What.Gate, s.Gates.Length - 1)); break; }
            case What.Ring: { var p = Snap(s.Spots[i] + new V2(0, s.SpotSize * 2)); s.Spots = [.. s.Spots, p]; Pick(new(What.Ring, s.Spots.Length - 1)); break; }
        }
        Changed();
    }
    void Nudge(V2 by)
    {
        var s = D.Now; D.Mark("nudge"); _at = D.On.At;
        switch (D.On.What)
        {
            case What.Squad: { var q = s.Squads[_at]; var at = Snap(new V2(q.X, q.Y) + by); s.Squads[_at] = q with { X = at.X, Y = at.Y }; break; }
            case What.Wall: { var w = s.Walls[_at]; SetWall(w with { X = Math.Clamp(w.X + by.X, 0, s.Width - w.W), Y = Math.Clamp(w.Y + by.Y, 0, s.Height - w.H) }); break; }
            case What.Gate: { var w = s.Gates[_at]; SetGate(w with { X = Math.Clamp(w.X + by.X, 0, s.Width - w.W), Y = Math.Clamp(w.Y + by.Y, 0, s.Height - w.H) }); break; }
            case What.Ring: { var was = s.Spots[_at]; var to = Snap(was + by); s.Spots = s.Spots.Select((x, i) => i == _at ? to : x).ToArray(); Follow(was, to); break; }
        }
        Changed(D.On.What is What.Wall or What.Gate);
    }
}
