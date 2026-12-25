using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// In a fight one soldier of every numbered squad carries the flag of the package his squad runs, so that a hotkey changes something in the picture of the
/// fight and not only on the keys. It is a picture and nothing else: no rule of the fight knows of it.
/// </summary>
public partial class SquadFlags : Node3D
{
    readonly BattleScreen _b; readonly SortedDictionary<int, SquadFlag> _all = new(); readonly List<(SquadFlag F, float T)> _down = new(); readonly Dictionary<int, int> _at = new(); readonly List<Rect2> _hung = new(); readonly List<(Vector2 At, int Id)> _stand = new(); readonly List<int> _gone = new(); readonly List<(Package? P, int N)> _run = new();
    public SquadFlags(BattleScreen b) => _b = b;
    /// <summary>Paints what is on the keys before the fight, so that no key ever waits for paint.</summary>
    public override void _Ready() { SquadFlag.Cloth(PackageFlag.Sign(null), _b.Tint(null), false); foreach (var p in _b.Slots) if (p != null) SquadFlag.Cloth(PackageFlag.Sign(p), _b.Tint(p), false); }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, .1); var f = _b.Now; _at.Clear(); for (int i = 0; i < f.Units.Length; i++) if (f.Units[i].Team == 0) _at[f.Units[i].Id] = i; _gone.Clear(); foreach (int g in _all.Keys) _gone.Add(g);
        foreach (int g in _b.Groups.Keys)
        {
            // What most of the squad runs, as its tab says. A captain has a flag of his own to carry.
            _run.Clear(); int next = -1; float best = float.MaxValue; _all.TryGetValue(g, out var flag); bool still = false;
            foreach (int id in _b.Groups.Ever(g)) // Also those who have fallen since: in a replay they are back.
            {
                if (!_at.TryGetValue(id, out int i)) continue; ref var u = ref f.Units[i]; if (!u.Kind.IsSoldier()) continue; var has = u.Package; int k = _run.Count - 1; while (k >= 0 && !Same(_run[k].P, has)) k--; if (k < 0) _run.Add((has, 1)); else _run[k] = (_run[k].P, _run[k].N + 1); if (u.Captain) continue;
                if (flag?.Who == id) still = true; // The one farthest up the screen, whose flag covers the fewest of his own. When he falls, somebody close to him.
                float far = u.Pos.Y + (flag == null ? 0 : .5f * new Vector2(u.Pos.X - flag.Position.X, u.Pos.Y - flag.Position.Z).Length()); if (far < best) { best = far; next = id; }
            }
            if (next < 0) continue; if (flag == null) { AddChild(flag = _all[g] = new SquadFlag()); } _gone.Remove(g); if (!still) flag.Pass(next); if (_b.View.At(flag.Who) is not { } at) { flag.Visible = false; continue; }
            var p = _run[0]; foreach (var r in _run) if (r.N > p.N) p = r; ref var him = ref f.Units[_at[flag.Who]]; flag.Visible = true; flag.Step(at, dt, _b.Started && !_b.Paused, PackageFlag.Sign(p.P), _b.Tint(p.P), him.Jammed && p.P != null, _b.Borrowing(flag.Who));
        }
        foreach (int g in _gone) { _down.Add((_all[g], 0)); _all.Remove(g); }
        for (int i = _down.Count - 1; i >= 0; i--) { var (x, t) = _down[i]; t += dt; if (t > 2.6f || !x.Visible) { x.QueueFree(); _down.RemoveAt(i); } else { x.Fall(t); _down[i] = (x, t); } }
        Arrange(f, dt);
    }
    static bool Same(Package? a, Package? b) => ReferenceEquals(a, b) || a != null && b != null && a.Name == b.Name;

    /// <summary>No flag covers another, and each lets whoever stands behind it show.</summary>
    void Arrange(Frame f, float dt)
    {
        // Pixels from the middle of the screen, worked out here because it is asked for every unit in every picture.
        _hung.Clear(); if (_all.Count == 0) return; _b.View.Hung(_hung); var cam = _b.View.Cam.GlobalTransform; float lens = GetViewport().GetVisibleRect().Size.Y / 2 / MathF.Tan(Mathf.DegToRad(_b.View.Cam.Fov / 2)); Vector2 Px(Vector3 p) { p -= cam.Origin; float k = lens / MathF.Max(1, -p.Dot(cam.Basis.Z)); return new(p.Dot(cam.Basis.X) * k, -p.Dot(cam.Basis.Y) * k); }
        _stand.Clear(); for (int i = 0; i < f.Units.Length; i++) if ((_b.View.ShowsAll || f.Seen[i]) && _b.View.At(f.Units[i].Id) is { } at) _stand.Add((Px(at + new Vector3(0, .65f, 0)), f.Units[i].Id));
        foreach (var x in _all.Values)
        {
            if (!x.Visible) continue; Rect2 Box(float up) { var (a, b) = x.Corners(up); return new Rect2(Px(a), Vector2.Zero).Expand(Px(b)); } bool Free(Rect2 r) { foreach (var h in _hung) if (h.Intersects(r)) return false; return true; }
            float lift = 0; var box = Box(0); for (int n = 0; n < 4 && !Free(box); n++) box = Box(lift += .35f); _hung.Add(box); bool hides = false; var near = box.Grow(5); foreach (var (at, id) in _stand) if (id != x.Who && near.HasPoint(at)) { hides = true; break; } x.Settle(lift, hides, dt);
        }
    }
}

