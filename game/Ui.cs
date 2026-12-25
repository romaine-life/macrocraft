using Godot;
namespace Macrocraft.Game;

/// <summary>Shared colours and small builders for every screen.</summary>
public static class Ui
{
    public static readonly Color Ink = new("14100d"), Panel = new("221b16"), Raised = new("40342a"), Line = new("66533d"), Text = new("f3ede1"), Dim = new("b5a893");
    public static readonly Color Accent = new("f2c14e"), Mine = new("3f8fe0"), Theirs = new("dc5a34"), Good = new("7cc576"), Bad = new("e8694a");
    static Theme? _theme;

    public static StyleBoxFlat Box(Color c, int pad = 12, int radius = 5, Color? border = null, int width = 1)
    {
        var b = new StyleBoxFlat { BgColor = c };
        b.SetCornerRadiusAll(radius); b.SetContentMarginAll(pad);
        if (border is { } bc) { b.BorderColor = bc; b.SetBorderWidthAll(width); }
        return b;
    }

    public static Theme Theme
    {
        get
        {
            if (_theme != null) return _theme;
            var t = _theme = new Theme { DefaultFontSize = 18 };
            t.SetColor("font_color", "Label", Text); t.SetColor("default_color", "RichTextLabel", Text);
            foreach (var cls in new[] { "Button", "OptionButton", "MenuButton" })
            {
                t.SetStylebox("normal", cls, Key(Raised, Line, 0)); t.SetStylebox("hover", cls, Key(new("54442f"), Accent.Darkened(.15f), 0));
                t.SetStylebox("pressed", cls, Key(new("2c231b"), Accent, 1)); t.SetStylebox("hover_pressed", cls, Key(new("2c231b"), Accent, 1)); t.SetStylebox("disabled", cls, Key(new("27201a"), new("3a3026"), 2));
                t.SetStylebox("focus", cls, new StyleBoxEmpty()); t.SetColor("font_color", cls, Text); t.SetColor("font_disabled_color", cls, new("7d7263"));
                t.SetColor("font_hover_color", cls, Colors.White); t.SetColor("font_pressed_color", cls, Accent);
            }
            var panel = Box(Panel with { A = .96f }, 14, 6, Line); panel.ShadowColor = new(0, 0, 0, .45f); panel.ShadowSize = 10; panel.ShadowOffset = new(0, 4); t.SetStylebox("panel", "PanelContainer", panel);
            t.SetStylebox("normal", "LineEdit", Box(Ink, 8, 4, Line)); t.SetStylebox("focus", "LineEdit", Box(Ink, 8, 4, Accent));
            t.SetStylebox("panel", "PopupMenu", Box(Panel, 8, 4, Line)); t.SetStylebox("hover", "PopupMenu", Box(Raised, 4, 3));
            t.SetConstant("separation", "VBoxContainer", 8); t.SetConstant("separation", "HBoxContainer", 8);
            t.SetStylebox("slider", "HSlider", new StyleBoxFlat { BgColor = Ink, ContentMarginTop = 3, ContentMarginBottom = 3, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 });
            t.SetStylebox("grabber_area", "HSlider", new StyleBoxFlat { BgColor = new("8a7434") }); t.SetStylebox("grabber_area_highlight", "HSlider", new StyleBoxFlat { BgColor = Accent });
            return t;
        }
    }
    static readonly Dictionary<(Color, Color, int), StyleBoxTexture> Keys = new();
    /// <summary>A button like a wooden key set in a frame. It stands on a dark lip, and pressing it drops the face and its label onto the frame.</summary>
    /// <param name="state">0 standing, 1 pressed, 2 out of use.</param>
    static StyleBoxTexture Key(Color face, Color border, int state)
    {
        if (Keys.TryGetValue((face, border, state), out var have)) return have;
        const int n = 48, lip = 5; int top = state == 1 ? lip - 1 : 0, bottom = state == 0 ? lip : 1; using var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8); const float r = 6;
        static float Edge(float x, float y, float x0, float y0, float x1, float y1) { float hx = (x1 - x0) / 2 - r, hy = (y1 - y0) / 2 - r, dx = MathF.Abs(x - (x0 + x1) / 2) - hx, dy = MathF.Abs(y - (y0 + y1) / 2) - hy; return new Vector2(MathF.Max(dx, 0), MathF.Max(dy, 0)).Length() + MathF.Min(0, MathF.Max(dx, dy)) - r; }
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float px = x + .5f, py = y + .5f, outer = Edge(px, py, 0, 0, n, n), inner = Edge(px, py, 0, top, n, n - bottom); var c = new Color(.05f, .035f, .025f, Math.Clamp(.5f - outer, 0, 1));
            float on = Math.Clamp(.5f - inner, 0, 1), rim = Math.Clamp(inner + 2, 0, 1), t = Math.Clamp((py - top) / (n - top - bottom), 0, 1);
            var f = face.Lightened(state == 0 ? .09f * (1 - t) : 0).Darkened(state == 1 ? .25f * (1 - t) : .12f * t); if (state == 0 && inner > -3.2f && inner < -1.6f && py < n / 2f) f = f.Lightened(.16f);
            f = f.Lerp(border, rim); f.A = 1; img.SetPixel(x, y, c.Lerp(f, on) with { A = MathF.Max(c.A, on * c.A) });
        }
        var b = new StyleBoxTexture { Texture = ImageTexture.CreateFromImage(img) }; b.SetTextureMarginAll(14); b.ContentMarginLeft = b.ContentMarginRight = 16; b.ContentMarginTop = 7 + (state == 1 ? 3 : 0); b.ContentMarginBottom = 11 - (state == 1 ? 3 : 0); return Keys[(face, border, state)] = b;
    }

    public static Label Label(string s, int size = 18, Color? c = null, bool wrap = false)
    {
        var l = new Label { Text = s, MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontSizeOverride("font_size", size); if (c is { } col) l.AddThemeColorOverride("font_color", col);
        if (wrap) l.AutowrapMode = TextServer.AutowrapMode.WordSmart; return l;
    }
    public static Button Btn(string s, Action a, int size = 18, string? tip = null)
    {
        var b = new Button { Text = s, FocusMode = Control.FocusModeEnum.None, TooltipText = tip ?? "" };
        b.AddThemeFontSizeOverride("font_size", size); b.ButtonDown += () => Sfx.Play("click"); b.Pressed += a; b.MouseEntered += () => { if (!b.Disabled) Sfx.Play("hover"); }; return b;
    }
    public static T With<T>(this T parent, params Node[] kids) where T : Node { foreach (var k in kids) parent.AddChild(k); return parent; }
    public static T Fill<T>(this T c) where T : Control { c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; return c; }
    public static T Full<T>(this T c) where T : Control { c.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); return c; }
    public static void Clear(this Node n) { foreach (var k in n.GetChildren()) { n.RemoveChild(k); k.QueueFree(); } }
}
