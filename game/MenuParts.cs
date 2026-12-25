using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>The pieces the main menu is made of. Sound, hover and press all come from <see cref="Ui.Btn"/>; what is drawn here goes on top.</summary>
public static class MenuParts
{
    static FontVariation? _caps, _mark;
    /// <summary>Small headings: capitals set a little apart.</summary>
    public static Font Caps => _caps ??= new() { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = .25f, SpacingGlyph = 2 };
    /// <summary>The name of the game.</summary>
    public static Font Mark => _mark ??= new() { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = .55f, VariationTransform = new(new(.94f, 0), new(0, 1), Vector2.Zero), SpacingGlyph = 7 };
    public static readonly Color Steel = new("8499a8"), /* Words on a key that is out of reach. */ Shut = new("8d9aa5");

    /// <summary>The name of a page, at the left end of the bar along its top.</summary>
    public static Label Title(string s, int size = 34) { var l = Ui.Label(s.ToUpperInvariant(), size); l.AddThemeFontOverride("font", Mark); l.VerticalAlignment = VerticalAlignment.Center; return l; }
    public static Label Small(string s, Color c, int size = 16) { var l = Ui.Label(s.ToUpperInvariant(), size, c); l.AddThemeFontOverride("font", Caps); return l; }
    public static T At<T>(this T c, float x, float y, float w = 0, float h = 0) where T : Control { c.Position = new(x, y); if (w > 0) c.Size = new(w, h); return c; }
    public static float Width(Font f, string s, int size) => f.GetStringSize(s, HorizontalAlignment.Left, -1, size).X;
    /// <summary>The largest size, up to a limit, at which a line fits.</summary>
    public static int Fit(Font f, string s, float wide, int most) { while (most > 20 && Width(f, s, most) > wide) most--; return most; }
    /// <summary>For a button with a name on it that may be longer than the button: the letters get smaller until it fits. Only a very long one still ends in dots, and then pointing at the button shows all of it.</summary>
    public static Button Fitted(this Button b, int least = 15)
    {
        int most = b.GetThemeFontSize("font_size"); string tip = b.TooltipText; b.ClipText = true; b.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; b.Resized += Fit; return b;
        void Fit()
        {
            float room = b.Size.X - b.GetThemeStylebox("normal").GetMinimumSize().X - (b.Icon == null ? 0 : b.Icon.GetWidth() + b.GetThemeConstant("h_separation")); var f = b.GetThemeFont("font"); int size = most; while (size > least && Width(f, b.Text, size) > room) size--;
            b.AddThemeFontSizeOverride("font_size", size); b.TooltipText = Width(f, b.Text, size) > room ? $"{b.Text}\n{tip}".TrimEnd() : tip;
        }
    }
    /// <summary>Window pixels for one unit of the page. Very small marks have to be whole pixels, or they blur, run together or vanish on a smaller screen.</summary>
    public static float Px(CanvasItem c) => c.GetViewport().GetFinalTransform().Scale.X * c.GetGlobalTransformWithCanvas().Scale.X is var k and > 0 ? k : 1;

