using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// The lab's front page, built like the main menu: drills by idea on the left, the one in question played live on the right with the way in below it,
/// and every fight of the game along the bottom. Pointing at something shows it, a click opens it.
/// </summary>
public partial class LabHome : Control
{
    const float Wide = MenuScreen.Wide, Tall = MenuScreen.Tall, Edge = MenuScreen.Edge, Gap = MenuScreen.Gap, Cell = MenuScreen.Cell, Bar = MenuScreen.Bar, Top = MenuScreen.Top, Base = 846, Floor = Base - 16;
    static float X(int col) => Edge + col * (Cell + Gap); static float Across(int cols) => cols * (Cell + Gap) - Gap;
    static readonly Rect2 Picture = new(X(8), Top, Across(4), 262); static readonly Color Soft = new("b4bfc7");

    /// <summary>Something to open: a drill, or a fight from elsewhere in the game.</summary>
    sealed record Item(Scenario S, Drill? D, int No, int Of, string From) { public readonly bool Shut = D == null && !Locks.Open(S); }
    /// <summary>Goes in, or asks about it where the campaign has not come so far yet.</summary>
    void Enter(Item it) { _was = it.S.Id; if (it.Shut) { _no = 1; Locks.Ask(this, it.S, () => Main.I.Show(new LabHome())); } else Main.I.Show(it.D != null ? new LabScreen(it.D) : LabScreen.ForCampaign(it.S)); }
    sealed record Tile(Button B, Control Face, Item It, Rect2 At);
    /// <summary>What was opened last, so coming back does not lose the player's place.</summary>
    static string? _was;

    readonly MenuStage _stage = new(); readonly Control _page = new() { MouseFilter = MouseFilterEnum.Ignore }, _cover = new() { MouseFilter = MouseFilterEnum.Ignore }; readonly List<Tile> _tiles = new(); readonly VBoxContainer _words = new(); Label _caption = null!, _about = null!; readonly List<Label> _rows = new(); PanelContainer _card = null!; float _room; int _settle; Button _go = null!; Item _pick = null!, _shown = null!; Item? _over; float _wait, _no, _drawn = -1;

    static int Best(Drill d) => Profile.I.DrillBest.GetValueOrDefault(d.Id); static bool Done(Drill d) => Profile.I.DrillsDone.Contains(d.Id); static bool Sure(Drill d) => Done(d) && Best(d) >= Drills.Sturdy * 100;
    /// <summary>The drill to take next: the first not solved, or else the first that only works by luck.</summary>
    static Drill Next => Drills.All.FirstOrDefault(d => !Done(d)) ?? Drills.All.FirstOrDefault(d => !Sure(d)) ?? Drills.All[0];