/// <summary>One of those flags: a short pole on a soldier's back, with cloth that drops when the squad changes its package and snaps open again as the new one.</summary>
public partial class SquadFlag : Node3D
{
    /// <summary>Half as tall as a captain's flag. And how big one of the painter's units is on the table.</summary>
    const float Tall = 2.2f, Unit = .0275f; static readonly Vector2 Big = new((FlagPaint.Wide + 2 * FlagPaint.Room) * Unit, (FlagPaint.High + 2 * FlagPaint.Room) * Unit); const float Low = Tall - .07f + (FlagPaint.Room + 2) * Unit - (FlagPaint.High + 2 * FlagPaint.Room) * Unit / 2;
    static Mesh? _pole; static readonly PlaneMesh Sheet = new() { Size = Big, SubdivideWidth = 16, SubdivideDepth = 2, Orientation = PlaneMesh.OrientationEnum.Z }; static readonly Dictionary<(PackageSign, uint, bool), ImageTexture> Painted = new(); static Palette? _worn;
    readonly Node3D _staff = new(); readonly MeshInstance3D _new, _old; readonly ShaderMaterial _m = Paint(), _om = Paint(); PackageSign _sign; Color _tint; bool _known, _grey; float _t = 9, _phase = Random.Shared.NextSingle() * 9, _limp, _out, _shown = 1, _lift, _pass = 1, _pace; Vector3 _from, _last;
    /// <summary>The soldier who carries it.</summary>
    public int Who { get; private set; } = -1;

