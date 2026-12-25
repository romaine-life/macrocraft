using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

public partial class Hud : Control
{
    readonly BattleScreen _b; readonly Label _clock = Ui.Label("", 22); readonly Label _sub = Ui.Label("", 16, Ui.Dim); readonly Label _money = Ui.Label("", 24, Ui.Accent); readonly HBoxContainer _keys = new(); readonly VBoxContainer _rules = new(); PanelContainer _rulesPanel = null!;
    readonly CenterContainer _center = new(); PanelContainer? _brief, _menu, _end; Control _replay = null!; HSlider _scrub = null!; bool _scrubbing; readonly List<(PanelContainer P, Label L, Package? Pkg)> _slotUi = new(); string _rulesFor = ""; readonly List<(Label L, Part P, int I)> _ruleLabels = new();

    public Hud(BattleScreen b) { _b = b; }
    public override void _Ready()
    {
        this.Full(); MouseFilter = MouseFilterEnum.Ignore; Theme = Ui.Theme;
        var top = new VBoxContainer { Position = new(20, 14), MouseFilter = MouseFilterEnum.Ignore }; top.AddThemeConstantOverride("separation", 0); var topBox = new PanelContainer { Position = new(12, 10), MouseFilter = MouseFilterEnum.Ignore }; topBox.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel with { A = .88f }, 9, 5)); AddChild(topBox.With(top.With(_clock, _sub, _money))); _money.Visible = _b.Sc.Economy;
        AddChild(new StrengthBar(_b)); AddChild(new Minimap(_b));
        _keys.MouseFilter = MouseFilterEnum.Ignore; AddChild(_keys); _keys.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom); _keys.GrowHorizontal = GrowDirection.Both; _keys.GrowVertical = GrowDirection.Begin; _keys.OffsetBottom = -16; _keys.OffsetTop = -16;
        _rulesPanel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new(380, 0), Visible = false }; _rulesPanel.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel with { A = .9f }, 12, 6)); _rules.AddThemeConstantOverride("separation", 3); _rulesPanel.AddChild(_rules); AddChild(_rulesPanel); _rulesPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight); _rulesPanel.GrowHorizontal = GrowDirection.Begin; _rulesPanel.OffsetTop = 16; _rulesPanel.OffsetRight = -16; _rulesPanel.OffsetLeft = -396;
        BuildReplay(); _center.MouseFilter = MouseFilterEnum.Ignore; AddChild(_center.Full()); BuildBrief(); Refresh();
    }

    void BuildBrief()
    {
        var v = new VBoxContainer { CustomMinimumSize = new(560, 0) }; v.AddThemeConstantOverride("separation", 12);
        v.With(Ui.Label(_b.Sc.Title, 34), Ui.Label(_b.Sc.Brief, 19, null, true));
        // Once a fight has been lost, its hint gives way to what the loss should have taught.
        bool lost = Profile.I.LostTo.Contains(_b.Sc.Id); string tip = lost && _b.Sc.HandsFirst ? _b.Sc.Lesson : _b.Sc.Hint; if (tip != "") v.AddChild(Ui.Label(tip, 17, lost && _b.Sc.HandsFirst ? Ui.Accent : Ui.Dim, true));
        if (_b.Sc.CanEdit) v.AddChild(Ui.Btn("Edit packages and pick your keys (F4)", PackagesScreen.Toggle, 18)); v.AddChild(Ui.Btn("Start (Space)", _b.Begin, 22)); _brief = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ShrinkEnd, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        // To the right, because squads start on the left.
        var m = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore }; m.AddThemeConstantOverride("margin_right", 70); m.AddThemeConstantOverride("margin_top", 90); AddChild(m.Full()); m.AddChild(_brief.With(v));
    }

    void BuildReplay()
    {
        var row = new HBoxContainer { CustomMinimumSize = new(900, 0) }; _scrub = new HSlider { MinValue = 0, Step = 1, SizeFlagsVertical = SizeFlags.ShrinkCenter, FocusMode = FocusModeEnum.None }.Fill();
        _scrub.DragStarted += () => _scrubbing = true; _scrub.DragEnded += _ => _scrubbing = false; _scrub.ValueChanged += v => { if ((int)v != _b.ReplayAt) _b.Seek((int)v); };
        row.With(Ui.Btn("Play / pause", () => _b.Paused = !_b.Paused), Ui.Btn("Where it turned", () => { _b.Seek(Math.Max(0, _b.Rec.TurningPoint() - 20)); _b.Paused = false; }), _scrub, Ui.Btn("½×", () => _b.SetSpeed(.5f)), Ui.Btn("1×", () => _b.SetSpeed(1)), Ui.Btn("Retry", _b.Retry), Ui.Btn("Leave", Main.I.ShowMenu));
        var p = new PanelContainer { Visible = false }; AddChild(p.With(row)); p.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom); p.GrowHorizontal = GrowDirection.Both; p.GrowVertical = GrowDirection.Begin; p.OffsetBottom = -16; _replay = p;
    }

    public void Refresh()
    {
        if (_brief != null) _brief.Visible = !_b.Started; _replay.Visible = _b.Replaying; _keys.Visible = !_b.Replaying; if (_b.Replaying) { if (_end != null) _end.Visible = false; _scrub.MaxValue = _b.Rec.Frames.Count - 1; }
        _keys.Clear(); _slotUi.Clear(); string[] k = ["Q", "W", "E", "R"];
        for (int i = 0; i < 4; i++) if (_b.Slots[i] is { } p) Slot(k[i], p.Name, p, i); else if (_b.Sc.CanEdit && !_b.Started) { var add = Ui.Btn($"{k[i]}   Choose a package", PackagesScreen.Toggle, 16); add.CustomMinimumSize = new(150, 0); _keys.AddChild(add); } if (_b.Slots.Any(p => p != null)) Slot("T", "Manual", null, -1);
    }
    void Slot(string key, string name, Package? p, int slot)
    {
        var l = Ui.Label("", 15, Ui.Dim); var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; v.AddThemeConstantOverride("separation", 0);
        h.With(Ui.Label(key, 28, Ui.Accent), v.With(Ui.Label(name, 18), l)); var box = new PanelContainer { CustomMinimumSize = new(150, 0), TooltipText = p?.Note ?? "Your units do only what you tell them." }; box.AddChild(h);
        box.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) _b.UsePackage(slot); }; _keys.AddChild(box); _slotUi.Add((box, l, p));
    }

    public void Tick(float dt)
    {
        var f = _b.Now; float t = f.Tick * World.Dt; _clock.Text = $"{_b.Sc.Title}   {(int)t / 60}:{(int)t % 60:00}"; _sub.Text = _b.Replaying ? "Replay" : _b.Paused ? "Paused" : _b.Sc.SurviveFor > 0 ? $"Hold out for {Math.Max(0, _b.Sc.SurviveFor - t):0} more seconds" : ""; _sub.Visible = _sub.Text != ""; if (_b.Sc.Economy) _money.Text = $"{f.Minerals:0} minerals   {f.Units.Count(u => u.Kind == UnitKind.Worker)} workers";
        if (_b.Replaying && !_scrubbing) _scrub.SetValueNoSignal(_b.ReplayAt);
        var sel = f.Units.Where(u => _b.Sel.Contains(u.Id)).ToList();
        foreach (var (p, l, pkg) in _slotUi)
        {
            int n = sel.Count(u => u.Team == 0 && u.Package == pkg), all = f.Units.Count(u => u.Team == 0 && u.Kind.IsSoldier() && u.Package == pkg); l.Text = all == 0 ? "nobody" : all == 1 ? "1 unit" : $"{all} units";
            p.AddThemeStyleboxOverride("panel", Ui.Box(n > 0 ? new("4a3a22") : Ui.Panel with { A = .9f }, 10, 5, n > 0 ? Ui.Accent : Ui.Line, n > 0 ? 2 : 1));
        }
        ShowRules(sel);
    }

    void ShowRules(List<UnitFrame> sel)
    {
        // One unit's rules can be shown at a time, so use the first selected that has a package. Enemy rules only show in a replay.
        var u = sel.FirstOrDefault(x => x.Package != null && (x.Team == 0 || _b.Replaying)); bool show = u.Package != null && _b.Started && !WhyPanel.Showing; _rulesPanel.Visible = show; if (!show) return;
        string id = u.Package!.Name + u.Package.GetHashCode();
        if (id != _rulesFor)
        {
            _rulesFor = id; _rules.Clear(); _ruleLabels.Clear(); _rules.AddChild(Ui.Label(u.Package.Name, 20, Ui.Accent));
            foreach (var part in Enum.GetValues<Part>())
            {
                if (u.Package[part].Count == 0) continue; _rules.AddChild(Ui.Label(part switch { Part.Attack => "When told to attack", Part.LeftAlone => "When left alone", _ => "Reflexes, always" }, 14, Ui.Dim));
                for (int i = 0; i < u.Package[part].Count; i++) { var l = Ui.Label(RuleText.Describe(u.Package[part][i]), 15, null, true); l.CustomMinimumSize = new(350, 0); _rules.AddChild(l); _ruleLabels.Add((l, part, i)); }
            }
        }
        foreach (var (l, p, i) in _ruleLabels) { bool on = u.Part == p && u.Rule >= 0 && (u.Rule == i || u.Aim == i); l.AddThemeColorOverride("font_color", on ? Colors.White : new("9a8f7e")); l.AddThemeStyleboxOverride("normal", Ui.Box(on ? new("7a6326") : Colors.Transparent, 4, 3)); }
    }

    public void ShowEnd(bool won)
    {
        var v = new VBoxContainer { CustomMinimumSize = new(520, 0) }; v.AddThemeConstantOverride("separation", 10); int left = _b.World.Units.Count(u => u.Team == 0);
        v.With(Ui.Label(won ? "Won" : "Lost", 40, won ? Ui.Good : Ui.Bad), Ui.Label(won ? $"{left} of yours still standing after {_b.World.Time:0} seconds." : "Same enemy next time. Use what you learned.", 19, null, true)); if (!won && _b.Sc.Lesson != "") v.AddChild(Ui.Label(_b.Sc.Lesson, 18, Ui.Dim, true));
        var all = Campaign.All.ToList(); int at = all.FindIndex(s => s.Id == _b.Sc.Id); var row = new HBoxContainer();
        if (won && at >= 0 && at + 1 < all.Count) row.AddChild(Ui.Btn("Next fight", () => Main.I.Fight(all[at + 1]), 20)); row.AddChild(Ui.Btn("Retry (Enter)", _b.Retry, 20)); if (_b.Handed) v.AddChild(Ui.Label($"New package: {_b.Sc.Given[0].Name}", 24, Ui.Accent)); row.AddChild(Ui.Btn(won ? "Watch replay" : "See where it turned", () => _b.StartReplay(won ? 0 : Math.Max(0, _b.Rec.TurningPoint() - 20)), 20)); row.AddChild(Ui.Btn("Open in lab", () => Main.I.Show(LabScreen.FromBattle(_b)), 20)); row.AddChild(Ui.Btn("Leave", Main.I.ShowMenu, 20));
        v.AddChild(row); _end = new PanelContainer(); _center.AddChild(_end.With(v));
    }

    public void ToggleMenu()
    {
        if (_menu != null) { _menu.QueueFree(); _menu = null; _b.Paused = false; return; }
        if (_b.Over && !_b.Replaying) return; var v = new VBoxContainer { CustomMinimumSize = new(300, 0) }; v.With(Ui.Label("Paused", 28), Ui.Btn("Carry on", ToggleMenu), Ui.Btn("Start over (F5)", _b.Retry), Ui.Btn("Packages (F4)", PackagesScreen.Toggle), Ui.Btn("Tuning (F10)", TuningPanel.Toggle), Ui.Btn("Open in lab", () => Main.I.Show(LabScreen.FromBattle(_b))), Ui.Btn("Controls (F1)", () => Main.I.OpenSheet(Sheet.Controls())), Ui.Btn("Settings", () => Main.I.OpenSheet(Sheet.Settings())), Ui.Btn("Leave", Main.I.ShowMenu)); _menu = new PanelContainer(); _center.AddChild(_menu.With(v));
    }
}

