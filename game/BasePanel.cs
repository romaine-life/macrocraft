using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>Everything about the base during a fight: training, putting up buildings, hurrying them along, and the build plan. Only present in fights with a base.</summary>
public partial class BasePanel : Control
{
    readonly BattleScreen _b; readonly PanelContainer _cardBox = new(), _planBox = new(); readonly VBoxContainer _card = new(), _plan = new(); readonly HBoxContainer _buttons = new(); readonly Label _info = Ui.Label("", 16, Ui.Dim), _toast = Ui.Label("", 20, Ui.Accent);
    string _cardFor = "?"; readonly List<(Button B, Func<string?> Why, Action Do)> _keys = new(); readonly Marks _marks;
    bool _menu, _learning, _open; UnitKind? _placing; Models.Mini? _ghost; Action<V2>? _spot; double _toastLeft; V2 _at; bool _fits;
    readonly BuildPlan?[] _plans; int _using; readonly List<(Label L, int I)> _lines = new(); Label _head = null!; string _planFor = "?"; readonly HashSet<int> _placed = new();
    public static BasePanel? Now;
    World W => _b.World; bool Full => W.FullBase; bool Live => !_b.Replaying && !_b.Over;

    static readonly UnitKind[] Order = [UnitKind.Barracks, UnitKind.Workshop, UnitKind.Depot, UnitKind.Tower];
    static readonly Key[] Slots = [Key.Z, Key.X, Key.C, Key.V]; static readonly Key[] PlanKeys = [Key.Y, Key.U, Key.I];

    public BasePanel(BattleScreen b) { _b = b; Now = this; _plans = Profile.PlansFor(b.Sc); _using = Profile.PlanOn(b.Sc); _marks = new Marks(this); }