    public override void _Ready()
    {
        this.Full(); Theme = Ui.Theme; AddChild(_page); _page.SetAnchorsPreset(LayoutPreset.Center); _page.OffsetLeft = -Wide / 2; _page.OffsetRight = Wide / 2; _page.OffsetTop = -Tall / 2; _page.OffsetBottom = Tall / 2;
        // The picture is the middle of a taller view, because the camera leaves room for a frame round it.
        var port = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false }; port.AddChild(_stage); var view = new SubViewportContainer { Stretch = true, MouseFilter = MouseFilterEnum.Ignore }; view.AddChild(port); var window = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore }; window.AddChild(view.At(0, -Picture.Size.Y * .4f, Picture.Size.X, Picture.Size.Y * 1.8f));
        _cover.Draw += () => { float c = _stage.Cover, ink = Math.Clamp(c * 2 - 1, 0, 1); _cover.DrawRect(new(Vector2.Zero, _cover.Size), Ui.Ink with { A = MathF.Min(1, c * 2) }); if (ink > 0) MenuParts.Plan(_cover, new(90, 44, _cover.Size.X - 180, _cover.Size.Y - 88), _shown.S, .62f * ink, 2.6f); };
        _page.With(window.At(Picture.Position.X, Picture.Position.Y, Picture.Size.X, Picture.Size.Y), _cover.At(Picture.Position.X, Picture.Position.Y, Picture.Size.X, Picture.Size.Y), new MenuFrame(Picture, Bar, Base).Full()); BuildBar(); BuildDrills(); BuildFights(); BuildDetail();
        _pick = (_tiles.FirstOrDefault(t => t.It.S.Id == _was && (t.It.D == null || !Done(t.It.D))) ?? _tiles.First(t => t.It.D == Next)).It; Present(_pick); AddChild(new OnKeys(() => { if (_shown is { } it) { _shown = null!; Present(it); } }));
    }

    void BuildBar()
    {
        int done = Drills.All.Count(Done);
        _page.With(MenuParts.Title("Lab").At(Edge, 0, Across(1), Bar - 2), Ui.Label("Try a package, see what each unit did and why, change one rule, and see the difference.", 19, Colors.White).At(X(3), 10), Ui.Label(done == 0 ? "Every drill starts with a package that isn't good enough. Fix it." : $"{done} of {Drills.All.Count} drills solved. Every one starts with a package that isn't good enough.", 18, new("c3ccd3")).At(X(3), 37));
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End }; row.AddThemeConstantOverride("separation", 2); _page.AddChild(row.At(X(12) - Gap - 700 + 12, 0, 700, Bar - 2)); row.With(MenuParts.Tool("Field guide", "F9", GuideScreen.Toggle, "", () => false), MenuParts.Tool("Packages", "F4", PackagesScreen.Toggle, "", () => false), MenuParts.Tool("Tuning", "F10", TuningPanel.Toggle, "", () => false), MenuParts.Tool("Main menu", "Esc", Main.I.ShowMenu, "", () => false));
    }

    /// <summary>A small heading with a line running on to the end of its columns.</summary>
    void Heading(string title, string note, float x, float y, float wide)
    {
        var a = MenuParts.Small(title, Soft, 15); _page.AddChild(a.At(x, y)); float at = x + a.GetCombinedMinimumSize().X + 12; if (note != "") { var b = Ui.Label(note, 17, Ui.Dim); _page.AddChild(b.At(at, y - 2)); at += b.GetCombinedMinimumSize().X + 14; } _page.AddChild(new Hairline(Ui.Line).At(at, y + 11, x + wide - at, 2));
    }

    void BuildDrills()
    {
        const float high = 104, head = 28; int i = 0; float wide = Across(8), w = (wide - Gap * 3) / 4, step = (Floor - Top + 14) / Drills.Chapters.Length;
        for (int c = 0; c < Drills.Chapters.Length; c++)
        {
            var (title, note, ids) = Drills.Chapters[c]; var here = Drills.All.Where(d => ids.Contains(d.Id)).ToList(); if (c == Drills.Chapters.Length - 1) here.AddRange(Drills.All.Where(d => Drills.Chapters.All(x => !x.Ids.Contains(d.Id)))); float y = Top + c * step, each = MathF.Min(w, (wide - Gap * (here.Count - 1)) / Math.Max(1, here.Count)); Heading(title, note, X(0), y, wide);
            for (int k = 0; k < here.Count; k++) { var d = here[k]; Put(new(d.Scenario, d, ++i, Drills.All.Count, "Drill"), X(0) + k * (each + Gap), y + head, each, MathF.Min(high, step - head - 10)); }
        }
    }

    void BuildFights()
    {
        const float high = 74; Row("The campaign", "Played by packages, with nobody steering. Once you have fought one, you can read what the enemy runs.", Campaign.All, Base + 10, "Campaign fight"); Row("Harder fights", Challenges.All.All(Locks.Open) ? "" : Locks.Later, Challenges.All, Base + 118, "Harder fight");
        void Row(string title, string note, IReadOnlyList<Scenario> all, float y, string from) { Heading(title, note, X(0), y, Across(12)); float gap = all.Count > 12 ? 10 : Gap, w = (Across(12) - (all.Count - 1) * gap) / all.Count; for (int i = 0; i < all.Count; i++) Put(new(all[i], null, i + 1, all.Count, from), X(0) + i * (w + gap), y + 25, w, high); }
    }

    void Put(Item it, float x, float y, float w, float h)
    {
        var (b, face) = MenuParts.Plate(it.S.Title, () => Enter(it), w, h); _page.AddChild(b); var t = new Tile(b, face, it, new(x, y, w, h)); _tiles.Add(t); Snap(t); b.MouseEntered += () => { _over = it; _wait = .06f; }; b.MouseExited += () => { if (_over == it) { _over = null; _wait = .22f; } }; var f = ThemeDB.FallbackFont;
        var title = Ui.Label(it.S.Title, it.D != null ? 18 : 17, null, true); title.AddThemeConstantOverride("line_spacing", -2); var no = Ui.Label($"{it.No}", 18, Ui.Dim);
        if (it.D is { } d)
        {
            face.With(no.At(12, 7), title.At(38, 7, w - 50, 48)); var who = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; who.AddThemeConstantOverride("separation", 4); foreach (int team in new[] { 0, 1 }) { if (team == 1) { var vs = Ui.Label("v", 16, Ui.Quiet); vs.SizeFlagsVertical = SizeFlags.ShrinkCenter; who.AddChild(vs); } foreach (var k in it.S.Squads.Where(q => q.Team == team).Select(q => q.Kind).Distinct()) who.AddChild(Ui.Portrait(k, team, 36)); } face.AddChild(who.At(12, h - 46));
            face.Draw += () => { var right = new Vector2(w - 12, h - 20); if (Done(d)) State($"{Best(d)}%", right, Sure(d) ? Ui.Good : Ui.Text, true); else if (d == Next) State("Next", right, Ui.Accent, false); else if (Profile.I.DrillPackage.ContainsKey(d.Id)) State("Begun", right, Ui.Dim, false); };
        }
        else
        {
            // Where there are many the number goes in front of the title, which may then take three lines.
            bool tight = w < 130; if (tight) { title.Text = $"{it.No}  {it.S.Title}"; title.AddThemeFontSizeOverride("font_size", 16); no.Text = ""; } face.With(no.At(10, 3), title.At(tight ? 8 : 10, tight ? 5 : 27, w - 14, h - 28)); float low = tight ? h - 14 : 15; if (it.Shut) foreach (var l in new[] { title, no }) l.AddThemeColorOverride("font_color", MenuParts.Shut);
            face.Draw += () => { var right = new Vector2(w - (tight ? 7 : 10), low); if (it.Shut) MenuParts.Padlock(face, tight ? new(w - 9, 12) : right + new Vector2(-6, 0), Ui.Quiet); else if (Profile.I.Won.Contains(it.S.Id)) State(tight ? "" : "Won", right, Ui.Good, true); else if (Profile.I.LostTo.Contains(it.S.Id)) State("Lost", right, Ui.Bad, false); };
        }
        face.Draw += () => { if (_shown == it) face.DrawRect(new(1, -1, w - 2, 4), Ui.Accent); };
        void State(string s, Vector2 right, Color c, bool tick) { float wide = MenuParts.Width(f, s, 16); face.DrawString(f, new(right.X - wide, right.Y + 6), s, HorizontalAlignment.Left, -1, 16, c); if (tick) IconBtn.Paint(face, Glyph.Tick, new(right.X - wide - 11, right.Y), 5.5f, Ui.Good); }
    }
    /// <summary>Puts a key's edges on whole pixels of the window, or its thin border comes and goes on small screens.</summary>
    void Snap(Tile t) { float k = MenuParts.Px(this); float On(float v) => MathF.Round(v * k) / k; var a = new Vector2(On(t.At.Position.X), On(t.At.Position.Y)); var z = new Vector2(On(t.At.End.X), On(t.At.End.Y)); t.B.CustomMinimumSize = z - a; t.B.Position = a; t.B.Size = z - a; }
    void Refit() { foreach (var t in _tiles) { Snap(t); t.Face.QueueRedraw(); } }
    public override void _EnterTree() => GetViewport().SizeChanged += Refit;
    public override void _ExitTree() => GetViewport().SizeChanged -= Refit;

    void BuildDetail()
    {
        const float own = 62; float top = Picture.End.Y + 14; var card = new PanelContainer(); var pad = new MarginContainer(); foreach (var m in new[] { "left", "right" }) pad.AddThemeConstantOverride("margin_" + m, 12); pad.AddThemeConstantOverride("margin_top", 2); pad.AddThemeConstantOverride("margin_bottom", 8); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 10); _words.SizeFlagsVertical = SizeFlags.ExpandFill; _words.AddThemeConstantOverride("separation", 0);
        var go = _go = MenuParts.Go(() => Enter(_shown), 0, 72, () => _shown.Shut ? ("Locked", Locks.First(_shown.S), false, _no) : (_shown.D is not { } d ? "Open" : Done(d) ? "Open again" : Profile.I.DrillPackage.ContainsKey(d.Id) ? "Carry on" : "Start", "Enter", true, 0)); go.SetMeta("says", "Start"); _page.AddChild((_card = card).At(X(8), top, Across(4), _room = Floor - own - 12 - top)); card.With(pad.With(v.With(_words, go)));
        Own("Your own matchup", "Any units, any packages", () => MatchupCard.Open(this), X(8)); Own("Your own fights", "Draw one, play it, share it", () => MakerScreen.Open(() => new LabHome()), X(10));
        void Own(string name, string about, Action open, float x) { var (b, face) = MenuParts.Plate(name, open, Across(2), own); _page.AddChild(b.At(x, Floor - own, Across(2), own)); face.With(Ui.Label(name, 22).At(16, 5), Ui.Label(about, 17, Ui.Dim.Lightened(.12f)).At(16, 32)); face.Draw += () => { var o = new Vector2(Across(2) - 22 + (b.IsHovered() ? 4 : 0), own / 2 - 9); face.DrawPolyline([o + new Vector2(-4, -8), o + new Vector2(4, 0), o + new Vector2(-4, 8)], b.IsHovered() ? Ui.Accent : Ui.Quiet, 2, true); }; }
        _page.AddChild((_caption = Ui.Label("", 17)).At(Picture.Position.X + 18, Picture.End.Y - 34, Picture.Size.X - 36, 26)); _caption.ClipText = true; _caption.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
    }

    /// <summary>Long words never push the card over the keys below it: the button gets lower first, then the text shorter, and at last the rows.</summary>
    void Settle()
    {
        bool Over() => _card.GetCombinedMinimumSize().Y > _room; if (Over()) _go.CustomMinimumSize = new(0, 56);
        while (Over() && _about.MaxLinesVisible > 2) _about.MaxLinesVisible--; for (int i = _rows.Count - 1; i >= 0 && Over(); i--) _rows[i].MaxLinesVisible = 1;
    }

    /// <summary>Shows one thing in the picture and in words.</summary>
    void Present(Item it)
    {
        if (_shown == it) return; var old = _shown; _shown = it; foreach (var t in _tiles) if (t.It == it || t.It == old) t.Face.QueueRedraw(); foreach (var t in _tiles) MenuParts.Stand(t.B, t.It == it, t.It.Shut); _stage.Show(it.S); _words.Clear(); _rows.Clear(); _go.CustomMinimumSize = new(0, 72); _settle = 2; void Space(float h) => _words.AddChild(new Control { CustomMinimumSize = new(0, h) }); float wide = Across(4) - 60;
        var (state, tint) = it.D is not { } x ? it.Shut ? ("Locked", MenuParts.Shut) : (it.From, Ui.Dim) : Sure(x) ? ("Dependable", Ui.Good) : Done(x) ? ("Goal met", Ui.Good) : x == Next ? (Drills.All.Any(Done) ? "Next drill" : "Start here", Ui.Accent) : ("Not solved yet", Ui.Dim);
        _words.AddChild(new HBoxContainer().With(MenuParts.Small(state, tint).Fill(), Ui.Label($"{(it.D != null ? "Drill " : "")}{it.No} of {it.Of}", 17, Ui.Dim))); _words.AddChild(Ui.Label(it.S.Title, MenuParts.Fit(Ui.Heading, it.S.Title, wide, 34))); Space(4);
        var about = _about = Ui.Label(Macrocraft.Game.Keys.Map.InWords(it.D?.Idea ?? Profile.Spelled(it.S, it.S.Brief)), 18, null, true); about.AddThemeConstantOverride("line_spacing", 0); about.MaxLinesVisible = 4; about.TextOverrunBehavior = TextServer.OverrunBehavior.TrimWordEllipsis; _words.AddChild(about); Space(8); _words.AddChild(new Hairline(Ui.Line)); Space(7);
        if (it.D is { } d) { string goal = LabScreen.GoalText(d); Row("Goal", char.ToUpperInvariant(goal[0]) + goal[1..]); Row("Score", !Done(d) ? "Not met yet." : $"{Best(d)} of 100 varied starts meet it{(Profile.I.DrillRules.TryGetValue(d.Id, out int n) ? $", with {n} {(n == 1 ? "rule" : "rules")}" : "")}.{(Sure(d) ? "" : $" Aim for {Drills.Sturdy * 100:0}.")}"); Row("Prize", $"{(d.Prizes.Length > 1 ? "The packages" : "The package")} {string.Join(" and ", d.Prizes.Select(p => p.Name))}{(Done(d) ? ", now yours" : "")}."); }
        else { Row("Yours", MenuText.Everyone(it.S, 0) + "."); Row("Theirs", Profile.Knows(it.S) ? MenuText.Everyone(it.S, 1) + ". You can read their packages." : MenuText.Everyone(it.S, 1) + "."); }
        _caption.Text = ""; _words.Modulate = new(1, 1, 1, .35f); CreateTween().TweenProperty(_words, "modulate:a", 1f, .1f);
        void Row(string name, string what) { var l = Ui.Label(name, 17, MenuParts.Shut); l.CustomMinimumSize = new(74, 0); l.SizeFlagsVertical = SizeFlags.ShrinkBegin; var t = Ui.Label(what, 17, null, true).Fill(); t.AddThemeConstantOverride("line_spacing", 0); t.MaxLinesVisible = 2; t.TextOverrunBehavior = TextServer.OverrunBehavior.TrimWordEllipsis; var r = new HBoxContainer(); r.AddThemeConstantOverride("separation", 0); _rows.Add(t); _words.AddChild(r.With(l, t)); Space(4); }
    }

    public override void _Process(double dt)
    {
        if ((_wait -= (float)dt) <= 0) Present(_over ?? _pick); if (_settle > 0 && --_settle == 0) Settle(); if (_drawn != _stage.Cover) { _drawn = _stage.Cover; _cover.Visible = _drawn > 0; _cover.QueueRedraw(); }
        // Drills are shown without any package, so the picture gives nothing away and shows the trouble.
        string say = _drawn > .5f ? "" : _shown.D != null ? "Without a package it goes like this." : _stage.Caption.Main; if (MenuParts.Width(ThemeDB.FallbackFont, say, 17) > _caption.Size.X) say = "Nobody is steering. Every squad follows its own package."; if (_caption.Text != say) _caption.Text = say; _no = Mathf.MoveToward(_no, 0, (float)dt * 2.5f); _go.QueueRedraw();
    }
    void Step(Vector2 way) { var at = _tiles.First(t => t.It == (_over ?? _pick)).At.GetCenter(); var to = _tiles.Where(t => (t.At.GetCenter() - at).Dot(way) > 12).MinBy(t => { var d = t.At.GetCenter() - at; return MathF.Abs(d.Dot(way)) + 4 * MathF.Abs(d.Cross(way)); }); if (to == null) return; _over = null; _pick = to.It; Sfx.Play("hover"); Present(_pick); }
    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (Modal.Top != null || e is not InputEventKey { Pressed: true } k) return; Vector2? way = k.Keycode switch { Key.Left => Vector2.Left, Key.Right => Vector2.Right, Key.Up => Vector2.Up, Key.Down => Vector2.Down, _ => null }; if (way is { } w) { GetViewport().SetInputAsHandled(); Step(w); return; }
        if (k.Echo || k.Keycode is not (Key.Enter or Key.KpEnter or Key.Escape)) return; GetViewport().SetInputAsHandled(); if (k.Keycode == Key.Escape) Main.I.ShowMenu(); else { Sfx.Play("click"); Enter(_shown); }
    }
}

