using Godot;
namespace Macrocraft.Game;

/// <summary>
/// All flat effects and flying debris. Everything is rebuilt each frame into two instance buffers,
/// so any number of shots and blasts costs two draws and allocates nothing.
/// </summary>
public partial class Effects : Node3D
{
    public enum Shape { Glow, Star, Ring, Smoke, Beam, Danger, Scorch, Arc, Disc, Zone, Dashes, Clock, Dash, Strip, Chalk }
    enum Lie { Facing, Flat }
    struct Bit
    {
        public Shape Shape; public Lie Lie; public bool Chip; public Vector3 At, Vel; public float Fall, Drag, From, To, Rot, Spin, Life, T, Param, Add, Energy, Hold; public Color C;
    }
    const int Cap = 1400, ChipCap = 500, MarkCap = 240, Stride = 20;
    readonly List<Bit> _bits = new(Cap); readonly float[] _flat = new float[Cap * Stride], _chip = new float[ChipCap * Stride], _mark = new float[MarkCap * Stride]; int _n, _c, _m;
    readonly List<(Vector3 A, Vector3 B, Color C, float W, float T, float Life, float Energy)> _beams = new();
    MultiMesh _flatMesh = null!, _chipMesh = null!, _markMesh = null!; ShaderMaterial _paint = null!; Vector3 _right, _up, _look; readonly Random _rng = new(3);
    readonly (OmniLight3D L, float T)[] _lights = new (OmniLight3D, float)[4]; int _light;
    public int Alive => _bits.Count + _beams.Count;
    public float R() => (float)_rng.NextDouble(); public float R(float a, float b) => a + (b - a) * R();

