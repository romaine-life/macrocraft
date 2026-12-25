using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>Draws recorded frames as a war table. Knows nothing about input or rules.</summary>
public partial class BattleView : Node3D
{
    public Camera3D Cam = null!; public Vector2 Focus; public float Zoom = 21;
    readonly Dictionary<int, UnitView> _views = new(); readonly List<Fx> _fx = new(); readonly List<(Node3D N, MeshInstance3D Shadow)> _shells = new(); readonly List<MeshInstance3D> _rings = new();
    float _w, _h, _shake; public HashSet<int> Selected = new(); Node3D _dead = null!;
    static readonly QuadMesh Quad = new() { Size = Vector2.One };

    sealed class UnitView { public Models.Mini M = null!; public MeshInstance3D Ring = null!; public float Yaw, Walk, Kick, Flash; public UnitFrame F; public Vector3 At; }
    sealed class Fx { public Node3D N = null!; public float T, Life; public Action<Node3D, float> Go = null!; }

    public static Vector3 W(V2 p, float y = 0) => new(p.X, y, p.Y);

    public void SetUp(Scenario s)
    {
        _w = s.Width; _h = s.Height; Focus = new(_w / 2, _h / 2);
        AddChild(new WorldEnvironment { Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new("171b1e"), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new("b9c8d6"), AmbientLightEnergy = .55f,
            TonemapMode = Godot.Environment.ToneMapper.Aces, TonemapWhite = 5f, SsaoEnabled = true, SsaoIntensity = 1.6f, GlowEnabled = true, GlowIntensity = .5f, GlowHdrThreshold = 1.1f,
        } });
        AddChild(new DirectionalLight3D { RotationDegrees = new(-52, -38, 0), LightEnergy = 1.35f, LightColor = new("fff0d8"), ShadowEnabled = true, DirectionalShadowMaxDistance = 90, ShadowBlur = 1.2f });
        var noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = .012f, FractalOctaves = 5 };
        var ramp = new Gradient { Colors = [new("77805a"), new("8d9166"), new("a09d73")], Offsets = [0, .5f, 1] };
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new(_w, _h) }, Position = new(_w / 2, 0, _h / 2), MaterialOverride = new StandardMaterial3D { AlbedoTexture = new NoiseTexture2D { Noise = noise, ColorRamp = ramp, Width = 1024, Height = 1024, Seamless = true }, Roughness = .95f } });
        // The table's wooden frame.
        var wood = Models.Mat(new("4a3526"), .6f);
        foreach (var (x, z, sx, sz) in new[] { (_w / 2, -.6f, _w + 2.4f, 1.2f), (_w / 2, _h + .6f, _w + 2.4f, 1.2f), (-.6f, _h / 2, 1.2f, _h), (_w + .6f, _h / 2, 1.2f, _h) })
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(sx, .7f, sz) }, Position = new(x, .05f, z), MaterialOverride = wood });
        var rock = Models.Mat(new("6f6c66"), .9f); var top = Models.Mat(new("8b8779"), .9f);
        foreach (var w in s.Walls)
        {
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(w.W, 1.1f, w.H) }, Position = new(w.X + w.W / 2, .55f, w.Y + w.H / 2), MaterialOverride = rock });
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(MathF.Max(.2f, w.W - .25f), .14f, MathF.Max(.2f, w.H - .25f)) }, Position = new(w.X + w.W / 2, 1.15f, w.Y + w.H / 2), MaterialOverride = top });
        }
        AddChild(_dead = new Node3D());
        AddChild(Cam = new Camera3D { Fov = 38, Near = 1, Far = 160 }); PlaceCamera(0); Cam.MakeCurrent();
    }

    void PlaceCamera(float dt)
    {
        Focus = new(Mathf.Clamp(Focus.X, 0, _w), Mathf.Clamp(Focus.Y, 0, _h)); _shake = MathF.Max(0, _shake - dt * 1.6f);
        var off = new Vector3(MathF.Sin(Time.GetTicksMsec() * .07f), MathF.Cos(Time.GetTicksMsec() * .09f), 0) * _shake * .16f;
        Cam.Position = new Vector3(Focus.X, Zoom * .86f, Focus.Y + Zoom * .56f) + off; Cam.RotationDegrees = new(-57, 0, 0);
    }

    /// <summary>The point on the table under a screen position.</summary>
    public V2 Ground(Vector2 screen)
    {
        var o = Cam.ProjectRayOrigin(screen); var d = Cam.ProjectRayNormal(screen); float t = d.Y < -1e-4f ? -o.Y / d.Y : 0; var p = o + d * t; return new(p.X, p.Z);
    }
    public Vector2 Screen(V2 p, float y = 0) => Cam.UnprojectPosition(W(p, y));
    public Vector3? At(int id) => _views.TryGetValue(id, out var v) ? v.At : null;

    /// <summary>Forget everything in flight, for jumping around a replay.</summary>
    public void Reset() { foreach (var f in _fx) f.N.QueueFree(); _fx.Clear(); }

    public void Draw(Frame a, Frame b, float k, float dt, bool showAll)
    {
        PlaceCamera(dt);
        var old = new Dictionary<int, UnitFrame>(a.Units.Length); foreach (var u in a.Units) old[u.Id] = u;
        var live = new HashSet<int>();
        for (int i = 0; i < b.Units.Length; i++)
        {
            var f = b.Units[i]; live.Add(f.Id);
            if (!_views.TryGetValue(f.Id, out var v))
            {
                v = _views[f.Id] = new() { M = Models.Build(f.Kind, f.Team, f.Radius), Yaw = f.Facing };
                v.Ring = new() { Mesh = new TorusMesh { InnerRadius = f.Radius + .05f, OuterRadius = f.Radius + .13f, Rings = 40, RingSegments = 6 }, MaterialOverride = Models.Glow(new("fff3b8"), 1.2f), Position = new(0, .06f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                v.M.Root.AddChild(v.Ring); AddChild(v.M.Root);
            }
            var p0 = old.TryGetValue(f.Id, out var o) ? o.Pos : f.Pos; var p = V2.Lerp(p0, f.Pos, k); bool moving = (f.Pos - p0).LengthSquared() > 1e-5f;
            v.F = f; v.At = W(p); v.M.Root.Position = v.At; v.M.Root.Visible = showAll || b.Seen[i]; v.Ring.Visible = Selected.Contains(f.Id);
            v.Yaw = Mathf.LerpAngle(v.Yaw, f.Facing, Math.Min(1, dt * 22)); v.Kick = MathF.Max(0, v.Kick - dt * 7); v.Walk = moving ? v.Walk + dt * 15 : Mathf.MoveToward(v.Walk % MathF.Tau, 0, dt * 20);
            // Miniatures hop along like pieces being walked across a table.
            v.M.Body.Rotation = new(0, -v.Yaw, 0); v.M.Body.Position = new Vector3(MathF.Cos(v.Yaw), 0, MathF.Sin(v.Yaw)) * (f.Kind is UnitKind.Rifle or UnitKind.Lobber ? -.09f : .22f) * v.Kick + new Vector3(0, moving ? MathF.Abs(MathF.Sin(v.Walk)) * .09f : 0, 0);
            v.M.Arm.Rotation = f.Kind is UnitKind.Rifle or UnitKind.Lobber ? new(0, 0, v.Kick * .25f) : new(0, 0, f.Phase == Phase.Windup ? .9f : -v.Kick * 1.1f);
        }
        foreach (var id in _views.Keys.Where(x => !live.Contains(x)).ToList()) { _views[id].M.Root.QueueFree(); _views.Remove(id); }
        DrawShells(b, k); for (int i = _fx.Count - 1; i >= 0; i--) { var f = _fx[i]; f.T += dt; if (f.T >= f.Life) { f.N.QueueFree(); _fx.RemoveAt(i); } else f.Go(f.N, f.T / f.Life); }
    }

    void DrawShells(Frame f, float k)
    {
        while (_shells.Count < f.Shells.Length)
        {
            var n = new Node3D(); n.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = .2f, Height = .4f }, MaterialOverride = Models.Glow(new("ffb14a"), 2.5f) }); AddChild(n);
            var sh = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1, BottomRadius = 1, Height = .02f, RadialSegments = 40 }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = Models.Glow(new(1, .3f, .15f, .35f), .6f) }; AddChild(sh); _shells.Add((n, sh));
        }
        for (int i = 0; i < _shells.Count; i++)
        {
            var (n, sh) = _shells[i]; if (i >= f.Shells.Length) { n.Visible = sh.Visible = false; continue; }
            var s = f.Shells[i]; float t = Math.Clamp((f.Tick - 1 + k - s.Fired) / Math.Max(1, s.Lands - s.Fired), 0, 1);
            // Until it is revealed, the shell appears to head for the unit it was fired at.
            var end = s.Revealed ? s.Impact : s.VictimAt; var p = V2.Lerp(s.Src, end, t); n.Visible = true; n.Position = W(p, .7f + MathF.Sin(t * MathF.PI) * 4.2f);
            sh.Visible = s.Revealed; sh.Position = W(s.Impact, .03f); sh.Scale = new(s.Splash, 1, s.Splash);
        }
    }

    void AddFx(Node3D n, float life, Action<Node3D, float> go) { AddChild(n); _fx.Add(new() { N = n, Life = life, Go = go }); go(n, 0); }

    public void Play(Frame f, bool sound)
    {
        var seen = new HashSet<int>(); for (int i = 0; i < f.Units.Length; i++) if (f.Seen[i]) seen.Add(f.Units[i].Id);
        foreach (var e in f.Events) switch (e.Kind)
        {
            case EvKind.Shot:
            {
                var a = W(e.A, .72f); var b = W(e.B, .6f); var d = b - a; float len = d.Length(); if (len < .1f) break; a += d / len * .5f;
                var m = new MeshInstance3D { Mesh = new BoxMesh { Size = new(.05f, .05f, 1) }, MaterialOverride = Models.Glow(new("ffe9a8"), 3), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                AddFx(m, .09f, (n, t) => { if (!n.IsInsideTree()) return; float s0 = t * .7f, s1 = Math.Min(1, t + .35f); n.LookAtFromPosition(a.Lerp(b, (s0 + s1) / 2), b + new Vector3(0, .001f, 0)); n.Scale = new(1, 1, len * (s1 - s0)); });
                Spark(a, new("ffd27a"), .28f, .07f); if (_views.TryGetValue(e.Unit, out var v)) v.Kick = 1; if (sound) Sfx.Play("shot", .4f); break;
            }
            case EvKind.Melee: if (_views.TryGetValue(e.Unit, out var mv)) mv.Kick = 1; if (sound) Sfx.Play("melee", .5f); break;
            case EvKind.Hit: Spark(W(e.A, .7f), new("fff2dc"), .3f, .1f); break;
            case EvKind.Blocked: Spark(W(e.A + (e.B - e.A) / MathF.Max(.1f, (e.B - e.A).Length()) * .5f, .7f), new("9fd4ff"), .34f, .12f); if (sound) Sfx.Play("block", .35f); break;
            case EvKind.ShellFired: if (_views.TryGetValue(e.Unit, out var lv)) lv.Kick = 1.6f; Spark(W(e.A, 1.1f), new("ffb14a"), .6f, .14f); if (sound) Sfx.Play("lob", .7f); break;
            case EvKind.ShellLanded:
            {
                float r = e.Value; _shake = Math.Min(1, _shake + .45f); var at = W(e.A, .1f); if (sound) Sfx.Play("boom", .75f);
                var ball = new MeshInstance3D { Mesh = new SphereMesh { Radius = 1, Height = 2 }, MaterialOverride = Models.Glow(new("ffb45a"), 2), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                AddFx(ball, .3f, (n, t) => { n.Position = at; float s = r * (.35f + .65f * MathF.Sqrt(t)); n.Scale = new(s, s * .6f, s); Fade(n, new("ffb45a"), .75f * (1 - t)); });
                for (int i = 0; i < 9; i++)
                {
                    float an = i * .7f + e.Value; var dir = new Vector3(MathF.Cos(an), 0, MathF.Sin(an)); var chip = new MeshInstance3D { Mesh = new BoxMesh { Size = Vector3.One * .16f }, MaterialOverride = Models.Mat(new("6b6144")) };
                    AddFx(chip, .55f, (n, t) => { n.Position = at + dir * r * 1.2f * t + new Vector3(0, 6 * t * (1 - t) * (.6f + i % 3 * .3f), 0); n.Rotation = new(t * 9, i, t * 7); });
                }
                break;
            }
            case EvKind.Death:
            {
                if (!_views.TryGetValue(e.Unit, out var dv)) break; _views.Remove(e.Unit); var root = dv.M.Root; dv.Ring.Visible = false; float yaw = -dv.Yaw; var start = root.Position; RemoveChild(root);
                // A knocked-over miniature, left on the table for a moment.
                AddFx(root, 1.6f, (n, t) => { float f1 = Math.Min(1, t * 5); n.Position = start + new Vector3(0, -MathF.Max(0, t - .7f) * 2.2f, 0); n.Rotation = new(f1 * f1 * 1.5f, yaw * .3f, 0); }); if (sound) Sfx.Play("death", .4f); break;
            }
        }
    }

    static void Fade(Node3D n, Color c, float a) { if (((MeshInstance3D)n).MaterialOverride is StandardMaterial3D m) m.AlbedoColor = new(c.R, c.G, c.B, a); }
    void Spark(Vector3 at, Color c, float size, float life)
    {
        var m = new MeshInstance3D { Mesh = new SphereMesh { Radius = .5f, Height = 1, RadialSegments = 8, Rings = 4 }, MaterialOverride = Models.Glow(c, 2.5f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddFx(m, life, (n, t) => { n.Position = at; n.Scale = Vector3.One * size * (1 - t * .7f); });
    }
    /// <summary>A brief ring where an order was given.</summary>
    public void Ping(V2 p, Color c) => AddFx(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = .42f, OuterRadius = .5f }, MaterialOverride = Models.Glow(c, 1.6f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, .35f, (n, t) => { n.Position = W(p, .08f); n.Scale = Vector3.One * (1.5f - t * 1.2f); });
}
