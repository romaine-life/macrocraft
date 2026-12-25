using Godot;
using P = Macrocraft.Game.Sculpt.Paint;
namespace Macrocraft.Game;

// Four more rivals: Burr, Tarn, Wick and Vane. Built like the three in Commanders.cs, with the same helpers, the same lamps and the same camera. They face +X.
public static partial class Models
{
    /// <summary>Soft blotches from 0 to 1, always the same ones: for rust, soot, frost and burns.</summary>
    static float Blotch(Vector3 p, float size)
    {
        p /= size; float sum = 0, k = .571f;
        for (int o = 0; o < 3; o++, k *= .5f, p = p * 2.07f + new Vector3(3.1f, 7.7f, 1.3f))
        {
            int x = Mathf.FloorToInt(p.X), y = Mathf.FloorToInt(p.Y), z = Mathf.FloorToInt(p.Z); float fx = Ease(0, 1, p.X - x), fy = Ease(0, 1, p.Y - y), fz = Ease(0, 1, p.Z - z);
            float At(int i, int j, int l) { uint h = unchecked((uint)((x + i) * 374761393 + (y + j) * 668265263 + (z + l) * 1274126177)); h = unchecked((h ^ (h >> 13)) * 1103515245); return ((h ^ (h >> 16)) & 1023) / 1023f; }
            float Row(int j, int l) => Mathf.Lerp(At(0, j, l), At(1, j, l), fx); sum += k * Mathf.Lerp(Mathf.Lerp(Row(0, 0), Row(1, 0), fy), Mathf.Lerp(Row(0, 1), Row(1, 1), fy), fz);
        }
        return sum;
    }
    /// <summary>A second coat over a finished sheet: the paint for each point, given where it is and which way it faces. The creases stay darker.</summary>
    static Sheet Coat(Sheet c, P was, Func<Vector3, Vector3, P> now)
    {
        float full = MathF.Max(.001f, was.C.R); for (int i = 0; i < c.V.Length; i++) { float k = c.C[i].R / full; var p = now(c.V[i], c.N[i]); c.C[i] = new(p.C.R * k, p.C.G * k, p.C.B * k, 1 - p.Glow); c.U[i] = new(p.Rough, p.Metal); }
        return c;
    }
    static float Bell(float d, float w) => MathF.Exp(-d * d / (w * w));
    static Color Mix(Color a, Color b, float t) => a.Lerp(b, Math.Clamp(t, 0, 1));
    /// <summary>How far the edge of a squared-off circle is in one direction: 2 is round, more has corners.</summary>
    static float Squared(float a, float n) => MathF.Pow(MathF.Pow(MathF.Abs(MathF.Cos(a)), n) + MathF.Pow(MathF.Abs(MathF.Sin(a)), n), -1 / n);
    /// <summary>Straight from point to point, so hard edges stay hard.</summary>
    static Vector2 Step(Vector2[] at, float t) { t = Math.Clamp(t, 0, 1) * (at.Length - 1); int i = Math.Min((int)t, at.Length - 2); return at[i].Lerp(at[i + 1], t - i); }
    /// <summary>A place on a surface to work on: outward is +X, up is +Y.</summary>
    static Transform3D Seat(Func<float, float, Vector3> face, float u, float v, Vector3 mid)
    {
        var at = face(u, v); var n = (face(u + .01f, v) - face(u - .01f, v)).Cross(face(u, v + .01f) - face(u, v - .01f)).Normalized(); if (n.Dot(at - mid) < 0) n = -n; var side = n.Cross(Vector3.Up).Normalized(); return new(new Basis(n, side.Cross(n), side), at);
    }
    /// <summary>A strap along a line, lying flat against whatever it runs over.</summary>
    static void Belt(Sculpt s, Random r, P p, float wide, Vector3[] line, Action<Sculpt, int>? more = null)
    {
        for (int i = 1; i < line.Length; i++) { var d = line[i] - line[i - 1]; var o = new Vector3(line[i].X, 0, line[i].Z * .6f).Normalized(); int k = i; In(s, new(new Basis(o, d.Normalized(), o.Cross(d.Normalized()).Normalized()).Orthonormalized(), (line[i] + line[i - 1]) / 2), x => { x.Box(new(.045f, d.Length() * 1.35f, wide), default, Shade(p, Vary(r, .07f)), default, .012f); more?.Invoke(x, k); }); }
    }
    /// <summary>Fur: thin hairs, dark at the root and pale at the tip, lit like the hide they grow on.</summary>
    sealed class Fur
    {
        readonly List<Vector3> _v = new(), _n = new(); readonly List<Color> _c = new(); readonly List<int> _i = new();
        public void Add(Color root, Color tip, float w, Vector3 hide, params Vector3[] at)
        {
            var side = Vector3.Zero; for (int k = 0; k < at.Length; k++)
            {
                float t = k / (at.Length - 1f); var d = (at[Math.Min(k + 1, at.Length - 1)] - at[Math.Max(k - 1, 0)]).Normalized(); side = side == Vector3.Zero ? d.Cross(MathF.Abs(d.Y) > .9f ? Vector3.Right : Vector3.Up).Normalized() : (side - d * d.Dot(side)).Normalized(); var up = side.Cross(d); var c = root.Lerp(tip, t * MathF.Sqrt(t)); float wide = w * (1 - t * .88f);
                for (int e = 0; e < 3; e++) { float a = e * MathF.Tau / 3; var o = side * MathF.Cos(a) + up * MathF.Sin(a); var n = (o * .75f + hide * .65f).Normalized(); float lit = .84f + .2f * n.Y; int here = _v.Count; _v.Add(at[k] + o * wide); _n.Add(n); _c.Add(new(c.R * lit, c.G * lit, c.B * lit)); if (k == 0) continue; int next = e == 2 ? here - 2 : here + 1; _i.AddRange([here - 3, next, here, here - 3, next - 3, next]); }
            }
        }
        public Sheet Done(float rough = .9f) { var u = new Vector2[_v.Count]; Array.Fill(u, new(rough, 0)); return new(_v.ToArray(), _n.ToArray(), _c.ToArray(), u, _i.ToArray()); }
    }
    /// <summary>Feathers: a blade on either side of a shaft, split here and there, drawn from both sides.</summary>
    sealed class Plumage
    {
        readonly List<Vector3> _v = new(), _n = new(); readonly List<Color> _c = new(); readonly List<int> _i = new();
        public void Add(Random r, Color dark, Color edge, float wide, Vector3 face, params Vector3[] at)
        {
            int n = at.Length; float cutL = 1, cutR = 1; for (int k = 0; k < n; k++)
            {
                float t = k / (n - 1f), w = wide * MathF.Pow(MathF.Sin(MathF.PI * Mathf.Lerp(.06f, .985f, MathF.Pow(t, .8f))), .62f); var d = (at[Math.Min(k + 1, n - 1)] - at[Math.Max(k - 1, 0)]).Normalized(); var up = (face - d * d.Dot(face)).Normalized(); var side = d.Cross(up);
                cutL = r.NextDouble() < .16 ? .55f : 1; cutR = r.NextDouble() < .16 ? .55f : 1; if (t < .15f || t > .92f) cutL = cutR = 1;
                var l = at[k] + side * w * cutL - up * w * .28f + d * w * .45f; var q = at[k] - side * w * cutR - up * w * .28f + d * w * .45f; var nl = (up + side * .42f).Normalized(); var nr = (up - side * .42f).Normalized(); var mid = dark.Lerp(edge, .25f);
                foreach (int back in new[] { 1, -1 })
                {
                    int here = _v.Count; void Put(Vector3 v, Vector3 m, Color c) { m *= back; float lit = .84f + .2f * m.Y; _v.Add(v + (back < 0 ? up * -.004f : Vector3.Zero)); _n.Add(m); _c.Add(new(c.R * lit, c.G * lit, c.B * lit)); }
                    Put(l, nl, edge); Put(at[k], nl, mid); Put(at[k], nr, dark); Put(q, nr, edge.Lerp(dark, .4f)); if (k == 0) continue; int was = here - 8;
                    foreach (int e in new[] { 0, 2 }) { if (back > 0) _i.AddRange([was + e, here + e + 1, was + e + 1, was + e, here + e, here + e + 1]); else _i.AddRange([was + e, was + e + 1, here + e + 1, was + e, here + e + 1, here + e]); }
                }
            }
        }
        public Sheet Done(float rough) { var u = new Vector2[_v.Count]; Array.Fill(u, new(rough, .1f)); return new(_v.ToArray(), _n.ToArray(), _c.ToArray(), u, _i.ToArray()); }
    }

