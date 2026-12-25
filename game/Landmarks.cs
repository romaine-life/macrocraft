using Godot; using Macrocraft.Sim;
using P = Macrocraft.Game.Sculpt.Paint;
namespace Macrocraft.Game;

/// <summary>
/// One big thing on the ground of every fight in the campaign that has no walls to know it by: a fallen tree, a boat in the ice, the ribs of something huge.
/// Darker than the ground they lie on, so that the soldiers stay the first thing one sees, and out of the way of the fighting or flat enough to stand on.
/// It is a picture and nothing else: no rule knows of it, and nobody walks around it.
/// </summary>
public static class Landmarks
{
    static readonly Dictionary<string, ArrayMesh?> Made = new();
    public static void Put(Node3D into, Scenario s)
    {
        if (!Made.TryGetValue(s.Id, out var m)) { var t = new Sculpt(); Made[s.Id] = m = Lay(t, s.Id, s.Height) ? t.Mesh(Models.Paint) : null; }
        if (m != null) into.AddChild(new MeshInstance3D { Mesh = m });
    }

    static bool Lay(Sculpt s, string id, float deep)
    {
        var rng = new Random(7);
        switch (id)
        {
            case "overrun": Tree(s, 20.5f, 21.4f, -12, rng); Tree(s, 39, 4.5f, 150, rng); return true;
            case "ring": Floor(s, 28, 14, rng); return true;
            case "two-fronts": Boat(s, 5.2f, 8.2f, 28); Boat(s, 40, 20, 160); return true;
            case "change-of-plan": Cart(s, 36.5f, 21.4f, 24, rng); Cart(s, 11, 7, 200, rng); return true;
            case "pick-your-target": Hedge(s, 1.2f, 2, 1.2f, deep - 2, rng); Hedge(s, 2, 22, 8.6f, 22.5f, rng); Hedge(s, 20, 1, 50, 1, rng); return true;
            case "stop-running": Ribs(s, 33.4f, 30, 12, rng); return true;
            case "false-face": for (int i = 0; i < 5; i++) Column(s, 4.6f + (i % 2) * .5f, 4.4f + i * 5.2f, i, rng); return true;
            case "habits": Pond(s, 23.5f, 23.2f, rng); Pond(s, 35, 7, rng); return true;
            default: return false;
        }
    }

