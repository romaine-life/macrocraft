using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// The main menu, laid out as a command room: a live fight in the middle, ways to play on the left, the chosen fight on the right,
/// and the campaign along the bottom. Twelve columns, one for each fight, and everything stands on them.
/// </summary>
public partial class MenuScreen : Control
{
    public const float Wide = 1920, Tall = 1080, Edge = 56, Gap = 16, Cell = 136, Bar = 76, Top = 96, Base = 836, BodyTall = Base - 16 - Top;
    static float X(int col) => Edge + col * (Cell + Gap); static float Across(int cols) => cols * (Cell + Gap) - Gap;
    static readonly Rect2 Picture = new(X(3), Top, Across(6), BodyTall);

    readonly MenuStage _stage = new(); readonly Control _page = Plain(), _left = Plain(), _base = Plain(); readonly PanelContainer _right = new(); readonly VBoxContainer _words = new();
    readonly List<(Button B, Control Face, Scenario S, Label[] Words)> _tiles = new(); readonly List<(Button B, Control Face, Action Go)> _doors = new(); readonly List<(Button B, Action Go)> _tools = new();
    Label _caption = null!, _more = null!; readonly Label _line = Ui.Label("", 17); Button _go = null!; Button? _unlock; Scenario _pick = null!; int _next, _door, _tool = -1; float _no; string _said = ""; MenuScore _score = null!; MenuCover _cover = null!; Modal? _ask; Action? _yes;
    /// <summary>The fight last gone into from here, so coming back does not lose the player's place.</summary>
    static string? _was;
    static Control Plain() => new() { MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>A fight opens once the one before it has been won, or straight away if everything is unlocked.</summary>
    public static bool Open(int i) => i == 0 || Profile.I.UnlockAll || Profile.I.Won.Contains(Campaign.All[i].Id) || Profile.I.Won.Contains(Campaign.All[i - 1].Id);
    static bool Won(Scenario s) => Profile.I.Won.Contains(s.Id);
    static int Index(Scenario s) { for (int i = 0; i < Campaign.All.Count; i++) if (Campaign.All[i] == s) return i; return 0; }
    /// <summary>The first fight that is open and not won yet.</summary>
    static int Next() { for (int i = 0; i < Campaign.All.Count; i++) if (Open(i) && !Won(Campaign.All[i])) return i; return Campaign.All.Count - 1; }

    public override void _Ready()
    {
        this.Full(); Theme = Ui.Theme; _next = Next(); var all = Campaign.All; _pick = all.FirstOrDefault(s => s.Id == _was && !Won(s)) ?? all[_next];
        _stage.Middle = Picture.GetCenter() - new Vector2(0, 30) - new Vector2(Wide, Tall) / 2; // A little high, clear of the words along the bottom.
        AddChild(_stage); AddChild(_page); _page.SetAnchorsPreset(LayoutPreset.Center); _page.OffsetLeft = -Wide / 2; _page.OffsetRight = Wide / 2; _page.OffsetTop = -Tall / 2; _page.OffsetBottom = Tall / 2;
        _page.With((_cover = new(_stage)).At(Picture.Position.X, Picture.Position.Y, Picture.Size.X, Picture.Size.Y), new MenuFrame(Picture, Bar, Base).Full(), _left, _right, _base);
        BuildBar(); BuildDoors(); BuildCampaign(); BuildDetail();
        _page.With((_caption = Ui.Label("", 18)).At(Picture.Position.X + 24, Picture.End.Y - 70, Picture.Size.X - 48, 26), (_more = Ui.Label("", 17, new("b4bfc7"))).At(Picture.Position.X + 24, Picture.End.Y - 43, Picture.Size.X - 48, 26), (_score = new(_stage)).At(Picture.Position.X, Picture.Position.Y + 8, Picture.Size.X, 36)); Choose(_pick); Arrive();
    }

    // ------------------------------------------------------------------ building it

    readonly Label[] _tag = [Ui.Label("A real-time strategy game that needs more hands than you have.", 19, Colors.White), Ui.Label("Write rules, and your squads fight by them while you look away.", 18, new("c3ccd3"))];
    void BuildBar()
    {
        var name = Ui.Label("MACROCRAFT", 34); name.AddThemeFontOverride("font", MenuParts.Mark); name.VerticalAlignment = VerticalAlignment.Center;
        _page.With(name.At(Edge, 0, Across(3), Bar - 2), _tag[0].At(Picture.Position.X, 10), _tag[1].At(Picture.Position.X, 37));
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End }; row.AddThemeConstantOverride("separation", 2); _page.AddChild(row.At(X(12) - Gap - 900 + 12, 0, 900, Bar - 2));
        if (!Profile.I.UnlockAll && Campaign.All.Count(Won) < Campaign.All.Count - 1) _unlock = Tool("Unlock all", "", Unlock, "Open the whole campaign without winning in order.");
        Tool("Field guide", "F9", GuideScreen.Toggle, "Every unit: what it is for, how to use it, and who beats whom."); Tool("Packages", "F4", PackagesScreen.Toggle, "Read and edit your packages."); Tool("Tuning", "F10", TuningPanel.Toggle, "Every number in the game."); Tool("Controls", "F1", () => Main.I.OpenSheet(Sheet.Controls()), "Every key and what it does."); Tool("Settings", "", () => Main.I.OpenSheet(Sheet.Settings()), "Sound, full screen and your own keys."); Tool("Quit", "", Leave, "Close the game.");
        // What the game is about gets smaller before it runs into the tools.
        float room = X(12) - Gap + 12 - row.GetCombinedMinimumSize().X - Picture.Position.X - 20; foreach (var l in _tag) { int size = l == _tag[0] ? 19 : 18; while (size > 17 && MenuParts.Width(ThemeDB.FallbackFont, l.Text, size) > room) size--; l.AddThemeFontSizeOverride("font_size", size); }
        Button Tool(string name, string key, Action go, string about) { Button b = null!; b = MenuParts.Tool(name, key, go, "", () => _tool >= 0 && _tools[_tool].B == b); Explain(b, () => about); row.AddChild(b); _tools.Add((b, go)); return b; }
    }

