using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Replay controls, with the whole fight drawn as the balance of strength over time.</summary>
public partial class ReplayBar : PanelContainer
{
    readonly BattleScreen _b; readonly List<(Button B, float S)> _speeds = new(); Button _play = null!, _watch = null!, _saw = null!, _turn = null!; Label _clock = null!, _why = null!;
    public ReplayBar(BattleScreen b) => _b = b;
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide); OffsetLeft = Grid.MidLeft; OffsetRight = -Grid.Edge - Grid.CardWide - Grid.Gap; OffsetBottom = -Grid.Foot; OffsetTop = -Grid.Foot - Grid.Tall; Fill(); AddChild(new OnKeys(Fill));
    }
    Control? _in;
    void Fill()
    {
        _in?.Free(); _speeds.Clear(); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 6); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 7); _why = Ui.Label("", 17); _why.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; _why.ClipText = true; _why.CustomMinimumSize = new(0, 24); _why.VerticalAlignment = VerticalAlignment.Center; _put = default; AddChild(_in = v.With(row, _why, new Timeline(_b) { SizeFlagsVertical = SizeFlags.ExpandFill }, new PackageStrip(_b)));
        row.With(new IconBtn(Glyph.StepBack, $"Step back ({Keys.Map.Cap("back")}). With Shift, a second at a time.", () => _b.Step(-3), 40), _play = Ui.Btn("Pause", _b.PlayPause, 16), new IconBtn(Glyph.StepOn, $"Step forward ({Keys.Map.Cap("on")}). With Shift, a second at a time.", () => _b.Step(3), 40)); _play.CustomMinimumSize = new(82, 0);
        foreach (var (s, t) in new[] { (.25f, "¼"), (.5f, "½"), (1f, "1"), (2f, "2"), (4f, "4") }) { var x = Ui.Btn(t, () => _b.SetSpeed(s), 16, "Speed"); row.AddChild(x); _speeds.Add((x, s)); }
        row.With(_clock = Ui.Label("", 16, Ui.Dim).Fill()); _clock.HorizontalAlignment = HorizontalAlignment.Center;
        row.With(_saw = Ui.Btn("What you saw", () => _b.View.OnlySeen = !_b.View.OnlySeen, 16, "Hides whatever your side could not see at the time."), _watch = Ui.Btn("Follow the fight", () => { _b.Watching = !_b.Watching; _b.Follow = 0; }, 16, "Keeps the camera on the fighting. Click a unit to follow that one."), _turn = Ui.Btn("Where it turned", _b.GoToTurn, 16, $"Jump to the moment that decided it ({Keys.Map.Cap("turned")})."));
    }
    // Also while the mouse is on it, or a button just pressed would look as if nothing happened.
    static void Light(Button b, bool on) { foreach (string s in new[] { "font_color", "font_hover_color", "font_focus_color", "font_hover_pressed_color" }) if (on) b.AddThemeColorOverride(s, Ui.Accent); else b.RemoveThemeColorOverride(s); }
    string? _moment; (int At, Story? Of) _said; (string Says, float Room) _put;
    /// <summary>As many of its sentences as there is room for, in smaller letters if need be. Pointing at it shows everything the result said.</summary>
    void Put(string says)
    {
        float room = _why.Size.X; if (_put == (says, room)) return; _put = (says, room); var f = _why.GetThemeFont("font");
        while (MenuParts.Width(f, says, 15) > room && says.LastIndexOf(". ") is var end and > 0) says = says[..(end + 1)]; _why.Text = says; _why.AddThemeFontSizeOverride("font_size", MarkArt.Fit(f, says, room));
    }
    public void Tick()
    {
        _play.Text = _b.Paused ? "Play" : "Pause"; _turn.Text = _b.ChanceWords == null ? "Where it turned" : "Last chance"; foreach (var (b, s) in _speeds) Light(b, s == _b.Speed); Light(_watch, _b.Watching); Light(_saw, _b.View.OnlySeen); float t = _b.ClockTick * World.Dt, all = _b.EndTick * World.Dt; _clock.Text = $"{Hud.Clock(t)} of {Hud.Clock(all)}";
        // At the marked moment, what happened in it. Before and after, the first thing the result said.
        _why.Visible = _b.Story is { Lines.Count: > 0 }; if (_why.Visible) { bool here = _b.ReplayAt >= _b.TurnedAt - 30 && _b.ReplayAt <= _b.TurnedAt + 120; if (_said != (_b.TurnedAt, _b.Story)) { _said = (_b.TurnedAt, _b.Story); _moment = TurnWords.Say(_b.Rec, _b.TurnedAt, _b.Story!.Won ? 1 : 0); if (_moment == "") _moment = _b.Story.AtTurn; } Put((_b.NearChance ? _b.ChanceWords : here ? (_b.ChanceWords == null ? "It turned here. " : "One key press no longer wins. ") + _moment : _b.WonWords ?? _b.Story!.Lines[0]) ?? ""); _why.AddThemeColorOverride("font_color", here || _b.NearChance ? Ui.Accent : Grid.Soft); _why.TooltipText = string.Join("\n", _b.Story!.Lines); _why.MouseFilter = MouseFilterEnum.Pass; }
    }

    sealed partial class Timeline : Drawn
    {
        Vector2[] _line = []; List<(float X, bool Ours)> _deaths = new(); (Vector2 Size, Frame? Last) _for; bool _held; /* Another ending can be just as long, but never has the same last frame. */ public Timeline(BattleScreen b) : base(b) { TooltipText = "Click or drag to go to any moment."; }
        float X(int i) => i / (float)Math.Max(1, B.Rec.Frames.Count - 1) * Size.X;
        void Go(float x) { bool play = !B.Paused; B.Seek((int)(Math.Clamp(x / Size.X, 0, 1) * (B.Rec.Frames.Count - 1))); B.Paused = !play; }
        public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { _held = b.Pressed; if (_held) Go(b.Position.X); AcceptEvent(); } else if (e is InputEventMouseMotion m) { At = m.Position; if (_held) Go(m.Position.X); } }
        public override void _Draw()
        {
            var fr = B.Rec.Frames; float h = Size.Y;
            if (_for != (Size, fr[^1]))
            {
                _for = (Size, fr[^1]); int n = (int)Math.Max(2, Size.X / 2); _line = new Vector2[n]; for (int i = 0; i < n; i++) { var f = fr[(int)(i / (n - 1f) * (fr.Count - 1))]; float s = f.Strength0 + f.Strength1 <= 0 ? .5f : f.Strength0 / (f.Strength0 + f.Strength1); _line[i] = new(i / (n - 1f) * Size.X, h * s); }
                _deaths = fr.SelectMany((f, i) => f.Events.Where(e => e.Kind == EvKind.Death).Select(e => (X(i), e.Other == 0))).ToList();
            }
            DrawRect(new(Vector2.Zero, Size), Ui.Theirs.Darkened(.45f)); DrawColoredPolygon([.. _line, new(Size.X, 0), Vector2.Zero], Ui.Mine.Darkened(.35f)); DrawPolyline(_line, new(1, 1, 1, .55f), 1.2f, true); DrawLine(new(0, h / 2), new(Size.X, h / 2), new(1, 1, 1, .22f), 1);
            foreach (var (x, ours) in _deaths) DrawRect(new(x - 1, ours ? 0 : h - 9, 2, 9), (ours ? Ui.MinePale : Ui.TheirsPale).Lightened(.4f));
            float turn = X(B.TurnedAt), at = X(B.ReplayAt); DrawLine(new(turn, 0), new(turn, h), Ui.Accent, 2); bool right = turn > Size.X - 90;
            // With many squads the balance is only as high as one line of text. The words stay inside it, on a dark edge, since every death leaves a stroke there.
            string mark = B.ChanceWords == null ? "it turned" : "last chance"; var spot = new Vector2(turn + (right ? -7 - Wide(mark, Grid.Small) : 7), MathF.Max(h - 14, MathF.Min(h - 4, 15))); DrawStringOutline(Face(Grid.Small), spot, mark, HorizontalAlignment.Left, -1, Grid.Small, 6, Ui.Ink with { A = .85f }); Text(spot, mark, Grid.Small, Ui.Accent);
            DrawRect(new(at - 1.5f, -3, 3, h + 6), Colors.White); DrawColoredPolygon([new(at - 6, -4), new(at + 6, -4), new(at, 4)], Colors.White); DrawRect(new(Vector2.Zero, Size), Ui.Line, false, 1);
            if (At.X >= 0) { DrawLine(new(At.X, 0), new(At.X, h), new(1, 1, 1, .4f), 1); Text(new(Math.Clamp(At.X, 20, Size.X - 20), 15), Hud.Clock(At.X / Size.X * fr[^1].Tick * World.Dt), Grid.Small, Colors.White, -1, HorizontalAlignment.Center); }
        }
    }
}

