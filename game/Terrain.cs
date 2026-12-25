using Godot; using Macrocraft.Sim;
using P = Macrocraft.Game.Sculpt.Paint;
namespace Macrocraft.Game;

/// <summary>The table itself: painted ground, scatter, ruins and timber. The same map always looks the same.</summary>
public static class Terrain
{
    static ImageTexture? _soft, _grit;
    static ImageTexture Noise(FastNoiseLite.NoiseTypeEnum type, float freq, int octaves, int seed)
    {
        using var n = new FastNoiseLite { NoiseType = type, Frequency = freq, FractalOctaves = octaves, Seed = seed, CellularReturnType = FastNoiseLite.CellularReturnTypeEnum.Distance };
        using var i = n.GetSeamlessImage(512, 512); i.GenerateMipmaps(); return ImageTexture.CreateFromImage(i);
    }
    public static ImageTexture Soft => _soft ??= Noise(FastNoiseLite.NoiseTypeEnum.SimplexSmooth, .01f, 5, 11);
    public static ImageTexture Grit => _grit ??= Noise(FastNoiseLite.NoiseTypeEnum.Simplex, .07f, 4, 23);

    static float Outside(Wall w, float x, float y)
    {
        float dx = MathF.Max(MathF.Max(w.X - x, x - w.X - w.W), 0), dy = MathF.Max(MathF.Max(w.Y - y, y - w.Y - w.H), 0); return MathF.Sqrt(dx * dx + dy * dy);
    }
    static float ToWalls(Wall[] ws, float x, float y) { float d = 99; foreach (var w in ws) d = MathF.Min(d, Outside(w, x, y)); return d; }
    static float Smooth(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }

    static readonly List<(string Key, Node3D Made)> Kept = new();
    /// <summary>Tables already built are copied, sharing their meshes and textures, so a retry is instant. Room for the whole campaign, because the main menu shows any of it.</summary>
    /// <param name="gates">Places a road should lead to.</param>
    public static void Build(Node3D into, float w, float h, Wall[] walls, TableTop top = TableTop.Meadow, Vector2[]? gates = null)
    {
        gates ??= []; while (!_gone) { Ready(w, h, walls, top, gates); lock (Kept) if (Find(Key(w, h, walls, top, gates))) { into.AddChild(Kept[^1].Made.Duplicate()); return; } }
    }
    /// <summary>Makes sure that a table is built, on whatever thread this is called from. A page that knows what it will show calls it on another thread, so that showing it takes no time.</summary>
    public static void Ready(float w, float h, Wall[] walls, TableTop top, Vector2[] gates)
    {
        string key = Key(w, h, walls, top, gates); lock (Kept) if (Find(key)) return;
        lock (Making)
        {
            lock (Kept) if (_gone || Find(key)) return; var n = new Node3D(); Make(n, w, h, walls, top, gates);
            lock (Kept) { Kept.Add((key, n)); if (Kept.Count > 14) { Kept[0].Made.Free(); Kept.RemoveAt(0); } }
        }
    }
    static string Key(float w, float h, Wall[] walls, TableTop top, Vector2[] gates) => $"{top} {w} {h} {string.Join(' ', walls)} {string.Join(' ', gates)}";
    /// <summary>Moves it to the end, so that the ones nobody has looked at for longest go first.</summary>
    static bool Find(string key) { int i = Kept.FindIndex(x => x.Key == key); if (i < 0) return false; Kept.Add(Kept[i]); Kept.RemoveAt(i); return true; }
    static readonly object Making = new(); static bool _gone;
    /// <summary>The game is closing. A table still being built is waited for, since nothing of the engine may be touched after this.</summary>
    public static void Forget() { bool mine = System.Threading.Monitor.TryEnter(Making, 2000); _gone = true; if (mine) System.Threading.Monitor.Exit(Making); lock (Kept) { foreach (var (_, n) in Kept) n.Free(); Kept.Clear(); } }

    static void Make(Node3D into, float w, float h, Wall[] walls, TableTop top, Vector2[] gates)
    {
        var look = TableLook.Of(top);
        int seed = (int)(w * 31 + h * 57) + walls.Length * 101; foreach (var q in walls) seed = seed * 17 + (int)(q.X * 3 + q.Y * 5 + q.W * 7 + q.H * 11);
        using var n = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Seed = seed, Frequency = .06f, FractalOctaves = 3 };
        var paths = Paths(w, h, walls, n, seed, gates);

