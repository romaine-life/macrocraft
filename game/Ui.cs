using Godot;
namespace Macrocraft.Game;

/// <summary>Shared colours and small builders for every screen.</summary>
public static class Ui
{
    /// <summary>Dark gunmetal, cool greys, and one accent. Amber means "this is on" or "look here" and nothing else.</summary>
    public static readonly Color Ink = new("0a0d10"), Panel = new("12171c"), Raised = new("212a32"), Line = new("3d4b56"), Text = new("e8edf0"), Dim = new("9aa7b1");
    public static readonly Color Accent = new("f0b545");
    /// <summary>What <see cref="Colours"/> changes for other eyes: the two sides, how things are going, danger on the ground, and the four package keys. Read them when you draw; do not keep a copy.</summary>
    public static Color Mine = new("3f8fe0"), Theirs = new("dc5a34"), Good = new("7cc576"), Fair = new("d9b64a"), Bad = new("e8694a"), Alarm = new("ff4a26");
    /// <summary>The same two sides, brighter for small marks on a map, and pale for words and numbers.</summary>
    public static Color MineMap = new("5aa9f5"), TheirsMap = new("ff6b45"), MinePale = new("8fc4ff"), TheirsPale = new("ff9d7c");
    public static Color[] Slots = [new("56cdb9"), new("b79cf2"), new("ee90b5"), new("d9cb8c")];
    /// <summary>Fills for things made outside the theme: switched on, under the mouse, set into a panel, and out of use.</summary>
    public static readonly Color Lit = new("332c1c"), Hover = new("2c3842"), Inset = new("0d1115"), Quiet = new("71808b");
    static Theme? _theme;

