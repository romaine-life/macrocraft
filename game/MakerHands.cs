using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

// What the mouse does to the table. Everything on it can be dragged, with Ctrl held a copy of it, and a box round several squads picks them all.
public partial class MakerScreen
{
    enum Hold { None, Pan, Box, Squad, Several, Tip, Wall, WallCorner, Draw, Gate, GateCorner, Ring, RingEdge, Way }
    /// <summary>Something out of the tray that is not on the table yet.</summary>
    public readonly record struct InHand(What What, UnitKind Kind = default, int Team = 0);
    Hold _hold; int _at, _corner; V2 _off, _fixed; bool _moved, _along, _twin; Vector2 _downAt, _mouse; InHand? _hand; Thing _hover; readonly List<V2> _were = new();
    /// <summary>For the marks: what is being drawn right now, what is in the hand, and what the mouse is on.</summary>
    public Wall? Drawing { get; private set; } public InHand? Hand => _hand; public Thing Hover => _hover; public V2 MouseOn => Ground(_mouse); public bool OverTable => OnTable(_mouse);
    /// <summary>The box being drawn round squads to pick them.</summary>
    public Rect2? Box => _hold == Hold.Box && _moved ? new Rect2(_downAt, _mouse - _downAt).Abs() : null;

    /// <summary>The mouse is over the table itself, not over a panel.</summary>
    public bool OnTable(Vector2 p) => Modal.Top == null && !_plates.Any(c => c.IsVisibleInTree() && Over(c, p));
    static V2 Snap(V2 p) { var s = D.Now; p = FightMaker.Half(p); return new(Math.Clamp(p.X, .5f, s.Width - .5f), Math.Clamp(p.Y, .5f, s.Height - .5f)); }
    static V2 Edgewise(V2 p) { var s = D.Now; p = FightMaker.Half(p); return new(Math.Clamp(p.X, 0, s.Width), Math.Clamp(p.Y, 0, s.Height)); }
    /// <summary>What is in the hand, shown where it would stand.</summary>
    Squad? Ghost => _hand is { What: What.Squad } h && OnTable(_mouse) ? FightMaker.New(D.Now, h.Kind, h.Team, Snap(MouseOn)) : null;

    void Take(InHand? h) { _hand = h; _along = h != null; _dirty = true; if (h != null) { Sfx.Play("click"); GetViewport().GuiReleaseFocus(); } }
    public void Pick(Thing t) { if (D.On == t && t.What != What.Several) return; D.On = t; _stale = true; Light(); }
    /// <summary>Picks these squads: none, one, or several to be moved together.</summary>
    void PickAll(List<int> all) { D.Many = all; Pick(all.Count switch { 0 => default, 1 => new(What.Squad, all[0]), _ => new(What.Several) }); }

    // ------------------------------------------------------------------ what is where

    bool Near(V2 w, Vector2 p, float px = 17) => Screen(w).DistanceTo(p) < px;
    static bool In(Wall w, V2 g, float more = 0) => g.X > w.X - more && g.X < w.X + w.W + more && g.Y > w.Y - more && g.Y < w.Y + w.H + more;
    public static V2[] Corners(Wall w) => [new(w.X, w.Y), new(w.X + w.W, w.Y), new(w.X + w.W, w.Y + w.H), new(w.X, w.Y + w.H)];
    static Wall Area(Gate g) => new(g.X, g.Y, g.W, g.H); static Gate AsGate(Wall w) => new(w.X, w.Y, w.W, w.H);
    /// <summary>The same wall with its corner here, or as near to it as the table allows.</summary>
    static Wall Inside(Wall w, float x, float y) { var s = D.Now; w = w with { W = MathF.Min(w.W, s.Width), H = MathF.Min(w.H, s.Height) }; return w with { X = Math.Clamp(x, 0, s.Width - w.W), Y = Math.Clamp(y, 0, s.Height - w.H) }; }
    /// <summary>The handle on the edge of a ring that makes it bigger.</summary>
    public static V2 Grip(V2 ring) => ring + new V2(D.Now.SpotSize * .7071f, D.Now.SpotSize * .7071f);

