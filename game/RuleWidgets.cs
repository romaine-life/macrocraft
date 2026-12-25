using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The few looks the lab, the packages and the tuning panel share, all taken from the theme.</summary>
public static class Skin
{
    /// <summary>The theme's metal plate, with as much room inside as is asked for.</summary>
    public static StyleBox Plate(float pad) { var b = (StyleBox)Ui.Theme.GetStylebox("panel", "PanelContainer").Duplicate(); b.SetContentMarginAll(pad); return b; }
    /// <summary>Shows that this one of several choices is on, exactly as the theme shows a pressed key.</summary>
    public static T On<T>(T b) where T : Button { b.AddThemeStyleboxOverride("normal", Ui.Theme.GetStylebox("pressed", "Button")); b.AddThemeColorOverride("font_color", Ui.Accent); return b; }
    static FontVariation? _strong;
    /// <summary>The title of a pane: small, spaced capitals, so it names the pane without competing with what is in it.</summary>
    public static Label Cap(string s) => MenuParts.Small(s, MenuParts.Steel, 17);
    /// <summary>The same letters, heavier: what a rule does, as against when.</summary>
    public static Font Strong => _strong ??= new() { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = .55f };
}

/// <summary>The strip along the top of a page, as on the main menu: its name and what it is about on the left, and quiet words that lead elsewhere on the right.</summary>
public partial class PageBar : Control
{
    readonly HBoxContainer _row = new();
    public PageBar(float tall, string name, float left, float right, Control[] about, params Button[] tools)
    {
        CustomMinimumSize = new(0, tall); SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); OffsetBottom = tall; var mark = MenuParts.Title(name, tall > 70 ? 34 : 26); mark.SizeFlagsVertical = SizeFlags.ShrinkCenter; /* What the page is about starts under the fourth column, as on the main menu. */ if (tall > 70) mark.CustomMinimumSize = new(3 * (MenuScreen.Cell + MenuScreen.Gap) - 24, 0); _row.AddThemeConstantOverride("separation", 2);
        AddChild(_row.Full()); _row.OffsetLeft = left; _row.OffsetRight = -right + 12; _row.OffsetBottom = -2;
        // Such a page stands in the middle of a window of another shape, and its name stands over it.
        if (tall > 70) { AnchorTop = AnchorBottom = .5f; OffsetTop = -MenuScreen.Tall / 2; OffsetBottom = OffsetTop + tall; _row.AnchorLeft = _row.AnchorRight = .5f; _row.OffsetLeft -= MenuScreen.Wide / 2; _row.OffsetRight += MenuScreen.Wide / 2; }
        _row.With(mark, new Control { CustomMinimumSize = new(20, 0) }); foreach (var a in about) { a.SizeFlagsVertical = SizeFlags.ShrinkCenter; _row.AddChild(a); } _row.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore }.Fill()); _row.With(tools); MouseFilter = MouseFilterEnum.Ignore;
    }
    public override void _Draw() { Color a = new("1a2127"), b = new("0f1418"); float w = Size.X, h = Size.Y; DrawPolygon([new(0, 0), new(w, 0), new(w, h), new(0, h)], [a, a, b, b]); DrawLine(new(0, h - .5f), new(w, h - .5f), Ui.Line); DrawLine(new(0, h + .5f), new(w, h + .5f), new(0, 0, 0, .5f)); }
}