    /// <summary>A steel key holding more than one line. Its face sinks with it when pressed.</summary>
    public static (Button B, Control Face) Plate(string says, Action go, float w, float h, string? tip = null)
    {
        var b = Ui.Btn("", go, 18, tip); b.SetMeta("says", says); b.CustomMinimumSize = new(w, h); b.Size = new(w, h); var face = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; b.AddChild(face.Full());
        b.ButtonDown += () => face.Position = new(0, 1); b.ButtonUp += () => face.Position = Vector2.Zero; b.MouseEntered += face.QueueRedraw; b.MouseExited += face.QueueRedraw; return (b, face);
    }
    static StyleBox Look(string state) => Ui.Theme.GetStylebox(state, "Button");
    /// <summary>How a key stands: chosen, out of reach, or neither.</summary>
    public static void Stand(Button b, bool on, bool off) { b.AddThemeStyleboxOverride("normal", Look(on ? "pressed" : off ? "disabled" : "normal")); b.AddThemeStyleboxOverride("hover", Look(on ? "pressed" : "hover")); }
    public static void Bare(Button b) { foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" }) b.AddThemeStyleboxOverride(s, new StyleBoxEmpty()); }

    /// <summary>A small key cap, right-aligned at a point.</summary>
    public static void Cap(CanvasItem c, Vector2 right, string key, Color ink, int size = 14)
    {
        var f = ThemeDB.FallbackFont; float w = Width(f, key, size) + 14, h = size + 9; var r = new Rect2(right.X - w, right.Y - h / 2, w, h); c.DrawRect(r, ink with { A = .1f }); c.DrawRect(r, ink with { A = .6f }, false); c.DrawString(f, new(r.Position.X + 7, r.Position.Y + h / 2 + size * .36f), key, HorizontalAlignment.Left, -1, size, ink);
    }

    /// <summary>Words with keys in them: whatever stands between ‹ and › is drawn as a key.</summary>
    public static Control WithKeys(string s, int size = 18, Color? ink = null)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; row.AddThemeConstantOverride("separation", 6); foreach (var part in s.Split('‹')) { int end = part.IndexOf('›'); if (end >= 0) row.AddChild(KeyCap(part[..end])); var rest = part[(end + 1)..].Trim(); if (rest != "") row.AddChild(Ui.Label(rest, size, ink)); } return row;
    }
    public static Control KeyCap(string key, int size = 15)
    {
        float w = Width(ThemeDB.FallbackFont, key, size) + 14; var c = new Control { CustomMinimumSize = new(w, size + 13), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore }; c.Draw += () => Cap(c, new(w, c.Size.Y / 2), key, Ui.Text, size); return c;
    }

    /// <summary>A quiet word along the top, with the key that does the same.</summary>
    /// <param name="on">Whether the keyboard is on it.</param>
    public static Button Tool(string name, string key, Action go, string tip, Func<bool> on)
    {
        const int size = 18, small = 15; var f = ThemeDB.FallbackFont; float a = Width(f, name, size), k = key == "" ? 0 : Width(f, key, small) + 7; var b = Ui.Btn("", go, size, tip); b.SetMeta("says", name); b.CustomMinimumSize = new(a + k + 24, 40); b.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; Bare(b);
        b.Draw += () =>
        {
            bool at = on(), hot = at || b.IsHovered(), down = b.ButtonPressed; float y = 26 + (down ? 1 : 0); if (hot) b.DrawRect(new(0, 0, b.Size.X, b.Size.Y), Ui.Hover with { A = down ? .4f : .7f }); if (at) b.DrawRect(new(0, b.Size.Y - 2, b.Size.X, 2), Ui.Accent);
            b.DrawString(f, new(12, y), name, HorizontalAlignment.Left, -1, size, down ? Ui.Accent : hot ? Colors.White : new("b4bfc7")); if (key != "") b.DrawString(f, new(12 + a + 7, y - .5f), key, HorizontalAlignment.Left, -1, small, hot ? Ui.Dim : Ui.Quiet);
        };
        return b;
    }

    // ------------------------------------------------------------------ the plan of a fight