    // ---- Burr: a head like an anvil, low and thrust forward, thick bars over the eyes, a wall of iron behind it and shoulders you could shelter behind

    static void Burr(Sculpt s, Random r, List<Sheet> sheets)
    {
        P iron = new(C("454b53"), .42f, .7f, 0, .35f), dark = new(C("26292e"), .55f, .6f, 0, .4f), worn = new(C("b3b8bc"), .34f, .7f, 0, .25f), eye = new(C("cfe6ff"), .3f, 0, .95f, .1f), crown = new(C("626a74"), .4f, .65f, 0, .35f), bar = new(C("c6cbcf"), .4f, .45f, 0, .2f), tabard = new(C("33424f"), .95f, 0, 0, .1f), rust = new(C("54301f"), .92f, .1f, 0, .2f);
        // Old iron: rust that has run down from the edges, and soot over it.
        Sheet Old(Sheet c, P p, float much, float soot = .5f) => Coat(c, p, (v, n) =>
        {
            float a = Blotch(v, .34f), b = Blotch(new(v.X, v.Y * .3f, v.Z), .08f), red = Ease(.62f - much * .14f, .8f - much * .14f, a * .55f + b * .45f), black = Ease(.46f, .72f, Blotch(v + Vector3.One * 5, .45f)) * soot;
            var q = Mix(p.C, Mix(C("3d2216"), C("80502f"), (b - .3f) * 1.9f), red * .8f); return new(new(q.R * (1 - black * .7f), q.G * (1 - black * .7f), q.B * (1 - black * .7f)), Mathf.Lerp(p.Rough, .93f, MathF.Max(red, black * .6f)), p.Metal * (1 - red * .9f));
        });
        void Rivet(Transform3D at, float size) => In(s, at, x => x.Ball(new(size * 1.1f, size * 1.7f, size * 1.7f), default, r.NextDouble() < .25 ? rust : Shade(worn, .9f * Vary(r, .15f)), default, 10));
        static Vector3 Line(Vector3[] at, float t) { t = Math.Clamp(t, 0, 1) * (at.Length - 1); int i = Math.Min((int)t, at.Length - 2); return at[i].Lerp(at[i + 1], t - i); }
        // The helm, squared off like a block: each ring is half its width, half its depth and a height. A face plate with a keel, a slot with bars, and a crown like the top of an anvil.
        var head = new Vector3(.27f, 1.76f, 0); Vector3 Helm(float a, Vector3 w) { float q = Squared(a, Mathf.Lerp(3.6f, 7, Ease(.64f, .72f, w.Z))), keel = Mathf.Lerp(.2f, .07f, Ease(.05f, .4f, w.Z)) * MathF.Max(0, 1 - MathF.Abs(a) / .85f) * (1 - Ease(.6f, .7f, w.Z)); return head + new Vector3(MathF.Cos(a) * q * w.Y + keel, w.Z - .06f * MathF.Max(0, 1 - MathF.Abs(a) / .85f) * Ease(.42f, .58f, w.Z) * (1 - Ease(.6f, .7f, w.Z)), MathF.Sin(a) * q * w.X); }
        Vector3[] low = [new(.6f, .5f, -.2f), new(.65f, .55f, -.02f), new(.665f, .565f, 0), new(.665f, .565f, .04f), new(.65f, .555f, .06f), new(.615f, .52f, .085f), new(.595f, .505f, .2f), new(.585f, .5f, .28f), new(.6f, .515f, .295f), new(.6f, .515f, .32f), new(.585f, .5f, .335f), new(.47f, .4f, .34f)];
        Vector3[] high = [new(.47f, .4f, .6f), new(.585f, .5f, .6f), new(.6f, .52f, .615f), new(.595f, .515f, .64f), new(.62f, .525f, .66f), new(.72f, .545f, .685f), new(.8f, .57f, .705f), new(.825f, .59f, .72f), new(.83f, .595f, .745f), new(.83f, .595f, .86f), new(.82f, .585f, .885f), new(.78f, .55f, .905f), new(.5f, .35f, .92f), new(.001f, .001f, .925f)];
        sheets.Add(Old(Cloth(200, 66, iron, (u, v) => Helm((u - .5f) * MathF.Tau, Line(low, v))), iron, .45f, .7f)); sheets.Add(Old(Cloth(200, 78, crown, (u, v) => Helm((u - .5f) * MathF.Tau, Line(high, v))), crown, .7f, .1f));
        sheets.Add(Old(Cloth(90, 8, iron, (u, v) => Helm(.84f + u * (MathF.Tau - 1.68f), new(.59f, .505f, .3f + v * .34f))), iron, .5f, .8f)); sheets.Add(Cloth(90, 6, Cut, (u, v) => Helm((u - .5f) * MathF.Tau, new(.49f, .4f, .3f + v * .34f))));
        for (int i = -2; i <= 2; i++) { float a = i * .295f; var from = Helm(a, new(.56f, .467f, .3f)); var to = Helm(a, new(.55f, .455f, .635f)); if (i == -2) Bend(s, Shade(bar, .9f), .054f, .054f, 12, Curve(6, from, from.Lerp(to, .55f) + new Vector3(-.03f, 0, .025f), to)); else s.Bar(from, to, .056f, .056f, Shade(bar, Vary(r, .08f)), 16); }
        foreach (int k in new[] { 1, -1 }) { s.Bar(Helm(k * .88f, new(.585f, .5f, .3f)), Helm(k * .88f, new(.585f, .5f, .645f)), .042f, .042f, dark, 10); s.Ball(new(.04f, .045f, .1f), Helm(k * .44f - .04f, new(.52f, .425f, .46f)), eye, new(k * -18, k * -26, 0), 12); }
        Vector3 Jaw(float a, float y) => Helm(a, new(.6f - (y - .085f) * .1f, .51f - (y - .085f) * .08f, y)); Vector3 Slab(float a, float y) => Helm(a, new(.83f, .595f, y));
        for (int i = 0; i < 30; i++) Rivet(Seat(Slab, (i + .5f) * MathF.Tau / 30, .8f, head), .034f); for (int i = -6; i <= 6; i++) Rivet(Seat((a, y) => Helm(a, new(.665f, .565f, y)), i * .22f, .02f, head), .024f);
        foreach (int k in new[] { 1, -1 }) for (int i = 0; i < 3; i++) In(s, Seat(Jaw, k * (.26f + i * .17f), .19f, head), x => { x.At *= Turn(default, k * 14); x.Box(new(.026f, .14f - i * .014f, .034f), new(.0f, 0, 0), Cut, default, .004f).Box(new(.03f, .13f - i * .014f, .012f), new(.002f, 0, .023f), Shade(worn, .55f), default, .004f); });
        In(s, Seat(Slab, -.62f, .8f, head), x => Gouge(x, .2f)); In(s, Seat(Slab, .5f, .8f, head), x => { x.At *= Turn(default, 38); Gouge(x, .16f); }); In(s, Seat(Slab, .42f, .81f, head), x => { x.At *= Turn(default, 32); Gouge(x, .1f); });
        // The collar: low under the chin, and a wall behind the head.
        Vector3[] wall = [new(1.0f, .84f, 1.2f), new(.98f, .84f, 1.42f), new(.95f, .82f, 1.44f), new(.93f, .81f, 1.5f), new(.96f, .84f, 1.51f), new(.96f, .84f, 1.58f), new(.92f, .8f, 1.59f), new(.91f, .79f, 1.66f), new(.93f, .8f, 1.68f), new(.965f, .835f, 1.69f), new(.98f, .85f, 1.715f), new(.98f, .85f, 1.765f), new(.965f, .835f, 1.79f), new(.91f, .78f, 1.8f), new(.87f, .74f, 1.78f), new(.85f, .72f, 1.66f), new(.8f, .7f, 1.3f)];
        Vector3 Collar(float a, Vector3 w) { float q = Squared(a, 3), up = Ease(.5f, 2.3f, MathF.Abs(a)); return new(MathF.Cos(a) * q * w.Y * (1 - .12f * up) + .1f * MathF.Max(0, 1 - MathF.Abs(a) / .9f), w.Z + .74f * up * Ease(1.45f, 1.72f, w.Z), MathF.Sin(a) * q * w.X * (1 + .04f * up)); }
        sheets.Add(Old(Cloth(200, 96, dark, (u, v) => Collar((u - .5f) * MathF.Tau, Line(wall, v))), dark, .8f, .4f)); for (int i = -7; i <= 7; i++) Rivet(Seat((a, y) => Collar(a, new(.96f, .84f, y)), i * .2f, 1.545f, new(0, 1.545f, 0)), .036f); for (int i = -5; i <= 5; i++) Rivet(Seat((a, y) => Collar(a, new(.868f, .738f, y)), MathF.PI + i * .24f, 1.72f, new(-2, 1.72f, 0)), .04f);
        // Shoulders, three plates deep, over padded sleeves.
        foreach (int k in new[] { 1, -1 })
        {
            var tilt = Turn(new(-.02f, 1.72f, k * 1.47f), k * 12); Vector3 Pad(float a, float e, float grow, float drop) { var d = new Vector3(MathF.Cos(e) * MathF.Cos(a), MathF.Sin(e), MathF.Cos(e) * MathF.Sin(a)); const float n = 3.3f; float q = MathF.Pow(MathF.Pow(MathF.Abs(d.X), n) + MathF.Pow(MathF.Abs(d.Y), n) + MathF.Pow(MathF.Abs(d.Z), n), -1 / n); return tilt * (d * q * new Vector3(.64f + grow, .5f, .6f + grow) - new Vector3(0, drop, 0)); }
            for (int i = 2; i >= 0; i--) { int row = i; var p = i == 1 ? dark : iron; sheets.Add(Old(Cloth(130, i == 0 ? 62 : 26, p, (u, v) => { float e = Mathf.Lerp(row == 0 ? 1.55f : .55f, -.06f, MathF.Min(1, v / .86f)), lip = Ease(.8f, .86f, v) * (1 - Ease(.95f, 1, v)) * .05f; return Pad(u * MathF.Tau, e, lip - row * .045f - (v > .97f ? .03f : 0), row * .2f); }), p, i == 0 ? .7f : 1.0f, .4f)); }
            for (int i = 0; i < 18; i++) Rivet(Seat((a, e) => Pad(a, e, 0, 0), i * MathF.Tau / 18, .14f, tilt.Origin), .055f); foreach (var (a, e, l, t) in new[] { (.5f, .75f, .3f, 30f), (.2f, .8f, .2f, 22f), (-.5f, .5f, .24f, -35f) }) In(s, Seat((x, y) => Pad(x, y, 0, 0), k * a, e, tilt.Origin), x => { x.At *= Turn(default, t); Gouge(x, l); });
            sheets.Add(Sleeve(new(C("2b2926"), .95f, 0, 0, .1f), .36f, .3f, k, new(-.03f, 1.45f, k * 1.5f), new(-.02f, .9f, k * 1.68f), new(.1f, .2f, k * 1.7f), new(.2f, -.5f, k * 1.6f))); s.Bar(new(.0f, .68f, k * 1.69f), new(.03f, .54f, k * 1.695f), .39f, .38f, rust, 22);
        }
        // Chest: thick plates one over the other, and a chain across them.
        Vector3[] trunk = [new(1.02f, .8f, -.6f), new(1.06f, .84f, .2f), new(1.12f, .9f, .22f), new(1.12f, .9f, .28f), new(1.08f, .86f, .31f), new(1.1f, .88f, .66f), new(1.15f, .93f, .68f), new(1.15f, .93f, .74f), new(1.11f, .89f, .77f), new(1.1f, .88f, 1.1f), new(1.05f, .83f, 1.33f), new(.94f, .74f, 1.48f)]; Vector3 Chest(float a, Vector3 w) { float q = Squared(a, 2.6f); return new(MathF.Cos(a) * q * w.Y + .06f * MathF.Max(0, 1 - MathF.Abs(a)), w.Z, MathF.Sin(a) * q * w.X); }
        sheets.Add(Old(Cloth(170, 77, iron, (u, v) => Chest((u - .5f) * MathF.Tau, Line(trunk, v))), iron, .75f)); sheets.Add(Coat(Cloth(130, 150, tabard, (u, v) => { float o = u - .5f, y = 1.42f - v * 1.7f; var q = Chest(o * .62f * (1 + v * .15f), new(1.17f, .95f, y)); return q + new Vector3(.02f * (Pleat(o * 16 + 2 * MathF.Sin(v * 3)) - .3f) * (.4f + v), 0, 0); }), tabard, (v, n) => { float z = MathF.Abs(v.Z), dirt = Ease(.42f, .7f, Blotch(v, .16f)); float Block(float y, float h, float x, float w) => Ease(.008f, -.008f, MathF.Max(MathF.Abs(v.Y - y) - h, MathF.Abs(z - x) - w)); float sign = MathF.Max(Block(.7f, .15f, 0, .16f), MathF.Max(MathF.Max(Block(.89f, .06f, 0, .045f), Block(.89f, .06f, .16f, .045f)), Block(.83f, .03f, 0, .205f))) * (1 - Block(.61f, .07f, 0, .05f)); return new(Mix(Mix(tabard.C, C("9aa4ab"), sign), C("15130f"), dirt * .75f), .95f); })); Vector3 Hang(float a, float y) => Chest(a, new(1.23f, 1.0f, y)); var chain = Curve(17, Hang(.95f, 1.16f), Hang(.45f, .8f), Hang(0, .68f), Hang(-.45f, .8f), Hang(-.95f, 1.16f));
        for (int i = 1; i < chain.Length; i++) { var d = (chain[i] - chain[i - 1]).Normalized(); var o = Vector3.Right; var side = d.Cross(o).Normalized(); side = (side + o * (i % 2 == 0 ? 1 : -.8f)).Normalized(); var mid = (chain[i] + chain[i - 1]) / 2 + new Vector3(.03f, 0, 0); var ring = Enumerable.Range(0, 13).Select(j => { float a = j * MathF.Tau / 12; return mid + d * MathF.Cos(a) * .1f + side * MathF.Sin(a) * .062f; }).ToArray(); Bend(s, i % 3 == 0 ? rust : Shade(dark, 1.3f * Vary(r, .2f)), .024f, .024f, 7, ring); }
    }

