using Godot;
namespace Macrocraft.Game;

/// <summary>
/// The keyboard's way round every page and card. Tab steps through everything that can be pressed, arrow keys go to whatever is nearest that way, Enter presses it.
/// While nothing is picked, Enter presses the amber button. Pages only say what is special about them; all of this comes by itself.
/// </summary>
public partial class KeyWalk : CanvasLayer
{
    static KeyWalk? _me; readonly Marks _marks = new(); readonly List<(Node Page, Control At)> _under = new(); Node? _page; Control? _at; Rect2 _last;
    /// <summary>What the keyboard is on, if anything. It is explained the same way as what the mouse is on.</summary>
    public static Control? At => _me?._at is { } c && Fine(c) ? c : null;
    public override void _Ready() { _me = this; Layer = 120; ProcessMode = ProcessModeEnum.Always; AddChild(_marks.Full()); GetWindow().WindowInput += Note; }

    /// <summary>What the player is looking at: the card or panel on top, or else the page. Nothing in the middle of a fight, where the keys belong to the fight.</summary>
    static Node? Page()
    {
        if (Modal.Top is { } m) return m; CanvasLayer? top = null; foreach (var c in Main.I.GetChildren()) if (c is CanvasLayer { Visible: true } l && l != Main.I.Current && !l.IsQueuedForDeletion() && l.Layer >= (top?.Layer ?? 0)) top = l;
        return top ?? (Main.I.Current is BattleScreen b ? b.GetChildren().OfType<PausePanel>().FirstOrDefault(p => !p.IsQueuedForDeletion()) ?? (b.Over && !b.Replaying ? (Node)b : null) : Main.I.Current);
    }
    /// <summary>For a panel that stops every key: these are the ones to let through.</summary>
    public static bool Wants(InputEventKey k) => k.Keycode is Key.Tab or Key.Backtab or Key.Up or Key.Down or Key.Left or Key.Right or Key.Enter or Key.KpEnter || k.Keycode == Key.Space && At != null;
    static bool Fine(Control c) => IsInstanceValid(c) && c.IsInsideTree() && !c.IsQueuedForDeletion() && c.IsVisibleInTree() && c is Button { Disabled: false } or HSlider or NumberChip or LineEdit;
    static List<Control> All(Node page) { var all = new List<Control>(); Find(page); return all; void Find(Node n) { if (n is Control c && Fine(c)) all.Add(c); if (n is CanvasItem { Visible: false }) return; foreach (var k in n.GetChildren()) if (k is not SubViewport) Find(k); } }
    static Button? Amber(Node page) => All(page).OfType<Button>().FirstOrDefault(b => b.HasMeta(MenuParts.Amber));

    // ------------------------------------------------------------------ moving

    void Put(Control? c, bool quiet = false)
    {
        if (_at == c) return; if (_at != null && IsInstanceValid(_at)) { _at.EmitSignal(Control.SignalName.MouseExited); if (_at is LineEdit { } was) was.ReleaseFocus(); }
        _at = c; if (c == null) return; for (Node? p = c.GetParent(); p != null; p = p.GetParent()) if (p is ScrollContainer s) s.EnsureControlVisible(c);
        // Whatever a page says or shows about the thing under the mouse, it says about this as well.
        if (c is LineEdit line) { line.GrabFocus(); line.SelectAll(); } c.EmitSignal(Control.SignalName.MouseEntered); if (!quiet && c is not Button) Sfx.Play("hover");
    }
    Control? Near(Node page) => All(page).MinBy(c => c.GetGlobalRect().GetCenter().DistanceSquaredTo(_last.GetCenter()));
    void Step(Node page, int by)
    {
        var all = All(page); if (all.Count == 0) return; var from = At ?? all.FirstOrDefault(c => c.HasFocus()); int i = from == null ? -1 : all.IndexOf(from); Put(i < 0 ? by > 0 ? all[0] : all[^1] : all[(i + by + all.Count) % all.Count]);
    }
    void Go(Node page, Vector2 way)
    {
        if (At is not { } from) { Put(Amber(page) ?? All(page).FirstOrDefault()); return; } if (Ahead(All(page), from, way) is { } to) Put(to);
    }
    /// <summary>The nearest thing in a direction. What lies straight ahead goes before what is nearer but off to the side.</summary>
    static Control? Ahead(List<Control> all, Control from, Vector2 way)
    {
        var a = from.GetGlobalRect(); Control? best = null; float least = float.MaxValue; bool flat = way.X != 0;
        foreach (var c in all)
        {
            if (c == from) continue; var b = c.GetGlobalRect(); var d = b.GetCenter() - a.GetCenter(); if (d.Dot(way) <= 2) continue; float ahead = flat ? way.X > 0 ? b.Position.X - a.End.X : a.Position.X - b.End.X : way.Y > 0 ? b.Position.Y - a.End.Y : a.Position.Y - b.End.Y, side = flat ? MathF.Max(b.Position.Y - a.End.Y, a.Position.Y - b.End.Y) : MathF.Max(b.Position.X - a.End.X, a.Position.X - b.End.X);
            if (ahead < -MathF.Min(flat ? a.Size.X : a.Size.Y, flat ? b.Size.X : b.Size.Y) * .5f) continue; float cost = MathF.Max(0, ahead) + 3 * MathF.Max(0, side) + .15f * MathF.Abs(flat ? d.Y : d.X); if (cost < least) (least, best) = (cost, c);
        }
        return best;
    }
    static void Press(Control c)
    {
        if (c is not Button b) return; b.EmitSignal(Godot.BaseButton.SignalName.ButtonDown); b.EmitSignal(Godot.BaseButton.SignalName.ButtonUp); if (b.ToggleMode) { Sfx.Play("click"); b.ButtonPressed = !b.ButtonPressed; } b.EmitSignal(Godot.BaseButton.SignalName.Pressed);
    }

