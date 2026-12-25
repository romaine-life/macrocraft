using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Puts the pieces of the battle display together. Each piece draws itself.</summary>
public partial class Hud : Control
{
    readonly BattleScreen _b; readonly CenterContainer _center = new(); PanelContainer? _brief, _menu; Control? _end; readonly Portraits _faces = new(); Label _say = null!; float _sayFor;
    SelectionPanel _sel = null!; CommandCard _card = null!; SquadTabs _tabs = null!; RulePanel _rules = null!; ReplayBar _replay = null!; ReplayActions _act = null!;
    public Hud(BattleScreen b) { _b = b; }
    public static string Clock(float t) => $"{(int)t / 60}:{(int)t % 60:00}";

    public override void _Ready()
    {
        this.Full(); MouseFilter = MouseFilterEnum.Ignore; Theme = Ui.Theme; AddChild(_faces);
        this.With(new TopBar(_b), _tabs = new(_b), _sel = new(_b, _faces), _card = new(_b), _rules = new(_b), new Minimap(_b), _replay = new(_b), _act = new(_b));
        _say = Ui.Label("", 20); AddChild(_say); _say.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom); _say.GrowHorizontal = GrowDirection.Both; _say.OffsetTop = -330; _say.OffsetBottom = -300; _say.HorizontalAlignment = HorizontalAlignment.Center; _say.AddThemeColorOverride("font_shadow_color", new(0, 0, 0, .9f)); _say.AddThemeConstantOverride("shadow_outline_size", 6); _say.Modulate = Colors.Transparent;
        _center.MouseFilter = MouseFilterEnum.Ignore; AddChild(_center.Full()); BuildBrief(); Refresh();
    }

    void BuildBrief()
    {
        var v = new VBoxContainer { CustomMinimumSize = new(560, 0) }; v.AddThemeConstantOverride("separation", 12);
        v.With(Ui.Label(_b.Sc.Title, 34), Ui.Label(_b.Sc.Brief, 19, null, true));
        // Once a fight has been lost, its hint gives way to what the loss should have taught.
        bool lost = Profile.I.LostTo.Contains(_b.Sc.Id); string tip = lost && _b.Sc.HandsFirst ? _b.Sc.Lesson : _b.Sc.Hint; if (tip != "") v.AddChild(Ui.Label(tip, 17, lost && _b.Sc.HandsFirst ? Ui.Accent : Ui.Dim, true));
        if (_b.Sc.CanEdit) v.AddChild(Ui.Btn("Edit packages and pick your keys (F4)", PackagesScreen.Toggle, 18)); v.AddChild(Ui.Btn("Start (Space)", _b.Begin, 22)); _brief = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ShrinkEnd, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        // To the right, because squads start on the left.
        var m = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore }; m.AddThemeConstantOverride("margin_right", (int)Grid.Edge); m.AddThemeConstantOverride("margin_top", 90); AddChild(m.Full()); m.AddChild(_brief.With(v));
    }

    public void Refresh()
    {
        if (_brief != null) _brief.Visible = !_b.Started; _replay.Visible = _act.Visible = _b.Replaying; _card.Visible = _sel.Visible = !_b.Replaying && !_b.Over; _tabs.Visible = _b.Replaying || !_b.Over;
        if (_end != null && (_b.Replaying || !_b.Over)) { _end.QueueFree(); _end = null; }
    }

    /// <summary>A short line over the squads, for things that need saying once.</summary>
    public void Say(string s, float secs = 2.2f) { _say.Text = s; _sayFor = secs; }

    public void Tick(float dt)
    {
        _sayFor -= dt; _say.Modulate = new(1, 1, 1, Math.Clamp(_sayFor / .4f, 0, 1)); if (_b.Replaying) _replay.Tick(); _rules.Tick(dt);
    }

    public void ShowEnd(bool won)
    {
        Refresh(); if (_b.Sc.FullBase) { _center.AddChild(_end = SkirmishScreen.End(_b, won)); return; }
        // In place of the squads and orders, so the last clash stays in view above it.
        var m = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore }; m.AddThemeConstantOverride("margin_bottom", (int)Grid.Edge); AddChild(m.Full()); m.AddChild(new EndPanel(_b, won) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter, SizeFlagsVertical = SizeFlags.ShrinkEnd }); _end = m;
    }

    /// <summary>Where the result starts, or the squads if there is none.</summary>
    public float EndTop => _end is MarginContainer m && m.GetChildCount() > 0 && m.GetChild(0) is Control { Size.Y: > 0 } p ? p.GetGlobalRect().Position.Y : Size.Y - Grid.Edge - Grid.Tall - Grid.TabTall;

    public bool MenuUp => _menu != null; bool _wasPaused;
    /// <summary>Opening the menu stops the fight or the replay. Closing it goes back to how things were, paused or not.</summary>
    public void ToggleMenu()
    {
        if (_menu != null) { _menu.QueueFree(); _menu = null; _b.Paused = _wasPaused; return; }
        if (_b.Over && !_b.Replaying) return; _wasPaused = _b.Paused; _b.Paused = true; var v = new VBoxContainer { CustomMinimumSize = new(300, 0) }; v.With(Ui.Label("Paused", 28), Ui.Btn("Carry on", ToggleMenu), Ui.Btn($"Start over ({Keys.Map.Cap("restart")})", _b.Retry), Ui.Btn("Packages (F4)", PackagesScreen.Toggle), Ui.Btn("Tuning (F10)", TuningPanel.Toggle), Ui.Btn("Open in lab", () => Main.I.Show(LabScreen.FromBattle(_b))), Ui.Btn("Controls (F1)", () => Main.I.OpenSheet(Sheet.Controls())), Ui.Btn("Settings", () => Main.I.OpenSheet(Sheet.Settings())), Ui.Btn("Leave", Main.I.ShowMenu)); _menu = new PanelContainer(); _center.AddChild(_menu.With(v));
    }
}

