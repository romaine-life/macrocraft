using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// The field guide: a page for every unit, one for who beats whom, one for captains and one for the ground. It opens over whatever is on screen,
/// stops it, and closes back to it. It is laid out on the main menu's twelve columns: pages on the left, the picture in the middle, words on the right, choices along the bottom.
/// </summary>
public partial class GuideScreen : CanvasLayer
{
    public const float Wide = MenuScreen.Wide, Tall = MenuScreen.Tall, Bar = MenuScreen.Bar, Top = MenuScreen.Top, Base = MenuScreen.Base, High = MenuScreen.BodyTall;
    public static float X(int col) => MenuScreen.Edge + col * (MenuScreen.Cell + MenuScreen.Gap); public static float Across(int cols) => cols * (MenuScreen.Cell + MenuScreen.Gap) - MenuScreen.Gap;
    public static readonly Rect2 Picture = new(X(2), Top, Across(5), High);

    sealed record Entry(string Id, string Name, UnitKind? Kind, Func<GuidePage> Make);
    static GuideScreen? _open; static string _was = "Rifle"; readonly List<Entry> _all = new(); readonly List<(Button B, Control Face)> _rows = new(); readonly Label _line = Ui.Label("", 17); readonly Control _page = new() { MouseFilter = Control.MouseFilterEnum.Ignore }, _room = new() { MouseFilter = Control.MouseFilterEnum.Ignore }; readonly GuideStand _stand = new(); readonly Control _behind = new() { MouseFilter = Control.MouseFilterEnum.Ignore }; GuidePage? _now; int _at = -1; Action? _goOn;

    public static bool Showing => _open != null;
    /// <summary>Opens it where it was left, or puts it away. With somebody selected in a fight it opens at that unit.</summary>
    public static void Toggle() { if (_open != null) _open.Shut(); else Open(Selected()); }
    /// <param name="page">A kind of unit, or "Table", "Captains" or "Ground".</param>
    public static void Open(string? page = null) { if (page != null) _was = page; if (_open != null) { _open.Turn(_open.Find(_was)); return; } PageTurn.Keep(); Main.I.AddChild(_open = new GuideScreen()); }
    public static void Open(UnitKind k) => Open(k.IsSoldier() ? k.ToString() : null);
    static string? Selected() => Main.I.Current is BattleScreen b && b.Now.Units.Where(u => b.Sel.Contains(u.Id) && u.Kind.IsSoldier()).Select(u => (UnitKind?)u.Kind).FirstOrDefault() is { } k ? k.ToString() : null;

