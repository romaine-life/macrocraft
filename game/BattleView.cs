using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2; using Shape = Macrocraft.Game.Effects.Shape;
namespace Macrocraft.Game;

/// <summary>Draws recorded frames as a war table. Knows nothing about input or rules.</summary>
public partial class BattleView : Node3D
{
    public Camera3D Cam = null!; public Vector2 Focus; public float Zoom = 21, ZoomTo = 21;
    readonly Dictionary<int, UnitView> _views = new(); readonly List<Fallen> _fallen = new(); readonly List<(V2 P, Color C, float T)> _pings = new();
    readonly Dictionary<int, UnitFrame> _old = new(), _before = new(); readonly HashSet<int> _live = new(); readonly List<int> _gone = new();
    float _w, _h, _shake; public HashSet<int> Selected = new(), Preview = new(); public int Hovered; /* How far past the edge of the table the camera may go. */ public float Slack; public bool HoverHostile; public Func<Package?, Color>? PackageTint; Effects _fx = null!; bool _jumped, _loud;

    sealed class UnitView
    {
        public Models.Mini M = null!; public UnitFrame F; public Vector3 At; public readonly Steady Feet = new(); public float Yaw, Walk, Kick, Raise, Flash, Shown, Pulse, Puff; public Color PulseC; public float Blast; public Vector3 BlastAt; public float Marked; public Vector3 Push = Vector3.Right; public Command? Lead; public float Rush, Tired, Lung, Gasp, WornFor;
        public void Tint(float f) { if (MathF.Abs(f - Shown) < .01f && f != 0 || f == Shown) return; Shown = f; Paint(Flashes, f); M.Base.SetInstanceShaderParameter(Flashes, MathF.Min(f, 0)); }
        /// <summary>His outline: 1 pale because he is selected, 0 the usual dark one, -1 none.</summary>
        public void Mark(float m) { if (m == Marked || MathF.Abs(m - Marked) < .04f && m is not (0 or 1 or -1)) return; Marked = m; Paint(Outlined, m); }
        /// <summary>Body and arm, and what a captain wears over them, also after he has fallen.</summary>
        void Paint(StringName what, float x) { M.Body.SetInstanceShaderParameter(what, x); M.Arm.SetInstanceShaderParameter(what, x); if (Crowned) for (int i = M.Body.GetChildCount() - 1; i >= 0; i--) if (M.Body.GetChild(i) is MeshInstance3D worn && worn != M.Arm) worn.SetInstanceShaderParameter(what, x); } public bool Crowned;
    }

    static readonly StringName Flashes = "flash", Outlined = "mark"; // made once, because every hit in a big fight asks for them
    static readonly Color Fire = new("ffb257"); static Color Danger => Ui.Alarm;
    static bool Shoots(UnitKind k) => k is UnitKind.Rifle or UnitKind.Lobber or UnitKind.Decoy;
    public static Vector3 W(V2 p, float y = 0) => new(p.X, y, p.Y);

