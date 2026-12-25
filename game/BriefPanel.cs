using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// Before the first try: what the fight is about, and how to start. After a loss the advice from it stands here in amber.
/// A retry starts at once, so then only the advice shows, small, for as long as it takes to read. Whenever the fight is paused, all the words are back.
/// </summary>
public partial class BriefPanel : MarginContainer
{
    readonly BattleScreen _b; readonly PanelContainer _full = new(), _held = new(), _small = new(); string _tip = ""; bool _advice, _waits; float _left; Package?[]? _dealt;
    public BriefPanel(BattleScreen b) { _b = b; _waits = LateAdvice.For(b.Sc); }

    public override void _Ready()
    {
        // To the right, because squads start on the left.
        this.Full(); MouseFilter = MouseFilterEnum.Ignore; AddThemeConstantOverride("margin_right", (int)Grid.Edge); AddThemeConstantOverride("margin_top", _b.Waves.Any && _b.World.GoalText() != "" ? 120 : 90); /* Clear of the lines under the balance bar. */
        foreach (var p in new[] { _full, _held, _small }) { p.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; p.SizeFlagsVertical = SizeFlags.ShrinkBegin; AddChild(p); } _held.MouseFilter = _small.MouseFilter = MouseFilterEnum.Ignore; Fill(); if (_b.Again && !_waits) Read(); Tick(0);
    }

    void Fill()
    {
        string lesson = Profile.Advice(_b.Sc); _advice = lesson != ""; _dealt = _b.Slots; /* What a result said has the player's own numbers in it already, what was written for the fight has not. */ string tip = _advice ? lesson : _b.Sc.Hint; if (!_advice || tip == _b.Sc.Lesson) tip = new Recording { Names = _b.Numbers.Names(_b.World, _b.Groups) }.Named(tip); _tip = Keys.Map.InWords(Profile.Spelled(_b.Sc, tip)); foreach (var p in new[] { _full, _held, _small }) p.Clear();
        var v = Column(12); v.AddChild(Ui.Label(_b.Sc.Title, 34)); Words(v); if (Profile.NewKeys(_b.Sc) is { } keys) v.AddChild(Ui.Label(keys, 19, null, true));
        // What the fight is about may lie outside the picture, so the whole ground is shown small. Once you have been here you know where they come from. Below a word about the keys it is smaller still, or whoever commands the enemy would have no room to introduce themselves.
        if (_b.Sc.HasObjective) v.AddChild(new MapPicture(_b.Sc) { CustomMinimumSize = new(0, Profile.NewKeys(_b.Sc) == null ? 178 : 104), Them = Profile.Knows(_b.Sc) });
        var squads = BriefSquads.Any(_b) ? new BriefSquads(_b) : null; if (squads != null) v.AddChild(squads);
        if (_b.Sc.CanEdit) v.AddChild(Ui.Btn("Edit packages and pick your keys (F4)", PackagesScreen.Toggle, 18)); v.AddChild(squads != null ? new BriefStart(squads, _b.Begin) : MenuParts.GoSmall("Start", _b.Begin, "Space", null, 50)); _full.AddChild(v);
        var h = Column(12); Words(h); _held.AddChild(h); var s = Column(4); s.AddChild(_advice ? Advice(21) : Ui.Label(_tip, 19, null, true)); _small.AddChild(s); h.MouseFilter = s.MouseFilter = MouseFilterEnum.Ignore;
        static VBoxContainer Column(int gap) { var c = new VBoxContainer { CustomMinimumSize = new(560, 0) }; c.AddThemeConstantOverride("separation", gap); return c; }
        void Words(VBoxContainer v) { if (_b.Sc.Brief != "") v.AddChild(Ui.Label(Keys.Map.InWords(Profile.Spelled(_b.Sc, _b.Sc.Brief)), 19, null, true)); if (_advice) v.AddChild(Advice(19)); else if (_tip != "") v.AddChild(Ui.Label(_tip, 17, Ui.Dim, true)); }
    }
    Control Advice(int size)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; row.AddThemeConstantOverride("separation", 14); return row.With(new ColorRect { Color = Ui.Accent, CustomMinimumSize = new(4, 0), MouseFilter = MouseFilterEnum.Ignore }, Ui.Label(_tip, size, Ui.Accent, true).Fill());
    }
    /// <summary>Where the words that come back in a pause begin, or the far edge of the screen without any.</summary>
    public float HeldFrom => _held.Visible ? _held.GlobalPosition.X : Size.X;
    /// <summary>Leaves the tip up beside the running fight. Slow readers get about twelve letters a second, and time to look up first. Whoever has just won this fight knows how.</summary>
    void Read() => _left = _tip == "" || Profile.Beaten(_b.Sc) ? 0 : 5 + _tip.Length / 12f;

    /// <summary>A panel has closed, and in Settings the player can change the keys these words name.</summary>
    public override void _Notification(int what) { if (what == NotificationUnpaused && IsNodeReady()) Fill(); }

    public void Tick(float dt)
    {
        if (_waits && !LateAdvice.For(_b.Sc)) { _waits = false; Fill(); if (_b.Again) Read(); }
        // The words name keys, and a right-click on the small tile changes what is on them.
        if (!ReferenceEquals(_dealt, _b.Slots)) Fill();
        if (_b.Started && !_b.Paused) _left -= dt; bool live = _b.Started && !_b.Over && !_b.Replaying, paused = _b.Paused && _b.TookOverAt == null && !WhyPanel.Showing && _b.Sc.Brief + _tip != "";
        _full.Visible = !_b.Started; _held.Visible = live && paused; _small.Visible = live && !_b.Paused && _left > 0; _small.Modulate = new(1, 1, 1, Math.Clamp(_left / .6f, 0, 1));
    }
}