    static void At(Sculpt s, float x, float z, float turn, float roll = 0) => s.At = new(new Basis(Vector3.Up, Mathf.DegToRad(turn)) * new Basis(Vector3.Right, Mathf.DegToRad(roll)), new(x, 0, z));
    static float R(Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();
    static P Of(string c, float edge = .1f) => new(new Color(c), .95f, 0, 0, edge);

    // ------------------------------------------------------------------ meadow

    static void Tree(Sculpt s, float x, float z, float turn, Random rng)
    {
        P bark = Of("2f261c"), earth = Of("2a2219"), moss = Of("262c14"), core = Of("4d3c29"); At(s, x, z, turn);
        s.Bar(new(-2.4f, .5f, 0), new(-.4f, .44f, .12f), .52f, .43f, bark, 9).Bar(new(-.4f, .44f, .12f), new(1.5f, .42f, -.08f), .43f, .32f, bark, 9).Bar(new(1.5f, .42f, -.08f), new(3.4f, .34f, .28f), .32f, .17f, bark, 8).Bar(new(3.4f, .34f, .28f), new(3.6f, .34f, .32f), .15f, .02f, core, 6);
        s.Rock(new(.8f, 1.7f, 1.9f), new(-2.75f, .5f, 0), earth, rng, 20, 9);
        for (int i = 0; i < 11; i++) { float a = i * .571f + .2f, far = R(rng, 1.05f, 1.6f); var to = new Vector3(-3 - R(rng, 0, .5f), .55f + MathF.Sin(a) * far, MathF.Cos(a) * far); if (to.Y > .02f) s.Bar(new(-2.7f, .55f, 0), to, .17f, .035f, bark, 6); }
        foreach (var (a, b, c) in new[] { (new Vector3(.2f, .7f, .15f), new Vector3(1, 1.5f, .8f), new Vector3(1.8f, 1.75f, .6f)), (new(.9f, .6f, -.1f), new(1.5f, 1.15f, -1), new(2.3f, 1.2f, -1.5f)), (new(1.9f, .5f, .1f), new(2.7f, .95f, .9f), new(3.4f, 1, 1.4f)), (new(2.4f, .4f, .1f), new(3.1f, .3f, -.8f), new(3.7f, .12f, -1.2f)) }) s.Bar(a, b, .14f, .07f, bark, 7).Bar(b, c, .07f, .02f, bark, 5).Bar(b, b + (c - b).Cross(Vector3.Up) * .5f + new Vector3(0, .2f, 0), .05f, .015f, bark, 5);
        foreach (float m in new[] { -1.6f, -.6f, .5f }) s.Rock(new(R(rng, .7f, 1.1f), .14f, .6f), new(m, .8f - m * .05f, .05f), moss, rng, R(rng, 0, 40), 7);
        Reset(s);
    }

    /// <summary>A row of bushes, with a gap here and there.</summary>
    static void Hedge(Sculpt s, float x0, float z0, float x1, float z1, Random rng)
    {
        P core = Of("12160a", 0); P[] leaf = [Of("1c220d", .05f), Of("232a10", .05f), Of("2a3214", .05f), Of("323a19", .05f)]; Reset(s); var way = new Vector3(x1 - x0, 0, z1 - z0); float len = way.Length(); way /= len; var side = new Vector3(-way.Z, 0, way.X);
        for (float t = 0; t < len; t += R(rng, .42f, .54f))
        {
            if (rng.Next(20) == 0) { t += 1.1f; continue; }
            var at = new Vector3(x0, 0, z0) + way * t + side * R(rng, -.08f, .08f); float h = R(rng, .72f, .98f); s.Rock(new(1, h, .95f), at + new Vector3(0, .02f, 0), core, rng, R(rng, 0, 90), 8);
            // Many small tufts, the light ones on top: one big lump looks like a stone with moss on it.
            for (int i = 0; i < 11; i++) { float a = R(rng, 0, MathF.Tau), up = i / 10f, far = .52f * MathF.Sqrt(1 - up * up * .85f), big = R(rng, .24f, .38f); s.Rock(new(big, big * .8f, big), at + new Vector3(MathF.Cos(a) * far, .1f + up * h * .95f, MathF.Sin(a) * far), leaf[Math.Clamp((int)(up * 3) + rng.Next(2), 0, 3)], rng, R(rng, 0, 90), 5); }
        }
    }

    // ------------------------------------------------------------------ snow

    /// <summary>What is left of a round floor of flat stones. Level with the ground, so a whole fight fits on it.</summary>
    static void Floor(Sculpt s, float x, float z, Random rng)
    {
        P[] slab = [Of("525963", .08f), Of("4a515b", .08f), Of("5a616c", .08f), Of("565a60", .08f)]; P joint = new(new("6c7786"), 1, 0, 0, 0); Reset(s);
        foreach (var (r, wide) in new[] { (.0f, 1.2f), (1.2f, 1.15f), (2.35f, 1.1f), (3.5f, 1.2f), (4.7f, 1.15f), (5.85f, 1.1f) })
        {
            int n = r == 0 ? 1 : (int)(MathF.Tau * r / 1.25f); for (int i = 0; i < n; i++)
            {
                // Whole in the middle, and lost under the snow towards the edge.
                if (rng.NextDouble() < (r > 5 ? .5 : r > 4 ? .25 : r > 3 ? .12 : .03)) continue; float a = (i + R(rng, -.12f, .12f)) * MathF.Tau / n + r, far = r + R(rng, -.07f, .07f); var at = new Vector3(x + MathF.Cos(a) * far, 0, z + MathF.Sin(a) * far);
                s.Rock(new(R(rng, 1.18f, 1.34f), .02f, R(rng, 1.18f, 1.34f)), at, joint, rng, R(rng, 0, 90), 8).Rock(new(wide * R(rng, .88f, 1.02f), .07f, wide * R(rng, .88f, 1.02f)), at + new Vector3(0, R(rng, -.004f, .006f), 0), slab[rng.Next(4)], rng, R(rng, 0, 90), rng.Next(6, 9));
            }
        }
    }

    static void Boat(Sculpt s, float x, float z, float turn)
    {
        P wood = Of("2e2a26"), plank = Of("3a342e"), iron = Of("24272b"); At(s, x, z, turn, 13); s.At = s.At.Translated(new(0, -.12f, 0));
        s.Bar(new(-2.5f, .1f, 0), new(2.3f, .1f, 0), .13f, .13f, wood, 6).Bar(new(2.3f, .1f, 0), new(3.1f, 1.55f, 0), .14f, .09f, wood, 6).Bar(new(-2.5f, .1f, 0), new(-2.75f, 1.2f, 0), .14f, .1f, wood, 6);
        for (int i = 0; i < 8; i++) { float q = i / 7f * 2 - 1, w = 1 - q * q * .72f, at = q * 2.2f; foreach (int k in new[] { -1, 1 }) { if (k > 0 && i is 2 or 5) continue; var a = new Vector3(at, .1f, 0); var b = new Vector3(at, .42f, k * .72f * w); var c = new Vector3(at + .03f, 1.02f + q * q * .3f, k * w); s.Bar(a, b, .075f, .07f, wood, 5).Bar(b, k > 0 && i > 3 ? b.Lerp(c, .55f) : c, .07f, .045f, wood, 5); } }
        // The planks have held on one side only.
        for (int row = 0; row < 4; row++) for (int i = 0; i < 6; i++) { if (row == 3 && i is 1 or 4) continue; float q0 = i / 6f * 2 - 1, q1 = (i + 1) / 6f * 2 - 1, up = .3f + row * .22f; Vector3 Side(float q) { float w = 1 - q * q * .72f; return new(q * 2.3f, up + q * q * .25f * row / 3, -(.55f + .47f * MathF.Min(1, row * .4f)) * w - .04f); } var a = Side(q0); var b = Side(q1); var d = b - a; s.Box(new(d.Length() + .03f, .2f, .05f), (a + b) / 2, plank, new(0, -Mathf.RadToDeg(MathF.Atan2(d.Z, d.X)), Mathf.RadToDeg(MathF.Asin(d.Y / d.Length()))), .012f); }
        At(s, x, z, turn); s.Bar(new(-1.2f, .12f, 1.5f), new(2.9f, .16f, 2.3f), .13f, .08f, wood, 7).Bar(new(1.35f, .3f, 1.35f), new(1.75f, .1f, 2.75f), .06f, .05f, wood, 6).Spin([new(.15f, -.05f), new(.16f, .05f)], new(.2f, .14f, 1.77f), iron, new(0, -11, 90), 8); Reset(s);
    }

    /// <summary>Frozen over, and dark enough to see through the ice.</summary>
    static void Pond(Sculpt s, float x, float z, Random rng)
    {
        P shore = new(new("64798c"), .8f, 0, 0, 0), ice = new(new("4a6177"), .42f, 0, 0, 0), deep = new(new("41576c"), .42f, 0, 0, 0), crack = new(new("6f879b"), .7f, 0, 0, 0), reed = Of("34321f");
        void Sheet(float grow, float y, P p) { foreach (var (dx, dz, rx, rz) in new[] { (0f, 0f, 3.3f, 1.9f), (-2.5f, .5f, 1.9f, 1.3f), (2.4f, -.5f, 2.1f, 1.4f), (.9f, 1.1f, 2, 1.1f), (-1, -1.1f, 1.8f, 1) }) { s.At = new(Basis.FromScale(new(rx + grow, 1, rz + grow)), new(x + dx, y, z + dz)); s.Cyl(1, 1, .01f, Vector3.Zero, p, default, 26); y += .0006f; } }
        Sheet(.22f, .008f, shore); Sheet(0, .014f, ice); Sheet(-.75f, .02f, deep); Reset(s);
        for (int i = 0; i < 7; i++) { var a = new Vector3(x + R(rng, -.6f, .6f), .03f, z + R(rng, -.3f, .3f)); float an = i * .9f + R(rng, 0, .4f); for (int k = 0; k < 3; k++) { var b = a + new Vector3(MathF.Cos(an) * 1.05f, 0, MathF.Sin(an) * .55f); s.Bar(a, b, .018f, .012f, crack, 3); a = b; an += R(rng, -.6f, .6f); } }
        for (int i = 0; i < 26; i++) { float an = i < 14 ? R(rng, 2.6f, 4) : R(rng, -.5f, .5f), far = R(rng, .98f, 1.12f); var at = new Vector3(x + MathF.Cos(an) * 4.35f * far, 0, z + MathF.Sin(an) * 1.75f * far); s.Bar(at, at + new Vector3(R(rng, -.12f, .12f), R(rng, .35f, .7f), R(rng, -.1f, .1f)), .03f, .008f, reed, 3); }
    }

    // ------------------------------------------------------------------ desert

    /// <summary>Something huge died here long ago.</summary>
    static void Ribs(Sculpt s, float x, float z, float turn, Random rng)
    {
        P bone = Of("544936", .16f), old = Of("463c2d", .1f), hole = Of("1c1712", 0); At(s, x, z, turn);
        for (int i = 0; i < 11; i++) { float q = i / 10f * 2 - 1; s.Rock(new(.5f, .42f - q * q * .16f, .62f - q * q * .25f), new(q * 3, .04f, 0), old, rng, R(rng, -8, 8), 7); }
        for (int i = 0; i < 7; i++)
        {
            float q = i / 6f * 2 - 1, big = 1.05f - q * q * .42f, at = q * 2.3f; foreach (int k in new[] { -1, 1 })
            {
                var p = new[] { new Vector3(at, 0, k * .28f), new(at + .05f, .85f * big, k * 1.12f * big), new(at + .16f, 1.6f * big, k * 1.02f * big), new(at + .3f, 2.1f * big, k * .5f * big) }; int to = k > 0 && i is 1 or 4 ? 2 : 3;
                for (int j = 0; j < to; j++) s.Bar(p[j], p[j + 1], .13f - j * .03f, .10f - j * .032f, bone, 6);
            }
        }
        s.Ball(new(1.5f, 1, 1.15f), new(-4.4f, .38f, .1f), bone, new(0, 0, -8), 12).Box(new(1, .42f, .7f), new(-5.3f, .22f, .12f), bone, new(0, 0, 6), .1f, .8f); foreach (int k in new[] { -1, 1 }) s.Ball(new(.34f, .34f, .2f), new(-4.75f, .62f, .1f + k * .47f), hole, default, 8).Bar(new(-4.2f, .75f, .1f + k * .45f), new(-3.7f, 1.25f, .1f + k * 1.05f), .13f, .08f, old, 6).Bar(new(-3.7f, 1.25f, .1f + k * 1.05f), new(-4.2f, 1.75f, .1f + k * 1.3f), .08f, .015f, old, 6);
        Reset(s);
    }

    // ------------------------------------------------------------------ dusk

    static void Wheel(Sculpt s, Transform3D at, P wood, P iron)
    {
        var was = s.At; s.At = was * at; for (int i = 0; i < 14; i++) { Vector3 On(float a, float r) => new(MathF.Cos(a) * r, MathF.Sin(a) * r, 0); float a = i * MathF.Tau / 14; s.Bar(On(a, .56f), On(a + MathF.Tau / 14, .56f), .055f, .055f, i % 7 == 3 ? iron : wood, 5); if (i % 2 == 0 && i != 6) s.Bar(Vector3.Zero, On(a, .54f), .035f, .035f, wood, 5); }
        s.Cyl(.1f, .1f, .22f, Vector3.Zero, iron, new(90, 0, 0), 8); s.At = was;
    }
    static void Cart(Sculpt s, float x, float z, float turn, Random rng)
    {
        P coal = Of("26211f"), wood = Of("3b322c"), iron = Of("2b2f35"), ash = new(new("191a1b"), 1, 0, 0, 0); At(s, x, z, turn);
        for (int i = 0; i < 20; i++) { float a = i * 2.4f, far = MathF.Sqrt(i / 20f) * 1.5f, big = R(rng, .5f, .9f) * (1.2f - far * .4f); s.Rock(new(big, .012f, big * R(rng, .7f, 1)), new(MathF.Cos(a) * far * 1.25f, .006f, MathF.Sin(a) * far * .8f), ash, rng, R(rng, 0, 90), 9); } // what burnt off it
        Wheel(s, new(new Basis(Vector3.Right, 1.45f), new(1.5f, .08f, 1.75f)), wood, iron); s.Cyl(.24f, .24f, .66f, new(-1.9f, .24f, 1.1f), wood, new(90, 35, 0), 10);
        At(s, x, z, turn, 15); for (int i = 0; i < 5; i++) { float len = i == 3 ? 1.3f : R(rng, 2.3f, 2.7f); s.Box(new(len, .07f, .25f), new((len - 2.6f) / 2, .6f, -.56f + .28f * i), rng.Next(2) == 0 ? coal : wood, default, .015f); }
        s.Box(new(2.6f, .3f, .06f), new(0, .8f, -.74f), wood, default, .015f).Box(new(1.1f, .26f, .06f), new(-.7f, .78f, .74f), coal, default, .015f).Bar(new(0, .5f, -.95f), new(0, .5f, .95f), .06f, .06f, iron, 6);
        s.Bar(new(1.2f, .56f, -.4f), new(2.9f, .25f, -.5f), .05f, .045f, wood, 6).Bar(new(1.2f, .56f, .4f), new(2.5f, -.1f, .5f), .05f, .02f, coal, 6); Wheel(s, new(Basis.Identity, new(0, .5f, -.98f)), wood, iron);
        for (int h = 0; h < 4; h++) { Vector3 On(int j) { float a = j * MathF.PI / 6; return new(-1.15f + h * .76f, .85f + MathF.Sin(a) * .85f, -MathF.Cos(a) * .72f); } for (int j = 0; j < (h == 1 ? 3 : h == 3 ? 2 : 6); j++) s.Bar(On(j), On(j + 1), .035f, .035f, coal, 5); }
        Reset(s);
    }

    /// <summary>One of a row: some still stand, some have come down.</summary>
    static void Column(Sculpt s, float x, float z, int n, Random rng)
    {
        P stone = Of("3f434b", .14f), dark = Of("33373e", .1f); At(s, x, z, n * 7); s.Box(new(1.25f, .24f, 1.25f), new(0, .12f, 0), dark, default, .04f).Box(new(1, .16f, 1), new(0, .31f, 0), stone, default, .04f);
        float high = n switch { 0 => 2.3f, 1 => .7f, 2 => 1.5f, 3 => 2.6f, _ => .9f }; for (float y = .38f, i = 0; y < high; y += .56f, i++) s.Cyl(.37f - i * .008f, .38f - i * .008f, .54f, new(R(rng, -.02f, .02f), y + .27f, R(rng, -.02f, .02f)), stone, new(0, R(rng, 0, 30), 0), 12, true);
        s.Rock(new(.6f, .22f, .6f), new(0, high + .25f, 0), dark, rng, 0, 7); if (n % 2 == 0) { Reset(s); return; }
        // The rest of it lies where it fell.
        for (int i = 0; i < 4; i++) { float at = .95f + i * .74f; s.Cyl(.35f, .36f, .6f, new(at, .27f, .35f + at * .35f + R(rng, -.08f, .08f)), stone, new(0, -20 + R(rng, -9, 9), 90), 12, true); } s.Box(new(.8f, .3f, .8f), new(4.2f, .12f, 1.7f), dark, new(12, 30, 20), .05f); Reset(s);
    }
    static void Reset(Sculpt s) => s.At = Transform3D.Identity;
}
