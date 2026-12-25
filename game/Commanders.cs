using Godot; using Macrocraft.Sim;
using P = Macrocraft.Game.Sculpt.Paint;
namespace Macrocraft.Game;

// The three rivals as miniatures: from the waist up, at three times the size of a unit and with finer work, because they are only ever seen close up. They face +X like the rest.
public static partial class Models
{
    static ShaderMaterial? _close;
    static ShaderMaterial Close { get { if (_close != null) return _close; _close = new() { Shader = Paint.Shader }; _close.SetShaderParameter("grain", Terrain.Grit); _close.SetShaderParameter("glow", 2.2f); return _close; } }

    /// <summary>The slow part, a few hundred thousand triangles. It touches nothing but its own lists, so it can run beside the game.</summary>
    public static (Sculpt Body, List<Sheet> Cloth) CommanderShape(string who)
    {
        var s = new Sculpt(); var r = new Random(who.Length * 7 + who[0]); var sheets = new List<Sheet>(); switch (who) { case "rusk": Rusk(s, r, sheets); break; case "fen": Fen(s, r, sheets); break; case "burr": Burr(s, r, sheets); break; case "tarn": Tarn(s, r, sheets); break; case "wick": Wick(s, r, sheets); break; case "vane": Vane(s, r, sheets); break; default: Quill(s, r, sheets); break; } return (s, sheets);
    }
    public static MeshInstance3D Commander((Sculpt Body, List<Sheet> Cloth) shape)
    {
        var body = new MeshInstance3D { Mesh = shape.Body.Mesh(Close) }; foreach (var c in shape.Cloth) if (c.I.Length > 0)
        {
            var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = c.V; a[(int)Mesh.ArrayType.Normal] = c.N; a[(int)Mesh.ArrayType.Color] = c.C; a[(int)Mesh.ArrayType.TexUV] = c.U; a[(int)Mesh.ArrayType.TexUV2] = new Vector2[c.V.Length]; a[(int)Mesh.ArrayType.Index] = c.I;
            var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); m.SurfaceSetMaterial(0, Close); body.AddChild(new MeshInstance3D { Mesh = m });
        }
        return body;
    }

    /// <summary>Cloth or hair, ready to draw.</summary>
    public sealed record Sheet(Vector3[] V, Vector3[] N, Color[] C, Vector2[] U, int[] I);
    /// <summary>Many thin strands in one go: four sides each, bent through a few points and running out to a tip.</summary>
    sealed class Hair(P paint)
    {
        readonly List<Vector3> _v = new(), _n = new(); readonly List<Color> _c = new(); readonly List<int> _i = new();
        public void Add(P tone, float from, float to, params Vector3[] at)
        {
            var side = Vector3.Zero; for (int k = 0; k < at.Length; k++)
            {
                var d = (at[Math.Min(k + 1, at.Length - 1)] - at[Math.Max(k - 1, 0)]).Normalized(); side = side == Vector3.Zero ? d.Cross(MathF.Abs(d.Y) > .9f ? Vector3.Right : Vector3.Up).Normalized() : (side - d * d.Dot(side)).Normalized(); var up = side.Cross(d); float w = Mathf.Lerp(from, to, k / (at.Length - 1f));
                for (int e = 0; e < 4; e++) { var o = e switch { 0 => side, 1 => up, 2 => -side, _ => -up }; float lit = .84f + .2f * o.Y; int here = _v.Count; _v.Add(at[k] + o * w); _n.Add(o); _c.Add(new(tone.C.R * lit, tone.C.G * lit, tone.C.B * lit)); if (k == 0) continue; int next = e == 3 ? here - 3 : here + 1; _i.AddRange([here - 4, next, here, here - 4, next - 4, next]); }
            }
        }
        public Sheet Done(Transform3D at) { for (int k = 0; k < _v.Count; k++) { _v[k] = at * _v[k]; _n[k] = (at.Basis * _n[k]).Normalized(); } var u = new Vector2[_v.Count]; Array.Fill(u, new(paint.Rough, paint.Metal)); return new(_v.ToArray(), _n.ToArray(), _c.ToArray(), u, _i.ToArray()); }
        public Sheet Done() => Done(Transform3D.Identity);
    }
    static float Vary(Random r, float by) => 1 + ((float)r.NextDouble() * 2 - 1) * by;
    static P Shade(P p, float k) => p with { C = new(p.C.R * k, p.C.G * k, p.C.B * k) };
    /// <summary>A bent bar through some points, thinner toward the end.</summary>
    static void Bend(Sculpt s, P p, float from, float to, int sides, params Vector3[] at) { for (int i = 1; i < at.Length; i++) { float a = Mathf.Lerp(from, to, (i - 1f) / (at.Length - 1)), b = Mathf.Lerp(from, to, i / (at.Length - 1f)); s.Bar(at[i - 1], at[i], a, b, p, sides); if (i < at.Length - 1) s.Ball(Vector3.One * b * 2, at[i], p, default, sides); } }
    /// <summary>A line drawn smoothly through a few points.</summary>
    static Vector3[] Curve(int n, params Vector3[] at) { var l = new Vector3[n + 1]; for (int i = 0; i <= n; i++) { float t = i / (float)n * (at.Length - 1); int j = Math.Min((int)t, at.Length - 2); l[i] = at[j].CubicInterpolate(at[j + 1], at[Math.Max(0, j - 1)], at[Math.Min(at.Length - 1, j + 2)], t - j); } return l; }
    static Vector2[] Smooth(int n, params Vector2[] at) => Curve(n, at.Select(v => new Vector3(MathF.Max(0, v.X), v.Y, 0)).ToArray()).Select(v => new Vector2(MathF.Max(0, v.X), v.Y)).ToArray();
    /// <summary>
    /// A sheet of cloth: a point for every pair of steps from 0 to 1. It is lit smoothly,
    /// and like any painted miniature it is darker in the creases and lighter along the folds.
    /// </summary>
    static Sheet Cloth(int nu, int nv, P p, Func<float, float, Vector3> at, Func<float, float, float>? tone = null, bool both = false)
    {
        var g = new Vector3[nu + 1, nv + 1]; for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++) g[i, j] = at(i / (float)nu, j / (float)nv);
        var n = new Vector3[nu + 1, nv + 1]; var c = new Color[nu + 1, nv + 1];
        for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++) { var u = g[Math.Min(i + 1, nu), j] - g[Math.Max(i - 1, 0), j]; var v = g[i, Math.Min(j + 1, nv)] - g[i, Math.Max(j - 1, 0)]; var x = u.Cross(v); n[i, j] = x.LengthSquared() > 1e-14f ? x.Normalized() : Vector3.Up; }
        // The outside is the side that faces away from the middle.
        var mid = Vector3.Zero; foreach (var x in g) mid += x / g.Length; float away = 0; for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++) away += (g[i, j] - mid).Dot(n[i, j]); bool turn = away < 0; if (turn) for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++) n[i, j] = -n[i, j];
        for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++)
        {
            const int w = 3; var near = (g[Math.Max(i - w, 0), j] + g[Math.Min(i + w, nu), j] + g[i, Math.Max(j - w, 0)] + g[i, Math.Min(j + w, nv)]) / 4; float up = i < w || j < w || i > nu - w || j > nv - w ? 0 : (g[i, j] - near).Dot(n[i, j]);
            float k = (.86f + .16f * MathF.Abs(n[i, j].Y)) * Math.Clamp(1 + up * 38, .4f, 1.55f) * (tone?.Invoke(i / (float)nu, j / (float)nv) ?? 1); c[i, j] = new(p.C.R * k, p.C.G * k, p.C.B * k, 1 - p.Glow);
        }
        int one = (nu + 1) * (nv + 1), sides = both ? 2 : 1; var vs = new Vector3[one * sides]; var ns = new Vector3[one * sides]; var cs = new Color[one * sides]; var us = new Vector2[one * sides]; Array.Fill(us, new(p.Rough, p.Metal)); var index = new int[nu * nv * 6 * sides]; int o = 0;
        for (int side = 0; side < sides; side++) for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++) { int k = side * one + i * (nv + 1) + j; vs[k] = g[i, j] - n[i, j] * side * .012f; ns[k] = side == 0 ? n[i, j] : -n[i, j]; cs[k] = c[i, j]; }
        for (int side = 0; side < sides; side++) for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++) { int k = side * one + i * (nv + 1) + j, r = k + nv + 1; if (side == 0 != turn) { index[o++] = k; index[o++] = r + 1; index[o++] = r; index[o++] = k; index[o++] = k + 1; index[o++] = r + 1; } else { index[o++] = k; index[o++] = r; index[o++] = r + 1; index[o++] = k; index[o++] = r + 1; index[o++] = k + 1; } }
        return new(vs, ns, cs, us, index);
    }
    /// <summary>One rounded fold after another, with tighter creases between them.</summary>
    static float Pleat(float x) => MathF.Pow(.5f + .5f * MathF.Sin(x), .62f);
    static float Ease(float from, float to, float x) { float t = Math.Clamp((x - from) / (to - from), 0, 1); return t * t * (3 - 2 * t); }
    static Vector3 Along(Vector3[] at, float t) { t = Math.Clamp(t, 0, 1) * (at.Length - 1); int i = Math.Min((int)t, at.Length - 2); return at[i].CubicInterpolate(at[i + 1], at[Math.Max(0, i - 1)], at[Math.Min(at.Length - 1, i + 2)], t - i); }
    /// <summary>A sleeve along a line, bunched up at the elbow.</summary>
    static Sheet Sleeve(P p, float from, float to, float phase, params Vector3[] line) => Cloth(90, 44, p, (u, v) =>
    {
        var mid = Along(line, u); var d = (Along(line, u + .02f) - Along(line, u - .02f)).Normalized(); var side = d.Cross(Vector3.Up).Normalized(); var top = side.Cross(d); float a = v * MathF.Tau, w = Mathf.Lerp(from, to, u), bunch = .3f + .7f * MathF.Exp(-MathF.Pow((u - .5f) / .24f, 2));
        w += w * .2f * bunch * (Pleat(u * 30 + 1.5f * MathF.Sin(a + phase) + .8f * MathF.Sin(a * 2 + u * 5 + phase)) - .5f) + w * .05f * MathF.Sin(a * 3 + u * 9 + phase); if (u > .96f) w *= 1 - (u - .96f) * 4; return mid + (side * MathF.Cos(a) + top * MathF.Sin(a)) * w - new Vector3(0, w * .12f * bunch, 0);
    });
    /// <summary>Folds in cloth: soft ridges half sunk into it, unevenly spaced, along the line given for a step from 0 to 1.</summary>
    static void Folds(Sculpt s, Random r, P p, int n, float thick, Func<float, Vector3[]> line) { for (int i = 0; i < n; i++) { float t = Math.Clamp((i + .5f + ((float)r.NextDouble() - .5f) * .9f) / n, 0, 1), k = thick * (.45f + (float)r.NextDouble() * .85f); Bend(s, Shade(p, Vary(r, .1f)), k * .55f, k, 7, line(t)); } }
    /// <summary>Works on the surface of a rounded shape: outward is +X, up is +Y. Angles in degrees, 0 is the front.</summary>
    static void On(Sculpt s, Vector3 mid, Vector3 half, float around, float up, Action<Sculpt> work, float turn = 0)
    {
        float a = around * MathF.PI / 180, e = up * MathF.PI / 180; var d = new Vector3(MathF.Cos(e) * MathF.Cos(a), MathF.Sin(e), MathF.Cos(e) * MathF.Sin(a)); var n = (d / half).Normalized(); var side = n.Cross(Vector3.Up).Normalized();
        In(s, new Transform3D(new Basis(n, side.Cross(n), side) * new Basis(Vector3.Right, turn * MathF.PI / 180), mid + d * half), work);
    }
    static void In(Sculpt s, Transform3D at, Action<Sculpt> work) { var old = s.At; s.At = old * at; work(s); s.At = old; }
    static Transform3D Turn(Vector3 at, float x = 0, float y = 0, float z = 0) => new(Basis.FromEuler(new Vector3(x, y, z) * (MathF.PI / 180)), at);
    static Transform3D Wide(Vector3 at, float x, float y, float z) => new(Basis.FromScale(new(x, y, z)), at);
    static readonly P Cut = new(C("08090a"), .9f), Bare = new(C("a9acae"), .28f, .95f, 0, .25f), DarkIron = new(C("1f2124"), .5f, .65f, 0, .4f), Plates = new(C("33363b"), .4f, .8f, 0, .4f), OldBrass = new(C("77582a"), .4f, .85f, 0, .4f), Hide = new(C("2a1d15"), .7f, 0, 0, .25f), Strap = new(C("3b281b"), .62f, 0, 0, .32f);
    /// <summary>A cut in metal: dark, with a bright lip.</summary>
    static void Gouge(Sculpt x, float l) => x.Box(new(.026f, l, .024f), default, Cut, default, .004f).Box(new(.026f, l * .85f, .012f), new(.002f, 0, .017f), Bare, default, .003f);

    // ---- Rusk: a horned helm with one horn snapped off, a beard in rings, and a hammer that has been used

    static void Rusk(Sculpt s, Random r, List<Sheet> sheets)
    {
        P paint = new(C("5c1f12"), .55f, .25f, 0, .28f), bone = new(C("9c8a67"), .55f, 0, 0, .25f), hair = new(C("42200f"), .8f, 0, 0, .1f), skin = new(C("5d4030"), .6f, 0, 0, .15f), scar = new(C("a07060"), .5f, 0, 0, .1f), ember = new(C("ff9a40"), .3f, 0, .9f, .1f);
        // Chest: a coat under a breastplate with a ridge, and bands of plate below it.
        In(s, Wide(new(-.05f, 0, 0), 1, 1, 1.34f), x =>
        {
            x.Spin([new(.72f, -.6f), new(.7f, .2f), new(.3f, 1.6f)], default, Hide, default, 24);
            for (int i = 0; i < 4; i++) { float y = -.35f + i * .24f, w = .75f + i * .012f; x.Spin([new(w - .03f, y), new(w + .035f, y + .015f), new(w + .02f, y + .06f), new(w - .02f, y + .3f)], default, i % 2 == 0 ? Plates : Shade(Plates, .82f), default, 26, false, 2); }
            x.Spin([new(.78f, .58f), new(.83f, .6f), new(.83f, .66f), .. Smooth(24, new(.815f, .68f), new(.83f, .95f), new(.74f, 1.27f), new(.5f, 1.48f), new(.34f, 1.54f))], default, Plates, default, 26, false, 2);
        });
        Bend(s, Shade(Plates, 1.15f), .05f, .03f, 7, Curve(7, new(.76f, .64f, 0), new(.785f, .95f, 0), new(.7f, 1.26f, 0), new(.48f, 1.45f, 0)));
        // A strap across it, with a buckle.
        var strap = Curve(26, new(.5f, 1.42f, -.62f), new(.76f, 1.16f, -.3f), new(.84f, .88f, .08f), new(.75f, .55f, .6f), new(.6f, .3f, .86f)); for (int i = 1; i < strap.Length; i++) { var d = strap[i] - strap[i - 1]; var o = new Vector3(strap[i].X, 0, strap[i].Z * .6f).Normalized(); In(s, new(new Basis(o, d.Normalized(), o.Cross(d.Normalized()).Normalized()).Orthonormalized(), (strap[i] + strap[i - 1]) / 2), x => { x.Box(new(.05f, d.Length() * 1.35f, .2f), default, Shade(Strap, Vary(r, .06f)), default, .012f); if (i % 4 == 2) x.Ball(new(.05f, .06f, .06f), new(.03f, 0, 0), OldBrass, default, 10); if (i == 13) x.Box(new(.07f, .26f, .3f), new(.02f, 0, 0), OldBrass, default, .03f).Box(new(.08f, .16f, .19f), new(.022f, 0, 0), Hide, default, .02f).Box(new(.03f, .05f, .27f), new(.065f, 0, 0), Bare, default, .01f); }); }
        s.Spin([new(.5f, 0), new(.6f, .02f), new(.6f, .07f), new(.49f, .24f), new(.45f, .25f)], new(-.02f, 1.42f, 0), DarkIron, new(0, 0, -6), 24, false, 2);
        // One shoulder in layered plate with spikes, the other under a pelt.
        for (int i = 2; i >= 0; i--) In(s, Turn(new(-.06f, 1.4f - i * .17f, 1.03f + i * .1f), 24 + i * 10), x =>
        {
            var half = new Vector3(.5f - i * .025f, .29f, .46f); x.Ball(half * 2, default, i == 0 ? paint : i == 1 ? Plates : DarkIron, default, 22); if (i > 0) return;
            x.Spin([new(.485f, 0), new(.52f, .02f), new(.52f, .06f), new(.48f, .075f)], new(0, -.04f, 0), DarkIron, default, 26, false, 2); foreach (float a in new[] { -70f, -35, 0, 35, 70, 105 }) On(x, default, half, a, 9, y => y.Ball(new(.04f, .06f, .06f), default, Bare, default, 8));
            On(x, default, half, 22, 38, y => Gouge(y, .26f), 24); On(x, default, half, 32, 34, y => Gouge(y, .17f), 18); On(x, default, half, -28, 44, y => Gouge(y, .15f), -40);
            foreach (var (a, e, l) in new[] { (20f, 72f, .3f), (95f, 58f, .4f), (-60f, 60f, .16f) }) On(x, default, half, a, e, y => y.Cyl(.1f, .12f, .05f, default, DarkIron, new(0, 0, -90), 12).Bar(default, new(l, .02f, 0), .075f, l < .2f ? .05f : .006f, Bare, 9));
        });
        In(s, Turn(new(-.08f, 1.36f, -1.02f), -24), x =>
        {
            var half = new Vector3(.47f, .28f, .46f); x.Ball(half * 2, default, Hide, default, 16); var pelt = new Hair(new(default, .95f));
            for (int i = 0; i < 1100; i++) { float a = (float)r.NextDouble() * 270 - 135, e = MathF.Asin((float)r.NextDouble() * 1.1f - .12f) * 57.3f; var tone = new P(C("17110c").Lerp(C("5a4530"), MathF.Pow((float)r.NextDouble(), 1.6f)), .95f, 0, 0, .08f); float l = Vary(r, .35f), lean = ((float)r.NextDouble() - .5f) * .13f; if (float.IsNaN(e)) e = 80; On(x, default, half * 1.02f, a, e, y => pelt.Add(tone, .02f, .002f, y.At * new Vector3(-.02f, .04f, 0), y.At * new Vector3(.035f * l, -.03f * l, lean * .25f), y.At * new Vector3(.055f * l, -.1f * l, lean * .5f), y.At * new Vector3(.058f * l, -.25f * l, lean))); }
            sheets.Add(pelt.Done());
        });
        // What shows of the face: mostly shadow, one eye lit and one gone white.
        var head = new Vector3(.02f, 2.06f, 0); s.Ball(new(.72f, .84f, .7f), head, skin, default, 18).Box(new(.14f, .13f, .54f), head + new Vector3(.3f, .12f, 0), Shade(skin, .7f), new(0, 0, -16), .05f).Bar(head + new Vector3(.32f, .05f, 0), head + new Vector3(.44f, -.13f, 0), .05f, .08f, skin, 8);
        foreach (int k in new[] { 1, -1 }) s.Ball(new(.12f, .15f, .24f), head + new Vector3(.31f, .05f, k * .18f), Cut); s.Ball(new(.05f, .034f, .085f), head + new Vector3(.366f, .05f, .165f), ember, new(-14, 0, 0), 12).Ball(new(.05f, .05f, .085f), head + new Vector3(.36f, .05f, -.17f), new(C("8f958f"), .22f), default, 12); Bend(s, scar, .017f, .014f, 6, head + new Vector3(.385f, .13f, -.13f), head + new Vector3(.394f, .05f, -.185f), head + new Vector3(.385f, -.04f, -.22f));
        // Helm: a banded dome, a nose guard and cheek plates that leave a T for the eyes and the beard.
        var dome = head + new Vector3(-.03f, .13f, 0); var hd = new Vector3(.48f, .66f, .48f); s.Spin(Enumerable.Range(0, 17).Select(i => { float e = i * MathF.PI / 32; return new Vector2(hd.X * MathF.Cos(e), hd.Y * MathF.Sin(e)); }).ToArray(), dome + new Vector3(0, .02f, 0), Plates, default, 28); s.Spin([new(.475f, 0), new(.52f, .025f), new(.52f, .13f), new(.475f, .155f)], dome + new Vector3(0, -.05f, 0), DarkIron, new(0, 0, 5), 28, false, 1);
        for (int i = 0; i < 16; i++) { float a = (i + .5f) * MathF.Tau / 16; s.Ball(Vector3.One * .05f, dome + new Vector3(MathF.Cos(a) * .515f, .03f + MathF.Cos(a) * .045f, MathF.Sin(a) * .515f), Bare, default, 8); }
        foreach (float a in new[] { 0f, 90, -90 }) for (int i = 0; i < 9; i++) On(s, dome + new Vector3(0, .02f, 0), hd, a, 8 + i * 9.6f, x => { x.Box(new(.05f, .13f, .11f), default, DarkIron, default, .015f); if (i % 2 == 1) x.Ball(new(.035f, .04f, .04f), new(.03f, 0, 0), Bare, default, 8); });
        s.Box(new(.07f, .4f, .12f), head + new Vector3(.49f, -.03f, 0), DarkIron, new(0, 0, 8), .028f, 1.25f).Box(new(.03f, .34f, .035f), head + new Vector3(.527f, -.02f, 0), Plates, new(0, 0, 8), .012f);
        foreach (int k in new[] { 1, -1 })
        {
            s.Box(new(.5f, .5f, .06f), head + new Vector3(.08f, -.18f, k * .43f), Plates, new(k * -5, k * -8, -4), .025f, 1.08f).Box(new(.075f, .4f, .29f), head + new Vector3(.405f, -.235f, k * .28f), Plates, new(0, k * -34, 7), .03f, .92f).Box(new(.085f, .05f, .3f), head + new Vector3(.41f, -.055f, k * .285f), DarkIron, new(0, k * -34, 7), .016f).Box(new(.09f, .4f, .045f), head + new Vector3(.49f, -.24f, k * .15f), DarkIron, new(0, k * -34, 7), .016f);
            foreach (float y in new[] { -.1f, -.3f }) s.Ball(Vector3.One * .045f, head + new Vector3(.36f, y, k * .4f), Bare, default, 8); s.Spin([new(.16f, 0), new(.205f, .02f), new(.205f, .1f), new(.15f, .13f)], head + new Vector3(-.02f, .28f, k * .4f), DarkIron, new(k * 78, 0, 0), 16);
        }
        On(s, dome + new Vector3(0, .02f, 0), hd, -26, 34, x => Gouge(x, .4f), 28); On(s, dome + new Vector3(0, .02f, 0), hd, -19, 38, x => Gouge(x, .25f), 33); On(s, dome + new Vector3(0, .02f, 0), hd, 40, 40, x => Gouge(x, .22f), -32); On(s, head + new Vector3(.405f, -.2f, .28f), new(.05f, .2f, .15f), 34, 10, x => Gouge(x, .2f), 52);
        // One horn whole, one snapped off and banded.
        var horn = Curve(18, new(-.02f, .27f, .42f), new(.02f, .33f, .72f), new(.12f, .52f, .98f), new(.3f, .8f, 1.06f), new(.54f, 1.02f, .92f)); for (int i = 1; i < horn.Length; i++) { float t = i / 18f, w = .17f * MathF.Pow(1 - t, .75f) + .008f, w0 = .17f * MathF.Pow(1 - t + 1 / 18f, .75f) + .008f; s.Bar(head + horn[i - 1], head + horn[i], w0, w, Shade(bone, .5f + t * .6f), 12); if (i < 13) s.Bar(head + horn[i] - (horn[i] - horn[i - 1]) * .25f, head + horn[i], w * 1.07f, w * 1.05f, Shade(bone, .34f + t * .3f), 12); }
        Vector3 M(Vector3 v) => new(v.X, v.Y, -v.Z); for (int i = 1; i < 8; i++) { float t = i / 18f, w = .17f * MathF.Pow(1 - t, .75f), w0 = .17f * MathF.Pow(1 - t + 1 / 18f, .75f); s.Bar(head + M(horn[i - 1]), head + M(horn[i]), w0, w, Shade(bone, .5f + t * .5f), 12); if (i is 4 or 5) s.Bar(head + M(horn[i - 1]), head + M(horn[i]), w0 * 1.12f, w * 1.12f, DarkIron, 14); }
        var snap = head + M(horn[7]); var on = (M(horn[7]) - M(horn[6])).Normalized(); for (int i = 0; i < 9; i++) { float a = i * .7f; var o = new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * .075f * (.4f + .6f * (float)r.NextDouble()); s.Bar(snap + o - on * .04f, snap + o + on * (.04f + .13f * (float)r.NextDouble()), .045f, .008f, Shade(bone, 1.1f * Vary(r, .2f)), 5); }
        // Beard: strands gathered into three braids with rings, lying on the breastplate.
        var braids = new Hair(hair); foreach (var (z, x0, len) in new[] { (.17f, .4f, .62f), (-.17f, .4f, .56f), (0f, .46f, .84f) })
        {
            var path = Curve(8, head + new Vector3(x0 - .14f, -.2f, z * .9f), head + new Vector3(x0 + .04f, -.47f, z * 1.1f), head + new Vector3(x0 + .27f, -.3f - len * .68f, z * 1.2f), head + new Vector3(x0 + .36f, -.3f - len, z * 1.15f));
            for (int i = 0; i < 150; i++) { float a = (float)r.NextDouble() * MathF.Tau, w = .155f * MathF.Sqrt((float)r.NextDouble()), end = -.09f * (float)r.NextDouble(); var o = new Vector3(MathF.Cos(a) * w * .6f, 0, MathF.Sin(a) * w); float Tight(int n) => n < 5 ? 1.1f - n * .15f : n == 5 ? .42f : .42f + (n - 5) * .06f; braids.Add(Shade(hair, Vary(r, .5f)), .0125f, .005f, path.Select((q, j) => q + o * Tight(j) + new Vector3(0, j == 8 ? end : 0, 0)).ToArray()); }
            s.Cyl(.078f, .082f, .11f, path[5], OldBrass, new(0, 0, 18), 14).Cyl(.09f, .09f, .025f, path[5] + new Vector3(-.01f, .055f, 0), DarkIron, new(0, 0, 18), 14).Cyl(.09f, .09f, .025f, path[5] + new Vector3(.015f, -.055f, 0), DarkIron, new(0, 0, 18), 14);
        }
        foreach (int k in new[] { 1, -1 }) for (int i = 0; i < 44; i++) { float t = i / 43f; braids.Add(Shade(hair, Vary(r, .45f)), .014f, .003f, head + new Vector3(.44f, -.19f - t * .03f, k * (.01f + t * .05f)), head + new Vector3(.49f - t * .03f, -.27f - t * .04f, k * (.09f + t * .03f)), head + new Vector3(.5f - t * .02f, -.45f - t * .1f * Vary(r, .5f), k * (.15f + t * .03f))); }
        sheets.Add(braids.Done());
        // The hammer, over the shoulder with the pelt.
        var grip = new Vector3(.92f, .52f, -.92f); var far = new Vector3(-.52f, 2.3f, -1.16f); s.Bar(grip - (far - grip) * .3f, far + (far - grip) * .1f, .07f, .062f, new(C("2e2018"), .75f, 0, 0, .25f), 12); for (int i = 0; i < 16; i++) { var at = grip.Lerp(far, .06f + i * .026f); s.Bar(at, at.Lerp(far, .024f), .08f, .08f, Shade(Strap, i % 2 == 0 ? 1.1f : .7f), 10); }
        In(s, new(Basis.LookingAt((far - grip).Normalized(), Vector3.Up), far), x =>
        {
            x.Box(new(1.04f, .5f, .48f), default, DarkIron, default, .07f).Box(new(.2f, .6f, .57f), new(.45f, 0, 0), Plates, default, .06f).Box(new(.2f, .6f, .57f), new(-.45f, 0, 0), Plates, default, .06f).Box(new(.15f, .54f, .52f), default, OldBrass, default, .03f); foreach (int k in new[] { 1, -1 }) foreach (float y in new[] { .17f, -.17f }) x.Ball(Vector3.One * .07f, new(k * .25f, y, .24f), Bare, default, 8);
            foreach (var (y, z, a, l) in new[] { (.08f, .29f, 40f, .3f), (-.1f, .29f, -20f, .2f) }) In(x, Turn(new(.45f, y, z), 0, -90, a), q => Gouge(q, l));
        });
        s.Bar(new(-.05f, 1.15f, -1.22f), new(.5f, .32f, -1.28f), .23f, .2f, Hide, 14).Bar(new(.4f, .36f, -1.28f), new(.9f, .5f, -1.0f), .21f, .17f, DarkIron, 14).Box(new(.34f, .3f, .36f), grip, Plates, new(0, 25, 20), .06f); for (int i = 0; i < 4; i++) s.Box(new(.15f, .13f, .088f), grip + new Vector3(.15f, .1f - i * .02f, -.13f + i * .092f), i % 2 == 0 ? DarkIron : Plates, new(0, 25, 20), .035f);
        s.Bar(new(-.05f, 1.12f, 1.24f), new(.24f, .2f, 1.36f), .24f, .21f, Hide, 14).Bar(new(.14f, .52f, 1.32f), new(.4f, -.5f, 1.3f), .25f, .21f, Plates, 14); foreach (float y in new[] { .42f, .16f }) s.Bar(new(.17f + (.5f - y) * .22f, y, 1.32f), new(.19f + (.5f - y) * .22f, y - .08f, 1.32f), .27f, .27f, Strap, 14);
    }

    // ---- Fen: a deep hood, a long beard, and both hands resting on a shield full of other people's arrows

    static void Fen(Sculpt s, Random r, List<Sheet> sheets)
    {
        P cloth = new(C("1d2621"), .95f, 0, 0, .1f), cape = new(C("27322a"), .93f, 0, 0, .12f), hood = new(C("232d26"), .94f, 0, 0, .12f), inside = new(C("0c100e"), .97f), paint = new(C("24372b"), .58f, .25f, 0, .3f), skin = new(C("56402f"), .62f, 0, 0, .12f), beard = new(C("716d63"), .88f, 0, 0, .1f), glove = new(C("33251b"), .66f, 0, 0, .3f), wood = new(C("54402b"), .8f, 0, 0, .2f), glint = new(C("a9c9ae"), .25f, 0, .3f, .1f), fletch = new(C("5f6659"), .95f, 0, 0, .1f);
        // Robe, and a cape over the shoulders, open in front.
        Vector3[] robe = [new(.98f, -.6f, 0), new(.86f, .3f, 0), new(.72f, 1.0f, 0), new(.5f, 1.4f, 0), new(.3f, 1.66f, 0)], drape = [new(.34f, 1.7f, 0), new(.62f, 1.47f, 0), new(.84f, 1.16f, 0), new(.95f, .82f, 0), new(1.0f, .4f, 0)];
        sheets.Add(Cloth(220, 50, cloth, (u, v) => { float a = u * MathF.Tau; var q = Along(robe, v); float w = q.X + .06f * (1 - v * .7f) * (Pleat(a * 13 + 1.3f * MathF.Sin(a * 2.0f + v * 2)) - .6f); return new(MathF.Cos(a) * w - .05f, q.Y, MathF.Sin(a) * w * 1.32f); }));
        sheets.Add(Cloth(240, 60, cape, (u, v) => { float a = (32 + u * 296) * MathF.PI / 180; var q = Along(drape, v); float w = q.X + (.02f + .085f * v) * (Pleat(a * 10 + 1.4f * MathF.Sin(a * 2.3f) + .7f * MathF.Sin(v * 4 + a * 3)) - .35f) + .012f * MathF.Sin(a * 31 + v * 6); return new(MathF.Cos(a) * w - .05f, q.Y + .02f * MathF.Sin(a * 9), MathF.Sin(a) * w * 1.32f); }));
        var grey = new Hair(beard);
        // The face: gaunt, a heavy brow, a nose that has been broken, eyes that catch a little light.
        var head = new Vector3(.12f, 2.14f, 0); s.Ball(new(.54f, .76f, .5f), head, skin, default, 24).Box(new(.14f, .09f, .42f), head + new Vector3(.215f, .115f, 0), skin, new(0, 0, -20), .04f).Bar(head + new Vector3(.24f, .1f, .005f), head + new Vector3(.325f, 0, -.014f), .03f, .036f, skin, 10).Ball(Vector3.One * .076f, head + new Vector3(.325f, 0, -.014f), skin).Bar(head + new Vector3(.325f, 0, -.014f), head + new Vector3(.365f, -.125f, .004f), .036f, .043f, skin, 10).Ball(new(.09f, .08f, .1f), head + new Vector3(.35f, -.13f, 0), skin);
        foreach (int k in new[] { 1, -1 })
        {
            s.Box(new(.09f, .055f, .17f), head + new Vector3(.215f, -.065f, k * .15f), skin, new(k * -22, k * -26, -10), .025f).Ball(new(.1f, .16f, .13f), head + new Vector3(.19f, -.17f, k * .15f), Shade(skin, .45f)).Ball(new(.1f, .1f, .16f), head + new Vector3(.225f, .025f, k * .12f), Cut).Ball(new(.032f, .016f, .04f), head + new Vector3(.272f, .018f, k * .115f), glint, default, 10).Box(new(.06f, .042f, .16f), head + new Vector3(.26f, .05f, k * .125f), Shade(skin, .8f), new(k * 14, 0, 0), .016f).Box(new(.04f, .02f, .13f), head + new Vector3(.262f, -.022f, k * .12f), Shade(skin, .75f), new(k * -10, 0, 0), .009f);
            for (int i = 0; i < 48; i++) { float t = i / 47f; grey.Add(Shade(beard, .75f * Vary(r, .35f)), .008f, .0015f, head + new Vector3(.285f, .098f + (i % 4) * .01f + t * .025f, k * (.045f + t * .13f)), head + new Vector3(.305f - t * .02f, .1f + (i % 3) * .007f, k * (.068f + t * .145f)), head + new Vector3(.31f - t * .04f, .086f - t * .02f, k * (.09f + t * .16f))); }
        }
        // The hood: its edge low over the brow, folds falling from the crown to the throat, and its point fallen back.
        Vector3[] cowl = [new(.36f, .02f, 0), new(.372f, .34f, 0), new(.392f, .47f, 0), new(.425f, .478f, 0), new(.468f, .36f, 0), new(.52f, .1f, 0), new(.5f, -.2f, 0), new(.36f, -.48f, 0), new(.17f, -.7f, 0), new(.01f, -.92f, 0)];
        var tilt = new Transform3D(new Basis(Vector3.Back, -.3f) * Basis.FromScale(new(1, 1.22f, .94f)), head + new Vector3(-.03f, .02f, 0));
        sheets.Add(Cloth(130, 150, hood, (u, v) =>
        {
            float a = (u - .5f) * 4.9f, out_ = Ease(.34f, .5f, v), side = MathF.Abs(MathF.Sin(a * .5f)); var q = Along(cowl, v);
            float w = q.X + out_ * (1 - Ease(.9f, 1, v)) * ((.025f + .05f * side) * (Pleat(v * 34 + 1.9f * MathF.Cos(a * .9f + .4f) + .5f * MathF.Sin(a * 2.7f)) - .45f) + .012f * MathF.Sin(a * 6 + v * 9)) + (v < .4f ? .006f * MathF.Sin(a * 9) : 0);
            return tilt * new Vector3(q.Y, MathF.Cos(a) * w - MathF.Pow(MathF.Max(0, -.35f - q.Y), 2) * 1.1f, MathF.Sin(a) * w);
        }, (u, v) => v < .26f ? .4f : Mathf.Lerp(.4f, v < .36f ? 1.25f : 1, Ease(.24f, .32f, v)), true));
        // Where it gathers round the throat, one fold lying over the next.
        sheets.Add(Cloth(180, 80, hood, (u, v) =>
        {
            float a = u * MathF.Tau - MathF.PI, front = MathF.Pow(.5f + .5f * MathF.Cos(a), 2), w = .33f + .52f * v - .1f * v * v + .055f * Ease(0, .12f, v) * (1 - Ease(.93f, 1, v)) * (Pleat(v * 24 + 1.6f * MathF.Sin(a + .7f) + .7f * MathF.Sin(a * 2 + 1.1f)) - .4f);
            return new(MathF.Cos(a) * w * .98f + .02f, 1.97f - .5f * v - .16f * v * v - front * (.12f + .1f * v), MathF.Sin(a) * w * 1.24f);
        }));
        // Beard and moustache.
        for (int i = 0; i < 420; i++) { float z = (float)r.NextDouble() * 2 - 1, d = (float)r.NextDouble(), len = (1 - z * z * .5f) * Vary(r, .2f); var top = head + new Vector3(.15f + d * .13f - z * z * .06f, -.19f + z * z * .12f, z * .22f); float w = ((float)r.NextDouble() - .5f) * .05f; grey.Add(Shade(beard, (.4f + d * .62f) * Vary(r, .25f)), .0115f, .002f, Curve(9, top, top + new Vector3(.11f, -.24f * len, z * .06f + w), top + new Vector3(.27f, -.56f * len, z * .02f + w), top + new Vector3(.5f, -.94f * len, -z * .08f + w * 1.5f))); }
        foreach (int k in new[] { 1, -1 }) for (int i = 0; i < 48; i++) { float t = i / 47f; grey.Add(Shade(beard, Vary(r, .25f) * 1.1f), .0105f, .002f, head + new Vector3(.36f - t * .03f, -.175f - t * .02f, k * (.012f + t * .035f)), head + new Vector3(.37f - t * .05f, -.245f - t * .03f, k * (.09f + t * .045f)), head + new Vector3(.37f - t * .02f, -.45f - t * .1f * Vary(r, .4f), k * (.16f + t * .03f))); }
        sheets.Add(grey.Done());
        // A clasp at the throat.
        s.Cyl(.12f, .13f, .05f, new(.735f, 1.3f, .37f), OldBrass, new(0, -24, 66), 24).Ball(new(.08f, .11f, .11f), new(.765f, 1.315f, .375f), new(C("1d3a2a"), .15f, .2f, .1f, .3f));
        // The shield, planted in front.
        In(s, Turn(new(1.04f, -.5f, 0), 0, 0, 6), q =>
        {
            foreach (int k in new[] { 0, 1, -1 }) In(q, Turn(new(k == 0 ? 0 : -.12f, 0, k * .86f), 0, k * 17), x =>
            {
                float h = k == 0 ? 1.44f : 1.32f; x.Box(new(.13f, h, .92f), new(0, h / 2, 0), DarkIron, default, .04f).Box(new(.05f, h - .2f, .72f), new(.055f, h / 2 - .02f, 0), paint, default, .02f).Box(new(.2f, .11f, .95f), new(0, h, 0), Plates, default, .035f); for (int i = 0; i < 5; i++) x.Ball(Vector3.One * .062f, new(.1f, h, -.36f + i * .18f), Bare, default, 8);
                for (int i = 0; i < 4; i++) { float z = ((float)r.NextDouble() - .5f) * .55f, y = h - .2f - .4f * (float)r.NextDouble(); In(x, Turn(new(.079f, y, z), 30 + 90 * (float)r.NextDouble() - 60), g => Gouge(g, .14f + .24f * (float)r.NextDouble())); }
            });
            q.Box(new(.06f, 1.2f, .1f), new(.09f, .74f, 0), Plates, default, .02f).Box(new(.065f, .1f, .66f), new(.09f, .98f, 0), Plates, default, .02f).Spin(Smooth(6, new(.2f, 0), new(.17f, .07f), new(.09f, .13f), new(0, .15f)), new(.1f, .98f, 0), DarkIron, new(0, 0, -90), 20).Ball(new(.12f, .12f, .12f), new(.25f, .98f, 0), OldBrass);
            foreach (var (a, d) in new[] { (new Vector3(.08f, 1.24f, .52f), new Vector3(.6f, .62f, .34f)), (new Vector3(-.02f, 1.06f, 1.02f), new Vector3(.5f, .4f, .5f)), (new Vector3(.06f, 1.22f, -.7f), new Vector3(.7f, .5f, -.3f)) }) { var dir = d.Normalized(); var end = a + dir * .8f; q.Bar(a - dir * .05f, end, .017f, .017f, wood, 7); var up = dir.Cross(Vector3.Up).Normalized(); foreach (int k in new[] { 0, 1, 2 }) { var o = (new Basis(dir, k * MathF.Tau / 3) * up) * .07f; for (int i = 0; i < 14; i++) q.Bar(end - dir * (.0f + i * .016f), end - dir * (.03f + i * .016f) + o * (1 - i * .05f), .009f, .003f, Shade(fletch, (i % 5 == 2 ? .5f : 1) * Vary(r, .2f)), 4); } }
        });
        // Forearms along the top edge, one hand over the other.
        foreach (int k in new[] { 1, -1 })
        {
            float up = k > 0 ? .02f : 0; sheets.Add(Sleeve(cloth, .27f, .185f, k, new(-.05f, 1.2f, k * .85f), new(.3f, .8f, k * 1.24f), new(.62f, .88f, k * .98f), new(.84f, 1.02f + up, k * .6f)));
            s.Bar(new(.7f, .95f + up, k * .78f), new(1.02f, 1.06f + up, k * .22f), .13f, .1f, glove, 16);
        }
        foreach (int k in new[] { 1, -1 }) { var palm = new Vector3(1.05f, 1.06f + (k > 0 ? .085f : 0), k * .1f); s.Ball(new(.26f, .13f, .3f), palm, glove, new(0, k * -30, 0), 12); for (int i = 0; i < 4; i++) Bend(s, Shade(glove, Vary(r, .12f)), .044f, .034f, 8, palm + new Vector3(.09f - i * .055f, .025f, -k * .08f), palm + new Vector3(.14f - i * .058f, .03f, -k * (.2f + i * .004f)), palm + new Vector3(.18f - i * .055f, -.05f, -k * .27f), palm + new Vector3(.18f - i * .055f, -.13f, -k * .28f)); for (int i = 0; i < 3; i++) s.Bar(new Vector3(.88f + i * .04f, 1.015f + i * .014f, k * (.46f - i * .07f)), new Vector3(.905f + i * .04f, 1.024f + i * .014f, k * (.415f - i * .07f)), .137f - i * .009f, .134f - i * .009f, i == 1 ? Strap : DarkIron, 16); }
    }

    // ---- Quill: a cracked white mask, a wide hat, one long feather, and a coin in the air

    static void Quill(Sculpt s, Random r, List<Sheet> sheets)
    {
        P coat = new(C("1c1621"), .66f, 0, 0, .25f), hide = new(C("2f211b"), .62f, 0, 0, .3f), felt = new(C("17131c"), .95f, 0, 0, .16f), band = new(C("43305a"), .8f, 0, 0, .15f), scarf = new(C("291b3b"), .94f, 0, 0, .12f), mask = new(C("b9b1a2"), .3f, 0, 0, .1f), gold = new(C("a3772f"), .28f, .95f, 0, .45f), plume = new(C("9c6f2c"), .85f, 0, 0, .12f), glint = new(C("d9c2ff"), .3f, 0, .7f, .1f), plate = new(C("35294a"), .5f, .35f, 0, .35f);
        // A slim coat with a high collar, and a belt of knives across it.
        In(s, Wide(Vector3.Zero, 1, 1, 1.3f), x => x.Spin(Smooth(22, new(.56f, -.6f), new(.47f, .1f), new(.5f, .5f), new(.57f, .9f), new(.5f, 1.22f), new(.3f, 1.5f), new(.2f, 1.62f)), default, coat, default, 30)); foreach (int k in new[] { 1, -1 }) Bend(s, Shade(coat, 1.35f), .026f, .026f, 7, Curve(8, new(.33f, 1.46f, k * .1f), new(.53f, 1.14f, k * .1f), new(.57f, .85f, k * .11f), new(.49f, .4f, k * .13f), new(.5f, -.3f, k * .15f))); for (int i = 0; i < 5; i++) s.Ball(new(.045f, .065f, .065f), new(.575f - (i - .5f) * (i - .5f) * .008f, .98f - i * .19f, .02f), gold, default, 10);
        var belt = Curve(24, new(.3f, 1.3f, .6f), new(.55f, 1.02f, .3f), new(.6f, .74f, -.04f), new(.5f, .42f, -.42f), new(.3f, .2f, -.62f)); for (int i = 1; i < belt.Length; i++)
        {
            var d = belt[i] - belt[i - 1]; var o = new Vector3(belt[i].X, 0, belt[i].Z * .6f).Normalized(); In(s, new(new Basis(o, d.Normalized(), o.Cross(d.Normalized()).Normalized()).Orthonormalized(), (belt[i] + belt[i - 1]) / 2), x => x.Box(new(.04f, d.Length() * 1.35f, .17f), default, Shade(hide, Vary(r, .06f)), default, .012f)); if (i % 5 != 3) continue;
            In(s, new(new Basis(o, Vector3.Up, o.Cross(Vector3.Up)).Orthonormalized() * new Basis(Vector3.Right, .22f), belt[i] + o * .03f), x => x.Box(new(.045f, .17f, .1f), new(.01f, -.05f, 0), Shade(hide, 1.25f), default, .015f).Bar(new(.02f, .05f, 0), new(.03f, .2f, 0), .024f, .028f, DarkIron, 8).Ball(Vector3.One * .06f, new(.03f, .22f, 0), gold, default, 10).Box(new(.03f, .025f, .13f), new(.02f, .05f, 0), Bare, default, .008f).Box(new(.02f, .17f, .05f), new(.02f, -.19f, 0), Bare, default, .008f, 1.35f));
        }
        // Shoulder plates cut like feathers.
        foreach (int k in new[] { 1, -1 }) { In(s, Turn(new(-.03f, 1.2f, k * .68f), k * 18), x => { var half = new Vector3(.37f, .3f, .34f); x.Ball(half * 1.9f, default, DarkIron, default, 16); for (int row = 3; row >= 0; row--) for (int i = 0; i < 9; i++) { float a = -96 + i * 24 + (row % 2) * 12; On(x, default, half, k > 0 ? a + 50 : -a - 50, 68 - row * 25, y => { var tone = Shade(row % 2 == 0 ? DarkIron with { C = C("2b2b33") } : plate, Vary(r, .18f)); y.Box(new(.026f, .27f, .15f), new(.035f, -.07f, 0), tone, new(0, 0, 14), .012f, 1.2f).Box(new(.026f, .09f, .1f), new(.066f, -.225f, 0), tone, new(45, 0, 14), .012f).Bar(new(.045f, .05f, 0), new(.082f, -.25f, 0), .008f, .005f, Bare, 5); }); } }); }
        // Collar and scarf, the long end caught by the wind.
        for (int i = 0; i < 19; i++) { float a = (i / 18f * 236 + 62) * MathF.PI / 180; s.Box(new(.04f, .5f, .14f), new(MathF.Cos(a) * .37f - .03f, 1.72f, MathF.Sin(a) * .41f), Shade(coat, i % 2 == 0 ? 1.3f : 1.05f), new(0, -a * 57.3f, -14), .014f, 1.2f); }
        sheets.Add(Cloth(200, 90, scarf, (u, v) =>
        {
            float a = u * MathF.Tau - MathF.PI, w = .335f + .15f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Min(1, .06f + v * .94f)), .55f) + .05f * v + .06f * Ease(0, .08f, v) * (1 - Ease(.94f, 1, v)) * (Pleat(v * 21 + 2.9f * MathF.Sin(a + .5f) + 1.1f * MathF.Sin(a * 2 + 2.1f) + .9f * MathF.Sin(v * 9)) - .45f) + .014f * Ease(0, .08f, v) * Pleat(v * 57 + 3.4f * MathF.Sin(a * 1.0f + 2) + MathF.Sin(a * 3));
            return new(MathF.Cos(a) * w + .02f, 1.86f - .52f * v - .085f * MathF.Cos(a) - .03f * MathF.Sin(a * 2), MathF.Sin(a) * w * 1.05f);
        }));
        Vector3[] tail = [new(.0f, 1.6f, -.34f), new(-.14f, 1.63f, -.72f), new(-.3f, 1.45f, -1.08f), new(-.36f, 1.57f, -1.46f), new(-.52f, 1.4f, -1.86f)];
        sheets.Add(Cloth(130, 60, scarf, (u, v) =>
        {
            float torn = .06f * Pleat(v * 41) + .05f * Pleat(v * 17 + 1), t = u * (1 - torn * Ease(.5f, 1, u)), o = v - .5f, wide = .17f + .4f * MathF.Pow(t, .7f); var mid = Along(tail, t); var d = (Along(tail, t + .02f) - Along(tail, t - .02f)).Normalized(); var up = (Vector3.Up - d * d.Y).Normalized(); var side = d.Cross(up);
            return mid + up * o * wide + side * ((.03f + .035f * t) * (Pleat(v * 19 + 1.3f * MathF.Sin(t * 5)) - .5f) + .1f * t * o * MathF.Sin(t * 7)) - new Vector3(0, .05f * t * o * o * 4, 0);
        }, null, true));
        // The mask, tilted a little.
        In(s, new(new Basis(Vector3.Right, .11f) * new Basis(Vector3.Up, -.06f), Vector3.Zero), q =>
        {
            var head = new Vector3(.05f, 2.08f, -.02f); q.Ball(new(.58f, .74f, .56f), head + new Vector3(-.06f, .02f, 0), felt, default, 16).Ball(new(.5f, .84f, .56f), head + new Vector3(.06f, -.03f, 0), mask, default, 40).Spin(Smooth(10, new(0, -.2f), new(.085f, -.14f), new(.165f, -.02f), new(.13f, .09f), new(.02f, .14f)), head + new Vector3(.115f, -.33f, 0), mask, new(0, 0, 12), 28);
            q.Bar(head + new Vector3(.27f, .16f, 0), head + new Vector3(.35f, -.08f, 0), .02f, .042f, mask, 12).Ball(new(.075f, .075f, .088f), head + new Vector3(.325f, -.09f, 0), mask, default, 16);
            foreach (int k in new[] { 1, -1 }) { q.Ball(new(.09f, .07f, .185f), head + new Vector3(.268f, .07f, k * .125f), Cut, new(k * -20, k * -18, 0)).Ball(new(.022f, .018f, .03f), head + new Vector3(.313f, .066f, k * .115f), glint, default, 10); Bend(q, Shade(mask, .7f), .013f, .006f, 6, Curve(6, head + new Vector3(.306f, .14f, k * .035f), head + new Vector3(.3f, .205f, k * .13f), head + new Vector3(.235f, .175f, k * .22f))); }
            Bend(q, Cut, .009f, .004f, 5, Curve(12, head + new Vector3(.236f, -.2f, .175f), head + new Vector3(.286f, -.255f, .1f), head + new Vector3(.3f, -.27f, .02f), head + new Vector3(.292f, -.25f, -.07f), head + new Vector3(.256f, -.19f, -.15f), head + new Vector3(.225f, -.13f, -.19f)));
            Bend(q, Cut, .008f, .003f, 4, head + new Vector3(.29f, .03f, -.17f), head + new Vector3(.272f, -.05f, -.15f), head + new Vector3(.262f, -.1f, -.19f), head + new Vector3(.228f, -.19f, -.2f), head + new Vector3(.18f, -.26f, -.22f)); Bend(q, Cut, .006f, .002f, 4, head + new Vector3(.262f, -.1f, -.19f), head + new Vector3(.21f, -.1f, -.235f)); Bend(q, Cut, .005f, .002f, 4, head + new Vector3(.28f, .22f, -.1f), head + new Vector3(.24f, .27f, -.15f), head + new Vector3(.2f, .29f, -.14f)); q.Ball(new(.03f, .08f, .042f), head + new Vector3(.289f, -.04f, .125f), gold).Ball(new(.026f, .034f, .026f), head + new Vector3(.272f, -.115f, .13f), gold);
        });
        // The hat, with a feather that has seen better days.
        In(s, new(new Basis(Vector3.Right, .2f) * new Basis(Vector3.Back, .1f), Vector3.Zero), q =>
        {
            var hat = new Vector3(.0f, 2.36f, -.42f); In(q, Wide(hat, .97f, 1, 1.06f), x => { x.Spin([new(0, -.05f), .. Smooth(16, new(.36f, -.05f), new(.6f, -.075f), new(.8f, -.03f), new(.9f, .045f))], default, Shade(felt, .8f), default, 44); x.Spin(Smooth(16, new(.9f, .075f), new(.8f, .005f), new(.6f, -.04f), new(.36f, .0f)), default, felt, default, 44); });
            Bend(q, Shade(felt, 1.6f), .021f, .021f, 7, Enumerable.Range(0, 49).Select(i => { float a = i * MathF.Tau / 48; return hat + new Vector3(MathF.Cos(a) * .9f * .97f, .06f, MathF.Sin(a) * .9f * 1.06f); }).ToArray());
            q.Spin(Smooth(16, new(.39f, -.04f), new(.38f, .12f), new(.33f, .34f), new(.27f, .47f), new(.14f, .49f), new(0, .44f)), hat, felt, default, 30).Spin([new(.4f, 0), new(.415f, .015f), new(.4f, .12f), new(.375f, .13f)], hat, band, default, 30, false, 1).Box(new(.05f, .16f, .14f), hat + new Vector3(.34f, .07f, .23f), gold, new(0, -34, 0), .02f).Box(new(.055f, .1f, .08f), hat + new Vector3(.345f, .07f, .234f), DarkIron, new(0, -34, 0), .01f);
            Vector3 Q(float t) => hat + new Vector3(.2f - t * .75f - t * t * .25f, .1f + .82f * MathF.Sin(t * 1.6f), .36f + t * .72f + t * t * .22f); for (int i = 0; i < 20; i++) q.Bar(Q(i / 20f), Q((i + 1) / 20f), .024f - i * .001f, .023f - i * .001f, new(C("b8ae97"), .6f), 6);
            var vane = new Hair(plume); for (int i = 0; i < 190; i++) { float t = .1f + i / 189f * .89f, w = .27f * MathF.Pow(MathF.Sin(MathF.Min(1, (t - .05f) * 1.05f) * MathF.PI), .6f) * Vary(r, .07f) + .03f; if (i % 46 is > 16 and < 20) w *= .45f; var at = Q(t); var run = (Q(t + .02f) - at).Normalized(); var side = run.Cross(new Vector3(.9f, .2f, .35f)).Normalized(); foreach (int k in new[] { 1, -1 }) vane.Add(Shade(i % 32 < 8 ? new P(C("2a1a10")) : plume, Vary(r, .22f)), .0085f, .0025f, at, at + (side * k * .5f + run * .22f) * w, at + (side * k * .84f + run * .62f) * w); }
            sheets.Add(vane.Done(q.At));
        });
        // A raised hand, and the coin.
        s.Bar(new(-.02f, 1.18f, .84f), new(.4f, .66f, 1.1f), .16f, .14f, coat, 14).Ball(Vector3.One * .29f, new(.4f, .66f, 1.1f), coat).Bar(new(.4f, .66f, 1.1f), new(.68f, 1.2f, .94f), .13f, .09f, hide, 14); var hand = new Vector3(.74f, 1.34f, .92f); for (int i = 0; i < 3; i++) s.Bar(new Vector3(.5f, .86f, 1.045f) + new Vector3(.05f, .095f, -.028f) * i, new Vector3(.516f, .89f, 1.035f) + new Vector3(.05f, .095f, -.028f) * i, .125f - i * .009f, .123f - i * .009f, i == 1 ? band : DarkIron, 14);
        s.Ball(new(.15f, .27f, .24f), hand, hide, new(-12, 10, -10), 14); for (int i = 0; i < 3; i++) Bend(s, Shade(hide, Vary(r, .1f)), .036f, .026f, 8, hand + new Vector3(.0f, .09f, .02f + i * .05f), hand + new Vector3(.05f, .2f - i * .02f, .04f + i * .06f), hand + new Vector3(.13f, .22f - i * .05f, .04f + i * .055f), hand + new Vector3(.16f, .15f - i * .05f, .035f + i * .05f)); Bend(s, hide, .038f, .026f, 8, hand + new Vector3(.02f, .08f, -.06f), hand + new Vector3(.05f, .22f, -.08f), hand + new Vector3(.1f, .31f, -.055f)); Bend(s, hide, .042f, .03f, 8, hand + new Vector3(.04f, .0f, -.1f), hand + new Vector3(.12f, .1f, -.13f), hand + new Vector3(.15f, .2f, -.08f));
        In(s, Turn(hand + new Vector3(.12f, .5f, -.05f), 24, 0, -62), x => { x.Cyl(.14f, .14f, .026f, default, gold, default, 32).Cyl(.112f, .112f, .034f, default, Shade(gold, .7f), default, 28).Box(new(.13f, .042f, .02f), default, gold, new(0, 40, 0), .006f).Box(new(.02f, .042f, .13f), default, gold, new(0, 40, 0), .006f); });
        // A blade across the back.
        s.Bar(new(-.36f, 1.2f, -.2f), new(-.5f, 2.02f, -.72f), .035f, .035f, DarkIron, 8).Box(new(.07f, .05f, .3f), new(-.44f, 1.72f, -.52f), Bare, new(-32, 0, 0), .015f).Ball(Vector3.One * .1f, new(-.51f, 2.06f, -.745f), gold);
    }
}

