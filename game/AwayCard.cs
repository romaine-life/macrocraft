using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>After a win: a small moving picture of the squad the player saw least, with a line about the rule that did the work. Clicking it opens the replay there.</summary>
public partial class AwayCard : VBoxContainer
{
    const float Wide = ResultCard.Wide, Tall = 226;
    readonly BattleScreen _b; readonly CancellationTokenSource _stop = new(); readonly Task<Away?> _find; readonly Picture _pic; readonly RichTextLabel _text; readonly ulong _since = Time.GetTicksMsec(); bool _told;

    /// <summary>Puts the picture on the result of a win, where the table about each squad stood, and folds that away. The room for the picture is there from the start, so nothing jumps when it comes.</summary>
    public static void Into(VBoxContainer card, BattleScreen b)
    {
        if (card.GetChildren().OfType<EndPanel.Squads>().FirstOrDefault() is not { } table) return;
        if (b.MayHaveMissed) { var pic = new AwayCard(b); card.AddChild(pic); card.MoveChild(pic, table.GetIndex()); } var fold = new Fold("Details", table, "What each squad did, in numbers"); card.AddChild(fold); card.MoveChild(fold, table.GetIndex());
    }

    AwayCard(BattleScreen b)
    {
        _b = b; _find = b.FindAway(_stop.Token); AddThemeConstantOverride("separation", 8); SizeFlagsVertical = SizeFlags.ShrinkBegin;
        _text = new() { BbcodeEnabled = true, ScrollActive = false, FitContent = true, CustomMinimumSize = new(Wide, 74), MouseFilter = MouseFilterEnum.Ignore }; _text.AddThemeFontSizeOverride("normal_font_size", 18);
        this.With(_pic = new Picture(b) { CustomMinimumSize = new(Wide, Tall) }, _text);
    }
    public override void _ExitTree() => _stop.Cancel();
    public override void _Process(double d)
    {
        if (_told || !_find.IsCompleted) return; _told = true; if (_find.Exception?.GetBaseException() is { } e and not System.OperationCanceledException) GD.PushError(e.ToString());
        if (!_find.IsCompletedSuccessfully || _find.Result is not { } a) { Visible = false; return; }
        _text.Text = $"{(a.Lead == "" ? "" : $"[color=#{Ui.Accent.ToHtml(false)}]{a.Lead}[/color] ")}{a.Line}{(a.Without == "" ? "" : $" [color=#{Grid.Soft.ToHtml(false)}]{a.Without}[/color]")}"; _text.Modulate = Colors.Transparent; CreateTween().TweenProperty(_text, "modulate:a", 1f, .25f); _pic.Show(a);
        if (Main.Auto != null) GD.Print($"auto: away: {a.Text} [{a.Credit}, frames {a.From} to {a.To}, on screen {a.Seen:P0} of it and {a.SeenInAll:P0} of the fight, known after {Time.GetTicksMsec() - _since} ms]");
    }

    /// <summary>The seconds themselves, over and over, on a small table of their own.</summary>
    sealed partial class Picture : Control
    {
        readonly BattleScreen _b; readonly SubViewport _port = new() { OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible, HandleInputLocally = false }; readonly Marks _marks; BattleView? _view; Away? _a; int _at; double _acc; Frame _prev = null!, _now = null!; bool _snap, _close; float _shade = 1, _still; Vector2 _was;
        public Picture(BattleScreen b)
        {
            _b = b; ClipContents = true; var box = new SubViewportContainer { Stretch = true, MouseFilter = MouseFilterEnum.Ignore }; box.AddChild(_port); AddChild(box.Full()); AddChild((_marks = new(this)).Full()); AddChild(new SteelFrame(-1).Full());
            MouseEntered += _marks.QueueRedraw; MouseExited += _marks.QueueRedraw;
        }
        public void Show(Away a) { _a = a; MouseDefaultCursorShape = CursorShape.PointingHand; TooltipText = "Watch it in the replay"; }
        public override void _GuiInput(InputEvent e) { if (_a != null && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { AcceptEvent(); Sfx.Play("click"); _b.WatchAway(_a); } }

        public override void _Process(double delta)
        {
            if (_a is not { } a || !IsVisibleInTree()) return; float dt = (float)Math.Min(delta, .1);
            if (_view == null)
            {
                // Setting a table takes a moment. That must not be felt while the last blow is shown or the result is still on its way in, so it waits until it stands still. Enter works before it, during it and after it.
                var at = GlobalPosition; bool rests = at == _was && at.X < GetViewportRect().Size.X; _was = at; if ((_still = rests ? _still + dt : 0) < .12f) return;
                ulong t = Time.GetTicksUsec(); _port.AddChild(_view = new BattleView()); _view.SetUp(_b.Sc); _view.PackageTint = _b.View.PackageTint; Again(); _close = _now.Units.Any(u => u.Id == a.Eye && Words.Close(u.Kind, _b.World.T)); if (Main.Auto != null) GD.Print($"auto: away: table set in {(Time.GetTicksUsec() - t) / 1000f:0.0} ms"); return;
            }
            float speed = Profile.Tuning.GameSpeed; _acc += dt * speed; while (_acc >= World.Dt) { _acc -= World.Dt; if (_at >= a.To) { Again(); break; } _prev = _now; _now = _b.Rec.Frames[++_at]; _view.Play(_now, false); }
            Look(dt); _view.Selected.Clear(); foreach (var u in _now.Units) if (a.Members.Contains(u.Id)) _view.Selected.Add(u.Id);
            _view.Draw(_prev, _now, (float)Math.Clamp(_acc / World.Dt, 0, 1), dt * speed, true); _shade = Math.Clamp(1 - Math.Min(_at - a.From, a.To - _at) / 9f, 0, 1); _marks.QueueRedraw();
        }
        void Again() { _at = _a!.From; _acc = 0; _snap = true; _prev = _now = _b.Rec.Frames[_at]; _view!.Reset(); _view.LayOut(_b.Rec, _at, true); }

        /// <summary>The squad, and whoever is close enough to be fighting it.</summary>
        void Look(float dt)
        {
            float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f; void Take(V2 p) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y); }
            var us = _now.Units.Where(u => _a!.Members.Contains(u.Id)).Select(u => u.Pos).ToList(); if (us.Count == 0) return; foreach (var p in us) Take(p); foreach (var u in _now.Units) if (u.Team == 1 && us.Any(p => V2.Distance(p, u.Pos) < 7)) Take(u.Pos);
            float aspect = Size.X / Math.Max(1, Size.Y), z = Math.Clamp(Math.Max((x1 - x0 + 2.6f) / (.74f * aspect), (y1 - y0 + 2.4f) / .78f), 7.5f, 17); var c = new Vector2((x0 + x1) / 2, (y0 + y1) / 2 + (y1 - y0) * .04f); float s = _snap ? 1 : 1 - MathF.Exp(-dt * 2.2f); _snap = false;
            _view!.Focus = _view.Focus.Lerp(c, s); _view.Zoom = Mathf.Lerp(_view.Zoom, z, s);
        }

        /// <summary>Health, who is following the rule, the clock, and how far along it is. Dark at both ends, so that the jump back to the beginning is not seen.</summary>
        sealed partial class Marks : Control
        {
            readonly Picture _p; public Marks(Picture p) { _p = p; MouseFilter = MouseFilterEnum.Ignore; }
            static bool Follows(in UnitFrame u, Away a) => a.Rule != null && ReferenceEquals(u.Package, a.Package) && u.Rule >= 0 && a.Package![u.Part] is { } rules && u.Rule < rules.Count && WhileAway.Alike(rules[u.Rule], a.Rule);
            public override void _Draw()
            {
                var all = new Rect2(Vector2.Zero, Size); if (_p._a is not { } a || _p._view is not { } view || _p._now == null) { DrawRect(all, Ui.Ink); return; }
                int now = 0; foreach (var u in _p._now.Units)
                {
                    if (u.Kind.IsBuilding() || view.At(u.Id) is not { } at) continue; var p = view.Cam.UnprojectPosition(at + new Vector3(0, Models.Above, 0)); float w = 10 + u.Radius * 18, share = u.Hp / u.MaxHp;
                    // Whoever is following the rule in the line right now.
                    if (a.Members.Contains(u.Id) && Follows(u, a)) { now++; DrawColoredPolygon([new(p.X - 5, p.Y - 11), new(p.X + 5, p.Y - 11), new(p.X, p.Y - 4)], Ui.Accent); }
                    if (share >= .999f) continue; DrawRect(new(p.X - w / 2 - 1, p.Y - 1, w + 2, 5), new(0, 0, 0, .75f)); DrawRect(new(p.X - w / 2, p.Y, w * share, 3), u.Team == 0 ? Ui.Good.Lerp(Ui.Bad, 1 - Math.Min(1, share * 1.6f)) : Ui.Theirs);
                }
                var font = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; if (now > 0) { string s = $"{Words.Short(a.Rule!, _p._close)}  ×{now}"; float sw = font.GetStringSize(s, HorizontalAlignment.Left, -1, Grid.Small).X; DrawRect(new(8, Size.Y - 34, sw + 12, 23), new(0, 0, 0, .6f)); DrawString(font, new(14, Size.Y - 17), s, HorizontalAlignment.Left, -1, Grid.Small, Ui.Accent); }
                if (_p._shade > 0) DrawRect(all, Ui.Ink with { A = _p._shade }); bool over = all.HasPoint(GetLocalMousePosition());
                string t = Hud.Clock(_p._now.Tick * World.Dt); float tw = font.GetStringSize(t, HorizontalAlignment.Left, -1, Grid.Small).X; DrawRect(new(Size.X - tw - 18, 8, tw + 10, 22), new(0, 0, 0, .55f)); DrawString(font, new(Size.X - tw - 13, 24), t, HorizontalAlignment.Left, -1, Grid.Small, Ui.Text);
                DrawRect(new(0, Size.Y - 3, Size.X, 3), new(0, 0, 0, .6f)); DrawRect(new(0, Size.Y - 3, Size.X * (_p._at - a.From) / Math.Max(1, a.To - a.From), 3), Ui.Accent); if (over) DrawRect(all.Grow(-1), Ui.Accent, false, 2);
            }
        }
    }

