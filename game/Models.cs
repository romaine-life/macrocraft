using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Miniatures built from simple shapes. Each faces +X and stands on a team-coloured base.</summary>
public static class Models
{
    static readonly Dictionary<(Color, float, float), StandardMaterial3D> Mats = new();
    public static StandardMaterial3D Mat(Color c, float rough = .7f, float metal = 0f)
    {
        if (Mats.TryGetValue((c, rough, metal), out var m)) return m;
        return Mats[(c, rough, metal)] = new() { AlbedoColor = c, Roughness = rough, Metallic = metal };
    }
    public static StandardMaterial3D Glow(Color c, float energy = 2f) => new() { AlbedoColor = c, EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = energy, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };

    static MeshInstance3D Add(Node3D p, Mesh m, Material mat, Vector3 at, Vector3 rot = default) { var i = new MeshInstance3D { Mesh = m, MaterialOverride = mat, Position = at, RotationDegrees = rot }; p.AddChild(i); return i; }
    static MeshInstance3D Box(Node3D p, float x, float y, float z, Material m, Vector3 at, Vector3 r = default) => Add(p, new BoxMesh { Size = new(x, y, z) }, m, at, r);
    static MeshInstance3D Cyl(Node3D p, float top, float bot, float h, Material m, Vector3 at, Vector3 r = default, int sides = 20) => Add(p, new CylinderMesh { TopRadius = top, BottomRadius = bot, Height = h, RadialSegments = sides }, m, at, r);
    static MeshInstance3D Ball(Node3D p, float r, Material m, Vector3 at) => Add(p, new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 20, Rings = 10 }, m, at);

    public sealed class Mini { public Node3D Root = new(), Body = new(), Arm = new(); public MeshInstance3D Base = null!; }

    public static Mini Build(UnitKind k, int team, float r)
    {
        var u = new Mini(); u.Root.AddChild(u.Body); u.Body.AddChild(u.Arm);
        var tc = team == 0 ? Ui.Mine : Ui.Theirs; var team1 = Mat(tc, .55f); var dark = Mat(tc.Darkened(.45f)); var metal = Mat(new("8d969c"), .35f, .7f); var gun = Mat(new("30363b"), .5f, .4f); var skin = Mat(new("d9a878")); var cloth = Mat(new("d9d2bf"));
        if (k is UnitKind.Depot or UnitKind.Barracks) { Building(u, k, r, team1, dark, metal, cloth); return u; }
        u.Base = Cyl(u.Root, r * .94f, r, .12f, team1, new(0, .06f, 0), default, 32); Cyl(u.Root, r * .8f, r * .8f, .02f, Mat(new("4b4a3f")), new(0, .125f, 0), default, 32);
        // A notch on the base shows which way the unit faces.
        Box(u.Body, r * .35f, .05f, r * .3f, Mat(Colors.White), new(r * .82f, .1f, 0));
        var B = u.Body; var A = u.Arm;
        switch (k)
        {
            case UnitKind.Rifle:
                Box(B, .13f, .34f, .12f, dark, new(0, .3f, .1f)); Box(B, .13f, .34f, .12f, dark, new(0, .3f, -.1f));
                Cyl(B, .19f, .15f, .4f, team1, new(0, .64f, 0)); Box(B, .14f, .3f, .28f, metal, new(-.2f, .68f, 0)); Ball(B, .13f, skin, new(.02f, .96f, 0)); Cyl(B, .1f, .16f, .1f, dark, new(0, 1.05f, 0));
                A.Position = new(.12f, .7f, .13f); Box(A, .62f, .08f, .07f, gun, new(.25f, 0, 0)); Box(A, .12f, .16f, .06f, gun, new(.05f, -.09f, 0)); break;
            case UnitKind.Brawler:
                Box(B, .18f, .32f, .17f, dark, new(0, .28f, .14f)); Box(B, .18f, .32f, .17f, dark, new(0, .28f, -.14f)); Cyl(B, .31f, .2f, .46f, team1, new(0, .66f, 0)); Ball(B, .15f, skin, new(.05f, 1f, 0));
                Ball(B, .15f, metal, new(0, .84f, .31f)); Ball(B, .15f, metal, new(0, .84f, -.31f));
                A.Position = new(.08f, .72f, .33f); Cyl(A, .035f, .035f, .7f, Mat(new("7a5434")), new(.2f, .06f, 0), new(0, 0, -65)); Box(A, .26f, .3f, .22f, metal, new(.5f, .2f, 0), new(0, 0, 25)); break;
            case UnitKind.Lobber:
                Box(B, .62f, .22f, .46f, team1, new(-.05f, .36f, 0)); foreach (var (x, z) in new[] { (.2f, .27f), (-.24f, .27f), (.2f, -.27f), (-.24f, -.27f) }) Cyl(B, .15f, .15f, .09f, gun, new(x, .27f, z), new(90, 0, 0));
                Box(B, .2f, .2f, .3f, dark, new(-.3f, .55f, 0)); Ball(B, .11f, skin, new(-.28f, .74f, 0)); A.Position = new(.02f, .5f, 0); Cyl(A, .15f, .12f, .62f, gun, new(.16f, .22f, 0), new(0, 0, -40)); Cyl(A, .17f, .17f, .08f, metal, new(.36f, .46f, 0), new(0, 0, -40)); break;
            case UnitKind.Runner:
                Box(B, .1f, .34f, .09f, dark, new(.08f, .28f, .09f), new(0, 0, 25)); Box(B, .1f, .34f, .09f, dark, new(-.1f, .28f, -.09f), new(0, 0, -25)); Cyl(B, .15f, .11f, .36f, team1, new(.07f, .56f, 0), new(0, 0, -28)); Ball(B, .115f, skin, new(.22f, .8f, 0));
                Box(B, .36f, .04f, .1f, cloth, new(-.05f, .82f, 0), new(0, 0, 12)); A.Position = new(.18f, .55f, 0); Box(A, .34f, .04f, .06f, metal, new(.2f, 0, .16f)); Box(A, .34f, .04f, .06f, metal, new(.2f, 0, -.16f)); break;
            case UnitKind.Shieldbearer:
                Box(B, .2f, .34f, .2f, dark, new(-.05f, .3f, .15f)); Box(B, .2f, .34f, .2f, dark, new(-.05f, .3f, -.15f)); Cyl(B, .32f, .25f, .52f, dark, new(-.05f, .72f, 0)); Ball(B, .17f, metal, new(-.02f, 1.1f, 0));
                Box(B, .09f, .95f, .92f, team1, new(.36f, .66f, 0)); Box(B, .11f, .08f, .96f, metal, new(.36f, 1.12f, 0)); Box(B, .11f, .08f, .96f, metal, new(.36f, .22f, 0)); Ball(B, .12f, metal, new(.42f, .68f, 0));
                A.Position = new(.1f, .7f, .46f); Cyl(A, .03f, .03f, .9f, Mat(new("7a5434")), new(.2f, .05f, 0), new(0, 0, -90)); Cyl(A, 0, .07f, .2f, metal, new(.72f, .05f, 0), new(0, 0, -90)); break;
            case UnitKind.Decoy:
                // Reads as a lobber at a glance; the cloth, the prop pole and the missing crew give it away.
                Box(B, .62f, .22f, .46f, cloth, new(-.05f, .36f, 0)); foreach (var (x, z) in new[] { (.2f, .27f), (-.24f, .27f), (.2f, -.27f), (-.24f, -.27f) }) Cyl(B, .15f, .15f, .06f, Mat(new("a9855a")), new(x, .27f, z), new(90, 0, 0));
                A.Position = new(.02f, .5f, 0); Cyl(A, .15f, .12f, .62f, Mat(new("a9855a")), new(.16f, .22f, 0), new(0, 0, -40)); Box(B, .3f, .3f, .03f, team1, new(-.3f, 1.05f, 0)); Cyl(B, .02f, .02f, .8f, Mat(new("7a5434")), new(-.3f, .8f, 0)); break;
            case UnitKind.Worker:
                Cyl(B, .16f, .13f, .42f, Mat(new("d6a740")), new(0, .5f, 0)); Ball(B, .12f, skin, new(.02f, .82f, 0)); Cyl(B, .13f, .15f, .08f, team1, new(0, .92f, 0)); A.Position = new(.12f, .55f, .12f); Cyl(A, .02f, .02f, .45f, Mat(new("7a5434")), new(.1f, .05f, 0), new(0, 0, -50)); Box(A, .06f, .3f, .05f, metal, new(.27f, .18f, 0), new(0, 0, 40)); break;
        }
        return u;
    }

    static void Building(Mini u, UnitKind k, float r, Material team1, Material dark, Material metal, Material cloth)
    {
        u.Base = Cyl(u.Root, r * .97f, r, .16f, team1, new(0, .08f, 0), default, 40); var B = u.Body; float s = r * 1.25f;
        if (k == UnitKind.Depot)
        {
            Box(B, s, .9f, s, cloth, new(0, .6f, 0)); Box(B, s * 1.08f, .16f, s * 1.08f, dark, new(0, 1.12f, 0)); Cyl(B, r * .32f, r * .42f, 1.0f, team1, new(0, 1.6f, 0), default, 8); Cyl(B, 0, r * .5f, .5f, dark, new(0, 2.35f, 0), default, 8); Box(B, .5f, .6f, .08f, dark, new(0, .45f, s / 2));
        }
        else
        {
            Box(B, s * 1.1f, .8f, s * .8f, cloth, new(0, .55f, 0)); var roof = Add(B, new PrismMesh { Size = new(s * .95f, .7f, s * 1.2f) }, dark, new(0, 1.3f, 0), new(0, 90, 0)); roof.Name = "Roof"; Box(B, .06f, .55f, .5f, dark, new(s * .56f, .43f, 0)); Cyl(B, .03f, .03f, 1.2f, metal, new(-s * .4f, 1.8f, 0)); Box(B, .5f, .3f, .03f, team1, new(-s * .4f + .27f, 2.2f, 0));
        }
    }
}
