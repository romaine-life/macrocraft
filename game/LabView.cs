using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>One lab run, ready to show: who fought with what, every frame, and how it ended.</summary>
public sealed class Take
{
    public readonly LabFight Fight; public readonly Tuning Tuning; public readonly ulong Seed; public readonly Recording Rec = new(); public readonly LabResult Result; readonly int _turn; public readonly float[] Share; public readonly Dictionary<int, int> SquadOf; readonly Package?[] _was; readonly string _plain;
    /// <summary>For a "what if": the frame where something changed, and how the fight was before. Minus one for an ordinary run.</summary>
    public readonly int Fork = -1; public readonly LabFight? Before; readonly (Dictionary<(Part Part, int Rule), float> Times, float All)[] _use;
    /// <summary>How much of the time each rule was at work, for whoever has these places.</summary>
    public Dictionary<(Part Part, int Rule), float> Use(int[] places) => RuleUse.Of([.. places.Where(i => i < _use.Length).Select(i => _use[i])]);
    public Take(LabFight f, Tuning t, ulong seed, LabFight? before = null, int fork = -1)
    {
        Fight = f; Tuning = t; Seed = seed; Before = before; Fork = before == null ? -1 : fork; var r = new LabRun((before ?? f).Snapshot(), t, seed); _was = r.Fight.Packages.ToArray(); Rec.Add(r.W); if (before == null) for (int i = 0; i < f.Packages.Length; i++) f.Packages[i] = r.Fight.Packages[i];
        Guarded = r.W.Protect; void Tell() { string now = r.W.GoalText(); Goal.Add(Goal.Count > 0 && Goal[^1].Text == now && Goal[^1].Risk == r.W.GoalAtRisk ? Goal[^1] : (now, r.W.GoalAtRisk)); } Tell();
        while (!r.Over) { if (r.W.Tick == Fork) r.Swap(f); r.Step(); Rec.Add(r.W); Tell(); } Result = r.Result(); SquadOf = r.SquadOf; _turn = Rec.TurningPoint(Result.Won ? 1 : 0); Share = Rec.Frames.Select(x => x.Strength0 + x.Strength1 <= 0 ? .5f : x.Strength0 / (x.Strength0 + x.Strength1)).ToArray();
        // What stands out, as the end of a real fight would show it. What decided a loss is known a little later; see LabStory.
        var story = Story.Of(Rec, t, Result.Won ? 0 : 1, r.W.Protect); r.W.TellGoal(story); _plain = story.Lines.Find(l => !l.StartsWith("It turned") && !l.StartsWith("You were still in it") && !l.StartsWith("Time ran out")) ?? TurnWords.Say(Rec, _turn, Result.Won ? 1 : 0);
        _use = f.Packages.Select(p => p == null ? (new(), 0) : RuleUse.Count(Rec, p)).ToArray();
    }
    public int Last => Rec.Frames.Count - 1;
    /// <summary>How the goal of the fight stood at each frame, in a fight that has one, and whether it was close to being lost.</summary>
    public readonly List<(string Text, bool Risk)> Goal = new(); public readonly int Guarded;
    /// <summary>What decided it, once that has been worked out, and the moment it turned.</summary>
    public Story? Why; public int Turn => Why?.TurnedAt ?? _turn;
    /// <summary>One reason for how it ended, or nothing when none stands out. The same words the result of a real fight has.</summary>
    public string Reason => Why == null ? _plain : Why.Cause?.Short ?? Why.Lines.Find(l => l.Contains("did the most harm")) ?? TurnWords.Say(Rec, Turn, 0);
    /// <summary>What to say at the moment it turned.</summary>
    public string AtTurn => Why is { AtTurn: not "" } w ? w.AtTurn : Reason;
    /// <summary>Which of the fight's packages a unit is running at a frame, or minus one for none of them.</summary>
    public int SeatOf(in UnitFrame u) { if (u.Package is not { } p) return SquadOf.TryGetValue(u.Id, out int q) && Fight.Packages[q] == null && _was[q] == null ? q : -1; int at = Array.FindIndex(Fight.Packages, x => ReferenceEquals(x, p)); return at >= 0 ? at : Array.FindIndex(_was, x => ReferenceEquals(x, p)); }
    /// <summary>What every unit was thinking at a frame, judged by the packages given or by its own.</summary>
    public Dictionary<int, Thinking> Think(int at, Package?[]? now) => Moment.Of(Before ?? Fight, Tuning, Seed, Math.Clamp(at, 1, Last), now, Fork, Fork < 0 ? null : Fight);
}

