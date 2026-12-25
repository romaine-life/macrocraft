using Godot; using Macrocraft.Sim;
using P = Macrocraft.Game.Sculpt.Paint;
namespace Macrocraft.Game;

/// <summary>Painted miniatures. Each faces +X, stands on a team-coloured base, and is two meshes: the body and the part that attacks.</summary>
public static partial class Models
{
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

    static readonly P Ice = new(new("3fc3c9"), .18f, .05f, .3f, .5f);
    static ArrayMesh? _chunk; static ArrayMesh Chunk { get { if (_chunk != null) return _chunk; var s = new Sculpt(); Shard(s, new(0, -.12f, 0), new(.05f, .3f, .03f), .13f); Shard(s, new(.05f, -.1f, .1f), new(.15f, .16f, .14f), .09f); Shard(s, new(-.03f, -.1f, -.1f), new(-.08f, .18f, -.16f), .09f); return _chunk = s.Mesh(Paint); } }
    static void Shard(Sculpt s, Vector3 a, Vector3 b, float r) { var m = a.Lerp(b, .68f); s.Bar(a, m, r * .8f, r, Ice, 6).Bar(m, b, r, .004f, Ice, 6); }
    /// <summary>A cluster of crystals for workers to mine.</summary>
    public static MeshInstance3D Crystals(int seed)
    {
        var s = new Sculpt(); var rng = new Random(seed); float R() => (float)rng.NextDouble(); for (int i = 0; i < 6; i++) { float an = i * 1.05f + R() * .5f, d = .32f + R() * .25f; s.Rock(new(.4f, .22f, .35f), new(MathF.Cos(an) * d, .05f, MathF.Sin(an) * d), Stone with { C = C("6b675f") }, rng, i * 50); }
        Shard(s, new(0, 0, 0), new(.08f, 1.25f, -.05f), .24f); for (int i = 0; i < 5; i++) { float an = i * 1.256f + R() * .6f, l = .5f + R() * .4f; var o = new Vector3(MathF.Cos(an), 0, MathF.Sin(an)); Shard(s, o * .2f, o * (.4f + R() * .2f) + new Vector3(0, l, 0), .11f + R() * .06f); }
        return new() { Mesh = s.Mesh(Paint) };
    }


    static Color C(string s) => new(s);
    static readonly P Steel = new(C("aab4ba"), .32f, .75f, 0, .5f), Iron = new(C("4a5157"), .45f, .55f, 0, .45f), Gun = new(C("2b3035"), .45f, .4f, 0, .4f), Brass = new(C("d8a548"), .35f, .7f, 0, .4f), Skin = new(C("e0ab7c"), .7f),
        Wood = new(C("8a5c36"), .75f), PaleWood = new(C("c49a63"), .85f), Leather = new(C("5f4029"), .8f), Canvas = new(C("d8cba6"), .95f), Rope = new(C("e6d7a8"), .95f), Straw = new(C("b0964f"), .95f), Hazard = new(C("f0b429"), .6f), Stone = new(C("a39c8c"), .9f), Black = new(C("191b1e"), .7f);