    public override void _Ready()
    {
        Layer = 45; ProcessMode = ProcessModeEnum.Always; _goOn = Main.I.Hold();
        foreach (var k in Strengths.Kinds) _all.Add(new(k.ToString(), GuideWords.Name(k), k, () => new GuideUnit(k)));
        _all.Add(new("Table", "Who beats whom", null, () => new GuideTable())); _all.Add(new("Captains", "Captains", null, () => new GuideCaptains())); _all.Add(new("Ground", "The ground", null, () => new GuideGround()));
        var back = new ColorRect { Color = Ui.Ink, Theme = Ui.Theme }; AddChild(new Page(back)); back.AddChild(_page); _page.SetAnchorsPreset(Control.LayoutPreset.Center); _page.OffsetLeft = -Wide / 2; _page.OffsetRight = Wide / 2; _page.OffsetTop = -Tall / 2; _page.OffsetBottom = Tall / 2;
        _page.With(_stand.At(Picture.Position.X, Picture.Position.Y, Picture.Size.X, Picture.Size.Y), _behind.Full(), new MenuFrame(Picture, Bar, Base).Full(), _room.Full());
        _page.With(MenuParts.Title("Field guide").At(X(0), 0, Across(4), Bar - 2));
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End }; _page.AddChild(row.At(X(12) - MenuScreen.Gap - 300 + 12, 0, 300, Bar - 2)); row.With(MenuParts.Tool("Tuning", "F10", TuningPanel.Toggle, "", () => false), MenuParts.Tool("Close", "Esc", Shut, "", () => false)); _line.HorizontalAlignment = HorizontalAlignment.Center; _page.AddChild(_line.At(X(0), Tall - 38, Across(12), 26));
        for (int i = 0; i < _all.Count; i++) Row(i); Turn(Find(_was));
    }
    int Find(string id) => Math.Max(0, _all.FindIndex(e => e.Id == id));

    const float RowTall = 48, RowGap = 5;
    void Row(int i)
    {
        var e = _all[i]; var (b, face) = MenuParts.Plate(e.Name, () => Turn(i), Across(2), RowTall); _page.AddChild(b.At(X(0), Top + i * (RowTall + RowGap) + (e.Kind == null ? 17 : 0))); _rows.Add((b, face)); var f = ThemeDB.FallbackFont;
        face.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps; face.Draw += () =>
        {
            bool on = i == _at; float mid = face.Size.Y / 2; if (e.Kind is { } k) face.DrawTextureRect(UnitPicture.Of(k), new(8, 3, 42, 42), false, on || b.IsHovered() ? Colors.White : new(.82f, .82f, .82f)); else for (int j = 0; j < 3; j++) face.DrawRect(new(20, mid - 8 + j * 7, 18, 2), on ? Ui.Accent : MenuParts.Steel);
            face.DrawString(f, new(62, mid + 7), e.Name, HorizontalAlignment.Left, -1, 19, on || b.IsHovered() ? Colors.White : new("c9d2d9")); if (e.Kind is { } c) { string cost = $"{Profile.Tuning[c].Cost:0}"; face.DrawString(f, new(face.Size.X - 16 - MenuParts.Width(f, cost, 17), mid + 6), cost, HorizontalAlignment.Left, -1, 17, on ? Ui.Text : MenuParts.Shut); }
        };
    }

    void Turn(int i)
    {
        if (i == _at) return; _at = i; _was = _all[i].Id; for (int j = 0; j < _rows.Count; j++) { MenuParts.Stand(_rows[j].B, j == i, false); _rows[j].Face.QueueRedraw(); }
        _room.Clear(); _behind.Clear(); _now = _all[i].Make(); _now.Stand = _stand; _now.Behind = _behind; _now.Say = Say; _now.Leave = Leave; _room.AddChild(_now.Full()); Say(null); _now.Modulate = new(1, 1, 1, .3f); _now.CreateTween().TweenProperty(_now, "modulate:a", 1f, .12f);
    }
    /// <summary>The line along the bottom: what the mouse is on, or else which keys work here.</summary>
    void Say(string? s) { _line.Text = s ?? _now?.Keys ?? ""; _line.AddThemeColorOverride("font_color", s != null ? Ui.Text : MenuParts.Shut); }

    void Shut() { if (_goOn == null) return; PageTurn.Keep(); _open = null; _goOn(); _goOn = null; Profile.Save(); QueueFree(); }
    /// <summary>Closes the guide and goes somewhere else. In the middle of a fight it asks first, because one press of Enter is quickly made.</summary>
    void Leave(Action go)
    {
        var from = Main.I.Current; void Go() { Shut(); foreach (var p in from?.GetChildren().OfType<PausePanel>().ToList() ?? []) p.Close(); if (from is BattleScreen b) b.Depart(go); else go(); }
        // A fight that counts asks by itself, and says what leaving costs.
        if (from is not BattleScreen { Started: true, Over: false, Replaying: false, Counts: false }) { Go(); return; }
        Modal.Ask(this, "Leave this fight?", "It ends here, and nothing about it is kept.", "Leave", "Stay", Go);
    }

    bool _tuning; string _numbers = "";
    /// <summary>The tuning panel opens on top of the guide. If a number was changed there, the page is written anew.</summary>
    public override void _Process(double d)
    {
        if (TuningPanel.Showing) { if (!_tuning) { _tuning = true; _numbers = Profile.Tuning.ToJson(); } return; }
        if (!_tuning) return; _tuning = false; if (_numbers != Profile.Tuning.ToJson()) { int at = _at; _at = -1; Turn(at); }
    }

    public override void _Input(InputEvent e)
    {
        if (Modal.Top != null || TuningPanel.Showing || e is not InputEventKey { Pressed: true } k || KeyWalk.At != null && KeyWalk.Wants(k)) return; var view = GetViewport(); bool enter = k.Keycode is Key.Enter or Key.KpEnter or Key.Space;
        // The other panels take its place instead of opening behind it.
        if (k.Keycode is Key.F1 or Key.F4) { Shut(); return; }
        // Tuning opens on top, so that a change shows here at once.
        if (k.Keycode == Key.F10 && !k.Echo) { TuningPanel.Toggle(); view.SetInputAsHandled(); return; }
        switch (k.Keycode)
        {
            case Key.Escape or Key.F9 when !k.Echo: Shut(); break;
            case Key.Up or Key.Down: { int to = Math.Clamp(_at + (k.Keycode == Key.Down ? 1 : -1), 0, _all.Count - 1); if (to != _at) { Sfx.Play("hover"); Turn(to); } break; }
            case Key.Left or Key.Right: Sfx.Play("hover"); _now?.Side(k.Keycode == Key.Right ? 1 : -1); break;
            default: if (!enter || k.Echo) return; Sfx.Play("click"); _now?.Enter(); break;
        }
        view.SetInputAsHandled();
    }
}

/// <summary>One page of the guide: everything but the list on the left and the frame.</summary>
public abstract partial class GuidePage : Control
{
    public GuideStand Stand = null!; /// <summary>Where a page puts a picture of its own, under the frame.</summary>
    public Control Behind = null!; public Action<string?> Say = _ => { }; /// <summary>Closes the guide and goes there.</summary>
    public Action<Action> Leave = _ => { };
    protected GuidePage() { MouseFilter = MouseFilterEnum.Ignore; }
    /// <summary>Which keys work on this page.</summary>
    public abstract string Keys { get; }
    /// <summary>The left and right arrow keys.</summary>
    public virtual void Side(int by) { }
    public virtual void Enter() { }
    protected static float X(int col) => GuideScreen.X(col); protected static float Across(int cols) => GuideScreen.Across(cols);
    protected void Explain(Control c, Func<string> about) { c.MouseEntered += () => Say(about()); c.MouseExited += () => Say(null); }

