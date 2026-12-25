using Godot; using Macrocraft.Sim;
using P = Macrocraft.Game.Sculpt.Paint;
namespace Macrocraft.Game;

// What makes a captain out of any soldier: a great helm over his head, a cloak, and a horn.
public static partial class Models
{
    /// <summary>How much bigger a captain is than his men. His base stays the size it is in the rules.</summary>
    public const float CaptainSize = 1.3f;
    static readonly Dictionary<(UnitKind, int, Flag), Mesh> Helms = new(); static Mesh? _horn;
    /// <summary>Where the middle of the head is, before any scaling.</summary>
    static Vector3 Head(UnitKind k) => k switch { UnitKind.Brawler => new(.13f, 1.13f, 0), UnitKind.Rifle => new(.04f, 1.12f, 0), UnitKind.Lobber or UnitKind.Decoy => new(-.43f, .93f, .02f), UnitKind.Runner => new(.27f, .93f, 0), UnitKind.Shieldbearer => new(-.07f, 1.19f, 0), _ => new(.04f, 1.05f, 0) };

    /// <summary>Turns a miniature into a captain. The horn is a separate piece, so he can lift it.</summary>
    public static MeshInstance3D Promote(Mini m, UnitKind k, int team, Flag h)
    {
        m.Body.AddChild(new MeshInstance3D { Name = "Helm", Mesh = HelmOf(k, team, h) }); m.Body.Scale = Vector3.One * CaptainSize;
        var horn = new MeshInstance3D { Mesh = _horn ??= Horn() }; m.Body.AddChild(horn); Blow(horn, k, 0); return horn;
    }
    static Mesh HelmOf(UnitKind k, int team, Flag h) => Helms.TryGetValue((k, team, h), out var helm) ? helm : Helms[(k, team, h)] = Helm(Head(k), team == 0 ? Ours : Foe, h);
    /// <summary>Another flag, another helmet.</summary>
    public static void Crest(Mini m, UnitKind k, int team, Flag h) { if (m.Body.GetNodeOrNull<MeshInstance3D>("Helm") is { } helm) helm.Mesh = HelmOf(k, team, h); }
    /// <summary>Puts the horn anywhere between the hip (0) and the mouth (1).</summary>
    public static void Blow(Node3D horn, UnitKind k, float up)
    {
        var hip = new Vector3(-.08f, .62f, -.4f); var mouth = Head(k) + new Vector3(.17f, .0f, 0); horn.Position = hip.Lerp(mouth, up) + new Vector3(0, .2f * MathF.Sin(up * MathF.PI), 0);
        horn.Quaternion = new Quaternion(new Basis(Vector3.Back, -2.2f) * new Basis(Vector3.Up, .6f)).Slerp(new Quaternion(new Basis(Vector3.Back, .5f)), up); horn.Scale = Vector3.One * (.85f + .5f * up);
    }

    static Mesh Helm(Vector3 at, Kitbag kit, Flag h)
    {
        var s = new Sculpt(); var steel = new P(C("b9c1c6"), .26f, .9f, .04f, .6f); var brass = new P(C("c9963f"), .3f, .8f, .06f, .5f); var bone = new P(C("e4d6b0"), .55f, 0, .06f, .4f);
        s.At = new(Basis.Identity.Scaled(Vector3.One * 1.28f), at + new Vector3(0, .05f, 0));
        // A flat-topped bucket of bright steel with a lit slit: no other piece on the table has one.
        s.Spin([new(.15f, -.2f), new(.175f, -.19f), new(.168f, -.02f), new(.15f, .13f), new(.11f, .175f), new(0, .185f)], default, steel, default, 12, true).Box(new(.05f, .04f, .26f), new(.15f, .03f, 0), Black, default, .008f).Box(new(.03f, .022f, .2f), new(.168f, .03f, 0), kit.Light, default, .004f).Box(new(.035f, .3f, .035f), new(.168f, -.02f, 0), brass, new(0, 0, 4), .008f).Spin([new(.178f, 0), new(.185f, .02f), new(.176f, .045f)], new(0, .055f, 0), brass, default, 12, true);
        if (h == Sim.Flag.Ram) foreach (int q in new[] { -1, 1 }) { Vector3 R(float t) => new(-.02f - .17f * MathF.Cos(t), .06f + .17f * MathF.Sin(t), q * (.17f + t * .045f)); for (int i = 0; i < 9; i++) s.Bar(R(.9f - i * .55f), R(.9f - (i + 1) * .55f), .075f - i * .007f, .068f - i * .007f, bone, 7); }
        else if (h == Sim.Flag.Own)
        {
            // A tall crest of plumes from brow to nape, in the colour of his side.
            for (int i = 0; i < 7; i++) { float a = -.35f + i * .38f, high = .17f - .012f * i; s.Bar(new(.10f * MathF.Cos(a + .5f) - .02f, .16f + .06f * MathF.Sin(a + .9f), 0), new((.10f + high) * MathF.Cos(a + .55f) - .10f, .19f + (.10f + high) * MathF.Sin(a + .95f), 0), .035f, .075f, i % 3 == 1 ? bone : kit.Team, 6); }
        }
        else
        {
            // Pricked ears and a mane that flies behind him.
            foreach (int q in new[] { -1, 1 }) s.Bar(new(-.02f, .12f, q * .1f), new(-.12f, .4f, q * .15f), .06f, .004f, bone, 5); for (int i = 0; i < 4; i++) s.Box(new(.2f, .07f - i * .01f, .07f), new(-.1f - i * .15f, .2f - i * .035f - i * i * .012f, 0), i % 2 == 0 ? bone : kit.Team, new(0, 0, 14 + i * 9), .015f);
        }
        // Mail collar and a heavy cloak.
        s.At = new(Basis.Identity, new(at.X, at.Y - .2f, at.Z)); s.Spin([new(.2f, -.05f), new(.24f, -.03f), new(.17f, .06f)], default, kit.Plate, default, 12); s.Box(new(.06f, .62f, .52f), new(-.3f, -.3f, 0), kit.Cloth, new(0, 0, -14), .02f, .72f).Box(new(.05f, .07f, .54f), new(-.375f, -.59f, 0), kit.Team, new(0, 0, -14), .012f);
        return s.Mesh(Lined);
    }
    static Mesh Horn()
    {
        // A war horn as long as his arm, curling up from the mouthpiece to a wide bell.
        var s = new Sculpt(); var bone = new P(C("efe0b8"), .4f, 0, .06f, .5f); var brass = new P(C("d29d40"), .28f, .85f, .06f, .5f); Vector3 At(float t) => new(.62f * t, .30f * t * t - .06f * MathF.Sin(t * MathF.PI), 0);
        for (int i = 0; i < 8; i++) s.Bar(At(i / 8f), At((i + 1) / 8f), .026f + i * .0125f, .026f + (i + 1) * .0125f, i is 2 or 5 ? brass : bone, 9); var d = (At(1) - At(.9f)).Normalized(); s.Bar(At(1), At(1) + d * .07f, .13f, .175f, brass, 12).Bar(At(1) + d * .066f, At(1) + d * .075f, .15f, .15f, Black, 12); return s.Mesh(Lined);
    }
}