    /// <summary>What a press at this point of the screen would take hold of.</summary>
    (Thing T, Hold H, int Corner) Under(Vector2 p)
    {
        var s = D.Now; var g = Ground(p); var on = D.On;
        // The handles of what is picked lie on top of everything else.
        if (on.What == What.Squad && s.Squads[on.At] is var q) { if (q.Attack is { } a && Near(a, p, 20)) return (on, Hold.Tip, 0); if (q.March is { } m) for (int i = 0; i < m.Length; i++) if (Near(m[i], p, 20)) return (on, Hold.Way, i); }
        if (on.What == What.Wall) { var c = Corners(s.Walls[on.At]); for (int i = 0; i < 4; i++) if (Near(c[i], p)) return (on, Hold.WallCorner, i); }
        if (on.What == What.Gate) { var c = Corners(Area(s.Gates[on.At])); for (int i = 0; i < 4; i++) if (Near(c[i], p)) return (on, Hold.GateCorner, i); }
        if (on.What == What.Ring && Near(Grip(s.Spots[on.At]), p)) return (on, Hold.RingEdge, 0);
        // A miniature stands up from the ground, so its middle is what counts, a little above where its feet are.
        int best = -1; float near = 1, unit = _view.PixelsPerUnit / GetGlobalTransform().Scale.X; for (int i = 0; i < _frame.Units.Length; i++) { ref var u = ref _frame.Units[i]; if (_squadOf[i] < 0 || _squadOf[i] >= s.Squads.Count) continue; float d = Screen(u.Pos, .45f).DistanceTo(p) / MathF.Max(13, u.Radius * 1.55f * unit); if (d < near) { near = d; best = _squadOf[i]; } }
        if (best >= 0) return (new(What.Squad, best), on.What == What.Several && D.Chosen(best) ? Hold.Several : Hold.Squad, 0);
        for (int i = 0; i < s.Squads.Count; i++) if (s.Squads[i].Attack is { } to && s.Squads[i].Team == 1 && Near(to, p)) return (new(What.Squad, i), Hold.Tip, 0);
        for (int i = s.Walls.Length - 1; i >= 0; i--) if (In(s.Walls[i], g, .3f)) return (new(What.Wall, i), Hold.Wall, 0);
        for (int i = 0; i < s.Gates.Length; i++) if (In(Area(s.Gates[i]), g, .3f)) return (new(What.Gate, i), Hold.Gate, 0);
        for (int i = 0; i < s.Spots.Length; i++) if (V2.Distance(s.Spots[i], g) < s.SpotSize) return (new(What.Ring, i), Hold.Ring, 0);
        return (default, Hold.Box, 0);
    }

    // ------------------------------------------------------------------ press, drag, let go

