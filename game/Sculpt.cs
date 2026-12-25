using Godot;
namespace Macrocraft.Game;

/// <summary>
/// Builds one mesh out of many painted shapes, so a whole miniature is a single draw.
/// Shapes have cut edges in a lighter shade, the way a painter picks out edges on a small model.
/// </summary>
public sealed class Sculpt
{
    readonly List<Vector3> _v = new(), _n = new(); readonly List<Color> _c = new(); readonly List<Vector2> _u = new(), _o = new(); Vector3 _mid, _half = Vector3.One;
    /// <summary>Applied to every shape added while it is set.</summary>
    public Transform3D At = Transform3D.Identity;
    public readonly record struct Paint(Color C, float Rough = .75f, float Metal = 0, float Glow = 0, float Edge = .3f)
    {
        public Color Light => C.Lerp(new Color(1, .97f, .88f), Edge);
    }

    static Transform3D Place(Vector3 at, Vector3 deg) => new(Basis.FromEuler(deg * (MathF.PI / 180)), at);

    void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Color col, in Paint p)
    {
        // Godot draws clockwise faces.
        if ((b - a).Cross(c - a).Dot(na + nb + nc) > 0) { (b, c) = (c, b); (nb, nc) = (nc, nb); }
        Put(a, na, col, p); Put(b, nb, col, p); Put(c, nc, col, p);
    }
    void Put(Vector3 v, Vector3 n, Color c, in Paint p)
    {
        // Which way the outline swells: out from the middle of the shape, the same for every face that meets here.
        _o.Add(Fold((At.Basis * ((v - _mid) / _half)).Normalized()));
        v = At * v; n = (At.Basis * n).Normalized();
        // Lit from above and washed dark toward the feet, as miniatures are painted.
        float s = .84f + .2f * n.Y; c = new(c.R * s, c.G * s, c.B * s, 1 - p.Glow);
        _v.Add(v); _n.Add(n); _c.Add(c); _u.Add(new(p.Rough, p.Metal));
    }
    /// <summary>Packs a direction into two numbers.</summary>
    static Vector2 Fold(Vector3 d)
    {
        d /= MathF.Abs(d.X) + MathF.Abs(d.Y) + MathF.Abs(d.Z) + 1e-9f; return d.Y >= 0 ? new(d.X, d.Z) : new((1 - MathF.Abs(d.Z)) * (d.X >= 0 ? 1 : -1), (1 - MathF.Abs(d.X)) * (d.Z >= 0 ? 1 : -1));
    }
    void Around(Vector3 mid, Vector3 half) { _mid = mid; _half = new(MathF.Max(half.X, .001f), MathF.Max(half.Y, .001f), MathF.Max(half.Z, .001f)); }
    void Flat(ReadOnlySpan<Vector3> q, Vector3 outward, Color c, in Paint p)
    {
        var n = (q[1] - q[0]).Cross(q[2] - q[0]); if (n.LengthSquared() < 1e-14f) return; n = n.Normalized(); if (n.Dot(outward) < 0) n = -n;
        for (int i = 2; i < q.Length; i++) Tri(q[0], q[i - 1], q[i], n, n, n, c, p);
    }

    /// <param name="taper">Scale of the top compared with the bottom.</param>
    public Sculpt Box(Vector3 size, Vector3 at, Paint p, Vector3 rot = default, float bevel = .025f, float taper = 1)
    {
        var x = Place(at, rot); var h = size / 2; float b = MathF.Min(bevel, MathF.Min(h.X, MathF.Min(h.Y, h.Z)) * .6f);
        Vector3 V(int s, int axis)
        {
            float sx = (s & 1) != 0 ? 1 : -1, sy = (s & 2) != 0 ? 1 : -1, sz = (s & 4) != 0 ? 1 : -1; float t = sy > 0 ? taper : 1;
            return new(sx * (h.X - (axis == 0 ? 0 : b)) * t, sy * (h.Y - (axis == 1 ? 0 : b)), sz * (h.Z - (axis == 2 ? 0 : b)) * t);
        }
        var old = At; At = old * x; Around(Vector3.Zero, h); Span<Vector3> q = stackalloc Vector3[4];
        for (int a = 0; a < 3; a++) for (int side = 0; side < 2; side++)
        {
            int bit = 1 << a, b1 = 1 << ((a + 1) % 3), b2 = 1 << ((a + 2) % 3), s = side * bit;
            q[0] = V(s, a); q[1] = V(s | b1, a); q[2] = V(s | b1 | b2, a); q[3] = V(s | b2, a); Flat(q, q[0] + q[2], p.C, p);
        }
        for (int a = 0; a < 3; a++) for (int i = 0; i < 4; i++)
        {
            int run = 1 << a, a1 = (a + 1) % 3, a2 = (a + 2) % 3, s = ((i & 1) != 0 ? 1 << a1 : 0) | ((i & 2) != 0 ? 1 << a2 : 0);
            q[0] = V(s, a1); q[1] = V(s | run, a1); q[2] = V(s | run, a2); q[3] = V(s, a2); var o = q[0] + q[1] + q[2] + q[3]; Flat(q, o, o.Y >= -1e-4f ? p.Light : p.C, p);
        }
        for (int s = 0; s < 8; s++) { q[0] = V(s, 0); q[1] = V(s, 1); q[2] = V(s, 2); Flat(q[..3], q[0] + q[1] + q[2], p.Light, p); }
        At = old; return this;
    }

    /// <summary>A profile of (radius, height) points spun around the y axis.</summary>
    public Sculpt Spin(ReadOnlySpan<Vector2> profile, Vector3 at, Paint p, Vector3 rot = default, int sides = 14, bool facets = false, int lightBand = -1)
    {
        float wide = 0, lo = float.MaxValue, hi = float.MinValue; foreach (var r in profile) { wide = MathF.Max(wide, r.X); lo = MathF.Min(lo, r.Y); hi = MathF.Max(hi, r.Y); }
        var old = At; At = old * Place(at, rot); Around(new(0, (lo + hi) / 2, 0), new(wide, (hi - lo) / 2, wide));
        for (int i = 1; i < profile.Length; i++)
        {
            var a = profile[i - 1]; var b = profile[i]; var d = b - a; if (d.LengthSquared() < 1e-10f) continue; var nn = new Vector2(d.Y, -d.X).Normalized(); var col = i == lightBand ? p.Light : p.C;
            for (int j = 0; j < sides; j++)
            {
                float t0 = MathF.Tau * j / sides, t1 = MathF.Tau * (j + 1) / sides, tm = (t0 + t1) / 2;
                Vector3 P(Vector2 r, float t) => new(MathF.Cos(t) * r.X, r.Y, MathF.Sin(t) * r.X); Vector3 N(float t) { if (facets) t = tm; return new(MathF.Cos(t) * nn.X, nn.Y, MathF.Sin(t) * nn.X); }
                if (a.X > 1e-5f) Tri(P(a, t0), P(a, t1), P(b, t1), N(t0), N(t1), N(t1), col, p);
                if (b.X > 1e-5f) Tri(P(a, t0), P(b, t1), P(b, t0), N(t0), N(t1), N(t0), col, p);
            }
        }
        At = old; return this;
    }
    public Sculpt Cyl(float top, float bottom, float h, Vector3 at, Paint p, Vector3 rot = default, int sides = 14, bool facets = false)
    {
        float b = MathF.Min(.025f, MathF.Min(h, MathF.Max(top, .02f)) * .25f), y = h / 2;
        return Spin([new(0, -y), new(bottom, -y), new(top, y - b), new(MathF.Max(0, top - b), y), new(0, y)], at, p, rot, sides, facets, 3);
    }
    public Sculpt Ball(Vector3 size, Vector3 at, Paint p, Vector3 rot = default, int sides = 14)
    {
        var old = At; At = old * Place(at, rot) * new Transform3D(Basis.FromScale(size / 2), Vector3.Zero); Around(Vector3.Zero, Vector3.One); const int rings = 8; Span<Vector2> q = stackalloc Vector2[2];
        for (int i = 0; i < rings; i++)
        {
            float a0 = MathF.PI * i / rings, a1 = MathF.PI * (i + 1) / rings;
            for (int j = 0; j < sides; j++)
            {
                Vector3 S(float a, float t) => new(MathF.Sin(a) * MathF.Cos(t), -MathF.Cos(a), MathF.Sin(a) * MathF.Sin(t)); float t0 = MathF.Tau * j / sides, t1 = MathF.Tau * (j + 1) / sides;
                var A = S(a0, t0); var B = S(a0, t1); var C = S(a1, t1); var D = S(a1, t0); var e = size / 2; Vector3 N(Vector3 v) => v / (e * e);
                if (i > 0) Tri(A, B, C, N(A), N(B), N(C), p.C, p); if (i < rings - 1) Tri(A, C, D, N(A), N(C), N(D), p.C, p);
            }
        }
        At = old; return this;
    }
    /// <summary>A round bar from one point to another.</summary>
    public Sculpt Bar(Vector3 a, Vector3 b, float ra, float rb, Paint p, int sides = 10)
    {
        var d = b - a; float l = d.Length(); d /= l; var side = MathF.Abs(d.Y) > .99f ? Vector3.Right : d.Cross(Vector3.Up).Normalized(); var old = At;
        At = old * new Transform3D(new Basis(side, d, side.Cross(d)), (a + b) / 2); Cyl(rb, ra, l, Vector3.Zero, p, default, sides); At = old; return this;
    }
    /// <summary>A lumpy faceted stone that fills the given box.</summary>
    public Sculpt Rock(Vector3 size, Vector3 at, Paint p, Random rng, float yaw = 0, int sides = 7)
    {
        var old = At; At = old * Place(at, new(0, yaw, 0)); Around(Vector3.Zero, size / 2); const int rings = 4; var g = new Vector3[rings + 1, sides];
        for (int i = 0; i <= rings; i++) for (int j = 0; j < sides; j++)
        {
            float a = MathF.PI * i / rings, t = MathF.Tau * (j + (i % 2) * .5f) / sides, k = i is 0 or rings ? 1 : .82f + (float)rng.NextDouble() * .18f; float rr = MathF.Pow(MathF.Max(0, MathF.Sin(a)), .55f) * k;
            g[i, j] = new Vector3(rr * MathF.Cos(t), -MathF.Cos(a) * (i == rings ? .92f : k), rr * MathF.Sin(t)) * size / 2;
        }
        Span<Vector3> q = stackalloc Vector3[3];
        for (int i = 0; i < rings; i++) for (int j = 0; j < sides; j++)
        {
            int j1 = (j + 1) % sides; Vector3 A = g[i, j], B = g[i, j1], C = g[i + 1, j1], D = g[i + 1, j]; var col = i == rings - 1 ? p.Light : p.C.Lerp(p.Light, (float)rng.NextDouble() * .35f);
            void T(Vector3 a, Vector3 b, Vector3 c, Span<Vector3> t) { t[0] = a; t[1] = b; t[2] = c; Flat(t, a + b + c, col, p); }
            if (i % 2 == 0) { if (i > 0) T(A, B, D, q); T(B, C, D, q); } else { T(A, B, C, q); if (i < rings - 1) T(A, C, D, q); }
        }
        At = old; return this;
    }

    public ArrayMesh Mesh(Material? m = null)
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max);
        a[(int)Godot.Mesh.ArrayType.Vertex] = _v.ToArray(); a[(int)Godot.Mesh.ArrayType.Normal] = _n.ToArray(); a[(int)Godot.Mesh.ArrayType.Color] = _c.ToArray(); a[(int)Godot.Mesh.ArrayType.TexUV] = _u.ToArray(); a[(int)Godot.Mesh.ArrayType.TexUV2] = _o.ToArray();
        var mesh = new ArrayMesh(); if (_v.Count > 0) { mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, a); if (m != null) mesh.SurfaceSetMaterial(0, m); } return mesh;
    }
}