    static Color OurInk => Ui.MineMap; static Color TheirInk => Ui.TheirsMap;
    /// <summary>A fight as marks on a map: walls, everyone in formation, where the enemy is heading, and a stroke for each wave still to come. Stretched to fill, so all twelve match.</summary>
    /// <param name="z">How big the marks are: 1 on a small card, more in the big picture.</param>
    public static void Plan(CanvasItem c, Rect2 r, Scenario s, float light, float z = 1)
    {
        if (z <= 1) c.DrawRect(r, new Color("0a0e12") with { A = .9f }); var k = r.Size / new Vector2(s.Width, s.Height); Vector2 P(float x, float y) => r.Position + new Vector2(x, y) * k; Color L(Color q, float a = 1) => new(q.R * light, q.G * light, q.B * light, a);
        // Every mark is a whole number of pixels wide and starts on one, with at least one pixel between two marks.
        float px = Px(c); float On(float v) => MathF.Round(v * px) / px; float Whole(float v) => MathF.Max(1, MathF.Round(v * px)) / px; void Mark(float x, float y, float w, float h, Color q) => c.DrawRect(new(On(x), On(y), Whole(w), Whole(h)), q);
        for (int i = 1; i < 6; i++) { float x = r.Position.X + r.Size.X * i / 6; c.DrawLine(new(x, r.Position.Y), new(x, r.End.Y), new(1, 1, 1, .035f)); } for (int i = 1, n = z > 1 ? 5 : 2; i < n; i++) { float y = r.Position.Y + r.Size.Y * i / n; c.DrawLine(new(r.Position.X, y), new(r.End.X, y), new(1, 1, 1, .035f)); }
        foreach (var w in s.Walls) { var o = P(w.X, w.Y); Mark(o.X, o.Y, MathF.Max(3, w.W * k.X), MathF.Max(3, w.H * k.Y), L(new("56646f"), z > 1 ? .5f : 1)); }
        foreach (var g in s.Gates) { var o = P(g.X, g.Y); Mark(o.X, o.Y, MathF.Max(3 * z, g.W * k.X), g.H * k.Y, L(Ui.Bad, .85f)); }
        foreach (var m in s.Minerals) { var o = P(m.X, m.Y) - Vector2.One * z; Mark(o.X, o.Y, 2.5f * z, 2.5f * z, L(new("58d6dc"))); }
        var ours = new List<(float Y, float Front)>(); foreach (var q in s.Squads.Where(q => q.Team == 0 && q.Kind != UnitKind.Worker)) ours.Add((q.Y, Stand(q, P(q.X, q.Y).X)));
        foreach (var road in s.Squads.Where(q => q.Team == 1).GroupBy(q => (int)(q.Y / 6)))
        {
            var come = road.OrderBy(q => q.At).ToList(); int now = Math.Max(1, come.Count(q => q.At <= 0)), later = come.Count - now; float edge = r.End.X - (7 + later * 4) * z;
            for (int i = 0; i < later; i++) Mark(r.End.X - (5.8f + i * 4) * z, P(0, come[0].Y).Y - 7 * z, 1.6f * z, 14 * z, L(TheirInk, .75f - .09f * i));
            for (int i = now - 1; i >= 0; i--)
            {
                var q = come[i]; float x = MathF.Min(P(q.X, 0).X, edge - (now - 1 - i) * 9 * z), front = Stand(q, x); if (i > 0 || q.Attack is not { } to) continue;
                // The arrow stops short of whatever is in the way: a wall, or your own line.
                float from = front - 5 * z, stop = Mathf.Lerp(from, P(to.X, 0).X, .6f); foreach (var w in s.Walls) if (w.Y <= q.Y && q.Y <= w.Y + w.H && w.X < q.X) stop = MathF.Max(stop, P(w.X + w.W, 0).X + 4 * z); foreach (var o in ours) if (MathF.Abs(o.Y - q.Y) < 6) stop = MathF.Max(stop, o.Front + 7 * z);
                if (from - stop < 7 * z) continue; float thick = Whole(1.2f * z), y = On(P(0, q.Y).Y - thick / 2); c.DrawRect(new(stop, y, from - stop, thick), L(TheirInk, .55f)); var tip = new Vector2(stop, y + thick / 2); c.DrawPolyline([tip + new Vector2(4, -3) * z, tip, tip + new Vector2(4, 3) * z], L(TheirInk, .85f), MathF.Max(1.4f * z, 1.2f / px), true);
            }
        }
        c.DrawRect(r, new(1, 1, 1, .1f * light), false);

        // Draws a squad the way it lines up. Returns how far towards the other side it reaches.
        float Stand(Squad q, float x)
        {
            var ink = L(q.Team == 0 ? OurInk : TheirInk); int rows = (q.Count + q.PerRow - 1) / q.PerRow, way = q.Team == 0 ? 1 : -1; int wide = Math.Min(q.PerRow, q.Count) - 1; float gap = MathF.Min(MathF.Max(Whole(4.6f * z), Whole(3.4f * z) + 1 / px), (r.Size.Y - 8 * z) / Math.Max(1, wide)), half = wide * gap / 2 + 4 * z; /* A rank too wide for the map stands closer together. */ var at = new Vector2(On(x), On(MathF.Max(r.Position.Y + half, MathF.Min(r.End.Y - half, P(0, q.Y).Y))));
            void Box(Vector2 o, float w, float h, bool full = true) { var size = new Vector2(Whole(w * z), Whole(h * z)); var p = new Vector2(On(o.X - size.X / 2), On(o.Y - size.Y / 2)); c.DrawRect(new(p, size), ink, full); }
            if (q.Kind.IsBuilding()) { c.DrawRect(new(at - Vector2.One * 4 * z, Vector2.One * 8 * z), ink with { A = .35f }); Box(at, 8, 8, false); return x + way * 4 * z; }
            float round = q.Ring > 0 ? MathF.Max(q.Ring * k.Y, q.Count * gap / MathF.Tau) : 0; // A ring is drawn as one, big enough that its marks keep apart.
            for (int i = 0; i < q.Count; i++)
            {
                int row = i / q.PerRow, col = i % q.PerRow, many = Math.Min(q.PerRow, q.Count - row * q.PerRow); var o = at + (round > 0 ? Vector2.FromAngle(i * Mathf.Tau / q.Count) * round : new Vector2(((rows - 1) / 2f - row) * gap * way, (col - (many - 1) / 2f) * gap));
                switch (q.Kind) { case UnitKind.Shieldbearer: Box(o, 2.2f, 3.6f); break; case UnitKind.Lobber: c.DrawArc(o, 1.9f * z, 0, MathF.Tau, 16, ink, 1.3f * z, true); break; case UnitKind.Decoy: Box(o, 3.4f, 3.4f, false); break; case UnitKind.Brawler: Box(o, 3.4f, 3.4f); break; case UnitKind.Runner: Box(o, 3.8f, 1.8f); break; default: c.DrawCircle(o, 1.7f * z, ink, true, -1, true); break; }
            }
            return at.X + way * (round > 0 ? round : (rows - 1) / 2f * gap);
        }
    }