/// <summary>Setting up a matchup: who, how many, with which package, where, and what each side is told.</summary>
public static class MatchupCard
{
    public static void Open(Node host) { var x = Matchup.FromJson(Profile.I.Matchup); var m = new Modal("Set up a matchup", null, 1240); var body = new VBoxContainer(); body.AddThemeConstantOverride("separation", 16); m.Body.AddChild(body); Fill(m, body, x); m.On(host); }

    static void Fill(Modal m, VBoxContainer body, Matchup x)
    {
        void Again() { Profile.I.Matchup = x.ToJson(); body.Clear(); Fill(m, body, x); }
        var sides = new HBoxContainer(); sides.AddThemeConstantOverride("separation", 30); body.AddChild(sides);
        foreach (var (name, tint, list, ours) in new[] { ("Your side", Ui.Mine, x.Ours, true), ("Their side", Ui.Theirs, x.Theirs, false) })
        {
            var v = new VBoxContainer { CustomMinimumSize = new(0, 330) }.Fill(); sides.AddChild(v); v.AddChild(Ui.Label(name, 24, tint.Lightened(.3f)));
            foreach (var e in list.ToList())
            {
                var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 8); var kind = Ui.Btn(e.Kind.ToString(), () => Kinds(m, e.Kind, k => { e.Kind = k; Again(); })); kind.CustomMinimumSize = new(146, 0); row.AddChild(Ui.Portrait(e.Kind, ours ? 0 : 1, 44)); var n = new NumberChip(e.Count, 1, Matchup.MaxCount, 1, "", 110); n.Moved += (c, _) => e.Count = (int)c;
                var pkg = Ui.Btn(e.Package?.Name ?? "No package", () => PackagePicker.Open(m, $"Package for {RuleText.TypeNames(e.Kind)}", null, e.Package, p => { e.Package = p; Again(); })).Fitted().Fill(); row.With(n, kind, pkg, new IconBtn(Glyph.Trash, "Remove this squad", () => { list.Remove(e); Again(); }) { Disabled = list.Count == 1 }); v.AddChild(row);
            }
            if (list.Count < Matchup.MaxSquads) v.AddChild(Ui.Btn("+ Add a squad", () => { list.Add(new() { Kind = ours ? UnitKind.Rifle : UnitKind.Brawler, Count = 5 }); Again(); }));
            v.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill }); var flag = ours ? x.OurFlag : x.TheirFlag; v.AddChild(Pair("Captain", Enum.GetValues<Flag>().Where(f => ours || f != Flag.Own).Select(f => (f == Flag.None ? "None" : Flags.Name(f), flag == f, (Action)(() => { if (ours) x.OurFlag = f; else x.TheirFlag = f; Again(); }))).ToArray())); if (x.OurFlag != Flag.None || x.TheirFlag != Flag.None) v.AddChild(Ui.Label(flag == Flag.None ? " " : Flags.Says(flag, ours), 17, Ui.Dim)); /* On both sides, or their rows no longer stand level. */ var now = ours ? x.OurOrder : x.TheirOrder; v.AddChild(Pair("Told to", [("Attack", now == LabOrder.Attack, () => { if (ours) x.OurOrder = LabOrder.Attack; else x.TheirOrder = LabOrder.Attack; Again(); }), ("Stay where they are", now == LabOrder.LeftAlone, () => { if (ours) x.OurOrder = LabOrder.LeftAlone; else x.TheirOrder = LabOrder.LeftAlone; Again(); })]));
        }
        body.AddChild(Ui.Label("Ground", 24)); var maps = new HBoxContainer(); maps.AddThemeConstantOverride("separation", 14); body.AddChild(maps); foreach (var g in Enum.GetValues<Ground>()) maps.AddChild(Map(g, x.Ground == g, () => { x.Ground = g; Again(); }));
        bool still = x.OurOrder == LabOrder.LeftAlone && x.TheirOrder == LabOrder.LeftAlone; var go = MenuParts.Go(() => { Profile.I.Matchup = x.ToJson(); Profile.Save(); m.Close(); Main.I.Show(new LabScreen(Linked(x))); }, 260, 56, () => ("Run it", "Enter", !still, 0), 28); go.SetMeta("says", "Run it"); go.Disabled = still; var why = Ui.Label(still ? "Somebody has to attack." : "", 18, Ui.Bad).Fill(); why.HorizontalAlignment = HorizontalAlignment.Right; var end = new HBoxContainer(); end.AddThemeConstantOverride("separation", 16); body.AddChild(end.With(why, go));
    }
    /// <summary>Points saved packages back at the player's own, so edits in the lab reach them.</summary>
    static LabFight Linked(Matchup x) { foreach (var e in x.Ours.Concat(x.Theirs)) if (e.Package is { } p && Profile.Mine.Find(q => q.Name == p.Name) is { } mine) e.Package = mine; return x.Build(); }

    public static Control Pair(string? label, (string S, bool On, Action Go)[] opts)
    {
        var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 4); if (label != null) { var l = Ui.Label(label, 18, Ui.Dim); l.CustomMinimumSize = new(82, 0); l.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; h.AddChild(l); } foreach (var (s, on, go) in opts) { var b = Ui.Btn(s, go, 17); if (on) Skin.On(b); h.AddChild(b); } return h;
    }
    static void Kinds(Node host, UnitKind now, Action<UnitKind> got)
    {
        var m = new Modal("Which kind of unit?", null, 980); var g = new GridContainer { Columns = 2 }; g.AddThemeConstantOverride("h_separation", 10); m.Body.AddChild(g);
        foreach (var (k, s) in new[] { (UnitKind.Rifle, "Shoots from range. Reloads slowly until it moves."), (UnitKind.Brawler, "Tough, up close. Hits harder when the target is attacked from several sides."), (UnitKind.Lobber, "Lobs slow shells that hit everyone where they land."), (UnitKind.Runner, "Fast and fragile."), (UnitKind.Shieldbearer, "Its shield stops most of what hits it from the front."), (UnitKind.Decoy, "Harmless. Rules mistake it for a badly hurt lobber."), (UnitKind.Keg, "Blows up when it touches an enemy or is shot down, and hurts both sides."), (UnitKind.Harpooner, "Throws a hook that drags the first enemy it hits back to it."), (UnitKind.Medic, "Mends one friend at a time, faster the longer it stays with them, until its bandages run out."), (UnitKind.Jammer, "Raises a field that switches off every package inside it, on both sides.") }) { var b = Modal.Choice(k.ToString(), s, () => { m.Close(); got(k); }, k == now, null, k).Fill(); g.AddChild(b); } m.On(host);
    }
    static Control Map(Ground g, bool on, Action a)
    {
        var (w, h, walls) = Matchup.Layout(g); var b = new Button { CustomMinimumSize = new(250, 170), FocusMode = Control.FocusModeEnum.None }; b.SetMeta("says", Matchup.GroundName(g)); b.AddThemeStyleboxOverride("normal", Ui.Box(on ? Ui.Lit : Ui.Raised, 4, 5, on ? Ui.Accent : Ui.Line)); b.Pressed += () => { Sfx.Play("click"); a(); };
        b.Draw += () =>
        {
            float k = 120f / 32, x0 = (b.Size.X - w * k) / 2, y0 = 10 + (120 - h * k) / 2; b.DrawRect(new(x0, y0, w * k, h * k), new("5d6349")); foreach (var q in walls) b.DrawRect(new(x0 + q.X * k, y0 + q.Y * k, q.W * k, q.H * k), new("37352f")); float f = (g == Ground.Small ? 7 : 11) * k; b.DrawCircle(new(x0 + f, y0 + h * k / 2), 7, Ui.Mine); b.DrawCircle(new(x0 + w * k - f, y0 + h * k / 2), 7, Ui.Theirs);
            b.DrawString(ThemeDB.FallbackFont, new(0, b.Size.Y - 14), Matchup.GroundName(g), HorizontalAlignment.Center, b.Size.X, 18, on ? Ui.Accent : Ui.Text);
        }; return b;
    }
}