    readonly List<(Button B, Rect2 At)> _keys = new();
    /// <summary>Puts a key's edges on whole pixels of the window. Otherwise its thin border comes and goes on small screens.</summary>
    void Crisp(Button b, float x, float y) { _keys.Add((b, new(x, y, b.Size))); Fit(b, _keys[^1].At); }
    void Fit(Button b, Rect2 r) { float k = MenuParts.Px(this); float On(float v) => MathF.Round(v * k) / k; var a = new Vector2(On(r.Position.X), On(r.Position.Y)); var z = new Vector2(On(r.End.X), On(r.End.Y)); b.CustomMinimumSize = z - a; b.Position = a; b.Size = z - a; }
    /// <summary>The window has changed size: every thin line has to find its pixels again.</summary>
    void Refit() { foreach (var (b, at) in _keys) Fit(b, at); foreach (var t in _tiles) t.Face.QueueRedraw(); }
    public override void _EnterTree() => GetViewport().SizeChanged += Refit;
    public override void _ExitTree() => GetViewport().SizeChanged -= Refit;

    void BuildDoors()
    {
        const float side = 24, name = 38, pad = 6, gap = 8, most = 176; int n = Campaign.All.Count, many = Mode.All.Count; var font = ThemeDB.FallbackFont; float full = Across(3) - side * 2, tall = MathF.Min(most, (BodyTall - many * gap) / (many + 1));
        // The largest words at which every explanation fits its key, in two lines if that can be done. The campaign takes what is left, so the column always ends level with the picture.
        int Lines(string help, int size, float wide) => (int)MathF.Round(font.GetMultilineStringSize(help, HorizontalAlignment.Left, wide, size).Y / font.GetHeight(size)); bool Fits(int size, int rows) => Mode.All.Max(m => Lines(m.Help, size, full)) is var need && need <= rows && name + need * font.GetHeight(size) + pad * 2 <= tall;
        int text = new[] { 2, 3, 9 }.SelectMany(rows => new[] { 18, 17, 16, 15, 14 }.Where(size => (rows > 2 || size > 15) && Fits(size, rows))).Append(14).First();
        float at = Top; Door("Campaign", "", () => { Turn(0); Choose(Campaign.All[_next]); }, BodyTall - many * (tall + gap), true); foreach (var m in Mode.All) Door(m.Name, m.Help, () => Main.I.Show(m.Open()), tall, false);

        void Door(string title, string help, Action go, float high, bool home)
        {
            int i = _doors.Count; var (b, face) = MenuParts.Plate(title, go, Across(3), high); _left.AddChild(b); Crisp(b, X(0), at); at += high + gap; _doors.Add((b, face, go)); float top = MathF.Min(18, (tall - name - Math.Max(home ? 2 : 1, Mode.All.Max(m => Lines(m.Help, text, full))) * font.GetHeight(text)) / 2);
            // Even lines, so no word is left alone on the last one.
            int rows = home ? 1 : Lines(help, text, full), fit = Math.Max(1, (int)((high - top - name - 6) / font.GetHeight(text))); float wide = full; if (!home) while (rows > 1 && wide > 180 && Lines(help, text, wide - 14) == rows) wide -= 6; if (rows > fit) Explain(b, () => help);
            var h = Ui.Label(help, text, Ui.Dim.Lightened(.12f), !home); h.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; h.AddThemeConstantOverride("line_spacing", 0); if (!home) h.MaxLinesVisible = fit; face.With(Ui.Label(title, 27).At(side, top), h.At(side, top + name, wide, home ? 26 : high - top - name));
            face.Draw += () =>
            {
                var z = face.Size; bool here = _door == i && _tool < 0, hot = b.IsHovered(); float y = top + name / 2 + 1;
                if (home)
                {
                    // Not lit like the others when chosen: this is where the menu starts, and Fight has to be the first thing seen.
                    int won = Campaign.All.Count(Won); h.Text = won == n ? $"All {n} fights won. Go back and beat your times." : won == 0 ? $"{n} fights. Each one teaches you something." : $"{won} of {n} won. Next: {Campaign.All[_next].Title}."; face.DrawRect(new(1, 1, 4, z.Y - 2), here ? Ui.Accent : Ui.Line);
                    void Strip(int from, int to, float at) { float w = (z.X - side * 2 - (to - from - 1) * 4) / (to - from); for (int k = from; k < to; k++) face.DrawRect(new(side + (k - from) * (w + 4), at, w, 4), Won(Campaign.All[k]) ? new("aebbc4") : k == _next ? Ui.Accent : new("37434d")); }
                    if (n != 12 || z.Y < 300) { Strip(0, n, z.Y - 22); return; }
                    // With only one or two other ways to play there is room for the three parts of the campaign.
                    for (int p = 0; p < 3; p++) { var (from, part) = MenuText.Parts[p]; float down = z.Y - 22 - (2 - p) * MathF.Min(88, (z.Y - 150) / 3); Strip(from, from + 4, down); string done = $"{Enumerable.Range(from, 4).Count(k => Won(Campaign.All[k]))} of 4"; face.DrawString(font, new(side, down - 14), part, HorizontalAlignment.Left, -1, 17, new("b4bfc7")); face.DrawString(font, new(z.X - side - MenuParts.Width(font, done, 17), down - 14), done, HorizontalAlignment.Left, -1, 17, Ui.Dim); }
                    return;
                }
                if (here) MenuParts.Cap(face, new(z.X - side, y), "Enter", Ui.Accent); else { var o = new Vector2(z.X - side - 6 + (hot ? 4 : 0), y); face.DrawPolyline([o + new Vector2(-4, -8), o + new Vector2(4, 0), o + new Vector2(-4, 8)], hot ? Ui.Accent : Ui.Quiet, 2, true); }
            };
        }
    }