    public static void Padlock(CanvasItem c, Vector2 o, Color k) { c.DrawRect(new(o.X - 5, o.Y - 1, 10, 8), k); c.DrawArc(new(o.X, o.Y - 1), 3.4f, MathF.PI, MathF.Tau, 12, k, 1.6f, true); }

    /// <summary>A plain key that says which key on the keyboard does the same.</summary>
    public static Button Keyed(string says, string key, Action go, int size = 18, string? tip = null) => Keyed(() => says, key, go, size, tip);
    /// <summary>The same with words that change. Ask for a new drawing when they do.</summary>
    public static Button Keyed(Func<string> says, string key, Action go, int size = 18, string? tip = null)
    {
        var f = ThemeDB.FallbackFont; const int small = 14; float All() => Width(f, says(), size) + 12 + Width(f, key, small) + 14; var b = Ui.Btn("", go, size, tip); b.SetMeta("says", $"{says()} ({key})"); b.CustomMinimumSize = new(All() + 28, f.GetHeight(size) + 17);
        b.Draw += () => { float all = All(); bool down = b.ButtonPressed, off = b.Disabled; float x = (b.Size.X - all) / 2, y = b.Size.Y / 2 + (down ? 1 : 0); b.DrawString(f, new(x, y + size * .36f), says(), HorizontalAlignment.Left, -1, size, off ? Ui.Quiet : down ? Ui.Accent : b.IsHovered() ? Colors.White : b.GetThemeColor("font_color")); Cap(b, new(x + all, y), key, off ? Ui.Line : Ui.Dim, small); }; return b;
    }