    public static StyleBoxFlat Box(Color c, int pad = 12, int radius = 5, Color? border = null, int width = 1)
    {
        var b = new StyleBoxFlat { BgColor = c };
        b.SetCornerRadiusAll(radius >= 9 ? radius : Math.Min(radius, 2)); // round only where the shape is a pill
        b.SetContentMarginAll(pad);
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
                t.SetStylebox("normal", cls, Key(Raised, Line, 0)); t.SetStylebox("hover", cls, Key(Hover, new("8499a8"), 0));
                t.SetStylebox("pressed", cls, Key(Lit, Accent, 1)); t.SetStylebox("hover_pressed", cls, Key(Lit, Accent, 1)); t.SetStylebox("disabled", cls, Key(new("151a1f"), new("262f37"), 2));
                t.SetStylebox("focus", cls, new StyleBoxEmpty()); t.SetColor("font_color", cls, Text); t.SetColor("font_disabled_color", cls, Quiet);
                t.SetColor("font_hover_color", cls, Colors.White); t.SetColor("font_pressed_color", cls, Accent);
            }
            t.SetStylebox("panel", "PanelContainer", Plate());
            t.SetStylebox("normal", "LineEdit", Box(Ink, 8, 4, Line)); t.SetStylebox("focus", "LineEdit", Box(Ink, 8, 4, Accent));
            t.SetStylebox("panel", "PopupMenu", Box(Panel, 8, 4, Line)); t.SetStylebox("hover", "PopupMenu", Box(Hover, 4, 2));
            t.SetStylebox("panel", "TooltipPanel", Box(Ink, 10, 6, Line)); t.SetColor("font_color", "TooltipLabel", Text); t.SetFontSize("font_size", "TooltipLabel", 17);
            t.SetConstant("separation", "VBoxContainer", 8); t.SetConstant("separation", "HBoxContainer", 8);
            t.SetStylebox("slider", "HSlider", new StyleBoxFlat { BgColor = Ink, ContentMarginTop = 3, ContentMarginBottom = 3, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 });
            t.SetStylebox("grabber_area", "HSlider", new StyleBoxFlat { BgColor = Accent.Darkened(.35f) }); t.SetStylebox("grabber_area_highlight", "HSlider", new StyleBoxFlat { BgColor = Accent });
            Dress.Up(t); return t;
        }
    }
    static readonly Dictionary<(Color, Color, int), StyleBoxTexture> Keys = new();
    /// <summary>A flat steel key with a hairline edge. The top edge catches the light; pressing it sinks the face one pixel and lights the edge.</summary>
    /// <param name="state">0 standing, 1 pressed, 2 out of use.</param>
    static StyleBoxTexture Key(Color face, Color border, int state)
    {
        if (Keys.TryGetValue((face, border, state), out var have)) return have;
        const int n = 32; using var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            int side = Math.Min(Math.Min(x, n - 1 - x), Math.Min(y, n - 1 - y)), corner = Math.Min(x, n - 1 - x) + Math.Min(y, n - 1 - y); float t = y / (n - 1f); Color c;
            if (corner < 2) c = Colors.Transparent; else if (side == 0 || corner == 2) c = border.Lightened(state == 0 ? .16f * (1 - t) : 0).Darkened(state == 0 ? .25f * t : 0);
            else if (y == 1) c = state == 0 ? face.Lightened(.13f) : face.Darkened(.45f); else c = state == 0 ? face.Lightened(.05f * (1 - t)).Darkened(.2f * t) : face.Darkened(.2f * (1 - t));
            img.SetPixel(x, y, c);
        }
        int drop = state == 1 ? 1 : 0; var b = new StyleBoxTexture { Texture = ImageTexture.CreateFromImage(img) }; b.SetTextureMarginAll(4); b.ContentMarginLeft = b.ContentMarginRight = 14; b.ContentMarginTop = 8 + drop; b.ContentMarginBottom = 9 - drop; return Keys[(face, border, state)] = b;
    }
    /// <summary>The panel every screen sits on: a dark plate with a thin metal edge, brightest along the top.</summary>
    static StyleBoxTexture Plate()
    {
        const int n = 48, sh = 8; using var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            int dx = Math.Min(x, n - 1 - x) - sh, dy = Math.Min(y, n - 1 - y) - sh, side = Math.Min(dx, dy); float t = Math.Clamp((y - sh) / (n - 1f - sh * 2), 0, 1); Color c;
            if (side < 0) { float d = new Vector2(Math.Min(dx, 0), Math.Min(dy, 0)).Length() / sh; c = new(0, 0, 0, .4f * MathF.Pow(Math.Max(0, 1 - d), 2)); }
            else if (side == 0) c = Line.Lightened(.22f * (1 - t)); else if (side == 1) c = Ink with { A = .97f }; else c = Panel.Lightened(y - sh == 2 ? .06f : 0) with { A = .985f };
            img.SetPixel(x, y, c);
        }
        var b = new StyleBoxTexture { Texture = ImageTexture.CreateFromImage(img) }; b.SetTextureMarginAll(sh + 4); b.SetExpandMarginAll(sh); b.SetContentMarginAll(14); return b;
    }
    static FontVariation? _heading;
    /// <summary>Headings are set narrower and heavier than text, so size is not the only thing that ranks them.</summary>
    public static Font Heading => _heading ??= new() { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = .35f, VariationTransform = new(new(.9f, 0), new(0, 1), Vector2.Zero), SpacingGlyph = -1 };

    public static Label Label(string s, int size = 18, Color? c = null, bool wrap = false)
    {
        var l = new Label { Text = s, MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontSizeOverride("font_size", size); if (size >= 22) l.AddThemeFontOverride("font", Heading); if (c is { } col) l.AddThemeColorOverride("font_color", col);
        if (wrap) l.AutowrapMode = TextServer.AutowrapMode.WordSmart; return l;
    }
    /// <summary>What lies between a card and the page under it. A click there closes the card. The wheel is a button to Godot, and does not.</summary>
    public static ColorRect Dimmed(Action close) { var c = new ColorRect { Color = new(.03f, .04f, .05f, .72f), Theme = Theme }; c.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) close(); }; return c; }
    static readonly System.Text.RegularExpressions.Regex Keyed = new(@"^(.*\S) \((Enter|Esc|Space|Tab|F\d\d?|\S|[^()]{2,12})\)$", System.Text.RegularExpressions.RegexOptions.Compiled);
    /// <summary>A button. When its words end in a key, such as "Retry (R)", that key is drawn as a small cap. Whatever Enter does is the main thing on a page, so that button is the amber one.</summary>
    public static Button Btn(string s, Action a, int size = 18, string? tip = null)
    {
        if (Keyed.Match(s) is { Success: true } m && m.Groups[2].Value is var k && (k.Length == 1 || k is "Enter" or "Esc" or "Space" or "Tab" || k[0] == 'F' && char.IsDigit(k[^1]) || Macrocraft.Sim.KeyMap.Actions.Any(x => Macrocraft.Game.Keys.Map.Cap(x.Id) == k))) return k == "Enter" ? MenuParts.GoSmall(m.Groups[1].Value, a, k, tip, Math.Max(42, size * 2 + 5)) : MenuParts.Keyed(m.Groups[1].Value, k, a, size, tip);
        var b = new Button { Text = s, FocusMode = Control.FocusModeEnum.None, TooltipText = tip ?? "" };
        b.AddThemeFontSizeOverride("font_size", size); b.ButtonDown += () => Sfx.Play("click"); b.Pressed += a; b.MouseEntered += () => { if (!b.Disabled) Sfx.Play("hover"); }; return b;
    }
    /// <summary>A small framed picture of a miniature. For drawing one by hand, use <see cref="UnitPicture.Of"/>.</summary>
    public static Control Portrait(Macrocraft.Sim.UnitKind kind, int team = 0, float size = 48) => UnitPicture.Framed(kind, team, size);
    /// <summary>An army as a row of pictures, with how many of each kind.</summary>
    public static HBoxContainer Army(IEnumerable<(Macrocraft.Sim.UnitKind Kind, int Count)> who, int team = 0, float size = 48) => UnitPicture.Row(who, team, size);
    /// <summary>The same for the soldiers of these squads, those under a captain with his flag.</summary>
    public static HBoxContainer Army(IEnumerable<Macrocraft.Sim.Squad> squads, int team, float size = 48) => UnitPicture.Row(squads, team, size);
    public static T With<T>(this T parent, params Node[] kids) where T : Node { foreach (var k in kids) parent.AddChild(k); return parent; }
    public static T Fill<T>(this T c) where T : Control { c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; return c; }
    public static T Full<T>(this T c) where T : Control { c.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); return c; }
    /// <summary>A small sign at a place on the table. Tens of thousands of pixels outside the picture its corners all fall on one spot, which the engine can't draw, so it is left out there.</summary>
    public static void Sign(this CanvasItem on, Color c, params Vector2[] corners) { if (Near(on, corners[0])) on.DrawColoredPolygon(corners, c); }
    /// <summary>Whether something small at this place can be seen, or nearly.</summary>
    public static bool Near(this CanvasItem on, Vector2 at) => on.GetViewportRect().Grow(60).HasPoint(at);
    public static void Clear(this Node n) { foreach (var k in n.GetChildren()) { n.RemoveChild(k); k.QueueFree(); } }
}