/// <summary>Where the command card is during a fight: what to do with the moment being watched.</summary>
public partial class ReplayActions : PanelContainer
{
    readonly BattleScreen _b; public ReplayActions(BattleScreen b) => _b = b;
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight); OffsetLeft = -Grid.Edge - Grid.CardWide; OffsetRight = -Grid.Edge; OffsetBottom = -Grid.Foot; OffsetTop = -Grid.Foot - Grid.Tall; Fill(); AddChild(new OnKeys(Fill));
    }
    Control? _in;
    void Fill()
    {
        _in?.Free(); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 8); var row = new HBoxContainer(); var take = Ui.Btn($"Take over from here ({Keys.Map.Cap("takeover")})", _b.TakeOver, 20, "The fight goes back to this moment, paused, with everyone where they stand.");
        AddChild(_in = v.With(take, Ui.Label("Play on from this moment. It's practice, so a win doesn't count.", 17, Grid.Soft, true), new Control { SizeFlagsVertical = SizeFlags.ExpandFill }, row.With(Ui.Btn($"{_b.AgainSays ?? "Retry"} ({Keys.Map.Cap("restart")})", _b.Retry, 16).Fill(), Ui.Btn("Open in lab", () => Main.I.Show(LabScreen.FromBattle(_b)), 16).Fill(), Ui.Btn("Leave", Main.I.Leave, 16).Fill())));
    }
}