    public override void _Ready()
    {
        MultiMesh Make(Mesh m, Material mat, int cap)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = m, InstanceCount = cap, VisibleInstanceCount = 0, CustomAabb = new(new(-200, -10, -200), new(500, 60, 500)) };
            AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); return mm;
        }
        _flatMesh = Make(new QuadMesh { Size = new(2, 2) }, _paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/fx.gdshader"), RenderPriority = 1 }, Cap);
        if (OnLight) _paint.SetShaderParameter(Names.Light, 1f);
        // Painted marks come after the fog, which is drawn at 100: a goal is something the player knows, seen or not.
        _markMesh = Make(new QuadMesh { Size = new(2, 2) }, new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/fx.gdshader"), RenderPriority = 102 }, MarkCap);
        var s = new Sculpt(); s.Rock(new(1, .8f, .9f), Vector3.Zero, new(Colors.White, .9f), new Random(2), 0, 5); _chipMesh = Make(s.Mesh(), Models.Paint, ChipCap);
        for (int i = 0; i < _lights.Length; i++) { var l = new OmniLight3D { LightColor = new("ff9a4a"), OmniRange = 7, LightEnergy = 0, Visible = false }; AddChild(l); _lights[i] = (l, 0); }
    }

    public void Clear() { _bits.Clear(); _beams.Clear(); }

    // ---- lasting effects

    void Add(in Bit b) { if (_bits.Count < Cap - 200) _bits.Add(b); }
    /// <summary>For dust and debris, which a slower PC gets less of.</summary>
    void Spare(in Bit b) { if (Quality.Dust >= 1 || R() < Quality.Dust) Add(b); }
    public void Glow(Vector3 at, Color c, float size, float life, float energy = 2, Shape shape = Shape.Glow) => Add(new() { Shape = shape, At = at, C = c, From = size, To = size * .5f, Life = life, Add = 1, Energy = energy * Options.Flash, Rot = R() * 3 });
    public void Ring(Vector3 at, Color c, float from, float to, float life, float thick = .12f, float energy = 1.2f) => Add(new() { Shape = Shape.Ring, Lie = Lie.Flat, At = at, C = c, From = from, To = to, Life = life, Param = thick, Add = .8f, Energy = energy });
    public void Smoke(Vector3 at, Vector3 vel, Color c, float from, float to, float life, float energy = 1, float add = 0) => Spare(new() { Shape = Shape.Smoke, At = at, Vel = vel, Drag = 3, C = c, From = from, To = to, Life = life, Param = R(), Rot = R() * 6, Spin = R(-1, 1), Add = add, Energy = energy });
    /// <summary>Burnt earth. Blast after blast on one spot keeps the same mark fresh, so it never turns into a black hole.</summary>
    public void Scorch(Vector3 at, float r, float life)
    {
        for (int i = 0; i < _bits.Count; i++) { var b = _bits[i]; if (b.Shape != Shape.Scorch || b.From < r * .7f || (b.At - at).LengthSquared() > r * r * .3f) continue; b.T = MathF.Min(b.T, b.Life * .3f); _bits[i] = b; return; }
        Add(new() { Shape = Shape.Scorch, Lie = Lie.Flat, At = at, C = new(.15f, .125f, .1f, .8f), From = r, To = r, Life = life, Hold = .6f, Param = R(), Rot = R() * 6, Energy = 1 });
    }
    /// <summary>Whether this much smoke already hangs around a spot.</summary>
    public bool Hazy(Vector3 at, float r, int most) { int n = 0; foreach (var b in _bits) if (b.Shape == Shape.Smoke && b.Life > .85f && b.Add == 0 && (b.At - at).LengthSquared() < r * r && ++n >= most) return true; return false; }
    /// <summary>A curved streak facing along an angle: a swing, or a shield taking a hit.</summary>
    public void Arc(Vector3 at, float yaw, Color c, float r, float half, float life, float energy = 1.4f) => Add(new() { Shape = Shape.Arc, Lie = Lie.Flat, At = at, C = c, From = r, To = r * 1.12f, Rot = yaw, Life = life, Param = half, Add = .7f, Energy = energy });
    public void Chip(Vector3 at, Vector3 vel, Color c, float size, float life) => Spare(new() { Chip = true, At = at, Vel = vel, Fall = 14, C = c, From = size, To = size, Rot = R() * 6, Spin = R(-14, 14), Life = life, Param = R() });
    /// <summary>A shot. It spans the whole distance on its first frame and then burns away from the shooter's end.</summary>
    public void Beam(Vector3 a, Vector3 b, Color c, float width, float life, float energy = 2) { if (_beams.Count < 200) _beams.Add((a, b, c, width, 0, life, energy)); }
    /// <summary>Light thrown on the ground by a flash. Painted on, so hundreds cost nothing.</summary>
    public void GroundLight(Vector3 at, Color c, float r, float life, float energy) => Add(new() { Shape = Shape.Glow, Lie = Lie.Flat, At = at, C = c, From = r, To = r, Life = life, Add = 1, Energy = energy * Options.Flash });
    public void Light(Vector3 at, float energy) { energy *= Options.Flash; var l = _lights[_light].L; l.Position = at; l.LightEnergy = energy; l.Visible = true; _lights[_light] = (l, energy); _light = (_light + 1) % _lights.Length; }

    // ---- marks painted on the table for one frame. Anyone may add them at any time; they show the next time the table is drawn

    /// <param name="wide">Width of the line, in units of ground.</param>
    /// <param name="more">For a zone, how strongly it is filled. For a clock, how much of the circle is left.</param>
    public void Mark(Shape s, Vector3 at, float r, Color c, float wide, float more = 0, float energy = 1) => Put(_mark, ref _m, MarkCap, new(r, 0, 0), new(0, 0, r), Vector3.Up, at, c, (float)s, more, wide / MathF.Max(.1f, r), energy);
    /// <summary>A filled strip with a border as wide as asked for on every side.</summary>
    public void MarkStrip(Vector3 at, float halfX, float halfY, Color c, float wide, float fill) => Put(_mark, ref _m, MarkCap, new(halfX, 0, 0), new(0, 0, halfY), Vector3.Up, at, c, (float)Shape.Strip, fill, wide / halfX, wide / halfY);
    /// <summary>A light that shines through the fog, facing the camera, for one frame.</summary>
    public void Over(Shape s, Vector3 at, float r, Color c, float energy = 1) => Put(_mark, ref _m, MarkCap, _right * r, _up * r, -_look, at, c, (float)s, 0, 1, energy);
    /// <summary>A dashed line that flows from a to b.</summary>
    public void MarkPath(Vector3 a, Vector3 b, Color c, float wide)
    {
        var d = b - a; float len = d.Length(); if (len < .2f) return; d /= len; var side = Vector3.Up.Cross(d) * wide; const float step = 1.3f, dash = .36f;
        for (float t = Time.GetTicksMsec() * .0009f % step; t < len; t += step) Put(_mark, ref _m, MarkCap, d * dash, side, Vector3.Up, a + d * t, c with { A = c.A * MathF.Min(1, MathF.Min(t, len - t) * 1.5f) }, (float)Shape.Dash, 0, 0, 1);
    }

    // ---- one-frame drawing, called between Begin and End

    public void Begin(Camera3D cam) { var b = cam.GlobalBasis; _right = b.X; _up = b.Y; _look = -b.Z; _n = _c = _z = 0; }
    public void Flat(Shape s, Vector3 at, float r, Color c, float param = 0, float add = 0, float energy = 1, float yaw = 0)
    {
        float cs = MathF.Cos(yaw) * r, sn = MathF.Sin(yaw) * r; Put(_flat, ref _n, Cap, new(cs, 0, sn), new(-sn, 0, cs), Vector3.Up, at, c, (float)s, param, add, energy);
    }
    readonly Vector3[] _zones = new Vector3[32]; int _z;
    /// <summary>The table is nearly as light as the marks on it. Warnings then get deeper towards the blast: brighter ones would sink into the snow just when they matter most.</summary>
    public bool OnLight;
    /// <summary>A place that is about to blow up. Each has a rim of its own, which gets broader and brighter shortly before, and all of them together are filled only once, so that every circle can be counted and the ground between them seen.</summary>
    /// <param name="soon">0 when it is first known, 1 at the blast.</param>
    public void Danger(Vector3 at, float r, Color c, float soon) { Flat(Shape.Danger, at, r, c, soon, _z); if (_z < _zones.Length) _zones[_z++] = new(at.X, at.Z, r); }
    public void Facing(Shape s, Vector3 at, float r, Color c, float param = 0, float add = 1, float energy = 1, float rot = 0)
    {
        float cs = MathF.Cos(rot) * r, sn = MathF.Sin(rot) * r; Put(_flat, ref _n, Cap, _right * cs + _up * sn, _up * cs - _right * sn, -_look, at, c, (float)s, param, add, energy);
    }

    static void Put(float[] f, ref int n, int cap, Vector3 x, Vector3 y, Vector3 z, Vector3 o, Color c, float k0, float k1, float k2, float k3)
    {
        if (n >= cap) return; int i = n++ * Stride;
        f[i] = x.X; f[i + 1] = y.X; f[i + 2] = z.X; f[i + 3] = o.X; f[i + 4] = x.Y; f[i + 5] = y.Y; f[i + 6] = z.Y; f[i + 7] = o.Y; f[i + 8] = x.Z; f[i + 9] = y.Z; f[i + 10] = z.Z; f[i + 11] = o.Z;
        f[i + 12] = c.R; f[i + 13] = c.G; f[i + 14] = c.B; f[i + 15] = c.A; f[i + 16] = k0; f[i + 17] = k1; f[i + 18] = k2; f[i + 19] = k3;
    }

    public void End(float dt)
    {
        for (int pass = 0; pass < 2; pass++) for (int i = 0; i < _bits.Count; i++)
        {
            // Marks on the ground go in first so that sparks and smoke cover them.
            var b = _bits[i]; if ((b.Lie == Lie.Flat) != (pass == 0)) continue; float t = b.T / b.Life, e = 1 - (1 - t) * (1 - t), size = Mathf.Lerp(b.From, b.To, e);
            if (b.Chip) { float s = size * MathF.Min(1, (1 - t) * 4); var bs = new Basis(new Vector3(b.Param, .5f, 1 - b.Param).Normalized(), b.Rot).Scaled(Vector3.One * s); Put(_chip, ref _c, ChipCap, bs.X, bs.Y, bs.Z, b.At, b.C, 0, 0, 0, 0); continue; }
            var c = b.C; c.A *= b.Hold > 0 ? MathF.Min(1, (1 - t) / (1 - b.Hold)) : 1 - t * t; if (b.Lie == Lie.Flat) Flat(b.Shape, b.At, size, c, b.Param, b.Add, b.Energy, b.Rot); else Facing(b.Shape, b.At, size, c, b.Param, b.Add, b.Energy, b.Rot);
        }
        for (int i = _beams.Count - 1; i >= 0; i--)
        {
            var (a, b, c, w, t, life, en) = _beams[i]; var d = b - a; var side = d.Cross(_look).Normalized() * w; float k = t / life; c.A *= 1 - k * .6f; var mid = (a + b) / 2;
            Put(_flat, ref _n, Cap, d / 2, side, -_look, mid, c, (float)Shape.Beam, k * 1.1f, 1, en); t += dt; if (t >= life) _beams.RemoveAt(i); else _beams[i] = (a, b, c, w, t, life, en);
        }
        for (int i = _bits.Count - 1; i >= 0; i--)
        {
            var b = _bits[i]; b.T += dt; if (b.T >= b.Life) { _bits[i] = _bits[^1]; _bits.RemoveAt(_bits.Count - 1); continue; }
            b.Vel.Y -= b.Fall * dt; b.Vel *= MathF.Max(0, 1 - b.Drag * dt); b.At += b.Vel * dt; b.Rot += b.Spin * dt; if (b.Chip && b.At.Y < b.From * .3f) { b.At.Y = b.From * .3f; b.Vel = new(b.Vel.X * .45f, MathF.Abs(b.Vel.Y) * .3f, b.Vel.Z * .45f); b.Spin *= .4f; } _bits[i] = b;
        }
        for (int i = 0; i < _lights.Length; i++) { var (l, e) = _lights[i]; if (!l.Visible) continue; e -= dt * 26; l.LightEnergy = MathF.Max(0, e); if (e <= 0) l.Visible = false; _lights[i] = (l, e); }
        if (_z > 1) _paint.SetShaderParameter(Names.Zones, _zones); _flatMesh.VisibleInstanceCount = _n; _chipMesh.VisibleInstanceCount = _c; if (_n > 0) _flatMesh.Buffer = _flat; if (_c > 0) _chipMesh.Buffer = _chip;
        _markMesh.VisibleInstanceCount = _m; if (_m > 0) _markMesh.Buffer = _mark; _m = 0;
    }
}
