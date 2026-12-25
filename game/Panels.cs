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
        cols.With(Block("Orders", ("Right-click", "Move, or attack the enemy clicked"), ("A, then click", "Attack: does whatever the package says"), ("S", "Stop"), ("H", "Hold position"), ("Shift", "Add the order after the current one")),
            Block("Packages", ("Q  W  E  R", "Give the selected units that package"), ("T", "Manual: no package at all"), ("Tab", "Show what rule every unit is following"), ("F4", "Edit packages")),
            Block("Squads and view", ("1 to 9", "Pick a squad. Twice to look at it"), ("Ctrl + number", "Make the selection that squad"), ("Double-click", "Pick every unit of that kind"), ("F2", "Pick the whole army"), ("Space", "Look where you're being hit"), ("Wheel, arrows", "Zoom, move the view")),
            Block("Fight", ("P", "Pause. You can still give orders"), ("F5", "Start over"), ("Esc", "Menu"), ("F3", "Standing orders, in fights with a base"), ("Z X C V", "Train at the selected barracks"), ("F10", "Tuning")));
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
        var vol = new HSlider { MinValue = 0, MaxValue = 1, Step = .05, Value = Sfx.Volume, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, FocusMode = Control.FocusModeEnum.None }.Fill(); vol.ValueChanged += x => { Sfx.Volume = (float)x; Sfx.Play("click"); }; vol.DragEnded += _ => Profile.Save();
        var edge = new CheckButton { Text = "Move the view when the mouse touches the edge", ButtonPressed = Profile.I.EdgeScroll, FocusMode = Control.FocusModeEnum.None }; edge.Toggled += on => { Profile.I.EdgeScroll = on; Profile.Save(); };
        var full = new CheckButton { Text = "Full screen", ButtonPressed = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen, FocusMode = Control.FocusModeEnum.None }; full.Toggled += on => { DisplayServer.WindowSetMode(on ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Maximized); Profile.I.FullScreen = on; Profile.Save(); };
        return new Sheet("Settings", v.With(new HBoxContainer().With(Ui.Label("Volume"), vol), edge, full));
    }
}