    /// <summary>What is in the hand is followed everywhere, and so is a drag, so one that ends over a panel still ends.</summary>
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventMouse) return; e = MakeInputLocal(e);
        if (e is InputEventMouseMotion m)
        {
            _mouse = m.Position; if (_hand is { What: What.Squad }) _dirty = true;
            // Let go while another panel had the mouse: the drag ends where it got to.
            if (_hold != Hold.None && m.ButtonMask == 0) { if (_hold == Hold.Pan) _hold = Hold.None; else Up(m.Position, false); } else if (_hold != Hold.None) Move(m.Position); else if (Modal.Top == null) Point(m.Position); return;
        }
        if (Modal.Top != null || e is not InputEventMouseButton b) return; _mouse = b.Position;
        if (b.ButtonIndex == MouseButton.Left && !b.Pressed && _hold is not (Hold.None or Hold.Pan)) { Up(b.Position, b.ShiftPressed); return; }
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
        if (e is not InputEventMouseButton { Pressed: true } b) return; GetViewport().GuiReleaseFocus(); AcceptEvent(); if (_hold != Hold.None) return;
        switch (b.ButtonIndex)
        {
            case MouseButton.Left when b.DoubleClick && Under(b.Position) is ({ What: What.Squad } t, Hold.Squad or Hold.Several, _): { var all = D.Now.Squads; var q = all[t.At]; PickAll(Enumerable.Range(0, all.Count).Where(i => all[i].Kind == q.Kind && all[i].Team == q.Team).ToList()); break; }
            case MouseButton.Left: Down(b.Position, b.ShiftPressed, b.CtrlPressed); break;
            case MouseButton.Middle or MouseButton.Right: _hold = Hold.Pan; _downAt = b.Position; _moved = true; _off = Ground(b.Position); break;
            case MouseButton.WheelUp: _view.ZoomTo = MathF.Max(13, _view.ZoomTo * .87f); break; case MouseButton.WheelDown: _view.ZoomTo = MathF.Min(Farthest, _view.ZoomTo * 1.15f); break;
        }
    }
    void Point(Vector2 p) { var t = _hand == null && OnTable(p) ? Under(p).T : default; if (t == _hover) return; _hover = t; MouseDefaultCursorShape = t.What == What.Nothing ? CursorShape.Arrow : CursorShape.PointingHand; Light(); }

    void Down(Vector2 p, bool shift, bool ctrl)
    {
        var (t, h, corner) = Under(p); _downAt = p; _moved = false; (_hold, _corner, _at) = (h, corner, t.At); _twin = ctrl && h is Hold.Squad or Hold.Several or Hold.Wall or Hold.Gate or Hold.Ring; if (h == Hold.Box) return; var g = Ground(p); var s = D.Now;
        // Shift adds a squad to the ones that are picked, or takes it out again.
        if (shift && h is Hold.Squad or Hold.Several && shift) { _hold = Hold.None; var all = D.All.ToList(); if (!all.Remove(t.At)) all.Add(t.At); Sfx.Play("click", .5f); PickAll(all.Order().ToList()); return; }
        if (h != Hold.Several && D.On != t) { Sfx.Play("click", .5f); Pick(t); BuildCard(); /* At once, because a drag may follow and the rest waits for its end. */ }
        _off = g - h switch { Hold.Squad or Hold.Several => new(s.Squads[t.At].X, s.Squads[t.At].Y), Hold.Tip => s.Squads[t.At].Attack!.Value, Hold.Way => s.Squads[t.At].March![corner], Hold.Wall => new(s.Walls[t.At].X, s.Walls[t.At].Y), Hold.Gate => new(s.Gates[t.At].X, s.Gates[t.At].Y), Hold.Ring => s.Spots[t.At], _ => g };
        if (h is Hold.WallCorner or Hold.GateCorner) _fixed = Corners(h == Hold.WallCorner ? s.Walls[t.At] : Area(s.Gates[t.At]))[(corner + 2) % 4];
    }

    void Move(Vector2 p)
    {
        // A click that slips by a few pixels moves nothing.
        if (!_moved)
        {
            if (p.DistanceTo(_downAt) < 6) return; _moved = true; if (_hold is not (Hold.Pan or Hold.Draw or Hold.Box))
            {
                D.Mark(); _twin &= Full(D.On.What, Picked) == null; if (_twin) { int nth = D.Many.IndexOf(_at); Twin(default); _at = D.On.What == What.Several ? D.Many[Math.Max(0, nth)] : D.On.At; }
                _were.Clear(); if (_hold == Hold.Several) _were.AddRange(D.Many.Select(i => new V2(D.Now.Squads[i].X, D.Now.Squads[i].Y)));
            }
        }
        var g = Ground(p); var s = D.Now; var to = Snap(g - _off);
        switch (_hold)
        {
            case Hold.Pan: _view.Focus += new Vector2(_off.X - g.X, _off.Y - g.Y); _view.PlaceCamera(0); return;
            case Hold.Box: Light(); return;
            case Hold.Draw: Drawing = Span(_fixed, Edgewise(g)); return;
            case Hold.Squad: if (s.Squads[_at].X == to.X && s.Squads[_at].Y == to.Y) return; PutAt(_at, to); break;
            case Hold.Several: { var by = to - _were[D.Many.IndexOf(_at)]; for (int i = 0; i < D.Many.Count; i++) PutAt(D.Many[i], Snap(_were[i] + by)); break; }
            case Hold.Tip: Aim(_at, to); break;
            case Hold.Way: s.Squads[_at] = s.Squads[_at] with { March = s.Squads[_at].March!.Select((x, i) => i == _corner ? to : x).ToArray() }; break;
            case Hold.Wall: to = FightMaker.Half(g - _off); SetWall(Inside(s.Walls[_at], to.X, to.Y)); break;
            case Hold.Gate: to = FightMaker.Half(g - _off); SetGate(AsGate(Inside(Area(s.Gates[_at]), to.X, to.Y))); break;
            case Hold.WallCorner: SetWall(Span(_fixed, Edgewise(g))); break;
            case Hold.GateCorner: SetGate(AsGate(Span(_fixed, Edgewise(g)))); break;
            case Hold.Ring: { var was = s.Spots[_at]; s.Spots = s.Spots.Select((x, i) => i == _at ? to : x).ToArray(); Follow(was, to); break; }
            case Hold.RingEdge: s.SpotSize = Math.Clamp(MathF.Round(V2.Distance(g, s.Spots[_at]) * 2) / 2, 2, 14); break;
        }
        _dirty = true;
    }
    /// <summary>Puts a squad down here, still looking where it is sent.</summary>
    static void PutAt(int i, V2 to) { var q = D.Now.Squads[i]; D.Now.Squads[i] = q with { X = to.X, Y = to.Y, Facing = q is { Team: 1, Attack: { } a } ? FightMaker.Toward(to, a) : q.Facing }; }
    /// <summary>The rectangle between two corners, at least one step wide and deep.</summary>
    static Wall Span(V2 a, V2 b) { var s = D.Now; float w = MathF.Max(.5f, MathF.Abs(a.X - b.X)), h = MathF.Max(.5f, MathF.Abs(a.Y - b.Y)); return new(Math.Clamp(MathF.Min(a.X, b.X), 0, s.Width - w), Math.Clamp(MathF.Min(a.Y, b.Y), 0, s.Height - h), w, h); }
    void SetWall(Wall w) => D.Now.Walls = D.Now.Walls.Select((x, i) => i == _at ? w : x).ToArray();
    void SetGate(Gate g) { var was = D.Now.Gates[_at].Middle; D.Now.Gates = D.Now.Gates.Select((x, i) => i == _at ? g : x).ToArray(); Follow(was, g.Middle); }
    /// <summary>Whoever was sent exactly to the gate or the ring goes along when it moves.</summary>
    void Follow(V2 was, V2 now) { if (_twin) return; /* It is a copy that moves, and they were sent to the first one. */ for (int i = 0; i < D.Now.Squads.Count; i++) if (D.Now.Squads[i].Attack is { } a && V2.Distance(a, was) < .6f) Aim(i, now); }
    static void Aim(int i, V2 to) { var q = D.Now.Squads[i]; D.Now.Squads[i] = q with { Attack = to, Facing = q.Team == 1 ? FightMaker.Toward(new(q.X, q.Y), to) : q.Facing }; }
    /// <summary>The squads with somebody inside the box that is being drawn.</summary>
    HashSet<int> Boxed() { var all = new HashSet<int>(); if (Box is { } r) for (int i = 0; i < _frame.Units.Length; i++) if (_squadOf[i] >= 0 && _squadOf[i] < D.Now.Squads.Count && r.HasPoint(Screen(_frame.Units[i].Pos, .3f))) all.Add(_squadOf[i]); return all; }

    void Up(Vector2 p, bool shift)
    {
        if (_hold == Hold.Box) { var all = Boxed(); if (shift) all.UnionWith(D.All); if (all.Count > 0) Sfx.Play("click", .5f); _hold = Hold.None; PickAll(all.Order().ToList()); Light(); return; }
        var was = _hold; _hold = Hold.None; _twin = false; if (was == Hold.Draw) { var w = Drawing; Drawing = null; if (_hand is { } h) { _hand = null; Put(h, _downAt, false, _moved && w is { W: >= .5f, H: >= .5f } and not { W: < 1, H: < 1 } ? w : null); } return; }
        // A click on one of several picks that one.
        if (!_moved) { if (was == Hold.Several) Pick(new(What.Squad, _at)); return; }
        // Dropped back into the tray, it is gone.
        if (Over(_tray, p)) Remove(true); else Changed(); Sfx.Play("click", .5f);
    }

    /// <summary>Starts drawing a wall or a gate from corner to corner.</summary>
    void Begin(What w, Vector2 p) { _hold = Hold.Draw; _downAt = p; _moved = false; _fixed = Edgewise(Ground(p)); Drawing = Span(_fixed, _fixed); }

    /// <summary>Puts what was in the hand on the table and picks it, so its card is there at once.</summary>
    void Put(InHand h, Vector2 where, bool another, Wall? drawn = null)
    {
        var s = D.Now; var g = Snap(Ground(where)); if (!another) _hand = null; if (Full(h.What) is { } no) { Tell(no); return; } D.Mark();
        switch (h.What)
        {
            // What comes out of the tray can always be read, even before the fight it comes from has been played.
            case What.Squad: { var q = FightMaker.New(s, h.Kind, h.Team, g); q = q with { Count = Math.Min(q.Count, Room(0)) }; s.Squads.Add(q.Package is { } p && Secret(p) ? q with { Package = Packages.Usual(h.Kind, false) } : q); Pick(new(What.Squad, s.Squads.Count - 1)); break; }
            case What.Wall: AddWall(drawn ?? FightMaker.NewWall(g)); break; case What.Gate: AddGate(drawn ?? Area(FightMaker.NewGate(g))); break;
            case What.Ring: FightMaker.AddRing(s, g); Pick(new(What.Ring, s.Spots.Length - 1)); break;
        }
        Sfx.Play("order"); Changed();
    }
    /// <summary>How many a squad of this size may have, with everybody else that is there.</summary>
    static int Room(int now) => Math.Clamp(FightMaker.MostTogether - FightMaker.Total(D.Now) + now, 1, FightMaker.MostUnits);
    /// <summary>Why no more of these can be added, or nothing if they can. A single squad that is too big for the room left comes with fewer.</summary>
    static string? Full(What w, List<Squad>? all = null)
    {
        var s = D.Now; int squads = all?.Count ?? 1, units = squads > 1 ? all!.Sum(q => q.Count) : 1; string Most(int n, string of) => $"{n} {of} is as many as a table takes."; return w switch
        {
            What.Squad or What.Several => s.Squads.Count + squads > FightMaker.MostSquads ? Most(FightMaker.MostSquads, "squads") : FightMaker.Total(s) + units > FightMaker.MostTogether ? Most(FightMaker.MostTogether, "units") : null,
            What.Wall => s.Walls.Length < FightMaker.MostWalls ? null : Most(FightMaker.MostWalls, "walls"), What.Gate => s.Gates.Length < FightMaker.MostGates ? null : Most(FightMaker.MostGates, "gates"), What.Ring => s.Spots.Length < FightMaker.MostSpots ? null : $"A ring can move between {FightMaker.MostSpots} places at most.", _ => null,
        };
    }
    static List<Squad> Picked => D.All.Select(i => D.Now.Squads[i]).ToList();
    void AddWall(Wall w) { var s = D.Now; s.Walls = [.. s.Walls, Inside(w, w.X, w.Y)]; Pick(new(What.Wall, s.Walls.Length - 1)); }
    void AddGate(Wall w) { var s = D.Now; FightMaker.AddGate(s, AsGate(Inside(w, w.X, w.Y))); Pick(new(What.Gate, s.Gates.Length - 1)); }

    // ------------------------------------------------------------------ the same by key or button

    /// <param name="marked">The change has already been marked, because it began as a drag.</param>
    public void Remove(bool marked = false)
    {
        var s = D.Now; int i = D.On.At; if (D.On.What == What.Nothing) return; if (!marked) D.Mark();
        switch (D.On.What)
        {
            case What.Squad or What.Several: foreach (int n in D.All.OrderDescending().ToList()) s.Squads.RemoveAt(n); break;
            case What.Wall: s.Walls = s.Walls.Where((_, n) => n != i).ToArray(); break; case What.Gate: FightMaker.DropGate(s, i); break;
            case What.Ring: FightMaker.DropRing(s, i); break;
        }
        D.On = default; _hover = default; Changed(); Sfx.Play("click", .5f);
    }
    /// <summary>One more like it, beside the first.</summary>
    public void Double()
    {
        if (D.On.What == What.Nothing) return; if (Full(D.On.What, Picked) is { } no) { Tell(no); return; } var s = D.Now; int i = D.On.At; D.Mark();
        Twin(D.On.What switch { What.Squad => new(0, s.Squads[i].Y > s.Height - 7 ? -5 : 5), What.Several => new(3, 3), What.Wall => new(s.Walls[i].W + 2, 0), What.Gate => new(0, s.Gates[i].H + 2), _ => new(0, s.SpotSize * 2) }); Changed();
    }
    /// <summary>Adds a copy of what is picked, this far from it, and picks the copy.</summary>
    void Twin(V2 off)
    {
        var s = D.Now; int i = D.On.At; switch (D.On.What)
        {
            case What.Squad or What.Several: PickAll(AddSquads(Picked, off)); break; case What.Wall: AddWall(Beside(s.Walls[i], off)); break; case What.Gate: AddGate(Beside(Area(s.Gates[i]), off)); break;
            case What.Ring: s.Spots = [.. s.Spots, Snap(s.Spots[i] + off)]; Pick(new(What.Ring, s.Spots.Length - 1)); break;
        }
    }
    static Wall Beside(Wall w, V2 off) => w with { X = w.X + off.X, Y = w.Y + off.Y };
    /// <summary>Puts copies of these squads on the table, this far from where they were, and says which ones they are now.</summary>
    /// <param name="same">They stay in the same fight, so their captain is there, and what they are after.</param>
    static List<int> AddSquads(List<Squad> squads, V2 off, bool same = true)
    {
        var s = D.Now; int first = s.Squads.Count, band = s.Squads.Select(q => q.Band).DefaultIfEmpty(0).Max(); var bands = new Dictionary<int, int>();
        // Copied together with their captain they get him copied too. Without him they go on following the first one.
        foreach (var q in squads) if (q is { Captain: not Flag.None, Band: > 0 }) bands.TryAdd(q.Band, ++band);
        foreach (var one in squads)
        {
            var q = one; var at = Snap(new V2(q.X, q.Y) + off); if (!same && q.Attack != null) q = q with { Attack = FightMaker.Aim(s, at), Facing = q.Team == 1 ? FightMaker.Toward(at, FightMaker.Aim(s, at)) : q.Facing }; if (!same && q.March is { } way) q = q with { March = way.Select(Snap).ToArray() };
            s.Squads.Add(q with { X = at.X, Y = at.Y, Count = Math.Min(q.Count, Room(0)), Group = q.Team == 0 && q.Group > 0 ? FightMaker.FreeKey(s) : q.Group, Band = bands.TryGetValue(q.Band, out int b) ? b : same ? q.Band : 0 });
        }
        return Enumerable.Range(first, squads.Count).ToList();
    }

    // Kept while the game runs, so that a squad can go from one fight to another.
    static (What What, List<Squad> Squads, Wall Area, Desk From)? _kept; static string _then = "";
    /// <summary>With something picked, that is copied. With nothing picked it is the whole fight, as text.</summary>
    void Copy()
    {
        if (D.On.What == What.Nothing) { _kept = null; Share(); return; } var s = D.Now; int i = D.On.At; _then = MakerList.Clip;
        _kept = (D.On.What, Picked, D.On.What switch { What.Wall => s.Walls[i], What.Gate => Area(s.Gates[i]), _ => default }, D); Sfx.Play("click", .5f); Tell("Copied. Ctrl+V puts one down where the mouse is.");
    }
    /// <summary>Puts down what was copied last. If that was text from somewhere else, it is a fight to be opened.</summary>
    void Paste()
    {
        if (_kept is not { } k || MakerList.Clip != _then) { MakerList.Paste(this); return; } if (Full(k.What, k.Squads) is { } no) { Tell(no); return; }
        var s = D.Now; var g = OnTable(_mouse) ? Snap(MouseOn) : FightMaker.Half(new(s.Width / 2, s.Height / 2)); var corner = FightMaker.Half(g - new V2(k.Area.W, k.Area.H) / 2); D.Mark(); switch (k.What)
        {
            case What.Squad or What.Several: PickAll(AddSquads(k.Squads, FightMaker.Half(g - new V2(k.Squads.Average(q => q.X), k.Squads.Average(q => q.Y))), k.From == D)); break;
            case What.Wall: AddWall(k.Area with { X = corner.X, Y = corner.Y }); break; case What.Gate: AddGate(k.Area with { X = corner.X, Y = corner.Y }); break; case What.Ring: FightMaker.AddRing(s, g); Pick(new(What.Ring, s.Spots.Length - 1)); break;
        }
        Changed(); Sfx.Play("order");
    }
    /// <summary>The number keys do what they do in a fight: they pick the squads on that key, and with Ctrl they put them on it.</summary>
    void NumberKey(int key, bool set)
    {
        var s = D.Now; if (!set) { var on = Enumerable.Range(0, s.Squads.Count).Where(i => s.Squads[i].Team == 0 && s.Squads[i].Group == key).ToList(); if (on.Count > 0) PickAll(on); return; }
        var mine = D.All.Where(i => s.Squads[i].Team == 0 && s.Squads[i].Kind.IsSoldier()).ToList(); if (mine.Count == 0) return; D.Mark(); foreach (int i in mine) s.Squads[i] = s.Squads[i] with { Group = key }; Changed(); Sfx.Play("click", .5f);
    }
    void Nudge(V2 by)
    {
        var s = D.Now; D.Mark("nudge"); _at = D.On.At;
        switch (D.On.What)
        {
            case What.Squad or What.Several: foreach (int n in D.All) PutAt(n, Snap(new V2(s.Squads[n].X, s.Squads[n].Y) + by)); break;
            case What.Wall: { var w = s.Walls[_at]; SetWall(Inside(w, w.X + by.X, w.Y + by.Y)); break; }
            case What.Gate: { var w = Area(s.Gates[_at]); SetGate(AsGate(Inside(w, w.X + by.X, w.Y + by.Y))); break; }
            case What.Ring: { var was = s.Spots[_at]; var to = Snap(was + by); s.Spots = s.Spots.Select((x, i) => i == _at ? to : x).ToArray(); Follow(was, to); break; }
        }
        Changed(D.On.What is What.Wall or What.Gate);
    }
}