/// <summary>Photographs of the rivals: close, from below, in the dark, with a hard light in their own colour behind them. Each is taken once and shared by every screen.</summary>
public static partial class RivalPicture
{
    public const int Wide = 1280, High = 760; static readonly Dictionary<string, ImageTexture> All = new(); static readonly Dictionary<string, AtlasTexture> Heads = new(); static readonly HashSet<string> Taken = new();
    public static Color Tint(string who) => who switch { "rusk" => new("e8774a"), "fen" => new("7fb38a"), "burr" => new("8fa3b5"), "tarn" => new("7fd0dc"), "wick" => new("f2c14e"), "vane" => new("d5dde6"), _ => new("b08be0") };
    /// <summary>Where the head is in each picture, for the small version.</summary>
    static Rect2 Face(string who) => who switch { "rusk" => new(360, 92, 560, 560), "fen" => new(400, 130, 440, 440), "burr" => new(330, 130, 560, 560), "tarn" => new(390, 110, 480, 480), "wick" => new(380, 100, 480, 480), "vane" => new(360, 70, 520, 520), _ => new(376, 110, 480, 480) };

    /// <summary>The whole picture. The first time it is asked for it stays dark for a moment, then fills in by itself.</summary>
    public static Texture2D Of(string who)
    {
        if (All.TryGetValue(who, out var t)) return t; using var blank = Image.CreateEmpty(Wide, High, true, Image.Format.Rgba8); blank.Fill(new("0a0c0f")); blank.GenerateMipmaps(); t = All[who] = ImageTexture.CreateFromImage(blank); Callable.From(() => Shoot(who)).CallDeferred(); return t;
    }
    public static Texture2D Head(string who) => Heads.TryGetValue(who, out var t) ? t : Heads[who] = new AtlasTexture { Atlas = Of(who), Region = Face(who), FilterClip = true };

