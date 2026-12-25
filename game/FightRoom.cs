using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// A page laid out like the main menu and made of the same pieces: a fight playing itself in a steel frame, what there is to know about it on the right,
/// a strip along the bottom, and one amber button. The harder fights and the endless run are both built on it.
/// </summary>
public abstract partial class FightRoom : Control
{
    protected const float Wide = MenuScreen.Wide, Tall = MenuScreen.Tall, Edge = MenuScreen.Edge, Gap = MenuScreen.Gap, Cell = MenuScreen.Cell, Bar = MenuScreen.Bar, Top = MenuScreen.Top, Base = MenuScreen.Base, BodyTall = MenuScreen.BodyTall;
    protected static float X(int col) => Edge + col * (Cell + Gap); protected static float Across(int cols) => cols * (Cell + Gap) - Gap;
    static Control Plain() => new() { MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>The column on the left, the strip along the bottom, and what stands above the amber button.</summary>
    protected readonly Control Left = Plain(), Strip = Plain(); protected readonly VBoxContainer Words = new();
    readonly MenuStage _stage = new(); readonly Control _page = Plain(); Label _caption = null!, _more = null!; readonly Label _line = Ui.Label("", 17); Button _go = null!; MenuScore _score = null!; MenuCover _cover = null!; string _said = "";

    protected abstract Rect2 Picture { get; }
    /// <summary>The name of the page, and two lines about it.</summary>
    protected abstract (string Name, string About, string More) Heading { get; }
    /// <summary>Which keys work here, for the line along the bottom.</summary>
    protected abstract string Keys { get; }
    /// <summary>What the amber button says, and what it does.</summary>
    protected abstract string Verb { get; }
    protected abstract void Enter();
    /// <summary>The page is another one after that, even where it is built in the same place, so a key pressed twice must not answer that one too.</summary>
    void GoOn() { Enter(); KeyWalk.Turned(); }
    /// <summary>Fills the strip, the left side and the words.</summary>
    protected abstract void Build();
    /// <summary>Any other key. Says whether it did something.</summary>
    protected abstract bool Pressed(Key k);

    Label _about = null!, _count = null!;
    public override void _Ready()
    {
        this.Full(); Theme = Ui.Theme; var pic = Picture; _stage.Middle = pic.GetCenter() - new Vector2(0, 30) - new Vector2(Wide, Tall) / 2; // A little high, clear of the words along the bottom.
        AddChild(_stage); AddChild(_page); _page.SetAnchorsPreset(LayoutPreset.Center); _page.OffsetLeft = -Wide / 2; _page.OffsetRight = Wide / 2; _page.OffsetTop = -Tall / 2; _page.OffsetBottom = Tall / 2;
        var right = new PanelContainer(); _page.With((_cover = new(_stage)).At(pic.Position.X, pic.Position.Y, pic.Size.X, pic.Size.Y), new MenuFrame(pic, Bar, Base).Full(), Left, right, Strip);
        _page.With(MenuParts.Title(Heading.Name).At(Edge, 0, Across(3), Bar - 2), (_about = Ui.Label("", 19, Colors.White)).At(X(3), 10), (_count = Ui.Label("", 18, new("c3ccd3"))).At(X(3), 37));
        var tools = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End }; tools.AddThemeConstantOverride("separation", 2); _page.AddChild(tools.At(X(12) - Gap - 700 + 12, 0, 700, Bar - 2));
        tools.With(MenuParts.Tool("Packages", "F4", PackagesScreen.Toggle, "", () => false), MenuParts.Tool("Tuning", "F10", TuningPanel.Toggle, "", () => false), MenuParts.Tool("Main menu", "Esc", Main.I.ShowMenu, "", () => false));
        right.At(X(9), Top, Across(3), BodyTall); var v = Inside(right, 16); Words.SizeFlagsVertical = SizeFlags.ExpandFill; Words.AddThemeConstantOverride("separation", 0); v.With(Words, _go = MenuParts.Go(GoOn, 0, 86, () => (Verb, "Enter", true, 0)));
        _page.With((_caption = Ui.Label("", 18)).At(pic.Position.X + 24, pic.End.Y - 70, pic.Size.X - 48, 26), (_more = Ui.Label("", 17, new("b4bfc7"))).At(pic.Position.X + 24, pic.End.Y - 43, pic.Size.X - 48, 26), (_score = new(_stage)).At(pic.Position.X, pic.Position.Y + 8, pic.Size.X, 36));
        _line.HorizontalAlignment = HorizontalAlignment.Center; _page.AddChild(_line.At(X(0), Tall - 38, Across(12), 26)); Say(null); Again(); AddChild(new OnKeys(Again));
    }
    /// <summary>Builds everything that can change, from nothing.</summary>
    protected void Again() { _keys.Clear(); Left.Clear(); Strip.Clear(); Words.Clear(); (_, _about.Text, _count.Text) = Heading; Build(); Say(null); _go.SetMeta("says", Verb); }