    // ------------------------------------------------------------------ the one big button

    /// <summary>Marks the amber button of a page, so that Enter can find it.</summary>
    public const string Amber = "amber";

    /// <summary>The way in. Nothing else on the screen is filled with amber.</summary>
    /// <param name="size">How big the words are. The menu's own is the biggest.</param>
    public static Button Go(Action go, float w, float h, Func<(string Big, string Small, bool Ready, float No)> says, int size = 38)
    {
        var b = Ui.Btn("", go, 18); b.SetMeta("says", "Fight"); b.SetMeta(Amber, true); b.CustomMinimumSize = new(w, h); Bare(b); b.Draw += () => Paint(b, says(), size); return b;
    }
    /// <summary>The same for the middle of a page: as wide as its words.</summary>
    public static Button GoSmall(string says, Action go, string key = "", string? tip = null, float h = 42)
    {
        var b = Go(go, Width(Ui.Heading, says, 21) + (key == "" ? 44 : 70 + Width(ThemeDB.FallbackFont, key, 14) * 2), h, () => (says, key, true, 0), 21); b.SetMeta("says", says); b.TooltipText = tip ?? ""; return b;
    }
    static Vector2[] Shape(Rect2 r, float cut) => [new(r.Position.X + cut, r.Position.Y), new(r.End.X, r.Position.Y), new(r.End.X, r.End.Y - cut), new(r.End.X - cut, r.End.Y), new(r.Position.X, r.End.Y), new(r.Position.X, r.Position.Y + cut)];
    static void Paint(Button b, (string Big, string Small, bool Ready, float No) says, int big)
    {
        var mode = b.GetDrawMode(); bool down = mode is Godot.BaseButton.DrawMode.Pressed or Godot.BaseButton.DrawMode.HoverPressed, hot = mode == Godot.BaseButton.DrawMode.Hover, on = says.Ready; var r = new Rect2(0, down ? 2 : 0, b.Size.X, b.Size.Y - 2); float cut = big > 30 ? 12 : 8;
        Color top = on ? new("f7c665") : new("1b2228"), low = on ? new("d8922a") : new("141a1f"), edge = on ? new("ffe2a4") : Ui.Line.Lerp(Ui.Bad, says.No); if (hot) { top = new("ffd884"); low = new("eaa63a"); } if (down) { top = new("c98a2c"); low = new("dc9a35"); }
        if (on && !down) { float a = hot ? .3f : .1f + .06f * MathF.Sin(Time.GetTicksMsec() * .0022f); for (int i = 1; i <= (big > 30 ? 7 : 3); i++) b.DrawPolyline([.. Shape(r.Grow(i * 1.5f), cut), Shape(r.Grow(i * 1.5f), cut)[0]], Ui.Accent with { A = a * (1 - i / 8f) }, 2, true); }
        var p = Shape(r, cut); b.DrawPolygon(p, p.Select(q => top.Lerp(low, (q.Y - r.Position.Y) / r.Size.Y)).ToArray()); b.DrawPolyline([.. p, p[0]], down ? new("8a5c18") : edge.Lerp(low, on ? .35f : 0), 1.4f, true); if (on && !down) b.DrawLine(new(r.Position.X + cut, r.Position.Y + 1.5f), new(r.End.X - 1, r.Position.Y + 1.5f), new("fff0c8"), 1.2f);
        var ink = on ? new Color("1d1508") : Shut; var f = Ui.Heading; bool large = big > 30; int size = on ? big : Math.Min(big, 26), key = large ? 15 : 14; float mid = r.GetCenter().Y, wide = Width(f, says.Big, size), side = large ? 22 : 12, x = (b.Size.X - wide) / 2, end = r.End.X - side;
        if (on && says.Small != "")
        {
            // Long words make room for the key. On a short button the two sit in the middle together.
            float cap = Width(ThemeDB.FallbackFont, says.Small, key), all = wide + 26 + cap; if (!large && b.Size.X < all * 1.9f) { x = (b.Size.X - all) / 2; end = x + all; } else x = MathF.Min(x, end - (large ? 30 : 24) - cap - wide);
        }
        if (on) { b.DrawString(f, new(x, mid + size * .34f), says.Big, HorizontalAlignment.Left, -1, size, ink); if (says.Small != "") Cap(b, new(end, mid), says.Small, ink, key); }
        else { b.DrawString(f, new(x, mid - 2), says.Big, HorizontalAlignment.Left, -1, size, ink); b.DrawString(ThemeDB.FallbackFont, new(0, mid + 22), says.Small, HorizontalAlignment.Center, b.Size.X, 17, ink); }
    }
}

