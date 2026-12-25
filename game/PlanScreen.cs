using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>All build plans in one place, over whatever is on screen. In a fight with a base, also which plan is on which key.</summary>
public partial class PlanScreen : CanvasLayer
{
    static PlanScreen? _open; readonly PlanEditor _edit = new(); readonly VBoxContainer _list = new(); readonly HBoxContainer _keys = new(); Button _go = null!; bool _was; BattleScreen? _battle; BuildPlan? _now; readonly Scenario? _sc; public Action? Closed;
    PlanScreen(Scenario? s) => _sc = s;
    public static void Open(Scenario? s = null, Action? closed = null) { if (_open != null) return; PageTurn.Keep(); Main.I.AddChild(_open = new PlanScreen(s ?? (Main.I.Current as BattleScreen)?.Sc) { Closed = closed }); }

    public override void _Ready()
    {
        Layer = 40; ProcessMode = ProcessModeEnum.Always; _was = GetTree().Paused; GetTree().Paused = true; _battle = Main.I.Current as BattleScreen; var back = new Control { Theme = Ui.Theme }; AddChild(new Page(back)); var page = new Control(); back.AddChild(page.Middle()); page.AddChild(new PageBack().Full());
        BasePages.Bar(page, "Build plans", "A build plan runs your base while you fight.", "It never moves your army and never orders overtime. Those are up to you.", ("Packages", "", () => { Shut(); PackagesScreen.Toggle(); }, "How your squads fight."), ("Close", "Esc", Shut, ""));
        const float top = MenuScreen.Top, foot = 24, strip = 96; float tall = MenuScreen.Tall - top - foot - strip - 16; var left = new PanelContainer(); left.AddThemeStyleboxOverride("panel", Skin.Plate(14)); page.AddChild(left.At(BasePages.X(0), top, BasePages.Across(3), tall));
        var gap = new MarginContainer().Fill(); gap.AddThemeConstantOverride("margin_right", 10); _list.AddThemeConstantOverride("separation", 6); left.AddChild(new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }.With(gap.With(_list.Fill())));
        var right = new PanelContainer(); right.AddThemeStyleboxOverride("panel", Skin.Plate(20)); page.AddChild(right.At(BasePages.X(3), top, BasePages.Across(9), tall).With(_edit));
        // Along the bottom: what is on the keys, and the one thing to do next.
        var low = new PanelContainer(); low.AddThemeStyleboxOverride("panel", Skin.Plate(12)); page.AddChild(low.At(BasePages.X(0), top + tall + 16, BasePages.Across(12), strip)); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 24); _keys.AddThemeConstantOverride("separation", 10); _go = MenuParts.Go(Use, BasePages.Across(3) - 12, 0, () => (Settled ? "Done" : "Use this plan", Settled ? "Esc" : "Enter", true, 0)); _go.SetMeta("says", "Use this plan"); low.AddChild(row.With(_keys.Fill(), _go));
        if (_battle is { Over: false } b && b.World.FullBase) _edit.AskSpot = l => { Shut(); BasePanel.Now?.PickSpot(l.Make, at => { l.Where = Place.Spot; (l.X, l.Y) = (at.X, at.Y); Profile.Save(); BasePanel.Now?.PlansChanged(); }); };
        _edit.Changed += () => { List(); Keys(); }; _edit.Copied += p => { if (_sc != null && _now != null) { var s = Profile.PlansFor(_sc); for (int i = 0; i < 3; i++) if (s[i]?.Name == _now.Name) Profile.SetPlanKey(_sc, i, p); } _now = p; List(); Keys(); }; _edit.Deleted += _ => Choose(Profile.ShippedPlans[0]);
        var on = _sc == null ? null : Profile.PlansFor(_sc).ElementAtOrDefault(Math.Max(0, Profile.PlanOn(_sc))); Choose(on ?? Profile.Plans.FirstOrDefault() ?? Profile.ShippedPlans[0]);
    }
    void Choose(BuildPlan p) { _now = p; _edit.Show(p); List(); Keys(); }

    void List()
    {
        _list.Clear(); const float side = 14 * 2 + 10 + 10; float wide = BasePages.Across(3) - side; void Group(string t) { if (_list.GetChildCount() > 0) _list.AddChild(new Control { CustomMinimumSize = new(0, 8) }); _list.AddChild(Skin.Cap(t)); } void One(BuildPlan p) => _list.AddChild(BasePages.Choice(p.Name, p.Note, () => Choose(p), p.Name == _now?.Name, wide, OnKey(p) is >= 0 and var k ? Game.Keys.Map.Cap("plan" + (k + 1)) : "")); Group("Yours");
        _list.AddChild(BasePages.Choice("+ New plan", "", () => { var p = new BuildPlan { Name = PlanEditor.FreeName("New plan"), Lines = { new(PlanAct.Train) { Make = UnitKind.Worker, UpTo = 10 } } }; Profile.Plans.Add(p); Profile.Save(); Choose(p); }, false, wide, "", Ui.Good)); foreach (var p in Profile.Plans) One(p);
        Group("From the game"); foreach (var p in Profile.ShippedPlans) One(p); var foes = Profile.EnemyPlans(); if (foes.Count > 0) { Group("Learned from enemies"); foreach (var p in foes) One(p); }
    }
    int OnKey(BuildPlan p) => _sc == null ? -1 : Array.FindIndex(Profile.PlansFor(_sc), x => x?.Name == p.Name);
    /// <summary>The plan that runs the base now, or will when the fight starts.</summary>
    string? Running => _sc == null ? null : BasePanel.Now is { } live && _battle != null ? live.Using?.Name : Profile.PlanOn(_sc) is >= 0 and var i ? Profile.PlansFor(_sc)[i]?.Name : null;
    /// <summary>Nothing left to do here: the plan being read is the one in charge, or there is no base to run.</summary>
    bool Settled => _sc == null || _now == null || _now.Name == Running;

    /// <summary>Puts the plan being read in charge of the base. One that is on no key yet takes the key of the plan it replaces.</summary>
    void Use()
    {
        if (Settled) { Shut(); return; } var p = Mine(_now!); int k = OnKey(p); if (k < 0) { k = Math.Max(0, Running is { } r ? Array.FindIndex(Profile.PlansFor(_sc!), x => x?.Name == r) : 0); Profile.SetPlanKey(_sc!, k, p); }
        if (_battle == null) Profile.SetPlanOn(_sc!, k); Shut(); if (_battle != null && BasePanel.Now is { } live) { if (live.Using?.Name == p.Name) live.Say($"The plan \"{p.Name}\" runs your base now."); else live.Use(k); }
    }
    /// <summary>An enemy's plan would move the army, so a copy without those lines is what goes on a key.</summary>
    static BuildPlan Mine(BuildPlan p) => PlanText.IsArmyOrder(p.Lines.LastOrDefault()?.Do ?? PlanAct.Train) ? PlanEditor.Copy(p) : p;

    void Keys()
    {
        _go?.QueueRedraw(); if (_sc == null) return; _keys.Clear(); var words = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }; words.AddThemeConstantOverride("separation", 0); words.CustomMinimumSize = new(210, 0); _keys.AddChild(words.With(MenuParts.Small("On your keys", MenuParts.Steel), Ui.Label("Click one to put this plan there.", 17, Ui.Dim, true))); var slots = Profile.PlansFor(_sc);
        for (int i = 0; i < 3; i++)
        {
            int k = i; bool on = slots[i]?.Name == _now?.Name, runs = slots[i]?.Name == Running && Running != null; var b = BasePages.Choice(slots[i]?.Name ?? "Empty", runs ? "Runs your base" : "", () => { if (_now == null) return; var p = Mine(_now); Profile.SetPlanKey(_sc, k, p); if (p != _now) Choose(p); else { List(); Keys(); } }, on, 262, Game.Keys.Map.Cap("plan" + (i + 1))); b.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; b.TooltipText = "Puts the plan you're looking at on this key"; _keys.AddChild(b);
        }
    }
    public override void _Input(InputEvent e) { if (!KeyWalk.Twice && Modal.Top == null && e is InputEventKey { Pressed: true, Echo: false } k && GetViewport() is var v) { if (k.Keycode == Key.Escape || k.Keycode == Key.F3) { v.SetInputAsHandled(); Shut(); } else if (k.Keycode is Key.Enter or Key.KpEnter && KeyWalk.At == null && v.GuiGetFocusOwner() is not LineEdit) { v.SetInputAsHandled(); Use(); } } }
    void Shut() { if (_open != this) return; PageTurn.Keep(); _open = null; GetTree().Paused = _was; Profile.Save(); BasePanel.Now?.PlansChanged(); Closed?.Invoke(); QueueFree(); }
}
