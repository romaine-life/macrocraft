using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// The flags a captain can carry, and the one your own flies: a whole standard in your colour with a bugle on it. The enemy's two are drawn from outlines. They differ in shape, animal, brightness and movement, so nobody
/// has to tell colours apart: a black hound runs along a long torn pennant of pale cloth, and a white ram's skull hangs on a
/// heavy dark standard.
/// </summary>
public static class FlagArt
{
    static readonly Color Pale = new("e6d8b4"), Dark = new("1c0f12"), Black = new("17110f"), Bone = new("f4ead0"), Gold = new("e2b04a");
    // The hound runs to the left, 200 wide and 94 high. The skull looks at you, 100 by 100.
    static readonly float[] Hound = [4, 35, 16, 27, 27, 20, 36, 17, 49, 9, 48, 20, 58, 27, 74, 27, 96, 21, 118, 19, 136, 24, 146, 30, 164, 25, 182, 14, 198, 4, 188, 20, 170, 34, 154, 40, 160, 48, 178, 54, 197, 56, 193, 63, 172, 63, 150, 57, 156, 66, 172, 76, 188, 88, 178, 90, 158, 80, 138, 64, 124, 51, 108, 48, 90, 57, 76, 60, 62, 64, 44, 74, 24, 82, 10, 90, 8, 82, 24, 72, 44, 60, 52, 55, 38, 56, 18, 62, 2, 66, 4, 58, 22, 53, 44, 45, 46, 40, 34, 41, 22, 43, 10, 42];
    static readonly float[] Skull = [36, 30, 50, 26, 64, 30, 68, 42, 63, 56, 58, 72, 57, 86, 50, 92, 43, 86, 42, 72, 37, 56, 32, 42];

    /// <summary>A sheet of coverage from 0 to 1 that shapes are filled into.</summary>
    sealed class Sheet(int w, int h)
    {
        public readonly int W = w, H = h; public readonly float[] A = new float[w * h]; readonly float[] _row = new float[w + 1]; readonly List<float> _x = new();
        /// <summary>Fills an outline, or with a value of zero cuts it out.</summary>
        public Sheet Fill(IReadOnlyList<Vector2> p, float v = 1)
        {
            const int fine = 4; float lo = p.Min(q => q.Y), hi = p.Max(q => q.Y);
            for (int y = Math.Max(0, (int)lo); y < Math.Min(H, hi + 1); y++)
            {
                Array.Clear(_row);
                for (int s = 0; s < fine; s++)
                {
                    float t = y + (s + .5f) / fine; _x.Clear(); for (int i = 0; i < p.Count; i++) { var a = p[i]; var b = p[(i + 1) % p.Count]; if (a.Y <= t != b.Y <= t) _x.Add(a.X + (t - a.Y) / (b.Y - a.Y) * (b.X - a.X)); } _x.Sort();
                    for (int i = 0; i + 1 < _x.Count; i += 2) { float l = Math.Clamp(_x[i], 0, W), r = Math.Clamp(_x[i + 1], 0, W); for (int x = (int)l; x < Math.Min(W, r); x++) _row[x] += Math.Max(0, Math.Min(r, x + 1) - Math.Max(l, x)) / fine; }
                }
                for (int x = 0; x < W; x++) if (_row[x] > 0) A[y * W + x] = Mathf.Lerp(A[y * W + x], v, Math.Min(1, _row[x]));
            }
            return this;
        }
        public Sheet Dot(Vector2 at, float r, float v = 1) { var p = new Vector2[18]; for (int i = 0; i < 18; i++) p[i] = at + Vector2.FromAngle(i * MathF.Tau / 18) * r; return Fill(p, v); }
        public Sheet Line(Vector2 a, Vector2 b, float wide, float v = 1) { var n = (b - a).Normalized().Orthogonal() * wide / 2; return Fill([a + n, b + n, b - n, a - n], v); }
    }
    static List<Vector2> Smooth(float[] c, Vector2 at, float k, int n = 6)
    {
        int count = c.Length / 2; Vector2 P(int i) => new(c[(i + count) % count * 2], c[(i + count) % count * 2 + 1]); var o = new List<Vector2>(count * n);
        for (int i = 0; i < count; i++) for (int j = 0; j < n; j++) o.Add(at + P(i).CubicInterpolate(P(i + 1), P(i - 1), P(i + 2), j / (float)n) * k); return o;
    }
    static void DrawHound(Sheet s, Vector2 at, float wide) => s.Fill(Smooth(Hound, at, wide / 200));
    static void DrawRam(Sheet s, Vector2 at, float wide)
    {
        float k = wide / 100; Vector2 P(float x, float y) => at + new Vector2(x, y) * k;
        foreach (int side in new[] { -1, 1 })
        {
            // Each horn winds out from the crown, round and in again, thinner all the way, with ridges across it.
            (Vector2 At, float R) Horn(int i) { float t = i / 40f, a = Mathf.DegToRad(-150 + t * 430), r = 22 * (1 - t * .62f); return (P(50 + side * (28 + r * MathF.Cos(a)), 44 + r * MathF.Sin(a)), (9 * (1 - t) + 2.2f) * k); }
            for (int i = 0; i <= 40; i++) { var (c, r) = Horn(i); s.Dot(c, r); } for (int i = 4; i < 30; i += 4) { var (c, r) = Horn(i); var n = (Horn(i + 1).At - c).Normalized().Orthogonal() * r; s.Line(c - n, c + n, 1.6f * k, 0); }
        }
        s.Fill(Smooth(Skull, at, k), 0); s.Fill(Smooth(Skull, P(4, 3.5f), k * .92f)); foreach (int q in new[] { -1, 1 }) s.Fill([P(50 + q * 4, 46), P(50 + q * 13, 41), P(50 + q * 14, 50), P(50 + q * 7, 54)], 0); s.Fill([P(47, 85), P(50, 71), P(53, 85)], 0);
    }