    public override void _Ready()
    {
        this.Full(); MouseFilter = MouseFilterEnum.Ignore; Theme = Ui.Theme; AddChild(_marks.Full());
        _planBox.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel with { A = .92f }, 10, 5, Ui.Line)); _planBox.Position = new(14, 58); _plan.AddThemeConstantOverride("separation", 4); AddChild(_planBox.With(_plan));
        var stack = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End }; AddChild(stack); stack.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom); stack.GrowHorizontal = GrowDirection.Both; stack.GrowVertical = GrowDirection.Begin; stack.OffsetTop = stack.OffsetBottom = -262;
        _toast.HorizontalAlignment = HorizontalAlignment.Center; _toast.AddThemeColorOverride("font_outline_color", Colors.Black); _toast.AddThemeConstantOverride("outline_size", 6); _info.HorizontalAlignment = HorizontalAlignment.Center; _cardBox.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        _card.AddThemeConstantOverride("separation", 4); _buttons.Alignment = BoxContainer.AlignmentMode.Center; stack.With(_toast, _cardBox.With(_card.With(_info, _buttons))); Send();
    }
    public override void _ExitTree() { if (Now == this) Now = null; }

    // ------------------------------------------------------------------ plans

    BuildPlan? Using => _using >= 0 && _using < _plans.Length ? _plans[_using] : null;
    void Send()
    {
        if (Using is { } p) W.Issue(new(0, OrderKind.Idle, [], Plan: p.Clone().With(Profile.Available(_b.Sc)), StandingOn: true)); else W.Issue(new(0, OrderKind.Idle, [], StandingOn: false)); _planFor = "?";
    }
    /// <summary>Plans were edited or moved to other keys.</summary>
    public void PlansChanged() { var p = Profile.PlansFor(_b.Sc); for (int i = 0; i < _plans.Length; i++) _plans[i] = p[i]; _using = Profile.PlanOn(_b.Sc); Send(); }
    public void Use(int i)
    {
        if (!Live) return; if (i >= 0 && _plans[i] == null) { Say($"No plan on that key. Press {Keys.Map.Cap("orders")}, then Change plans."); return; }
        _using = i; Profile.SetPlanOn(_b.Sc, i); Send(); Sfx.Play(i < 0 ? "manual" : "package"); Say(i < 0 ? "No plan. The base waits for you." : $"Plan: {_plans[i]!.Name}");
    }
    public void Toggle() { _open = !_open; _planFor = "?"; Sfx.Play("click"); }

    void DrawPlan()
    {
        bool run = W.Bases[0].PlanOn && Using != null; var st = W.Bases[0].States; string id = $"{_open} {_using} {string.Join(',', _plans.Select(p => p?.Name))}";
        if (id != _planFor)
        {
            _planFor = id; _plan.Clear(); _lines.Clear(); _planBox.Size = default;
            _head = Ui.Label("", 16, null, true); _head.CustomMinimumSize = new(_open ? 400 : 250, 0); var top = new HBoxContainer(); top.With(_head.Fill(), Ui.Btn(_open ? $"Hide ({Keys.Map.Cap("orders")})" : Keys.Map.Cap("orders"), Toggle, 14, "Show the build plan")); _plan.AddChild(top); if (!_open) return;
            var keys = new HFlowContainer(); _plan.AddChild(keys); for (int i = 0; i < 3; i++) { int k = i; if (_plans[i] is not { } p) continue; var b = Ui.Btn($"{Keys.Map.Cap("plan" + (i + 1))}  {p.Name}", () => Use(k), 15); if (i == _using) b.AddThemeColorOverride("font_color", Ui.Accent); keys.AddChild(b); }
            var none = Ui.Btn($"{Keys.Map.Cap("noplan")}  No plan", () => Use(-1), 15); if (Using == null) none.AddThemeColorOverride("font_color", Ui.Accent); keys.AddChild(none);
            if (Using is { } u) for (int i = 0; i < u.Lines.Count; i++) { var l = Ui.Label("", 15, null, true); l.CustomMinimumSize = new(400, 0); _plan.AddChild(l); _lines.Add((l, i)); }
            _plan.AddChild(Ui.Btn("Change plans", () => PlanScreen.Open(), 16));
        }
        string Line(int i) => Using!.Lines[i].Do switch { PlanAct.Train or PlanAct.Build => RuleText.TypeName(Using.Lines[i].Make), PlanAct.Learn => PlanText.Name(Using.Lines[i].Doctrine).ToLowerInvariant(), _ => "" };
        int now = run ? Array.FindIndex(st, s => s == LineState.Saving) : -1; _head.Text = !run ? "No build plan" : now >= 0 && now < Using!.Lines.Count ? $"{Using.Name}: saving for {Line(now)}" : $"{Using!.Name}: under way"; _head.AddThemeColorOverride("font_color", run ? Ui.Text : Ui.Dim);
        // Finished lines step aside so the list shows what is still to come.
        int shown = 0; foreach (var (l, i) in _lines)
        {
            var s = i < st.Length ? st[i] : LineState.NotYet; bool quiet = Using!.Lines[i].Do is PlanAct.SendNew or PlanAct.HideWorkers; l.Visible = s is not (LineState.Done or LineState.Off) && !quiet && shown < 9; if (l.Visible) shown++; else continue;
            l.Text = $"{PlanText.Describe(Using.Lines[i])}  ({PlanText.Say(s)})"; l.AddThemeColorOverride("font_color", s == LineState.Saving ? Ui.Accent : s == LineState.Active ? Ui.Good : s == LineState.Full ? Ui.Bad : Ui.Dim);
        }
    }

    /// <summary>Lets the player click a place on the table for a plan to build at.</summary>
    public void PickSpot(UnitKind k, Action<V2> got) { Stop(); _spot = got; _placing = k; MakeGhost(k); Say($"Click where the {k.ToString().ToLowerInvariant()} should go."); }

    // ------------------------------------------------------------------ the card for what is selected

    List<Unit> Mine() => _b.Sel.Select(W.Get).Where(u => u is { Team: 0 }).Select(u => u!).ToList();
    List<Unit> Of(UnitKind? k) => Mine().Where(u => u.Kind == k).OrderBy(u => u.Id).ToList();
    /// <summary>With several kinds of building selected, the card is for the first of them.</summary>
    UnitKind? Kind() { var m = Mine(); return Order.Where(k => m.Any(u => u.Kind == k)).Cast<UnitKind?>().FirstOrDefault(); }

    void DrawCard()
    {
        var sel = Mine(); var kind = Kind(); bool workers = Full && kind == null && sel.Count > 0 && sel.All(u => u.Kind == UnitKind.Worker); bool build = Full && (_menu || workers); var those = Of(kind);
        bool raw = those.Count > 0 && those.All(u => !u.Ready); if (kind != UnitKind.Workshop || W.Knows(0) != null) _learning = false;
        string id = !Live || _placing != null ? "" : build ? "build" : kind == null ? "" : $"{kind} {raw} {_learning} {W.Knows(0)}";
        if (id != _cardFor)
        {
            _cardFor = id; _buttons.Clear(); _keys.Clear(); _cardBox.ResetSize();
            if (build) foreach (var k in World.Buildings) Key(k.ToString(), W.T[k].Cost, () => k == UnitKind.Workshop && !W.Has(UnitKind.Barracks, 0) ? "You need a barracks before a workshop." : Poor(W.T[k].Cost), () => Place(k), About(k));
            else if (kind is { } b && raw) { }
            else if (_learning) foreach (var d in Enum.GetValues<Doctrine>()) Key(PlanText.Name(d), W.T.DoctrineCost, () => Poor(W.T.DoctrineCost), () => { W.Issue(new(0, OrderKind.Idle, Ids(), Learn: d)); _learning = false; }, PlanText.Help(d, W.T) + " You can only ever learn one.");
            else if (kind is { } c)
            {
                foreach (var k in W.MadeBy(c)) Key(k.ToString(), W.T[k].Cost, () => Poor(W.T[k].Cost) ?? (W.People(0) >= W.Room(0) ? "Your depots can't feed any more. Build another one." : null), () => W.Issue(new(0, OrderKind.Idle, Ids(), Train: k)), About(k));
                if (c == UnitKind.Workshop && W.Knows(0) == null) Key("Learn...", 0, () => null, () => _learning = true, "One lasting improvement for the whole army. You can only ever pick one.");
                if (Full && W.MadeBy(c).Length > 0) Extra(Keys.Map.Cap("hurry"), "Hurry", Hurry, $"Works twice as fast for {W.T.HurryFor:0} seconds, then needs a rest. No plan can do this for you.");
            }
            if (kind != null && !build) Extra(Keys.Map.Cap("cancel"), raw ? "Cancel it" : "Cancel last", Cancel, raw ? "Take it down and get most of the money back." : "Takes back the last thing you ordered, for a full refund.");
            if (_menu) Extra("Esc", "Never mind", Stop, "");
        }
        _cardBox.Visible = id != ""; if (id == "") return;
        for (int i = 0; i < _keys.Count; i++) _keys[i].B.Modulate = _keys[i].Why() == null ? Colors.White : new(1, 1, 1, .5f);
        _info.Text = build ? "What should go up? Pick one, then click where." : _learning ? "Choose one. It lasts all game and can't be changed." : raw ? $"Going up: {Share(those[0]) * 100:0}%" + (W.Units.Any(w => w.Site == those[0].Id && w.Job == 5) ? "" : ". Nobody is working on it. Right-click it with a worker.")
            : string.Join("    ", those.Where(u => u.Making.Count > 0 || u.Learning != null).Take(4).Select(u => u.Learning is { } d ? $"{PlanText.Name(d)} {(1 - u.LearnLeft / W.T.DoctrineTime) * 100:0}%" : $"{u.Making[0]} {(1 - u.MakeLeft / W.T[u.Making[0]].BuildTime) * 100:0}%" + (u.Making.Count > 1 ? $" and {u.Making.Count - 1} more" : "")));
        if (_info.Text == "") _info.Text = kind == UnitKind.Tower ? "Shoots anything that comes close." : those.Count == 1 ? "Doing nothing." : $"{those.Count} doing nothing."; if (kind != null && those.FirstOrDefault(u => u.HurryLeft > 0) != null) _info.Text += "    Hurrying!";
        return;
        int[] Ids() => Of(Kind()).Select(u => u.Id).ToArray();
        void Key(string name, float cost, Func<string?> why, Action act, string tip) { int n = _keys.Count; void Go() { if (why() is { } no) { Say(no); Sfx.Play("manual", .6f); return; } act(); Sfx.Play("click"); } var b = Ui.Btn($"{Keys.Map.Cap("train" + (n + 1))}  {name}" + (cost > 0 ? $"  {cost:0}" : ""), Go, 17, tip); _buttons.AddChild(b); _keys.Add((b, why, Go)); }
        void Extra(string key, string name, Action act, string tip) { var b = Ui.Btn($"{key}  {name}", act, 15, tip); _buttons.AddChild(b); }
    }
    string? Poor(float cost) => W.Minerals[0] < cost ? $"Not enough minerals. You need {cost:0}." : null;
    static float Share(Unit u) => u.Ready ? 1 : 1 - u.BuildLeft / u.S.BuildTime;
    static string About(UnitKind k) => k switch
    {
        UnitKind.Depot => "Workers bring minerals here, and it feeds more people. Lose your last one and you lose.", UnitKind.Barracks => "Trains rifles, brawlers and runners.", UnitKind.Workshop => "Trains shieldbearers, lobbers and decoys, and can learn one lasting improvement. Needs a barracks.", UnitKind.Tower => "Shoots whatever comes close. Good for guarding workers.",
        UnitKind.Worker => "Brings in minerals and puts up buildings.", UnitKind.Rifle => "Shoots from a distance. Reloads slowly if it stands still.", UnitKind.Brawler => "Tough up close. Hits harder when the target is surrounded.", UnitKind.Runner => "Fast. Deadly to anything running away, and to workers.",
        UnitKind.Shieldbearer => "Stops most of the damage from the front.", UnitKind.Lobber => "Lobs shells from far away. Slow and fragile.", UnitKind.Decoy => "Looks like a hurt lobber and does nothing.", _ => "",
    };

    void Hurry() { var u = Of(Kind()).Where(x => x.HurryWait <= 0 && x.Ready).Select(x => x.Id).Take(1).ToArray(); if (u.Length == 0) { Say("It needs a rest first."); Sfx.Play("manual", .6f); return; } W.Issue(new(0, OrderKind.Idle, u, Hurry: true)); Sfx.Play("package"); }
    void Cancel() { var u = Of(Kind()).Where(x => !x.Ready || x.Making.Count > 0 || x.Learning != null).OrderByDescending(x => x.Making.Count).Take(1).Select(x => x.Id).ToArray(); if (u.Length > 0) { W.Issue(new(0, OrderKind.Idle, u, Cancel: true)); Sfx.Play("click"); } }
    public void Say(string s) { _toast.Text = s; _toastLeft = 2.6; }

    // ------------------------------------------------------------------ placing

    void Place(UnitKind k) { _menu = false; _spot = null; _placing = k; MakeGhost(k); }
    void MakeGhost(UnitKind k) { _ghost?.Root.QueueFree(); _ghost = Models.Build(k, 0, W.T[k].Radius); _b.View.AddChild(_ghost.Root); }
    /// <summary>The fight is over: put everything away.</summary>
    public void Close() => Stop();
    void Stop() { _menu = _learning = false; _placing = null; _spot = null; _ghost?.Root.QueueFree(); _ghost = null; }

    void Aim()
    {
        if (_placing is not { } k || _ghost == null) return; if (!Live) { Stop(); return; } _at = _b.View.Ground(_b.Mouse);
        // A depot slides into the best place beside the minerals when it is nearly there.
        if (k == UnitKind.Depot) foreach (var s in W.BaseSites) if (V2.Distance(s, _at) < 3.5f) _at = s;
        _fits = W.CanPlace(k, 0, _at); _ghost.Root.Position = BattleView.W(_at); _ghost.Body.SetInstanceShaderParameter("flash", _fits ? .12f : -.55f);
    }

    /// <summary>Mouse clicks while placing. Returns whether the click was used.</summary>
    public bool Click(InputEventMouseButton b)
    {
        if (_placing is not { } k || b.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return false; if (!b.Pressed) return true; if (b.ButtonIndex == MouseButton.Right) { Stop(); return true; } Aim();
        if (!_fits) { Say(k == UnitKind.Depot ? "It doesn't fit there. The rings show good places." : "It doesn't fit there."); Sfx.Play("manual", .6f); return true; }
        if (_spot is { } got) { got(_at); Stop(); Say("The plan will build there."); return true; }
        if (Poor(W.T[k].Cost) is { } no) { Say(no); Sfx.Play("manual", .6f); return true; }
        W.Issue(new(0, OrderKind.Idle, _b.Sel.ToArray(), _at, Build: k)); if (!_b.Started) _b.Begin(); Sfx.Play("order", .6f); if (!b.ShiftPressed) Stop(); return true;
    }

    // ------------------------------------------------------------------ keys

    public bool Press(Key k)
    {
        if (k == Key.F3) { Toggle(); return true; } if (!Live) return false;
        int plan = Array.IndexOf(PlanKeys, k); if (plan >= 0) { Use(plan); return true; } if (k == Key.O) { Use(-1); return true; }
        if (k == Key.Escape && (_menu || _learning || _placing != null)) { Stop(); return true; }
        if (k == Key.K) { NextIdle(); return true; }
        if (k == Key.B && Full) { bool was = _menu; Stop(); _menu = !was; return true; }
        int n = Array.IndexOf(Slots, k); if (n >= 0 && _cardBox.Visible && n < _keys.Count) { _keys[n].Do(); return true; }
        if (Kind() == null) return false; if (k == Key.N && Full) { Hurry(); return true; } if (k == Key.Backspace) { Cancel(); return true; } return false;
    }

    int _idle; void NextIdle()
    {
        var idle = Idle(); if (idle.Count == 0) { Say("Every worker is busy."); return; } var u = idle[_idle++ % idle.Count]; _b.Sel.Clear(); _b.Sel.Add(u.Id); _b.LookAt(u.Pos);
    }
    List<Unit> Idle() => W.Units.Where(u => u.Team == 0 && u.IsIdleWorker).ToList();

    public override void _Process(double d)
    {
        Visible = !_b.Replaying; if (_b.Replaying) { Stop(); return; } Aim(); DrawCard(); DrawPlan(); _toastLeft -= d; _toast.Visible = _toastLeft > 0; _marks.QueueRedraw();
        // New units a plan has sorted into a squad join it on the number keys.
        foreach (var u in W.Units) if (u.Team == 0 && u.Squad > 0 && _placed.Add(u.Id)) _b.Groups.Add(u.Squad, [u.Id], false);
    }

    /// <summary>What the clock panel says about the base.</summary>
    public static string Summary(BattleScreen b)
    {
        var w = b.World; if (b.Replaying) return $"{b.Now.Minerals:0} minerals"; int idle = w.Units.Count(u => u.Team == 0 && u.IsIdleWorker), workers = w.Units.Count(u => u.Team == 0 && u.Kind == UnitKind.Worker);
        return $"{b.Now.Minerals:0} minerals   {workers} workers" + (w.FullBase ? $"   {w.People(0)} of {w.Room(0)} fed" : "") + (idle > 0 ? $"   {idle} idle ({Keys.Map.Cap("idle")})" : "");
    }

    /// <summary>Progress bars, rally lines and the outline of a building about to be placed.</summary>
    sealed partial class Marks : Control
    {
        readonly BasePanel _p; public Marks(BasePanel p) { _p = p; MouseFilter = MouseFilterEnum.Ignore; }
        void Ring(V2 at, float r, Color c, float width = 2) { var v = _p._b.View; var pts = new Vector2[33]; for (int i = 0; i <= 32; i++) pts[i] = v.Screen(at + new V2(MathF.Cos(i * MathF.Tau / 32), MathF.Sin(i * MathF.Tau / 32)) * r, .05f); DrawPolyline(pts, c, width, true); }
        public override void _Draw()
        {
            var b = _p._b; var w = _p.W; if (b.Over) return;
            foreach (var u in w.Units)
            {
                if (u.Team != 0 || !u.S.Building) continue; bool sel = b.Sel.Contains(u.Id); float share = !u.Ready ? Share(u) : u.Learning != null ? 1 - u.LearnLeft / w.T.DoctrineTime : u.Making.Count > 0 ? 1 - u.MakeLeft / w.T[u.Making[0]].BuildTime : -1;
                if (share >= 0) { var p = b.View.Screen(u.Pos + new V2(0, u.S.Radius), .1f); DrawRect(new(p.X - 31, p.Y + 3, 62, 8), new(0, 0, 0, .75f)); DrawRect(new(p.X - 30, p.Y + 4, 60 * Math.Clamp(share, 0, 1), 6), !u.Ready ? new("d9b36a") : u.HurryLeft > 0 ? Colors.White : Ui.Accent); }
                if (sel && u.Ready && V2.Distance(u.Rally, u.Pos) > 1.5f) { var to = b.View.Screen(u.Rally); DrawDashedLine(b.View.Screen(u.Pos), to, Ui.Good with { A = .5f }, 2, 8); DrawRect(new(to.X - 1, to.Y - 20, 2, 20), Colors.White); DrawColoredPolygon([to + new Vector2(1, -20), to + new Vector2(14, -15), to + new Vector2(1, -10)], Ui.Good); }
            }
            foreach (var plot in w.Bases[0].Plots) Ring(plot.Pos, w.T[plot.Kind].Radius, Ui.Accent with { A = .6f });
            if (_p._open && _p.Using is { } plan) foreach (var l in plan.Lines) if (l.Do == PlanAct.Build && l.Where == Macrocraft.Sim.Place.Spot) Ring(new(l.X, l.Y), w.T[l.Make].Radius, new Color("9fd0ff") with { A = .5f });
            if (_p._placing is not { } k) return; if (k == UnitKind.Depot) foreach (var s in w.BaseSites) if (w.CanPlace(k, 0, s)) Ring(s, 1.9f, Colors.White with { A = .55f }); Ring(_p._at, w.T[k].Radius + .15f, _p._fits ? Ui.Good : Ui.Bad, 3);
        }
    }
}