        const int res = 6; int iw = (int)(w * res), ih = (int)(h * res); var px = new byte[iw * ih * 4];
        // Broad noise is sampled on a coarse grid; the shader adds the fine detail.
        int nw = (int)(w * 2) + 2, nh = (int)(h * 2) + 2; var tone = new float[nw * nh]; var width = new float[nw * nh];
        for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++) { tone[y * nw + x] = n.GetNoise2D(x / 2f, y / 2f); width[y * nw + x] = n.GetNoise2D(x * .85f, y * .85f + 700); }
        float Mix(float[] f, float x, float y) { int x0 = (int)(x *= 2), y0 = (int)(y *= 2); x -= x0; y -= y0; int o = y0 * nw + x0; return Mathf.Lerp(Mathf.Lerp(f[o], f[o + 1], x), Mathf.Lerp(f[o + nw], f[o + nw + 1], x), y); }
        // No path shows further out than this, so each stretch of one is measured only against the ground around it.
        const float far = 2.42f; var near = new float[iw * ih]; Array.Fill(near, 1e9f);
        foreach (var p in paths) for (int i = 1; i < p.Length; i++)
        {
            var a = p[i - 1]; var d = p[i] - a; int x0 = Math.Max(0, (int)((MathF.Min(a.X, p[i].X) - far) * res)), x1 = Math.Min(iw - 1, (int)((MathF.Max(a.X, p[i].X) + far) * res)), y0 = Math.Max(0, (int)((MathF.Min(a.Y, p[i].Y) - far) * res)), y1 = Math.Min(ih - 1, (int)((MathF.Max(a.Y, p[i].Y) + far) * res));
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) near[y * iw + x] = MathF.Min(near[y * iw + x], Toward(new((x + .5f) / res, (y + .5f) / res), a, d));
        }
        System.Threading.Tasks.Parallel.For(0, ih, y =>
        {
            for (int x = 0; x < iw; x++)
            {
                float gx = (x + .5f) / res, gy = (y + .5f) / res, d = MathF.Sqrt(near[y * iw + x]), rock = ToWalls(walls, gx, gy), edge = MathF.Min(MathF.Min(gx, w - gx), MathF.Min(gy, h - gy)); int o = (y * iw + x) * 4;
                float wide = .75f + Mix(width, gx, gy) * .9f; px[o] = B(1 - Smooth(wide * .25f, wide + .75f, d)); px[o + 1] = B(1 - Smooth(.1f, 1.5f, rock)); px[o + 2] = B(.5f + Mix(tone, gx, gy) * .75f); px[o + 3] = B(1 - Smooth(.05f, .3f, edge));
            }
        });
        static byte B(float v) => (byte)(Math.Clamp(v, 0, 1) * 255);
        var ground = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/ground.gdshader") };
        using var control = Image.CreateFromData(iw, ih, false, Image.Format.Rgba8, px); ground.SetShaderParameter("control", ImageTexture.CreateFromImage(control)); ground.SetShaderParameter("soft", Soft); ground.SetShaderParameter("grit", Grit); ground.SetShaderParameter("size", new Vector2(w, h)); look.Paint(ground);
        into.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new(w, h) }, Position = new(w / 2, 0, h / 2), MaterialOverride = ground, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        Scatter(into, w, h, walls, paths, n, seed, top); if (walls.Length > 0) into.AddChild(new MeshInstance3D { Mesh = Ruins(walls, seed, look) }); Table(into, w, h);
    }

    // ------------------------------------------------------------------ paths

    static List<Vector2[]> Paths(float w, float h, Wall[] walls, FastNoiseLite n, int seed, Vector2[] gates)
    {
        var list = new List<Vector2[]>(); const int c = 48;
        Vector2[] Line(Func<float, Vector2> f)
        {
            var p = new Vector2[c + 1]; for (int i = 0; i <= c; i++) p[i] = f(i / (float)c);
            // Slide off the ruins, then ease out the kinks.
            for (int pass = 0; pass < 12; pass++)
            {
                for (int i = 0; i <= c; i++) foreach (var q in walls)
                {
                    float m = 1.5f; if (p[i].X < q.X - m || p[i].X > q.X + q.W + m || p[i].Y < q.Y - m || p[i].Y > q.Y + q.H + m) continue;
                    float up = q.Y - m, dn = q.Y + q.H + m; bool canUp = up > .5f, canDn = dn < h - .5f; float to = (!canDn || (canUp && p[i].Y - up < dn - p[i].Y)) ? up : dn; if (canUp || canDn) p[i].Y = Mathf.Lerp(p[i].Y, to, .7f);
                }
                for (int i = 1; i < c; i++) p[i] = (p[i - 1] + p[i] * 2 + p[i + 1]) / 4;
            }
            return p;
        }
        list.Add(Line(t => new(t * w, h * .52f + n.GetNoise2D(t * w * .7f, 900) * h * .42f)));
        float at = w * (.32f + .36f * ((seed & 1023) / 1023f)); list.Add(Line(t => new(at + n.GetNoise2D(t * h, 400) * 7, t * h)));
        // A gate stands across a road that comes from the middle.
        foreach (var g in gates) { var mid = list[0][c / 2]; list.Add(Line(t => g.Lerp(mid, t) + (mid - g).Normalized().Orthogonal() * n.GetNoise2D(t * 24, 60 + g.Y) * 7 * MathF.Sin(t * MathF.PI))); }
        return list;
    }
    static float PathAt(List<Vector2[]> paths, float x, float y)
    {
        float best = 1e9f; var q = new Vector2(x, y);
        foreach (var p in paths) for (int i = 1; i < p.Length; i++) best = MathF.Min(best, Toward(q, p[i - 1], p[i] - p[i - 1]));
        return MathF.Sqrt(best);
    }
    /// <summary>How far a point is from one stretch of path, squared.</summary>
    static float Toward(Vector2 q, Vector2 a, Vector2 d) { float t = Math.Clamp((q - a).Dot(d) / MathF.Max(1e-6f, d.LengthSquared()), 0, 1); return (q - a - d * t).LengthSquared(); }

    // ------------------------------------------------------------------ scatter

    static readonly Dictionary<(int, TableTop), ArrayMesh> Bits = new();
    static ArrayMesh Tuft(int kind, TableTop top)
    {
        lock (Bits) { if (Bits.TryGetValue((kind, top), out var have)) return have; return Bits[(kind, top)] = Grow(kind, top); }
    }
    static ArrayMesh Grow(int kind, TableTop top)
    {
        var look = TableLook.Of(top); var s = new Sculpt(); var rng = new Random(kind + 5);
        if (kind == 2) { s.Rock(new(.26f, .17f, .2f), new(0, .04f, 0), new(look.Stone, .95f, 0, 0, .3f), rng, 0, 6).Rock(new(.13f, .1f, .12f), new(.19f, .02f, .07f), new(look.Chip, .95f), rng, 40, 5); return s.Mesh(Models.Paint); }
        var green = kind == 0 ? new P(look.Grass, 1, 0, 0, .3f) : new P(look.Straw, 1, 0, 0, .3f);
        for (int i = 0; i < 11; i++) { float an = i * 2.4f, d = .02f + .012f * i, lean = .05f + .05f * (float)rng.NextDouble(), l = .13f + .09f * (float)rng.NextDouble(); var o = new Vector3(MathF.Cos(an), 0, MathF.Sin(an)); s.Bar(o * d, o * (d + lean) + new Vector3(0, l, 0), .024f, .003f, green, 3); }
        return s.Mesh(Models.Paint);
    }

    static void Scatter(Node3D into, float w, float h, Wall[] walls, List<Vector2[]> paths, FastNoiseLite n, int seed, TableTop top)
    {
        float lush = TableLook.Of(top).Lush; var rng = new Random(seed); float R() => (float)rng.NextDouble(); var put = new List<Transform3D>[] { new(), new(), new() };
        for (int i = 0; i < w * h * 1.1f; i++)
        {
            float x = .5f + R() * (w - 1), y = .5f + R() * (h - 1), rock = ToWalls(walls, x, y), d = PathAt(paths, x, y), g = n.GetNoise2D(x * 3, y * 3); if (rock < .16f) continue;
            // Grass gathers in clumps and along the ruins; stones along the paths. The open middle stays clear for units.
            bool byRock = rock < .7f; int kind = d < 1.6f ? 2 : g > .28f ? 1 : 0; float keep = kind == 2 ? (d > .6f ? .45f : .1f) : byRock ? .9f : MathF.Max(0, g - .02f) * 1.6f; if (R() > keep * (kind == 2 ? 1 : lush)) continue;
            float s = (kind == 2 ? .45f : .7f) + R() * .6f; put[kind].Add(new(new Basis(Vector3.Up, R() * MathF.Tau).Scaled(new(s, s * (.8f + R() * .4f), s)), new(x, 0, y)));
        }
        for (int k = 0; k < 3; k++)
        {
            if (put[k].Count == 0) continue; var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Tuft(k, top), InstanceCount = put[k].Count };
            for (int i = 0; i < put[k].Count; i++) mm.SetInstanceTransform(i, put[k][i]); into.AddChild(new MultiMeshInstance3D { Multimesh = mm });
        }
    }

    // ------------------------------------------------------------------ ruins

    /// <summary>Broken stonework whose outer faces sit exactly on the edge of the wall that blocks movement.</summary>
    static ArrayMesh Ruins(Wall[] walls, int seed, TableLook look)
    {
        var s = new Sculpt(); var rng = new Random(seed ^ 77); float R() => (float)rng.NextDouble();
        P Shade(string c, float v) => new(new Color(c).Lightened(v * .12f).Darkened((1 - v) * .12f) * look.Wall, .92f, 0, 0, .28f); P earth = new(look.Rubble, 1), moss = new(look.Cap, 1, 0, 0, .2f); bool deep = look.Capped > .5f;
        foreach (var w in walls)
        {
            float cx = w.X + w.W / 2, cz = w.Y + w.H / 2, depth = MathF.Min(.55f, MathF.Min(w.W, w.H) / 2);
            // One unbroken footing marks the true edge on the ground.
            s.Box(new(w.W, .3f, w.H), new(cx, .12f, cz), Shade("57524a", .4f), default, .05f);
            void Side(bool alongX, bool far)
            {
                float len = alongX ? w.W : w.H - depth * 2, t = 0; if (len <= .05f) return;
                while (t < len - .01f)
                {
                    float l = .55f + R() * .6f; if (len - t - l < .4f) l = len - t; float top = .62f + .3f * MathF.Sin(t * .9f + w.X) + R() * .35f, y = .27f; float a = (alongX ? w.X : w.Y + depth) + t + l / 2, face = (far ? 1 : -1);
                    while (y < top) { float hh = .26f + R() * .12f, inset = R() * .035f; var size = alongX ? new Vector3(l - .02f, hh, depth) : new Vector3(depth, hh, l - .02f); float off = ((alongX ? w.H : w.W) - depth) / 2 - inset; s.Box(size, alongX ? new(a, y + hh / 2, cz + face * off) : new(cx + face * off, y + hh / 2, a), Shade(R() < .3f ? "80735f" : "716d64", R()), default, .045f); y += hh; }
                    if (R() < look.Capped) s.Rock(new(deep ? l * .96f : MathF.Min(l, .5f), deep ? .16f : .1f, depth * (deep ? .95f : .8f)), alongX ? new(a, y + .01f, cz + face * ((w.H - depth) / 2)) : new(cx + face * ((w.W - depth) / 2), y + .01f, a), moss, rng, 0, 6);
                    t += l;
                }
            }
            Side(true, false); Side(true, true); if (w.H > depth * 2 + .1f) { Side(false, false); Side(false, true); }
            float iw = w.W - depth * 2, ih = w.H - depth * 2; if (iw < .2f || ih < .2f) continue;
            // Rubble and earth fill the middle, higher toward the centre.
            s.Box(new(iw + .1f, .5f, ih + .1f), new(cx, .4f, cz), earth, default, .02f); int count = (int)Math.Clamp(iw * ih * 2.6f, 2, 90);
            for (int i = 0; i < count; i++) { float x = (R() - .5f) * iw * .9f, z = (R() - .5f) * ih * .9f, mid = 1 - MathF.Max(MathF.Abs(x) / iw, MathF.Abs(z) / ih) * 2, sz = MathF.Min(MathF.Min(iw, ih), .55f + R() * .7f); s.Rock(new(sz, sz * .75f, sz * .9f), new(cx + x, .6f + mid * .55f, cz + z), R() < look.Capped * .67f ? moss : Shade("5a564e", R()), rng, R() * 360); }
        }
        return s.Mesh(Models.Paint);
    }

    // ------------------------------------------------------------------ the table

    static void Table(Node3D into, float w, float h)
    {
        ShaderMaterial Timber(bool turned, float plank, Color dark, Color light) { var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/wood.gdshader") }; m.SetShaderParameter("soft", Soft); m.SetShaderParameter("turned", turned ? 1f : 0f); m.SetShaderParameter("plank", plank); m.SetShaderParameter("dark", new Vector3(dark.R, dark.G, dark.B)); m.SetShaderParameter("light", new Vector3(light.R, light.G, light.B)); return m; }
        void Beam(Vector3 size, Vector3 at, Material m) { var s = new Sculpt(); s.Box(size, Vector3.Zero, new(Colors.White), default, .12f); into.AddChild(new MeshInstance3D { Mesh = s.Mesh(m), Position = at }); }
        Color d = new(.045f, .02f, .009f), l = new(.23f, .115f, .05f); var along = Timber(false, 0, d, l); var across = Timber(true, 0, d, l); const float f = 1.1f;
        Beam(new(w + f * 2, .9f, f), new(w / 2, -.17f, -f / 2), along); Beam(new(w + f * 2, .9f, f), new(w / 2, -.17f, h + f / 2), along); Beam(new(f, .9f, h), new(-f / 2, -.17f, h / 2), across); Beam(new(f, .9f, h), new(w + f / 2, -.17f, h / 2), across);
        var desk = Timber(false, 3.2f, new(.012f, .007f, .005f), new(.06f, .032f, .018f)); desk.SetShaderParameter("lamp", new Vector4(w / 2, h / 2, w / 2 + f, h / 2 + f)); into.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new(w + 90, h + 90) }, Position = new(w / 2, -.6f, h / 2), MaterialOverride = desk, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // Brass corners, and things left lying on the table by whoever is playing.
        var s = new Sculpt(); P brass = new(new("c9973f"), .32f, .8f, 0, .4f), bone = new(new("eadfc6"), .5f), ink = new(new("2a2320"), .6f), red = new(new("8c2f26"), .5f), blue = new(new("2f5f94"), .5f);
        foreach (float x in new[] { -f / 2, w + f / 2 }) foreach (float z in new[] { -f / 2, h + f / 2 }) { s.Box(new(f + .06f, .06f, f + .06f), new(x, .29f, z), brass, default, .025f); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) s.Ball(new(.16f, .1f, .16f), new(x + a * .36f, .33f, z + b * .36f), brass, default, 10); }
        void Die(float x, float z, float yaw, P c) { var t = s.At; s.At = new(new Basis(Vector3.Up, yaw), new(x, -.18f, z)); s.Box(new(.8f, .8f, .8f), Vector3.Zero, c, default, .1f); foreach (var (px, pz) in new[] { (-.2f, -.2f), (.2f, .2f), (0f, 0f), (-.2f, .2f), (.2f, -.2f) }) s.Ball(new(.15f, .04f, .15f), new(px, .4f, pz), c.C.R > .8f ? ink : bone, default, 8); s.At = t; }
        Die(w * .3f, -f - 1.4f, .5f, bone); Die(w * .3f + 1.2f, -f - 1.9f, 1.1f, red); Die(w + f + 1.6f, h * .35f, .3f, bone); Die(-f - 1.7f, h * .6f, .8f, blue);
        s.Bar(new(w * .62f, -.42f, -f - 1.2f), new(w * .62f + 4.2f, -.42f, -f - 1.9f), .17f, .13f, new(new("7b2d22"), .4f), 10).Bar(new(w * .62f + 4.2f, -.42f, -f - 1.9f), new(w * .62f + 4.7f, -.42f, -f - 1.98f), .15f, .15f, brass, 10).Bar(new(w * .62f + 4.7f, -.42f, -f - 1.98f), new(w * .62f + 5.3f, -.42f, -f - 2.08f), .13f, .01f, ink, 8);
        into.AddChild(new MeshInstance3D { Mesh = s.Mesh(Models.Paint) });
    }
}
