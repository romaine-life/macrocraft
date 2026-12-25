using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>All build plans in one place, over whatever is on screen. In a fight with a base, also which plan is on which key.</summary>
public partial class PlanScreen : CanvasLayer
{
    static PlanScreen? _open; readonly PlanEditor _edit = new(); readonly VBoxContainer _list = new(); readonly HBoxContainer _keys = new(); bool _was; BattleScreen? _battle; BuildPlan? _now; readonly Scenario? _sc; public Action? Closed;
    PlanScreen(Scenario? s) => _sc = s;
    public static void Open(Scenario? s = null, Action? closed = null) { if (_open != null) return; Main.I.AddChild(_open = new PlanScreen(s ?? (Main.I.Current as BattleScreen)?.Sc) { Closed = closed }); }

    public override void _Ready()
    {
        Layer = 40; ProcessMode = ProcessModeEnum.Always; _was = GetTree().Paused; GetTree().Paused = true; _battle = Main.I.Current as BattleScreen; var back = new ColorRect { Color = Ui.Ink, Theme = Ui.Theme }; AddChild(back.Full()); var pad = new MarginContainer(); foreach (var s in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + s, 60); pad.AddThemeConstantOverride("margin_top", 30); pad.AddThemeConstantOverride("margin_bottom", 30); back.AddChild(pad.Full()); var page = new VBoxContainer(); page.AddThemeConstantOverride("separation", 14); pad.AddChild(page);
        var words = new VBoxContainer().Fill(); words.AddThemeConstantOverride("separation", 0); page.AddChild(new HBoxContainer().With(words.With(Ui.Label("Build plans", 40), Ui.Label("A build plan runs your base while you fight. It never moves your army and never orders overtime. Those are up to you.", 19, Ui.Dim, true)), new IconBtn(Glyph.Close, "Close (Escape)", Shut, 46)));
        if (_sc != null) { var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, 12, 6, Ui.Line)); page.AddChild(p.With(_keys)); _keys.AddThemeConstantOverride("separation", 12); }
        var body = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill }; body.AddThemeConstantOverride("separation", 24); page.AddChild(body); var pad2 = new MarginContainer().Fill(); pad2.AddThemeConstantOverride("margin_right", 14); _list.AddThemeConstantOverride("separation", 6); body.AddChild(new ScrollContainer { CustomMinimumSize = new(380, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(pad2.With(_list.Fill())));
        var right = new PanelContainer().Fill(); right.AddThemeStyleboxOverride("panel", Ui.Box(Ui.Panel, 18, 6, Ui.Line)); body.AddChild(right.With(_edit));
        if (_battle is { Over: false } b && b.World.FullBase) _edit.AskSpot = l => { Shut(); BasePanel.Now?.PickSpot(l.Make, at => { l.Where = Place.Spot; (l.X, l.Y) = (at.X, at.Y); Profile.Save(); BasePanel.Now?.PlansChanged(); }); };
        _edit.Changed += () => { List(); Keys(); }; _edit.Copied += p => { if (_sc != null && _now != null) { var s = Profile.PlansFor(_sc); for (int i = 0; i < 3; i++) if (s[i]?.Name == _now.Name) Profile.SetPlanKey(_sc, i, p); } _now = p; List(); Keys(); }; _edit.Deleted += _ => Choose(Profile.ShippedPlans[0]);
        var on = _sc == null ? null : Profile.PlansFor(_sc).ElementAtOrDefault(Math.Max(0, Profile.PlanOn(_sc))); Choose(on ?? Profile.Plans.FirstOrDefault() ?? Profile.ShippedPlans[0]);
    }
    void Choose(BuildPlan p) { _now = p; _edit.Show(p); List(); Keys(); }

    void List()
    {
        _list.Clear(); void Group(string s) => _list.AddChild(Ui.Label(s, 20, Ui.Accent)); void One(BuildPlan p) => _list.AddChild(Modal.Choice(p.Name, p.Note, () => Choose(p), p.Name == _now?.Name)); Group("Yours");
        _list.AddChild(Modal.Choice("+ New plan", "", () => { var p = new BuildPlan { Name = PlanEditor.FreeName("New plan"), Lines = { new(PlanAct.Train) { Make = UnitKind.Worker, UpTo = 10 } } }; Profile.Plans.Add(p); Profile.Save(); Choose(p); }, false, Ui.Good)); foreach (var p in Profile.Plans) One(p);
        Group("From the game"); foreach (var p in Profile.ShippedPlans) One(p); var foes = Profile.EnemyPlans(); if (foes.Count > 0) { Group("Learned from enemies"); foreach (var p in foes) One(p); }
    }
    void Keys()
    {
        if (_sc == null) return; _keys.Clear(); _keys.AddChild(Ui.Label($"Your keys in {_sc.Title}", 19)); var slots = Profile.PlansFor(_sc);
        for (int i = 0; i < 3; i++) { int k = i; var b = Ui.Btn($"{Game.Keys.Map.Cap("plan" + (i + 1))}   {slots[i]?.Name ?? "empty"}", () => { if (_now == null) return; var p = PlanText.IsArmyOrder(_now.Lines.LastOrDefault()?.Do ?? PlanAct.Train) ? PlanEditor.Copy(_now) : _now; Profile.SetPlanKey(_sc, k, p); if (p != _now) Choose(p); else Keys(); }, 18, "Puts the plan you're looking at on this key"); if (slots[i]?.Name == _now?.Name) b.AddThemeColorOverride("font_color", Ui.Accent); _keys.AddChild(b); }
        _keys.AddChild(Ui.Label("Click a key to put this plan on it.", 17, Ui.Dim));
    }
    public override void _Input(InputEvent e) { if (Modal.Top == null && e is InputEventKey { Pressed: true, Keycode: Key.Escape or Key.F3 }) { GetViewport().SetInputAsHandled(); Shut(); } }
    void Shut() { if (_open != this) return; _open = null; GetTree().Paused = _was; Profile.Save(); BasePanel.Now?.PlansChanged(); Closed?.Invoke(); QueueFree(); }
}