    void BuildCampaign()
    {
        var all = Campaign.All; int n = all.Count; float w = (Across(12) - (n - 1) * Gap) / n; const float y = Base + 48, h = 152; var f = ThemeDB.FallbackFont;
        if (n == 12) foreach (var (from, name) in MenuText.Parts) { var l = Ui.Label(name, 17, new("b4bfc7")); _base.AddChild(l.At(X(from), Base + 14)); float left = l.GetCombinedMinimumSize().X + 14; var (who, about) = CastBadge.Of(from); _base.AddChild(who.At(X(from) + Across(4) - who.Size.X, Base + 8)); Explain(who, () => about); _base.AddChild(new Hairline(Ui.Line).At(X(from) + left, Base + 27, Across(4) - left - who.Size.X - 14, 2)); }
        for (int i = 0; i < n; i++)
        {
            int k = i; var s = all[i]; var (b, face) = MenuParts.Plate(s.Title, () => { Turn(0); Choose(s); }, w, h); _base.AddChild(b); Crisp(b, Edge + i * (w + Gap), y); b.GuiInput += e => { if (e is InputEventMouseButton { DoubleClick: true, ButtonIndex: MouseButton.Left } && _pick == s) Enter(); };
            Explain(b, () => $"{s.Title}. {MenuText.Hard(s)}" + (Open(k) ? "" : $" Opens when you win “{all[k - 1].Title}”."));
            var title = Ui.Label(s.Title, 17, null, true); title.AddThemeConstantOverride("line_spacing", -2); var number = Ui.Label($"{i + 1}", 20); face.With(title.At(12, 97, w - 18, 48), number.At(12, 4)); _tiles.Add((b, face, s, [title, number]));
            face.Draw += () =>
            {
                bool on = _pick == s, open = Open(k); MenuParts.Plan(face, new(10, 34, w - 20, 58), s, open || on ? 1 : .55f); var r = new Vector2(w - 12, 19);
                if (Won(s)) { string t = MenuText.Best(s) is { Length: > 0 } best ? best : "Won"; float wide = MenuParts.Width(f, t, 16); face.DrawString(f, new(r.X - wide, 24), t, HorizontalAlignment.Left, -1, 16, Ui.Text); IconBtn.Paint(face, Glyph.Tick, new(r.X - wide - 12, 18), 5.5f, Ui.Good); }
                else if (!open) MenuParts.Padlock(face, new(r.X - 5, 17), on ? Ui.Text : Ui.Quiet);
                else { string t = k == _next ? "Next" : Profile.I.LostTo.Contains(s.Id) ? "Lost" : ""; face.DrawString(f, new(r.X - MenuParts.Width(f, t, 16), 24), t, HorizontalAlignment.Left, -1, 16, k == _next ? Ui.Accent : Ui.Bad); }
                if (on) face.DrawRect(new(1, -1, w - 2, 4), Ui.Accent);
            };
        }
        _line.HorizontalAlignment = HorizontalAlignment.Center; _base.AddChild(_line.At(X(0), Tall - 38, Across(12), 26)); Say(null);
    }
    /// <summary>The line along the bottom: what the mouse is on, or else which keys work here.</summary>
    void Say(string? s) { _line.Text = s ?? "Arrow keys choose   ·   Enter starts   ·   Esc quits"; _line.AddThemeColorOverride("font_color", s != null ? Ui.Text : MenuParts.Shut); }
    void Explain(Control c, Func<string> about) { c.MouseEntered += () => Say(about()); c.MouseExited += () => Say(null); }

