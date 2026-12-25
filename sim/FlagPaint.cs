namespace Macrocraft.Sim;

/// <summary>Whose flag it is, and whether a jammer has switched its package off.</summary>
public enum FlagLook { Ours, Theirs, Jammed }

/// <summary>
/// Paints the flag of a package from its sign. The pole is us and the dot is the enemy, so the marks between them can be read like a small map: arrowheads
/// pointing back to the pole step back, arrowheads pointing at the dot close in, and the more there are, the farther. It works in plain pixels, without
/// Godot, so the tests can look at every flag. game/PackageFlag.cs puts them on screen.
/// </summary>
public static class FlagPaint
{
    /// <summary>The size every distance below is measured in, and the room its dark edge takes on every side.</summary>
    public const float Wide = 46, High = 30, Room = 2;
    const float Top = 2, Foot = 26, Mid = (Top + Foot) / 2, Staff = 2.7f, Fly = 41.2f;
    public static (int W, int H) Size(float k) => ((int)MathF.Ceiling((Wide + 2 * Room) * k), (int)MathF.Ceiling((High + 2 * Room) * k));

    // ---------------------------------------------------------------- shapes: how far a point lies outside

    delegate float Shape(float x, float y);
    static Shape Box(float cx, float cy, float w, float h) => (x, y) => MathF.Max(MathF.Abs(x - cx) - w, MathF.Abs(y - cy) - h);
    static float Far(float x, float y) => MathF.Sqrt(x * x + y * y);
    static Shape Disc(float cx, float cy, float r) => (x, y) => Far(x - cx, y - cy) - r;
    static Shape Ring(float cx, float cy, float r, float t) => (x, y) => MathF.Abs(Far(x - cx, y - cy) - r) - t / 2;
    static Shape Cut(Shape a, Shape b) => (x, y) => MathF.Max(a(x, y), -b(x, y));
    static Shape Either(Shape a, Shape b) => (x, y) => MathF.Min(a(x, y), b(x, y));
    /// <summary>Corners that bulge outward everywhere, given in either order.</summary>
    static Shape Poly(params (float X, float Y)[] p)
    {
        float area = 0; for (int i = 0; i < p.Length; i++) { var (a, b) = (p[i], p[(i + 1) % p.Length]); area += a.X * b.Y - b.X * a.Y; } if (area < 0) Array.Reverse(p);
        var e = new (float Nx, float Ny, float D)[p.Length]; for (int i = 0; i < p.Length; i++) { var (a, b) = (p[i], p[(i + 1) % p.Length]); float dx = b.X - a.X, dy = b.Y - a.Y, l = Far(dx, dy); e[i] = (dy / l, -dx / l, (a.X * dy - a.Y * dx) / l); }
        return (x, y) => { float d = -999; foreach (var (nx, ny, o) in e) d = MathF.Max(d, x * nx + y * ny - o); return d; };
    }
    /// <summary>Part of a ring, from one angle clockwise to another, in degrees from the right.</summary>
    static Shape Arc(float cx, float cy, float r, float t, float from, float to)
    {
        float mid = (from + to) / 360 * MathF.PI, half = (to - from) / 360 * MathF.PI;
        return (x, y) => { float d = Far(x - cx, y - cy), a = MathF.IEEERemainder(MathF.Atan2(y - cy, x - cx) - mid, MathF.Tau); return MathF.Max(MathF.Abs(d - r) - t / 2, (MathF.Abs(a) - half) * MathF.Max(d, .01f)); };
    }
    static Shape Star(float cx, float cy, float tip, float dent, int n)
    {
        float s = MathF.PI / n, ex = tip * MathF.Cos(s) - dent, ey = tip * MathF.Sin(s), l = Far(ex, ey);
        return (x, y) => { float d = Far(x - cx, y - cy), a = MathF.Atan2(y - cy, x - cx) + s; a = MathF.Abs(a - MathF.Floor(a / (2 * s)) * 2 * s - s); return ((d * MathF.Cos(a) - dent) * ey - d * MathF.Sin(a) * ex) / l; };
    }

    // ---------------------------------------------------------------- where everything stands