    /// <summary>A bugle on its cord, 100 by 86: the sign of a captain who waits for your word.</summary>
    static void DrawHorn(Sheet s, Vector2 at, float wide)
    {
        float k = wide / 100; Vector2 P(float x, float y) => at + new Vector2(x, y) * k;
        // From the mouthpiece on the left, down and round to a wide bell on the right.
        (Vector2 At, float R) Tube(float t) { float a = Mathf.DegToRad(168 - 150 * t); return (P(47 + 37 * MathF.Cos(a), 38 + 33 * MathF.Sin(a)), (3.6f + 9.5f * MathF.Pow(t, 1.35f)) * k); }
        for (int i = 0; i <= 70; i++) { var (c, r) = Tube(i / 70f); s.Dot(c, r); } var (end, wideAt) = Tube(1); var way = (end - Tube(.94f).At).Normalized(); var side = way.Orthogonal(); s.Fill([end - way * 3 * k + side * wideAt, end + way * 9 * k + side * (wideAt + 5 * k), end + way * 9 * k - side * (wideAt + 5 * k), end - way * 3 * k - side * wideAt]);
        foreach (float t in new[] { .22f, .30f, .66f, .75f }) { var (c, r) = Tube(t); var n = (Tube(t + .01f).At - c).Normalized().Orthogonal() * (r + k); s.Line(c - n, c + n, 2.6f * k, 0); }
        var knot = P(48, 5); s.Line(Tube(.16f).At, knot, 3.4f * k); s.Line(Tube(.80f).At, knot, 3.4f * k); s.Dot(knot, 5.4f * k); s.Dot(knot, 2.2f * k, 0);
    }

