using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>A fight being played or replayed: input, simulation clock and HUD.</summary>
public partial class BattleScreen : Node3D
{
    public readonly Scenario Sc; public World World = null!; public BattleView View = null!; public Recording Rec = null!;
    public bool Over => World.Winner >= 0; public bool Started, Paused, Replaying; public int ReplayAt;
    public readonly HashSet<int> Sel = new(); readonly Dictionary<int, HashSet<int>> _groups = new();
    public Package?[] Slots = new Package?[4]; public Frame Now = null!; Frame _prev = null!;
    double _acc; bool _aiming; Vector2? _dragFrom; Vector2 _mouse; bool _pan; ulong _lastGroupAt, _lastClickAt; int _lastGroup; bool _ended; float _speed = 1;
    /// <summary>This fight just gave the player a package.</summary>
    public bool Handed;
    Overlay _over = null!; Hud _hud = null!; BasePanel? _base; public V2? Alert; public bool ShowRules; public bool Aiming => _aiming; public Vector2? DragFrom => _dragFrom; public Vector2 Mouse => _mouse;

    public BattleScreen(Scenario s) => Sc = s;

    public override void _Ready()
    {
        AutoPlay.Battle = this; Slots = Profile.SlotsFor(Sc).Select(p => p?.Clone()).ToArray(); World = Sc.Build(Profile.Tuning.Clone()); Rec = new(); Rec.Add(World); Now = _prev = Rec.Frames[0];
        AddChild(View = new BattleView()); View.SetUp(Sc); View.Selected = Sel;
        // Open on the first squad, looking a little ahead of it.
        var first = World.Units.Where(u => u.Team == 0 && (!World.StartGroups.TryGetValue(1, out var g1) || g1.Contains(u.Id))).ToList(); if (first.Count > 0) { var c = first.Aggregate(V2.Zero, (a, u) => a + u.Pos) / first.Count; View.Focus = new(c.X + 7, c.Y); } View.Zoom = 27;
        foreach (var (g, ids) in World.StartGroups) _groups[g] = new(ids);
        if (_groups.TryGetValue(1, out var one)) Sel.UnionWith(one);
        var layer = new CanvasLayer(); AddChild(layer); layer.AddChild(_over = new Overlay(this)); layer.AddChild(_hud = new Hud(this)); layer.AddChild(new AbilityBar(this)); layer.AddChild(new WhyPanel(this)); if (Sc.Economy) layer.AddChild(_base = new BasePanel(this));
    }

    public string Report() => $"{Sc.Id} t={World.Time:0.0} winner={World.Winner} mine={World.Units.Count(u => u.Team == 0)} theirs={World.Units.Count(u => u.Team == 1)} selected={Sel.Count} packaged={World.Units.Count(u => u.Team == 0 && u.Package != null)}";

