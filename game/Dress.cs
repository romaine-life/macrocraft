using Godot;
namespace Macrocraft.Game;

/// <summary>The pieces the engine would otherwise draw in a style of its own: scroll bars, switches, sliders, dividers and text fields, all in the game's steel.</summary>
static class Dress
{
    public static void Up(Theme t)
    {
        foreach (var bar in new[] { "VScrollBar", "HScrollBar" })
        {
            bool tall = bar[0] == 'V'; StyleBoxFlat Rail(Color c, float inset) { var b = new StyleBoxFlat { BgColor = c }; b.SetCornerRadiusAll(1); if (tall) { b.ContentMarginLeft = b.ContentMarginRight = 4; b.ExpandMarginLeft = b.ExpandMarginRight = -inset; } else { b.ContentMarginTop = b.ContentMarginBottom = 4; b.ExpandMarginTop = b.ExpandMarginBottom = -inset; } return b; }
            t.SetStylebox("scroll", bar, Rail(Ui.Ink, 0)); t.SetStylebox("scroll_focus", bar, Rail(Ui.Ink, 0)); t.SetStylebox("grabber", bar, Rail(Ui.Line, 1)); t.SetStylebox("grabber_highlight", bar, Rail(Ui.Quiet, 1)); t.SetStylebox("grabber_pressed", bar, Rail(Ui.Dim, 1));
        }
        foreach (var line in new[] { "HSeparator", "VSeparator" }) { t.SetStylebox("separator", line, new StyleBoxLine { Color = Ui.Line, Thickness = 1, Vertical = line[0] == 'V' }); t.SetConstant("separation", line, 9); }

        var key = Knob(Ui.Text); foreach (var bar in new[] { "HSlider", "VSlider" }) { t.SetIcon("grabber", bar, key); t.SetIcon("grabber_highlight", bar, Knob(Colors.White)); t.SetIcon("grabber_disabled", bar, Knob(Ui.Quiet)); }

        foreach (var (name, on, live) in new[] { ("checked", true, true), ("unchecked", false, true), ("checked_disabled", true, false), ("unchecked_disabled", false, false) }) { var s = Switch(on, live); t.SetIcon(name, "CheckButton", s); t.SetIcon(name + "_mirrored", "CheckButton", s); }
        foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" }) t.SetStylebox(s, "CheckButton", new StyleBoxEmpty { ContentMarginLeft = 0, ContentMarginRight = 0, ContentMarginTop = 6, ContentMarginBottom = 6 });
        foreach (var (name, c) in new[] { ("font_color", Ui.Text), ("font_hover_color", Colors.White), ("font_pressed_color", Ui.Text), ("font_hover_pressed_color", Colors.White), ("font_disabled_color", Ui.Quiet) }) t.SetColor(name, "CheckButton", c);
        t.SetConstant("h_separation", "CheckButton", 16);

        t.SetColor("caret_color", "LineEdit", Ui.Accent); t.SetColor("selection_color", "LineEdit", Ui.Accent with { A = .3f }); t.SetColor("font_placeholder_color", "LineEdit", Ui.Quiet); t.SetColor("clear_button_color", "LineEdit", Ui.Dim); t.SetColor("clear_button_color_pressed", "LineEdit", Ui.Accent);
    }

    // ------------------------------------------------------------------ small shapes, drawn at twice their size so they stay sharp on a bigger screen

    static ImageTexture Draw(int w, int h, Func<Vector2, Color> at)
    {
        const int k = 2; using var img = Image.CreateEmpty(w * k, h * k, false, Image.Format.Rgba8); for (int y = 0; y < h * k; y++) for (int x = 0; x < w * k; x++) img.SetPixel(x, y, at(new((x + .5f) / k, (y + .5f) / k)));
        var t = ImageTexture.CreateFromImage(img); t.SetSizeOverride(new(w, h)); return t;
    }
    /// <summary>How far a point lies outside a box with rounded corners. Negative inside.</summary>
    static float Off(Vector2 p, Rect2 r, float round) { var q = (p - r.GetCenter()).Abs() - r.Size / 2 + Vector2.One * round; return new Vector2(MathF.Max(q.X, 0), MathF.Max(q.Y, 0)).Length() + MathF.Min(MathF.Max(q.X, q.Y), 0) - round; }
    static Color Lay(Color under, Color c, float off) { float a = c.A * Math.Clamp(.5f - off * 2, 0, 1); float all = a + under.A * (1 - a); return all <= 0 ? Colors.Transparent : new((c.R * a + under.R * under.A * (1 - a)) / all, (c.G * a + under.G * under.A * (1 - a)) / all, (c.B * a + under.B * under.A * (1 - a)) / all, all); }

    /// <summary>What a slider is held by: a narrow key, lit from above.</summary>
    static ImageTexture Knob(Color c) => Draw(12, 22, p => { var r = new Rect2(1, 1, 10, 20); var o = Lay(Colors.Transparent, Ui.Ink, Off(p, r.Grow(1), 3)); o = Lay(o, c.Darkened(.28f * p.Y / 22), Off(p, r, 2)); return Lay(o, Ui.Ink with { A = .55f }, Off(p, new(5.5f, 6, 1, 10), 0)); });
    /// <summary>A switch: the knob moves to the right and the edge lights up when it is on.</summary>
    static ImageTexture Switch(bool on, bool live) => Draw(44, 24, p =>
    {
        var r = new Rect2(1, 1, 42, 22); var edge = on ? Ui.Accent : Ui.Quiet; var knob = on ? Ui.Accent : Ui.Dim; if (!live) edge = knob = Ui.Line; var o = Lay(Colors.Transparent, edge, Off(p, r, 3)); o = Lay(o, on && live ? Ui.Lit : Ui.Inset, Off(p, r.Grow(-1), 2)); return Lay(o, knob, Off(p, new(on ? 24 : 4, 4, 16, 16), 1.5f));
    });
}