    static ShaderMaterial Paint() { var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/squadflag.gdshader"), RenderPriority = 102 }; m.SetShaderParameter("size", Big); m.SetShaderParameter("hoist", (FlagPaint.Room + 1.35f) / (FlagPaint.Wide + 2 * FlagPaint.Room)); return m; }
    public SquadFlag()
    {
        MeshInstance3D Hang(ShaderMaterial m) { var c = new MeshInstance3D { Mesh = Sheet, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = new(0, Low, .02f), CustomAabb = new(new(-2, -2, -1), new(4, 4, 2)) }; _staff.AddChild(c); return c; }
        AddChild(_staff); var wood = new Sculpt.Paint(new("6b5233"), .8f); var brass = new Sculpt.Paint(new("c9a35a"), .3f, .8f, .05f, .5f); _staff.AddChild(new MeshInstance3D { Mesh = _pole ??= new Sculpt().Bar(default, new(0, Tall, 0), .036f, .03f, wood, 7).Bar(new(0, Tall - .02f, 0), new(0, Tall + .09f, 0), .055f, .02f, brass, 7).Mesh(Models.Paint), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); _old = Hang(_om); _old.Visible = false; _new = Hang(_m);
    }

    /// <summary>The cloth of a package, painted once.</summary>
    public static ImageTexture Cloth(PackageSign s, Color tint, bool grey)
    {
        if (!ReferenceEquals(_worn, Colours.Now)) { _worn = Colours.Now; Painted.Clear(); } uint rgb = tint.ToRgba32() >> 8; if (Painted.TryGetValue((s, rgb, grey), out var t)) return t; const float k = 4; var (w, h) = FlagPaint.Size(k); using var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, FlagPaint.Paint(s, rgb, k, grey ? FlagLook.Jammed : FlagLook.Ours, true, _worn)); img.GenerateMipmaps(); return Painted[(s, rgb, grey)] = ImageTexture.CreateFromImage(img);
    }

    /// <summary>Somebody else takes it: the old bearer is dead, or has left the squad.</summary>
    public void Pass(int id) { if (Who >= 0) { _from = Position; _pass = 0; } Who = id; }

    public void Step(Vector3 at, float dt, bool runs, PackageSign s, Color tint, bool jam, bool held)
    {
        static float To(float v, float to, float by) => Mathf.Lerp(v, to, 1 - MathF.Exp(-by)); bool swap = _known && (s != _sign || tint != _tint);
        if (swap) { _om.SetShaderParameter("cloth", Cloth(_sign, _tint, _grey)); _om.SetShaderParameter(Names.Limp, _limp); _om.SetShaderParameter(Names.Phase, _phase); _t = 0; } if (swap || !_known || jam != _grey) { (_sign, _tint, _grey, _known) = (s, tint, jam, true); _m.SetShaderParameter("cloth", Cloth(s, tint, jam)); }
        // The old cloth drops while the new one snaps open, all within a third of a second, also while the clock stands still.
        _t += dt; if (_old.Visible = _t < .3f) { _old.Position = new(.1f * _t, Low - 7 * _t * _t, .05f); _old.Rotation = new(0, 0, -1.6f * _t); _om.SetShaderParameter(Names.Shown, 1 - _t / .3f); } _m.SetShaderParameter(Names.Open, PackageFlag.Unrolled(_t)); _m.SetShaderParameter(Names.Gust, _t > 1.5f ? 0 : MathF.Exp(-_t * 5));
        if (_pass < 1) { _pass = MathF.Min(1, _pass + dt * 3); float q = _pass * _pass * (3 - 2 * _pass); at = _from.Lerp(at, q) + new Vector3(0, -.35f * MathF.Sin(q * MathF.PI), 0); } var go = at - _last; _last = at; _pace = To(_pace, runs && dt > 0 && go.LengthSquared() < 1 ? MathF.Min(4, go.Length() / dt) : 0, dt * 6);
        if (runs) _phase += dt * (3.4f + 1.3f * _pace); _limp = To(_limp, jam ? 1 : 0, dt * 9); _out = To(_out, held ? 1 : 0, dt * 14); _m.SetShaderParameter(Names.Phase, _phase); _m.SetShaderParameter(Names.Limp, _limp);
        // It leans toward the camera like a captain's, never turns with its bearer, and is held out at an angle for as long as a package is only borrowed.
        Position = at + new Vector3(0, .3f, 0); _staff.Rotation = new(-.61f, 0, .52f * _out + .012f * _pace * MathF.Sin(_phase * 1.3f)); _staff.Position = _staff.Basis.Y * _lift;
    }
    /// <summary>Two opposite corners of the cloth, for finding out what it covers.</summary>
    public (Vector3 A, Vector3 B) Corners(float lift) { var b = _staff.Basis; return (Position + b * new Vector3(0, Tall + lift, 0), Position + b * new Vector3(Big.X * .92f, Tall + lift - Big.Y * .74f, 0)); }
    public void Settle(float lift, bool hides, float dt) { _lift = Mathf.Lerp(_lift, lift, 1 - MathF.Exp(-dt * 7)); _shown = Mathf.Lerp(_shown, hides ? .3f : 1, 1 - MathF.Exp(-dt * 8)); _m.SetShaderParameter(Names.Shown, _shown); }

    /// <summary>The squad is gone: its flag goes over, lies there for a moment and sinks away.</summary>
    public void Fall(float t) { float q = MathF.Min(1, t / .5f); q *= q; _old.Visible = false; _staff.Rotation = new(Mathf.Lerp(-.61f, -1.5f, q), 0, -1.05f * q); _staff.Position = new(0, -.22f * q - MathF.Max(0, t - 2) * .8f, 0); _m.SetShaderParameter(Names.Shown, _shown * (1 - .45f * q) * MathF.Min(1, (2.6f - t) * 2)); }
}
