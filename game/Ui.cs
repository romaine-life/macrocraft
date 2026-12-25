using Godot;
namespace Macrocraft.Game;

/// <summary>Shared colours and small builders for every screen.</summary>
public static class Ui
{
    public static readonly Color Ink = new("14181c"), Panel = new("1f262c"), Raised = new("2b343c"), Line = new("45525c"), Text = new("eef0ea"), Dim = new("a3aeb3");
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
                t.SetStylebox("normal", cls, Button(Raised, Line)); t.SetStylebox("hover", cls, Button(new("394650"), Accent));
                t.SetStylebox("pressed", cls, Button(new("1a2025"), Accent)); t.SetStylebox("disabled", cls, Button(new("20272c"), new("2c353b")));
                t.SetStylebox("focus", cls, new StyleBoxEmpty()); t.SetColor("font_color", cls, Text); t.SetColor("font_disabled_color", cls, new("6d777c"));
                t.SetColor("font_hover_color", cls, Colors.White); t.SetColor("font_pressed_color", cls, Accent);
            }
            t.SetStylebox("panel", "PanelContainer", Box(Panel, 14, 6, Line));
            t.SetStylebox("normal", "LineEdit", Box(Ink, 8, 4, Line)); t.SetStylebox("focus", "LineEdit", Box(Ink, 8, 4, Accent));
            t.SetStylebox("panel", "PopupMenu", Box(Panel, 8, 4, Line)); t.SetStylebox("hover", "PopupMenu", Box(Raised, 4, 3));
            t.SetConstant("separation", "VBoxContainer", 8); t.SetConstant("separation", "HBoxContainer", 8);
            t.SetStylebox("slider", "HSlider", new StyleBoxFlat { BgColor = Ink, ContentMarginTop = 3, ContentMarginBottom = 3, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3 });
            t.SetStylebox("grabber_area", "HSlider", new StyleBoxFlat { BgColor = new("8a7434") }); t.SetStylebox("grabber_area_highlight", "HSlider", new StyleBoxFlat { BgColor = Accent });
            return t;
        }
    }
    static StyleBoxFlat Button(Color bg, Color border)
    {
        var b = Box(bg, 8, 5, border); b.ContentMarginLeft = b.ContentMarginRight = 14; b.BorderWidthBottom = 3; return b;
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
        b.AddThemeFontSizeOverride("font_size", size); b.Pressed += () => { Sfx.Play("click"); a(); }; b.MouseEntered += () => { if (!b.Disabled) Sfx.Play("hover"); }; return b;
    }
    public static T With<T>(this T parent, params Node[] kids) where T : Node { foreach (var k in kids) parent.AddChild(k); return parent; }
    public static T Fill<T>(this T c) where T : Control { c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; return c; }
    public static T Full<T>(this T c) where T : Control { c.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); return c; }
    public static void Clear(this Node n) { foreach (var k in n.GetChildren()) { n.RemoveChild(k); k.QueueFree(); } }
}