    /// <summary>One arrowhead: its tip, its size, and which way it points: -1 back to the pole, 1 at the enemy.</summary>
    public readonly record struct Arrow(float X, float Y, float W, float H, int Way)
    {
        /// <summary>Its outline, tip first.</summary>
        public (float X, float Y)[] Corners => [(X, Y), (X - Way * W, Y - H / 2), (X - Way * W * .86f, Y), (X - Way * W, Y + H / 2)];
    }
    readonly record struct Plan(float Left, float Right, float Step, float Dot, float Y, float K, bool Pips)
    {
        public float X => (Left + Right) / 2;
    }
    const float DotSize = 3.1f, From = 8.8f;
    static Plan Lay(PackageSign s)
    {
        bool pips = s.Apart && s.Main != Sign.Stands; float right = s.Own ? s.Reflex ? 38.3f : 39.6f : s.Reflex ? 42.4f : 43, dot = right - DotSize - .3f; return new(From, right, (dot - DotSize - .9f - From) / 3, dot, pips ? 12 : Mid, pips ? .86f : 1, pips);
    }
    /// <summary>The arrowheads on a flag, from the pole to the enemy. There is room for three. The first thing a package does gets as many as it needs, and the opposite, if it does that too, one small one.</summary>
    public static List<Arrow> Arrows(PackageSign s)
    {
        var l = new List<Arrow>(); if (s.Main is not (Sign.Back or Sign.In)) return l; var p = Lay(s); bool back = s.Main == Sign.Back; int most = back ? s.Back : s.In, other = Math.Min(back ? s.In : s.Back, Math.Min(1, 3 - most)); float w = p.Step - .7f, h = 14.6f * p.K;
        for (int i = 0; i < 3; i++)
        {
            // Stepping back is measured from the enemy and closing in from the pole, so the farther a package goes, the longer its row.
            bool main = back ? i >= 3 - most : i < most, less = back ? i < other : i >= 3 - other; if (!main && !less) continue; int way = main == back ? -1 : 1; float x = p.Left + i * p.Step + .3f, ww = main ? w : w * .8f; x += way < 0 ? (w - ww) / 2 : w - (w - ww) / 2; l.Add(new(x, p.Y, ww, main ? h : h * .62f, way));
        }
        return l;
    }

    static (List<Shape> Marks, Shape? Dot) Draw(PackageSign s)
    {
        var p = Lay(s); var m = new List<Shape>(); Shape? dot = Disc(p.Dot, p.Y, DotSize); float x = p.X, y = p.Y, k = p.K;
        switch (s.Main)
        {
            case Sign.Back: case Sign.In:
                foreach (var a in Arrows(s)) { var c = a.Corners; m.Add(Either(Poly(c[0], c[1], c[2]), Poly(c[0], c[2], c[3]))); } break;
            case Sign.Stands:
                // Bars set wide: they stand, well apart from each other.
                for (int i = -1; i <= 1; i++) m.Add(Box(p.Left + p.Step * 1.5f + i * (s.Apart ? p.Step : 5.4f), y, 1.65f, 7.6f)); break;
            case Sign.Around when s.Behind:
                float r = 8.7f * k, ex = x + r * .978f, ey = y + .6f + r * .208f; m.Add(Arc(x, y + .6f, r, 2.7f, 178, 372)); m.Add(Poly((ex - 3.9f, ey - .6f), (ex + 3.9f, ey - 1.4f), (ex - .8f, ey + 5.6f))); dot = Disc(x, y + .6f, DotSize); break;
            case Sign.Around: for (int a = 0; a < 360; a += 90) m.Add(Arc(x, y, 8.7f * k, 3, a + 14, a + 76)); dot = Disc(x, y, DotSize); break;
            case Sign.Place: float at = p.Left + 10.4f * k + .2f; m.Add(Ring(at, y, (s.Place > 1 ? 10.2f : 8) * k, 2)); m.Add(Box(at, y, 3.1f, 3.1f)); break;
            case Sign.Keg: m.Add(Star(x, y, p.Pips ? 9.6f : 11.8f, p.Pips ? 5.6f : 6, 8)); dot = Disc(x, y, DotSize); break;
            case Sign.Hook:
                float hx = x + 6.2f, hr = 5.2f; m.Add(Box((p.Left + hx) / 2, y - hr, (hx - p.Left) / 2, 1.35f)); m.Add(Arc(hx, y, hr, 2.7f, -90, 92)); m.Add(Box(hx - 1.6f, y + hr, 1.6f, 1.35f)); m.Add(Poly((hx - 8.6f, y + hr - .6f), (hx - 2.6f, y + hr - 4.6f), (hx - 2.4f, y + hr + 1.3f))); dot = Disc(hx - .6f, y + .1f, DotSize); break;
            // Mending is about friends, so there is no enemy on this one.
            case Sign.Beam: m.Add(Either(Box(x, y, 2.7f, 8.2f * k), Box(x, y, 8.2f * k, 2.7f))); dot = null; break;
            case Sign.Field: for (int i = 0; i < 3; i++) m.Add(Arc(p.Left - 1.5f, y, 6.6f + i * 6.4f, 2.9f, -46 + i * 5, 46 - i * 5)); break;
            case Sign.Horn: float bx = p.Left + 9.4f, by = y - 6.2f; m.Add(Either(Either(Arc(bx, by, 9.4f, 2.3f, 100, 176), Arc(bx, by, 9.6f, 3.8f, 52, 125)), Poly((bx + 3.8f, by + 6.4f), (bx + 7.4f, by + 10.6f), (bx + 16, by + 3.4f), (bx + 11.2f, by - 2.6f)))); break;
            default: dot = null; break;
        }
        if (p.Pips) for (int i = 0; i < 3; i++) m.Add(Box(p.Left + p.Step * (i + .5f), s.Reflex ? 21.9f : 22.4f, 1.4f, 1.4f)); return (m, dot);
    }