    public void Begin() { Started = true; Paused = false; _hud.Refresh(); }
    public void Retry() => Main.I.Fight(Sc);

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, .1); Camera(dt);
        float speed = _speed * Profile.Tuning.GameSpeed; bool run = Started && !Paused;
        if (run) _acc += dt * speed;
        while (_acc >= World.Dt)
        {
            _acc -= World.Dt; _prev = Now;
            if (Replaying) { if (ReplayAt + 1 < Rec.Frames.Count) { Now = Rec.Frames[++ReplayAt]; View.Play(Now, true); } else { Paused = true; _acc = 0; } }
            else
            {
                if (_hunt && World.Tick % 45 == 0) Hunt(); World.Step(); Rec.Add(World); Now = Rec.Frames[^1]; View.Play(Now, true); Notice();
                Sel.RemoveWhere(id => World.Get(id) == null);
                if (Over && !_ended) { _ended = true; End(); }
            }
        }
        View.Draw(_prev, Now, Math.Clamp((float)(_acc / World.Dt), 0, 1), run ? dt * speed : 0, Replaying || Over); _over.QueueRedraw(); _hud.Tick(dt);
    }

    void Notice()
    {
        // Remember the latest place we were hit that is off screen, so Space can jump to it.
        var r = GetViewport().GetVisibleRect().Grow(-40);
        foreach (var e in Now.Events) if (e.Kind is EvKind.Hit && World.GetAny(e.Unit) is { Team: 0 } && !r.HasPoint(View.Screen(e.A))) Alert = e.A;
    }

    void End()
    {
        bool won = World.Winner == 0; Handed = Profile.ByHand(Sc); Sfx.Play(won ? "win" : "lose");
        if (won) { Profile.I.Won.Add(Sc.Id); if (!Profile.I.Best.TryGetValue(Sc.Id, out var b) || World.Time < b) Profile.I.Best[Sc.Id] = World.Time; } else Profile.I.LostTo.Add(Sc.Id);
        Profile.Save(); _hud.ShowEnd(won);
    }

    public void StartReplay(int at) { Replaying = true; Paused = false; Seek(at); _hud.Refresh(); }
    public void Seek(int at) { ReplayAt = Math.Clamp(at, 0, Rec.Frames.Count - 1); _prev = Now = Rec.Frames[ReplayAt]; _acc = 0; View.Reset(); }

    // ------------------------------------------------------------------ input

    void Camera(float dt)
    {
        var d = Vector2.Zero; if (Input.IsKeyPressed(Key.Left)) d.X--; if (Input.IsKeyPressed(Key.Right)) d.X++; if (Input.IsKeyPressed(Key.Up)) d.Y--; if (Input.IsKeyPressed(Key.Down)) d.Y++;
        if (Profile.I.EdgeScroll && Main.Auto == null && GetWindow().HasFocus() && _dragFrom == null)
        {
            var v = GetViewport().GetVisibleRect().Size; const int e = 6;
            if (_mouse.X <= e) d.X--; if (_mouse.Y <= e) d.Y--; if (_mouse.X >= v.X - e) d.X++; if (_mouse.Y >= v.Y - e) d.Y++;
        }
        View.Focus += d * dt * View.Zoom * 1.25f;
    }

    public override void _UnhandledInput(InputEvent ev)
    {
        switch (ev)
        {
            case InputEventMouseMotion m: if (_pan) View.Focus -= m.Relative * View.Zoom * .0012f; _mouse = m.Position; break;
            case InputEventMouseButton b: _mouse = b.Position; Button(b); break;
            case InputEventKey { Pressed: true, Echo: false } k: Press(k); break;
        }
    }
    public override void _Input(InputEvent ev) { if (ev is InputEventMouseMotion m) _mouse = m.Position; }

    void Button(InputEventMouseButton b)
    {
        if (b.ButtonIndex == MouseButton.Middle) { _pan = b.Pressed; return; }
        if (b.ButtonIndex == MouseButton.WheelUp && b.Pressed) { View.Zoom = Math.Max(10, View.Zoom * .9f); return; }
        if (b.ButtonIndex == MouseButton.WheelDown && b.Pressed) { View.Zoom = Math.Min(46, View.Zoom * 1.1f); return; }
        if (b.ButtonIndex == MouseButton.Right && b.Pressed)
        {
            if (_aiming) { _aiming = false; return; }
            var foe = Under(b.Position, 1); if (foe != null) Order(OrderKind.AttackUnit, World.Get(foe.Value)?.Pos ?? default, foe.Value, b.ShiftPressed); else Order(OrderKind.Move, View.Ground(b.Position), 0, b.ShiftPressed); return;
        }
        if (b.ButtonIndex != MouseButton.Left) return;
        if (b.Pressed)
        {
            if (_aiming) { _aiming = b.ShiftPressed; var foe = Under(b.Position, 1); if (foe != null) Order(OrderKind.AttackUnit, World.Get(foe.Value)?.Pos ?? default, foe.Value, b.ShiftPressed); else Order(OrderKind.Attack, View.Ground(b.Position), 0, b.ShiftPressed); }
            else _dragFrom = b.Position;
        }
        else if (_dragFrom is { } from) { _dragFrom = null; Select(from, b.Position, b.ShiftPressed, b.CtrlPressed); }
    }

    int? Under(Vector2 p, int team)
    {
        int? best = null; float bd = 34;
        for (int i = 0; i < Now.Units.Length; i++) { var u = Now.Units[i]; if ((team >= 0 && u.Team != team) || (!Now.Seen[i] && !Replaying)) continue; float d = View.Screen(u.Pos, .5f).DistanceTo(p) - u.Radius * 16; if (d < bd) { bd = d; best = u.Id; } }
        return best;
    }

    void Select(Vector2 a, Vector2 b, bool add, bool ctrl)
    {
        var r = new Rect2(a, Vector2.Zero).Expand(b); ulong now = Time.GetTicksMsec(); var got = new List<int>();
        if (r.Size.Length() < 8)
        {
            if (Under(b, Replaying ? -1 : 0) is { } id)
            {
                got.Add(id); var kind = Now.Units.First(u => u.Id == id).Kind; var view = GetViewport().GetVisibleRect();
                if (ctrl || now - _lastClickAt < 300) got = Now.Units.Where(u => u.Team == 0 && u.Kind == kind && view.HasPoint(View.Screen(u.Pos))).Select(u => u.Id).ToList();
            }
            else if (Under(b, 1) is { } foe) { Sel.Clear(); Sel.Add(foe); _lastClickAt = now; return; }
            _lastClickAt = now;
        }
        else
        {
            got = Now.Units.Where(u => u.Team == 0 && r.HasPoint(View.Screen(u.Pos, .4f))).Select(u => u.Id).ToList();
            // Dragging a box over an army should not also pick up workers and buildings.
            var army = got.Where(id => Now.Units.First(u => u.Id == id).Kind.IsSoldier()).ToList(); if (army.Count > 0) got = army;
        }
        if (got.Count == 0) return;
        if (!add) Sel.Clear(); else if (got.Count == 1 && Sel.Contains(got[0])) { Sel.Remove(got[0]); return; }
        Sel.UnionWith(got);
    }

    /// <summary>For scripted runs: every squad attacks along its own row, and again whenever it runs out of orders.</summary>
    public void OrderAtEnemies() => _hunt = true;
    bool _hunt;
    void Hunt()
    {
        foreach (var g in World.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && u.Order.Kind == OrderKind.Idle).GroupBy(u => u.Tag))
        {
            var mid = g.Aggregate(V2.Zero, (a, u) => a + u.Pos) / g.Count(); var foe = World.Units.Where(u => u.Team == 1).MinBy(u => V2.Distance(u.Pos, mid));
            if (Sc.Economy) World.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), Sc.Rally!.Value)); else if (foe != null) World.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), foe.Pos));
        }
    }

    int[] Own() => Sel.Where(id => World.Get(id) is { Team: 0 }).ToArray();

    void Order(OrderKind k, V2 at, int target, bool queue)
    {
        var ids = Own(); if (ids.Length == 0 || Replaying || Over) return; if (!Started) Begin();
        World.Issue(new(0, k, ids, at, target, queue)); if (k is OrderKind.Move or OrderKind.Attack or OrderKind.AttackUnit) View.Ping(at, k == OrderKind.Move ? Ui.Good : Ui.Bad); Sfx.Play("order", .6f);
    }

    public void UsePackage(int slot)
    {
        var ids = Own(); if (ids.Length == 0 || Replaying || Over) return; var p = slot < 0 ? null : Slots[slot]; if (slot >= 0 && p == null) return;
        World.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: p)); if (!Started) foreach (int id in ids) World.Get(id)!.Package = p;
        Sfx.Play(slot < 0 ? "manual" : "package"); _hud.Refresh();
    }

    void Press(InputEventKey k)
    {
        var key = k.Keycode; if (_base != null && !Replaying && _base.Press(key)) return;
        if (key >= Key.Key0 && key <= Key.Key9)
        {
            int g = (int)(key - Key.Key0); ulong now = Time.GetTicksMsec();
            if (k.CtrlPressed) { _groups[g] = new(Own()); return; }
            if (!_groups.TryGetValue(g, out var ids)) return; ids.RemoveWhere(id => World.Get(id) == null); if (ids.Count == 0) return;
            if (k.ShiftPressed) { ids.UnionWith(Own()); return; }
            if (_lastGroup == g && now - _lastGroupAt < 350) CenterOn(ids); Sel.Clear(); Sel.UnionWith(ids); _lastGroup = g; _lastGroupAt = now; return;
        }
        switch (key)
        {
            case Key.A: if (Own().Length > 0) _aiming = true; break;
            case Key.S: Order(OrderKind.Idle, default, 0, false); break;
            case Key.H: Order(OrderKind.Hold, default, 0, false); break;
            case Key.Q: UsePackage(0); break; case Key.W: UsePackage(1); break; case Key.E: UsePackage(2); break; case Key.R: UsePackage(3); break; case Key.T: UsePackage(-1); break;
            case Key.Space: if (!Started) Begin(); else if (Replaying) Paused = !Paused; else if (Alert is { } a) { View.Focus = new(a.X, a.Y); Alert = null; } break;
            case Key.P: if (Started) { Paused = !Paused; _hud.Refresh(); } break;
            case Key.F: UseAbility(); break;
            case Key.Tab: ShowRules = !ShowRules; break;
            case Key.F5: Retry(); break;
            case Key.Enter: if (Over) Retry(); else if (!Started) Begin(); break;
            case Key.Escape: if (_aiming) _aiming = false; else { Paused = !Paused && Started && !Over; _hud.ToggleMenu(); } break;
            case Key.Comma: if (Replaying) { Paused = true; Seek(ReplayAt - 5); } break; case Key.Period: if (Replaying) { Paused = true; Seek(ReplayAt + 5); } break;
            case Key.F2: for (int i = 0; i < Now.Units.Length; i++) if (Now.Units[i].Team == 0 && Now.Units[i].Kind.IsSoldier()) Sel.Add(Now.Units[i].Id); break;
        }
    }
    void CenterOn(HashSet<int> ids) { var us = Now.Units.Where(u => ids.Contains(u.Id)).ToList(); if (us.Count > 0) { var c = us.Aggregate(V2.Zero, (a, u) => a + u.Pos) / us.Count; View.Focus = new(c.X, c.Y); } }
    public void SetSpeed(float s) => _speed = s; public float Speed => _speed;
}