/// <summary>Along the top: which fight and how long, the balance of strength, and money if there is a base.</summary>
public partial class TopBar : Drawn
{
    public TopBar(BattleScreen b) : base(b) { SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); OffsetBottom = 60; MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw()
    {
        var f = B.Now; float t = B.ClockTick * World.Dt, e = Grid.Edge; string sub = B.Replaying ? "Replay" : B.Paused ? $"Paused. Orders still work. {Keys.Map.Cap("pause")} to go on" : B.TookOverAt != null ? "Practice" : B.Sc.SurviveFor > 0 ? $"Hold out for {Math.Max(0, B.Sc.SurviveFor - t):0} more seconds" : "";
        float a = Wide(B.Sc.Title, 20), s = sub == "" ? 0 : Wide(sub, 16) + 22; Back(new(e, 10, a + 96 + s, 38)); Text(new(e + 14, 36), Clock(t), 20, Colors.White); Text(new(e + 76, 36), B.Sc.Title, 20, Ui.Text); if (sub != "") Text(new(e + 98 + a, 35), sub, 16, B.Paused && !B.Replaying ? Ui.Accent : Ui.Dim);
        static string Clock(float t) => Hud.Clock(t);
        // The tug of war: how much fighting strength is left on each side, with heads counted at the ends.
        float w = 420, x = Size.X / 2 - w / 2, sum = f.Strength0 + f.Strength1, k = sum <= 0 ? .5f : f.Strength0 / sum; Back(new(x - 48, 10, w + 96, 38)); DrawRect(new(x, 24, w * k, 10), Ui.Mine); DrawRect(new(x + w * k, 24, w * (1 - k), 10), Ui.Theirs); DrawRect(new(x + w / 2 - .5f, 19, 1.5f, 20), Colors.White);
        int us = 0, them = 0; for (int i = 0; i < f.Units.Length; i++) if (f.Units[i].Kind.IsSoldier()) { if (f.Units[i].Team == 0) us++; else them++; } Text(new(x - 12, 36), us.ToString(), 19, new("8fc4ff"), -1, HorizontalAlignment.Right); Text(new(x + w + 12, 36), them.ToString(), 19, new("ff9d7c"));
        if (B.Sc.Economy) { string m = BasePanel.Summary(B); float mw = Wide(m, 20); Back(new(Size.X - e - mw - 28, 10, mw + 28, 38)); Text(new(Size.X - e - 14, 36), m, 20, Ui.Accent, -1, HorizontalAlignment.Right); }
    }
}