/// <summary>The steel edge of a live picture, with heavier corners, as on the main menu.</summary>
public partial class SteelFrame : Control
{
    /// <summary>How far the corners stand outside the picture. Negative inside something that cuts off whatever sticks out.</summary>
    readonly float _out; public SteelFrame(float stand = 2) { _out = stand; MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw()
    {
        var p = new Rect2(Vector2.Zero, Size); if (_out > 0) { DrawRect(p.Grow(.5f), new("5a6b78"), false); DrawRect(p.Grow(-1), new(0, 0, 0, .6f), false); } const float l = 28;
        foreach (float x in new[] { -_out, p.End.X + _out }) foreach (float y in new[] { -_out, p.End.Y + _out }) { float dx = x < p.GetCenter().X ? 1 : -1, dy = y < p.GetCenter().Y ? 1 : -1; DrawRect(new Rect2(x - dx, y - dy, l * dx, 3 * dy).Abs(), MenuParts.Steel); DrawRect(new Rect2(x - dx, y - dy, 3 * dx, l * dy).Abs(), MenuParts.Steel); }
    }
}

/// <summary>A slider small enough to sit inside a sentence: the number is on it, and dragging or the wheel changes it.</summary>
public partial class NumberChip : Control
{
    readonly float _min, _max, _step; readonly string _unit; bool _held, _over; public float Value { get; private set; }
    /// <summary>Raised on every change. The flag is false while still dragging.</summary>
    public event Action<float, bool>? Moved; Action? _sweep;
    /// <summary>What a right click does, if anything.</summary>
    public Action? Sweep { get => _sweep; set { _sweep = value; TooltipText = value == null ? "Drag, or use the mouse wheel" : "Drag, or use the mouse wheel.\nRight-click to try every value."; } }
    /// <summary>The number under the pointer, or being dragged. While it is a distance, the lab draws it on the ground.</summary>
    public static NumberChip? Hot; public bool Distance; void Cool() { if (Hot == this && !_over && !_held) Hot = null; }
    public override void _ExitTree() { if (Hot == this) Hot = null; }
    double _wheel; ulong _since;
    public NumberChip(float value, float min, float max, float step, string unit = "", float width = 92)
    {
        (_min, _max, _step, _unit) = (min, Math.Max(max, value), step, unit); Value = value; CustomMinimumSize = new(width, 34); SizeFlagsVertical = SizeFlags.ShrinkCenter; MouseDefaultCursorShape = CursorShape.Hsize; TooltipText = "Drag, or use the mouse wheel";
        MouseEntered += () => { _over = true; if (Hot is not { _held: true }) Hot = this; _since = Time.GetTicksMsec(); QueueRedraw(); }; MouseExited += () => { _over = false; Cool(); QueueRedraw(); };
    }
    public static string Text(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    public void Show(float v) { Value = v; QueueRedraw(); }
    /// <summary>One step up or down, for the keyboard. A run of them counts as one change.</summary>
    public void Nudge(int by) { To(Value + _step * by, false); _wheel = .35; }
    void To(float v, bool done) { v = Math.Clamp(_min + MathF.Round((v - _min) / _step) * _step, _min, _max); if (MathF.Abs(v - Value) < _step * .01f && !done) return; Value = MathF.Round(v, 4); QueueRedraw(); Moved?.Invoke(Value, done); }
    public override void _GuiInput(InputEvent e)
    {
        // Scrolling the page past a number must not change it, so the wheel only counts once the pointer has rested here.
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } && Time.GetTicksMsec() - _since < 400) { _since = Time.GetTicksMsec(); return; }
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } b: _held = b.Pressed; if (b.Pressed) At(b.Position.X, false); else { To(Value, true); Cool(); } AcceptEvent(); break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } when _sweep != null && !_held: AcceptEvent(); Sfx.Play("click"); _sweep(); break;
            case InputEventMouseMotion m when _held: At(m.Position.X, false); AcceptEvent(); break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }: To(Value + _step, false); _wheel = .35; AcceptEvent(); break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }: To(Value - _step, false); _wheel = .35; AcceptEvent(); break;
        }
    }
    // A run of wheel clicks counts as one change.
    public override void _Process(double dt) { if (_wheel > 0 && (_wheel -= dt) <= 0) To(Value, true); }
    void At(float x, bool done) => To(_min + Math.Clamp((x - 5) / (Size.X - 10), 0, 1) * (_max - _min), done);
    public override void _Draw()
    {
        float k = _max <= _min ? 0 : (Value - _min) / (_max - _min), w = Size.X, h = Size.Y; bool hot = _over || _held;
        DrawStyleBox(Ui.Box(Ui.Ink, 0, 5, hot ? Ui.Accent : Ui.Line), new(0, 0, w, h)); float x = 6 + (w - 12) * k;
        DrawRect(new(6, h - 8, w - 12, 4), Ui.Line with { A = .7f }); DrawRect(new(6, h - 8, x - 6, 4), hot ? Ui.Accent : Ui.Quiet); DrawCircle(new(x, h - 6), hot ? 5 : 4, hot ? Ui.Accent : Ui.Text, true, -1, true);
        int px = h > 44 ? 28 : 18; var f = ThemeDB.FallbackFont; string s = Text(Value) + _unit; var z = f.GetStringSize(s, HorizontalAlignment.Left, -1, px); var at = new Vector2((w - z.X) / 2, h > 44 ? h / 2 + 5 : h / 2 + 3); DrawString(f, at, s, HorizontalAlignment.Left, -1, px, Colors.White);
    }
}

