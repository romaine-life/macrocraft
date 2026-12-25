using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>A few words beside the pointer, because that is where the eyes are when an order is given: which squad the selection goes back to, and how many hooks are left.</summary>
public partial class MouseNote : Control
{
    const float Fade = .3f; readonly BattleScreen _b; string _says = ""; bool _warm; float _left;
    public MouseNote(BattleScreen b) { _b = b; MouseFilter = MouseFilterEnum.Ignore; this.Full(); }

    /// <param name="warm">In amber, because something is about to change or just has.</param>
    public void Say(string s, bool warm = false, float secs = 1.1f) { _says = s; _warm = warm; _left = secs; }
    public override void _Process(double d)
    {
        if (_b.Over || _b.Replaying) { if (_left <= 0) return; _left = 0; } else if (_b.GoesBackTo is { } back) Say("Let go: back to " + back, true, Fade); else if (_left <= 0) return; else _left -= (float)d; QueueRedraw();
    }
    public override void _Draw()
    {
        if (_left <= 0) return; var font = Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont; float w = font.GetStringSize(_says, HorizontalAlignment.Left, -1, 17).X + 18, a = Math.Clamp(_left / Fade, 0, 1); var at = _b.Mouse + new Vector2(20, 16);
        // Beside the pointer, never under it, and never past the edge of the window.
        if (at.X + w > Size.X - 6) at.X = _b.Mouse.X - 14 - w; if (at.Y + 28 > Size.Y - 6) at.Y = _b.Mouse.Y - 40; var box = new Rect2(at, w, 28);
        DrawRect(box, Ui.Panel with { A = .94f * a }); DrawRect(box, (_warm ? Ui.Accent : Ui.Line) with { A = a }, false, 1.5f); DrawString(font, at + new Vector2(9, 20), _says, HorizontalAlignment.Left, -1, 17, (_warm ? Ui.Accent : Colors.White) with { A = a });
    }
}

public partial class BattleScreen
{
    MouseNote _note = null!;
    /// <summary>What letting go of a held squad number brings back, or null when nothing would change.</summary>
    public string? GoesBackTo => Visiting is >= 0 and var g && _visit.Was("squad" + g) is { } was && Named(was) is { } back && back != Squad(g) ? back : null;
    static string Squad(int g) => "squad " + Keys.Map.Cap("squad" + g);
    /// <summary>A selection by its squad number if it has one, or null if nobody in it is left.</summary>
    string? Named(HashSet<int> was)
    {
        var left = was.Where(id => World.Get(id) != null).ToHashSet(); return left.Count == 0 ? null : NumberOf(left) is { } g ? Squad(g) : "your last selection";
    }
    int? NumberOf(HashSet<int> ids) => Groups.Keys.Where(g => Groups[g].Count > 0 && ids.SetEquals(Groups[g].Where(id => World.Get(id) != null))).Select(g => (int?)g).FirstOrDefault();
}