    /// <summary>A thin line to click on, and what is folded away under it.</summary>
    sealed partial class Fold : Button
    {
        readonly string _says; public Fold(string says, Control under, string tip)
        {
            _says = says; under.Visible = false; ToggleMode = true; FocusMode = FocusModeEnum.None; TooltipText = tip; CustomMinimumSize = new(0, 25); MouseDefaultCursorShape = CursorShape.PointingHand; MenuParts.Bare(this); SetMeta("says", says);
            ButtonDown += () => Sfx.Play("click"); MouseEntered += () => { Sfx.Play("hover"); QueueRedraw(); }; MouseExited += QueueRedraw; Toggled += on => { under.Visible = on; QueueRedraw(); };
        }
        public override void _Draw()
        {
            var c = IsHovered() ? Ui.Text : MenuParts.Steel; float x = Size.X - 7, y = 15, up = ButtonPressed ? -1 : 1; DrawLine(new(0, .5f), new(Size.X, .5f), Ui.Line); DrawString(MenuParts.Caps, new(0, 20), _says.ToUpperInvariant(), HorizontalAlignment.Left, -1, 14, c);
            DrawPolyline([new(x - 5, y - 2.5f * up), new(x, y + 2.5f * up), new(x + 5, y - 2.5f * up)], c, 1.8f, true);
        }
    }
}