/// <summary>A window onto a lab run, with its own small 3D world, so two can play next to each other.</summary>
public partial class LabView : Control, IStage
{
    readonly SubViewport _port = new() { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false }; BattleView? _view; Scenario? _for; readonly Marks _marks; readonly FlagWords _words;
    public Take? Take; public int At; public bool Labels = true, EnemyLabels = true, Sound; Frame? _prev, _now; float _zoom = 1; bool _snap = true; public int Picked;
    /// <summary>The squads the picture stays with, by their numbers in the scenario, or none for everybody, and the squads whose package is being changed.</summary>
    public int[] Near = [], Edits = [];
    Scenario IStage.Sc => _for!; Frame IStage.Now => _now!; BattleView IStage.View => _view!; int IStage.Guarded => Take?.Guarded ?? 0; bool IStage.AtRisk => Take?.Goal[At].Risk ?? false; int IStage.Pointed => Main.Auto == null && GetViewport().GuiGetHoveredControl() != this ? 0 : Under(GetLocalMousePosition()); bool IStage.Chosen(int id) => id == Picked; GoalMarks? _aims; readonly PanelContainer _goalBox = new() { MouseFilter = MouseFilterEnum.Ignore, Visible = false }; readonly Label _goal = Ui.Label("", 18);
    /// <summary>A distance to keep drawn on the ground, faintly, even while nobody touches its number.</summary>
    public float? Far;
    /// <summary>The player clicked a unit, or empty ground (zero).</summary>
    public event Action<int>? Clicked;