    /// <summary>The player has moved a slider, so the fights measured with the game's own numbers may come out differently.</summary>
    protected static bool Changed => Profile.Tuning.Entries().Any(e => MathF.Abs(e.Get() - e.Default) > e.Step * .01f);
    /// <summary>The panel of words on the right.</summary>
    protected VBoxContainer Words(int col = 7, int cols = 5, Control? on = null)
    {
        var p = new PanelContainer(); (on ?? this).AddChild(p.At(X(col), GuideScreen.Top, Across(cols), GuideScreen.High)); var pad = new MarginContainer(); foreach (var m in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + m, 12); pad.AddThemeConstantOverride("margin_top", 6); pad.AddThemeConstantOverride("margin_bottom", 8); p.AddChild(pad); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 0); pad.AddChild(v); return v;
    }
    protected static void Space(Control v, float h) => v.AddChild(new Control { CustomMinimumSize = new(0, h), MouseFilter = MouseFilterEnum.Ignore });
    protected static void Head(Control v, string s) { v.AddChild(MenuParts.Small(s, MenuParts.Steel.Lightened(.15f), 17)); Space(v, 3); }
    /// <summary>A sentence of its own with a mark in front.</summary>
    protected static void Point(Control v, string s, int size = 18) { var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; h.AddThemeConstantOverride("separation", 10); var mark = new Control { CustomMinimumSize = new(6, 24), MouseFilter = MouseFilterEnum.Ignore }; mark.Draw += () => mark.DrawRect(new(0, 10, 6, 6), MenuParts.Steel); var l = Ui.Label(s, size, null, true).Fill(); l.AddThemeConstantOverride("line_spacing", 0); v.AddChild(h.With(mark, l)); }
    /// <summary>Which fights have something in them. It is looked up, so it stays true when a fight changes.</summary>
    protected static void Met(Control v, string head, Func<Scenario, bool> has)
    {
        var all = Campaign.All.Concat(Challenges.All).ToList(); var met = all.Where(has).Select(s => s.Title).ToList(); if (met.Count == 0) return; Space(v, 9); v.AddChild(new Hairline(Ui.Line)); Space(v, 12); Head(v, head);
        var l = Ui.Label(met.Count == all.Count ? "In every fight." : met.Count > 5 ? $"In {met.Count} of {all.Count} fights, {MenuText.List(met.Take(3).ToList())} among them." : MenuText.List(met) + ".", 18, new("c9d2d9"), true); l.AddThemeConstantOverride("line_spacing", 0); v.AddChild(l);
    }
    /// <summary>What stands along the bottom of the picture.</summary>
    protected void Caption(string main, string more)
    {
        var p = GuideScreen.Picture; AddChild(Ui.Label(main, MenuParts.Fit(ThemeDB.FallbackFont, main, p.Size.X - 48, 20)).At(p.Position.X + 24, p.End.Y - (more == "" ? 46 : 72), p.Size.X - 48, 28)); if (more != "") AddChild(Ui.Label(more, 17, new("b4bfc7")).At(p.Position.X + 24, p.End.Y - 43, p.Size.X - 48, 26));
    }
    /// <summary>The name of a row of choices along the bottom, with a line to its end.</summary>
    /// <returns>Changes the name later on.</returns>
    protected Action<string> RowName(string s, float x, float wide)
    {
        var l = Ui.Label(s, 17, new("b4bfc7")); var line = new Hairline(Ui.Line); AddChild(l.At(x, GuideScreen.Base + 14)); AddChild(line); void Set(string t) { l.Text = t; float left = l.GetCombinedMinimumSize().X + 14; line.At(x + left, GuideScreen.Base + 27, MathF.Max(0, wide - left), 2); line.Visible = left < wide - 20; } Set(s); return Set;
    }
    /// <summary>The one amber button, and under it what it will do.</summary>
    protected (Button Go, Label Under) Go(string says, float x, float wide)
    {
        var b = MenuParts.Go(Enter, wide, 86, () => (says, "", true, 0), 32); b.SetMeta("says", says); var l = Ui.Label("", 17, new("b4bfc7"), true); l.AddThemeConstantOverride("line_spacing", -1); AddChild(b.At(x, GuideScreen.Base + 48)); AddChild(l.At(x, GuideScreen.Base + 142, wide, 62)); return (b, l);
    }
    /// <summary>Takes a fight to the lab, as if the player had set it up there.</summary>
    protected void Lab(Matchup m) => Leave(() => { foreach (var e in m.Ours.Concat(m.Theirs)) if (e.Package is { } p && Profile.Mine.Find(q => q.Name == p.Name) is { } mine) e.Package = mine; Profile.I.Matchup = m.ToJson(); Profile.Save(); Main.I.Show(new LabScreen(m.Build())); });
}