public enum Glyph { Up, Down, Copy, Trash, On, Off, Grip, Undo, Redo, Play, Pause, First, Close, StepBack, StepOn, Tick, Cross, Share }

/// <summary>A small square button with a drawn symbol, so no font has to have it.</summary>
public partial class IconBtn : Button
{
    readonly Func<Glyph> _icon; readonly Color? _tint;
    public IconBtn(Func<Glyph> icon, string tip, Action a, float size = 32, Color? tint = null)
    {
        _icon = icon; _tint = tint; TooltipText = tip; CustomMinimumSize = new(size, size); FocusMode = FocusModeEnum.None; SizeFlagsVertical = SizeFlags.ShrinkCenter;
        AddThemeStyleboxOverride("normal", Ui.Box(Colors.Transparent, 2)); AddThemeStyleboxOverride("disabled", Ui.Box(Colors.Transparent, 2)); AddThemeStyleboxOverride("hover", Ui.Box(Ui.Hover, 2)); AddThemeStyleboxOverride("pressed", Ui.Box(Ui.Ink, 2)); Pressed += () => { Sfx.Play("click"); a(); };
    }
    public IconBtn(Glyph icon, string tip, Action a, float size = 32, Color? tint = null) : this(() => icon, tip, a, size, tint) { }
    public override void _Draw() => Paint(this, _icon(), Size / 2, Math.Min(Size.X, Size.Y) * .26f, Disabled ? Ui.Quiet : IsHovered() ? Colors.White : _tint ?? Ui.Dim);
    public static void Paint(CanvasItem c, Glyph i, Vector2 o, float r, Color k)
    {
        Vector2 P(float x, float y) => o + new Vector2(x, y) * r; void L(params Vector2[] p) => c.DrawPolyline(p, k, 2.2f, true); void F(params Vector2[] p) => c.DrawColoredPolygon(p, k);
        switch (i)
        {
            case Glyph.Up: L(P(-.9f, .45f), P(0, -.5f), P(.9f, .45f)); break;
            case Glyph.Down: L(P(-.9f, -.45f), P(0, .5f), P(.9f, -.45f)); break;
            case Glyph.Copy: L(P(-.9f, -.9f), P(.35f, -.9f), P(.35f, .4f), P(-.9f, .4f), P(-.9f, -.9f)); L(P(.35f, -.4f), P(.9f, -.4f), P(.9f, .95f), P(-.35f, .95f), P(-.35f, .4f)); break;
            case Glyph.Trash: L(P(-1, -.6f), P(1, -.6f)); L(P(-.35f, -.6f), P(-.35f, -1), P(.35f, -1), P(.35f, -.6f)); L(P(-.75f, -.6f), P(-.6f, 1), P(.6f, 1), P(.75f, -.6f)); break;
            case Glyph.Close: L(P(-.8f, -.8f), P(.8f, .8f)); L(P(.8f, -.8f), P(-.8f, .8f)); break;
            case Glyph.On: case Glyph.Off:
            {
                bool on = i == Glyph.On; var b = Ui.Box(on ? Ui.Line : Ui.Ink, 0, 9, on ? Ui.Quiet : Ui.Line); c.DrawStyleBox(b, new(o - new Vector2(r * 1.55f, r * .85f), new(r * 3.1f, r * 1.7f))); c.DrawCircle(o + new Vector2(on ? r * .75f : -r * .75f, 0), r * .6f, on ? Colors.White : Ui.Quiet, true, -1, true); break;
            }
            case Glyph.Grip: for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x += 2) c.DrawCircle(P(x * .4f, y * .75f), 2, k); break;
            case Glyph.Undo: case Glyph.Redo: { float s = i == Glyph.Undo ? 1 : -1; c.DrawArc(P(0, .15f), r * .85f, s > 0 ? -2.6f : -.55f, s > 0 ? 1.4f : -4.5f, 20, k, 2.2f, true); F(P(-1.25f * s, -.6f), P(-.35f * s, -.75f), P(-.85f * s, .2f)); break; }
            case Glyph.Share: L(P(-.3f, -.35f), P(-.8f, -.35f), P(-.8f, 1), P(.8f, 1), P(.8f, -.35f), P(.3f, -.35f)); L(P(0, .45f), P(0, -1)); L(P(-.42f, -.6f), P(0, -1.05f), P(.42f, -.6f)); break;
            case Glyph.Tick: L(P(-.9f, .05f), P(-.25f, .75f), P(.95f, -.75f)); break; case Glyph.Cross: L(P(-.7f, -.7f), P(.7f, .7f)); L(P(.7f, -.7f), P(-.7f, .7f)); break;
            case Glyph.Play: F(P(-.6f, -.95f), P(.95f, 0), P(-.6f, .95f)); break;
            case Glyph.Pause: c.DrawRect(new(P(-.75f, -.9f), new(r * .5f, r * 1.8f)), k); c.DrawRect(new(P(.25f, -.9f), new(r * .5f, r * 1.8f)), k); break;
            case Glyph.First: c.DrawRect(new(P(-.9f, -.9f), new(r * .3f, r * 1.8f)), k); F(P(.85f, -.95f), P(-.5f, 0), P(.85f, .95f)); break;
            case Glyph.StepBack: L(P(.4f, -.8f), P(-.45f, 0), P(.4f, .8f)); break; case Glyph.StepOn: L(P(-.4f, -.8f), P(.45f, 0), P(-.4f, .8f)); break;
        }
    }
}