    enum Use { Cloth, Icon, Emblem }
    static readonly Dictionary<(Flag, int, Use), ImageTexture> Made = new();
    /// <summary>The whole flag as it flies: cloth, torn edge, animal, and a band in the colour of the side it belongs to.</summary>
    public static ImageTexture Cloth(Flag h, int team) => Get(h, team, Use.Cloth);
    /// <summary>The flag on a short pole with a dark edge, for the interface. Readable at 20 pixels high.</summary>
    public static ImageTexture Icon(Flag h, int team = 1) => Get(h, team, Use.Icon);
    /// <summary>The animal alone, pale with a dark edge.</summary>
    public static ImageTexture Emblem(Flag h) => Get(h, 1, Use.Emblem);
    static ImageTexture Get(Flag h, int team, Use use)
    {
        if (Made.TryGetValue((h, team, use), out var t)) return t; using var img = Picture(h, team, use); return Made[(h, team, use)] = ImageTexture.CreateFromImage(img);
    }
    /// <summary>The sides changed colour. The same pictures are painted again, so everything that shows one follows.</summary>
    public static void Repaint() { foreach (var ((h, team, use), t) in Made) if (use != Use.Emblem) { using var img = Picture(h, team, use); t.SetImage(img); } }
    static Image Picture(Flag h, int team, Use use)
    {
        var p = use switch { Use.Cloth => Sew(h, team), Use.Icon => Pin(h, team), _ => Beast(h) }; var bytes = new byte[p.W * p.H * 4];
        for (int i = 0; i < p.C.Length; i++) { var c = p.C[i]; bytes[i * 4] = (byte)(Math.Clamp(c.R, 0, 1) * 255); bytes[i * 4 + 1] = (byte)(Math.Clamp(c.G, 0, 1) * 255); bytes[i * 4 + 2] = (byte)(Math.Clamp(c.B, 0, 1) * 255); bytes[i * 4 + 3] = (byte)(Math.Clamp(c.A, 0, 1) * 255); }
        var img = Image.CreateFromData(p.W, p.H, false, Image.Format.Rgba8, bytes); img.GenerateMipmaps(); return img;
    }
    /// <summary>A picture being made: colours in rows.</summary>
    readonly record struct Pic(Color[] C, int W, int H)
    {
        public float A(int x, int y) => x >= 0 && y >= 0 && x < W && y < H ? C[y * W + x].A : 0;
        public Pic Shrink(int w, int h)
        {
            var o = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float r = 0, g = 0, b = 0, a = 0; int n = 0, x0 = x * W / w, x1 = Math.Max(x0 + 1, (x + 1) * W / w), y0 = y * H / h, y1 = Math.Max(y0 + 1, (y + 1) * H / h);
                for (int j = y0; j < y1; j++) for (int i = x0; i < x1; i++) { var c = C[j * W + i]; r += c.R * c.A; g += c.G * c.A; b += c.B * c.A; a += c.A; n++; } o[y * w + x] = a > 0 ? new(r / a, g / a, b / a, a / n) : new(0, 0, 0, 0);
            }
            return new(o, w, h);
        }
        /// <summary>Puts a dark edge round the picture, on a sheet with that much more room on every side.</summary>
        public Pic Edge(int r, Color dark, float strong = .92f)
        {
            int w = W + 2 * r, h = H + 2 * r; var o = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float a = A(x - r, y - r), near = a; for (int dy = -r; dy <= r && near < 1; dy++) for (int dx = -r; dx <= r; dx++) if (dx * dx + dy * dy <= r * r + 1) near = MathF.Max(near, A(x - r + dx, y - r + dy));
                o[y * w + x] = a > .01f ? dark.Lerp(C[(y - r) * W + x - r] with { A = 1 }, a) with { A = MathF.Max(a, near * strong) } : dark with { A = near * strong };
            }
            return new(o, w, h);
        }
    }

    static Pic Sew(Flag h, int team)
    {
        bool hound = h == Flag.Hound, own = h == Flag.Own; int w = hound ? 512 : 288, high = hound ? 184 : 324; var cloth = new Sheet(w, high); var mark = new Sheet(w, high); var rng = new Random(5); float R(float a, float b) => a + (b - a) * (float)rng.NextDouble(); var p = new List<Vector2>();
        if (hound)
        {
            // Two torn tails.
            p.Add(new(0, 2)); for (int i = 1; i < 14; i++) p.Add(new(w * i / 14f, 2 + high * .25f * i / 14f + R(-2, 3)));
            foreach (var (x, y) in new[] { (.995f, .24f), (.93f, .33f), (.95f, .38f), (.84f, .42f), (.86f, .47f), (.74f, .52f), (.83f, .57f), (.80f, .62f), (.92f, .68f), (.89f, .74f) }) p.Add(new(w * x, high * y));
            for (int i = 12; i > 0; i--) p.Add(new(w * i / 14f, high - 2 - high * .25f * i / 14f + R(-3, 2))); p.Add(new(0, high - 2)); cloth.Fill(p);
            foreach (var (x, y, l) in new[] { (.70f, .40f, .035f), (.63f, .70f, .03f) }) cloth.Fill([new(w * x, high * y), new(w * (x + l), high * (y - .035f)), new(w * (x + l * 1.5f), high * (y + .02f)), new(w * (x + l * .7f), high * (y + .045f))], 0); DrawHound(mark, new(w * .10f, high * .17f), w * .56f);
        }
        else if (own)
        {
            // A whole, clean standard with a swallow's tail. Nobody has torn this one.
            p.Add(new(2, 0)); p.Add(new(w - 2, 0)); p.Add(new(w - 2, high - 3)); p.Add(new(w * .5f, high * .80f)); p.Add(new(2, high - 3)); cloth.Fill(p); DrawHorn(mark, new(w * .13f, high * .19f), w * .76f);
        }
        else
        {
            // A square weight of cloth, cut into three tabs at the foot.
            p.Add(new(2, 0)); p.Add(new(w - 2, 0)); float tab = (w - 4) / 3f; for (int i = 0; i < 3; i++) { float r = w - 2 - i * tab, d = high - 3 - R(0, 10); p.Add(new(r, d)); p.Add(new(r - tab + (i < 2 ? 13 : 0), d + R(-4, 3))); if (i < 2) { p.Add(new(r - tab + 13, high * .86f)); p.Add(new(r - tab, high * .86f)); } } cloth.Fill(p); DrawRam(mark, new(w * .09f, high * .10f), w * .82f);
        }
        var band = new Color((team == 0 ? Colours.Now.Ours : Colours.Now.Foes).Band); var o = new Color[w * high];
        for (int y = 0; y < high; y++) for (int x = 0; x < w; x++)
        {
            float u = x / (float)w, v = y / (float)high, weave = .94f + .06f * MathF.Sin(x * 1.9f) * MathF.Sin(y * 2.1f); Color c;
            if (hound) { float edge = MathF.Min(v - .25f * u, 1 - .25f * u - v); c = u < .065f ? band : edge < .055f ? Black : Pale; c = c.Lerp(Black, mark.A[y * w + x]); }
            else if (own)
            {
                // Filled with the colour of its side, where the enemy's flags only carry a band of it.
                float side = MathF.Min(u, 1 - u) * w, foot = ((.80f + .19f * MathF.Abs(u - .5f) * 2) - v) * high, line = MathF.Min(side, MathF.Min(v * high - high * .075f, foot)); c = v < .075f ? Gold : line is > 8 and < 15 ? Gold : band.Darkened(.32f); c = c.Lerp(Bone, mark.A[y * w + x]);
            }
            else { float side = MathF.Min(u, 1 - u) * w, top = v * high, foot = (.86f - v) * high, line = MathF.Min(side, MathF.Min(top - high * .075f, foot)); c = v < .075f ? band : line is > 9 and < 16 ? band.Lerp(Bone, .35f) : Dark; c = c.Lerp(Bone, mark.A[y * w + x]); }
            o[y * w + x] = new(c.R * weave, c.G * weave, c.B * weave, cloth.A[y * w + x]);
        }
        return new(o, w, high);
    }
    /// <summary>On a short pole. A dark edge all round makes it stand on snow and on sand alike.</summary>
    static Pic Pin(Flag h, int team)
    {
        bool hound = h == Flag.Hound; var f = Sew(h, team).Shrink(hound ? 124 : 72, hound ? 54 : 80); const int pole = 6, high = 84; int w = f.W + pole; var o = new Color[w * high];
        for (int y = 0; y < high; y++) for (int x = 0; x < w; x++) o[y * w + x] = x < pole ? new("d0ba8c") : y < f.H ? f.C[y * f.W + x - pole] : new(0, 0, 0, 0); return new Pic(o, w, high).Edge(3, Black);
    }
    static Pic Beast(Flag h)
    {
        bool hound = h == Flag.Hound; int w = hound ? 640 : 400, high = hound ? 310 : 400; var s = new Sheet(w, high); if (hound) DrawHound(s, new(8, 8), w - 16); else if (h == Flag.Own) DrawHorn(s, new(w * .06f, w * .10f), w * .88f); else DrawRam(s, new(w * .075f, w * -.01f), w * .85f); return new Pic(s.A.Select(a => Bone with { A = a }).ToArray(), w, high).Shrink(w * 3 / 8, high * 3 / 8).Edge(5, Black, .8f);
    }
    /// <summary>Draws the flag with the foot of its pole at a point.</summary>
    public static void Small(CanvasItem on, Vector2 foot, Flag h, float high, int team = 1) { if (h == Flag.None) return; var t = Icon(h, team); var z = t.GetSize(); float k = high / z.Y; on.DrawTextureRect(t, new(foot + new Vector2(-6 * k, -high), z * k), false); }

    /// <summary>The flags on the small map. One whose horn is up beats.</summary>
    public static void OnMap(CanvasItem on, BattleScreen b, Func<System.Numerics.Vector2, Vector2> at)
    {
        var f = b.Now; foreach (var h in f.Horns) { if (Of(f, h.Captain, b) is not { } u) continue; var p = at(u.Pos); bool up = u.Horn > 0; if (up) on.DrawArc(p, 5 + 9 * (1 - u.Horn), 0, MathF.Tau, 24, u.Team == 0 ? Ui.Mine : Ui.Bad, 2, true); else if (u.Turning > 0) on.DrawArc(p, 12, -MathF.PI / 2, -MathF.PI / 2 + MathF.Tau * u.Turning, 24, Ui.Accent, 2, true); Small(on, p + new Vector2(0, 2), h.Flag, up ? 24 : 18, h.Team); }
    }
    /// <summary>The captain as he is now, if he can be seen.</summary>
    static UnitFrame? Of(Frame f, int id, BattleScreen b) { for (int i = 0; i < f.Units.Length; i++) if (f.Units[i].Id == id) return b.View.ShowsAll || f.Seen[i] ? f.Units[i] : null; return null; }
    static readonly List<Vector2> Shown = new();
    /// <summary>A horn that goes up beyond the edge of the screen: his animal at the edge, with an arrow toward him.</summary>
    public static void HornsOutOfView(Control on, BattleScreen b)
    {
        var f = b.Now; Shown.Clear(); foreach (var h in f.Horns)
        {
            if (h.Raise <= 0 || Of(f, h.Captain, b) is not { } u) continue; var size = on.Size; var p = b.View.Screen(u.Pos, 1); var room = new Rect2(70, 80, size.X - 140, size.Y - 330); if (new Rect2(0, 0, size.X, size.Y - 160).HasPoint(p)) continue;
            var q = p.Clamp(room.Position, room.End); bool upright = q.X <= room.Position.X || q.X >= room.End.X; for (int i = 0; i < Shown.Count; i++) if (Shown[i].DistanceTo(q) < 104) { q = upright ? new(q.X, Shown[i].Y + 108) : new(Shown[i].X - 108, q.Y); i = -1; if (q.Y > room.End.Y || q.X < room.Position.X) break; } Shown.Add(q); var way = (p - q).Normalized(); var art = Emblem(h.Flag); var z = art.GetSize(); float k = 84 / z.X * (1 + .25f * MathF.Exp(-u.Horn * 8)); var c = h.Team == 0 ? Ui.Mine : Ui.Bad; var side = way.Orthogonal();
            on.DrawColoredPolygon([q + way * 62, q + way * 42 + side * 15, q + way * 42 - side * 15], c); on.DrawCircle(q, 44, new(0, 0, 0, .5f)); on.DrawCircle(q, 40, Ui.Ink); on.DrawArc(q, 40, 0, MathF.Tau, 40, c, 3, true); on.DrawTextureRect(art, new(q - z * k / 2, z * k), false);
        }
    }
    /// <summary>The flag and, in one sentence, what its captain waits for.</summary>
    public static Control Note(Flag h, int team = 1, int size = 17)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; row.AddThemeConstantOverride("separation", 10); var t = Icon(h, team); float high = size * 1.9f;
        row.AddChild(new TextureRect { Texture = t, CustomMinimumSize = new(high * 1.5f, high), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore }); var l = Ui.Label(Sim.Flags.Says(h), size); l.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; row.AddChild(l); return row;
    }
}
