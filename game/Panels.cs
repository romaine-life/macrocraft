using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>A dimmed sheet over the whole screen with a panel in the middle. Closes on Escape, its button, or a click outside.</summary>
public partial class Sheet : CanvasLayer
{
    readonly Control _body; readonly string _title; public Action? Closed;
    public Sheet(string title, Control body) { _title = title; _body = body; Layer = 20; ProcessMode = ProcessModeEnum.Always; }
    public override void _Ready()
    {
        var root = new Control { Theme = Ui.Theme }; AddChild(root.Full()); var dim = new ColorRect { Color = new(0, 0, 0, .6f) }; root.AddChild(dim.Full()); dim.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) Close(); };
        var c = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; root.AddChild(c.Full()); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 14); var top = new HBoxContainer(); top.With(Ui.Label(_title, 30).Fill(), Ui.Btn("Close", Close)); c.AddChild(new PanelContainer().With(v.With(top, _body)));
    }
    public override void _Input(InputEvent e) { if (e is InputEventKey { Pressed: true, Keycode: Key.Escape or Key.F1 }) { GetViewport().SetInputAsHandled(); Close(); } }
    public void Close() { Closed?.Invoke(); QueueFree(); }

    public static Sheet Controls()
    {
        var cols = new HBoxContainer(); cols.AddThemeConstantOverride("separation", 48);
        string K(string id) => Keys.Map.Cap(id); string q = string.Join("  ", Enumerable.Range(1, 4).Select(i => K("package" + i)));
        cols.With(Block("Orders", ("Right-click", "Move, or attack the enemy clicked"), ($"{K("attack")}, then click", "Attack: does whatever the package says"), ($"{K("patrol")}, then click", "Patrol there and back"), (K("stop"), "Stop"), (K("hold"), "Hold position"), (K("ability"), "Use the selected units' ability, at the mouse"), ("Shift", "Add the order after the ones before it"), ("On the small map", "Every order works there too")),
            Block("Packages", (q, "Tap: the selected units switch to that package"), (K("manual"), "Manual: no package at all"), ("Hold any of those", "Borrow it: let go and they return to what they had"), ("Shift and any of those", "Switch once the orders you gave are done"), (K("rules"), "Show what rule every unit is following"), ("F4", "Edit packages")),
            Block("Squads", ("1 to 9", "Pick a squad. Twice to look at it"), ("Hold a number", "Give an order, let go, and your old selection is back"), ("Ctrl, Shift, Alt", "With a number: make that squad, add to it, or make it and leave the old one"), ("Double-click", "Pick every unit of that kind on screen"), (K("army"), "Pick the whole army"), (K("kind"), "In a mixed selection, aim package keys at one kind")),
            Block("View and fight", (K("alert"), "Look where you're being hit"), (K("centre"), "Look at the selection"), ("Wheel, arrows, middle button", "Zoom, move, drag the view"), ($"Ctrl+{K("spot1")}, then {K("spot1")}", $"Save a view and come back to it. {K("spot2")} and {K("spot3")} too"), (K("pause"), "Pause. You can still give orders"), (K("restart"), "Start over"), ($"{K("build")}, {K("train1")} to {K("train5")}, {K("overtime")}", "With a base: new building, the card's buttons, overtime"), ($"{K("orders")}, {K("plan1")}, {K("plan2")}, {K("plan3")}", "Read the build plan, or switch to another")));
        return new Sheet("Controls", cols);
        static VBoxContainer Block(string name, params (string K, string T)[] rows)
        {
            var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 9); v.AddChild(Ui.Label(name, 20, Ui.Accent)); foreach (var (k, t) in rows) { var l = Ui.Label(t, 16, Ui.Dim, true); l.CustomMinimumSize = new(250, 0); var r = new VBoxContainer(); r.AddThemeConstantOverride("separation", 0); v.AddChild(r.With(Ui.Label(k, 18), l)); }
            return v;
        }
    }

    public static Sheet Settings()
    {
        var v = new VBoxContainer { CustomMinimumSize = new(460, 0) }; v.AddThemeConstantOverride("separation", 16);
        HBoxContainer Loudness(string name, float now, Action<float> set)
        {
            var l = Ui.Label(name); l.CustomMinimumSize = new(76, 0); var h = new HSlider { MinValue = 0, MaxValue = 1, Step = .05, Value = now, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, FocusMode = Control.FocusModeEnum.None }.Fill(); h.ValueChanged += x => { set((float)x); Sfx.Play("click"); }; h.DragEnded += _ => Profile.Save(); return new HBoxContainer().With(l, h);
        }
        var edge = new CheckButton { Text = "Move the view when the mouse touches the edge", ButtonPressed = Profile.I.EdgeScroll, FocusMode = Control.FocusModeEnum.None }; edge.Toggled += on => { Profile.I.EdgeScroll = on; Profile.Save(); };
        var full = new CheckButton { Text = "Full screen", ButtonPressed = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen, FocusMode = Control.FocusModeEnum.None }; full.Toggled += on => { DisplayServer.WindowSetMode(on ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Maximized); Profile.I.FullScreen = on; Profile.Save(); };
        return new Sheet("Settings", v.With(Loudness("Effects", Sfx.Volume, x => Sfx.Volume = x), Loudness("Music", Music.Volume, x => Music.Volume = x), edge, full, Ui.Btn("Change keys", () => Main.I.OpenSheet(KeysSheet.Open()))));
    }
}