/// <summary>A card over a dimmed screen. Escape or a click outside closes it.</summary>
public partial class Modal : CanvasLayer
{
    static readonly List<Modal> Open = new(); public static Modal? Top { get { Open.RemoveAll(m => !IsInstanceValid(m)); return Open.LastOrDefault(); } }
    public readonly VBoxContainer Body = new(); readonly PanelContainer _card = new(); public event Action? Closed; bool _done;
    public Modal(string title, string? sub = null, float width = 0)
    {
        Layer = 60 + Open.Count; ProcessMode = ProcessModeEnum.Always; var back = new ColorRect { Color = new(.03f, .04f, .05f, .72f), Theme = Ui.Theme }; AddChild(back.Full()); back.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Close(); };
        var mid = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; back.AddChild(new Page(mid)); mid.AddChild(_card); _card.AddThemeStyleboxOverride("panel", Skin.Plate(22)); _card.CustomMinimumSize = new(width, 0); _card.AddChild(Body); Body.AddThemeConstantOverride("separation", 12);
        Body.AddChild(Head(title, sub, Close));
    }
    /// <summary>The top of every card: what it is, a line about it, and the cross that closes it.</summary>
    public static HBoxContainer Head(string title, string? sub, Action close, string key = "Esc")
    {
        var words = new VBoxContainer().Fill(); words.AddThemeConstantOverride("separation", 2); words.AddChild(Ui.Label(title, 28)); if (sub != null) words.AddChild(Ui.Label(sub, 18, Ui.Dim, true)); return new HBoxContainer().With(words, new IconBtn(Glyph.Close, $"Close ({key})", close, 40) { SizeFlagsVertical = Control.SizeFlags.ShrinkBegin });
    }
    /// <summary>Asks before something that cannot be taken back. The amber button and Enter go ahead; the other one and Escape do not.</summary>
    public static Modal Ask(Node host, string title, string about, string yes, string no, Action then)
    {
        var m = new Modal(title, about, 500); m.Body.AddChild(new HBoxContainer().With(MenuParts.GoSmall(yes, () => { m.Close(); then(); }, "Enter", null, 45), Ui.Btn($"{no} (Esc)", m.Close, 20))); return m.On(host);
    }
    /// <summary>Adds something that may be taller than the screen: it takes the room it needs, and scrolls when that is too much.</summary>
    public void Tall(Control c)
    {
        var s = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; var pad = new MarginContainer().Fill(); pad.AddChild(c.Fill()); s.AddChild(pad); Body.AddChild(s);
        void Fit() { if (!IsInstanceValid(s)) return; float need = c.GetCombinedMinimumSize().Y + 2, room = (s.IsInsideTree() ? s.GetViewportRect().Size.Y : 1080) - 260; pad.AddThemeConstantOverride("margin_right", need > room ? 14 : 0); s.CustomMinimumSize = new(0, Math.Min(need, room)); } c.MinimumSizeChanged += Fit; c.Resized += Fit; s.Ready += Fit;
    }
    public Modal On(Node host) { if (TuningPanel.Showing) Layer = 100 + Open.Count; Open.Add(this); host.GetTree().Root.AddChild(this); PageTurn.In(GetChild<Control>(0)); return this; }
    public void Close() { if (_done) return; _done = true; Open.Remove(this); QueueFree(); Closed?.Invoke(); }
    public override void _ExitTree() => Open.Remove(this);
    public override void _Input(InputEvent e) { if (Top == this && (Layer >= 100 || !TuningPanel.Showing) && e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { GetViewport().SetInputAsHandled(); Close(); } }

    /// <summary>One choice: what it is, and a line about it.</summary>
    public static Button Choice(string text, string help, Action a, bool current = false, Color? tint = null, UnitKind? pic = null, int team = 0, bool fresh = false)
    {
        var b = new Button { FocusMode = Control.FocusModeEnum.None, Text = "" }; var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; v.AddThemeConstantOverride("separation", 0); b.AddChild(v.Full()); v.OffsetLeft = 12; v.OffsetRight = -12; v.OffsetTop = 6; v.OffsetBottom = -6;
        if (pic is { } kind) { v.OffsetLeft = 62; v.Alignment = BoxContainer.AlignmentMode.Center; var face = Ui.Portrait(kind, team, 44); b.AddChild(face); face.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterLeft); face.OffsetLeft = 8; face.OffsetRight = 52; face.OffsetTop = -22; face.OffsetBottom = 22; }
        var t = Ui.Label(text, 18, current ? Ui.Accent : tint, true); if (fresh) v.AddChild(new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }.With(t.Fill(), MenuParts.Small("New", Ui.Accent, 14))); else v.AddChild(t); if (help != "") v.AddChild(Ui.Label(help, 16, Ui.Dim, true)); b.SetMeta("says", text);
        void Fit() => b.CustomMinimumSize = new(b.CustomMinimumSize.X, Math.Max(pic == null ? 0 : 58, v.GetCombinedMinimumSize().Y + 14)); v.MinimumSizeChanged += Fit; b.Ready += Fit; v.Resized += Fit;
        if (current) Skin.On(b); b.Pressed += () => { Sfx.Play("click"); a(); }; return b;
    }
}