    /// <summary>For scripted runs: what has the keys now, what they are on, what Enter would press, and whether the arrow keys get everywhere from there.</summary>
    public static string Where()
    {
        string Name(Control? c) => c == null ? "nothing" : c is Button b ? $"'{AutoPlay.Says(b)}'" : c.GetType().Name; if (Page() is not { } page) return $"{Main.I.Current?.GetType().Name} has its own keys"; var all = All(page); var first = Amber(page) ?? all.FirstOrDefault(); var got = new HashSet<Control>(); var next = new Queue<Control>(); if (first != null) { got.Add(first); next.Enqueue(first); }
        while (next.TryDequeue(out var c)) foreach (var way in new[] { Vector2.Left, Vector2.Right, Vector2.Up, Vector2.Down }) if (Ahead(all, c, way) is { } to && got.Add(to)) next.Enqueue(to);
        var missed = all.Where(c => !got.Contains(c)).Select(Name).ToList(); return $"{page.GetType().Name}: {all.Count} to press, on {Name(At)}, Enter for {Name(Amber(page))}{(all.Count(c => c.HasMeta(MenuParts.Amber)) is > 1 and var n ? $" and {n - 1} more in amber" : "")}{(missed.Count > 0 ? $", arrows miss {string.Join(" ", missed.Take(12))}" : "")}";
    }

    // ------------------------------------------------------------------ pressed twice

