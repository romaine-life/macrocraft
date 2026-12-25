using Godot;
namespace Macrocraft.Game;

/// <summary>
/// Holds a whole page, sheet or card. It is shown at its own size as long as the window has the room, and smaller when it does not,
/// so nothing is ever cut off: not with the largest words, and not on a small screen.
/// </summary>
public partial class Page : Control
{
    readonly Control _it; Vector2 _need, _room;
    public Page(Control it) { _it = it; MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Ready() { this.Full(); _it.TreeExited += QueueFree; AddChild(_it.Full()); _it.SetAnchorsPreset(LayoutPreset.TopLeft); Fit(); }
    // At once when the window or the size of the words changes, even while the game is stopped. Pages that line things up with pixels do it after this.
    public override void _Notification(int what) { if (what == NotificationResized && IsNodeReady()) Fit(); }
    public override void _Process(double d) { Fit(); Settle(); }
    /// <summary>
    /// While the words on a new page are still finding their width, a part of it can be far too tall for a moment, and it may stay that way: the engine only lays things out again when somebody asks for
    /// another size than the last time it looked, and by then the words ask for the old one. So whatever is taller than its place, and does not need to be, is laid out once more.
    /// </summary>
    void Settle()
    {
        if (!IsInstanceValid(_it)) return; if (_it is Container all) { Settle(all, _it.Size.Y / 2); return; } var s = _it.Size;
        foreach (var k in _it.GetChildren()) if (k is Control { Visible: true, AnchorTop: 0, AnchorBottom: 1 } g)
        {
            if (g.Position.Y + g.Size.Y > s.Y + g.OffsetBottom + 1 && g.GetCombinedMinimumSize().Y < g.Size.Y - 1) { _it.Size = s + Vector2.One; _it.Size = s; return; }
            if (g is Container c) Settle(c, s.Y / 2);
        }
    }
    /// <summary>The same for everything in a container. Only what is tall can stand out of the page, so nothing else is looked at.</summary>
    static void Settle(Container c, float tall)
    {
        if (c is ScrollContainer or SubViewportContainer) return; float room = c.Size.Y;
        for (int i = 0, n = c.GetChildCount(); i < n; i++) if (c.GetChild(i) is Control { Visible: true, TopLevel: false } g && g.Size.Y > tall)
        {
            if (g.Position.Y + g.Size.Y > room + 1 && g.GetCombinedMinimumSize().Y < g.Size.Y - 1) { c.QueueSort(); return; } if (g is Container inner) Settle(inner, tall);
        }
    }
    void Fit()
    {
        if (!IsInstanceValid(_it)) return; var need = Need(_it); if (need == _need && Size == _room) return; (_need, _room) = (need, Size); if (Size.X < 1 || Size.Y < 1) return;
        float k = Math.Min(1, Math.Min(Size.X / Math.Max(1, need.X), Size.Y / Math.Max(1, need.Y))); _it.Scale = Vector2.One * k; _it.Position = Vector2.Zero; _it.Size = Size / k;
    }

    /// <summary>The room a page asks for. One that lays its parts out by hand has no size of its own, so its parts are asked.</summary>
    static Vector2 Need(Control c)
    {
        var n = c.GetCombinedMinimumSize(); if (c is Container) return n;
        foreach (var k in c.GetChildren()) if (k is Control { Visible: true } g) { var m = g.GetCombinedMinimumSize(); n = n.Max(new Vector2(Along(g.AnchorLeft, g.AnchorRight, g.OffsetLeft, g.OffsetRight, m.X), Along(g.AnchorTop, g.AnchorBottom, g.OffsetTop, g.OffsetBottom, m.Y))); }
        return n;
        // Stretched over the page: what is in it and its margins. Pinned to the middle: twice as far as it reaches.
        static float Along(float a, float b, float from, float to, float least) => b - a > .99f ? least + from - to : a == .5f && b == .5f ? 2 * Math.Max(-from, to) : 0;
    }
}