    public LabView()
    {
        ClipContents = true; var box = new SubViewportContainer { Stretch = true, MouseFilter = MouseFilterEnum.Ignore }; box.AddChild(_port); AddChild(box.Full()); AddChild((_marks = new Marks(this)).Full()); AddChild(_words = new FlagWords(this, 44, 8, 16)); _goalBox.AddThemeStyleboxOverride("panel", Ui.Box(new(.05f, .07f, .08f, .8f), 10, 3)); AddChild(_goalBox.With(_goal)); _goalBox.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop); _goalBox.GrowHorizontal = GrowDirection.Both; _goalBox.OffsetTop = _goalBox.OffsetBottom = 50;
    }

    public void Load(Take t)
    {
        if (_for != t.Fight.Scenario) { _view?.QueueFree(); _port.AddChild(_view = new BattleView()); _view.SetUp(t.Fight.Scenario); _for = t.Fight.Scenario; _snap = true; _aims?.QueueFree(); _aims = null; }
        Take = t; Seek(0); _snap = true; if (_aims == null && (_for.HasObjective || t.Guarded != 0)) { AddChild(_aims = new GoalMarks(this)); MoveChild(_aims, _marks.GetIndex()); }
    }
    public void Seek(int at) { if (Take == null) return; At = Math.Clamp(at, 0, Take.Last); _prev = _now = Take.Rec.Frames[At]; _view!.Reset(); _view.LayOut(Take.Rec, At, true); }
    /// <summary>One simulation step forward. False at the end.</summary>
    public bool Step() { if (Take == null || At >= Take.Last) { _prev = _now; return false; } _prev = _now; _now = Take.Rec.Frames[++At]; _view!.Play(_now, Sound); return true; }
    public Frame? Now => _now; public Vector2 OnScreen(V2 p, float high = .5f) => _view!.Screen(p, high);

    public void Render(float k, float dt, float real)
    {
        if (_view == null || _now == null) return; Follow(real); _view.Selected.Clear(); if (Picked != 0) _view.Selected.Add(Picked); _view.Draw(_prev!, _now, k, dt, true); _marks.QueueRedraw(); var (aim, risk) = Take!.Goal[At]; if (_goal.Text != aim) { _goal.Text = aim; _goalBox.Visible = aim != ""; _goalBox.ResetSize(); } _goal.AddThemeColorOverride("font_color", risk ? Ui.Accent : Ui.Text);
    }

    /// <summary>Keeps everyone still fighting in the picture.</summary>
    void Follow(float dt)
    {
        if (_now!.Units.Length == 0) return; float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f; IEnumerable<UnitFrame> who = _now.Units;
        if (Near.Length > 0) { var sq = _now.Units.Where(u => Take!.SquadOf.TryGetValue(u.Id, out int s) && Near.Contains(s)).ToList(); if (sq.Count > 0) who = sq.Concat(_now.Units.Where(u => u.Team != sq[0].Team && sq.Any(m => V2.Distance(m.Pos, u.Pos) < 13))); }
        foreach (var u in who) { x0 = Math.Min(x0, u.Pos.X); x1 = Math.Max(x1, u.Pos.X); y0 = Math.Min(y0, u.Pos.Y); y1 = Math.Max(y1, u.Pos.Y); }
        float aspect = Size.X / Math.Max(1, Size.Y), z = Math.Clamp(Math.Max((x1 - x0 + 5) / (.66f * aspect), (y1 - y0 + 7) / .68f), 12, 80) * _zoom; var c = new Vector2((x0 + x1) / 2, (y0 + y1) / 2 + (y1 - y0) * .04f); float s = _snap ? 1 : 1 - MathF.Exp(-dt * 2.5f); _snap = false;
        _view!.Focus = _view.Focus.Lerp(c, s); _view.Zoom = Mathf.Lerp(_view.Zoom, z, s);
    }

    /// <summary>The unit nearest to a place on this view, or zero.</summary>
    int Under(Vector2 at) { int best = 0; float bd = 36; if (_now != null && _view != null) foreach (var u in _now.Units) { float d = _view.Screen(u.Pos, .5f).DistanceTo(at); if (d < bd) { bd = d; best = u.Id; } } return best; }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true } b) return;
        if (b.ButtonIndex == MouseButton.WheelUp) _zoom = Math.Max(.4f, _zoom * .9f); else if (b.ButtonIndex == MouseButton.WheelDown) _zoom = Math.Min(1.8f, _zoom * 1.1f);
        else if (b.ButtonIndex == MouseButton.Left && _now != null && _view != null)
        {
            Clicked?.Invoke(Under(b.Position));
        }
        else return; AcceptEvent();
    }


    /// <summary>Health bars, and what each unit is doing in words. Neighbours doing the same thing share one label.</summary>
    sealed partial class Marks : Control
    {
        readonly LabView _v; public Marks(LabView v) { _v = v; MouseFilter = MouseFilterEnum.Ignore; }
        sealed class Tag { public string S = ""; public int Team, N; public Vector2 Sum; public float Top = 1e9f; public bool Hot; public Vector2 Mid => Sum / N; }
        /// <summary>The distance being changed, drawn round the unit it matters to most: the one asked about, or the one nearest to an enemy.</summary>
        void Reach(Frame f, float far, Font font, bool faint = false)
        {
            var us = f.Units.Where(u => _v.Edits.Contains(_v.Take!.SquadOf.GetValueOrDefault(u.Id, -1))).ToList(); if (us.Count == 0) return; float Gap(UnitFrame u) => f.Units.Where(e => e.Team != u.Team).Select(e => V2.Distance(e.Pos, u.Pos) - e.Radius).DefaultIfEmpty(99).Min();
            int at = us.FindIndex(u => u.Id == _v.Picked); if (at < 0) at = us.IndexOf(us.MinBy(Gap)); var one = us[at]; float r = far + one.Radius; var p = new Vector2[65]; for (int i = 0; i < p.Length; i++) { float a = i * Mathf.Tau / 64; p[i] = _v.OnScreen(one.Pos + new V2(MathF.Cos(a), MathF.Sin(a)) * r, .03f); }
            DrawColoredPolygon(p[..^1], Ui.Accent with { A = faint ? .06f : .10f }); DrawPolyline(p, Ui.Accent with { A = faint ? .5f : .9f }, 2, true); string s = NumberChip.Text(far); var q = p.MinBy(x => x.Y); DrawString(font, q + new Vector2(-font.GetStringSize(s, HorizontalAlignment.Left, -1, 18).X / 2, -5), s, HorizontalAlignment.Left, -1, 18, Ui.Accent);
        }
        public override void _Draw()
        {
            var f = _v._now; var view = _v._view; if (f == null || view == null) return; var font = ThemeDB.FallbackFont; var tags = new List<Tag>(); if (NumberChip.Hot is { Distance: true } far) Reach(f, far.Value, font); else if (_v.Far is { } always) Reach(f, always, font, true);
            foreach (var u in f.Units)
            {
                if (view.At(u.Id) is not { } at) continue; var p = view.Cam.UnprojectPosition(at + new Vector3(0, u.Kind.IsBuilding() ? 2.6f : 1.35f, 0)); float w = 18 + u.Radius * 22, share = u.Hp / u.MaxHp;
                if (share < .999f || u.Id == _v.Picked) { DrawRect(new(p.X - w / 2 - 1, p.Y - 1, w + 2, 6), new(0, 0, 0, .75f)); DrawRect(new(p.X - w / 2, p.Y, w * share, 4), u.Team == 0 ? Ui.Good.Lerp(Ui.Bad, 1 - Math.Min(1, share * 1.6f)) : Ui.Theirs); }
                if (u.ShellComing) DrawString(font, p + new Vector2(-4, -4), "!", HorizontalAlignment.Left, -1, 24, Ui.Accent);
                if (!_v.Labels || !new Rect2(Vector2.Zero, Size).Grow(12).HasPoint(p) || (u.Team == 1 && !_v.EnemyLabels)) continue;
                string s = Words.Doing(u, _v.Take!.Tuning); if (s == "") continue; bool hot = u.Id == _v.Picked; var t = hot ? null : tags.Find(x => !x.Hot && x.Team == u.Team && x.S == s && x.Mid.DistanceTo(p) < 120); if (t == null) tags.Add(t = new() { S = s, Team = u.Team, Hot = hot }); t.N++; t.Sum += p; t.Top = Math.Min(t.Top, p.Y);
            }
            var placed = new List<Rect2>(_v._words.Plates); if (_v._goalBox.Visible) placed.Add(new Rect2(_v._goalBox.Position, _v._goalBox.Size).Grow(3));
            foreach (var t in tags.OrderByDescending(t => t.Hot).ThenBy(t => t.Top))
            {
                string s = t.N > 1 ? $"{t.S}  ×{t.N}" : t.S; var z = font.GetStringSize(s, HorizontalAlignment.Left, -1, 15); var r = new Rect2(t.Mid.X - z.X / 2 - 6, t.Top - 28, z.X + 12, 21); r.Position = new(Math.Clamp(r.Position.X, 4, Math.Max(4, Size.X - r.Size.X - 4)), Math.Max(44, r.Position.Y));
                float y0 = r.Position.Y; foreach (int step in new[] { 0, -1, -2, 1, -3, 2, 3, 4, 5, 6 }) { float y = y0 + step * 23; if (y < 44) continue; r.Position = new(r.Position.X, y); if (!placed.Any(q => q.Intersects(r))) break; } placed.Add(r);
                var c = (t.Team == 0 ? Ui.Mine : Ui.Theirs).Darkened(.7f); DrawStyleBox(Ui.Box(c with { A = .88f }, 0, 4, t.Hot ? Ui.Accent : t.Team == 0 ? Ui.Mine : Ui.Theirs), r); DrawString(font, r.Position + new Vector2(6, 16), s, HorizontalAlignment.Left, -1, 15, Colors.White);
            }
        }
    }
}

