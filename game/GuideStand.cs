using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2; using Shape = Macrocraft.Game.Effects.Shape;
namespace Macrocraft.Game;

public partial class BattleView
{
    /// <summary>One miniature that moves the way it does in a fight, for standing it somewhere else. Left alone it shows what it does every few seconds.</summary>
    public sealed class Puppet
    {
        readonly UnitView _v; UnitFrame _f; readonly UnitStats _s; readonly Banner? _flag; float _t = 1.4f; int _done = -1; public readonly UnitKind Kind; public Node3D Root => _v.M.Root;
        /// <summary>Up to a second of each of these, for drawing what goes with them: a shot or a blow just now, how far a fuse has burned, a field is up or a beam is warm.</summary>
        public float Fuse => _f.Fuse; public float Field => _f.Field; public bool Mending => _f.Mends != 0; public bool Struck { get; private set; } public float Raised { get; private set; }

        public Puppet(UnitKind kind, int team, UnitStats s, Flag flag = Flag.None)
        {
            Kind = kind; _s = s; _v = new() { M = Models.Build(kind, team, s.Radius) }; _f = new() { Id = 1, Kind = kind, Team = team, Radius = s.Radius, Reach = s.Reach, Flag = flag, Captain = flag != Flag.None };
            if (flag != Flag.None) _v.Lead = new() { Horn = Models.Promote(_v.M, kind, team, flag), Flag = _flag = new Banner(flag, team) };
        }
        /// <summary>His flag. It keeps facing the camera, so it must not be put on anything that turns.</summary>
        public Banner? Banner => _flag;

        /// <param name="horn">For a captain, how far his horn is up, from 0 to 1.</param>
        public void Step(float dt, float horn = 0, bool charging = false, bool worn = false)
        {
            _t += dt; Struck = false; bool moving = charging; _f.Vel = default; _f.Phase = Phase.Ready; _f.Reload = 0; _f.HookAim = 0; _f.Thrown = false; _f.Mends = 0; _f.Fuse = 0; _f.Horn = horn; _f.Charging = charging ? 1 : 0; _f.WornOut = worn ? 1 : 0; bool Once(int n) { if (_done == n) return false; _done = n; return true; }
            if (_flag == null) switch (Kind)
            {
                // Rolls, lights its fuse, and thinks better of it.
                case UnitKind.Keg: { float c = _t % 7.5f; moving = c is > 2 and < 3.7f; if (moving) _f.Vel = new(_s.Speed * .7f, 0); if (c is > 4.3f and < 5.5f) _f.Fuse = MathF.Min(1, (c - 4.3f) / 1.1f); break; }
                case UnitKind.Harpooner: { float c = _t % 6; if (c is > 2 and < 2.6f) _f.HookAim = (c - 2) / .6f; else if (c is >= 2.6f and < 3.7f) { _f.Thrown = c > 2.68f; if (Once((int)(_t / 6))) Hit(1); } break; }
                case UnitKind.Medic: _f.Mends = _t % 7 is > 2 and < 5.4f ? 1 : 0; break;
                case UnitKind.Jammer: { float c = _t % 8; _f.Field = Math.Clamp(c < 5.6f ? (c - 2) / .8f : 1 - (c - 5.6f) / .5f, 0, 1); break; }
                case UnitKind.Decoy: moving = _t % 5 is > 2.4f and < 3.4f; break;
                default:
                {
                    // Three blows or shots at its own pace, then a rest.
                    float every = MathF.Max(.5f, _s.Cooldown), wind = MathF.Max(.16f, _s.Windup), loop = 3 * every + 2.6f, c = _t % loop - 2; if (c < 0) break; int n = (int)(c / every); float into = c - n * every; if (n >= 3) break;
                    if (into < wind) _f.Phase = Phase.Windup; else { if (Once((int)(_t / loop) * 3 + n)) Hit(Kind == UnitKind.Lobber ? 1.5f : 1); _f.Reload = 1 - (into - wind) / MathF.Max(.1f, every - wind); } break;
                }
            }
            _v.Kick = MathF.Max(0, _v.Kick - dt * 6.5f); _v.Walk = moving ? _v.Walk + dt * (Kind == UnitKind.Runner ? 21 : 15) : Mathf.MoveToward(_v.Walk % MathF.PI, 0, dt * 20); Pose(_v, _f, moving, dt); PoseHeart(_v, _f, moving, dt); Raised = _v.Raise;
            if (_v.Lead is { } c2) { c2.Lift = Mathf.MoveToward(c2.Lift, horn > 0 ? 1 : 0, dt * (horn > 0 ? 7 : 2.2f)); Models.Blow(c2.Horn, Kind, c2.Lift * c2.Lift * (3 - 2 * c2.Lift)); }
        }
        void Hit(float kick) { _v.Kick = kick; Struck = true; }
    }
}