/// <summary>A tug-of-war bar: how much fighting strength is left on each side.</summary>
public partial class StrengthBar : Control
{
    readonly BattleScreen _b; public StrengthBar(BattleScreen b) { _b = b; MouseFilter = MouseFilterEnum.Ignore; SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop); OffsetLeft = -210; OffsetRight = 210; OffsetTop = 20; OffsetBottom = 34; }
    public override void _Process(double d) => QueueRedraw();
    public override void _Draw()
    {
        float a = _b.Now.Strength0, b = _b.Now.Strength1, s = a + b <= 0 ? .5f : a / (a + b); DrawRect(new(-2, -2, Size.X + 4, Size.Y + 4), new(0, 0, 0, .6f)); DrawRect(new(0, 0, Size.X * s, Size.Y), Ui.Mine); DrawRect(new(Size.X * s, 0, Size.X * (1 - s), Size.Y), Ui.Theirs); DrawRect(new(Size.X / 2 - 1, -4, 2, Size.Y + 8), Colors.White);
    }
}

public partial class Minimap : Control
{
    readonly BattleScreen _b; float _k; bool _held; public Minimap(BattleScreen b) { _b = b; _k = Math.Min(250 / b.Sc.Width, 170 / b.Sc.Height); SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft); OffsetLeft = 16; OffsetRight = 16 + b.Sc.Width * _k; OffsetBottom = -16; OffsetTop = -16 - b.Sc.Height * _k; }
    public override void _Process(double d) => QueueRedraw();
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { _held = b.Pressed; if (_held) _b.View.Focus = b.Position / _k; AcceptEvent(); } else if (e is InputEventMouseMotion m && _held) _b.View.Focus = m.Position / _k;
    }
    public override void _Draw()
    {
        DrawRect(new(-3, -3, Size.X + 6, Size.Y + 6), new(0, 0, 0, .7f)); DrawRect(new(Vector2.Zero, Size), new("5d6349")); foreach (var w in _b.Sc.Walls) DrawRect(new(w.X * _k, w.Y * _k, w.W * _k, w.H * _k), new("37352f"));
        var f = _b.Now; for (int i = 0; i < f.Units.Length; i++) if (f.Seen[i] || _b.Replaying) { var u = f.Units[i]; float s = Math.Max(4, u.Radius * _k * 2); DrawRect(new(u.Pos.X * _k - s / 2, u.Pos.Y * _k - s / 2, s, s), u.Team == 0 ? new("9fd0ff") : new("ff8a66")); }
        var v = GetViewport().GetVisibleRect().Size; var pts = new[] { Vector2.Zero, new(v.X, 0), v, new(0, v.Y), Vector2.Zero }.Select(p => { var g = _b.View.Ground(p); return new Vector2(Math.Clamp(g.X * _k, 0, Size.X), Math.Clamp(g.Y * _k, 0, Size.Y)); }).ToArray(); DrawPolyline(pts, Colors.White, 1.2f);
        if (_b.Alert is { } a) DrawArc(new(a.X * _k, a.Y * _k), 5 + Time.GetTicksMsec() / 60 % 7, 0, MathF.Tau, 20, Ui.Bad, 2);
    }
}