    /// <summary>How this table is painted and lit.</summary>
    public TableLook Look = TableLook.Of(TableTop.Meadow); Color Dust => Look.Dust;
    static Vector2[][] Ways(Scenario s) => Roads.Of(s).Select(r => r.Select(p => new Vector2(p.X, p.Y)).ToArray()).ToArray();
    /// <summary>Builds the ground of a fight ahead of time. Called on another thread, and once before that with nothing, for what every table shares.</summary>
    public new static void Ready(Scenario? s = null) { if (s != null) Terrain.Ready(s.Width, s.Height, s.Walls, s.Table, Ways(s)); else { _ = Terrain.Soft; _ = Models.Paint; } }
    bool _clearDay;
    public void SetUp(Scenario s)
    {
        _clearDay = s.ClearDay;
        _w = s.Width; _h = s.Height; Focus = new(_w / 2, _h / 2); Look = TableLook.Of(s.Table);
        var air = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new("070606"), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Look.Air, AmbientLightEnergy = Look.AirPower,
            Sky = Room(), ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 4.5f, TonemapExposure = 1.05f, SsaoEnabled = true, SsaoRadius = .8f, SsaoIntensity = 3f, SsaoPower = 1.5f,
            GlowEnabled = true, GlowIntensity = .5f, GlowStrength = .9f, GlowBloom = 0, GlowHdrThreshold = 1.2f, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
        }; AddChild(new WorldEnvironment { Environment = air });
        // One hard lamp low over the table, and a cold light from behind that catches shoulders and barrels.
        var sun = new DirectionalLight3D { RotationDegrees = Look.SunAt, LightEnergy = Look.SunPower, LightColor = Look.Sun, ShadowEnabled = true, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits, DirectionalShadowMaxDistance = 75, ShadowBlur = 1, LightAngularDistance = 0, ShadowOpacity = .95f }; AddChild(sun);
        AddChild(new DirectionalLight3D { RotationDegrees = new(-28, 158, 0), LightEnergy = Look.RimPower, LightColor = Look.Rim, LightSpecular = .8f });
        var t = AutoPlay.Clock; Terrain.Build(this, _w, _h, s.Walls, s.Table, Ways(s)); AutoPlay.Cost("  the ground", t); t = AutoPlay.Clock; Landmarks.Put(this, s); AutoPlay.Cost("  the landmark", t); PlaceGates(s); AddChild(_fx = new Effects { OnLight = Look.Light }); AddChild(Fog = new FogView(_w, _h, s.Walls));
        for (int i = 0; i < s.Minerals.Count; i++) { var c = Models.Crystals(i); c.Position = W(s.Minerals[i]); c.RotationDegrees = new(0, i * 67, 0); AddChild(c); _ore.Add(c); }
        _minerals = s.Minerals;
        AddChild(Cam = new Camera3D { Near = 1, Far = 160 }); PlaceCamera(0); Cam.MakeCurrent(); AddChild(new Dresser(air, sun));
    }

    /// <summary>What the player's side cannot see. Its Map can be drawn over a minimap.</summary>
    public FogView Fog = null!;
    /// <summary>Set this to watch a replay with only what the player's side could see at the time.</summary>
    public bool OnlySeen;
    /// <summary>True while units the player's side cannot see are shown too. Overlays and picking should follow it.</summary>
    public bool ShowsAll { get; private set; }

    IReadOnlyList<V2> _minerals = [];
    readonly List<MeshInstance3D> _ore = new();
    V2? Near(V2 p) { foreach (var m in _minerals) if (V2.DistanceSquared(m, p) < 2.6f) return m; return null; }

    static Sky? _room;
    /// <summary>What metal reflects: a dark room with one warm lamp and one cold window. Never seen directly.</summary>
    internal static Sky Room()
    {
        if (_room != null) return _room; const int w = 128, h = 64; using var i = Image.CreateEmpty(w, h, false, Image.Format.Rgbh);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            float u = x / (float)w, v = y / (float)h, up = MathF.Max(0, .55f - v) * 1.1f; float Box(float cu, float cv, float su, float sv) => MathF.Exp(-MathF.Pow((u - cu) / su, 4) - MathF.Pow((v - cv) / sv, 4));
            var c = new Color(.05f, .055f, .065f) * (1 + up * 3) + new Color(2.4f, 1.8f, 1.15f) * Box(.62f, .2f, .13f, .13f) + new Color(.4f, .6f, .95f) * Box(.12f, .3f, .1f, .16f); i.SetPixel(x, y, c with { A = 1 });
        }
        return _room = new Sky { SkyMaterial = new PanoramaSkyMaterial { Panorama = ImageTexture.CreateFromImage(i) }, RadianceSize = Sky.RadianceSizeEnum.Size128, ProcessMode = Sky.ProcessModeEnum.Quality };
    }

    /// <summary>How far the camera has sunk towards the table: 0 as in a fight, 1 for the last look at one, and 2 and more to see faces instead of helmets.</summary>
    public float Low;
    /// <summary>The nearest place to look at that does not show mostly bare table.</summary>
    public Vector2 Kept(Vector2 at)
    {
        static float Keep(float v, float lo, float hi, float mid) => lo < hi ? Math.Clamp(v, lo, hi) : mid; float side = Zoom * .4f;
        return new(Keep(at.X, side - Slack * .7f, _w - side + Slack * 1.25f, _w / 2), Keep(at.Y, Zoom * .26f - Slack * .2f, _h - Zoom * .2f + Slack, _h / 2));
    }

    public void PlaceCamera(float dt)
    {
        Focus = Kept(Focus); _shake = MathF.Max(0, _shake - dt * 2.6f); float ms = Time.GetTicksMsec();
        var off = Profile.I.Set.Calm ? Vector3.Zero : new Vector3(MathF.Sin(ms * .07f), MathF.Cos(ms * .09f), 0) * _shake * _shake * .14f;
        float down = 57 - 8 * Low, far = Zoom * 1.026f; Cam.Position = new Vector3(Focus.X, far * MathF.Sin(Mathf.DegToRad(down)), Focus.Y + far * MathF.Cos(Mathf.DegToRad(down))) + off; Cam.RotationDegrees = new(-down, 0, 0);
        // A screen taller than 16:9 shows more ground above and below, not the same ground larger with its sides cut off.
        const float angle = 38; Cam.Fov = GetViewport() is Window w ? Mathf.RadToDeg(2 * MathF.Atan(MathF.Tan(Mathf.DegToRad(angle / 2)) * w.GetVisibleRect().Size.Y * w.ContentScaleFactor / 1080)) : angle; Steer?.Invoke(Cam);
    }
    /// <summary>Has the last word on where the camera stands, for whoever wants to show something else for a moment.</summary>
    public Action<Camera3D>? Steer;

    /// <summary>The point on the table under a screen position.</summary>
    public V2 Ground(Vector2 screen)
    {
        var o = Cam.ProjectRayOrigin(screen); var d = Cam.ProjectRayNormal(screen); float t = d.Y < -1e-4f ? -o.Y / d.Y : 0; var p = o + d * t; return new(p.X, p.Z);
    }
    /// <summary>How big one unit of ground is in the middle of the screen.</summary>
    public float PixelsPerUnit => GetViewport().GetVisibleRect().Size.Y / (2 * MathF.Tan(Mathf.DegToRad(Cam.Fov / 2)) * MathF.Max(1, Zoom * 1.026f));
    public Vector2 Screen(V2 p, float y = 0) => Screen(W(p, y));
    /// <summary>Where a place is on the screen. What is beside or behind the camera has no such place: the engine gives a mirrored one, or one millions of pixels away. So it is moved in front first, and comes out below the window.</summary>
    public Vector2 Screen(Vector3 at) { var ahead = -Cam.GlobalBasis.Z; float deep = (at - Cam.GlobalPosition).Dot(ahead); return Cam.UnprojectPosition(deep < 1 ? at + ahead * (1 - deep) : at); }
    public Vector3? At(int id) => _views.TryGetValue(id, out var v) ? v.At : null;

    /// <summary>A ring painted on the table, under the units and visible through the fog. Ask for it every frame it should show.</summary>
    /// <param name="fill">How strongly the inside is tinted. Dashed rings are never filled.</param>
    public void MarkRing(V2 at, float r, Color c, float fill = .12f, float wide = .1f, bool dashed = false) => _fx.Mark(dashed ? Shape.Dashes : Shape.Zone, W(at, .045f), r, c, wide, fill);
    /// <summary>A strip of ground with a border, for a gate to keep shut.</summary>
    public void MarkStrip(V2 corner, V2 size, Color c, float fill = .2f, float wide = .1f) => _fx.MarkStrip(W(corner + size / 2, .045f), size.X / 2, size.Y / 2, c, wide, fill);
    /// <summary>A ring that runs out like a clock, from the top. Share is how much is left.</summary>
    public void MarkClock(V2 at, float r, float share, Color c, float wide = .14f) => _fx.Mark(Shape.Clock, W(at, .045f), r, c, wide, share);
    /// <summary>A dashed line on the table that flows from a to b.</summary>
    public void MarkPath(V2 a, V2 b, Color c, float wide = .07f) => _fx.MarkPath(W(a, .045f), W(b, .045f), c, wide);

    /// <summary>Forget everything in flight, for jumping around a replay.</summary>
    public void Reset() { foreach (var f in _fallen) f.V.M.Root.QueueFree(); _fallen.Clear(); foreach (var (f, _, _) in _lost) f.QueueFree(); _lost.Clear(); foreach (var (m, _, _, _) in _slipping) m.Root.QueueFree(); _slipping.Clear(); ClearEnding(); _fx.Clear(); foreach (var v in _views.Values) { v.Kick = v.Flash = v.Pulse = v.Raise = 0; v.Tint(0); } _shake = 0; _jumped = true; }

    /// <param name="k">How far from a to b. Below zero means b was brought forward for an order: everyone else is still on the way from <paramref name="older"/> to a.</param>
    public void Draw(Frame a, Frame b, float k, float dt, bool showAll, Frame? older = null)
    {
        _before.Clear(); if (k < 0 && older != null) foreach (var u in older.Units) _before[u.Id] = u;
        PlaceCamera(dt); _fx.Begin(Cam); float real = (float)Math.Min(.1, GetProcessDeltaTime()); if (Parading) _paradeFor += real; bool live = !showAll; showAll &= !OnlySeen; ShowsAll = showAll; Fog.Show(b, !showAll && !_clearDay, live, _jumped ? 9 : real);
        if (b.Ore != null) for (int i = 0; i < _ore.Count; i++) { _ore[i].Visible = b.Ore[i] > 0; _ore[i].Scale = Vector3.One * (.45f + .55f * b.Ore[i]); }
        _old.Clear(); foreach (var u in a.Units) _old[u.Id] = u; _live.Clear();
        for (int i = 0; i < b.Units.Length; i++)
        {
            var f = b.Units[i]; _live.Add(f.Id);
            if (!_views.TryGetValue(f.Id, out var v)) { v = _views[f.Id] = new() { M = Models.Build(f.Kind, f.Team, f.Radius), Yaw = f.Facing, F = f }; AddChild(v.M.Root); }
            var p0 = _old.TryGetValue(f.Id, out var o) ? o.Pos : f.Pos; bool moving = (f.Pos - p0).LengthSquared() > 1e-5f, building = f.Kind.IsBuilding();
            // A new package shows as a pulse under the unit, so a hotkey is felt where the player is looking.
            if (_jumped) v.Feet.Forget(); else if (o.Order != f.Order || o.OrderPoint != f.OrderPoint) v.Feet.Sent(); v.Feet.See(p0, f.Pos, f.Facing, _old.TryGetValue(f.Target, out var foe) && foe.Spotted ? foe.Pos : null, b.Tick);
            if (_jumped) { v.Yaw = f.Facing; v.Walk = 0; } else if (f.Team == 0 && !ReferenceEquals(f.Package, v.F.Package)) { v.Pulse = 1; v.PulseC = PackageTint?.Invoke(f.Package) ?? (f.Package == null ? new("e8eef2") : Ui.Accent); }
            v.F = f; v.At = W(k >= 0 ? V2.Lerp(p0, f.Pos, k) : _before.TryGetValue(f.Id, out var pp) && o.Order == f.Order && o.OrderPoint == f.OrderPoint ? V2.Lerp(pp.Pos, p0, 1 + k) : p0); if (v.Feet.Still > 0) { var at = v.Feet.Place(new(v.At.X, v.At.Z)); v.At = new(at.X, v.At.Y, at.Y); moving &= v.Feet.Still < .5f; } bool winner = Parading && f.Team == 0 && f.Kind.IsSoldier(); float face = v.Feet.Turned(f.Facing), step = dt; if (winner) { face = March(v, ref moving); step = real; } // the clock may stand still by now
            v.M.Root.Position = v.At; bool vis = showAll || b.Seen[i]; v.M.Root.Visible = vis;
            v.Yaw = Mathf.LerpAngle(v.Yaw, face, Math.Min(1, step * (winner ? 14 : 24))); v.Kick = MathF.Max(0, v.Kick - dt * 6.5f); v.Flash = MathF.Max(0, v.Flash - dt * 10); v.Blast = MathF.Max(0, v.Blast - dt * 8); v.Pulse = MathF.Max(0, v.Pulse - real * 2.8f); v.Walk = moving ? v.Walk + step * (f.Kind == UnitKind.Runner ? 21 : 15) : Mathf.MoveToward(v.Walk % MathF.PI, 0, step * 20);
            if (!building) { Pose(v, f, moving, step); PoseHeart(v, f, moving, step); if (winner) Cheer(v); } else v.M.Body.Scale = new(1, .15f + .85f * f.Built, 1); if (v.M.Load is { } load) { load.Visible = f.Carrying; if (!moving && !f.Carrying && f.Order == OrderKind.Idle && Near(f.Pos) is { } node && (v.Puff += dt) > .75f) { v.Puff = 0; v.Kick = 1; for (int j = 0; j < 2; j++) _fx.Chip(W(V2.Lerp(f.Pos, node, .55f), .6f), new(_fx.R(-1.2f, 1.2f), _fx.R(1.5f, 2.8f), _fx.R(-1.2f, 1.2f)), new("58d6dc"), .06f, .45f); } }
            if (vis && (f.Making > 0 || f.Built < 1) && (v.Puff += dt) > .35f) { v.Puff = 0; _fx.Smoke(v.At + new Vector3(-.5f, 1.7f, .5f), new(.2f, 1.6f, -.2f), new(.62f, .6f, .57f, .4f), .12f, .5f, 1.1f); } v.Tint(v.Flash > .02f ? v.Flash * Options.Flash : v.Tired > 0 ? -.5f * v.Tired : 0); if (!vis) continue;
            _fx.Flat(Shape.Disc, v.At + new Vector3(.06f, .015f, .06f), f.Radius * 1.45f, new(0, 0, 0, .42f));
            if (winner) { v.Mark(0); continue; }
            bool picked = Selected.Contains(f.Id); v.Mark(picked ? 1 : 0);
            // One ring and never a second one: in the colour of his package, so that squads can be told apart by what they are running. It is thin and quiet, and broad and bright on whoever is selected.
            bool near = !picked && (Preview.Contains(f.Id) || Hovered == f.Id); Color? runs = f.Team == 0 && !building ? PackageTint?.Invoke(f.Package) : null;
            if (picked || near || runs != null && f.Package != null)
            {
                var c = f.Team == 0 && !(near && HoverHostile) ? f.Package == null ? new Color("dfe7ec") : runs ?? new("dfe7ec") : Ui.TheirsPale; if (picked && f.Package != null) c = c.Lightened(.18f);
                if (picked && Look.Light) _fx.Flat(Shape.Ring, v.At + new Vector3(0, .028f, 0), f.Radius * 1.5f, new(0, 0, 0, .6f), .2f);
                _fx.Flat(Shape.Ring, v.At + new Vector3(0, .03f, 0), f.Radius * 1.38f, c with { A = picked ? 1 : near ? .85f : .5f }, picked ? .11f : near ? .08f : .055f, .2f, picked ? 1.15f : 1);
            }
            if (v.Pulse > 0) _fx.Flat(Shape.Ring, v.At + new Vector3(0, .04f, 0), f.Radius * (1.3f + 1.1f * (1 - v.Pulse)), v.PulseC with { A = v.Pulse }, .3f, .7f, 1.7f);
        }
        bool jumped = _jumped; _jumped = false; _gone.Clear(); foreach (int id in _views.Keys) if (!_live.Contains(id)) _gone.Add(id); foreach (int id in _gone) { var v = _views[id]; Lower(v); if (jumped || !(b.Winner >= 0 && !_ended ? Stay(v) : SlipThrough(v))) v.M.Root.QueueFree(); _views.Remove(id); } _ended = b.Winner >= 0;
        Topple(dt); DrawChalk(b.Tick); DrawShells(b, k); DrawAbilities(b, k); DrawCaptains(b, dt); DrawReach(b, real); DrawGates(b, dt); DrawEnding(dt); for (int i = _pings.Count - 1; i >= 0; i--) { var (p, c, t) = _pings[i]; _fx.Flat(Shape.Ring, W(p, .05f), .95f - .75f * t, c with { A = 1 - t * t }, .22f, .5f, 1.6f); _fx.Flat(Shape.Glow, W(p, .05f), .5f, c with { A = .6f * (1 - t) }, 0, 1, 1); t += real / .4f; if (t >= 1) _pings.RemoveAt(i); else _pings[i] = (p, c, t); }
        _fx.End(dt);
    }

    static void Pose(UnitView v, in UnitFrame f, bool moving, float dt)
    {
        // Miniatures hop along like pieces being walked across a table.
        float hop = MathF.Abs(MathF.Sin(v.Walk)), lean = moving ? MathF.Sin(v.Walk) * .07f : 0; var fwd = new Vector3(MathF.Cos(v.Yaw), 0, MathF.Sin(v.Yaw)); var body = v.M.Body; var arm = v.M.Arm;
        v.M.Base.Position = new(0, hop * .05f, 0); body.Position = fwd * (f.Kind == UnitKind.Lobber ? -.17f : Shoots(f.Kind) ? -.12f : .26f) * v.Kick + new Vector3(0, hop * (f.Kind == UnitKind.Runner ? .13f : .09f), 0); body.Rotation = new(lean, -v.Yaw, 0);
        v.Raise = Mathf.MoveToward(v.Raise, f.Phase == Phase.Windup ? 1 : 0, dt * (f.Phase == Phase.Windup ? 9 : 14));
        arm.Rotation = f.Kind switch
        {
            // A rifle dips while it reloads and comes up when it is ready to fire.
            UnitKind.Rifle => new(0, 0, v.Kick * .22f - Math.Clamp(f.Reload * 2.5f, 0, 1) * (1 - v.Kick) * .38f),
            UnitKind.Lobber or UnitKind.Decoy => new(0, 0, v.Kick * .2f + v.Raise * .1f), UnitKind.Shieldbearer => new(0, 0, v.Raise * .15f),
            UnitKind.Runner => new(0, v.Kick * MathF.Sin(v.Kick * 6) * .6f, v.Raise * .5f - v.Kick * .4f), _ => new(0, 0, v.Raise * .95f - v.Kick * 1.15f),
        };
        PoseAbility(v, f, moving, dt); if (f.Kind == UnitKind.Shieldbearer) arm.Position = new(-.1f - v.Raise * .25f + v.Kick * .4f, .92f, .5f);
    }

    void DrawShells(Frame f, float k)
    {
        for (int i = 0; i < f.Shells.Length; i++)
        {
            var s = f.Shells[i]; float span = Math.Max(1, s.Lands - s.Fired), t = Math.Clamp((f.Tick - 1 + k - s.Fired) / span, 0, 1), secs = span / World.Rate, high = Math.Clamp(secs * 2.6f, 1.4f, 4.2f);
            // Until it is revealed, the shell appears to head for the unit it was fired at.
            var end = s.Revealed ? s.Impact : s.VictimAt; Vector3 Path(float x) => W(V2.Lerp(s.Src, end, x), .8f * (1 - x) + MathF.Sin(x * MathF.PI) * high);
            if (s.Revealed && s.Team == 1) _fx.Danger(W(s.Impact, .045f), s.Splash, Danger, t);
            else if (s.Revealed) _fx.Flat(Shape.Ring, W(s.Impact, .04f), s.Splash, Ui.MinePale with { A = .6f }, .05f, .3f, 1);
            var p = Path(t); _fx.Flat(Shape.Disc, new(p.X, .035f, p.Z), .34f, new(0, 0, 0, .5f)); var trail = s.Team == 0 ? new Color("b8d4ee") : new Color("f0b89a");
            for (int j = 7; j >= 1; j--) { float back = t - j * .045f / secs; if (back <= 0) continue; _fx.Facing(Shape.Glow, Path(back), .2f + j * .025f, trail with { A = .5f * (1 - j / 8f) }, 0, .3f, 1); }
            _fx.Facing(Shape.Glow, p, .34f, s.Team == 0 ? Ui.MineMap : Ui.TheirsMap, 0, 1, .9f); _fx.Facing(Shape.Disc, p, .22f, new(.13f, .12f, .12f), 0, 0, 1); _fx.Facing(Shape.Glow, p + new Vector3(-.03f, .07f, 0), .15f, Fire, 0, 1, 2.6f);
        }
    }

    bool OnScreen(V2 p, out float pan) { var v = GetViewport().GetVisibleRect(); var q = Screen(p); pan = Math.Clamp(q.X / v.Size.X * 2 - 1, -1, 1); return v.Grow(60).HasPoint(q); }
    /// <summary>A sound of the fight. What is out of sight is quieter and duller, and the closer the camera the louder everything is.</summary>
    void Say(string s, V2 at, float gain, float pitch = 1, float late = 0) { bool near = OnScreen(at, out float pan); Sfx.Among(s, gain * Math.Clamp(MathF.Pow(21 / MathF.Max(1, Zoom), .4f), .8f, 1.25f), pitch, pan, near, late); }
    void Say(in Ev e, UnitKind by, int team, UnitKind from = UnitKind.Rifle, float wide = .4f) { if (FightSound.Of(e.Kind, by, team, from, wide) is { } c) Say(c.Name, e.Kind == EvKind.MendStart ? e.B : e.A, c.Gain, c.Pitch, c.Late); }

    public void Play(Frame f, bool sound)
    {
        _loud = sound; _deciding = f.Winner >= 0 && !_ended; if (sound) Music.Feel(f); HearHearts(f, sound); HearEyes(f, sound);
        foreach (var e in f.Events) if (e.Kind is EvKind.HornRaised or EvKind.HornBlown) PlayHorn(e, sound); else if (e.Kind is EvKind.FlagDown or EvKind.FlagUp) PlayFlag(e, sound); else if (Fog.Hides(e.A) && !(_views.TryGetValue(e.Unit, out var by) && by.M.Root.Visible)) Unseen(e); else switch (e.Kind)
        {
            case >= EvKind.Blast: PlayAbility(e, sound); break;
            case EvKind.Shot:
            {
                _views.TryGetValue(e.Unit, out var v); var a = W(e.A, .82f); var b = W(e.B, .72f); var d = b - a; float len = d.Length(); if (len < .1f) break; d /= len; int team = v?.F.Team ?? 0; var c = team == 0 ? new Color("bfe2ff") : new Color("ffd0a0");
                a += d * MathF.Min(.85f, len * .4f); _fx.Beam(a, b - d * .25f, c, .045f, .085f, 2.2f); _fx.Glow(a, new("ffdf9e"), .42f, .055f, 2.6f, Shape.Star); if (v != null) v.Kick = 1; _fx.GroundLight(new(a.X, .03f, a.Z), new("ffae5a"), 1.15f, .07f, .5f); if (_fx.R() < .5f) _fx.Smoke(a, d * .6f + new Vector3(0, .5f, 0), new(.5f, .5f, .5f, .22f), .07f, .24f, .45f);
                if (sound) Say(e, v?.F.Kind ?? UnitKind.Rifle, team); break;
            }
            case EvKind.Melee:
            {
                if (!_views.TryGetValue(e.Unit, out var v)) break; v.Kick = 1; bool heavy = v.F.Kind is UnitKind.Brawler or UnitKind.Shieldbearer; var d = e.B - e.A;
                _fx.Arc(W(e.A, .75f), MathF.Atan2(d.Y, d.X), new("fff4e0"), v.F.Radius + (heavy ? .75f : .5f), heavy ? 1.1f : .8f, .13f, heavy ? 1.3f : .9f); if (sound) Say(e, v.F.Kind, v.F.Team); break;
            }
            case EvKind.Hit:
            {
                if (_views.TryGetValue(e.Unit, out var v)) { v.Flash = 1; if ((e.A - e.B).LengthSquared() > .01f) v.Push = W(e.A - e.B).Normalized(); } var push = v?.Push ?? Vector3.Right; var at = W(e.A, .75f) - push * .2f; _fx.Glow(at, new("fff0d0"), .3f, .08f, 1.8f, Shape.Star);
                for (int i = 0; i < 2; i++) _fx.Chip(at, push * _fx.R(.5f, 2) + new Vector3(_fx.R(-1, 1), _fx.R(1.5f, 3), _fx.R(-1, 1)), v?.F.Team == 0 ? Ui.Mine : Ui.Theirs, .07f, .35f); if (sound && v != null && _views.TryGetValue(e.Other, out var from)) Say(e, v.F.Kind, v.F.Team, from.F.Kind); break;
            }
            case EvKind.Blocked:
            {
                var d = e.B - e.A; if (d.LengthSquared() < .01f) break; var n = d / d.Length(); float r = _views.TryGetValue(e.Unit, out var v) ? v.F.Radius : .5f; var at = W(e.A + n * (r + .1f), .8f);
                _fx.Arc(W(e.A, .7f), MathF.Atan2(d.Y, d.X), new("a8dcff"), r + .3f, .75f, .16f, 1.7f); _fx.Glow(at, new("d8f0ff"), .32f, .08f, 2, Shape.Star); for (int i = 0; i < 2; i++) _fx.Chip(at, W(n) * _fx.R(1, 3) + new Vector3(_fx.R(-1.5f, 1.5f), _fx.R(1, 3), _fx.R(-1.5f, 1.5f)), new("ffe7a0"), .045f, .3f); if (sound) Say(e, UnitKind.Shieldbearer, 0); break;
            }
            case EvKind.ShellFired:
            {
                if (_views.TryGetValue(e.Unit, out var v)) v.Kick = 1.5f; var d = W(e.B - e.A).Normalized(); var at = W(e.A, 1.15f) + d * .5f; _fx.Glow(at, Fire, .85f, .1f, 2.6f, Shape.Star); _fx.GroundLight(new(at.X, .03f, at.Z), new("ffa04a"), 1.7f, .1f, .45f); _fx.Smoke(W(e.A, .1f), -d * 1.2f, Dust with { A = .4f }, .25f, .7f, .6f);
                for (int i = 0; i < 4; i++) _fx.Smoke(at, d * _fx.R(.5f, 2.5f) + new Vector3(_fx.R(-.6f, .6f), _fx.R(.5f, 1.8f), _fx.R(-.6f, .6f)), new(.42f, .4f, .38f, .45f), .16f, .5f, _fx.R(.6f, 1.1f)); if (sound) Say(e, UnitKind.Lobber, v?.F.Team ?? 0); break;
            }
            case EvKind.Mined: if (OnScreen(e.A, out _)) { for (int i = 0; i < 3; i++) _fx.Chip(W(e.A, .5f), new(_fx.R(-1.5f, 1.5f), _fx.R(1.5f, 3), _fx.R(-1.5f, 1.5f)), new("58d6dc"), .07f, .5f); if (sound) Say(e, UnitKind.Worker, 0); } break;
            case EvKind.ShellLanded: Explode(e.A, e.Value); if (sound) Say(e, UnitKind.Lobber, 0); break;
            case EvKind.Death:
            {
                if (!_views.Remove(e.Unit, out var v)) break; if (v.Lead != null) { Lower(v); if (sound && v.M.Root.Visible) Say("flagdown", e.A, .8f); } if (!v.M.Root.Visible && !_deciding) { if (LeavesNothing(v.F.Kind)) v.M.Root.QueueFree(); else Hide(v); break; } v.M.Root.Visible = true; var c = v.F.Team == 0 ? Ui.Mine : Ui.Theirs; bool big = v.F.Kind.IsBuilding();
                bool blast = v.Blast > 0; if (blast) { var from = v.At - v.BlastAt; from.Y = 0; if (from.LengthSquared() > .01f) v.Push = from.Normalized(); }
                v.Mark(0);
                _fallen.Add(new() { V = v, From = v.At, Start = v.M.Root.Basis, Axis = Vector3.Up.Cross(v.Push).Normalized(), Force = big ? 0 : blast ? 1.6f : .6f, Goes = LeavesNothing(v.F.Kind), Last = _deciding, Air = _deciding ? .19f : blast ? .38f : .28f }); int n = big ? 46 : 8; var chest = v.At + new Vector3(0, .65f, 0);
                for (int i = 0; i < n; i++) _fx.Chip(chest, new Vector3(_fx.R(-1.6f, 1.6f), _fx.R(1.5f, 4.2f), _fx.R(-1.6f, 1.6f)) + v.Push * _fx.R(1, 4), i % 3 == 0 ? c : i % 3 == 1 ? new("2a2c2f") : new("5a5d60"), _fx.R(.06f, .13f), _fx.R(.5f, 1f));
                for (int i = 0; i < (big ? 16 : 3); i++) _fx.Smoke(v.At + new Vector3(0, .2f, 0), v.Push * _fx.R(0, 1.5f) + new Vector3(_fx.R(-1, 1), _fx.R(.2f, .8f), _fx.R(-1, 1)), new(.12f, .11f, .1f, .5f), .2f, big ? 1.6f : .55f, big ? 1.4f : .7f);
                _fx.Glow(chest, new("ffb870"), .55f, .09f, 1.8f, Shape.Star); _fx.Scorch(new(v.At.X, .02f, v.At.Z), v.F.Radius * 1.3f, 5); if (big) Explode(e.A, 2.6f);
                if (sound) Say(e, v.F.Kind, v.F.Team, wide: v.F.Radius); break;
            }
        }
        if (sound) Sfx.Volley();
    }

    /// <summary>Something happened where the player's side cannot see: no sound, no light, no shaking. Only marks that would still be there later, and the part of a shot that comes into view.</summary>
    void Unseen(in Ev e)
    {
        switch (e.Kind)
        {
            case EvKind.Shot: _fx.Beam(W(e.A, .82f), W(e.B, .72f), new("ffd0a0"), .045f, .085f, 2.2f); break;
            case EvKind.ShellLanded: _fx.Scorch(W(e.A, .02f), e.Value * .95f, 12); break;
            case EvKind.Death: if (_views.Remove(e.Unit, out var v)) { Lower(v); v.M.Root.QueueFree(); } break;
        }
    }

    void Explode(V2 where, float r)
    {
        var at = W(where, .1f); if (OnScreen(where, out _)) _shake = Math.Min(1, _shake + .45f); _fx.Light(at + new Vector3(0, 1.4f, 0), 4); _fx.Scorch(W(where, .02f), r * .95f, 12); foreach (var v in _views.Values) if ((v.At - at).LengthSquared() < (r + 1) * (r + 1)) { v.Blast = 1; v.BlastAt = at; }
        _fx.GroundLight(W(where, .035f), new("ff9440"), r * 1.7f, .16f, 1.1f); _fx.Ring(W(where, .06f), new("ffd9a0"), r * .4f, r, .14f, .05f, 1.2f); _fx.Glow(at + new Vector3(0, .5f, 0), new("ffd9a0"), r * .8f, .07f, 1.8f);
        bool thick = _fx.Hazy(at, r * 1.6f, 6); // Shell after shell on one spot must not pile up into a black cloud nobody can see through.
        for (int i = 0; i < 9; i++)
        {
            float an = i * MathF.Tau / 9 + _fx.R(-.3f, .3f); var d = new Vector3(MathF.Cos(an), 0, MathF.Sin(an));
            // Dirt thrown low and outward, a short hot core, then dark smoke that hangs and thins.
            _fx.Smoke(at + d * r * .2f, d * r * _fx.R(1.8f, 3f) + new Vector3(0, _fx.R(.4f, 1.6f), 0), new(.15f, .12f, .09f, .6f), .25f, _fx.R(.5f, .75f), _fx.R(.45f, .7f));
            if (i % 3 != 2) _fx.Smoke(at + d * r * .15f + new Vector3(0, .25f, 0), d * r * _fx.R(.8f, 1.8f) + new Vector3(0, _fx.R(1.5f, 3.4f), 0), i % 2 == 0 ? new("ff9a34") : new("f0561a"), .3f, .5f, _fx.R(.13f, .22f), 2.2f, .7f);
            if (i % 3 == 0 && !thick) _fx.Smoke(at + d * r * .3f + new Vector3(0, .4f, 0), d * .4f + new Vector3(.25f, _fx.R(.9f, 1.6f), 0), new(.09f, .085f, .08f, .34f), .45f, _fx.R(.9f, 1.25f), _fx.R(.9f, 1.4f));
            _fx.Chip(at, d * r * _fx.R(.8f, 2.6f) + new Vector3(0, _fx.R(3.5f, 7.5f), 0), i % 2 == 0 ? new("2e261c") : new("54452f"), _fx.R(.08f, .2f), _fx.R(.7f, 1.1f));
        }
        for (int i = 0; i < 6; i++) { float an = _fx.R(0, MathF.Tau); var d = new Vector3(MathF.Cos(an), _fx.R(.3f, 1), MathF.Sin(an)).Normalized(); _fx.Beam(at + d * .3f, at + d * r * _fx.R(.7f, 1.2f), new("ffc070"), .035f, .1f, 2.2f); }
    }

    /// <summary>A brief ring where an order was given.</summary>
    public void Ping(V2 p, Color c) => _pings.Add((p, c, 0));
}