    // ---- Tarn: two round dark glasses between a frozen fur collar and a fur cap, and a rifle taller than they are

    static void Tarn(Sculpt s, Random r, List<Sheet> sheets)
    {
        P coat = new(C("22313a"), .88f, 0, 0, .15f), scarf = new(C("4a6e7a"), .95f, 0, 0, .1f), steel = new(C("8d989d"), .3f, .92f, 0, .3f), cup = new(C("1a1f22"), .6f, .2f, 0, .3f), glass = new(C("0b1418"), .1f, .3f), skin = new(C("77604f"), .6f, 0, 0, .1f), ice = new(C("dff3f8"), .25f, 0, .12f, .1f), wood = new(C("3a2b20"), .6f, 0, 0, .25f), wrap = new(C("9aa8a8"), .95f, 0, 0, .1f);
        Color root = C("1b2125"), mid = C("56666d"), white = C("e3eff3"); float R() => (float)r.NextDouble();
        // Snow lies on whatever faces up.
        Sheet Snowed(Sheet c, P p, float much) => Coat(c, p, (v, n) => { float w = Ease(.86f - much * .3f, 1.08f - much * .3f, n.Y * .75f + Blotch(v, .1f) * .5f); return new(Mix(p.C, white, w * .8f), .95f, 0); });
        // A long coat, and a short cape over it.
        Vector3[] robe = [new(.86f, -.6f, 0), new(.74f, .3f, 0), new(.7f, .9f, 0), new(.6f, 1.3f, 0), new(.4f, 1.6f, 0)], cape = [new(.36f, 1.64f, 0), new(.66f, 1.47f, 0), new(.86f, 1.16f, 0), new(.94f, .8f, 0), new(.98f, .42f, 0)];
        sheets.Add(Cloth(200, 50, coat, (u, v) => { float a = (u - .5f) * MathF.Tau; var q = Along(robe, v); float w = q.X + .05f * (1 - v * .6f) * (Pleat(a * 9 + 1.6f * MathF.Sin(a * 2 + v * 3)) - .5f); return new(MathF.Cos(a) * w - .05f, q.Y, MathF.Sin(a) * w * 1.3f); }));
        sheets.Add(Snowed(Cloth(240, 60, coat, (u, v) => { float a = (30 + u * 300) * MathF.PI / 180; var q = Along(cape, v); float w = q.X + (.015f + .09f * v) * (Pleat(a * 10 + 1.5f * MathF.Sin(a * 2.1f) + .7f * MathF.Sin(v * 4 + a * 3)) - .4f); return new(MathF.Cos(a) * w - .05f, q.Y + .02f * MathF.Sin(a * 9), MathF.Sin(a) * w * 1.32f); }, null, true), coat, .5f));
        // Fur grows in tufts, and frost has settled on some of them.
        var fur = new Fur(); void Tuft(Vector3 at, Vector3 hide, Vector3 way, float l, float frost, int n, float spread)
        {
            var side = way.Cross(hide).Normalized(); var up = side.Cross(way).Normalized(); for (int i = 0; i < n; i++) { var o = (side * (R() - .5f) + up * (R() - .5f) * .6f) * spread; float k = .72f + .4f * R(); var tip = at + (way * l - Vector3.Up * .14f * l) * k + o * .3f; fur.Add(Mix(root, mid, R() * .35f), Mix(mid, white, frost * (.45f + .75f * R())), .0088f, hide, at + o, (at + o).Lerp(tip, .5f) + hide * l * .17f, tip); }
        }
        // The collar: low in front, standing up behind the head.
        Vector3 Ring(float b) => new(-.05f + .47f * MathF.Cos(b), 1.67f - .29f * MathF.Cos(b), .62f * MathF.Sin(b)); Vector3 Out(float b) => new Vector3(MathF.Cos(b) / .47f, 0, MathF.Sin(b) / .62f).Normalized();
        sheets.Add(Cloth(90, 30, new P(root, .95f), (u, v) => { float b = u * MathF.Tau - MathF.PI, t = v * MathF.Tau; return Ring(b) + (Out(b) * MathF.Cos(t) + Vector3.Up * MathF.Sin(t)) * .17f; }));
        for (int i = 0; i < 560; i++) { float b = R() * MathF.Tau, t = -1.2f + R() * 3.2f; var o = Out(b) * MathF.Cos(t) + Vector3.Up * MathF.Sin(t); var along = (Ring(b + .05f) - Ring(b - .05f)).Normalized(); var at = Ring(b) + o * .14f; Tuft(at, o, (o + Out(b) * .35f + along * (R() - .5f) * .9f + Vector3.Down * .22f).Normalized(), (.2f + .15f * R()) * (1 + .3f * MathF.Max(0, -MathF.Cos(b))), Ease(.34f, .7f, Blotch(at, .2f) * .65f + R() * .35f), 10, .13f); }
        // The head: a fur cap with the front turned up, pulled low over the glasses, and flaps over the ears.
        var head = new Vector3(.06f, 2.08f, 0); s.Ball(new(.5f, .66f, .48f), head, skin, default, 20).Ball(new(.7f, .6f, .68f), head + new Vector3(-.07f, .17f, 0), new(root, .95f), default, 18); var cap = head + new Vector3(-.06f, .18f, 0); var half = new Vector3(.37f, .33f, .37f);
        for (int i = 0; i < 300; i++)
        {
            var d = new Vector3(R() * 2 - 1, R() * 1.35f - .35f, R() * 2 - 1); if (d.LengthSquared() is > 1 or < .05f) { i--; continue; } d = d.Normalized(); if (d.X > .5f && d.Y < .6f) continue; var n = (d / half).Normalized(); var flow = new Vector3(-.75f, -.55f, d.Z * .35f + (R() - .5f) * .7f); flow = (flow - n * flow.Dot(n)).Normalized();
            Tuft(cap + d * half * .94f, n, (n * .5f + flow * .85f).Normalized(), .13f + .07f * R(), MathF.Max(0, d.Y) * R() * 1.3f, 9, .09f);
        }
        for (int i = 0; i < 230; i++) { float a = (R() * 2 - 1) * 1.15f, y = R(), low = .2f + .045f * MathF.Abs(a), belly = MathF.Sin(MathF.PI * MathF.Min(1, y + .1f)) * .055f; var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var n = (o + Vector3.Up * (y - .4f) * .9f).Normalized(); Tuft(head + new Vector3(-.03f, low + y * .19f, 0) + o * (.36f + belly), n, (n * .55f + Vector3.Up * (.25f + y * .8f) + new Vector3(-MathF.Sin(a), 0, MathF.Cos(a)) * (R() - .5f) * .9f).Normalized(), .1f + .06f * R(), .2f + R() * .8f, 9, .08f); }
        sheets.Add(Cloth(50, 12, new P(root, .95f), (u, v) => { float a = (u * 2 - 1) * 1.18f; return head + new Vector3(-.03f + MathF.Cos(a) * (.355f + MathF.Sin(MathF.PI * v) * .04f), .19f + .045f * MathF.Abs(a) + v * .21f, MathF.Sin(a) * (.355f + MathF.Sin(MathF.PI * v) * .04f)); }, null, true));
        foreach (int k in new[] { 1, -1 }) for (int i = 0; i < 80; i++) { float a = k * (1.05f + R() * .95f), y = .3f - R() * .55f; var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); Tuft(head + new Vector3(-.04f, y, 0) + o * (.31f + .035f * MathF.Sin((.3f - y) * 5)), o, (o * .55f + Vector3.Down * .8f + new Vector3(R() - .5f, 0, R() - .5f) * .5f).Normalized(), .14f + .07f * R(), R() * .7f, 9, .09f); }
        sheets.Add(fur.Done());
        // The scarf, tight over nose and mouth, then round the neck.
        sheets.Add(Coat(Cloth(200, 130, scarf, (u, v) =>
        {
            float a = (u - .5f) * MathF.Tau, c = MathF.Cos(a), y = head.Y + .03f + .03f * c - v * .56f, w = .275f + .05f * MathF.Sin(MathF.PI * MathF.Min(1, v * 1.1f)) + .05f * v + .05f * Bell(a, .2f) * Bell(v - .08f, .12f) + .025f * Bell(a, .5f) * Bell(v - .36f, .2f); w += .046f * Ease(0, .06f, v) * (Pleat(v * 34 + 2.1f * MathF.Sin(a * 1.1f + .8f) + 1.3f * MathF.Cos(a * 2.2f)) - .5f) + .008f * MathF.Sin(v * 90 + a * 9);
            return new(head.X - .02f + c * w * 1.02f, y, MathF.Sin(a) * w);
        }), scarf, (v, n) => { float f = Bell(v.Z, .12f) * Bell(v.Y - head.Y + .16f, .07f) * Ease(.45f, .62f, Blotch(v, .035f)); return new(Mix(Shade(scarf, .75f + .5f * Blotch(v, .06f)).C, C("f0f8fa"), f), .95f, 0); }));
        sheets.Add(Cloth(200, 90, scarf, (u, v) => { float a = (u - .5f) * MathF.Tau, w = .33f + .17f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Min(1, .08f + v * .92f)), .6f) + .055f * Ease(0, .08f, v) * (1 - Ease(.94f, 1, v)) * (Pleat(v * 21 + 2.3f * MathF.Sin(a + 1.9f) + 1.2f * MathF.Sin(a * 2 + .4f)) - .45f); return new(MathF.Cos(a) * w + .04f, 1.78f - .42f * v - .07f * MathF.Cos(a) - .05f * MathF.Sin(a), MathF.Sin(a) * w * 1.04f); }));
        Vector3[] tail = [new(.45f, 1.42f, .2f), new(.68f, 1.24f, .24f), new(.8f, .98f, .27f), new(.84f, .62f, .24f), new(.86f, .2f, .2f)]; sheets.Add(Cloth(80, 40, scarf, (u, v) => { var q = Along(tail, u); float o = v - .5f, wide = .24f + .1f * u; return q + new Vector3(.035f * (Pleat(v * 19 + u * 3) - .5f), 0, o * wide); }, (u, v) => .86f, true));
        // The glasses, each under a steel lid that slopes toward the nose. The light in the glass is painted on, the way it is done on a miniature.
        foreach (int k in new[] { 1, -1 })
        {
            var at = Turn(head + new Vector3(.28f, .1f, k * .172f), 0, -k * 12, 4); In(s, at, x =>
            {
                x.Spin([new(.15f, -.16f), new(.168f, -.03f), new(.172f, .0f)], default, cup, new(0, 0, -90), 32).Spin([new(.172f, 0), new(.182f, .01f), new(.182f, .05f), new(.17f, .068f), new(.142f, .07f), new(.132f, .04f)], default, steel, new(0, 0, -90), 36, false, 3); for (int i = 0; i < 8; i++) { float a = (i + .5f) * MathF.Tau / 8; x.Ball(Vector3.One * .022f, new(.07f, MathF.Sin(a) * .157f, MathF.Cos(a) * .157f), cup, default, 6); }
            });
            sheets.Add(Cloth(40, 24, new P(C("4a5358"), .4f, .7f), (u, v) => { float a = (Mathf.Lerp(14, 166, u) + k * 17) * MathF.PI / 180, edge = v < .8f ? v / .8f : 1, w = .19f + .014f * edge - (v > .8f ? (v - .8f) * .06f : 0); return at * new Vector3(.02f + .135f * edge - (v > .8f ? (v - .8f) * .1f : 0) - .05f * MathF.Pow(MathF.Abs(u * 2 - 1), 3), MathF.Sin(a) * w, MathF.Cos(a) * w); }, null, true));
            var back = at.AffineInverse(); sheets.Add(Coat(Cloth(40, 72, glass, (u, v) => at * new Vector3(.04f + .035f * (1 - u * u), MathF.Sin(v * MathF.Tau) * u * .136f, MathF.Cos(v * MathF.Tau) * u * .136f)), glass, (v, n) =>
            {
                var q = back * v / .136f; float d = new Vector2(q.Y, q.Z).Length(), low = Ease(.5f, .98f, d) * Ease(.05f, .95f, -q.Y - q.Z * .25f), sky = Bell(q.Y + .3f * q.Z - .1f, .07f) * Ease(.95f, .55f, d) * .3f, spot = Ease(.13f, .06f, new Vector2((q.Y - .36f) * 1.6f, q.Z - .46f).Length());
                return new(Mix(Mix(C("04080a"), C("6cc3d4"), low * .85f + sky), C("f4fdff"), spot), .14f, .1f, MathF.Max(low * .3f, spot * .7f));
            }));
        }
        s.Bar(head + new Vector3(.34f, .12f, -.05f), head + new Vector3(.34f, .12f, .05f), .028f, .028f, steel, 10); foreach (int k in new[] { 1, -1 }) Bend(s, cup, .04f, .04f, 8, Curve(8, head + new Vector3(.27f, .1f, k * .31f), head + new Vector3(.1f, .11f, k * .39f), head + new Vector3(-.12f, .12f, k * .41f), head + new Vector3(-.34f, .14f, k * .26f)));
        // The rifle, slung across the back, its barrel wrapped against the shine.
        var stock = new Vector3(-.5f, .6f, -.4f); var muzzle = new Vector3(-.3f, 3.28f, -.9f); Vector3 Gun(float t) => stock.Lerp(muzzle, t); s.Bar(Gun(-.1f), Gun(.42f), .1f, .075f, wood, 12).Bar(Gun(.3f), Gun(.95f), .046f, .038f, DarkIron, 10).Bar(Gun(.94f), Gun(1.0f), .062f, .062f, steel, 12).Bar(Gun(.955f), Gun(.96f), .066f, .066f, Cut, 12);
        for (int i = 0; i < 15; i++) { float t = .5f + i * .0165f; s.Bar(Gun(t), Gun(t + .014f) + new Vector3(0, 0, .004f), .06f * Vary(r, .06f), .056f, Shade(wrap, Vary(r, .16f)), 10); } for (int i = 0; i < 5; i++) { float t = .8f + i * .012f; s.Bar(Gun(t), Gun(t + .01f), .054f, .05f, Shade(wrap, Vary(r, .16f)), 10); }
        var off = new Vector3(.1f, .02f, .05f); s.Bar(Gun(.44f) + off, Gun(.62f) + off, .058f, .058f, cup, 14).Bar(Gun(.61f) + off, Gun(.65f) + off, .064f, .078f, steel, 16).Bar(Gun(.47f), Gun(.47f) + off, .03f, .03f, steel, 8).Bar(Gun(.59f), Gun(.59f) + off, .03f, .03f, steel, 8);
        Belt(s, r, Strap, .15f, Curve(24, new(.36f, 1.4f, -.62f), new(.72f, 1.1f, -.34f), new(.82f, .8f, .05f), new(.76f, .4f, .55f), new(.5f, .15f, .86f)), (x, i) => { if (i % 4 == 1) x.Box(new(.09f, .17f, .13f), new(.04f, 0, 0), Shade(Hide, 1.3f), default, .02f).Ball(new(.03f, .035f, .035f), new(.09f, -.03f, 0), steel, default, 8); });
        for (int i = 0; i < 9; i++) { var at = Gun(.52f + i * .03f) + new Vector3(.03f, 0, .05f); s.Bar(at, at + new Vector3(.005f, -.07f - .08f * R(), .01f), .014f, .001f, ice, 6); }
    }

    // ---- Wick: a grin with a lit fuse in it, a brass visor pushed up out of the way, and more powder than is wise

    static void Wick(Sculpt s, Random r, List<Sheet> sheets)
    {
        P skin = new(C("b98d70"), .62f, 0, 0, .1f), leather = new(C("4a3020"), .6f, 0, 0, .3f), coat = new(C("2f2119"), .8f, 0, 0, .2f), brass = new(C("b0823a"), .3f, .92f, 0, .4f), tooth = new(C("ddd0a8"), .55f, 0, 0, .15f), rope = new(C("8d7a55"), .9f, 0, 0, .2f), spark = new(C("fff0b0"), .3f, 0, 1, 0), flame = new(C("ffb02e"), .3f, 0, 1, 0), kerchief = new(C("7a3a1a"), .92f, 0, 0, .15f), wood = new(C("6b4a2c"), .78f, 0, 0, .25f), bomb = new(C("26272a"), .45f, .6f, 0, .35f);
        float R() => (float)r.NextDouble(); var head = new Vector3(.06f, 2.03f, 0); var lit = head + new Vector3(.5f, -.08f, .5f);
        // Coat and apron, and a kerchief that has caught fire before.
        In(s, Wide(new(-.05f, 0, 0), 1, 1, 1.34f), x => x.Spin(Smooth(22, new(.74f, -.6f), new(.66f, .1f), new(.68f, .6f), new(.68f, 1.0f), new(.56f, 1.32f), new(.36f, 1.54f), new(.24f, 1.66f)), default, coat, default, 32));
        sheets.Add(Coat(Cloth(190, 70, kerchief, (u, v) => { float a = (u - .5f) * MathF.Tau, front = MathF.Pow(.5f + .5f * MathF.Cos(a), 2), w = .26f + .33f * v + .05f * Ease(0, .1f, v) * (Pleat(v * 15 + 2.1f * MathF.Sin(a + .9f) + .9f * MathF.Sin(a * 3)) - .45f); return new(MathF.Cos(a) * w + .03f, 1.76f - .3f * v - front * (.07f + .16f * v * v), MathF.Sin(a) * w * 1.12f); }), kerchief, (v, n) => { float b = Ease(.45f, .7f, Blotch(v, .16f)); return new(Mix(kerchief.C, C("1c0f0a"), b * .85f), .92f); }));
        // The face: broad, angry about the brow, and grinning.
        Vector3[] skull = [new(.09f, .15f, 0), new(.18f, .25f, 0), new(.235f, .268f, 0), new(.258f, .27f, 0), new(.268f, .264f, 0), new(.265f, .27f, 0), new(.25f, .262f, 0), new(.2f, .2f, 0)]; float Lips(float z) => -.222f + 2.3f * z * z; float Gape(float z) => .04f * MathF.Sqrt(MathF.Max(0, 1 - z * z / .0182f));
        Vector3 Face(float a, float y)
        {
            var q = Along(skull, (y + .43f) / .83f); float z = MathF.Sin(a) * q.X, x = MathF.Cos(a) * q.Y, az = MathF.Abs(z), d = 0, nose = Math.Clamp((.1f - y) / .2f, 0, 1);
            d += .045f * Bell(y - (.1f + .3f * az), .036f) * Ease(.25f, .15f, az) + (.02f + .115f * nose) * (y < -.09f ? Ease(-.135f, -.09f, y) : Ease(.17f, .08f, y)) * Bell(z, .031f + .02f * nose) + .05f * Bell(az - .045f, .022f) * Bell(y + .085f, .026f) - .06f * Bell(az - .102f, .054f) * Bell(y - .035f, .04f) + .034f * Bell(az - .165f, .05f) * Bell(y + .05f, .05f) - .02f * Bell(az - .19f, .035f) * Bell(y + .17f, .05f) + .04f * Bell(z, .075f) * Bell(y + .37f, .045f);
            var fold = new Vector2(az - .11f - (-.09f - y) * .55f, 0).Length(); d -= .016f * Bell(fold, .013f) * Ease(-.27f, -.2f, y) * Ease(-.05f, -.1f, y); d += .012f * Bell(fold - .026f, .02f) * Ease(-.27f, -.2f, y) * Ease(-.05f, -.1f, y);
            float open = MathF.Abs(y - Lips(z)), gape = Gape(z); if (az < .175f) { d -= .075f * Ease(1.2f, .85f, open / MathF.Max(gape, .004f)) * Ease(.145f, .13f, az); d += .014f * Bell(open - gape - .012f, .013f) * Ease(.155f, .13f, az); }
            return head + new Vector3(x + d * Ease(.05f, .5f, MathF.Cos(a)), y, z);
        }
        sheets.Add(Coat(Cloth(150, 170, skin, (u, v) => Face((u - .5f) * 3.5f, -.43f + v * .8f)), skin, (v, n) =>
        {
            float y = v.Y - head.Y, z = v.Z, az = MathF.Abs(z), burnt = Ease(-.02f, -.12f, z + (Blotch(v, .12f) - .5f) * .22f), soot = Ease(.42f, .66f, Blotch(v + Vector3.One * 3, .14f)) * .55f + .55f * Bell(az - .1f, .07f) * Bell(y - .04f, .06f) + .4f * Bell(MathF.Abs(y - Lips(z)) - Gape(z), .035f) * Ease(.2f, .15f, az);
            var c = Mix(Mix(skin.C, C("6b2416").Lerp(C("a04c34"), Ease(.35f, .65f, Blotch(v, .035f))), burnt * .9f), C("150c08"), soot); if (az < .135f && MathF.Abs(y - Lips(z)) < Gape(z) * .92f) c = C("140605"); var to = lit - v; float near = MathF.Max(0, n.Dot(to.Normalized())) / (1 + to.LengthSquared() / .05f); return new(Mix(c, C("ff9a3c"), near * 1.5f), Mathf.Lerp(.6f, .42f, burnt), 0, MathF.Min(.5f, near * 1.1f));
        }));
        foreach (int k in new[] { 1, -1 })
        {
            var eye = head + new Vector3(.178f, .036f, k * .102f); s.Ball(new(.095f, .088f, .1f), eye, new(C("a89c84"), .2f), default, 16).Ball(new(.03f, .044f, .044f), eye + new Vector3(.038f, .004f, k * .002f), new(C("c97a1e"), .2f, 0, .25f), default, 12).Ball(new(.02f, .02f, .02f), eye + new Vector3(.047f, .004f, k * .002f), Cut, default, 8).Ball(Vector3.One * .009f, eye + new Vector3(.054f, .014f, .008f), spark, default, 6);
            Bend(s, Shade(skin, .72f), .02f, .015f, 8, Curve(6, eye + new Vector3(.035f, .002f, k * -.052f), eye + new Vector3(.052f, .02f, 0), eye + new Vector3(.022f, .028f, k * .056f))); Bend(s, Shade(skin, .8f), .015f, .012f, 8, Curve(6, eye + new Vector3(.035f, -.012f, k * -.05f), eye + new Vector3(.05f, -.025f, 0), eye + new Vector3(.018f, -.012f, k * .056f)));
        }
        // One eyebrow, the other burnt off, and side whiskers with singed ends.
        var hair = new Fur(); Color red = C("b4581f"), char_ = C("1c0d07"); for (int i = 0; i < 90; i++) { float t = i / 89f, z = .035f + t * .15f, y = .1f + .3f * z; var at = Face(MathF.Asin(z / .266f), y + (i % 5) * .007f - .012f); hair.Add(Mix(red, char_, R() * .4f), red, .0065f, Vector3.Right, at, at + new Vector3(.024f, .012f, .014f), at + new Vector3(.02f, .022f, .042f)); }
        foreach (int k in new[] { 1, -1 }) for (int i = 0; i < (k > 0 ? 340 : 150); i++) { float a = k * (.98f + .55f * R()), y = -.33f + .33f * R(); var at = Face(a, y); var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); float l = (.09f + .08f * R()) * (k > 0 ? 1 : .6f); hair.Add(Mix(red, char_, R() * .5f), Mix(red, char_, .3f + R()), .0085f, o, at, at + (o * .6f + Vector3.Down * .35f) * l * .6f, at + (o * .75f + Vector3.Down * .55f + new Vector3(-.4f, 0, 0)) * l); }
        sheets.Add(hair.Done());
        for (int row = 0; row < 2; row++) for (int i = 0; i < 9 - row; i++) { float z = (i - (8 - row) / 2f) * .0275f, w = .024f * Vary(r, .12f); if (row == 1 && i == 5) continue; float x = MathF.Cos(MathF.Asin(z / .25f)) * .262f - .028f - row * .008f, h = Gape(z) * 1.0f; s.Box(new(.03f, h, w), head + new Vector3(x, Lips(z) + (row == 0 ? h * .47f : -h * .5f), z), i == 2 && row == 0 ? brass : Shade(tooth, Vary(r, .16f) * (row == 0 ? 1 : .85f)), new(MathF.Sin(z * 200) * 4, -z * 200, 0), .007f); }
        // The leather cap, with flaps over the ears.
        sheets.Add(Coat(Cloth(150, 70, leather, (u, v) =>
        {
            float a = (u - .5f) * MathF.Tau, side = MathF.Abs(a), low = Mathf.Lerp(.175f, -.27f, Ease(.85f, 1.35f, side)) + .06f * Ease(2, 2.8f, side), e0 = MathF.Asin((low - .02f) / .43f), e = Mathf.Lerp(e0, MathF.PI / 2, MathF.Pow(MathF.Max(0, v - .05f) / .95f, .9f)), seam = Bell(MathF.IEEERemainder(a, 1.047f), .035f) * .012f * Ease(.9f, .5f, v), w = MathF.Cos(e) + (v < .05f ? -.05f : 0) + .035f * Bell(v - .08f, .03f);
            w = MathF.Max(w, MathF.Cos(e) * .5f); float push = 1 + .16f * Ease(-.05f, -.3f, .43f * MathF.Sin(e)); return head + new Vector3(-.025f + MathF.Cos(a) * (w * .33f + seam), .02f + .43f * MathF.Sin(e), MathF.Sin(a) * (w * .315f * push + seam));
        }), leather, (v, n) => { float b = Ease(.45f, .75f, Blotch(v, .18f)), c = Ease(.6f, .8f, Blotch(v, .05f)); return new(Mix(Mix(leather.C, C("120b07"), b * .75f), C("8a6242"), c * .5f), Mathf.Lerp(.55f, .9f, b)); }));
        // The visor: hinged at the temples, pushed up out of the way, with a slot to look through.
        var hinge = new Transform3D(new Basis(Vector3.Back, .6f), head + new Vector3(-.03f, .15f, 0)); Vector3 Visor(float a, float h) => new(MathF.Cos(a) * (.47f - .32f * h * h), h, MathF.Sin(a) * .41f); float Slot(float a, float h) => MathF.Max(MathF.Abs(h + .02f) - .042f, (MathF.Abs(a) - .82f) * .45f); var down = hinge.AffineInverse();
        sheets.Add(Coat(Cloth(150, 90, brass, (u, v) => { float a = (u - .5f) * 2.75f, h = (v - .5f) * .5f, edge = MathF.Min(MathF.Min(u, 1 - u) * 5, MathF.Min(v, 1 - v) * 2.5f), slot = Slot(a, h); return hinge * (Visor(a, h) * (1 + .02f * Ease(.2f, .1f, edge) + .03f * Bell(slot - .014f, .012f) + .03f * Bell(a, .05f) * Ease(.02f, .04f, slot) - .035f * Ease(0, -.012f, slot))); }, null, true), brass, (v, n) =>
        {
            var q = down * v; float b = Ease(.44f, .72f, Blotch(v, .2f)), g = Ease(.62f, .8f, Blotch(v, .07f)), slot = Slot(MathF.Atan2(q.Z / .41f, q.X / .47f), q.Y); if (slot < -.002f) return new(Mix(C("050403"), C("4a3210"), Ease(-.02f, .02f, q.Y + .02f) * .5f), .7f);
            return new(Mix(Mix(brass.C, C("20150b"), b * .75f), C("3f5a45"), g * .35f), Mathf.Lerp(.28f, .75f, b), .92f * (1 - b * .6f));
        }));
        In(s, hinge, x => { foreach (int k in new[] { 1, -1 }) for (int i = 0; i < 8; i++) x.Ball(Vector3.One * .036f, Visor((i / 7f - .5f) * 2.3f, k * .205f) * 1.025f, Shade(brass, 1.2f), default, 8); });
        foreach (int k in new[] { 1, -1 }) s.Cyl(.085f, .095f, .05f, head + new Vector3(-.03f, .15f, k * .39f), brass, new(k * 90, 0, 0), 20).Ball(Vector3.One * .06f, head + new Vector3(-.03f, .15f, k * .42f), DarkIron, default, 10);
        // The fuse between the teeth, burning.
        var fuse = Curve(14, head + new Vector3(.22f, -.19f, .1f), head + new Vector3(.36f, -.25f, .19f), head + new Vector3(.47f, -.24f, .34f), head + new Vector3(.51f, -.16f, .45f), lit); for (int i = 1; i < fuse.Length; i++) s.Bar(fuse[i - 1], fuse[i], .023f, .023f, i > 12 ? Shade(rope, .25f) : Shade(rope, i % 2 == 0 ? 1.1f : .75f), 8); s.Ball(Vector3.One * .075f, lit, spark, default, 12);
        for (int i = 0; i < 26; i++) { var d = new Vector3(R() * 2 - 1, R() * 2 - .8f, R() * 2 - 1).Normalized(); float l = .06f + .13f * R() * R(); s.Bar(lit + d * .03f, lit + d * (.03f + l), .0075f, .001f, i % 3 == 0 ? spark : flame, 5); if (i % 3 == 0) s.Ball(Vector3.One * (.008f + .01f * R()), lit + d * (.1f + .2f * R()), flame, default, 6); }
        // Two kegs on the back, each with a fuse of its own.
        foreach (int k in new[] { 1, -1 })
        {
            var at = Turn(new(-.55f, 1.92f + k * .03f, k * .78f), k * 13, 0, 8); sheets.Add(Coat(Cloth(168, 26, wood, (u, v) => { float a = u * MathF.Tau, h = (v - .5f) * .92f, w = .285f + .075f * (1 - MathF.Pow(MathF.Abs(h) / .46f, 2)) - .014f * Bell(MathF.IEEERemainder(a, MathF.Tau / 14), .035f); return at * new Vector3(MathF.Cos(a) * w, h, MathF.Sin(a) * w); }), wood, (v, n) => { var q = at.AffineInverse() * v; float stave = MathF.Floor((MathF.Atan2(q.Z, q.X) + MathF.PI) / MathF.Tau * 14 + .5f) % 14, tone = .75f + .5f * Blotch(new(stave * 3.7f + k, 0, 0), .9f), burn = Ease(.5f, .75f, Blotch(v, .2f)), grain = Blotch(new(q.X, q.Y * .08f, q.Z), .02f); var c = Mix(wood.C, C("22160d"), burn * .8f + grain * .4f); return new(new(c.R * tone, c.G * tone, c.B * tone), .8f); }));
            In(s, at, x => { foreach (float y in new[] { -.4f, -.2f, .2f, .4f }) { float w = .292f + .075f * (1 - y * y / .2116f); x.Spin([new(w - .02f, -.035f), new(w + .012f, -.03f), new(w + .012f, .03f), new(w - .02f, .035f)], new(0, y, 0), DarkIron, default, 30, false, 2); for (int i = 0; i < 3; i++) x.Ball(Vector3.One * .034f, new Vector3(MathF.Cos(i * 2.1f + .3f) * w, y, MathF.Sin(i * 2.1f + .3f) * w) * new Vector3(1.03f, 1, 1.03f), Bare, default, 8); } x.Cyl(.27f, .28f, .04f, new(0, .43f, 0), Shade(wood, .6f), default, 24).Cyl(.05f, .06f, .08f, new(0, .47f, 0), brass, default, 12); Bend(x, rope, .02f, .018f, 7, Curve(10, new(0, .48f, 0), new(.08f, .66f, k * -.04f), new(.2f, .62f, k * -.12f), new(.3f, .44f, k * -.1f))); });
        }
        // Little bombs across the chest.
        Belt(s, r, Strap, .17f, Curve(24, new(.2f, 1.44f, -.6f), new(.62f, 1.12f, -.34f), new(.74f, .84f, .06f), new(.68f, .48f, .52f), new(.5f, .2f, .84f)), (x, i) => { if (i % 5 == 3) { x.Ball(Vector3.One * .2f, new(.1f, 0, 0), bomb, default, 16).Cyl(.035f, .04f, .05f, new(.12f, .1f, 0), brass, new(0, 0, -10), 10); Bend(x, rope, .011f, .009f, 6, new(.125f, .12f, 0), new(.15f, .18f, .02f), new(.2f, .2f, .05f)); } else if (i % 5 == 0) x.Ball(new(.05f, .055f, .055f), new(.03f, 0, 0), brass, default, 10); });
        foreach (int k in new[] { 1, -1 }) { sheets.Add(Sleeve(coat, .27f, .22f, k, new(-.05f, 1.3f, k * .74f), new(.02f, .85f, k * 1.06f), new(.15f, .4f, k * 1.12f), new(.4f, -.2f, k * 1.05f))); s.Spin([new(.3f, 0), new(.33f, .02f), .. Smooth(8, new(.33f, .06f), new(.27f, .2f), new(.0f, .28f))], new(-.05f, 1.26f, k * .84f), Shade(leather, .8f), new(k * 26, 0, 0), 22); }
    }

    // ---- Vane: a tall black hood, a long beak, and one lamp for an eye

    static void Vane(Sculpt s, Random r, List<Sheet> sheets)
    {
        P cloth = new(C("14161a"), .9f, 0, 0, .1f), hide = new(C("23262b"), .5f, .2f, 0, .35f), trim = new(C("8b929b"), .32f, .92f, 0, .3f), brass = new(C("75603a"), .34f, .92f, 0, .4f), glove = new(C("1b1c20"), .5f, 0, 0, .35f); float R() => (float)r.NextDouble();
        // A narrow robe, and a cape that hides the arms.
        Vector3[] robe = [new(.3f, 1.74f, 0), new(.46f, 1.5f, 0), new(.58f, 1.2f, 0), new(.62f, .8f, 0), new(.66f, .2f, 0), new(.7f, -.6f, 0)], cape = [new(.32f, 1.72f, 0), new(.52f, 1.54f, 0), new(.72f, 1.2f, 0), new(.8f, .8f, 0), new(.84f, .3f, 0), new(.88f, -.5f, 0)];
        sheets.Add(Cloth(200, 50, cloth, (u, v) => { float a = (u - .5f) * MathF.Tau; var q = Along(robe, v); float w = q.X + (.01f + .05f * v) * (Pleat(a * 11 + 1.3f * MathF.Sin(a * 2.1f + v * 2)) - .45f); return new(MathF.Cos(a) * w * .92f - .04f, q.Y, MathF.Sin(a) * w * 1.2f); }));
        sheets.Add(Cloth(230, 60, cloth, (u, v) => { float a = (30 + u * 300) * MathF.PI / 180; var q = Along(cape, v); float w = q.X + (.015f + .08f * v) * (Pleat(a * 9 + 1.5f * MathF.Sin(a * 2.3f) + .7f * MathF.Sin(v * 4 + a * 3)) - .4f); return new(MathF.Cos(a) * w * .95f - .06f, q.Y, MathF.Sin(a) * w * 1.26f); }, null, true));
        // The hood: one pointed arch behind the other, from the edge round the face to the back of the neck.
        Vector3[] arch = [new(.12f, 1.1f, .2f), new(.2f, 1.18f, .25f), new(.18f, 1.24f, .275f), new(.08f, 1.33f, .295f), new(-.06f, 1.4f, .3f), new(-.2f, 1.3f, .28f), new(-.33f, 1.0f, .22f), new(-.4f, .55f, .1f), new(-.41f, .1f, .01f)];
        Vector3 Hood(float u, float v)
        {
            float side = u * 2 - 1, t = MathF.Abs(side); var q = Along(arch, v); float fold = .05f * Ease(.14f, .34f, v) * Ease(.08f, .5f, t) * (Pleat(v * 30 + 1.8f * MathF.Sin(t * 3.1f + 1) + .8f * side) - .5f) + .03f * Ease(.62f, .85f, t) * Ease(.1f, .2f, v) * (Pleat(t * 44 + 2.4f * MathF.Sin(v * 5 + side)) - .5f), wide = q.Z * (1 - MathF.Pow(1 - t, 2.0f)) * (1 + .3f * Ease(.62f, 1, t)) + fold;
            return new(q.X + .1f * MathF.Pow(1 - t, 3) - .1f * Ease(.55f, 1, t) * (1 - v), 1.64f + q.Y * (1 - MathF.Pow(t, 1.2f)) + .012f * MathF.Sin(v * 20 + t * 4), MathF.Sign(side) * wide);
        }
        sheets.Add(Cloth(170, 110, cloth, Hood, (u, v) => v < .1f ? .5f : 1, true)); Bend(s, new(C("3c424b"), .5f, .4f), .012f, .012f, 6, Enumerable.Range(0, 41).Select(i => Hood(i / 40f, .125f)).ToArray()); s.Ball(new(.5f, .95f, .44f), new(-.06f, 2.12f, 0), new(C("040506"), 1), default, 18);
        sheets.Add(Cloth(170, 60, cloth, (u, v) => { float a = (u - .5f) * MathF.Tau, front = .5f + .5f * MathF.Cos(a), w = .3f + .2f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Min(1, .1f + v * .85f)), .7f) + .05f * Ease(0, .1f, v) * (Pleat(v * 15 + 2.1f * MathF.Sin(a + 1.3f) + 1.1f * MathF.Sin(a * 2 + .6f)) - .45f); return new(MathF.Cos(a) * w * .95f - .06f, 1.9f - .3f * v - .06f * front + .025f * MathF.Sin(a * 2 + 1), MathF.Sin(a) * w * 1.05f); }));
        // The mask: a face plate that runs out into a beak, worn bright along the ridge, with a steel tip.
        s.Ball(new(.44f, .74f, .4f), new(.02f, 2.2f, 0), hide, default, 28); Vector3[] beak = [new(.02f, 2.22f, 0), new(.36f, 2.21f, 0), new(.68f, 2.13f, 0), new(.96f, 1.98f, 0), new(1.16f, 1.78f, 0), new(1.25f, 1.57f, 0)];
        Vector3 Beak(float u, float v) { var q = Along(beak, u); var d = (Along(beak, u + .02f) - Along(beak, u - .02f)).Normalized(); var up = new Vector3(-d.Y, d.X, 0); float a = v * MathF.Tau - MathF.PI / 2, sn = MathF.Sin(a), cs = MathF.Cos(a), slim = MathF.Pow(MathF.Max(0, 1 - u), .8f), seam = 1 - .13f * Bell(sn + .36f, .07f) * Ease(1, .8f, u); return q + up * sn * (.008f + .172f * slim) * seam + Vector3.Back * MathF.Sign(cs) * MathF.Pow(MathF.Abs(cs), sn > 0 ? 1.45f : 1) * (.007f + .13f * slim) * seam; }
        sheets.Add(Coat(Cloth(130, 84, hide, Beak), hide, (v, n) => { float w = Ease(.55f, .78f, Blotch(v, .09f)) * .25f + Ease(.72f, .98f, n.Y) * .4f, tip = Ease(1.09f, 1.12f, v.X); return new(Mix(Mix(hide.C, C("7b828b"), w), trim.C, tip), Mathf.Lerp(.5f, .3f, tip), Mathf.Lerp(.2f, .9f, tip)); })); for (int i = 0; i < 17; i++) { float u = .14f + i * .042f; foreach (int k in new[] { 1, -1 }) In(s, Seat(Beak, u, .25f + k * .04f, Along(beak, u)), x => x.Ball(new(.012f, .014f, .014f), default, trim, default, 6)); }
        foreach (float v in new[] { .1f, .4f }) for (int i = 0; i < 2; i++) In(s, Seat(Beak, .5f + i * .07f, v, Along(beak, .5f)), x => { x.At *= Turn(default, v < .2f ? 50 : -50); x.Box(new(.012f, .018f, .075f), default, Cut, default, .004f); });
        // The lens, on a short tube: a small light a long way back in dark glass.
        var eye = new Transform3D(new Basis(Vector3.Up, .66f), new Vector3(.25f, 2.3f, -.15f)); In(s, eye, x =>
        {
            x.Spin([new(.2f, -.12f), new(.205f, 0), new(.222f, .01f), new(.222f, .05f), new(.2f, .06f), new(.195f, .1f), new(.208f, .11f), new(.208f, .15f), new(.19f, .165f), new(.166f, .16f), new(.16f, .1f)], default, DarkIron, new(0, 0, -90), 44, false, 8); for (int i = 0; i < 24; i++) { float a = i * MathF.Tau / 24; x.Box(new(.036f, .012f, .02f), new(.03f, MathF.Sin(a) * .224f, MathF.Cos(a) * .224f), trim, new(-a * 57.3f, 0, 0), .003f); }
            x.Spin([new(.166f, .158f), new(.174f, .17f), new(.182f, .166f)], default, trim, new(0, 0, -90), 44);
        });
        var back = eye.AffineInverse(); var glass = new P(C("dfe9f2"), .15f); sheets.Add(Coat(Cloth(34, 72, glass, (u, v) => eye * new Vector3(.1f + .045f * (1 - u * u), MathF.Sin(v * MathF.Tau) * u * .163f, MathF.Cos(v * MathF.Tau) * u * .163f)), glass, (v, n) =>
        {
            var q = back * v / .163f; float d = new Vector2(q.Y, q.Z).Length(), core = Bell(d, .34f), halo = Bell(d, .72f), ring = Bell(d - .8f, .035f) * .5f, spot = Ease(.13f, .06f, new Vector2(q.Y - .52f, q.Z - .42f).Length());
            return new(Mix(Mix(Mix(C("0c1116"), C("7f9bb0"), halo * .9f + ring), C("f2f9ff"), core), Colors.White, spot * .8f), .12f, 0, MathF.Min(.95f, .1f + halo * .3f + core * .6f + spot * .3f));
        }));
        // The ruff: crow feathers, row over row down the shoulders, and standing up behind the hood.
        var ruff = new Plumage(); for (int row = 0; row < 7; row++) { int n = 58 - row * 4; for (int i = 0; i < n; i++)
        {
            float b = (i + (row % 2) * .5f + (R() - .5f) * .6f) * MathF.Tau / n, lie = Ease(.12f, .5f, .5f + .5f * MathF.Cos(b)), first = .36f - row * .052f, l = Vary(r, .2f), slant = (R() - .5f) * .22f; var o = new Vector3(MathF.Cos(b), 0, MathF.Sin(b)); float e = .3f + row * .1f + (R() - .5f) * .3f; var from = new Vector3(-.08f, 1.5f + row * .04f, 0) + o * (.42f - row * .03f); var d = o * MathF.Cos(e) + Vector3.Up * MathF.Sin(e);
            var line = new Vector3[12]; for (int j = 0; j < 12; j++) { float t = j / 11f, a = b + slant * t; var q = Along(cape, first + .27f * l * t); float w = q.X + .035f + row * .006f + .075f * t * t * (.4f + R() * .1f + l * .5f); var flat = new Vector3(MathF.Cos(a) * w * .95f - .06f, q.Y + .02f * t, MathF.Sin(a) * w * 1.26f); line[j] = (from + d * .6f * l * t + (o * .08f - Vector3.Up * .2f) * t * t).Lerp(flat, lie); }
            float tone = .7f + R() * .6f; var roll = (o * (.4f + lie) + new Vector3(.4f, .45f, -.34f) + new Vector3(R() - .5f, R() - .5f, R() - .5f) * .6f).Normalized(); ruff.Add(r, Shade(new(C("090b0e")), tone).C, Shade(new(R() < .2f ? C("2b333e") : C("181c22")), tone).C, .046f + .014f * R(), roll, line);
        } }
        sheets.Add(ruff.Done(.5f));
        // A long hand round a folded spyglass, held up from below.
        var tube = new Transform3D(new Basis(Vector3.Up, .6f) * new Basis(Vector3.Right, 1.05f), new(.92f, 1.13f, -.36f)); In(s, tube, x => { x.Cyl(.1f, .1f, .36f, default, DarkIron, default, 24).Spin([new(.1f, .16f), new(.118f, .165f), new(.118f, .235f), new(.1f, .245f), new(.085f, .24f)], default, brass, default, 26, false, 2).Spin([new(.085f, -.18f), new(.112f, -.185f), new(.112f, -.22f), new(.09f, -.23f)], default, brass, default, 26, false, 2).Cyl(.082f, .082f, .09f, new(0, -.25f, 0), brass, default, 22).Cyl(.064f, .064f, .09f, new(0, -.32f, 0), Shade(brass, .8f), default, 20).Cyl(.074f, .074f, .03f, new(0, -.37f, 0), brass, default, 20); });
        Vector3 T(float along, float under, float toward) => tube * new Vector3(toward, along, under); for (int i = 0; i < 4; i++) { float at = .11f - i * .062f, to = at + .012f * (i - 1.5f); Bend(s, Shade(glove, Vary(r, .12f)), .034f, .021f, 9, Curve(8, T(at * .8f, .2f, -.02f), T(at, .15f, .07f), T(to, .06f, .128f), T(to, -.035f, .128f), T(to - .004f, -.095f, .085f))); s.Bar(T(to, -.06f, .12f), T(to - .006f, -.13f, .05f), .024f, .004f, trim, 9); }
        s.Ball(new(.2f, .24f, .17f), T(.01f, .22f, -.03f), glove, new(20, 34, 30), 16); sheets.Add(Sleeve(cloth, .2f, .12f, 1, new(.1f, .8f, -.95f), new(.3f, .55f, -.85f), new(.62f, .72f, -.6f), T(0, .28f, -.04f)));
        s.Bar(T(-.02f, .25f, -.035f), T(-.03f, .33f, -.045f), .105f, .115f, trim, 16);
    }
}
