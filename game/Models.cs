using Godot; using Macrocraft.Sim;
using P = Macrocraft.Game.Sculpt.Paint;
namespace Macrocraft.Game;

/// <summary>Painted miniatures. Each faces +X, stands on a team-coloured base, and is two meshes: the body and the part that attacks.</summary>
public static partial class Models
{
    /// <summary>How high over the ground a soldier's health bar hangs: clear of his helmet, and still below the head of whoever stands behind him.</summary>
    public const float Above = 1.75f;
    static readonly Dictionary<(Color, float, float), StandardMaterial3D> Mats = new();
    public static StandardMaterial3D Mat(Color c, float rough = .7f, float metal = 0f)
    {
        if (Mats.TryGetValue((c, rough, metal), out var m)) return m;
        return Mats[(c, rough, metal)] = new() { AlbedoColor = c, Roughness = rough, Metallic = metal };
    }

    static ShaderMaterial? _paint;
    /// <summary>The one material every miniature, ruin and piece of debris shares.</summary>
    public static ShaderMaterial Paint
    {
        get
        {
            if (_paint != null) return _paint;
            _paint = new() { Shader = GD.Load<Shader>("res://shaders/mini.gdshader") }; _paint.SetShaderParameter("grain", Terrain.Grit); return _paint;
        }
    }

