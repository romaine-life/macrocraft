using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// Before the first try: what the fight is about, and how to start. After a loss the advice from it stands here in amber.
/// A retry starts at once, so then only the advice shows, small, for as long as it takes to read, and again whenever the fight is paused.
/// </summary>
public partial class BriefPanel : MarginContainer
{
    readonly BattleScreen _b; readonly PanelContainer _full = new(), _small = new(); readonly string _tip; readonly bool _advice; float _left;
    public BriefPanel(BattleScreen b)
    {
        _b = b; string lesson = Profile.Advice(b.Sc); _advice = lesson != ""; _tip = Keys.Map.InWords(_advice ? lesson : b.Sc.Hint);
        // Slow readers get about twelve letters a second, and time to look up first.
        _left = b.Again && _tip != "" && !Profile.I.Won.Contains(b.Sc.Id) ? 5 + _tip.Length / 12f : 0;
    }

    public override void _Ready()
    {
        // To the right, because squads start on the left.
        this.Full(); MouseFilter = MouseFilterEnum.Ignore; AddThemeConstantOverride("margin_right", (int)Grid.Edge); AddThemeConstantOverride("margin_top", _b.Waves.Any && _b.World.GoalText() != "" ? 120 : 90); /* Clear of the lines under the balance bar. */ foreach (var p in new[] { _full, _small }) { p.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; p.SizeFlagsVertical = SizeFlags.ShrinkBegin; AddChild(p); }
        var v = Column(12); v.With(Ui.Label(_b.Sc.Title, 34), Ui.Label(Keys.Map.InWords(_b.Sc.Brief), 19, null, true)); if (_advice) v.AddChild(Advice(19)); else if (_tip != "") v.AddChild(Ui.Label(_tip, 17, Ui.Dim, true)); if (Profile.NewKeys(_b.Sc) is { } keys) v.AddChild(Ui.Label(keys, 19, null, true));
        // What the fight is about may lie outside the picture, so the whole ground is shown small. Once you have been here you know where they come from.
        if (_b.Sc.HasObjective) v.AddChild(new MapPicture(_b.Sc) { CustomMinimumSize = new(0, 190), Them = Profile.Knows(_b.Sc) });
        var squads = BriefSquads.Any(_b) ? new BriefSquads(_b) : null; if (squads != null) v.AddChild(squads);
        if (_b.Sc.CanEdit) v.AddChild(Ui.Btn("Edit packages and pick your keys (F4)", PackagesScreen.Toggle, 18)); v.AddChild(squads != null ? new BriefStart(squads, _b.Begin) : MenuParts.GoSmall("Start", _b.Begin, "Space", null, 50)); _full.AddChild(v);
        var s = Column(4); s.AddChild(_advice ? Advice(21) : Ui.Label(_tip, 19, null, true)); _small.AddChild(s); _small.MouseFilter = s.MouseFilter = MouseFilterEnum.Ignore; Tick(0);
        static VBoxContainer Column(int gap) { var c = new VBoxContainer { CustomMinimumSize = new(560, 0) }; c.AddThemeConstantOverride("separation", gap); return c; }
    }
    Control Advice(int size)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; row.AddThemeConstantOverride("separation", 14); return row.With(new ColorRect { Color = Ui.Accent, CustomMinimumSize = new(4, 0), MouseFilter = MouseFilterEnum.Ignore }, Ui.Label(_tip, size, Ui.Accent, true).Fill());
    }

    public void Tick(float dt)
    {
        if (_b.Started && !_b.Paused) _left -= dt; bool live = _b.Started && !_b.Over && !_b.Replaying, paused = _b.Paused && _tip != "" && _b.TookOverAt == null && !WhyPanel.Showing;
        _full.Visible = !_b.Started; _small.Visible = live && (_left > 0 || paused); _small.Modulate = new(1, 1, 1, paused ? 1 : Math.Clamp(_left / .6f, 0, 1));
    }
}
