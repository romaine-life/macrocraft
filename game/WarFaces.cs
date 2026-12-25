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

    // ---- Burr: a head like an anvil sunk into a collar of iron, bars over the eyes, and shoulders you could shelter behind

    static void Burr(Sculpt s, Random r, List<Sheet> sheets)
    {
        P iron = new(C("474c53"), .44f, .72f, 0, .35f), dark = new(C("26292d"), .55f, .6f, 0, .4f), worn = new(C("9a9fa3"), .32f, .9f, 0, .25f), eye = new(C("a9cdea"), .3f, 0, .85f, .1f), rust = new(C("543022"), .92f, .1f, 0, .2f);
        // Old iron: rust that has run down from the edges, and soot over it.
        Sheet Old(Sheet c, P p, float much, float soot = .5f) => Coat(c, p, (v, n) =>
        {
            float a = Blotch(v, .34f), b = Blotch(new(v.X, v.Y * .3f, v.Z), .08f), red = Ease(.62f - much * .14f, .82f - much * .14f, a * .55f + b * .45f), black = Ease(.46f, .72f, Blotch(v + Vector3.One * 5, .45f)) * soot;
            var q = Mix(p.C, Mix(C("3d2216"), C("7a4a2e"), (b - .3f) * 1.9f), red * .8f); return new(new(q.R * (1 - black * .7f), q.G * (1 - black * .7f), q.B * (1 - black * .7f)), Mathf.Lerp(p.Rough, .93f, MathF.Max(red, black * .6f)), p.Metal * (1 - red * .9f));
        });
        void Rivet(Transform3D at, float size) => In(s, at, x => x.Ball(new(size * 1.1f, size * 1.7f, size * 1.7f), default, r.NextDouble() < .3 ? rust : Shade(worn, Vary(r, .2f)), default, 10));
        // The helm: a flat slab for a crown, a waist, a slot with bars, and a face plate with a keel.
        var head = new Vector3(.03f, 1.86f, 0); Vector3 Helm(float a, float w, float y, float keel = .13f) { float q = Squared(a, 3.2f) * w; return head + new Vector3(MathF.Cos(a) * q * .84f + keel * MathF.Max(0, 1 - MathF.Abs(a) / 1.05f), y, MathF.Sin(a) * q); }
        Vector2[] low = [new(.62f, -.1f), new(.645f, .02f), new(.65f, .05f), new(.645f, .08f), new(.6f, .105f), new(.575f, .18f), new(.565f, .27f), new(.57f, .3f), new(.555f, .325f), new(.47f, .33f)], high = [new(.47f, .565f), new(.565f, .565f), new(.585f, .58f), new(.58f, .62f), new(.595f, .655f), new(.62f, .67f), new(.715f, .675f), new(.74f, .69f), new(.745f, .72f), new(.745f, .8f), new(.735f, .825f), new(.7f, .845f), new(.5f, .86f), new(.25f, .865f), new(.001f, .865f)];
        sheets.Add(Old(Cloth(180, 54, iron, (u, v) => { var q = Step(low, v); return Helm((u - .5f) * MathF.Tau, q.X, q.Y); }), iron, .5f, .8f)); sheets.Add(Old(Cloth(180, 70, iron, (u, v) => { var q = Step(high, v); return Helm((u - .5f) * MathF.Tau, q.X, q.Y, .13f - .07f * Ease(.6f, .68f, q.Y)); }), iron, .75f, .3f));
        sheets.Add(Old(Cloth(90, 8, iron, (u, v) => Helm(1.02f + u * (MathF.Tau - 2.04f), .562f, .3f + v * .29f)), iron, .5f, .8f)); sheets.Add(Cloth(90, 6, Cut, (u, v) => Helm((u - .5f) * MathF.Tau, .475f, .26f + v * .36f, .1f)));
        foreach (int k in new[] { 1, -1 }) s.Ball(new(.05f, .04f, .1f), head + new Vector3(.475f, .455f, k * .16f), eye, new(k * -14, 0, 0), 12);
        for (int i = -2; i <= 2; i++) { float a = i * .33f; var from = Helm(a, .535f, .29f); var to = Helm(a, .535f, .61f); if (i == -1) Bend(s, Shade(worn, .8f), .046f, .046f, 12, Curve(6, from, from.Lerp(to, .55f) + new Vector3(-.035f, 0, .035f), to)); else s.Bar(from, to, i == 0 ? .06f : .047f, i == 0 ? .06f : .047f, Shade(worn, .85f * Vary(r, .12f)), 12); }
        Vector3 Low(float a, float y) => Helm(a, .583f, y); Vector3 Slab(float a, float y) => Helm(a, .745f, y, .06f);
        for (int i = 0; i < 26; i++) Rivet(Seat(Slab, (i + .5f) * MathF.Tau / 26, .76f, head), .034f); for (int i = -5; i <= 5; i++) Rivet(Seat((a, y) => Helm(a, .65f, y), i * .24f, .05f, head), .022f);
        foreach (int k in new[] { 1, -1 }) for (int i = 0; i < 4; i++) In(s, Seat(Low, k * (.3f + i * .15f), .195f, head), x => x.Box(new(.03f, .13f - i * .012f, .034f), default, Cut, default, .008f).Box(new(.012f, .15f - i * .012f, .054f), new(.004f, 0, 0), Shade(worn, .6f), default, .004f));
        In(s, Seat(Slab, -.55f, .75f, head), x => Gouge(x, .19f)); In(s, Seat(Slab, .42f, .74f, head), x => { x.At *= Turn(default, 35); Gouge(x, .14f); }); In(s, Seat(Low, -.62f, .2f, head), x => { x.At *= Turn(new(.01f, 0, -.05f), 50); Gouge(x, .2f); });
        // The collar: there is no neck to be seen.
        Vector2[] wall = [new(1.06f, 1.1f), new(1.0f, 1.3f), new(.93f, 1.5f), new(.9f, 1.62f), new(.89f, 1.7f), new(.915f, 1.725f), new(.94f, 1.76f), new(.945f, 1.82f), new(.925f, 1.87f), new(.88f, 1.89f), new(.83f, 1.875f), new(.8f, 1.82f), new(.78f, 1.6f)]; Vector3 Collar(float a, float w, float y) { float q = Squared(a, 2.7f) * w; return new(MathF.Cos(a) * q * .82f + .1f * MathF.Max(0, 1 - MathF.Abs(a) / 1.1f), y, MathF.Sin(a) * q); }
        sheets.Add(Old(Cloth(170, 60, dark, (u, v) => { var q = Step(wall, v); return Collar((u - .5f) * MathF.Tau, q.X, q.Y); }), dark, .7f)); for (int i = -6; i <= 6; i++) Rivet(Seat((a, y) => Collar(a, .9f, y), i * .2f, 1.62f, new(0, 1.62f, 0)), .042f);
        // Shoulders, three plates deep.
        foreach (int k in new[] { 1, -1 })
        {
            var tilt = Turn(new(-.04f, 1.5f, k * 1.36f), k * 13); Vector3 Pad(float a, float e, float grow, float drop) { var d = new Vector3(MathF.Cos(e) * MathF.Cos(a), MathF.Sin(e), MathF.Cos(e) * MathF.Sin(a)); float n = 2.7f, q = MathF.Pow(MathF.Pow(MathF.Abs(d.X), n) + MathF.Pow(MathF.Abs(d.Y), n) + MathF.Pow(MathF.Abs(d.Z), n), -1 / n); return tilt * (d * q * new Vector3(.66f + grow, .54f, .6f + grow) - new Vector3(0, drop, 0)); }
            for (int i = 2; i >= 0; i--) { int row = i; var p = i == 1 ? dark : iron; sheets.Add(Old(Cloth(130, i == 0 ? 60 : 26, p, (u, v) => { float e = Mathf.Lerp(row == 0 ? 1.55f : .55f, -.06f, MathF.Min(1, v / .86f)), lip = Ease(.8f, .88f, v) * (1 - Ease(.94f, 1, v)) * .045f; return Pad(u * MathF.Tau, e, lip - row * .045f - (v > .97f ? .03f : 0), row * .2f); }), p, i == 0 ? .8f : 1.05f, .5f)); }
            for (int i = 0; i < 18; i++) Rivet(Seat((a, e) => Pad(a, e, .0f, 0), i * MathF.Tau / 18, .13f, tilt.Origin), .055f); foreach (var (a, e, l, t) in new[] { (.5f, .7f, .3f, 30f), (.25f, .75f, .2f, 22f), (-.5f, .5f, .24f, -35f) }) In(s, Seat((x, y) => Pad(x, y, 0, 0), k * a, e, tilt.Origin), x => { x.At *= Turn(default, t); Gouge(x, l); });
            s.Bar(new(.0f, 1.2f, k * 1.52f), new(.1f, -.5f, k * 1.6f), .32f, .28f, dark, 18); for (int i = 0; i < 3; i++) s.Bar(new(.03f, .8f - i * .28f, k * 1.55f), new(.04f, .7f - i * .28f, k * 1.555f), .35f, .35f, i % 2 == 0 ? iron : rust, 20);
        }
        // Chest: one thick plate, and a chain across it.
        Vector2[] trunk = [new(1.0f, -.6f), new(1.06f, .2f), new(1.1f, .22f), new(1.1f, .3f), new(1.07f, .33f), new(1.12f, .8f), new(1.06f, 1.15f), new(.92f, 1.4f)]; Vector3 Chest(float a, float w, float y) { float q = Squared(a, 2.4f) * w; return new(MathF.Cos(a) * q * .74f + .06f * MathF.Max(0, 1 - MathF.Abs(a) / 1.0f), y, MathF.Sin(a) * q); }
        sheets.Add(Old(Cloth(170, 70, iron, (u, v) => { var q = Step(trunk, v); return Chest((u - .5f) * MathF.Tau, q.X, q.Y); }), iron, .8f)); var chain = Curve(17, Chest(.95f, 1.16f, 1.2f), Chest(.45f, 1.17f, .82f), Chest(0, 1.18f, .7f), Chest(-.45f, 1.17f, .82f), Chest(-.95f, 1.16f, 1.2f));
        for (int i = 1; i < chain.Length; i++) { var d = (chain[i] - chain[i - 1]).Normalized(); var o = Vector3.Right; var side = d.Cross(o).Normalized(); if (i % 2 == 0) side = (side + o).Normalized(); else side = (side - o * .8f).Normalized(); var mid = (chain[i] + chain[i - 1]) / 2 + new Vector3(.05f, 0, 0); float l = .1f; var ring = Enumerable.Range(0, 13).Select(j => { float a = j * MathF.Tau / 12; return mid + d * MathF.Cos(a) * l + side * MathF.Sin(a) * .062f; }).ToArray(); Bend(s, Shade(i % 3 == 0 ? rust : dark, 1.2f * Vary(r, .2f)), .024f, .024f, 7, ring); }
    }

    // ---- Tarn: two round dark glasses between a frozen fur collar and a fur cap, and a rifle taller than they are

    static void Tarn(Sculpt s, Random r, List<Sheet> sheets)
    {
        P coat = new(C("2a3a43"), .85f, 0, 0, .15f), scarf = new(C("5f7f8a"), .95f, 0, 0, .1f), steel = new(C("8d989d"), .3f, .92f, 0, .3f), cup = new(C("1a1f22"), .6f, .2f, 0, .3f), glass = new(C("0b1418"), .1f, .3f), skin = new(C("77604f"), .6f, 0, 0, .1f), ice = new(C("dff3f8"), .25f, 0, .12f, .1f), wood = new(C("3a2b20"), .6f, 0, 0, .25f), wrap = new(C("9aa8a8"), .95f, 0, 0, .1f);
        Color root = C("2c3236"), mid = C("6f7f86"), white = C("dbe9ee"); float R() => (float)r.NextDouble();
        // Snow lies on whatever faces up.
        Sheet Snowed(Sheet c, P p, float much) => Coat(c, p, (v, n) => { float w = Ease(.62f - much * .3f, .95f - much * .3f, n.Y * .7f + Blotch(v, .16f) * .55f); return new(Mix(p.C, white, w * .85f), .95f, 0); });
        // A long coat.
        Vector3[] robe = [new(.86f, -.6f, 0), new(.74f, .3f, 0), new(.7f, .9f, 0), new(.6f, 1.3f, 0), new(.4f, 1.6f, 0)]; sheets.Add(Snowed(Cloth(200, 60, coat, (u, v) => { float a = (u - .5f) * MathF.Tau; var q = Along(robe, v); float w = q.X + .05f * (1 - v * .6f) * (Pleat(a * 9 + 1.6f * MathF.Sin(a * 2 + v * 3)) - .5f); return new(MathF.Cos(a) * w - .05f, q.Y, MathF.Sin(a) * w * 1.36f); }), coat, .5f));
        foreach (int k in new[] { 1, -1 }) sheets.Add(Snowed(Sleeve(coat, .3f, .25f, k, new(-.05f, 1.28f, k * .78f), new(.0f, .8f, k * 1.12f), new(.1f, .3f, k * 1.2f), new(.3f, -.3f, k * 1.1f)), coat, .6f));
        // The fur collar: low in front, standing up behind the head.
        Vector3 Ring(float b) => new(-.05f + .47f * MathF.Cos(b), 1.72f - .23f * MathF.Cos(b), .62f * MathF.Sin(b)); Vector3 Out(float b) => new Vector3(MathF.Cos(b) / .47f, 0, MathF.Sin(b) / .62f).Normalized();
        sheets.Add(Cloth(90, 30, new P(root, .95f), (u, v) => { float b = u * MathF.Tau - MathF.PI, t = v * MathF.Tau; return Ring(b) + (Out(b) * MathF.Cos(t) + Vector3.Up * MathF.Sin(t)) * .17f; })); var fur = new Fur();
        for (int i = 0; i < 4200; i++)
        {
            float b = R() * MathF.Tau, t = -1.15f + R() * 3.1f; var o = Out(b) * MathF.Cos(t) + Vector3.Up * MathF.Sin(t); var along = Ring(b + .05f) - Ring(b - .05f); var from = Ring(b) + o * .15f; float l = (.17f + .16f * R()) * (1 + .25f * MathF.Max(0, -MathF.Cos(b))); var lean = along.Normalized() * (R() - .5f) * .6f + Vector3.Down * .25f; var d = (o + Out(b) * .35f + lean).Normalized();
            fur.Add(Mix(root, mid, R() * .3f), Mix(mid, white, .2f + R() * .95f), .0105f, o, from, from + (o * .7f + d * .3f) * l * .5f, from + d * l - new Vector3(0, .18f * l, 0));
        }
        // The head: a fur cap with the front turned up.
        var head = new Vector3(.06f, 2.08f, 0); s.Ball(new(.5f, .66f, .48f), head, skin, default, 20).Ball(new(.72f, .66f, .7f), head + new Vector3(-.07f, .17f, 0), new(root, .95f), default, 18); var cap = head + new Vector3(-.06f, .2f, 0); var half = new Vector3(.37f, .35f, .37f);
        for (int i = 0; i < 2600; i++)
        {
            var d = new Vector3(R() * 2 - 1, R() * 1.35f - .35f, R() * 2 - 1); if (d.LengthSquared() is > 1 or < .05f) { i--; continue; } d = d.Normalized(); if (d.X > .55f && d.Y < .62f) continue; var n = (d / half).Normalized(); var from = cap + d * half * .93f; var flow = new Vector3(-.75f, -.55f, d.Z * .35f + (R() - .5f) * .7f); flow = (flow - n * flow.Dot(n)).Normalized(); float l = .1f + .07f * R(), frost = MathF.Max(0, d.Y) * .75f;
            fur.Add(Mix(root, mid, R() * .35f), Mix(mid, white, frost * R() * 1.5f), .0095f, n, from, from + (n * .75f + flow * .6f) * l * .55f, from + (n * .55f + flow) * l);
        }
        for (int i = 0; i < 1500; i++) { float a = (R() * 2 - 1) * 1.12f, y = R(), belly = MathF.Sin(MathF.PI * MathF.Min(1, y + .12f)) * .05f; var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var from = head + new Vector3(-.04f, .27f + y * .2f, 0) + o * (.36f + belly); var n = (o + Vector3.Up * (y - .35f) * .9f).Normalized(); float l = .08f + .06f * R(); var up = Vector3.Up * (.35f + y) + new Vector3(-MathF.Sin(a), 0, MathF.Cos(a)) * (R() - .5f) * .8f; fur.Add(Mix(root, mid, .3f + R() * .4f), Mix(mid, white, .15f + R()), .01f, n, from, from + (n * .8f + up * .4f) * l * .55f, from + (n * .6f + up) * l); }
        sheets.Add(Cloth(50, 12, new P(root, .95f), (u, v) => { float a = (u * 2 - 1) * 1.15f; return head + new Vector3(-.04f + MathF.Cos(a) * (.36f + MathF.Sin(MathF.PI * v) * .04f), .26f + v * .22f, MathF.Sin(a) * (.36f + MathF.Sin(MathF.PI * v) * .04f)); }, null, true));
        foreach (int k in new[] { 1, -1 }) for (int i = 0; i < 650; i++) { float a = k * (1.05f + R() * .95f), y = .3f - R() * .55f; var o = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); var from = head + new Vector3(-.04f, y, 0) + o * (.31f + .035f * MathF.Sin((.3f - y) * 5)); float l = .11f + .07f * R(); fur.Add(Mix(root, mid, .1f + R() * .3f), Mix(mid, white, R() * .9f), .0095f, o, from, from + (o * .7f + Vector3.Down * .4f) * l * .6f, from + (o * .55f + Vector3.Down * .8f + new Vector3(R() - .5f, 0, R() - .5f) * .5f) * l); }
        sheets.Add(fur.Done());
        // The scarf, tight over nose and mouth, then twice round the neck.
        float Breath(Vector3 v) => Bell(v.Z, .13f) * Bell(v.Y - head.Y + .17f, .09f) * Ease(.2f, .3f, v.X);
        sheets.Add(Coat(Cloth(190, 90, scarf, (u, v) =>
        {
            float a = (u - .5f) * MathF.Tau, c = MathF.Cos(a), y = head.Y + .02f + .035f * c - v * .5f, w = .275f + .045f * MathF.Sin(MathF.PI * MathF.Min(1, v * 1.1f)) + .05f * v + .055f * Bell(a, .22f) * Bell(v - .08f, .13f) + .03f * Bell(a, .5f) * Bell(v - .38f, .2f); w += .045f * Ease(0, .07f, v) * (Pleat(v * 15 + 1.7f * MathF.Sin(a * 1.1f + .8f) + 1.1f * MathF.Cos(a * 2.2f)) - .5f);
            return new(head.X - .02f + c * w * 1.02f, y, MathF.Sin(a) * w);
        }), scarf, (v, n) => { float f = Breath(v) * Ease(.3f, .6f, Blotch(v, .05f)); return new(Mix(scarf.C, C("f0f8fa"), f), Mathf.Lerp(.95f, .4f, f), 0); }));
        sheets.Add(Coat(Cloth(200, 80, scarf, (u, v) => { float a = (u - .5f) * MathF.Tau, w = .33f + .17f * MathF.Pow(MathF.Sin(MathF.PI * MathF.Min(1, .08f + v * .92f)), .6f) + .05f * Ease(0, .08f, v) * (1 - Ease(.94f, 1, v)) * (Pleat(v * 17 + 2.3f * MathF.Sin(a + 1.9f) + 1.2f * MathF.Sin(a * 2 + .4f)) - .45f); return new(MathF.Cos(a) * w + .04f, 1.84f - .42f * v - .07f * MathF.Cos(a) - .05f * MathF.Sin(a), MathF.Sin(a) * w * 1.04f); }), scarf, (v, n) => { float f = Ease(.6f, .9f, n.Y * .55f + Blotch(v, .1f) * .6f); return new(Mix(Shade(scarf, .82f).C, C("eef7fa"), f * .8f), .95f, 0); }));
        Vector3[] tail = [new(.42f, 1.5f, .2f), new(.6f, 1.3f, .24f), new(.74f, 1.02f, .27f), new(.78f, .62f, .24f), new(.8f, .2f, .2f)]; sheets.Add(Cloth(80, 36, scarf, (u, v) => { var q = Along(tail, u); float o = v - .5f, wide = .24f + .1f * u; return q + new Vector3(.03f * (Pleat(v * 17 + u * 3) - .5f), 0, o * wide); }, (u, v) => .86f, true));
        // The goggles. The light in them is painted on, the way glass is done on a miniature.
        foreach (int k in new[] { 1, -1 })
        {
            var at = Turn(head + new Vector3(.27f, .115f, k * .172f), 0, -k * 12, 4); In(s, at, x =>
            {
                x.Spin([new(.15f, -.16f), new(.168f, -.03f), new(.172f, .0f)], default, cup, new(0, 0, -90), 32).Spin([new(.172f, 0), new(.182f, .01f), new(.182f, .05f), new(.17f, .068f), new(.142f, .07f), new(.132f, .04f)], default, steel, new(0, 0, -90), 36, false, 3); for (int i = 0; i < 8; i++) { float a = (i + .5f) * MathF.Tau / 8; x.Ball(Vector3.One * .022f, new(.07f, MathF.Sin(a) * .157f, MathF.Cos(a) * .157f), cup, default, 6); }
            });
            var back = at.AffineInverse(); sheets.Add(Coat(Cloth(22, 56, glass, (u, v) => at * new Vector3(.04f + .035f * (1 - u * u), MathF.Sin(v * MathF.Tau) * u * .136f, MathF.Cos(v * MathF.Tau) * u * .136f)), glass, (v, n) =>
            {
                var q = back * v / .136f; float d = new Vector2(q.Y, q.Z).Length(), low = Ease(.25f, 1, d) * Ease(-.1f, .95f, -q.Y * .8f - q.Z * .45f), spot = Ease(.2f, .1f, new Vector2((q.Y - .42f) * .8f, q.Z - .36f).Length()), streak = Ease(.075f, .04f, MathF.Abs(q.Y * .75f + q.Z * .66f - .22f)) * Ease(.85f, .6f, d) * .22f;
                return new(Mix(Mix(C("081014"), C("5fb6c8"), low * .85f + streak), C("f4fdff"), spot), .12f, .2f, MathF.Max(low * .35f, spot * .8f));
            }));
        }
        s.Bar(head + new Vector3(.33f, .13f, -.05f), head + new Vector3(.33f, .13f, .05f), .028f, .028f, steel, 10); foreach (int k in new[] { 1, -1 }) Bend(s, cup, .04f, .04f, 8, Curve(8, head + new Vector3(.27f, .12f, k * .31f), head + new Vector3(.1f, .13f, k * .385f), head + new Vector3(-.12f, .14f, k * .4f), head + new Vector3(-.34f, .16f, k * .26f)));
        // The rifle, slung across the back, its barrel wrapped against the shine.
        var stock = new Vector3(-.5f, .6f, -.62f); var muzzle = new Vector3(-.34f, 3.3f, -1.12f); Vector3 On_(float t) => stock.Lerp(muzzle, t); s.Bar(On_(-.1f), On_(.42f), .1f, .075f, wood, 12).Bar(On_(.3f), On_(.95f), .046f, .038f, DarkIron, 10).Bar(On_(.94f), On_(1.0f), .062f, .062f, steel, 12).Bar(On_(.955f), On_(.96f), .066f, .066f, Cut, 12);
        for (int i = 0; i < 15; i++) { float t = .5f + i * .0165f; s.Bar(On_(t), On_(t + .014f) + new Vector3(0, 0, .004f), .06f * Vary(r, .06f), .056f, Shade(wrap, Vary(r, .16f)), 10); } for (int i = 0; i < 5; i++) { float t = .8f + i * .012f; s.Bar(On_(t), On_(t + .01f), .054f, .05f, Shade(wrap, Vary(r, .16f)), 10); }
        var off = new Vector3(.1f, .02f, .05f); s.Bar(On_(.36f) + off, On_(.56f) + off, .058f, .058f, cup, 14).Bar(On_(.55f) + off, On_(.59f) + off, .064f, .078f, steel, 16).Bar(On_(.4f), On_(.4f) + off, .03f, .03f, steel, 8).Bar(On_(.52f), On_(.52f) + off, .03f, .03f, steel, 8);
        Belt(s, r, Strap, .15f, Curve(24, new(.3f, 1.42f, -.62f), new(.6f, 1.1f, -.34f), new(.74f, .8f, .05f), new(.66f, .4f, .55f), new(.45f, .15f, .86f)), (x, i) => { if (i % 4 == 1) x.Box(new(.09f, .17f, .13f), new(.04f, 0, 0), Shade(Hide, 1.3f), default, .02f).Ball(new(.03f, .035f, .035f), new(.09f, -.03f, 0), steel, default, 8); });
        for (int i = 0; i < 9; i++) { float t = .52f + i * .03f; var at = On_(t) + new Vector3(.03f, 0, .05f); s.Bar(at, at + new Vector3(.005f, -.07f - .08f * R(), .01f), .014f, .001f, ice, 6); }
    }

    // ---- Wick: a grin with a lit fuse in it, a brass visor pushed up out of the way, and more powder than is wise

    static void Wick(Sculpt s, Random r, List<Sheet> sheets)
    {
        P skin = new(C("b98d70"), .62f, 0, 0, .1f), leather = new(C("4a3020"), .6f, 0, 0, .3f), coat = new(C("2f2119"), .8f, 0, 0, .2f), brass = new(C("b0823a"), .3f, .92f, 0, .4f), tooth = new(C("cfc4a3"), .4f, 0, 0, .15f), rope = new(C("8d7a55"), .9f, 0, 0, .2f), spark = new(C("fff0b0"), .3f, 0, 1, 0), flame = new(C("ffb02e"), .3f, 0, 1, 0), kerchief = new(C("7a3a1a"), .92f, 0, 0, .15f), wood = new(C("6b4a2c"), .78f, 0, 0, .25f), bomb = new(C("26272a"), .45f, .6f, 0, .35f);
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
            Bend(s, Shade(skin, .5f), .017f, .013f, 8, Curve(6, eye + new Vector3(.035f, .002f, k * -.052f), eye + new Vector3(.052f, .02f, 0), eye + new Vector3(.022f, .028f, k * .056f))); Bend(s, Shade(skin, .6f), .012f, .01f, 8, Curve(6, eye + new Vector3(.035f, -.012f, k * -.05f), eye + new Vector3(.05f, -.025f, 0), eye + new Vector3(.018f, -.012f, k * .056f)));
        }
        var brow = new Hair(new(default, .9f)); foreach (int k in new[] { 1, -1 }) for (int i = 0; i < 60; i++) { float t = i / 59f, z = .035f + t * .15f, y = .1f + .3f * z; var at = Face(MathF.Asin(z / .266f) * k, y + (i % 4) * .008f - .01f); brow.Add(new(Mix(C("1a100a"), C("4a2a16"), R())), .006f, .0015f, at, at + new Vector3(.02f, .012f, k * .014f), at + new Vector3(.018f, .02f, k * .04f)); } sheets.Add(brow.Done());
        for (int row = 0; row < 2; row++) for (int i = 0; i < 9 - row; i++) { float z = (i - (8 - row) / 2f) * .0275f, w = .024f * Vary(r, .12f); if (row == 1 && i == 5) continue; float x = MathF.Cos(MathF.Asin(z / .25f)) * .262f - .028f - row * .008f, h = Gape(z) * 1.0f; s.Box(new(.03f, h, w), head + new Vector3(x, Lips(z) + (row == 0 ? h * .47f : -h * .5f), z), i == 2 && row == 0 ? brass : Shade(tooth, Vary(r, .16f) * (row == 0 ? 1 : .85f)), new(MathF.Sin(z * 200) * 4, -z * 200, 0), .007f); }
        // The leather cap, with flaps over the ears.
        sheets.Add(Coat(Cloth(150, 70, leather, (u, v) =>
        {
            float a = (u - .5f) * MathF.Tau, side = MathF.Abs(a), low = Mathf.Lerp(.175f, -.27f, Ease(.85f, 1.35f, side)) + .06f * Ease(2, 2.8f, side), e0 = MathF.Asin((low - .02f) / .43f), e = Mathf.Lerp(e0, MathF.PI / 2, MathF.Pow(MathF.Max(0, v - .05f) / .95f, .9f)), seam = Bell(MathF.IEEERemainder(a, 1.047f), .035f) * .012f * Ease(.9f, .5f, v), w = MathF.Cos(e) + (v < .05f ? -.05f : 0) + .035f * Bell(v - .08f, .03f);
            w = MathF.Max(w, MathF.Cos(e) * .5f); float push = 1 + .16f * Ease(-.05f, -.3f, .43f * MathF.Sin(e)); return head + new Vector3(-.025f + MathF.Cos(a) * (w * .33f + seam), .02f + .43f * MathF.Sin(e), MathF.Sin(a) * (w * .315f * push + seam));
        }), leather, (v, n) => { float b = Ease(.45f, .75f, Blotch(v, .18f)), c = Ease(.6f, .8f, Blotch(v, .05f)); return new(Mix(Mix(leather.C, C("120b07"), b * .75f), C("8a6242"), c * .5f), Mathf.Lerp(.55f, .9f, b)); }));
        // The visor: hinged at the temples, up out of the way, with a slot to look through.
        var hinge = new Transform3D(new Basis(Vector3.Back, .8f), head + new Vector3(-.03f, .11f, 0)); Vector3 Visor(float a, float h) => new(MathF.Cos(a) * (.46f - .35f * h * h), h, MathF.Sin(a) * .405f);
        sheets.Add(Coat(Cloth(110, 56, brass, (u, v) => { float edge = MathF.Min(MathF.Min(u, 1 - u) * 5, MathF.Min(v, 1 - v) * 2.5f); return hinge * (Visor((u - .5f) * 2.75f, (v - .5f) * .42f) * (1 + .018f * Ease(.22f, .1f, edge))); }, null, true), brass, (v, n) => { float b = Ease(.42f, .7f, Blotch(v, .2f)), g = Ease(.62f, .8f, Blotch(v, .07f)); return new(Mix(Mix(brass.C, C("20150b"), b * .8f), C("3f5a45"), g * .35f), Mathf.Lerp(.28f, .75f, b), .92f * (1 - b * .6f)); }));
        In(s, hinge, x =>
        {
            for (int i = 0; i <= 18; i++) { float a = (i / 18f - .5f) * 1.7f; x.Bar(Visor(a - .05f, -.0f) * 1.012f, Visor(a + .05f, -.0f) * 1.012f, .043f, .043f, Cut, 8); if (i == 18) continue; foreach (int k in new[] { 1, -1 }) x.Bar(Visor(a, k * .058f) * 1.02f, Visor(a + .1f, k * .058f) * 1.02f, .014f, .014f, Shade(brass, 1.15f), 7); }
            foreach (int k in new[] { 1, -1 }) { x.Bar(Visor(k * .9f, -.058f) * 1.02f, Visor(k * .9f, .058f) * 1.02f, .014f, .014f, Shade(brass, 1.15f), 7); for (int i = 0; i < 7; i++) x.Ball(Vector3.One * .034f, Visor((i / 6f - .5f) * 2.3f, k * .165f) * 1.02f, Shade(brass, 1.2f), default, 8); }
        });
        foreach (int k in new[] { 1, -1 }) s.Cyl(.085f, .095f, .05f, head + new Vector3(-.03f, .11f, k * .385f), brass, new(k * 90, 0, 0), 20).Ball(Vector3.One * .06f, head + new Vector3(-.03f, .11f, k * .415f), DarkIron, default, 10);
        // The fuse between the teeth, burning.
        var fuse = Curve(14, head + new Vector3(.22f, -.19f, .1f), head + new Vector3(.36f, -.25f, .19f), head + new Vector3(.47f, -.24f, .34f), head + new Vector3(.51f, -.16f, .45f), lit); for (int i = 1; i < fuse.Length; i++) s.Bar(fuse[i - 1], fuse[i], .023f, .023f, i > 12 ? Shade(rope, .25f) : Shade(rope, i % 2 == 0 ? 1.1f : .75f), 8); s.Ball(Vector3.One * .075f, lit, spark, default, 12);
        for (int i = 0; i < 26; i++) { var d = new Vector3(R() * 2 - 1, R() * 2 - .8f, R() * 2 - 1).Normalized(); float l = .06f + .13f * R() * R(); s.Bar(lit + d * .03f, lit + d * (.03f + l), .0075f, .001f, i % 3 == 0 ? spark : flame, 5); if (i % 3 == 0) s.Ball(Vector3.One * (.008f + .01f * R()), lit + d * (.1f + .2f * R()), flame, default, 6); }
        // Two kegs on the back, each with a fuse of its own.
        foreach (int k in new[] { 1, -1 })
        {
            var at = Turn(new(-.52f, 1.98f + k * .03f, k * .82f), k * 15, 0, 8); sheets.Add(Coat(Cloth(168, 26, wood, (u, v) => { float a = u * MathF.Tau, h = (v - .5f) * .92f, w = .285f + .075f * (1 - MathF.Pow(MathF.Abs(h) / .46f, 2)) - .014f * Bell(MathF.IEEERemainder(a, MathF.Tau / 14), .035f); return at * new Vector3(MathF.Cos(a) * w, h, MathF.Sin(a) * w); }), wood, (v, n) => { var q = at.AffineInverse() * v; float stave = MathF.Floor((MathF.Atan2(q.Z, q.X) + MathF.PI) / MathF.Tau * 14 + .5f) % 14, tone = .75f + .5f * Blotch(new(stave * 3.7f + k, 0, 0), .9f), burn = Ease(.5f, .75f, Blotch(v, .2f)), grain = Blotch(new(q.X, q.Y * .08f, q.Z), .02f); var c = Mix(wood.C, C("22160d"), burn * .8f + grain * .4f); return new(new(c.R * tone, c.G * tone, c.B * tone), .8f); }));
            In(s, at, x => { foreach (float y in new[] { -.4f, -.2f, .2f, .4f }) { float w = .292f + .075f * (1 - y * y / .2116f); x.Spin([new(w - .02f, -.035f), new(w + .012f, -.03f), new(w + .012f, .03f), new(w - .02f, .035f)], new(0, y, 0), DarkIron, default, 30, false, 2); for (int i = 0; i < 3; i++) x.Ball(Vector3.One * .034f, new Vector3(MathF.Cos(i * 2.1f + .3f) * w, y, MathF.Sin(i * 2.1f + .3f) * w) * new Vector3(1.03f, 1, 1.03f), Bare, default, 8); } x.Cyl(.27f, .28f, .04f, new(0, .43f, 0), Shade(wood, .6f), default, 24).Cyl(.05f, .06f, .08f, new(0, .47f, 0), brass, default, 12); Bend(x, rope, .02f, .018f, 7, Curve(10, new(0, .48f, 0), new(.08f, .66f, k * -.04f), new(.2f, .62f, k * -.12f), new(.3f, .44f, k * -.1f))); });
        }
        // Little bombs across the chest.
        Belt(s, r, Strap, .17f, Curve(24, new(.2f, 1.44f, -.6f), new(.62f, 1.12f, -.34f), new(.74f, .84f, .06f), new(.68f, .48f, .52f), new(.5f, .2f, .84f)), (x, i) => { if (i % 5 == 3) { x.Ball(Vector3.One * .2f, new(.1f, 0, 0), bomb, default, 16).Cyl(.035f, .04f, .05f, new(.12f, .1f, 0), brass, new(0, 0, -10), 10); Bend(x, rope, .011f, .009f, 6, new(.125f, .12f, 0), new(.15f, .18f, .02f), new(.2f, .2f, .05f)); } else if (i % 5 == 0) x.Ball(new(.05f, .055f, .055f), new(.03f, 0, 0), brass, default, 10); });
        foreach (int k in new[] { 1, -1 }) { sheets.Add(Sleeve(coat, .27f, .22f, k, new(-.05f, 1.3f, k * .74f), new(.02f, .85f, k * 1.06f), new(.15f, .4f, k * 1.12f), new(.4f, -.2f, k * 1.05f))); s.Spin([new(.3f, 0), new(.33f, .02f), .. Smooth(8, new(.33f, .06f), new(.27f, .2f), new(.0f, .28f))], new(-.05f, 1.26f, k * .84f), Shade(leather, .8f), new(k * 26, 0, 0), 22); }
    }

    // ---- Vane: a tall black hood, a long beak, and one lamp for an eye

    static void Vane(Sculpt s, Random r, List<Sheet> sheets)
    {
        P cloth = new(C("131519"), .9f, 0, 0, .1f), hide = new(C("22252a"), .5f, .2f, 0, .35f), trim = new(C("8b929b"), .32f, .92f, 0, .3f), brass = new(C("75603a"), .34f, .92f, 0, .4f), glove = new(C("17181b"), .5f, 0, 0, .35f); float R() => (float)r.NextDouble();
        // A narrow cloak.
        Vector3[] robe = [new(.3f, 1.74f, 0), new(.5f, 1.5f, 0), new(.66f, 1.2f, 0), new(.74f, .8f, 0), new(.78f, .2f, 0), new(.82f, -.6f, 0)]; sheets.Add(Cloth(220, 60, cloth, (u, v) => { float a = (u - .5f) * MathF.Tau; var q = Along(robe, v); float w = q.X + (.01f + .06f * v) * (Pleat(a * 11 + 1.3f * MathF.Sin(a * 2.1f + v * 2)) - .45f); return new(MathF.Cos(a) * w * .92f - .04f, q.Y, MathF.Sin(a) * w * 1.24f); }));
        // The hood: one pointed arch behind the other, from the edge round the face to the back of the neck.
        Vector3[] arch = [new(.12f, 1.1f, .2f), new(.2f, 1.17f, .245f), new(.18f, 1.22f, .27f), new(.08f, 1.3f, .29f), new(-.06f, 1.36f, .3f), new(-.2f, 1.28f, .28f), new(-.33f, 1.0f, .22f), new(-.4f, .55f, .1f), new(-.41f, .1f, .01f)];
        sheets.Add(Cloth(150, 96, cloth, (u, v) =>
        {
            float side = u * 2 - 1, t = MathF.Abs(side); var q = Along(arch, v); float fold = .022f * Ease(.16f, .4f, v) * Ease(.12f, .5f, t) * (Pleat(v * 26 + 1.6f * MathF.Sin(t * 3.1f + 1) + .6f * side) - .5f), wide = q.Z * (1 - MathF.Pow(1 - t, 2.0f)) * (1 + .12f * Ease(.6f, 1, t)) + fold;
            return new(q.X + .07f * MathF.Pow(1 - t, 3) - .1f * Ease(.55f, 1, t) * (1 - v), 1.66f + q.Y * (1 - MathF.Pow(t, 1.22f)) + .012f * MathF.Sin(v * 20 + t * 4), MathF.Sign(side) * wide);
        }, (u, v) => v < .1f ? .5f : 1, true)); s.Ball(new(.5f, .95f, .44f), new(-.06f, 2.12f, 0), new(C("040506"), 1), default, 18);
        // The mask: a face plate that runs out into a beak.
        s.Ball(new(.46f, .74f, .42f), new(.02f, 2.2f, 0), hide, default, 28); Vector3[] beak = [new(.04f, 2.24f, 0), new(.34f, 2.23f, 0), new(.62f, 2.14f, 0), new(.88f, 1.97f, 0), new(1.04f, 1.74f, 0), new(1.08f, 1.55f, 0)];
        Vector3 Beak(float u, float v) { var q = Along(beak, u); var d = (Along(beak, u + .02f) - Along(beak, u - .02f)).Normalized(); var up = new Vector3(-d.Y, d.X, 0); float a = v * MathF.Tau - MathF.PI / 2, sn = MathF.Sin(a), cs = MathF.Cos(a), slim = MathF.Pow(MathF.Max(0, 1 - u), .72f), seam = 1 - .07f * Bell(sn + .34f, .09f); return q + up * (sn > 0 ? MathF.Pow(sn, .8f) : sn) * (.01f + .175f * slim) * seam + Vector3.Back * MathF.Sign(cs) * MathF.Pow(MathF.Abs(cs), 1.12f) * (.008f + .135f * slim) * seam; }
        sheets.Add(Coat(Cloth(110, 72, hide, Beak), hide, (v, n) => { float w = Ease(.55f, .78f, Blotch(v, .09f)), e = Ease(.55f, 1.02f, v.X); return new(Mix(hide.C, C("7b828b"), w * .3f + e * .35f), Mathf.Lerp(.42f, .3f, e), .25f + .3f * e); })); for (int i = 0; i < 15; i++) { float u = .14f + i * .05f; foreach (int k in new[] { 1, -1 }) In(s, Seat(Beak, u, .25f + k * .045f, Along(beak, u)), x => x.Ball(new(.016f, .02f, .02f), default, trim, default, 6)); }
        foreach (int k in new[] { 1, -1 }) for (int i = 0; i < 2; i++) In(s, Seat(Beak, .5f + i * .07f, k > 0 ? .08f : .42f, Along(beak, .5f)), x => { x.At *= Turn(default, k * 50); x.Box(new(.012f, .018f, .075f), default, Cut, default, .004f); });
        // The lens, on a short tube, looking straight at you.
        var eye = new Transform3D(new Basis(Vector3.Up, .66f), new Vector3(.25f, 2.3f, -.17f)); In(s, eye, x =>
        {
            x.Spin([new(.2f, -.12f), new(.205f, 0), new(.222f, .01f), new(.222f, .05f), new(.2f, .06f), new(.195f, .1f), new(.208f, .11f), new(.208f, .15f), new(.19f, .165f), new(.166f, .16f), new(.16f, .1f)], default, DarkIron, new(0, 0, -90), 44, false, 8); for (int i = 0; i < 24; i++) { float a = i * MathF.Tau / 24; x.Box(new(.036f, .012f, .02f), new(.03f, MathF.Sin(a) * .224f, MathF.Cos(a) * .224f), trim, new(-a * 57.3f, 0, 0), .003f); }
            x.Spin([new(.166f, .158f), new(.174f, .17f), new(.182f, .166f)], default, trim, new(0, 0, -90), 44);
        });
        var back = eye.AffineInverse(); var glass = new P(C("dfe9f2"), .15f); sheets.Add(Coat(Cloth(30, 64, glass, (u, v) => eye * new Vector3(.1f + .045f * (1 - u * u), MathF.Sin(v * MathF.Tau) * u * .163f, MathF.Cos(v * MathF.Tau) * u * .163f)), glass, (v, n) =>
        {
            var q = back * v / .163f; float d = new Vector2(q.Y, q.Z).Length(), ring = .5f + .5f * MathF.Sin(d * 26); var c = Mix(C("dcebfa"), C("33404d"), Ease(.15f, .95f, d) * .9f + ring * .12f); float spot = Ease(.13f, .06f, new Vector2(q.Y - .5f, q.Z - .4f).Length()); return new(Mix(c, Colors.White, spot), .12f, 0, Mathf.Lerp(.55f, .25f, Ease(.3f, 1, d)) + spot * .3f);
        }));
        // The ruff: crow feathers, hanging in front and standing up behind.
        var ruff = new Plumage(); for (int row = 0; row < 4; row++) { int n = 50 - row * 6; for (int i = 0; i < n; i++)
        {
            float b = (i + (row % 2) * .5f + (R() - .5f) * .5f) * MathF.Tau / n, back_ = .5f - .5f * MathF.Cos(b), e = Mathf.Lerp(-.75f, .5f, back_) + row * .26f + (R() - .5f) * .3f, l = (.42f + .34f * back_ - row * .06f) * Vary(r, .16f); var o = new Vector3(MathF.Cos(b), 0, MathF.Sin(b)); var from = new Vector3(-.06f, 1.62f + row * .045f, 0) + o * new Vector3(.36f, 0, .36f); var d = o * MathF.Cos(e) + Vector3.Up * MathF.Sin(e); var roll = (new Vector3(.77f, .5f, -.64f) + new Vector3(R() - .5f, R() - .5f, R() - .5f) * .9f).Normalized();
            var line = new Vector3[11]; for (int j = 0; j < 11; j++) { float t = j / 10f; line[j] = from + d * l * t - Vector3.Up * l * .28f * t * t; } float tone = .75f + R() * .5f; ruff.Add(r, Shade(new(C("0d0f13")), tone).C, Shade(new(C("262b33")), tone).C, .044f + .014f * R(), roll, line);
        } }
        sheets.Add(ruff.Done(.4f));
        // A long hand round a folded spyglass.
        var palm = new Vector3(.86f, 1.12f, -.42f); sheets.Add(Sleeve(cloth, .24f, .13f, 1, new(-.05f, 1.25f, -.72f), new(.2f, .72f, -.98f), new(.55f, .78f, -.72f), new(.78f, 1.02f, -.48f))); s.Ball(new(.15f, .24f, .2f), palm, glove, new(0, 20, -20), 14);
        var tube = new Transform3D(new Basis(Vector3.Up, .6f) * new Basis(Vector3.Right, 1.05f), palm + new Vector3(.1f, .06f, .0f)); In(s, tube, x => { x.Cyl(.1f, .1f, .34f, default, DarkIron, default, 24).Spin([new(.1f, .16f), new(.118f, .165f), new(.118f, .215f), new(.1f, .225f), new(.085f, .22f)], default, brass, default, 26, false, 2).Spin([new(.085f, -.17f), new(.112f, -.175f), new(.112f, -.21f), new(.09f, -.22f)], default, brass, default, 26, false, 2).Cyl(.082f, .082f, .08f, new(0, -.24f, 0), brass, default, 22).Cyl(.064f, .064f, .08f, new(0, -.3f, 0), Shade(brass, .8f), default, 20).Cyl(.074f, .074f, .03f, new(0, -.345f, 0), brass, default, 20); });
        for (int i = 0; i < 4; i++) { var at = tube * new Vector3(0, .1f - i * .066f, 0); var o = (tube.Basis * Vector3.Right).Normalized(); var side = (tube.Basis * Vector3.Back).Normalized(); Bend(s, Shade(glove, Vary(r, .1f)), .03f, .02f, 8, Curve(6, at - side * .11f - o * .06f, at - side * .1f + o * .08f, at + o * .125f, at + side * .1f + o * .07f, at + side * .115f - o * .02f)); s.Bar(at + side * .108f + o * .03f, at + side * .118f - o * .05f, .022f, .004f, trim, 8); }
    }
}