/// <summary>Health bars, drag box, order lines and rule labels, drawn flat over the table.</summary>
public partial class Overlay : Control
{
    readonly BattleScreen _b; public Overlay(BattleScreen b) { _b = b; MouseFilter = MouseFilterEnum.Ignore; this.Full(); }
    public override void _Draw()
    {
        var lines = new Dictionary<(OrderKind, Vector2I, int), (Vector2 From, Vector2 To, int N)>(); var taken = new List<Rect2>(); bool any = _b.Sel.Any(id => _b.World.GetAny(id) != null) && !_b.ShowRules; var f = _b.Now; var font = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; bool all = _b.Replaying || _b.Over;
        for (int i = 0; i < f.Units.Length; i++)
        {
            var u = f.Units[i]; if (!all && !f.Seen[i]) continue; if (_b.View.At(u.Id) is not { } at) continue;
            var p = _b.View.Cam.UnprojectPosition(at + new Vector3(0, u.Kind.IsBuilding() ? 2.6f : 1.35f, 0)); float w = 22 + u.Radius * 26, share = u.Hp / u.MaxHp; bool sel = _b.Sel.Contains(u.Id);
            if (sel || share < .999f)
            {
                DrawRect(new(p.X - w / 2 - 1, p.Y - 1, w + 2, 6), new(0, 0, 0, .75f)); DrawRect(new(p.X - w / 2, p.Y, w * share, 4), u.Team == 0 ? Ui.Good.Lerp(Ui.Bad, 1 - Math.Min(1, share * 1.6f)) : Ui.Theirs);
            }
            if (sel && u.Team == 0 && !_b.Replaying && u.Order is OrderKind.Move or OrderKind.Attack) { var way = (u.Order, new Vector2I((int)(u.OrderPoint.X / 5), (int)(u.OrderPoint.Y / 5)), u.Tag); var was = lines.GetValueOrDefault(way); lines[way] = (was.From + _b.View.Cam.UnprojectPosition(at), was.To + _b.View.Screen(u.OrderPoint), was.N + 1); }
            if ((_b.ShowRules || _b.Replaying) && (!any || sel) && u.Package != null && u.Rule >= 0 && u.Rule < u.Package[u.Part].Count)
            {
                string s = RuleText.DescribeAct(u.Package[u.Part][u.Rule]); var size = font.GetStringSize(s, HorizontalAlignment.Left, -1, 13); var q = p + new Vector2(-size.X / 2, -8);
                // In a crowd, leave out labels that would cover one another. Clicking a unit shows only its own.
                var box = new Rect2(q.X - 4, q.Y - 12, size.X + 8, 16); if (taken.Any(r => r.Intersects(box))) continue; taken.Add(box);
                DrawRect(box, new(0, 0, 0, .62f)); DrawString(font, q, s, HorizontalAlignment.Left, -1, 13, u.Team == 0 ? new("bfe0ff") : new("ffc7b3"));
            }
            if (u.ShellComing && u.Team == 0) DrawString(font, p + new Vector2(-4, -8), "!", HorizontalAlignment.Left, -1, 26, Ui.Accent);
        }
        // One line per squad and destination. A line per unit turns into a web.
        foreach (var ((kind, _, _), (from, to, n)) in lines) { var c = (kind == OrderKind.Move ? Ui.Good : Ui.Bad) with { A = .4f }; DrawDashedLine(from / n, to / n, c, 2, 9); DrawCircle(to / n, 4, c); }
        if (_b.DragFrom is { } d && d.DistanceTo(_b.Mouse) > 6) { var r = new Rect2(d, Vector2.Zero).Expand(_b.Mouse); DrawRect(r, Ui.Good with { A = .12f }); DrawRect(r, Ui.Good, false, 1.5f); }
        if (_b.Aiming) { DrawArc(_b.Mouse, 13, 0, MathF.Tau, 28, Ui.Bad, 2.5f, true); DrawLine(_b.Mouse - new Vector2(19, 0), _b.Mouse + new Vector2(19, 0), Ui.Bad, 1.5f); DrawLine(_b.Mouse - new Vector2(0, 19), _b.Mouse + new Vector2(0, 19), Ui.Bad, 1.5f); }
    }
}