/// <summary>A lit stand with one figure on it, or two side by side. It turns slowly by itself, or by hand when dragged.</summary>
public partial class GuideStand : Control
{
    sealed class Post { public Node3D At = new(), Turn = new(); public BattleView.Puppet? Who; public float Yaw = .55f, Rise; }
    readonly SubViewport _view = new() { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false }; readonly Camera3D _cam = new() { Fov = 25, Near = .5f, Far = 60 }; readonly Effects _fx = new(); readonly List<Post> _posts = new(); readonly List<SpotLight3D> _lamps = new(); Post? _held; float _hands, _grip; static Mesh? _stand;
    /// <summary>For two captains: what each is doing, from the clock of the page.</summary>
    public Func<int, (float Horn, bool Charging, bool Worn)>? Doing;

    public GuideStand() { MouseFilter = MouseFilterEnum.Stop; MouseDefaultCursorShape = CursorShape.Drag; }
    public override void _Ready()
    {
        AddChild(_view); AddChild(new TextureRect { Texture = _view.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore }.Full());
        _view.AddChild(new WorldEnvironment { Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new(Dark), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new("8ea6c4"), AmbientLightEnergy = .3f, Sky = BattleView.Room(), ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 4.5f, TonemapExposure = 1.1f, SsaoEnabled = true, SsaoRadius = .5f, SsaoIntensity = 2.4f, GlowEnabled = true, GlowIntensity = .55f, GlowStrength = .9f, GlowBloom = 0, GlowHdrThreshold = 1.2f, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
        } });
        // A cold light from behind that catches shoulders and barrels, and a little from the front so that nothing is lost in the dark.
        _view.AddChild(new DirectionalLight3D { RotationDegrees = new(-22, 150, 0), LightEnergy = 1.5f, LightColor = new("8fb4f0"), LightCullMask = 1 }); _view.AddChild(new DirectionalLight3D { RotationDegrees = new(-14, 28, 0), LightEnergy = .4f, LightColor = new("b9cbe0"), LightCullMask = 1 });
        // The floor only takes the lamp's light, and fades into the dark behind, so that no edge of it shows.
        var fade = new GradientTexture2D { Width = 256, Height = 256, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(.5f, .5f), FillTo = new(1, .5f), Gradient = new Gradient { Offsets = [0, .16f, .5f, 1], Colors = [new("3a444d"), new("323b43"), new("10151a"), Colors.Black] } };
        _view.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new(26, 26) }, Position = new(0, Floor, 0), Layers = 2, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { AlbedoTexture = fade, Roughness = 1, MetallicSpecular = 0, EmissionEnabled = true, Emission = new(Dark) } });
        _view.AddChild(_cam); _view.AddChild(_fx); _cam.MakeCurrent(); Aim();
    }

    const string Dark = "080b0e"; const float Floor = -.37f;
    static Mesh Stand()
    {
        if (_stand != null) return _stand; var s = new Sculpt(); var dark = new Sculpt.Paint(new("2b343c"), .36f, .75f, 0, .4f); var steel = new Sculpt.Paint(new("93a1ab"), .3f, .85f, 0, .5f); var lit = new Sculpt.Paint(new("4aa3ff"), .3f, 0, .85f, .2f); var top = new Sculpt.Paint(new("20272d"), .55f, .5f, 0, .2f);
        s.Spin([new(1.13f, Floor), new(1.13f, -.31f), new(1.05f, -.25f), new(1.05f, -.08f), new(1.01f, -.03f), new(.95f, -.012f)], default, dark, default, 72).Spin([new(.955f, -.012f), new(0, -.012f)], default, top, default, 72).Spin([new(1.052f, -.185f), new(1.06f, -.18f), new(1.06f, -.152f), new(1.052f, -.147f)], default, lit, default, 72);
        // Marks round the edge, like the dial of an instrument. They also show that it turns.
        for (int i = 0; i < 36; i++) { float a = i * MathF.Tau / 36; bool big = i % 9 == 0; s.Box(new(big ? .13f : .06f, .01f, big ? .022f : .012f), new(MathF.Cos(a) * (big ? .85f : .885f), -.008f, MathF.Sin(a) * (big ? .85f : .885f)), steel, new(0, -Mathf.RadToDeg(a), 0), .002f); } return _stand = s.Mesh(Models.Paint);
    }

    /// <summary>Puts somebody on the stand. A captain comes with his flag.</summary>
    public void Show(params (UnitKind Kind, int Team, Flag Flag)[] who)
    {
        while (_posts.Count > who.Length) { _posts[^1].At.QueueFree(); _posts[^1].Who?.Banner?.QueueFree(); _posts.RemoveAt(_posts.Count - 1); _lamps[^1].QueueFree(); _lamps.RemoveAt(_lamps.Count - 1); }
        while (_posts.Count < who.Length) { var p = new Post(); p.At.AddChild(p.Turn); p.Turn.AddChild(new MeshInstance3D { Mesh = Stand() }); _view.AddChild(p.At); _posts.Add(p); var l = new SpotLight3D { SpotRange = 14, SpotAngle = 17, SpotAngleAttenuation = .9f, SpotAttenuation = .3f, LightColor = new("ffe0b6"), ShadowEnabled = true, ShadowBlur = 1.4f, LightEnergy = 0 }; _view.AddChild(l); _lamps.Add(l); }
        for (int i = 0; i < who.Length; i++)
        {
            var (kind, team, flag) = who[i]; var p = _posts[i]; p.At.Position = Spot(i); p.Who?.Root.QueueFree(); p.Who?.Banner?.QueueFree(); p.Who = new(kind, team, Profile.Tuning[kind], flag); p.Turn.AddChild(p.Who.Root); p.Rise = 0; if (p.Who.Banner is { } b) _view.AddChild(b);
            _lamps[i].LookAtFromPosition(Spot(i) + new Vector3(-2.6f, 6.2f, 4.2f), Spot(i) + new Vector3(0, .55f, 0)); p.Yaw = who.Length > 1 ? i == 0 ? .75f : 2.4f : .55f;
        }
        _fx.Clear(); Aim(); Visible = who.Length > 0; _view.RenderTargetUpdateMode = Visible ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled; // Pages without a figure don't pay for one.
    }
    Vector3 Spot(int i) => _posts.Count < 2 ? Vector3.Zero : new((i - .5f) * 3.5f, 0, 0);
    /// <summary>One figure fills the picture. Two stand further off, with room for their flags.</summary>
    void Aim() { if (!_cam.IsInsideTree()) return; bool two = _posts.Count > 1; var at = new Vector3(0, two ? 1.72f : .56f, 0); float far = two ? 17.5f : 5.75f, tilt = Mathf.DegToRad(two ? 12 : 13); _cam.LookAtFromPosition(at + new Vector3(0, MathF.Sin(tilt), MathF.Cos(tilt)) * far, at); }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { _held = b.Pressed && _posts.Count > 0 ? _posts[_posts.Count > 1 && b.Position.X > Size.X / 2 ? 1 : 0] : null; _grip = b.Position.X; AcceptEvent(); }
        // What faces you goes where the hand goes.
        else if (e is InputEventMouseMotion m && _held != null) { _held.Yaw -= (m.Position.X - _grip) * .011f; _grip = m.Position.X; _hands = 1.6f; AcceptEvent(); }
    }

    public override void _Process(double d)
    {
        float dt = (float)Math.Min(d, .1); var want = (Vector2I)(Size * MenuParts.Px(this)).Round(); if (want.X > 8 && _view.Size != want) _view.Size = want; _hands = MathF.Max(0, _hands - dt); _fx.Begin(_cam);
        for (int i = 0; i < _posts.Count; i++)
        {
            var p = _posts[i]; if (p.Who is not { } who) continue; if (_held == null && _hands <= 0 && _posts.Count < 2) p.Yaw += dt * .42f; p.Turn.Rotation = new(0, -p.Yaw, 0); p.Rise = MathF.Min(1, p.Rise + dt * 3.6f); float up = 1 - MathF.Pow(1 - p.Rise, 3); who.Root.Position = new(0, (1 - up) * .16f, 0); who.Root.Scale = Vector3.One * (.93f + .07f * up); _lamps[i].LightEnergy = 9.5f * (.25f + .75f * up);
            var (horn, charging, worn) = Doing?.Invoke(i) ?? default; who.Step(dt, horn, charging, worn); who.Banner?.Step(p.At.Position, dt, horn, charging, worn); Touches(p, who, dt);
        }
        _fx.End(dt);
    }

    /// <summary>What goes with the figure's moves: a flash at the barrel, a spark on the fuse, the light of a beam and the edge of a field.</summary>
    void Touches(Post p, BattleView.Puppet who, float dt)
    {
        var face = new Vector3(MathF.Cos(p.Yaw), 0, MathF.Sin(p.Yaw)); var at = p.At.Position; float now = Time.GetTicksMsec() * .001f;
        if (who.Struck && who.Kind == UnitKind.Rifle) { var m = at + face * .95f + new Vector3(0, .84f, 0); _fx.Glow(m, new("ffdf9e"), .42f, .07f, 2.4f, Shape.Star); _fx.Beam(m, m + face * 3.2f, new("bfe2ff"), .035f, .09f, 1.8f); _fx.Smoke(m, face * .5f + new Vector3(0, .5f, 0), new(.6f, .6f, .6f, .25f), .06f, .26f, .6f); }
        if (who.Struck && who.Kind == UnitKind.Lobber) { var m = at + face * .5f + new Vector3(0, 1.2f, 0); _fx.Glow(m, new("ffb257"), .7f, .1f, 2.4f, Shape.Star); for (int i = 0; i < 5; i++) _fx.Smoke(m, face * _fx.R(.4f, 1.6f) + new Vector3(_fx.R(-.4f, .4f), _fx.R(.6f, 1.8f), _fx.R(-.4f, .4f)), new(.42f, .4f, .38f, .4f), .12f, .42f, _fx.R(.6f, 1.1f)); }
        if (who.Struck && who.Kind is UnitKind.Brawler or UnitKind.Shieldbearer or UnitKind.Runner && who.Struck) _fx.Arc(at + new Vector3(0, .72f, 0), p.Yaw, new("fff0d8"), who.Kind == UnitKind.Runner ? .75f : .95f, .8f, .13f, .8f);
        if (who.Kind == UnitKind.Keg) { _fx.Facing(Shape.Glow, at + new Vector3(0, .97f + MathF.Sin(now * 31) * .02f, 0), .1f + .24f * who.Fuse, new("ffb257"), 0, 1, 1.2f + who.Fuse * 2); if (who.Fuse > 0) { _fx.Flat(Shape.Danger, at + new Vector3(0, .01f, 0), .92f, new("8fc4ff"), who.Fuse, .35f, 1); if (_fx.R() < .5f) _fx.Chip(at + new Vector3(0, 1, 0), new(_fx.R(-1.4f, 1.4f), _fx.R(1, 2.4f), _fx.R(-1.4f, 1.4f)), new("ffb257"), .03f, .25f); } }
        if (who.Kind == UnitKind.Medic && who.Mending) { var m = at + face * .5f + new Vector3(0, .95f, 0); _fx.Facing(Shape.Glow, m, .42f + .06f * MathF.Sin(now * 7), Models.Healing with { A = .55f }, 0, .95f, 1.3f); if (_fx.R() < .12f) _fx.Glow(m + new Vector3(_fx.R(-.25f, .25f), _fx.R(-.2f, .3f), _fx.R(-.25f, .25f)), Models.Healing, .1f, .5f, 1.5f, Shape.Star); }
        if (who.Kind == UnitKind.Jammer && who.Field > 0) { _fx.Flat(Shape.Ring, at + new Vector3(0, .012f, 0), .9f * who.Field, Models.Violet, .05f, .5f, 1.6f); float t = now * .7f % 1; _fx.Flat(Shape.Ring, at + new Vector3(0, .012f, 0), .9f * t * who.Field, Models.Violet with { A = .5f * (1 - t) }, .06f, .5f, 1.2f); }
    }
}