    /// <summary>The inside of a steel panel, with the same room round it everywhere.</summary>
    protected static VBoxContainer Inside(PanelContainer p, int gap) { var pad = new MarginContainer(); foreach (var m in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + m, 14); pad.AddThemeConstantOverride("margin_top", 8); pad.AddThemeConstantOverride("margin_bottom", 12); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", gap); p.AddChild(pad.With(v)); return v; }

    // ------------------------------------------------------------------ the picture

    /// <summary>Puts a fight in the picture.</summary>
    protected void Show(Scenario s) { _cover.Fight = s; _stage.Show(s); }
    GoalMarks? _marks; Scenario? _marked;
    /// <summary>What the fight in the picture is about, painted on its table: the ring, the gates, the porter's way. Under the page, so only the picture shows it.</summary>
    void Mark() { if (_stage.OnShow is not { } s || s == _marked) return; _marked = s; _marks?.QueueFree(); _marks = null; if (s.HasObjective) { AddChild(_marks = new GoalMarks(_stage)); MoveChild(_marks, _page.GetIndex()); } }
    public override void _Process(double d)
    {
        Mark();
        if (_said != _stage.Caption.Main + _stage.Caption.More) {
            var (main, more) = _stage.Caption; _said = main + more; if (more.StartsWith("This is one of")) more = ""; // Said of the campaign's roads. Here every fight says for itself what is special about it.
            if (MenuParts.Width(ThemeDB.FallbackFont, main, 18) > Picture.Size.X - 48) main = "Nobody is steering. Every squad is following a package of its own."; (_caption.Text, _more.Text) = (main, more); _caption.Position = new(_caption.Position.X, Picture.End.Y - (more == "" ? 45 : 70));
        }
        _caption.Modulate = _more.Modulate = _score.Modulate = new(1, 1, 1, Math.Clamp(1 - _stage.Cover * 2, 0, 1)); _go.QueueRedraw();
    }

    // ------------------------------------------------------------------ the words on the right

    protected const float WordsWide = 440 - 56;
    protected void Space(float h) => Words.AddChild(new Control { CustomMinimumSize = new(0, h) });
    protected void Rule() { Space(16); Words.AddChild(new Hairline(Ui.Line)); Space(12); }
    /// <summary>How things stand, a title, and what it is about.</summary>
    protected void Title(string state, Color tint, string aside, string title, string about)
    {
        Words.AddChild(new HBoxContainer().With(MenuParts.Small(state, tint).Fill(), Ui.Label(aside, 17, Ui.Dim))); Space(4); Words.AddChild(Ui.Label(title, MenuParts.Fit(Ui.Heading, title, WordsWide, 46)));
        if (about != "") Words.AddChild(Ui.Label(about, MenuParts.Fit(ThemeDB.FallbackFont, about, WordsWide, 20), MenuParts.Steel.Lightened(.25f))); Space(12);
    }
    protected void Tell(string text, int size = 18, Color? c = null) { var l = Ui.Label(Macrocraft.Game.Keys.Map.InWords(text), size, c, true); l.AddThemeConstantOverride("line_spacing", 0); Words.AddChild(l); }
    /// <summary>One fact: its name in a column of its own, then what there is to say.</summary>
    protected void Row(string name, string what, float room = 92, Color? tint = null, float below = 6)
    {
        var l = Ui.Label(name, 17, tint ?? MenuParts.Shut); l.CustomMinimumSize = new(room, 0); l.SizeFlagsVertical = SizeFlags.ShrinkBegin; var t = Ui.Label(what, 17, null, true).Fill(); t.AddThemeConstantOverride("line_spacing", 0);
        var r = new HBoxContainer(); r.AddThemeConstantOverride("separation", 0); Words.AddChild(r.With(l, t)); Space(below);
    }
    /// <summary>Both armies facing each other, in whatever room is left.</summary>
    protected void Armies(Scenario s) { var who = new LineUp(s) { SizeFlagsVertical = SizeFlags.ExpandFill }; Explain(who, () => $"You: {MenuText.Everyone(s, 0)}.   Them: {MenuText.Everyone(s, 1)}."); Words.AddChild(who); Words.Modulate = new(1, 1, 1, .25f); CreateTween().TweenProperty(Words, "modulate:a", 1f, .12f); }

    // ------------------------------------------------------------------ keys and the line along the bottom

    void Say(string? s) { _line.Text = s ?? Keys; _line.AddThemeColorOverride("font_color", s != null ? Ui.Text : MenuParts.Shut); }
    protected void Explain(Control c, Func<string> about) { c.MouseEntered += () => Say(about()); c.MouseExited += () => Say(null); }

    readonly List<(Button B, Rect2 At)> _keys = new();
    /// <summary>Puts a key where it belongs, with its edges on whole pixels of the window.</summary>
    protected void Place(Control on, Button b, float x, float y) { on.AddChild(b); _keys.Add((b, new(x, y, b.Size.X, b.Size.Y))); Fit(b, _keys[^1].At); }
    void Fit(Button b, Rect2 r) { float k = MenuParts.Px(this); float On(float v) => MathF.Round(v * k) / k; var a = new Vector2(On(r.Position.X), On(r.Position.Y)); var z = new Vector2(On(r.End.X), On(r.End.Y)); b.CustomMinimumSize = z - a; b.Position = a; b.Size = z - a; }
    void Refit() { foreach (var (b, at) in _keys) { Fit(b, at); foreach (var c in b.GetChildren().OfType<Control>()) c.QueueRedraw(); } foreach (var c in Strip.GetChildren().OfType<Control>()) c.QueueRedraw(); }
    public override void _EnterTree() => GetViewport().SizeChanged += Refit;
    public override void _ExitTree() => GetViewport().SizeChanged -= Refit;

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Modal.Top != null || e is not InputEventKey { Pressed: true } k) return; var view = GetViewport(); // Going somewhere else takes this page off the viewport.
        if (k.Keycode is Key.Enter or Key.KpEnter or Key.Space) { if (!k.Echo) { Sfx.Play("click"); GoOn(); } } else if (k.Keycode == Key.Escape) { if (!k.Echo) Main.I.ShowMenu(); } else if (!Pressed(k.Keycode)) return; view.SetInputAsHandled();
    }
}