    void BuildDetail()
    {
        _right.At(X(9), Top, Across(3), BodyTall); var pad = new MarginContainer(); foreach (var m in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + m, 14); pad.AddThemeConstantOverride("margin_top", 8); pad.AddThemeConstantOverride("margin_bottom", 12); _right.AddChild(pad); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 16); pad.AddChild(v);
        _words.SizeFlagsVertical = SizeFlags.ExpandFill; _words.AddThemeConstantOverride("separation", 0); _go = MenuParts.Go(Enter, 0, 86, () => { int i = Index(_pick); return Open(i) ? (Won(_pick) ? "Fight again" : "Fight", _door == 0 && _tool < 0 ? "Enter" : "", true, 0) : ("Locked", $"Win “{Campaign.All[i - 1].Title}” first", false, _no); }); v.With(_words, _go);
    }

    // ------------------------------------------------------------------ choosing

    void Choose(Scenario s)
    {
        bool same = _pick == s && _words.GetChildCount() > 0; _pick = s; _cover.Fight = s; _stage.Show(s); Light(); if (same) return;
        int i = Index(s); bool won = Won(s), lost = Profile.I.LostTo.Contains(s.Id), fresh = MenuText.NewPlayer && i == 0; _words.Clear(); void Space(float h) => _words.AddChild(new Control { CustomMinimumSize = new(0, h) });
        var (state, tint) = !Open(i) ? ("Locked", MenuParts.Shut) : won ? ("Won", Ui.Good) : fresh ? ("Start here", Ui.Accent) : i == _next ? (lost ? "Try again" : "Next fight", Ui.Accent) : lost ? ("Not won yet", Ui.Bad) : ("Not tried yet", Ui.Dim);
        _words.AddChild(new HBoxContainer().With(MenuParts.Small(state, tint).Fill(), Ui.Label($"Fight {i + 1} of {Campaign.All.Count}", 17, Ui.Dim))); Space(4); float wide = Across(3) - 56; _words.AddChild(Ui.Label(s.Title, MenuParts.Fit(Ui.Heading, s.Title, wide, 46)));
        if (MenuText.Hard(s) is { Length: > 0 } hard) _words.AddChild(Ui.Label(hard, MenuParts.Fit(ThemeDB.FallbackFont, hard, wide, 20), MenuParts.Steel.Lightened(.25f))); Space(12); var brief = Ui.Label(s.Brief, Lines(19) > Lines(18) ? 18 : 19, null, true); int Lines(int size) => (int)MathF.Round(ThemeDB.FallbackFont.GetMultilineStringSize(s.Brief, HorizontalAlignment.Left, wide, size).Y / ThemeDB.FallbackFont.GetHeight(size)); brief.AddThemeConstantOverride("line_spacing", 0); _words.AddChild(brief); Space(16); _words.AddChild(new Hairline(Ui.Line)); Space(14);
        if (fresh) { Row("1", "Fight by hand. Losing is how you learn.", 24, 18, 10); Row("2", "Get a package: rules your squad follows.", 24, 18, 10); Row("3", "Fight again, with your hands free.", 24, 18, 10); }
        else { Row("To win", MenuText.Goal(s), 92); Row("Packages", MenuText.OnKeys(s), 92); Row("Record", MenuText.Record(s), 92); }
        var who = new LineUp(s) { SizeFlagsVertical = SizeFlags.ExpandFill }; Explain(who, () => $"You: {MenuText.Everyone(s, 0)}.   Them: {MenuText.Everyone(s, 1)}."); _words.AddChild(who);
        _words.Modulate = new(1, 1, 1, .25f); CreateTween().TweenProperty(_words, "modulate:a", 1f, .12f);

        void Row(string name, string what, float room, int size = 17, float below = 5) { var l = Ui.Label(name, size, room < 40 ? Ui.Accent : MenuParts.Shut); l.CustomMinimumSize = new(room, 0); l.SizeFlagsVertical = SizeFlags.ShrinkBegin; var t = Ui.Label(what, size, null, true).Fill(); t.AddThemeConstantOverride("line_spacing", 0); var r = new HBoxContainer(); r.AddThemeConstantOverride("separation", 0); _words.AddChild(r.With(l, t)); Space(below); }
    }
    /// <summary>Shows which fight is chosen and which can be reached.</summary>
    void Light() { foreach (var (b, face, x, words) in _tiles) { bool here = x == _pick, reach = Open(Index(x)); MenuParts.Stand(b, here, !reach); face.QueueRedraw(); foreach (var l in words) l.AddThemeColorOverride("font_color", here || reach ? Ui.Text : MenuParts.Shut); } _go.Disabled = !Open(Index(_pick)); }

    void Enter() { if (!Open(Index(_pick))) { _no = 1; return; } _was = _pick.Id; Main.I.Fight(_pick); }

    /// <summary>Asks before something that cannot be taken back. Enter agrees and Esc does not.</summary>
    void Ask(string title, string about, string yes, string no, Action then)
    {
        var m = _ask = new Modal(title, about, 460); _yes = () => { m.Close(); then(); }; m.Closed += () => { _ask = null; _yes = null; }; m.Body.AddChild(new HBoxContainer().With(Ui.Btn($"{yes} (Enter)", _yes, 19), Ui.Btn($"{no} (Esc)", m.Close, 19))); m.On(this);
    }
    void Leave() { Profile.Save(); Ask("Quit the game?", SaveCards.OnQuit, "Quit", "Stay", () => { Profile.Save(); GetTree().Quit(); }); }
    void Unlock() => Ask("Open every fight?", "Each one builds on the one before, so in order is easier. Once they are open they stay open.", "Open them all", "Not yet", () =>
    {
        Profile.I.UnlockAll = true; Profile.Save(); if (_unlock != null) { _tools.RemoveAll(t => t.B == _unlock); _unlock.QueueFree(); _unlock = null; } Turn(0); var s = _pick; _words.Clear(); Choose(s);
    });

    /// <summary>Moves the keyboard among the ways to play, where 0 is the campaign, or along the tools at the top.</summary>
    void Turn(int door, int tool = -1) { _door = door; _tool = tool; for (int i = 0; i < _doors.Count; i++) { MenuParts.Stand(_doors[i].B, i > 0 && i == door && tool < 0, false); _doors[i].Face.QueueRedraw(); } foreach (var (b, _) in _tools) b.QueueRedraw(); }

    /// <summary>The frame slides the last few pixels into place. It can be used while it does.</summary>
    void Arrive()
    {
        Turn(0); var t = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        void From(Control c, Vector2 by) { var to = c.Position; c.Position = to + by; c.Modulate = new(1, 1, 1, 0); t.TweenProperty(c, "position", to, .3f); t.TweenProperty(c, "modulate:a", 1f, .2f); } From(_left, new(-28, 0)); From(_right, new(28, 0)); From(_base, new(0, 24));
    }

    public override void _Process(double d)
    {
        _no = Mathf.MoveToward(_no, 0, (float)d * 2.5f); if (_said != _stage.Caption.Main + _stage.Caption.More) { (_caption.Text, _more.Text) = _stage.Caption; _said = _caption.Text + _more.Text; _caption.Position = new(_caption.Position.X, Picture.End.Y - (_more.Text == "" ? 45 : 70)); } _caption.Modulate = _more.Modulate = _score.Modulate = new(1, 1, 1, Math.Clamp(1 - _stage.Cover * 2, 0, 1)); _go.QueueRedraw();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } k) return; var view = GetViewport(); bool enter = k.Keycode is Key.Enter or Key.KpEnter; // Going somewhere else takes this screen off the viewport.
        if (Modal.Top is { } top) { if (top == _ask && enter && !k.Echo) { view.SetInputAsHandled(); Sfx.Play("click"); _yes!(); } return; }
        int number = k.Keycode is >= Key.Key1 and <= Key.Key9 ? (int)(k.Keycode - Key.Key1) : -1;
        switch (k.Keycode)
        {
            case Key.Left or Key.Right when _tool >= 0: Move(_door, Math.Clamp(_tool + (k.Keycode == Key.Right ? 1 : -1), 0, _tools.Count - 1)); break;
            case Key.Left or Key.Right: Pick(Index(_pick) + (k.Keycode == Key.Right ? 1 : -1)); break;
            case Key.Up when _tool < 0 && _door == 0: Move(0, 0); break;
            case Key.Down when _tool >= 0: Move(0, -1); break;
            case Key.Up or Key.Down: if (_tool < 0) Move(Math.Clamp(_door + (k.Keycode == Key.Down ? 1 : -1), 0, _doors.Count - 1), -1); break;
            case Key.Escape when !k.Echo: if (_door != 0 || _tool >= 0) Move(0, -1); else Leave(); break;
            default: if (enter || k.Keycode == Key.Space) { if (!k.Echo) { Sfx.Play("click"); if (_tool >= 0) _tools[_tool].Go(); else if (_door == 0) Enter(); else _doors[_door].Go(); } } else if (number >= 0 && number < Campaign.All.Count) Pick(number); else return; break;
        }
        view.SetInputAsHandled();
        void Move(int door, int tool) { if ((door, tool) == (_door, _tool)) return; Sfx.Play("hover"); Turn(door, tool); }
        void Pick(int i) { i = Math.Clamp(i, 0, Campaign.All.Count - 1); Turn(0); if (Campaign.All[i] == _pick) return; Sfx.Play("hover"); Choose(Campaign.All[i]); }
    }
}
