using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>What the pages about a base have in common with the main menu: the same twelve columns, the same bar along the top, and steel keys that hold more than one line.</summary>
public static class BasePages
{
    public static float X(int col) => MenuScreen.Edge + col * (MenuScreen.Cell + MenuScreen.Gap);
    public static float Across(int cols) => cols * (MenuScreen.Cell + MenuScreen.Gap) - MenuScreen.Gap;
    /// <summary>The page itself, always 1920 by 1080 and in the middle of the window.</summary>
    public static T Middle<T>(this T c) where T : Control { c.SetAnchorsPreset(Control.LayoutPreset.Center); c.OffsetLeft = -MenuScreen.Wide / 2; c.OffsetRight = MenuScreen.Wide / 2; c.OffsetTop = -MenuScreen.Tall / 2; c.OffsetBottom = MenuScreen.Tall / 2; return c; }

    /// <summary>The bar along the top: the name of the page, what it is for, and quiet words on the right that lead elsewhere.</summary>
    public static void Bar(Control page, string title, string first, string second, params (string Name, string Key, Action Go, string Tip)[] tools)
    {
        var name = Ui.Label(title.ToUpperInvariant(), 34); name.AddThemeFontOverride("font", MenuParts.Mark); name.VerticalAlignment = VerticalAlignment.Center; page.With(name.At(MenuScreen.Edge, 0, Across(3), MenuScreen.Bar - 2), Ui.Label(first, 19, Colors.White).At(X(3), 10), Ui.Label(second, 18, new("c3ccd3")).At(X(3), 37));
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End }; row.AddThemeConstantOverride("separation", 2); page.AddChild(row.At(X(12) - MenuScreen.Gap - 700 + 12, 0, 700, MenuScreen.Bar - 2)); foreach (var t in tools) row.AddChild(MenuParts.Tool(t.Name, t.Key, t.Go, t.Tip, () => false));
    }

    /// <summary>One of several things to choose from: its name, a line about it, and a key if one picks it.</summary>
    public static Button Choice(string name, string help, Action go, bool on, float wide, string key = "", Color? tint = null)
    {
        var f = ThemeDB.FallbackFont; float room = wide - 32, tall = help == "" ? 46 : 46 + f.GetMultilineStringSize(help, HorizontalAlignment.Left, room, 17).Y + 4; var (b, face) = MenuParts.Plate(name, go, wide, tall); MenuParts.Stand(b, on, false); b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        var title = Ui.Label(name, 20, on ? Ui.Accent : tint); title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; title.ClipText = true; face.AddChild(title.At(16, 9, room - (key == "" ? 0 : 44), 28)); if (help != "") { var l = Ui.Label(help, 17, Ui.Dim.Lightened(.12f), true); l.AddThemeConstantOverride("line_spacing", 0); face.AddChild(l.At(16, 38, room, tall - 42)); }
        face.Draw += () => { if (key != "") MenuParts.Cap(face, new(wide - 16, 23), key, on ? Ui.Accent : MenuParts.Steel); }; return b;
    }

    /// <summary>A row of framed pictures of what somebody makes, in the order it is made.</summary>
    public static void Faces(CanvasItem c, Vector2 at, IReadOnlyList<UnitKind> who, int team, float size, bool arrows = false)
    {
        for (int i = 0; i < who.Count; i++)
        {
            var r = new Rect2(at, Vector2.One * size); c.DrawRect(r, new Color("0a0e12") with { A = .85f }); c.DrawTextureRect(UnitPicture.Of(who[i], team), r.Grow(-1), false); c.DrawRect(r, new(1, 1, 1, .12f), false); at.X += size + (arrows ? 20 : 6); if (!arrows || i == who.Count - 1) continue;
            var o = new Vector2(at.X - 10, at.Y + size / 2); c.DrawPolyline([o + new Vector2(-3, -5), o + new Vector2(3, 0), o + new Vector2(-3, 5)], Ui.Quiet, 1.6f, true);
        }
    }
}

/// <summary>Behind a page without a picture: dark, with the steel bar along the top.</summary>
public partial class PageBack : Control
{
    public PageBack() => MouseFilter = MouseFilterEnum.Ignore;
    public override void _Draw()
    {
        // Drawn well past the page, so a window of another shape has no bare edges.
        const float far = 3000, bar = MenuScreen.Bar; float w = MenuScreen.Wide; DrawRect(new(-far, -far, far * 2 + w, far * 2 + MenuScreen.Tall), Ui.Ink); DrawRect(new(-far, -far, far * 2 + w, far + bar), Ui.Panel); Color a = new("1a2127"), b = new("0f1418"); DrawPolygon([new(-far, 0), new(far + w, 0), new(far + w, bar), new(-far, bar)], [a, a, b, b]);
        DrawLine(new(-far, bar - .5f), new(far + w, bar - .5f), Ui.Line); DrawLine(new(-far, bar + .5f), new(far + w, bar + .5f), new(0, 0, 0, .5f));
    }
}
