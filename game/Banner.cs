using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>A captain's flag, carried high over his men. It leans toward the camera, never turns with him, and tells his state by how it moves.</summary>
public partial class Banner : Node3D
{
    /* The pennant flies well above the standard, so two captains side by side can both be read. */ float Tall => _h == Flag.Hound ? 5.1f : 3.95f; readonly Flag _h; readonly Vector2 _size; readonly ShaderMaterial _m; readonly StandardMaterial3D _air; readonly MeshInstance3D _ghost; readonly Node3D _staff = new(); float _phase = Random.Shared.NextSingle() * 9, _limp, _lit, _up, _show;
    static readonly Dictionary<Flag, Mesh> Poles = new(); static Mesh? _foot; readonly MeshInstance3D _below; /// <summary>How far it has fallen over, from 0 to 1. The captain is dead.</summary>
    public float Down; /// <summary>He is changing his flag: from 0 to 1. It dips to the ground beside him, and the other one swings up. 0 when he isn't.</summary>
    public float Turn;
    /// <summary>How far the flag is slid up its pole from where it usually flies, and how far it lets whoever is behind it show, from 0 to 1.</summary>
    public float Lift, Thin; public bool Hung;
    /// <summary>The middle of the cloth when it is not slid, the way it slides, half its size, and how far down it may go.</summary>
    public Vector3 Rest => Position + _staff.Basis * new Vector3(_h == Flag.Hound ? .04f + _size.X * .46f : 0, Tall - .14f - _size.Y / 2 + Crown / 2, 0); public Vector3 Way => _staff.Basis.Y; public Vector2 Half { get { var h = _h == Flag.Hound ? _size * new Vector2(.46f, .5f) : new Vector2(_size.X * .56f, (_size.Y + Crown) / 2); float tilt = MathF.Abs(_staff.Basis.X.Normalized().Y); return new(h.X + h.Y * tilt, h.Y + h.X * tilt); } } /* The horns on top of the standard count as part of it. */ float Crown => _h == Flag.Hound ? 0 : .62f; public float Room => Tall - _size.Y - 1.15f; public bool Horn { get; private set; }
    public Banner(Flag h, int team)
    {
        _h = h; bool hound = h == Flag.Hound; var size = _size = hound ? new Vector2(2.6f, .97f) : new Vector2(1.36f, 1.55f); AddChild(_staff); _staff.AddChild(new MeshInstance3D { Mesh = Pole(h), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // The pole goes on below his hand once the flag is slid up.
        _staff.AddChild(_below = new() { Mesh = _foot ??= new Sculpt().Bar(new(0, -5, 0), default, .05f, .05f, Wood, 8).Mesh(Models.Paint), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false });
        // Drawn after the fog, so a captain in plain sight never has his flag hidden by mist behind him.
        _m = new() { Shader = GD.Load<Shader>("res://shaders/banner.gdshader"), RenderPriority = 103 }; _m.SetShaderParameter("cloth", FlagArt.Cloth(h, team)); _m.SetShaderParameter("hanging", hound ? 0f : 1f); _m.SetShaderParameter("size", size);
        _staff.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = size, SubdivideWidth = hound ? 30 : 10, SubdivideDepth = hound ? 4 : 10, Orientation = PlaneMesh.OrientationEnum.Z }, MaterialOverride = _m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = hound ? new(.04f, Tall - .1f - size.Y / 2, .03f) : new(0, Tall - .16f - size.Y / 2, .09f), CustomAabb = new(new(-4, -4, -2), new(8, 8, 4)) });
        // While the horn is up his animal stands in the air over him, over everything else.
        var art = FlagArt.Emblem(h); float wide = Wide; _air = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, BillboardKeepScale = true, NoDepthTest = true, AlbedoTexture = art, RenderPriority = 104 };
        AddChild(_ghost = new() { Mesh = new QuadMesh { Size = new(wide, wide * art.GetHeight() / art.GetWidth()) }, MaterialOverride = _air, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false });
    }
    static readonly Sculpt.Paint Wood = new(new("4a3322"), .8f);
    Mesh Pole(Flag h)
    {
        if (Poles.TryGetValue(h, out var m)) return m; var s = new Sculpt(); var wood = Wood; var brass = new Sculpt.Paint(new("c08d3c"), .3f, .8f, .05f, .5f); var steel = new Sculpt.Paint(new("aab2b8"), .28f, .85f, .05f, .6f); var bone = new Sculpt.Paint(new("e4d6b0"), .55f, 0, .08f, .4f);
        s.Bar(default, new(0, Tall, 0), .05f, .04f, wood, 8);
        if (h == Flag.Hound) s.Bar(new(0, Tall - .02f, 0), new(0, Tall + .1f, 0), .07f, .06f, brass, 8).Bar(new(0, Tall + .08f, 0), new(0, Tall + .5f, 0), .1f, .004f, steel, 4);
        else if (h == Flag.Own)
        {
            s.Bar(new(-.76f, Tall - .12f, .05f), new(.76f, Tall - .12f, .05f), .055f, .055f, wood, 8); foreach (int q in new[] { -1, 1 }) s.Ball(new(.18f, .18f, .18f), new(q * .78f, Tall - .12f, .05f), brass);
            // A gilded spearhead over a brass collar.
            s.Bar(new(0, Tall - .04f, 0), new(0, Tall + .1f, 0), .1f, .07f, brass, 8).Bar(new(0, Tall + .1f, 0), new(0, Tall + .26f, 0), .03f, .13f, brass, 4).Bar(new(0, Tall + .26f, 0), new(0, Tall + .66f, 0), .13f, .004f, brass, 4);
        }
        else
        {
            s.Bar(new(-.76f, Tall - .12f, .05f), new(.76f, Tall - .12f, .05f), .055f, .055f, wood, 8); foreach (int q in new[] { -1, 1 }) { s.Ball(new(.18f, .18f, .18f), new(q * .78f, Tall - .12f, .05f), brass); Vector3 P(float t) { float a = Mathf.DegToRad(-150 + 400 * t), r = .235f * (1 - .6f * t); return new(q * (.30f + r * MathF.Cos(a)), Tall + .22f - r * MathF.Sin(a), .04f + .10f * t); } for (int i = 0; i < 12; i++) s.Bar(P(i / 12f), P((i + 1) / 12f), .088f - i * .006f, .083f - i * .006f, bone, 7); }
            s.Box(new(.23f, .38f, .18f), new(0, Tall + .14f, .06f), bone, default, .05f, .6f); foreach (int q in new[] { -1, 1 }) s.Box(new(.05f, .06f, .05f), new(q * .06f, Tall + .19f, .15f), new(new("17110f"), .9f), default, .01f);
        }
        return Poles[h] = s.Mesh(Models.Paint);
    }

    // A fallen flag lies flat, its pole pointing away to the right, so everyone can still see whose captain it was.
    static readonly Quaternion Lying = new Basis(new Vector3(MathF.Sin(.85f), 0, MathF.Cos(.85f)), new Vector3(MathF.Cos(.85f), 0, -MathF.Sin(.85f)), Vector3.Up).GetRotationQuaternion();

    /// <summary>Added to the animal in the air, so that it is never cut off by the edge of the screen.</summary>
    public Vector3 Nudge; /// <summary>How big that animal may be, so it does not fill the screen up close. And whether he is out of view: then the arrow at the edge of the screen speaks for him.</summary>
    public float Size = 1; public bool Away; public float Wide => _h == Flag.Hound ? 3.1f : 2.1f; public Vector3 Ghost => Position + _ghost.Position - Nudge;
    /// <param name="horn">From 0 to 1 while the horn is up, 0 when it isn't.</param>
    public void Step(Vector3 at, float dt, float horn, bool charging, bool worn)
    {
        float To(float v, float to, float rate) => Mathf.Lerp(v, to, 1 - MathF.Exp(-dt * rate)); bool up = Horn = horn > 0; _lit = To(_lit, up ? 1 : charging ? .22f : 0, up ? 16 : 5); _up = To(_up, up ? 1 : charging ? .35f : worn ? -.8f : 0, up ? 18 : 7); _limp = To(_limp, worn && Down <= 0 ? 1 : 0, worn ? 4 : 6);
        _phase += dt * (1 - Down) * (up ? 17 : charging ? 15 : worn ? 1.2f : _h == Flag.Hound ? 7.5f : 4.2f); _m.SetShaderParameter(Names.Phase, _phase); _m.SetShaderParameter(Names.Limp, _limp * (_h == Flag.Hound ? 1 : .6f)); _m.SetShaderParameter(Names.Lit, _lit); _m.SetShaderParameter(Names.Thin, Thin); _m.SetShaderParameter(Names.Fallen, Down);
        // It topples faster and faster, hits the ground and gives a little.
        float shake = up ? MathF.Sin(_phase * 3.1f) * .03f : 0, fall = Down < .8f ? Down * Down * 1.5625f : 1 - .05f * MathF.Sin((Down - .8f) * 5 * MathF.PI); if (Down > 0) { Lift = To(Lift, 0, 9); Thin = To(Thin, 0, 9); } Position = at + new Vector3(0, Mathf.Lerp(.35f + _up * .55f, .11f, fall), 0);
        float dip = Turn <= 0 ? 0 : 1 - MathF.Abs(2 * Turn - 1); dip = dip * dip * (3 - 2 * dip); if (Turn > .5f) _lit = MathF.Max(_lit, .8f * Turn);
        var stand = Quaternion.FromEuler(new(-.61f - .1f * _up + .35f * dip, 0, shake + (1 - dip) * _limp * (_h == Flag.Hound ? .22f : -.42f) + (charging ? .16f : 0) - 1.3f * dip)); _staff.Basis = new Basis(stand.Slerp(Lying, fall)).Scaled(Vector3.One * (1 + .22f * _lit) * (1 - .45f * dip)); _staff.Position = _staff.Basis.Y * Lift; _below.Visible = Lift > .02f && Down <= 0;
        // The animal leaps up in a tenth of a second and stays until the charge is under way.
        _show = up ? MathF.Min(1, _show + dt * 9) : MathF.Max(0, _show - dt * 2.6f); if (_ghost.Visible = _show > 0 && !Away) { float pop = up ? 1 + .35f * MathF.Exp(-horn * 9) + .1f * horn : 1.1f + (1 - _show) * .7f; _ghost.Position = _staff.Position + _staff.Basis * new Vector3(0, Tall + .35f, 0) + new Vector3(0, _h == Flag.Hound ? .55f : .95f, -.5f) + Nudge; _ghost.Scale = Vector3.One * pop * Size; _air.AlbedoColor = new(1.9f, 1.75f, 1.45f, up ? _show : _show * _show * .9f); }
    }
}