/// <summary>The fight as a line: how much of the strength on the field is ours, moment by moment. Click or drag to go there.</summary>
public partial class Timeline : Control
{
    public Take? A, B; public int At; public event Action<int>? Sought; bool _held;
    public Timeline() { CustomMinimumSize = new(300, 50); ClipContents = true; MouseDefaultCursorShape = CursorShape.PointingHand; TooltipText = "Blue is your share of the strength on the field. Click to go to that moment. Turn the wheel to look closer."; }
    public int Last => Math.Max(A?.Last ?? 0, B?.Last ?? 0);

    // The part of the run it shows. The wheel makes it shorter, ten seconds at least, and it turns the page when the run plays past its end.
    float _from, _span; int _was; public float Span => _span <= 0 || _span >= Last ? Math.Max(1, Last) : _span; public float First => Math.Clamp(_from, 0, Math.Max(0, Last - Span));
    float X(float tick) => (tick - First) / Span * Size.X;
    /// <param name="x">What stays in its place, counted from the left edge.</param>
    public void Closer(float x, float by) { float part = Math.Clamp(x / Math.Max(1, Size.X), 0, 1), at = First + part * Span; _span = Math.Max(10 * World.Rate, Span * by); if (_span >= Last) _span = 0; _from = at - part * Span; QueueRedraw(); }
    void Turn() { float end = First + Span; bool jumped = Math.Abs(At - _was) > World.Rate; if (_span > 0 && (At < First || At > end) && (jumped || _was <= end && At > end)) _from = At - Span * .1f; _was = At; }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } w) { Closer(w.Position.X, w.ButtonIndex == MouseButton.WheelUp ? .8f : 1.25f); AcceptEvent(); }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { _held = b.Pressed; if (_held) Go(b.Position.X); AcceptEvent(); } else if (e is InputEventMouseMotion m && _held) Go(m.Position.X);
    }
    // The last few pixels are the end itself, where the result is shown.
    void Go(float x) => Sought?.Invoke(x > Size.X - 6 && First + Span >= Last - 1 ? Last : (int)(First + Math.Clamp(x / Size.X, 0, 1) * Span));
    public override void _Draw()
    {
        float w = Size.X, h = Size.Y; DrawStyleBox(Ui.Box(Ui.Theirs.Darkened(.72f), 0, 4), new(0, 0, w, h)); if (A == null) return; Turn(); float first = First, span = Span;
        Vector2[] Line(Take t) { float end = Math.Min(t.Share.Length - 1, first + span); if (end <= first) return [new(-9, h / 2), new(-8, h / 2)]; int n = Math.Max(2, Math.Min((int)(w / 3), (int)(end - first) + 1)); var p = new Vector2[n]; for (int k = 0; k < n; k++) { float i = first + k * (end - first) / (n - 1); p[k] = new(X(i), 3 + (h - 6) * (1 - t.Share[Math.Clamp((int)i, 0, t.Share.Length - 1)])); } return p; }
        var a = Line(A); for (int i = 0; i + 1 < a.Length; i++) DrawColoredPolygon([a[i], a[i + 1], new(a[i + 1].X, h - 1), new(a[i].X, h - 1)], Ui.Mine.Darkened(.5f)); DrawPolyline(a, Ui.Mine.Lightened(.4f), 2, true); if (X(A.Last) < w - 2) DrawRect(new(Math.Max(0, X(A.Last)), 0, w - Math.Max(0, X(A.Last)), h), Ui.Ink with { A = .75f });
        DrawDashedLine(new(0, h / 2), new(w, h / 2), new(1, 1, 1, .25f), 1, 6); if (B != null) DrawPolyline(Line(B), Ui.Accent with { A = .85f }, 2, true);
        if (A.Last > 10) { float t = X(A.Turn); DrawLine(new(t, 0), new(t, h), Colors.White with { A = .8f }, 1.5f); DrawColoredPolygon([new(t - 6, 0), new(t + 6, 0), new(t, 9)], Colors.White); }
        if (A.Fork >= 0) { float t = X(A.Fork); if (t > 0) DrawRect(new(0, 0, Math.Min(t, w), h), Ui.Ink with { A = .5f }); DrawLine(new(t, 0), new(t, h), Ui.Good, 2); }
        DrawRect(new(X(At) - 1.5f, 0, 3, h), Ui.Accent);
        if (_span > 0) { DrawRect(new(0, h - 4, w, 4), Ui.Ink); DrawRect(new(first / Math.Max(1, Last) * w, h - 4, Math.Max(12, span / Math.Max(1, Last) * w), 4), Ui.Dim); } // Which part of the whole this is.
    }
}