/// <summary>Everything solid round the picture: a bar along the top, a console along the bottom, dark sides, and a steel frame.</summary>
public partial class MenuFrame : Control
{
    readonly Rect2 _pic; readonly float _bar, _base; static GradientTexture2D? _fade, _room;
    public MenuFrame(Rect2 picture, float bar, float console) { _pic = picture; _bar = bar; _base = console; MouseFilter = MouseFilterEnum.Ignore; }

    public override void _Draw()
    {
        // Drawn well past the page, so a window of another shape has no bare edges.
        const float far = 3000; float w = MenuScreen.Wide; var p = _pic; var side = Ui.Ink;
        DrawRect(new(-far, _bar, far + p.Position.X, _base - _bar), side); DrawRect(new(p.End.X, _bar, far + w, _base - _bar), side); DrawRect(new(p.Position.X, _bar, p.Size.X, p.Position.Y - _bar), side); DrawRect(new(p.Position.X, p.End.Y, p.Size.X, _base - p.End.Y), side);
        DrawRect(new(-far, -far, far * 2 + w, far + _bar), Ui.Panel); DrawRect(new(-far, _base, far * 2 + w, far), Ui.Panel); Shade(0, _bar, new("1a2127"), new("0f1418")); Shade(_base, MenuScreen.Tall - _base, new("1a2128"), new("0c1013")); void Shade(float y, float h, Color a, Color b) => DrawPolygon([new(-far, y), new(far + w, y), new(far + w, y + h), new(-far, y + h)], [a, a, b, b]); Edge(_bar - 1, false); Edge(_base, true); void Edge(float y, bool lit) { DrawLine(new(-far, y + .5f), new(far + w, y + .5f), Ui.Line); DrawLine(new(-far, y + 1.5f), new(far + w, y + 1.5f), lit ? new(1, 1, 1, .05f) : new(0, 0, 0, .5f)); }
        // The room beyond the lamp, and a dark strip under the words.
        _room ??= new GradientTexture2D { Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(.5f, .46f), FillTo = new(1.12f, .46f), Gradient = new Gradient { Colors = [Ui.Ink with { A = 0 }, Ui.Ink with { A = 0 }, Ui.Ink with { A = .62f }], Offsets = [0, .5f, 1] } }; DrawTextureRect(_room, p, false);
        _fade ??= new GradientTexture2D { Width = 4, Height = 64, FillFrom = new(0, 0), FillTo = new(0, 1), Gradient = new Gradient { Colors = [Ui.Ink with { A = 0 }, Ui.Ink with { A = .66f }, Ui.Ink with { A = .92f }], Offsets = [0, .5f, 1] } }; DrawTextureRect(_fade, new(p.Position.X, p.End.Y - 150, p.Size.X, 150), false); DrawTextureRect(_fade, new(p.Position.X, p.Position.Y, p.Size.X, -46), false);
        DrawRect(p.Grow(.5f), new("5a6b78"), false); DrawRect(p.Grow(-1), new(0, 0, 0, .6f), false);
        // Heavier corners, the way a gun sight is marked.
        const float l = 34; foreach (float x in new[] { p.Position.X - 2, p.End.X + 2 }) foreach (float y in new[] { p.Position.Y - 2, p.End.Y + 2 }) { float dx = x < p.GetCenter().X ? 1 : -1, dy = y < p.GetCenter().Y ? 1 : -1; DrawRect(new Rect2(x - dx, y - dy, l * dx, 3 * dy).Abs(), MenuParts.Steel); DrawRect(new Rect2(x - dx, y - dy, 3 * dx, l * dy).Abs(), MenuParts.Steel); }
    }
}