    static Kit Make(UnitKind k, int team, float r)
    {
        bool us = team == 0; var tc = us ? Ui.Mine : Ui.Theirs;
        // Enemies also differ in shape and trim, so sides can be told apart without colour.
        P T = new(us ? new("2b72cf") : new("d6481f"), .5f, 0, .04f, .28f), Deep = new(us ? new("1c3f78") : new("7c2a18"), .65f, 0, 0, .22f), Trim = us ? new(C("eef2f4"), .55f) : new(C("33292a"), .6f), Metal = us ? Steel : new P(C("8d8072"), .38f, .7f, 0, .45f);
        var bs = new Sculpt(); var b = new Sculpt(); var a = new Sculpt(); var arm = Vector3.Zero; bool building = k is UnitKind.Depot or UnitKind.Barracks;

        P rim = new(us ? new("2f80e6") : new("e4501f"), .4f, 0, .2f, .2f), sand = new(C("4c4232"), .95f), grass = new(C("5b6335"), .95f); float bh = building ? .16f : .13f;
        bs.Spin([new(r, 0), new(r, bh * .45f), new(r * .9f, bh), new(r * .82f, bh)], default, rim, default, building ? 40 : 28, false, 2);
        bs.Spin([new(r * .83f, bh - .005f), new(r * .5f, bh + .015f), new(0, bh + .02f)], default, sand, default, 20);
        var rng = new Random((int)k * 7 + 3);
        for (int i = 0; i < (building ? 14 : 5); i++) { float an = (float)rng.NextDouble() * MathF.Tau, d = r * (.5f + .25f * (float)rng.NextDouble()), s = .05f + .05f * (float)rng.NextDouble(); bs.Rock(new(s * 1.6f, s, s * 1.3f), new(MathF.Cos(an) * d, bh + .02f, MathF.Sin(an) * d), i % 2 == 0 ? Stone : grass, rng, an * 50, 5); }
        // An arrow on the rim shows which way the piece faces.
        if (!building) b.Box(new(r * .3f, .05f, r * .3f), new(r * .93f, .1f, 0), Trim, new(0, 45, 0), .01f);

        switch (k)
        {
            case UnitKind.Rifle:
                b.Bar(new(-.04f, .12f, .12f), new(0, .5f, .08f), .075f, .09f, Deep).Bar(new(.08f, .12f, -.12f), new(0, .5f, -.08f), .075f, .09f, Deep);
                b.Box(new(.17f, .07f, .11f), new(-.01f, .16f, .12f), Black).Box(new(.17f, .07f, .11f), new(.11f, .16f, -.12f), Black);
                b.Box(new(.27f, .4f, .36f), new(0, .7f, 0), T, default, .05f, 1.12f).Box(new(.29f, .07f, .37f), new(0, .54f, 0), Leather);
                b.Box(new(.2f, .36f, .3f), new(-.23f, .74f, 0), Iron, default, .04f).Cyl(.075f, .075f, .36f, new(-.23f, .97f, 0), Canvas, new(90, 0, 0));
                b.Ball(new(.22f, .24f, .22f), new(.05f, 1.02f, 0), Skin);
                if (us) b.Spin([new(.2f, 0), new(.2f, .03f), new(.15f, .06f), new(.13f, .13f), new(.07f, .18f), new(0, .19f)], new(.04f, 1.05f, 0), T, new(0, 0, -6), 14, false, 2);
                else b.Spin([new(.15f, 0), new(.16f, .08f), new(.1f, .18f), new(.03f, .22f), new(0, .34f)], new(.04f, 1.03f, 0), T, new(0, 0, -6), 12, false, 2);
                arm = new(.12f, .76f, .13f);
                a.Bar(new(-.14f, 0, .08f), new(.12f, -.06f, .04f), .06f, .05f, T).Bar(new(-.12f, .02f, -.32f), new(.32f, -.03f, -.02f), .06f, .05f, T);
                a.Box(new(.34f, .12f, .08f), new(-.02f, -.02f, 0), Wood).Box(new(.44f, .1f, .09f), new(.3f, .02f, 0), Gun).Bar(new(.4f, .035f, 0), new(.86f, .035f, 0), .032f, .032f, Gun, 8).Bar(new(.8f, .035f, 0), new(.93f, .035f, 0), .05f, .05f, Metal, 8).Bar(new(.14f, .12f, 0), new(.36f, .12f, 0), .03f, .03f, Brass, 8); break;

            case UnitKind.Brawler:
                b.Bar(new(.08f, .12f, .19f), new(0, .46f, .11f), .11f, .13f, Deep).Bar(new(-.06f, .12f, -.19f), new(0, .46f, -.11f), .11f, .13f, Deep);
                b.Box(new(.24f, .1f, .16f), new(.1f, .17f, .19f), Black).Box(new(.24f, .1f, .16f), new(-.04f, .17f, -.19f), Black);
                b.Box(new(.4f, .46f, .46f), new(-.02f, .7f, 0), T, new(0, 0, -10), .07f, 1.25f).Box(new(.43f, .1f, .49f), new(-.02f, .52f, 0), Leather, new(0, 0, -6)).Box(new(.06f, .13f, .16f), new(.21f, .52f, 0), Brass);
                b.Ball(new(.44f, .34f, .4f), new(-.01f, .95f, .36f), T).Ball(new(.44f, .34f, .4f), new(-.01f, .95f, -.36f), T).Ball(new(.15f, .1f, .15f), new(-.01f, 1.1f, .38f), Metal).Ball(new(.15f, .1f, .15f), new(-.01f, 1.1f, -.38f), Metal);
                b.Bar(new(0, .84f, -.42f), new(.22f, .6f, -.4f), .1f, .1f, Skin).Ball(new(.2f, .2f, .2f), new(.25f, .57f, -.38f), Leather);
                b.Ball(new(.27f, .27f, .26f), new(.13f, 1.05f, 0), Skin).Ball(new(.31f, .24f, .3f), new(.1f, 1.12f, 0), Metal);
                if (!us) b.Bar(new(.1f, 1.14f, .12f), new(.16f, 1.38f, .27f), .05f, .005f, Canvas, 7).Bar(new(.1f, 1.14f, -.12f), new(.16f, 1.38f, -.27f), .05f, .005f, Canvas, 7); else b.Box(new(.32f, .13f, .05f), new(.08f, 1.26f, 0), T);
                arm = new(.02f, .84f, .4f);
                a.Bar(new(0, 0, 0), new(.24f, -.08f, .02f), .1f, .1f, Skin).Ball(new(.2f, .2f, .2f), new(.27f, -.08f, .02f), Leather).Bar(new(.16f, -.34f, .02f), new(.44f, .42f, .02f), .04f, .04f, Wood, 8);
                a.Box(new(.3f, .32f, .62f), new(.48f, .5f, 0), Iron, new(0, 0, -20), .05f).Box(new(.33f, .35f, .1f), new(.48f, .5f, 0), T, new(0, 0, -20), .02f); break;

            case UnitKind.Lobber: Gunner(b, a, T, Deep, Iron, Gun, Metal, Black, false); b.Ball(new(.21f, .23f, .21f), new(-.44f, .86f, .02f), Skin).Box(new(.22f, .3f, .28f), new(-.46f, .62f, .02f), T).Ball(new(.26f, .17f, .26f), new(-.45f, .95f, .02f), T); arm = new(-.02f, .5f, 0); break;

            // A lobber at a glance. Up close: bare planks, crooked wooden wheels, a plugged barrel and a straw gunner with his arms out.
            case UnitKind.Decoy:
                Gunner(b, a, T, new(C("6e5436"), .85f), new(C("8a6a44"), .85f), new(C("39322c"), .9f), new(C("99917f"), .9f), new(C("54432f"), .95f), true); b.Ball(new(.21f, .24f, .21f), new(-.44f, .86f, .02f), Canvas).Box(new(.14f, .3f, .22f), new(-.46f, .62f, .02f), Straw).Ball(new(.27f, .16f, .27f), new(-.45f, .96f, .02f), Deep).Bar(new(-.46f, .7f, -.24f), new(-.46f, .7f, .28f), .025f, .025f, Wood, 6);
                arm = new(-.02f, .5f, 0); break;

            case UnitKind.Runner:
                b.Bar(new(.24f, .13f, .07f), new(-.02f, .46f, .05f), .045f, .075f, Deep).Bar(new(-.3f, .2f, -.07f), new(-.02f, .46f, -.05f), .045f, .075f, Deep);
                b.Bar(new(-.04f, .44f, 0), new(.16f, .8f, 0), .1f, .14f, T, 12).Bar(new(-.02f, .48f, 0), new(.02f, .54f, 0), .125f, .13f, Leather, 12).Ball(new(.2f, .21f, .19f), new(.26f, .92f, 0), Skin).Ball(new(.25f, .2f, .23f), new(.22f, .97f, 0), Trim);
                // A long scarf streaming behind is what says "fast".
                b.Bar(new(.14f, .82f, 0), new(.24f, .84f, 0), .13f, .12f, T, 10).Box(new(.34f, .035f, .16f), new(-.06f, .88f, .03f), T, new(0, 8, -12), .01f).Box(new(.34f, .035f, .13f), new(-.36f, .9f, .0f), T, new(0, -14, 8), .01f).Box(new(.22f, .03f, .09f), new(-.6f, .85f, .02f), T, new(0, 10, 18), .01f);
                arm = new(.14f, .72f, 0);
                foreach (int s in new[] { 1, -1 }) a.Bar(new(0, 0, s * .12f), new(.12f, -.08f, s * .3f), .045f, .04f, Skin, 8).Box(new(.42f, .025f, .1f), new(.34f, -.06f, s * .4f), Steel, new(0, s * -22, 0), .012f).Box(new(.05f, .05f, .17f), new(.14f, -.08f, s * .32f), Brass, new(0, s * -22, 0), .01f); break;

            case UnitKind.Shieldbearer:
                b.Bar(new(-.12f, .12f, .19f), new(-.12f, .5f, .13f), .11f, .13f, Deep).Bar(new(-.12f, .12f, -.19f), new(-.12f, .5f, -.13f), .11f, .13f, Deep).Box(new(.42f, .5f, .5f), new(-.12f, .74f, 0), Metal, default, .07f, 1.1f).Box(new(.45f, .1f, .53f), new(-.12f, .54f, 0), Leather);
                b.Ball(new(.3f, .24f, .28f), new(-.12f, 1f, .32f), T).Ball(new(.3f, .24f, .28f), new(-.12f, 1f, -.32f), T).Spin([new(.14f, 0), new(.17f, .1f), new(.15f, .22f), new(.08f, .29f), new(0, .3f)], new(-.08f, .98f, 0), Metal).Box(new(.03f, .05f, .2f), new(.07f, 1.12f, 0), Black, default, .005f);
                if (us) b.Box(new(.34f, .16f, .05f), new(-.1f, 1.33f, 0), T); else b.Bar(new(-.08f, 1.24f, 0), new(-.08f, 1.5f, 0), .05f, .005f, Trim, 7);
                // The wall of shield is the whole silhouette: three angled plates, tallest in the middle.
                // They lean back so their painted faces show from above.
                var keep = b.At; b.At = new(new Basis(Vector3.Back, .3f), new(.5f, .1f, 0));
                b.Box(new(.09f, 1.12f, .52f), new(0, .58f, 0), T, default, .03f).Box(new(.09f, 1f, .42f), new(-.08f, .56f, .43f), T, new(0, 24, 0), .03f).Box(new(.09f, 1f, .42f), new(-.08f, .56f, -.43f), T, new(0, -24, 0), .03f);
                b.Box(new(.11f, .06f, .54f), new(0, 1.15f, 0), Iron).Box(new(.11f, .06f, .4f), new(-.08f, 1.07f, .42f), Iron, new(0, 24, 0)).Box(new(.11f, .06f, .4f), new(-.08f, 1.07f, -.42f), Iron, new(0, -24, 0));
                b.Box(new(.04f, .86f, .1f), new(.055f, .56f, 0), Trim).Box(new(.04f, .1f, .44f), new(.055f, .66f, 0), Trim).Ball(new(.16f, .26f, .26f), new(.05f, .66f, 0), Metal); b.At = keep;
                arm = new(-.1f, .92f, .5f); a.Bar(new(-.6f, .1f, 0), new(.72f, .1f, 0), .03f, .03f, Wood, 8).Bar(new(.68f, .1f, 0), new(.98f, .1f, 0), .08f, .002f, Steel, 6).Ball(new(.17f, .17f, .17f), new(.05f, .1f, 0), Leather); break;

            case UnitKind.Worker:
                b.Bar(new(0, .12f, .1f), new(0, .42f, .07f), .07f, .085f, Leather).Bar(new(0, .12f, -.1f), new(0, .42f, -.07f), .07f, .085f, Leather).Box(new(.25f, .34f, .32f), new(0, .58f, 0), Hazard, default, .06f).Box(new(.27f, .1f, .34f), new(0, .57f, 0), T);
                b.Ball(new(.22f, .23f, .22f), new(.03f, .86f, 0), Skin).Spin([new(.19f, 0), new(.19f, .025f), new(.13f, .05f), new(.1f, .13f), new(0, .16f)], new(.02f, .9f, 0), T, default, 14, false, 2);
                b.Cyl(.2f, .14f, .34f, new(-.24f, .64f, 0), PaleWood, new(0, 0, 8), 8, true);
                arm = new(.06f, .66f, .18f); a.Bar(new(0, 0, 0), new(.18f, -.04f, 0), .05f, .045f, Hazard, 8).Bar(new(.14f, -.22f, 0), new(.3f, .34f, 0), .025f, .025f, Wood, 6).Bar(new(.28f, .32f, 0), new(.52f, .2f, 0), .045f, .01f, Steel, 6).Bar(new(.28f, .32f, 0), new(.08f, .4f, 0), .045f, .01f, Steel, 6); break;

            case UnitKind.Depot:
                // A squat stone keep with a stocked yard.
                b.Box(new(1.9f, .5f, 1.9f), new(0, .38f, 0), Stone, default, .07f).Box(new(1.45f, .8f, 1.45f), new(0, .95f, 0), Canvas, default, .05f, .94f);
                foreach (int x in new[] { 1, -1 }) foreach (int z in new[] { 1, -1 }) b.Cyl(.28f, .33f, 1.15f, new(x * .85f, .7f, z * .85f), Stone, default, 8, true).Cyl(0.02f, .4f, .45f, new(x * .85f, 1.48f, z * .85f), T, default, 8, true);
                b.Cyl(.05f, 1.15f, .85f, new(0, 1.75f, 0), T, new(0, 45, 0), 4, true).Box(new(.1f, .62f, .55f), new(.94f, .5f, 0), Wood).Box(new(.12f, .1f, .7f), new(.95f, .84f, 0), Brass); Flag(b, new(0, 2.1f, 0), T, Brass); break;

            case UnitKind.Barracks:
                // A long hall with a pitched roof and racks of weapons outside.
                b.Box(new(1.3f, .65f, 1.75f), new(-.1f, .48f, 0), Wood, default, .05f); foreach (float z in new[] { -.86f, -.29f, .29f, .86f }) b.Box(new(1.38f, .72f, .1f), new(-.1f, .5f, z), Leather, default, .02f);
                foreach (int s in new[] { 1, -1 }) b.Box(new(1.02f, .12f, 2.05f), new(-.1f + s * .4f, 1.06f, 0), T, new(0, 0, s * -38), .03f); b.Box(new(.16f, .14f, 2.12f), new(-.1f, 1.38f, 0), Trim).Box(new(.08f, .56f, .5f), new(.57f, .42f, 0), Black).Box(new(.1f, .08f, .62f), new(.58f, .72f, 0), Brass);
                foreach (float z in new[] { -.65f, -.5f, .5f, .65f }) b.Bar(new(.95f, .16f, z), new(.72f, .72f, z), .03f, .03f, Wood, 6).Bar(new(.73f, .69f, z), new(.67f, .87f, z), .05f, .002f, Steel, 6); Flag(b, new(-.1f, 1.4f, -.95f), T, Brass); break;
        }
        if (k is UnitKind.Keg or UnitKind.Harpooner or UnitKind.Medic or UnitKind.Jammer) arm = Special(k, b, a, us, T, Deep, Trim, Metal);
        return new(bs.Mesh(Paint), b.Mesh(Paint), a.Mesh(Paint), arm);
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