/// <summary>A hundred small squares, one per varied run. Red ones can be clicked to watch.</summary>
public partial class RunGrid : Control
{
    IReadOnlyList<LabResult> _r = []; int _over = -1; const int Cols = 20, Gap = 10, Big = 50, RealOne = Cols * 5; readonly int Sq; public ulong Open; public event Action<ulong>? Clicked; public int Total = 100; readonly bool _has;
    /// <param name="real">Leaves room for the start of the real fight, which is none of the hundred. It stands beside them, bigger and with its name on it.</param>
    public RunGrid(int size = 17, bool real = false) { Sq = size; _has = real; CustomMinimumSize = new(Cols * Sq + (real ? Gap + Big : 0), 5 * Sq); MouseExited += () => { _over = -1; QueueRedraw(); }; }
    LabResult? _real; public LabResult? Real { get => _real; set { if (_real == value) return; _real = value; QueueRedraw(); } }
    static Color Good => Ui.Good.Darkened(.35f); static Color Half => Ui.Accent.Darkened(.3f); static Color Bad => Ui.Theirs.Darkened(.15f);
    /// <summary>A lost run is darker the farther it was from being won.</summary>
    static Color Lost(float near) => Bad.Darkened(.62f).Lerp(Bad.Lightened(.1f), near * near);
    static Color Of(LabResult r) => r.Passed ? Good : r.Won ? Half : Lost(r.Near.Share);
    /// <summary>What the colours of the squares mean.</summary>
    public static Control Key(bool goal)
    {
        (string S, Color C)[] all = [.. goal ? [("goal met", Good), ("won only", Half)] : new[] { ("won", Good) }, ("nearly", Lost(1)), ("lost", Lost(.25f))]; var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 6);
        foreach (var (s, c) in all) { row.AddChild(new ColorRect { Color = c, CustomMinimumSize = new(11, 11), SizeFlagsVertical = SizeFlags.ShrinkCenter }); var l = Ui.Label(s, 15, Ui.Dim); l.CustomMinimumSize = new(l.GetMinimumSize().X + 10, 0); row.AddChild(l); } return row;
    }
    public void Show(IReadOnlyList<LabResult> r) { _r = r; QueueRedraw(); }
    HashSet<ulong>? _lit;
    /// <summary>Lights up some of the runs, by their start, and dims the others. Null lights them all.</summary>
    public void Light(IReadOnlyList<ulong>? runs) { if (runs == null && _lit == null) return; _lit = runs == null ? null : [.. runs]; QueueRedraw(); }
    Rect2 RealAt => new(Cols * Sq + Gap, 0, Big, Big); LabResult? At(int i) => i == RealOne ? _real : i >= 0 && i < _r.Count ? _r[i] : null;
    int Hit(Vector2 p) { if (_has && _real != null && RealAt.HasPoint(p)) return RealOne; int i = (int)(p.Y / Sq) * Cols + (int)(p.X / Sq); return p.X < 0 || p.X >= Cols * Sq || i < 0 || i >= _r.Count ? -1 : i; }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m)
        {
            _over = Hit(m.Position); MouseDefaultCursorShape = _over >= 0 ? CursorShape.PointingHand : CursorShape.Arrow; TooltipText = At(_over) is not { } r ? "" : $"{(_over == RealOne ? "The real fight always begins like this. " : "")}{(r.Passed ? "Success" : r.Won ? "Won, but missed the goal" : "Lost")}: {(r.Won ? $"{r.Left} of yours left after {r.Seconds:0} seconds" : r.Near.At(r.Seconds))}. Click to watch."; QueueRedraw();
        }
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } b && At(Hit(b.Position)) is { } to) { AcceptEvent(); Sfx.Play("click"); Clicked?.Invoke(to.Seed); }
    }
    public override void _Draw()
    {
        void Square(Rect2 r, int i, LabResult? x) { var c = x == null ? Ui.Raised : Of(x); if (_lit != null && x != null && !_lit.Contains(x.Seed)) c = c.Lerp(Ui.Raised, .8f); DrawRect(r, i == _over && x != null ? c.Lightened(.3f) : c); if (x != null && x.Seed == Open) DrawRect(r.Grow(1), Colors.White, false, 2); }
        int gap = Sq > 24 ? 5 : 3; for (int i = 0; i < Total; i++) Square(new(i % Cols * Sq + 1, i / Cols * Sq + 1, Sq - gap, Sq - gap), i, At(i)); if (!_has) return;
        var big = RealAt.Grow(-1); Square(big, RealOne, _real); var f = ThemeDB.FallbackFont; DrawString(f, new(big.Position.X, big.End.Y + 17), "real", HorizontalAlignment.Center, Big - 2, 15, Ui.Dim);
    }
}