/// <summary>A line one pixel thick at every window size.</summary>
public partial class Hairline : Control
{
    readonly Color _c; public Hairline(Color c, float tall = 1) { _c = c; CustomMinimumSize = new(0, tall); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw() => DrawLine(new(0, Size.Y / 2), new(Size.X, Size.Y / 2), _c);
}

/// <summary>The two armies of a fight drawn up in ranks, facing each other, with their numbers under them.</summary>
public partial class LineUp : Control
{
    const float Words = 27, Between = 18; readonly Scenario _s; float _t;
    public LineUp(Scenario s) { _s = s; MouseFilter = MouseFilterEnum.Pass; TextureFilter = TextureFilterEnum.LinearWithMipmaps; }
    public override void _Process(double d) { _t = MathF.Min(1, _t + (float)d * 5.5f); QueueRedraw(); if (_t >= 1) SetProcess(false); }

    public override void _Draw()
    {
        var f = ThemeDB.FallbackFont; float half = (Size.X - Between) / 2, floor = Size.Y - Words, px = MenuParts.Px(this); if (floor < 40) return; var ranks = new[] { Ranks(0), Ranks(1) }; // No room yet: it is drawn once before the panel has been laid out.
        // Both sides at one size, and small enough for whoever stands at the back, such as a depot.
        float tall = Math.Clamp(floor * .7f, 60, 128); foreach (var r in ranks) if (Reach(r, tall, Rise(r, tall, floor)) is var need && need > floor - 10) tall *= (floor - 10) / need;
        for (int team = 0; team < 2; team++)
        {
            // The line this side stands on, with a little of its colour on the table behind it.
            float left = team == 0 ? 0 : half + Between, peak = left + half * (team == 0 ? .62f : .38f); var c = team == 0 ? Ui.Mine : Ui.Theirs; foreach (float end in new[] { left, left + half }) DrawPolygon([new(end, floor), new(peak, floor), new(peak, floor - 90), new(end, floor - 90)], [c with { A = 0 }, c with { A = .2f }, c with { A = 0 }, c with { A = 0 }]);
            Stand(ranks[team], team, left, half, floor, tall); DrawRect(new(left, floor, half, MathF.Max(1, MathF.Round(px)) / px), c with { A = .85f });
            string all = MenuText.Everyone(_s, team); if (MenuParts.Width(f, all, 16) > half) all = MenuText.InShort(_s, team); DrawString(f, new(left, floor + 21), all, team == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, half, 16, c.Lightened(.45f));
        }
    }

    /// <summary>An army in ranks of up to five, front rank first.</summary>
    List<(UnitKind Kind, int N)> Ranks(int team) { var all = new List<(UnitKind, int)>(); foreach (var (kind, count) in MenuText.Forces(_s, team)) { int n = Math.Min(count, 15), rows = (n + 4) / 5; for (int r = 0; r < rows; r++) all.Add((kind, (n + rows - 1 - r) / rows)); } return all; }
    static float High(UnitKind k, float tall) => tall * (k.IsBuilding() ? 1.3f : 1);
    /// <summary>How much higher each rank stands than the one in front: less when there are many.</summary>
    static float Rise(List<(UnitKind Kind, int N)> r, float tall, float floor) => r.Count < 2 ? 0 : Math.Clamp((floor - tall) / (r.Count - 1), tall * .05f, tall * .19f);
    static float Reach(List<(UnitKind Kind, int N)> r, float tall, float rise) { float most = 0; for (int j = 0; j < r.Count; j++) most = MathF.Max(most, rise * j + High(r[j].Kind, tall) * .95f); return most; }

