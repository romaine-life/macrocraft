using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// The player's own line on the card of the fight that it won. It comes in the way it stands on the card of a loss, and then it lights up from left to right, as a rule does in the editor when somebody follows it.
/// The words the player changed light up with it. Under it stands how it is known. A click watches the line at work.
/// </summary>
public sealed partial class OwnLinePlate : PanelContainer
{
    const float Wait = .5f, Time = .7f; readonly BattleScreen _b; readonly WonWith _w; readonly List<(OwnLine Line, RichTextLabel Text)> _lines = new(); readonly Label _head, _proof; float _t = -Wait; bool _over, _struck; float Lit => Math.Clamp(_t / Time, 0, 1);

    /// <param name="still">It has been seen lighting up already.</param>
    public OwnLinePlate(BattleScreen b, WonWith w, bool still)
    {
        _b = b; _w = w; if (still) (_t, _struck) = (Time, true); AddThemeStyleboxOverride("panel", new StyleBoxEmpty { ContentMarginLeft = 22, ContentMarginRight = 18, ContentMarginTop = 15, ContentMarginBottom = 15 }); var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; v.AddThemeConstantOverride("separation", 7);
        var p = w.Lines[0].Package; var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; top.AddThemeConstantOverride("separation", 8); _head = MenuParts.Small(w.What.TrimEnd('.'), Ui.Accent); var name = Ui.Label(p.Name, 16, Ui.Dim); name.ClipText = true; name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; name.CustomMinimumSize = new(Math.Min(190, MenuParts.Width(ThemeDB.FallbackFont, p.Name, 16) + 6), 0); v.AddChild(top.With(_head.Fill(), new FlagView(() => p, 19), name));
        foreach (var l in w.Lines)
        {
            var t = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill }; int size = w.Lines.Count == 1 ? l.Words.Length <= 90 ? 28 : 24 : 21; t.AddThemeFontSizeOverride("normal_font_size", size); t.AddThemeFontOverride("normal_font", Ui.Heading); t.AddThemeConstantOverride("line_separation", 0); v.AddChild(t); _lines.Add((l, t));
        }
        _proof = Ui.Label(w.Proof, 18, Ui.Text, true); v.AddChild(_proof); AddChild(v); Say(); foreach (var c in new Control[] { _head, _proof }) c.MouseFilter = MouseFilterEnum.Ignore; if (w.At < 0) { MouseFilter = MouseFilterEnum.Ignore; return; }
        MouseDefaultCursorShape = CursorShape.PointingHand; TooltipText = "Watch it in the replay"; MouseEntered += () => { _over = true; QueueRedraw(); }; MouseExited += () => { _over = false; QueueRedraw(); };
    }
    public override void _Process(double d)
    {
        // Not before the card has come to rest, or nobody sees it.
        if (_t >= Time || !_b.Told) return; _t = _b.Hurried ? Time : Math.Min(Time, _t + (float)Math.Min(d, .05)); if (_t > 0 && !_struck) { _struck = true; Calls.Stroke(false); } Say(); QueueRedraw();
    }
    void Say()
    {
        float k = Mathf.SmoothStep(.25f, 1, Lit); string warm = Colors.White.Lerp(Ui.Accent, k).ToHtml(false); _proof.Modulate = new(1, 1, 1, Mathf.SmoothStep(.5f, 1, Lit)); static string Safe(string s) => s.Replace("[", "[lb]");
        foreach (var (l, t) in _lines) t.Text = l.Gone ? $"[color=#{warm}]Without[/color] [color=#{Ui.Dim.ToHtml(false)}][s]{Safe(l.Words)}[/s][/color]" : string.Join(" ", l.Marked().Select(x => x.New ? $"[color=#{warm}]{Safe(x.Text)}[/color]" : $"[color=#ffffff]{Safe(x.Text)}[/color]"));
    }
    static readonly StyleBoxFlat Cold = Box(Ui.Raised, Ui.Quiet, 0), Warm = Box(Ui.Lit, Ui.Accent, 1), Over = Box(Ui.Lit.Lightened(.05f), Ui.Accent.Lightened(.25f), 1);
    static StyleBoxFlat Box(Color bg, Color edge, int rest) { var x = Ui.Box(bg, 0, 5, edge); x.BorderWidthLeft = 5; x.BorderWidthTop = x.BorderWidthRight = x.BorderWidthBottom = rest; x.BorderColor = edge; return x; }
    public override void _Draw()
    {
        float k = 1 - MathF.Pow(1 - Lit, 3), w = Size.X * k; if (k < 1) DrawStyleBox(Cold, new(Vector2.Zero, Size)); if (w > 12) DrawStyleBox(_over ? Over : Warm, new(0, 0, w, Size.Y));
        // The edge of the light, only while it moves.
        if (k is > 0 and < 1) DrawRect(new(w - 3, 1, 3, Size.Y - 2), Ui.Accent with { A = 1 - k });
    }
    public override void _GuiInput(InputEvent e) { if (_w.At >= 0 && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { AcceptEvent(); Sfx.Play("click"); _b.WatchWhatWon(_w); } }
}