    static ShaderMaterial? _lined;
    /// <summary>The same paint with a thin dark outline, so that units stand apart from each other in a crowd.</summary>
    static ShaderMaterial Lined
    {
        get
        {
            if (_lined != null) return _lined;
            _lined = new() { Shader = Paint.Shader, NextPass = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/outline.gdshader") } }; _lined.SetShaderParameter("grain", Terrain.Grit); _lined.SetShaderParameter("wear", 1f); return _lined;
        }
    }

    public sealed class Mini { public Node3D Root = new(); public MeshInstance3D Body = new(), Arm = new(), Base = new(); /// <summary>What a worker carries home. Hidden until it has something.</summary>
        public MeshInstance3D? Load; }
    sealed record Kit(Mesh Base, Mesh Body, Mesh Arm, Vector3 ArmAt);
    static readonly Dictionary<(UnitKind, int, float), Kit> Kits = new();

    public static Mini Build(UnitKind k, int team, float r)
    {
        if (!Kits.TryGetValue((k, team, r), out var kit)) kit = Kits[(k, team, r)] = Make(k, team, r);
        var u = new Mini(); u.Base.Mesh = kit.Base; u.Body.Mesh = kit.Body; u.Arm.Mesh = kit.Arm; u.Arm.Position = kit.ArmAt;
        u.Root.AddChild(u.Base); u.Root.AddChild(u.Body); u.Body.AddChild(u.Arm);
        if (k == UnitKind.Worker) u.Body.AddChild(u.Load = new() { Mesh = Chunk, Position = new(-.24f, .98f, 0), Visible = false }); return u;
    }

    // Deep and dark at the foot, clear above, almost white at the point: that is what makes it read as crystal and not as plastic.
    static readonly P IceFoot = new(new("0f4a5c"), .30f, .05f, 0, .2f), Ice = new(new("1f93a6"), .14f, .05f, .05f, .5f), IceTip = new(new("7fe6ea"), .10f, 0, .16f, .6f);
    static ArrayMesh? _chunk; static ArrayMesh Chunk { get { if (_chunk != null) return _chunk; var s = new Sculpt(); Shard(s, new(0, -.12f, 0), new(.05f, .3f, .03f), .13f); Shard(s, new(.05f, -.1f, .1f), new(.15f, .16f, .14f), .09f); Shard(s, new(-.03f, -.1f, -.1f), new(-.08f, .18f, -.16f), .09f); return _chunk = s.Mesh(Paint); } }
    static void Shard(Sculpt s, Vector3 a, Vector3 b, float r)
    {
        var d = b - a; float h = d.Length(); d /= h; var side = (MathF.Abs(d.Y) > .99f ? Vector3.Right : Vector3.Up.Cross(d)).Normalized(); var old = s.At; s.At = old * new Transform3D(new Basis(d.Cross(side).Normalized(), d, side), a);
        s.Spin([new(0, 0), new(r * .72f, 0), new(r * .92f, h * .3f)], Vector3.Zero, IceFoot, default, 6, true).Spin([new(r * .92f, h * .3f), new(r, h * .66f)], Vector3.Zero, Ice, default, 6, true).Spin([new(r, h * .66f), new(r * .1f, h * .97f), new(0, h)], Vector3.Zero, IceTip, default, 6, true); s.At = old;
    }
    /// <summary>A cluster of crystals for workers to mine.</summary>
    public static MeshInstance3D Crystals(int seed)
    {
        var s = new Sculpt(); var rng = new Random(seed); float R() => (float)rng.NextDouble(); for (int i = 0; i < 6; i++) { float an = i * 1.05f + R() * .5f, d = .32f + R() * .25f; s.Rock(new(.4f, .22f, .35f), new(MathF.Cos(an) * d, .05f, MathF.Sin(an) * d), Stone with { C = C("6b675f") }, rng, i * 50); }
        Shard(s, new(0, 0, 0), new(.08f, 1.25f, -.05f), .24f); for (int i = 0; i < 5; i++) { float an = i * 1.256f + R() * .6f, l = .5f + R() * .4f; var o = new Vector3(MathF.Cos(an), 0, MathF.Sin(an)); Shard(s, o * .2f, o * (.4f + R() * .2f) + new Vector3(0, l, 0), .11f + R() * .06f); }
        return new() { Mesh = s.Mesh(Paint) };
    }


    static Color C(string s) => new(s);
    static readonly P Steel = new(C("9aa3a8"), .3f, .85f, 0, .5f), Iron = new(C("3b4045"), .42f, .7f, 0, .45f), Gun = new(C("1f2327"), .38f, .6f, 0, .5f), Brass = new(C("a97b34"), .35f, .8f, 0, .4f), Skin = new(C("a97b5a"), .7f),
        Wood = new(C("5d412b"), .8f), PaleWood = new(C("8a6a44"), .85f), Leather = new(C("3a291d"), .7f, 0, 0, .25f), Canvas = new(C("8f846a"), .95f), Rope = new(C("7d6a48"), .95f), Straw = new(C("a08a4c"), .95f), Hazard = new(C("b98a2c"), .6f), Stone = new(C("6f6a60"), .9f), Black = new(C("121315"), .6f);

    /// <summary>What one side wears. Bodies are dark metal and leather; bright team paint is kept for shoulders, crests, bases and lights, and helmets are pale: cold steel for ours, bone for theirs.</summary>
    readonly record struct Kitbag(P Team, P Plate, P Under, P Cloth, P Light, P Rim, P Ground, P Hat);
    static Kitbag Ours = new(new(C("2463bd"), .5f, .1f, .03f, .26f), new(C("3d4853"), .42f, .65f, 0, .4f), new(C("222a33"), .55f, .3f, 0, .3f), new(C("26364d"), .85f, 0, 0, .25f), new(C("8fd6ff"), .3f, 0, 1), new(C("2b7de6"), .35f, .1f, .3f, .2f), new(C("4d5257"), .95f), new(C("9ba7b0"), .42f, .2f, 0, .5f)),
        Foe = new(new(C("c2401a"), .5f, .1f, .03f, .24f), new(C("483a33"), .45f, .6f, 0, .36f), new(C("2b2120"), .55f, .3f, 0, .3f), new(C("4c241b"), .85f, 0, 0, .25f), new(C("ff9a48"), .3f, 0, 1), new(C("e04c18"), .35f, .1f, .3f, .2f), new(C("574a42"), .95f), new(C("a49779"), .5f, .1f, 0, .45f));

    static Kit Make(UnitKind k, int team, float r)
    {
        bool us = team == 0; var (T, Plate, Under, Cloth, Light, Rim, Ground, Hat) = us ? Ours : Foe;
        var bs = new Sculpt(); var b = new Sculpt(); var a = new Sculpt(); var arm = Vector3.Zero; bool building = k.IsBuilding();

        float bh = building ? .16f : .13f; var grass = new P(C("4c5230"), .95f);
        bs.Spin([new(r, 0), new(r, bh * .45f), new(r * .91f, bh), new(r * .84f, bh)], default, Rim, default, building ? 40 : 28, false, 2);
        bs.Spin([new(r * .85f, bh - .005f), new(r * .5f, bh + .015f), new(0, bh + .02f)], default, Ground, default, 20);
        var rng = new Random((int)k * 7 + 3);
        for (int i = 0; i < (building ? 14 : 5); i++) { float an = (float)rng.NextDouble() * MathF.Tau, d = r * (.5f + .25f * (float)rng.NextDouble()), s = .05f + .05f * (float)rng.NextDouble(); bs.Rock(new(s * 1.6f, s, s * 1.3f), new(MathF.Cos(an) * d, bh + .02f, MathF.Sin(an) * d), i % 2 == 0 ? Stone : grass, rng, an * 50, 5); }
        // A lit wedge on the rim shows which way the piece faces.
        if (!building) b.Box(new(r * .26f, .05f, r * .26f), new(r * .93f, .1f, 0), Light with { Glow = .5f }, new(0, 45, 0), .01f);

        void Legs(float w, float hip, float spread, float stride) { foreach (int s in new[] { 1, -1 }) { b.Bar(new(stride * s, .14f, spread * s), new(-.02f, hip, spread * .6f * s), w, w * 1.25f, Under, 8).Box(new(w * 2.6f, .09f, w * 1.9f), new(stride * s + .03f, .17f, spread * s), Plate, default, .02f).Box(new(w * 1.5f, w * 1.7f, w * 1.9f), new(stride * s * .55f + .05f, .36f, spread * .85f * s), Plate, new(0, 0, -12), .02f); } }
        // The head is what says "a person" from above, so it stands higher than the shoulders, in a pale paint nothing else on the piece has. Ours have a brim, theirs a spike. The slit in front is lit.
        void Helm(Vector3 at, float w, bool crest)
        {
            b.Box(new(w * .78f, w * .6f, w * .76f), at + new Vector3(0, -w * .2f, 0), Under, default, w * .16f).Box(new(w * .1f, w * .12f, w * .56f), at + new Vector3(w * .4f, -w * .14f, 0), Light, default, .005f);
            var old = b.At; b.At = new(new Basis(Vector3.Back, -.1f), at); if (us) b.Spin([new(w * .44f, w * .02f), new(w * .62f, -w * .06f), new(w * .62f, 0), new(w * .46f, w * .1f)], default, Hat with { C = Hat.C.Darkened(.3f) }, default, 14).Spin([new(w * .48f, w * .05f), new(w * .46f, w * .26f), new(w * .32f, w * .46f), new(0, w * .54f)], default, Hat, default, 14, false, 1); else b.Spin([new(w * .56f, -w * .12f), new(w * .57f, 0), new(w * .47f, w * .06f)], default, Hat with { C = Hat.C.Darkened(.35f) }, default, 14).Spin([new(w * .49f, w * .02f), new(w * .46f, w * .24f), new(w * .3f, w * .46f), new(0, w * .56f)], default, Hat, default, 14, false, 1);
            if (us) { if (crest) b.Box(new(w * .86f, w * .22f, w * .15f), new(-w * .04f, w * .46f, 0), T, default, .015f); } else b.Bar(new(0, w * .44f, 0), new(-w * .12f, w * 1.06f, 0), w * .13f, .004f, crest ? T : Steel, 6); b.At = old;
        }

        switch (k)
        {
            case UnitKind.Rifle:
                Legs(.065f, .5f, .13f, .07f);
                b.Box(new(.3f, .3f, .4f), new(-.03f, .48f, 0), Cloth, default, .04f, .78f).Box(new(.27f, .32f, .38f), new(0, .74f, 0), Plate, new(0, 0, -6), .05f, 1.14f).Box(new(.05f, .16f, .2f), new(.15f, .77f, 0), Under, new(0, 0, -6), .015f).Box(new(.31f, .06f, .39f), new(-.01f, .6f, 0), Leather);
                b.Box(new(.17f, .34f, .3f), new(-.23f, .76f, 0), Under, default, .03f).Box(new(.19f, .07f, .32f), new(-.23f, .86f, 0), T, default, .015f); foreach (int s in new[] { 1, -1 }) b.Bar(new(-.27f, .8f, s * .1f), new(-.31f, 1.06f, s * .11f), .035f, .03f, Iron, 7);
                b.Box(new(.27f, .13f, .2f), new(-.01f, .93f, .25f), T, new(24, 0, 0), .04f, .8f).Box(new(.27f, .13f, .2f), new(-.01f, .93f, -.25f), T, new(-24, 0, 0), .04f, .8f); Helm(Head(k), .32f, true);
                arm = new(.12f, .78f, .13f);
                a.Bar(new(-.14f, .04f, .1f), new(.1f, -.07f, .04f), .055f, .05f, Under).Bar(new(-.12f, .06f, -.34f), new(.34f, -.05f, -.02f), .055f, .05f, Under);
                a.Box(new(.28f, .13f, .07f), new(-.02f, -.01f, 0), Gun, new(0, 0, 6)).Box(new(.46f, .13f, .1f), new(.32f, .02f, 0), Gun).Box(new(.2f, .05f, .11f), new(.33f, .09f, 0), T, default, .01f).Box(new(.1f, .17f, .07f), new(.26f, -.1f, 0), Iron, new(0, 0, 12)).Bar(new(.5f, .035f, 0), new(.88f, .035f, 0), .038f, .035f, Iron, 8).Bar(new(.82f, .035f, 0), new(.96f, .035f, 0), .06f, .06f, Steel, 8); break;

            case UnitKind.Brawler:
                Legs(.1f, .5f, .2f, .08f);
                b.Box(new(.42f, .44f, .5f), new(-.03f, .74f, 0), Plate, new(0, 0, -16), .07f, 1.24f).Box(new(.4f, .13f, .5f), new(-.03f, .53f, 0), Leather, new(0, 0, -6)).Box(new(.05f, .26f, .2f), new(.2f, .5f, 0), T, new(0, 0, -6), .01f).Box(new(.26f, .3f, .36f), new(-.24f, .86f, 0), Under, new(0, 0, -16), .05f);
                // Layered shoulder plates carry the team paint and make the outline wide.
                foreach (int s in new[] { 1, -1 }) { b.Ball(new(.33f, .24f, .27f), new(-.03f, .97f, s * .35f), T, new(s * 20, 0, 0), 12).Spin([new(.18f, 0), new(.18f, .04f), new(.14f, .05f)], new(-.03f, .92f, s * .36f), Iron, new(s * 24, 0, 0), 12); if (us) b.Box(new(.29f, .045f, .045f), new(-.03f, 1.08f, s * .32f), Iron, new(s * 14, 0, 0), .012f); }
                Helm(Head(k), .38f, false); b.Bar(new(0, .88f, -.44f), new(.24f, .58f, -.4f), .085f, .1f, Under).Box(new(.18f, .17f, .17f), new(.27f, .54f, -.38f), Plate, new(0, 0, 30), .04f);
                arm = new(.02f, .86f, .42f);
                a.Bar(new(0, 0, 0), new(.24f, -.1f, .02f), .085f, .1f, Under).Box(new(.18f, .17f, .17f), new(.28f, -.09f, .02f), Plate, default, .04f).Bar(new(.17f, -.36f, .02f), new(.44f, .4f, .02f), .035f, .035f, Leather, 8);
                a.Bar(new(.45f, .43f, -.2f), new(.45f, .43f, .24f), .12f, .12f, Gun, 10).Bar(new(.45f, .43f, .16f), new(.45f, .43f, .25f), .145f, .13f, Iron, 10).Bar(new(.45f, .43f, -.21f), new(.45f, .43f, -.12f), .13f, .145f, Iron, 10); break;

            case UnitKind.Lobber:
                Gunner(b, a, T, Under, Iron, Gun, Plate, Black, false); b.Box(new(.2f, .32f, .28f), new(-.46f, .6f, .02f), Cloth, default, .05f, .85f).Box(new(.24f, .1f, .36f), new(-.46f, .77f, .02f), T, default, .035f, .85f); Helm(Head(k), .25f, false);
                a.Bar(new Vector3(.62f, .78f, 0).Normalized() * .3f, new Vector3(.62f, .78f, 0).Normalized() * .35f, .2f, .2f, Light with { Glow = .8f }, 14); arm = new(-.02f, .5f, 0); break;

            // A lobber at a glance. Up close: bare planks, crooked wooden wheels, a plugged barrel, no lights and a straw gunner with his arms out.
            case UnitKind.Decoy:
                Gunner(b, a, T, Wood, Wood, new(C("29282a"), .9f), new(C("4a4c4e"), .9f), new(C("3a2f24"), .95f), true); b.Ball(new(.2f, .23f, .2f), new(-.44f, .86f, .02f), Canvas).Box(new(.14f, .3f, .22f), new(-.46f, .62f, .02f), Straw).Ball(new(.25f, .14f, .25f), new(-.45f, .95f, .02f), Cloth).Bar(new(-.46f, .7f, -.24f), new(-.46f, .7f, .28f), .025f, .025f, PaleWood, 6);
                arm = new(-.02f, .5f, 0); break;

            case UnitKind.Runner:
                b.Bar(new(.26f, .14f, .07f), new(-.02f, .48f, .05f), .035f, .075f, Under).Bar(new(-.3f, .22f, -.07f), new(-.02f, .48f, -.05f), .035f, .075f, Under).Box(new(.17f, .06f, .09f), new(.28f, .16f, .07f), Plate, default, .015f);
                b.Bar(new(-.05f, .45f, 0), new(.17f, .82f, 0), .09f, .15f, Under, 10).Box(new(.17f, .2f, .28f), new(.13f, .74f, 0), Plate, new(0, 0, -32), .04f, 1.1f).Box(new(.14f, .07f, .13f), new(.12f, .87f, .17f), T, new(20, 0, -20), .02f).Box(new(.14f, .07f, .13f), new(.12f, .87f, -.17f), T, new(-20, 0, -20), .02f);
                // Hood and a torn scarf streaming behind are what say "fast".
                b.Spin([new(.12f, 0), new(.14f, .08f), new(.1f, .19f), new(0, .26f)], new(.24f, .84f, 0), Cloth, new(0, 0, 20), 9).Box(new(.03f, .035f, .13f), new(.36f, .95f, 0), Light, default, .005f);
                b.Box(new(.32f, .03f, .15f), new(-.05f, .87f, .03f), T, new(0, 8, -12), .01f).Box(new(.32f, .03f, .12f), new(-.34f, .89f, .0f), T, new(0, -14, 8), .01f).Box(new(.2f, .025f, .07f), new(-.57f, .84f, .02f), T, new(0, 10, 18), .01f);
                arm = new(.14f, .74f, 0);
                foreach (int s in new[] { 1, -1 }) a.Bar(new(0, 0, s * .13f), new(.12f, -.1f, s * .3f), .04f, .04f, Under, 8).Box(new(.09f, .09f, .1f), new(.13f, -.1f, s * .31f), Plate, default, .02f).Box(new(.44f, .022f, .085f), new(.36f, -.08f, s * .4f), Steel, new(0, s * -22, 0), .011f).Box(new(.4f, .026f, .018f), new(.375f, -.08f, s * .447f), Light with { Glow = .7f }, new(0, s * -22, 0), .004f); break;

            case UnitKind.Shieldbearer:
                Legs(.105f, .5f, .2f, .05f); b.Box(new(.42f, .5f, .52f), new(-.12f, .76f, 0), Plate, default, .08f, 1.08f).Box(new(.44f, .1f, .54f), new(-.12f, .54f, 0), Leather).Box(new(.2f, .34f, .36f), new(-.38f, .8f, 0), Under, default, .05f);
                foreach (int s in new[] { 1, -1 }) b.Box(new(.36f, .15f, .24f), new(-.12f, 1.03f, s * .34f), T, new(s * 24, 0, 0), .045f, .82f); Helm(Head(k), .33f, true);
                // The wall of shield is the whole silhouette: three angled plates, leaning back so their faces show from above.
                var keep = b.At; b.At = new(new Basis(Vector3.Back, .3f), new(.5f, .1f, 0));
                b.Box(new(.1f, 1.14f, .52f), new(0, .58f, 0), Plate, default, .035f).Box(new(.09f, 1f, .42f), new(-.08f, .55f, .43f), Plate, new(0, 24, 0), .03f).Box(new(.09f, 1f, .42f), new(-.08f, .55f, -.43f), Plate, new(0, -24, 0), .03f);
                b.Box(new(.03f, .72f, .3f), new(.055f, .62f, 0), T, default, .012f).Box(new(.03f, .8f, .13f), new(-.03f, .55f, .47f), T, new(0, 24, 0), .012f).Box(new(.03f, .8f, .13f), new(-.03f, .55f, -.47f), T, new(0, -24, 0), .012f).Box(new(.045f, .1f, .34f), new(.06f, .7f, 0), Steel, default, .012f).Box(new(.04f, .05f, .3f), new(.075f, .7f, 0), Light, default, .008f);
                b.Box(new(.13f, .06f, .55f), new(0, 1.15f, 0), Steel).Box(new(.12f, .055f, .43f), new(-.08f, 1.05f, .43f), Steel, new(0, 24, 0)).Box(new(.12f, .055f, .43f), new(-.08f, 1.05f, -.43f), Steel, new(0, -24, 0)); b.At = keep;
                arm = new(-.1f, .92f, .5f); a.Bar(new(-.4f, .1f, 0), new(.66f, .1f, 0), .032f, .032f, Iron, 8).Bar(new(.6f, .1f, 0), new(.94f, .1f, 0), .085f, .002f, Steel, 5).Box(new(.17f, .16f, .16f), new(.05f, .1f, 0), Plate, default, .035f); break;

            case UnitKind.Worker:
                Legs(.06f, .42f, .1f, .04f); b.Box(new(.24f, .34f, .32f), new(0, .6f, 0), Leather, default, .05f).Box(new(.05f, .3f, .22f), new(.12f, .53f, 0), Hazard, default, .015f).Box(new(.26f, .07f, .34f), new(0, .74f, 0), T, default, .02f).Ball(new(.2f, .21f, .2f), new(.03f, .86f, 0), Skin);
                b.Spin([new(.17f, 0), new(.17f, .025f), new(.125f, .05f), new(.1f, .12f), new(0, .15f)], new(.02f, .9f, 0), Hazard, default, 12, false, 2).Box(new(.06f, .06f, .07f), new(.14f, .97f, 0), new(C("ffe9b0"), .3f, 0, 1), default, .01f).Cyl(.19f, .14f, .32f, new(-.24f, .62f, 0), Leather, new(0, 0, 8), 8, true).Cyl(.2f, .2f, .04f, new(-.26f, .78f, 0), Iron, new(0, 0, 8), 8, true);
                arm = new(.06f, .66f, .18f); a.Bar(new(0, 0, 0), new(.18f, -.04f, 0), .05f, .045f, Leather, 8).Bar(new(.14f, -.22f, 0), new(.3f, .34f, 0), .025f, .025f, Wood, 6).Bar(new(.28f, .32f, 0), new(.52f, .2f, 0), .045f, .01f, Steel, 6).Bar(new(.28f, .32f, 0), new(.08f, .4f, 0), .045f, .01f, Steel, 6); break;

            case UnitKind.Depot:
                // A squat keep: dark stone, iron bands, lit slits.
                b.Box(new(1.95f, .5f, 1.95f), new(0, .38f, 0), Stone, default, .07f).Box(new(1.45f, .8f, 1.45f), new(0, .95f, 0), Stone with { C = C("57534c") }, default, .05f, .92f).Box(new(1.5f, .1f, 1.5f), new(0, 1.2f, 0), Iron, default, .03f);
                foreach (int x in new[] { 1, -1 }) foreach (int z in new[] { 1, -1 }) b.Cyl(.27f, .34f, 1.2f, new(x * .85f, .72f, z * .85f), Stone, default, 8, true).Cyl(.31f, .31f, .1f, new(x * .85f, 1.28f, z * .85f), T, default, 8, true).Cyl(0.02f, .34f, .42f, new(x * .85f, 1.54f, z * .85f), Under, default, 8, true);
                b.Cyl(.3f, 1.1f, .6f, new(0, 1.55f, 0), Under, new(0, 45, 0), 4, true).Box(new(.42f, .3f, .42f), new(0, 1.95f, 0), Plate, default, .04f).Box(new(.44f, .08f, .3f), new(0, 1.97f, 0), Light, default, .01f).Box(new(.3f, .08f, .44f), new(0, 1.97f, 0), Light, default, .01f).Cyl(.02f, .34f, .3f, new(0, 2.25f, 0), T, new(0, 45, 0), 4, true);
                foreach (int s in new[] { 1, -1 }) b.Box(new(.5f, .64f, .03f), new(0, .75f, s * .95f), T, new(s * 6, 0, 0), .01f); b.Box(new(.1f, .62f, .55f), new(.95f, .5f, 0), Black).Box(new(.13f, .1f, .7f), new(.95f, .84f, 0), Brass).Box(new(.13f, .06f, .4f), new(.96f, .7f, 0), Light with { Glow = .7f }, default, .01f); Flag(b, new(0, 2.3f, 0), T, Iron); break;

            case UnitKind.Barracks:
                // A long armoured hall: plated roof, team stripe along the ridge, a lit doorway and racks of weapons.
                b.Box(new(1.3f, .65f, 1.75f), new(-.1f, .48f, 0), Stone, default, .05f); foreach (float z in new[] { -.86f, -.29f, .29f, .86f }) b.Box(new(1.38f, .74f, .12f), new(-.1f, .5f, z), Iron, default, .02f);
                foreach (int s in new[] { 1, -1 }) { b.Box(new(1.02f, .1f, 2.05f), new(-.1f + s * .4f, 1.06f, 0), Under, new(0, 0, s * -38), .03f); foreach (float z in new[] { -.68f, 0, .68f }) b.Box(new(1.0f, .04f, .5f), new(-.1f + s * .42f, 1.13f, z), z == 0 ? T : Plate, new(0, 0, s * -38), .02f); }
                b.Box(new(.18f, .14f, 2.12f), new(-.1f, 1.4f, 0), T).Box(new(.08f, .56f, .5f), new(.57f, .42f, 0), Black).Box(new(.1f, .06f, .5f), new(.59f, .66f, 0), Light, default, .01f).Box(new(.1f, .08f, .62f), new(.58f, .74f, 0), Brass);
                foreach (float z in new[] { -.65f, -.5f, .5f, .65f }) b.Bar(new(.95f, .16f, z), new(.72f, .72f, z), .03f, .03f, Wood, 6).Bar(new(.73f, .69f, z), new(.67f, .87f, z), .05f, .002f, Steel, 6); Flag(b, new(-.1f, 1.4f, -.95f), T, Iron); break;

            case UnitKind.Workshop:
                // A stone forge: a fat chimney, a cartwheel of a gear on the front and a gun barrel waiting outside.
                b.Box(new(1.5f, .8f, 1.5f), new(-.1f, .54f, 0), Stone, default, .06f).Box(new(1.72f, .14f, 1.72f), new(-.1f, 1f, 0), Wood, default, .03f).Box(new(1.3f, .34f, 1.3f), new(-.1f, 1.2f, 0), T, default, .05f, .7f);
                b.Cyl(.24f, .34f, 1.5f, new(-.55f, 1.35f, -.5f), Stone, default, 8, true).Cyl(.3f, .3f, .14f, new(-.55f, 2.1f, -.5f), Iron, default, 8).Box(new(.1f, .5f, .56f), new(.64f, .44f, .32f), Black).Box(new(.06f, .2f, .4f), new(.67f, .3f, .32f), new P(new("ff8a2a"), .5f, 0, 1.4f));
                b.Cyl(.36f, .36f, .1f, new(.7f, .78f, -.38f), Iron, new(0, 0, 90), 16).Cyl(.12f, .12f, .16f, new(.71f, .78f, -.38f), Brass, new(0, 0, 90), 10); for (int i = 0; i < 8; i++) { float an = i * MathF.PI / 4; b.Box(new(.1f, .13f, .13f), new(.7f, .78f + MathF.Cos(an) * .4f, -.38f + MathF.Sin(an) * .4f), Iron, new(an * 57.3f, 0, 0), .01f); }
                b.Bar(new(.95f, .3f, -.75f), new(.95f, .42f, .0f), .13f, .11f, Gun, 12).Box(new(.12f, .16f, .3f), new(.95f, .22f, -.5f), Wood); Flag(b, new(.35f, 1.3f, .5f), T, Brass); break;

            case UnitKind.Tower:
                // Narrow, tall, and toothed at the top.
                b.Cyl(.42f, .56f, 1.7f, new(0, .95f, 0), Stone, default, 10, true).Cyl(.6f, .46f, .26f, new(0, 1.9f, 0), Stone, default, 10, true).Cyl(.52f, .52f, .1f, new(0, 1.62f, 0), T, default, 10, true); for (int i = 0; i < 6; i++) { float an = i * MathF.PI / 3; b.Box(new(.2f, .22f, .2f), new(MathF.Cos(an) * .47f, 2.12f, MathF.Sin(an) * .47f), Stone, new(0, -an * 57.3f, 0), .02f); }
                b.Ball(new(.24f, .26f, .24f), new(0, 2.3f, 0), Skin).Ball(new(.29f, .19f, .29f), new(0, 2.38f, 0), T).Bar(new(.1f, 2.18f, .1f), new(.62f, 2.2f, .1f), .045f, .035f, Gun, 8).Box(new(.08f, .42f, .26f), new(.52f, .4f, 0), Wood); Flag(b, new(-.3f, 2.0f, -.25f), T, Brass); break;
        }
        if (k is UnitKind.Keg or UnitKind.Harpooner or UnitKind.Medic or UnitKind.Jammer) arm = Special(k, b, a, us, T, Cloth, Under, Plate);
        return new(bs.Mesh(Paint), b.Mesh(Lined), a.Mesh(Lined), arm);
    }

    static void Flag(Sculpt b, Vector3 at, P team, P pole) => b.Bar(at, at + new Vector3(0, .95f, 0), .03f, .025f, pole, 6).Box(new(.5f, .3f, .03f), at + new Vector3(.27f, .76f, 0), team, new(0, 8, 0), .008f).Box(new(.2f, .22f, .028f), at + new Vector3(.58f, .75f, -.05f), team, new(0, 22, 0), .008f);

    /// <summary>The wheeled gun shared by the lobber and the decoy that imitates it.</summary>
    static void Gunner(Sculpt b, Sculpt a, P team, P bed, P wheel, P barrel, P band, P mouth, bool fake)
    {
        b.Box(new(.74f, .14f, .4f), new(-.08f, .36f, 0), bed, default, .03f).Box(new(.3f, .24f, .12f), new(.02f, .5f, .2f), team, default, .03f, .8f).Box(new(.3f, .24f, .12f), new(.02f, .5f, -.2f), team, default, .03f, .8f).Bar(new(-.4f, .34f, 0), new(-.62f, .15f, 0), .05f, .06f, bed, 6);
        foreach (int s in new[] { 1, -1 }) { b.Cyl(.25f, .25f, .1f, new(.06f, .36f, s * .33f), wheel, new(90, 0, 0), fake ? 9 : 16, fake).Cyl(.09f, .09f, .14f, new(.06f, .36f, s * .34f), band, new(90, 0, 0), 10); }
        // The fat tilted tube is the shape to recognise.
        var up = new Vector3(.62f, .78f, 0).Normalized(); a.Bar(-up * .14f, up * .68f, .19f, .16f, barrel, 14).Bar(up * .58f, up * .76f, .22f, .22f, band, 14).Bar(up * .1f, up * .18f, .205f, .2f, team, 14).Bar(up * .755f, up * (fake ? .8f : .765f), .16f, .16f, mouth, 14);
    }
}