    // The first press of a double one brings up a page, and the second must not answer it: the page would be gone before anybody had read a word, and whatever it asks would be decided.
    readonly HashSet<Key> _now = new(), _brought = new(); (Node?, int) _top, _clicked; int _drawn; double _shownAt; static int _turns;
    static double Clock => Time.GetTicksMsec() / 1000.0; static (Node?, int) Top => (Page() ?? Main.I.Current, _turns);
    /// <summary>What is being pressed right now is the second press of a double one, on a page that the first has only just brought up. A page that listens in _Input asks this first; for all others it is held back here.</summary>
    public static bool Twice { get; private set; }
    /// <summary>A page has turned into another one without being exchanged for it.</summary>
    public static void Turned() => _turns++;
    /// <summary>Hears of every key and button before any page does.</summary>
    void Note(InputEvent e)
    {
        Twice = false; if (e is InputEventMouseButton { Pressed: true } b) { Twice = b.DoubleClick && _clicked != Top; _clicked = Top; }
        else if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Enter or Key.KpEnter or Key.Space } k) { Twice = Top != _top ? _now.Contains(k.Keycode) : _brought.Contains(k.Keycode) && (_drawn < 2 || Clock - _shownAt < .4); _now.Add(k.Keycode); }
    }
    void SeePage() { if (Top != _top) { _top = Top; _drawn = 0; _brought.Clear(); _brought.UnionWith(_now); } _now.Clear(); if (_drawn < 2 && ++_drawn == 2) _shownAt = Clock; }

    // ------------------------------------------------------------------ keys

    /// <summary>Tab always starts here. The rest only counts once something is picked, so a page keeps its own keys until then.</summary>
    public override void _Input(InputEvent e)
    {
        if (Twice) { GetViewport().SetInputAsHandled(); return; } if (e is InputEventMouseButton { Pressed: true } || e is InputEventMouseMotion m && m.Relative.LengthSquared() > 9) { Put(null); return; } if (e is not InputEventKey { Pressed: true } k || k.CtrlPressed || k.AltPressed || k.MetaPressed || Page() is not { } page) return; var view = GetViewport();
        if (k.Keycode is Key.Tab or Key.Backtab) { if (page is MenuScreen) return; view.SetInputAsHandled(); Step(page, k.ShiftPressed || k.Keycode == Key.Backtab ? -1 : 1); return; }
        if (At is not { } c) return; int x = k.Keycode == Key.Right ? 1 : k.Keycode == Key.Left ? -1 : 0, y = k.Keycode == Key.Down ? 1 : k.Keycode == Key.Up ? -1 : 0;
        if (c is LineEdit) { if (y != 0) { view.SetInputAsHandled(); Go(page, new(0, y)); } return; }
        if (x != 0 && c is HSlider s) { s.Value += s.Step * x; s.EmitSignal(Slider.SignalName.DragEnded, true); } else if (x != 0 && c is NumberChip n) n.Nudge(x); else if (x != 0 || y != 0) Go(page, new(x, y)); else if (k.Keycode is Key.Enter or Key.KpEnter or Key.Space) { if (!k.Echo && c is Button) Press(c); } else { if (k.Keycode is not (Key.Shift or Key.Ctrl or Key.Alt)) Put(null); return; }
        view.SetInputAsHandled();
    }
    /// <summary>Reached only by keys the page had no use for.</summary>
    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, CtrlPressed: false, AltPressed: false } k || Page() is not { } page || page is BattleScreen) return; Vector2 way = k.Keycode switch { Key.Left => Vector2.Left, Key.Right => Vector2.Right, Key.Up => Vector2.Up, Key.Down => Vector2.Down, _ => default };
        if (way != default) { GetViewport().SetInputAsHandled(); Go(page, way); } else if (k.Keycode is Key.Enter or Key.KpEnter && !k.Echo && Amber(page) is { } b) { GetViewport().SetInputAsHandled(); Press(b); }
    }

    public override void _Process(double d)
    {
        SeePage(); var page = Page(); if (page != _page)
        {
            // A card opened from here comes back to here when it closes.
            if (_page != null && IsInstanceValid(_page) && At is { } left) _under.Add((_page, left)); _at = null; _page = page; _under.RemoveAll(u => !IsInstanceValid(u.Page)); int i = _under.FindLastIndex(u => u.Page == page); if (i >= 0) { var back = _under[i].At; _under.RemoveRange(i, _under.Count - i); Put(Fine(back) ? back : null, true); }
        }
        // A page often builds itself anew after a press. The keyboard stays where it was.
        if (_at != null && !Fine(_at) && page != null) { _at = null; Put(Near(page), true); }
        if (At is { } c) _last = c.GetGlobalRect(); _marks.On(At == null ? null : _last, (float)d);
    }

    /// <summary>Four bright corners round what the keyboard is on, like those of the picture frames.</summary>
    sealed partial class Marks : Control
    {
        Rect2 _r; bool _on; public Marks() => MouseFilter = MouseFilterEnum.Ignore;
        public void On(Rect2? at, float dt)
        {
            if (at is not { } to) { if (_on) { _on = false; QueueRedraw(); } return; } to = to.Grow(4); if (!_on) { _on = true; _r = to.Grow(6); } if (_r.IsEqualApprox(to)) return; float k = 1 - MathF.Exp(-dt * 34); _r = new(_r.Position.Lerp(to.Position, k), _r.Size.Lerp(to.Size, k)); if (_r.Position.DistanceTo(to.Position) + _r.Size.DistanceTo(to.Size) < .6f) _r = to; QueueRedraw();
        }
        public override void _Draw()
        {
            if (!_on) return; float l = MathF.Min(16, MathF.Min(_r.Size.X, _r.Size.Y) * .34f); foreach (float x in new[] { _r.Position.X, _r.End.X }) foreach (float y in new[] { _r.Position.Y, _r.End.Y })
            {
                float dx = x < _r.GetCenter().X ? 1 : -1, dy = y < _r.GetCenter().Y ? 1 : -1; foreach (var (grow, c) in new[] { (1f, new Color(0, 0, 0, .7f)), (0f, Colors.White) }) { DrawRect(new Rect2(x, y, l * dx, 3 * dy).Abs().Grow(grow), c); DrawRect(new Rect2(x, y, 3 * dx, l * dy).Abs().Grow(grow), c); }
            }
        }
    }
}
