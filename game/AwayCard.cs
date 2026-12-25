using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>After a win: a small moving picture of the squad the player saw least, with a line about the rule that did the work. Clicking it opens the replay there.</summary>
public partial class AwayCard : VBoxContainer
{
    const int Wide = 460, Tall = 216;
    readonly BattleScreen _b; readonly CancellationTokenSource _stop = new(); readonly Task<Away?> _find; readonly Picture _pic; readonly RichTextLabel _text; readonly ulong _since = Time.GetTicksMsec(); bool _told;

    /// <summary>Puts the picture beside what the result says, and the table about each squad behind a button. The room for the picture is there from the start, so nothing jumps when it comes.</summary>
    /// <param name="card">Everything on the result except its buttons.</param>
    public static void Beside(VBoxContainer card, BattleScreen b)
    {
        var parts = card.GetChildren().ToList(); if (parts.OfType<EndPanel.Squads>().FirstOrDefault() is not { } table) return;
        var words = new VBoxContainer().Fill(); words.AddThemeConstantOverride("separation", 12); foreach (var k in parts) { card.RemoveChild(k); if (k != table) words.AddChild(k); }
        table.Visible = false; Button more = null!; more = Ui.Btn("Details", () => { table.Visible = !table.Visible; more.Text = table.Visible ? "Hide details" : "Details"; }, 17); more.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        words.With(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore }, more); var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 24); row.AddChild(words);
        if (b.MayHaveMissed)
        {
            // The first line has half the width now, so the facts in it may need two.
            card.CustomMinimumSize = new(1000, 0); row.AddChild(new AwayCard(b)); if (parts[0] is HBoxContainer head) foreach (var l in head.GetChildren().OfType<Label>().Skip(1)) l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        card.With(row, table);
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
        readonly BattleScreen _b; readonly SubViewport _port = new() { OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible, HandleInputLocally = false }; readonly Marks _marks; BattleView? _view; Away? _a; int _at; double _acc; Frame _prev = null!, _now = null!; bool _snap, _close; float _shade = 1;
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
                // Setting a table takes a moment, so that happens once the card is up and has been drawn. Enter works before it, during it and after it.
                ulong t = Time.GetTicksUsec(); _port.AddChild(_view = new BattleView()); _view.SetUp(_b.Sc); _view.PackageTint = _b.View.PackageTint; Again(); _close = _now.Units.Any(u => u.Id == a.Eye && Words.Close(u.Kind, _b.World.T)); if (Main.Auto != null) GD.Print($"auto: away: table set in {(Time.GetTicksUsec() - t) / 1000f:0.0} ms"); return;
            }
            float speed = Profile.Tuning.GameSpeed; _acc += dt * speed; while (_acc >= World.Dt) { _acc -= World.Dt; if (_at >= a.To) { Again(); break; } _prev = _now; _now = _b.Rec.Frames[++_at]; _view.Play(_now, false); }
            Look(dt); _view.Selected.Clear(); foreach (var u in _now.Units) if (a.Members.Contains(u.Id)) _view.Selected.Add(u.Id);
            _view.Draw(_prev, _now, (float)Math.Clamp(_acc / World.Dt, 0, 1), dt * speed, true); _shade = Math.Clamp(1 - Math.Min(_at - a.From, a.To - _at) / 9f, 0, 1); _marks.QueueRedraw();
        }
        void Again() { _at = _a!.From; _acc = 0; _snap = true; _prev = _now = _b.Rec.Frames[_at]; _view!.Reset(); }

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
                    if (u.Kind.IsBuilding() || view.At(u.Id) is not { } at) continue; var p = view.Cam.UnprojectPosition(at + new Vector3(0, 1.35f, 0)); float w = 10 + u.Radius * 18, share = u.Hp / u.MaxHp;
                    // Whoever is following the rule in the line right now.
                    if (a.Members.Contains(u.Id) && Follows(u, a)) { now++; DrawColoredPolygon([new(p.X - 5, p.Y - 11), new(p.X + 5, p.Y - 11), new(p.X, p.Y - 4)], Ui.Accent); }
                    if (share >= .999f) continue; DrawRect(new(p.X - w / 2 - 1, p.Y - 1, w + 2, 5), new(0, 0, 0, .75f)); DrawRect(new(p.X - w / 2, p.Y, w * share, 3), u.Team == 0 ? Ui.Good.Lerp(Ui.Bad, 1 - Math.Min(1, share * 1.6f)) : Ui.Theirs);
                }
                var font = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; if (now > 0) { string s = $"{Words.Short(a.Rule!.Do, _p._close)}  ×{now}"; float sw = font.GetStringSize(s, HorizontalAlignment.Left, -1, Grid.Small).X; DrawRect(new(8, Size.Y - 34, sw + 12, 23), new(0, 0, 0, .6f)); DrawString(font, new(14, Size.Y - 17), s, HorizontalAlignment.Left, -1, Grid.Small, Ui.Accent); }
                if (_p._shade > 0) DrawRect(all, Ui.Ink with { A = _p._shade }); bool over = all.HasPoint(GetLocalMousePosition());
                string t = Hud.Clock(_p._now.Tick * World.Dt); float tw = font.GetStringSize(t, HorizontalAlignment.Left, -1, Grid.Small).X; DrawRect(new(Size.X - tw - 18, 8, tw + 10, 22), new(0, 0, 0, .55f)); DrawString(font, new(Size.X - tw - 13, 24), t, HorizontalAlignment.Left, -1, Grid.Small, Ui.Text);
                DrawRect(new(0, Size.Y - 3, Size.X, 3), new(0, 0, 0, .6f)); DrawRect(new(0, Size.Y - 3, Size.X * (_p._at - a.From) / Math.Max(1, a.To - a.From), 3), Ui.Accent); if (over) DrawRect(all.Grow(-1), Ui.Accent, false, 2);
            }
        }
    }
}