    // ---------------------------------------------------------------- paint

    readonly record struct Ink(float R, float G, float B)
    {
        public static Ink Of(uint c) => new((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f);
        public Ink To(Ink o, float t) => new(R + (o.R - R) * t, G + (o.G - G) * t, B + (o.B - B) * t); public Ink Lit(float f) => new(MathF.Min(1, R * f), MathF.Min(1, G * f), MathF.Min(1, B * f));
    }

    /// <summary>The whole flag on its pole, with a dark edge that sets it off against anything, as red, green, blue and alpha in rows. No package is a bare pole.</summary>
    /// <param name="stripe">The colour of the key it is on, as 0xRRGGBB, or null for none.</param>
    /// <param name="k">Pixels for one unit of <see cref="High"/>. Painting it at the size it is shown keeps it sharp.</param>
    /// <param name="bare">Only the cloth, without pole or dark edge, for a flag with a pole of its own.</param>
    /// <param name="colours">The colours of the two sides, for the player's kind of eyes.</param>
    public static byte[] Paint(PackageSign s, uint? stripe, float k, FlagLook look = FlagLook.Ours, bool bare = false, Palette? colours = null)
    {
        var sides = colours ?? Palette.Of(Eyes.Usual); static Ink Of(string hex) => Ink.Of(Convert.ToUInt32(hex, 16));
        var (w, h) = Size(k); var o = new byte[w * h * 4]; var (marks, dot) = Draw(s); bool flag = s.Main != Sign.Manual;
        static Shape Tail(float tip) => Poly((tip, Mid), (Wide + 3, Mid - (Wide + 3 - tip) * (Foot - Mid) / (Wide - Fly)), (Wide + 3, Mid + (Wide + 3 - tip) * (Foot - Mid) / (Wide - Fly)));
        Shape Cloth(float by, float tip) { var b = Box((Staff + Wide) / 2 - 10, Mid, (Wide - Staff) / 2 + 10 - by, (Foot - Top) / 2 - by); return s.Own ? Cut(b, Tail(tip)) : b; }
        var cloth = Cut(Cloth(0, Fly), Box(Staff - 20, Mid, 20, 40)); var border = s.Reflex && flag ? Cut(Cloth(.85f, Fly - 1.1f), Cloth(2.2f, Fly - 2.5f)) : null; var pole = Either(Box(1.35f, 15.4f, 1.35f, 14.6f), Disc(1.35f, 1.6f, 2.1f));
        Ink blue = look switch { FlagLook.Ours => Of(sides.Ours.Team).Lit(1.02f), FlagLook.Theirs => Of(sides.Foes.Team).Lit(.86f), _ => Ink.Of(0x56616a) }, white = Ink.Of(look == FlagLook.Jammed ? 0xb9c2c9u : 0xf4f7fa), foe = look switch { FlagLook.Ours => Of(sides.Alarm), FlagLook.Theirs => Of(sides.Map[0]), _ => Ink.Of(0x8e4a40) }, dark = Ink.Of(0x0a1420), wood = Ink.Of(0x8d7a55), light = Ink.Of(0xe6d6ac), key = Ink.Of(stripe ?? 0); float cover(float d) => Math.Clamp(.5f - d * k, 0, 1);
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
        {
            float x = (i + .5f) / k - Room, y = (j + .5f) / k - Room, body = flag ? cloth(x, y) : 99, staff = bare ? 99 : pole(x, y), a = bare ? cover(body) : cover(MathF.Min(body, staff) - 1.2f) * .92f; if (a <= 0) continue; var c = dark;
            if (cover(body) is var on and > 0)
            {
                // A few soft folds, lighter at the top.
                float fold = 1 + .07f * MathF.Sin((x - 4) * .33f) + .05f * (1 - (y - Top) / (Foot - Top) * 2); var q = blue.Lit(fold);
                if (stripe != null && x < 9) { if (look == FlagLook.Jammed) key = Ink.Of(0x7d8890); q = q.To(key.Lit(fold), cover(MathF.Max(x - 7.3f, Staff - x))).To(dark, cover(MathF.Abs(x - 7.6f) - .35f) * .55f); }
                foreach (var m in marks) q = q.To(dark, cover(m(x, y) - .55f) * .35f); foreach (var m in marks) q = q.To(white, cover(m(x, y))); if (border != null) q = q.To(white, cover(border(x, y)) * .95f);
                if (dot != null) { float d = dot(x, y); q = q.To(dark, cover(d - .95f) * .9f).To(foe, cover(d)); } c = bare ? q : c.To(q, on);
            }
            if (!bare && cover(staff) is var st and > 0) c = c.To(wood.To(light, Math.Clamp(1 - (x - .2f) / 2.6f, 0, 1)), st);
            int t = (j * w + i) * 4; o[t] = (byte)(c.R * 255 + .5f); o[t + 1] = (byte)(c.G * 255 + .5f); o[t + 2] = (byte)(c.B * 255 + .5f); o[t + 3] = (byte)(a * 255 + .5f);
        }
        return o;
    }

    // ---------------------------------------------------------------- in words

    /// <summary>What there is to see on a flag and what it means, one sentence for each mark, for whoever rests the mouse on it. The words have to be true on their flags as well, where the dot is the player, and in every colour setting, so they name no colour and no owner.</summary>
    public static List<string> Reads(PackageSign s)
    {
        if (s.Main == Sign.Manual) return ["A bare pole: no package."]; var l = new List<string>(); static string Heads(int n) => n == 1 ? "One arrowhead" : n == 2 ? "Two arrowheads" : "Three arrowheads"; static string Point(int n) => n == 1 ? "points" : "point";
        switch (s.Main)
        {
            case Sign.Nothing: l.Add("Plain cloth: it has no rules yet."); break;
            case Sign.Back: l.Add($"{Heads(s.Back)} {Point(s.Back)} back to the pole: it steps back {(s.Back == 1 ? "a little" : s.Back == 2 ? "a good way" : "far")}."); if (s.In > 0 && s.Back < 3) l.Add("A small one points at the dot: it also closes in."); break;
            case Sign.In: l.Add($"{Heads(s.In)} {Point(s.In)} at the dot: it closes in{(s.In == 1 ? " a little" : s.In == 2 ? "" : ", right up to them")}."); if (s.Back > 0 && s.In < 3) l.Add("A small one points back: it also steps back."); break;
            case Sign.Stands: l.Add(s.Apart ? "Bars set wide: they stand their ground, well apart." : "Upright bars: they stand their ground."); break;
            case Sign.Around: l.Add(s.Behind ? "An arrow round the dot: it goes round behind its target." : "A broken ring round the dot: they surround their target."); break;
            case Sign.Place: l.Add(s.Place > 1 ? "A square in a wide ring: it keeps to a place, but strays far from it." : "A square in a ring: it keeps to the place it was sent to."); break;
            case Sign.Keg: l.Add("A burst: it lights its kegs."); break;
            case Sign.Hook: l.Add("A hook: it throws hooks."); break;
            case Sign.Beam: l.Add("A cross: it mends friends."); break;
            case Sign.Field: l.Add("Waves: it raises its jamming field."); break;
            case Sign.Horn: l.Add("A horn: it blows the captain's horn."); break;
        }
        if (s.Apart && s.Main != Sign.Stands) l.Add("Three small squares: they keep apart."); if (s.Reflex) l.Add("A border: it has a reflex."); if (s.Own) l.Add("A notch at the end: it's your own."); return l;
    }
}