    static readonly System.Threading.SemaphoreSlim Camera = new(1);
    static async void Shoot(string who)
    {
        // One at a time, and only what has to be is done between two frames of the game.
        var shape = System.Threading.Tasks.Task.Run(() => Models.CommanderShape(who)); await Camera.WaitAsync();
        try
        {
            var made = await shape; if (!GodotObject.IsInstanceValid(Main.I)) return; var v = Studio(who, Models.Commander(made)); for (int i = 0; i < 3; i++) await Main.I.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); if (!GodotObject.IsInstanceValid(v)) return;
            using var img = v.GetTexture().GetImage(); v.QueueFree(); await System.Threading.Tasks.Task.Run(() => { img.Convert(Image.Format.Rgba8); img.GenerateMipmaps(); }); if (!GodotObject.IsInstanceValid(Main.I)) return; All[who].SetImage(img); Taken.Add(who);
        }
        finally { Camera.Release(); }
    }
    static SubViewport Studio(string who, Node3D model)
    {
        var tint = Tint(who); var v = new SubViewport { Size = new(Wide, High), OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always }; Main.I.AddChild(v);
        v.AddChild(new WorldEnvironment { Environment = new()
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new("050608"), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("6f7f96").Lerp(tint, .25f), AmbientLightEnergy = .16f, Sky = BattleView.Room(), ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 5, TonemapExposure = 1.15f, SsaoEnabled = true, SsaoRadius = .35f, SsaoIntensity = 3.2f, SsaoPower = 1.6f, GlowEnabled = true, GlowIntensity = .5f, GlowStrength = .9f, GlowBloom = 0, GlowHdrThreshold = 1.1f,
        } });
        void Sun(float down, float round, float energy, Color c, bool shadow = false) => v.AddChild(new DirectionalLight3D { RotationDegrees = new(-down, round, 0), LightEnergy = energy, LightColor = c, ShadowEnabled = shadow, DirectionalShadowMaxDistance = 14, ShadowBias = .02f, ShadowNormalBias = .6f });
        // The camera looks along -X. One warm lamp high to the left, and two hard ones behind in their colour.
        Sun(44, 60, 1.35f, new("ffe6cc"), true); Sun(20, -126, 7.5f, tint.Lightened(.15f), true); Sun(26, -50, 5.5f, tint.Lightened(.1f), true);
        v.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new(26, 15) }, Position = new(-6, 2.2f, 0), RotationDegrees = new(0, 90, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = new GradientTexture2D { Width = 256, Height = 256, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(.5f, .5f), FillTo = new(.5f, .02f), Gradient = new() { Offsets = [0, .45f, 1], Colors = [tint.Darkened(.62f), tint.Darkened(.86f), new("050608")] } } } });
        v.AddChild(model.Also(m => m.RotationDegrees = new(0, who switch { "quill" => 14, "fen" => -30, "burr" => 9, "tarn" => -15, "wick" => -10, "vane" => -40, _ => -12 }, 0)));
        var cam = new Camera3D { Fov = 24, Attributes = new CameraAttributesPractical { DofBlurFarEnabled = true, DofBlurFarDistance = 7.6f, DofBlurFarTransition = 2.5f, DofBlurAmount = .11f } }; v.AddChild(cam); cam.LookAtFromPosition(new(6.9f, 1.2f, 0), new(0, 1.98f, 0)); cam.MakeCurrent(); return v;
    }

    /// <summary>The picture in a dark steel frame with their colour along the bottom.</summary>
    /// <param name="shade">Darkens the lower part, for words on top of it.</param>
    public static Control Framed(string who, Vector2 size, bool head = false, float shade = 0)
    {
        var tint = Tint(who); var frame = new PanelContainer { CustomMinimumSize = size, MouseFilter = Control.MouseFilterEnum.Ignore, ClipContents = true }; var box = Ui.Box(new("0a0c0f"), 0, 2, tint.Darkened(.25f)); box.BorderWidthLeft = box.BorderWidthRight = box.BorderWidthTop = 0; box.BorderWidthBottom = 3; box.ContentMarginBottom = 3; frame.AddThemeStyleboxOverride("panel", box);
        frame.AddChild(new Photo(who) { Texture = head ? Head(who) : Of(who), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore });
        if (shade > 0) frame.AddChild(new TextureRect { Texture = new GradientTexture2D { Width = 4, Height = 128, FillFrom = new(0, .45f), FillTo = new(0, 1), Gradient = new() { Offsets = [0, 1], Colors = [new Color(Ui.Ink, 0), new Color(Ui.Ink, shade + .3f)] } }, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore }); return frame;
    }
    /// <summary>A picture that comes up out of the dark once it has been taken.</summary>
    sealed partial class Photo : TextureRect
    {
        readonly string _who; float _lit; public Photo(string who) { _who = who; _lit = Taken.Contains(who) ? 1 : 0; Modulate = new(_lit, _lit, _lit); }
        public override void _Process(double dt) { if (!Taken.Contains(_who)) return; _lit = MathF.Min(1, _lit + (float)dt * 3); Modulate = new(_lit, _lit, _lit); if (_lit >= 1) SetProcess(false); }
    }
    /// <summary>For looking at one in full size: writes it to a file.</summary>
    public static async void Save(string who, string path) { Of(who); while (!Taken.Contains(who)) await Main.I.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); All[who].GetImage().SavePng(path); }
}