    /// <summary>Those behind stand higher, darker and further from the enemy.</summary>
    void Stand(List<(UnitKind Kind, int N)> ranks, int team, float left, float wide, float floor, float tall)
    {
        float k = 1 - MathF.Pow(1 - _t, 3), slide = (1 - k) * 16, rise = Rise(ranks, tall, floor);
        for (int j = ranks.Count - 1; j >= 0; j--)
        {
            var (kind, n) = ranks[j]; var pic = UnitPicture.Whole(kind, team); float size = High(kind, tall), shade = MathF.Pow(.86f, j), back = Math.Min(j, 3) * 8 + j % 2 * 6, step = n > 1 ? MathF.Min(size * .4f, (wide - back - size * .8f) / (n - 1)) : 0;
            for (int i = n - 1; i >= 0; i--) { float x = back + i * step - size * .1f; x = team == 0 ? left + wide - size - x - slide : left + x + slide; DrawTextureRect(pic, new(x, floor - rise * j - size * .94f, size, size), false, new(shade, shade, shade, k)); }
        }
    }
}

/// <summary>How the fight in the picture is going: the same tug of war as in a battle, for whoever is in the picture.</summary>
public partial class MenuScore : Control
{
    readonly MenuStage _s; int _a = -1, _b = -1; float _k = .5f; public MenuScore(MenuStage s) { _s = s; MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double d) { if (_a == _s.Ours && _b == _s.Theirs && MathF.Abs(_k - _s.Share) < .002f) return; (_a, _b) = (_s.Ours, _s.Theirs); _k = Mathf.Lerp(_k, _s.Share, 1 - MathF.Exp(-(float)d * 9)); QueueRedraw(); }
    public override void _Draw()
    {
        const float len = 380, h = 6; float x = (Size.X - len) / 2, y = Size.Y / 2; var f = Ui.Heading; if (_a < 0) return; DrawRect(new(x - 1, y - h / 2 - 1, len + 2, h + 2), new(0, 0, 0, .6f));
        DrawRect(new(x, y - h / 2, len * _k, h), Ui.Mine.Lightened(.12f)); DrawRect(new(x + len * _k, y - h / 2, len * (1 - _k), h), Ui.Theirs.Lightened(.06f)); DrawRect(new(Size.X / 2 - 1, y - 8, 2, 16), new("e8eef2", .9f));
        string a = _a.ToString(); DrawString(f, new(x - 14 - MenuParts.Width(f, a, 22), y + 8), a, HorizontalAlignment.Left, -1, 22, Ui.Mine.Lightened(.45f)); DrawString(f, new(x + len + 14, y + 8), _b.ToString(), HorizontalAlignment.Left, -1, 22, Ui.Theirs.Lightened(.4f));
    }
}

/// <summary>What stands in the picture while a table is being set: the plan of the fight. It is gone before the units appear, so the two are never seen at once.</summary>
public partial class MenuCover : Control
{
    readonly MenuStage _s; public Scenario? Fight; float _was = -1; Scenario? _drawn; public MenuCover(MenuStage s) { _s = s; MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double d) { if (_was == _s.Cover && _drawn == Fight) return; _was = _s.Cover; _drawn = Fight; Visible = _was > 0; QueueRedraw(); }
    public override void _Draw() { DrawRect(new(Vector2.Zero, Size), Ui.Ink with { A = MathF.Min(1, _was * 2) }); float ink = Math.Clamp(_was * 2 - 1, 0, 1); if (Fight == null || ink <= 0) return; var pad = new Vector2(96, 150); MenuParts.Plan(this, new(pad, Size - pad * 2), Fight, .62f * ink, 4.2f); }
}
