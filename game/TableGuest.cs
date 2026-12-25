using Godot; using Macrocraft.Sim; using System.Threading.Tasks;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>
/// Whoever you are up against, standing on the far side of the table. A fight against them opens low over your own miniatures, with them in the dark beyond the table,
/// lit from behind, and a line of theirs. Then the view rises to where you play. After the last blow they lean in over the table if they won, and back into the dark if you did.
/// <para>To put somebody there: <see cref="Expect"/> when it is known who comes, <see cref="Meet"/> at the end of a fight's _Ready, and <see cref="After"/> once it is decided. The commanders of the campaign come through CampaignGuest.cs.</para>
/// </summary>
public partial class TableGuest : Node3D
{
    /// <summary>Everything about the picture that was found by looking. Lengths are in the miniatures' own units, angles in degrees.</summary>
    public static readonly Dictionary<string, float> K = new()
    {
        ["theta"] = 50, ["back"] = 3.9f, ["side"] = 1, ["high"] = 1.25f, ["pitch"] = 6.3f, ["fov"] = 38,
        ["out"] = 7, ["size"] = 6.6f, ["sink"] = .5f, ["off"] = 0, ["turn"] = 0,
        ["sun"] = .1f, ["lamp"] = 0, ["air"] = .1f, ["rim"] = .8f, ["fogA"] = 7, ["fogB"] = 44, ["fog"] = 1, ["fogC"] = 1,
        ["backL"] = 26, ["backR"] = 20, ["round"] = 40, ["up"] = 3.6f, ["bounce"] = .35f, ["glow"] = 5, ["ink"] = .55f, ["waist"] = .8f, ["edge"] = .45f, ["deep"] = 1.3f,
        ["endOff"] = 1.5f, ["endOut"] = 6, ["endHigh"] = 3, ["endBack"] = 20, ["endSize"] = 5.4f, ["endPitch"] = 3, ["endFov"] = 38, ["endRake"] = .45f, ["lean"] = 20, ["step"] = 1,
        ["halo"] = .55f, ["tight"] = 3.2f, ["shafts"] = 1, ["haloY"] = 2, ["mist"] = .25f, ["mistX"] = -1.2f, ["rake"] = 8, ["rakeY"] = 2.4f, ["blur"] = 0, ["blurAt"] = 4.4f, ["bar"] = 104,
    };

    /// <summary>A layer of their own, so that the lamp over the table never lights them like a toy.</summary>
    const uint Own = 1u << 12;
    const float Hold = 1.5f, Rise = 1.05f;

    // ------------------------------------------------------------------ getting them ready

    static string _for = ""; static Task<(Sculpt Body, List<Models.Sheet> Cloth)>? _making; static Task? _then; static List<Mesh>? _made; static bool _tidy;
    /// <summary>Scripted games have no time for visitors unless a script asks for them.</summary>
    public static bool InScripts; static bool Wanted => Profile.I.Set.Guest && (Main.Auto == null || InScripts); static bool Calm => Profile.I.Set.Calm;

    /// <summary>Starts making the figure on the side. It takes a second, so call it as soon as it is known who is coming, not when they have to be there.</summary>
    public static void Expect(string who)
    {
        if (!Wanted || _for == who) return; _for = who; _made = null; var work = _making = Task.Run(() => Models.CommanderShape(who));
        // Handed to the graphics card as soon as it is done, while the page before the round is still up, so that the round begins without a jolt.
        _then = work.ContinueWith(_ => Callable.From(() => { Made(who); }).CallDeferred(), TaskContinuationOptions.OnlyOnRanToCompletion);
        // Nothing of ours may still be running while the engine is taken apart.
        if (_tidy) return; _tidy = true; Main.I.GetTree().Root.TreeExiting += () => { try { _then?.Wait(2500); } catch (AggregateException) { } _made = null; };
    }
    static List<Mesh>? Made(string who)
    {
        if (_for != who || _making is not { IsCompletedSuccessfully: true } done) return null; if (_made != null) return _made;
        var clock = System.Diagnostics.Stopwatch.StartNew(); var node = Models.Commander(done.Result); _made = [node.Mesh, .. node.GetChildren().OfType<MeshInstance3D>().Select(m => m.Mesh)]; node.Free(); if (Main.Auto != null) GD.Print($"guest: {who} has {_made.Sum(m => (long)((ArrayMesh)m).SurfaceGetArrayIndexLen(0) / 3):N0} triangles, handed over in {clock.ElapsedMilliseconds} ms"); return _made;
    }

    // ------------------------------------------------------------------ who comes

    enum Part { Away, Opening, Rising, Waiting, Staying }
    readonly BattleScreen _b; readonly string _who, _line; readonly Color _tint; Part _part; float _t; bool _frozen;
    BattleView View => _b.View;

    /// <summary>Lets them open this fight. Null if the player doesn't want to see them. A retry never shows them.</summary>
    /// <param name="round">Something that is only true of this one round, if there can be a way back to it: they open it once and not again.</param>
    public static TableGuest? Meet(BattleScreen b, string who, string line, string round = "")
    {
        if (!Wanted || b.Again) return null; Expect(who); var g = new TableGuest(b, who, line, round != "" && round == _met); _met = round; b.View.AddChild(g); return g;
    }
    /// <summary>The same for a commander of the campaign, whose line stands in the briefing as well and need not linger. This happens once in a whole campaign, so if the player was quicker than the figure, the page waits for it a moment.</summary>
    public static TableGuest? Introduce(BattleScreen b, string who, string line)
    {
        if (!Wanted || b.Again) return null; Expect(who); try { _making?.Wait(1500); } catch (AggregateException) { return null; } var g = new TableGuest(b, who, line, _met == who) { _brief = true }; _met = who; b.View.AddChild(g); return g;
    }
    /// <summary>Somebody who may turn up once this fight is decided, and until then is not there. Even in a retry, because that is where most fights are won.</summary>
    public static TableGuest? StandBy(BattleScreen b, string who) { if (!Wanted) return null; Expect(who); var g = new TableGuest(b, who, "", true) { _brief = true }; b.View.AddChild(g); return g; }
    bool _brief;
    /// <summary>They are at the table after a fight, or about to be.</summary>
    public bool Here => _part is Part.Waiting or Part.Staying;
    static string _met = ""; readonly bool _seen;
    TableGuest(BattleScreen b, string who, string line, bool seen) { _b = b; _who = who; _line = line; _seen = seen; _tint = RivalPicture.Tint(who); }

    public override void _Ready() { SetProcessInput(false); if (!Build()) return; if (_seen) Light(0, 0); else Open(); }
    public override void _ExitTree() { if (View != null && IsInstanceValid(View)) View.Steer = null; }

    // ------------------------------------------------------------------ the figure and its light

    Node3D _seat = null!, _figure = null!; readonly List<SpotLight3D> _behind = new(); readonly List<(Light3D L, float Full, Color Colour)> _room = new(); ShaderMaterial _paint = null!, _halo = null!, _mist = null!;
    Godot.Environment _air = null!; float _airFull; readonly List<Node3D> _army = new(); bool _built;

    bool Build()
    {
        if (_built) return true; if (Made(_who) is not { } shape) return false; _built = true; bool plain = Quality.Now == Detail.Low;
        AddChild(_seat = new Node3D { Visible = false }); _seat.AddChild(_figure = new Node3D()); _paint = new() { Shader = GD.Load<Shader>("res://shaders/guest.gdshader") }; _paint.SetShaderParameter("grain", Terrain.Grit); _paint.SetShaderParameter("tint", Linear(_tint));
        foreach (var m in shape) _figure.AddChild(new MeshInstance3D { Mesh = m, MaterialOverride = _paint, Layers = Own });
        // Rusk's helm is open at the back, and what shines behind him must not shine out of it.
        if (_who == "rusk") _figure.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = .43f, Height = .86f, RadialSegments = 24, Rings = 12 }, Position = new(-.1f, 2.08f, 0), MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Colors.Black, DisableFog = true }, Layers = Own, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // Two hard lamps behind them, a little of the lamp over the table from below, and one that comes past them and rakes over the ground toward the player.
        // Even in the lowest quality the figure shades itself: without that the lamps behind it shine right through, and it is no dark shape any more.
        SpotLight3D Lamp(Color c, float wide, uint on, bool shadow) { var l = new SpotLight3D { LightColor = c, SpotAttenuation = 0, SpotAngle = wide, SpotAngleAttenuation = .5f, SpotRange = 200, LightCullMask = on, ShadowCasterMask = on, ShadowEnabled = shadow && (on == Own || !plain), LightEnergy = 0 }; AddChild(l); _behind.Add(l); return l; }
        Lamp(_tint.Lightened(.15f), 21, Own, true); Lamp(_tint.Lightened(.1f), 21, Own, true); Lamp(new("ffcf96"), 34, Own, false); Lamp(_tint.Lightened(.35f), 40, ~Own, true);
        ShaderMaterial Air(float ground) { var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/guest_glow.gdshader") }; m.SetShaderParameter("soft", Terrain.Soft); m.SetShaderParameter("tint", Linear(_tint)); m.SetShaderParameter("ground", ground); return m; }
        void Sheet(Vector2 size, Vector3 at, ShaderMaterial m) => _seat.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = size }, Position = at, RotationDegrees = new(0, 90, 0), MaterialOverride = m, Layers = Own, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Sheet(new(13, 7.6f), new(-2.2f, K["haloY"], 0), _halo = Air(0)); Sheet(new(12, 2), new(K["mistX"], 1.2f, 0), _mist = Air(1));
        Room();
        _air = View.GetChildren().OfType<WorldEnvironment>().First().Environment; _airFull = _air.AmbientLightEnergy; View.Steer = Steer; return true;
    }
    /// <summary>The lamps of the room never touch them. Asked again each time they come, as a lamp may have been lit since.</summary>
    void Room() { foreach (var l in View.GetChildren().OfType<Light3D>()) if (_room.All(r => r.L != l)) { l.LightCullMask &= ~Own; l.ShadowCasterMask &= ~Own; _room.Add((l, l.LightEnergy, l.LightColor)); } }
    /// <summary>Their colour as light: deeper than as paint, because haze and film both wash it out.</summary>
    static Vector3 Linear(Color c) { c = Color.FromHsv(c.H, Math.Min(1, c.S * K["deep"]), 1).SrgbToLinear(); return new(c.R, c.G, c.B); }

    /// <summary>How much of the room is given over to them, from the light the player fights in to near darkness, and how much of them can be seen.</summary>
    void Light(float dark, float seen)
    {
        // The lamp over the table sets its own strength in every picture, so that one is turned down by its colour.
        foreach (var (l, full, colour) in _room) if (IsInstanceValid(l)) { if (l is SpotLight3D) l.LightColor = colour * Mathf.Lerp(1, K["lamp"], dark); else l.LightEnergy = full * Mathf.Lerp(1, l == _room[0].L ? K["sun"] : K["rim"], dark); }
        _air.AmbientLightEnergy = _airFull * Mathf.Lerp(1, K["air"], dark);
        _air.FogEnabled = dark > .01f; _air.FogMode = Godot.Environment.FogModeEnum.Depth; _air.FogDepthBegin = K["fogA"]; _air.FogDepthEnd = K["fogB"]; _air.FogDepthCurve = K["fogC"]; _air.FogDensity = K["fog"] * dark; _air.FogLightColor = new Color("060606").Lerp(_tint.Darkened(.9f), .6f); _air.FogSkyAffect = 0; _air.FogSunScatter = 0; _air.FogAerialPerspective = 0;
        float[] full_ = [K["backL"], K["backR"], K["bounce"], K["rake"] * dark * (_part == Part.Staying ? K["endRake"] : 1)]; for (int i = 0; i < _behind.Count; i++) { var l = _behind[i]; l.LightEnergy = full_[i] * seen; l.Visible = l.LightEnergy > .001f; }
        _paint.SetShaderParameter("glow", K["glow"] * seen); _paint.SetShaderParameter("ink", K["ink"]); _paint.SetShaderParameter("waist", K["waist"] + (_who == "rusk" ? .35f : 0)); /* He is as broad as he is high, and all of that lit is a ball. */ _paint.SetShaderParameter("edge", K["edge"] * seen); _halo.SetShaderParameter("tight", K["tight"]); _halo.SetShaderParameter("power", K["halo"] * seen); _halo.SetShaderParameter("shafts", K["shafts"]); _mist.SetShaderParameter("power", K["mist"] * seen);
        _seat.Visible = seen > .001f;
    }

    /// <summary>Stands them beyond the table, looking at a point, and puts their lamps round them.</summary>
    void Seat(Vector3 at, Vector3 eye, float size)
    {
        var d = eye - at; float yaw = MathF.Atan2(-d.Z, d.X); _seat.Transform = new(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * size), at);
        Vector3 At(float x, float y, float z) => _seat.Transform * new Vector3(x, y, z); void Aim(int i, Vector3 from, Vector3 to) => _behind[i].LookAtFromPosition(from, to);
        float a = K["round"] * MathF.PI / 180, far = 7; Aim(0, At(-MathF.Sin(a) * far, K["up"], -MathF.Cos(a) * far), At(0, 1.7f, 0)); Aim(1, At(-MathF.Sin(a) * far, K["up"] + .6f, MathF.Cos(a) * far), At(0, 1.7f, 0)); Aim(2, At(4.5f, -.2f, .6f), At(0, 1.9f, 0));
        Aim(3, At(-2.4f, K["rakeY"], 0), eye with { Y = 0 } + (at - eye) with { Y = 0 } * .3f);
    }

    // ------------------------------------------------------------------ the camera

    /// <summary>A view as somebody holding the camera thinks of it: what it looks at, from how far, from which side and how steeply.</summary>
    readonly record struct Shot(Vector3 To, float Far, float Side, float Down, float Fov)
    {
        public Vector3 Eye => To + new Vector3(MathF.Sin(Side) * MathF.Cos(Down), MathF.Sin(Down), MathF.Cos(Side) * MathF.Cos(Down)) * Far;
        public static Shot Of(Vector3 eye, Vector3 to, float fov) { var d = eye - to; float far = d.Length(); return new(to, far, MathF.Atan2(d.X, d.Z), MathF.Asin(d.Y / far), fov); }
        /// <summary>Halfway round and halfway up, so that what lies between two views is a swing of the arm and not a straight line through the furniture.</summary>
        public Shot On(Shot b, float k) => new(To.Lerp(b.To, k), Far * MathF.Pow(b.Far / Far, k), Mathf.LerpAngle(Side, b.Side, k), Mathf.Lerp(Down, b.Down, k), Mathf.Lerp(Fov, b.Fov, k));
    }
    Shot _low; float _share; Vector2 _home; CameraAttributesPractical? _lens;

    /// <summary>Called once the view has put the camera where the player wants it.</summary>
    void Steer(Camera3D cam)
    {
        if (_part is Part.Opening or Part.Rising && View.Focus != _home) { View.Focus = _home; } if (_share <= .0005f) return;
        var play = Shot.Of(cam.Position, new Vector3(View.Focus.X, 0, View.Focus.Y), cam.Fov); var now = play.On(_low, _share); cam.LookAtFromPosition(now.Eye, now.To); cam.Fov = now.Fov;
    }

    // ------------------------------------------------------------------ before a round

    Func<Package?, Color>? _colours; CanvasLayer _veil = null!; ColorRect _black = null!, _top = null!, _low_ = null!; Control _words = null!; readonly List<CanvasLayer> _desk = new();

    void Open()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        // The key that opened the round has done its work. Without this it would go on and start the clock behind the picture.
        GetViewport().SetInputAsHandled(); _part = Part.Opening; _t = 0; _home = View.Focus; SetProcessInput(true); _colours = View.PackageTint; View.PackageTint = null; View.Selected = new(); foreach (var l in _b.GetChildren().OfType<CanvasLayer>()) if (l.Visible && l is not Lamp) _desk.Add(l); Fade(0); // the lamp darkens the corners and cannot do that halfway, so it does it here too
        // Their army stands where it always starts, as small shapes in the dark. The fog would hide it.
        var now = _b.Now; for (int i = 0; i < now.Units.Length; i++) if (now.Units[i] is { Team: 1 } u && !now.Seen[i]) { var m = Models.Build(u.Kind, 1, u.Radius); m.Root.Position = BattleView.W(u.Pos); m.Body.Rotation = new(0, -u.Facing, 0); if (u.Kind == UnitKind.Rifle) m.Arm.Rotation = default; AddChild(m.Root); _army.Add(m.Root); }
        if (Quality.Now != Detail.Low && K["blur"] > 0) View.Cam.Attributes = _lens = new CameraAttributesPractical(); GetViewport().UseDebanding = true; Frame_(); Words(); Show_(0); Sfx.Play("boom", .28f, .5f); if (Main.Auto != null) GD.Print($"guest: set up in {clock.ElapsedMilliseconds} ms");
    }

    /// <summary>Finds the place for the camera: low behind the nearest of the player's own, looking across the table at an angle, so that their line runs away on one side and the other army stands on the other.</summary>
    void Frame_()
    {
        float th = K["theta"] * MathF.PI / 180; V2 ahead = new(MathF.Sin(th), -MathF.Cos(th)), right = new(MathF.Cos(th), MathF.Sin(th));
        var mine = _b.Now.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).Select(u => u.Pos).ToList(); if (mine.Count == 0) mine = [new(_b.Sc.Width * .25f, _b.Sc.Height * .5f)];
        var near = mine.MinBy(p => V2.Dot(p, ahead)); var from = near - ahead * K["back"] + right * K["side"];
        // As far as the far edge of the table along that line, and a step beyond it.
        float reach = (from.Y + K["out"]) / MathF.Max(.2f, -ahead.Y); var seat = from + ahead * reach + right * K["off"]; var eye = BattleView.W(from, K["high"]); var at = BattleView.W(seat, -.6f - K["sink"] * K["size"] * reach / 44);
        Seat(at, eye, K["size"] * reach / 44); _seat.RotateY(K["turn"] * MathF.PI / 180); float far = (at - eye).Length(); var dir = new Vector3(ahead.X * MathF.Cos(K["pitch"] * MathF.PI / 180), MathF.Sin(K["pitch"] * MathF.PI / 180), ahead.Y * MathF.Cos(K["pitch"] * MathF.PI / 180)); _low = Shot.Of(eye, eye + dir * far, K["fov"]);
    }

    void Words()
    {
        AddChild(_veil = new CanvasLayer { Layer = 4 }); var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = Ui.Theme }; _veil.AddChild(root.Full()); ColorRect Bar() => new() { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(new TextureRect { Texture = new GradientTexture2D { Width = 256, Height = 256, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new(.5f, .45f), FillTo = new(1.02f, 1.02f), Gradient = new() { Offsets = [0, .5f, 1], Colors = [new(0, 0, 0, 0), new(0, 0, 0, .06f), new(0, 0, 0, .78f)] } }, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore }.Full());
        root.With(_top = Bar(), _low_ = Bar()); _top.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide); _low_.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End }; v.AddThemeConstantOverride("separation", 4); var name = MenuParts.Small(Rivals.All.FirstOrDefault(r => r.Id == _who)?.Name ?? _who, _tint.Lightened(.2f), 18); var line = Ui.Label($"\"{_line}\"", 30, Colors.White); foreach (var l in new[] { name, line }) { l.HorizontalAlignment = HorizontalAlignment.Center; l.AddThemeColorOverride("font_shadow_color", new(0, 0, 0, .9f)); l.AddThemeConstantOverride("shadow_outline_size", 8); }
        _words = v.With(name, line); root.AddChild(_words); _words.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide); _words.OffsetTop = -240; _words.OffsetBottom = -MathF.Max(16, (K["bar"] - 78) / 2); root.AddChild(_black = Bar()); _black.Full();
    }

    /// <summary>The opening at a moment: 0 to 1 while it stands, then how far the view has risen.</summary>
    void Show_(float t)
    {
        // Whoever asked for less shaking and flashing gets a cut in the dark instead of a flight over the table.
        float rise = _part == Part.Rising ? Math.Clamp(t / Rise, 0, 1) : 0, way = Calm ? rise < .5f ? 0 : 1 : rise, k = way < .5f ? 4 * way * way * way : 1 - MathF.Pow(-2 * way + 2, 3) / 2, still = _part == Part.Opening ? t : Hold + t;
        _share = 1 - k; Light(1 - Ease(0, 1, way), 1 - Math.Clamp(way * 1.8f, 0, 1));
        float open = Math.Clamp(1 - rise * 1.5f, 0, 1); _top.OffsetBottom = K["bar"] * open; _low_.OffsetTop = -K["bar"] * open; _words.Modulate = new(1, 1, 1, Math.Clamp(still / .3f - .4f, 0, 1) * Math.Clamp(1 - (rise - .3f) / .28f, 0, 1)); _black.Color = new(0, 0, 0, _frozen ? 0 : Math.Max(Math.Clamp(1 - still / .4f, 0, 1), Calm && rise > 0 ? 1 - MathF.Abs(rise * 2 - 1) : 0));
        if (_lens is { } g) { g.DofBlurNearEnabled = way < .5f && K["blur"] > 0; g.DofBlurNearDistance = K["blurAt"]; g.DofBlurNearTransition = 2.4f; g.DofBlurAmount = K["blur"]; }
        float breath = MathF.Sin(still * 2.1f) * .006f; _figure.Transform = new(new Basis(Vector3.Back, -.03f + .02f * Math.Clamp(still / Hold, 0, 1)) * Basis.FromScale(new(1, 1 + breath, 1)), Vector3.Zero);
        foreach (var m in _army) m.Visible = way < .3f; Fade(Math.Clamp((rise - .6f) / .4f, 0, 1)); Mist((way - .5f) / .4f);
    }
    /// <summary>The fog over what the player's side cannot see. It would lie over the visitor too, so it only comes once they are gone.</summary>
    void Mist(float a) { a = Math.Clamp(a, 0, 1); View.Fog.Layers = a > 0 ? 1u : 0u; if (a < 1) (View.Fog.MaterialOverride as ShaderMaterial)?.SetShaderParameter("amount", a); }
    void Fade(float a) { foreach (var l in _desk) { l.Visible = a > .01f; foreach (var c in l.GetChildren().OfType<CanvasItem>()) c.Modulate = new(1, 1, 1, a); } }

    /// <summary>Puts everything back the way the player's side of the table has it.</summary>
    void Close()
    {
        if (_part is not (Part.Opening or Part.Rising)) return; _part = Part.Away; _share = 0; SetProcessInput(false); Light(0, 0); Fade(1); _desk.Clear(); View.Fog.Layers = 1; View.Selected = _b.Sel; View.PackageTint = _colours; View.Cam.Attributes = null; _lens = null; _veil.QueueFree(); foreach (var m in _army) m.QueueFree(); _army.Clear(); View.PlaceCamera(0);
    }

    /// <summary>A second and a half is short for a long line, so it stays a little longer under the top edge, where nothing else is before a round begins.</summary>
    void Echo()
    {
        var l = Ui.Label($"\"{_line}\"", 19); l.HorizontalAlignment = HorizontalAlignment.Center; l.MouseFilter = Control.MouseFilterEnum.Ignore;
        // On a plate like everything else up there, because sand and grass are too bright for loose words. It ends above the briefing, which begins at 91.
        var look = (StyleBox)Skin.Plate(4).Duplicate(); look.ContentMarginLeft = look.ContentMarginRight = 14; look.ContentMarginTop = 2; look.ContentMarginBottom = 3; var card = new PanelContainer { Theme = Ui.Theme, MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = Colors.Transparent }; card.AddThemeStyleboxOverride("panel", look); card.AddChild(l);
        var layer = new CanvasLayer { Layer = 4 }; AddChild(layer); layer.AddChild(card); card.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop); card.GrowHorizontal = Control.GrowDirection.Both; card.OffsetTop = 53; card.OffsetBottom = 53; _echo = card; _said = 0;
    }
    Control? _echo; float _said;
    void Linger(float dt) { if (_echo == null) return; _said += dt; if (_b.Started) _said = Math.Max(_said, 4); _echo.Modulate = new(1, 1, 1, Math.Clamp(_said / .3f, 0, 1) * Math.Clamp((4.4f - _said) / .4f, 0, 1)); if (_said >= 4.4f) { _echo.GetParent().QueueFree(); _echo = null; } }

    // ------------------------------------------------------------------ after a round

    /// <summary>The fight is decided. They lean in over the table if they won it, and back into the dark if they did not.</summary>
    /// <param name="won">True if the player won, null if nobody did.</param>
    public void After(bool? won) { Close(); if (!Wanted || Calm || !Build()) return; _won = won; _part = Part.Waiting; _t = 0; SetProcessInput(true); }

    bool? _won; readonly List<CanvasItem> _quiet = new(); Vector2 _left, _found; V2 _clash;
    /// <summary>The view goes down to the edge of the table, to where the fight ended, with them straight across from it.</summary>
    void Fall()
    {
        Room(); _part = Part.Staying; _t = _lean = _step = 0; _b.Moved(); _left = _found = View.Focus; var f = _b.Now; _clash = _b.Stand ?? Story.Action(_b.Rec, _b.Rec.Frames.Count - 1, 120, 0, new(View.Focus.X, View.Focus.Y));
        foreach (var l in _b.GetChildren().OfType<CanvasLayer>()) foreach (var c in l.GetChildren()) if (c is Overlay or FlagWords or GoalMarks or GoalBar) _quiet.Add((CanvasItem)c); else if (c is Hud h) foreach (var part in h.GetChildren()) if (part is TopBar or Minimap) _quiet.Add((CanvasItem)part);
        var c0 = BattleView.W(new(Math.Clamp(_clash.X, 7, _b.Sc.Width - 7), _clash.Y)); float size = K["endSize"] * (c0.Z + K["endBack"] + K["endOut"]) / 42; var at = new Vector3(c0.X + K["endOff"], -.6f - K["sink"] * size, -K["endOut"]); var eye = new Vector3(c0.X - K["endOff"], K["endHigh"], c0.Z + K["endBack"]);
        Seat(at, eye, size); float down = K["endPitch"] * MathF.PI / 180; var ahead = ((at - eye) with { Y = 0 }).Normalized(); float far = ((at - eye) with { Y = 0 }).Length();
        // The result stands at the right, so the camera looks a little past them, and they are in the middle of what is left free.
        var v = GetViewport().GetVisibleRect().Size; float past = MathF.Atan((1 - 2 * ResultCard.Free(v).X / v.X) * MathF.Tan(K["endFov"] * MathF.PI / 360) * v.X / v.Y); ahead = ahead.Rotated(Vector3.Up, -past);
        _low = Shot.Of(eye, eye + (ahead * MathF.Cos(down) - new Vector3(0, MathF.Sin(down), 0)) * far, K["endFov"]);
    }
    static float Ease(float from, float to, float t) { t = Math.Clamp((t - from) / (to - from), 0, 1); return t * t * (3 - 2 * t); }
    /// <summary>How long they are there after a round the player won: down, a look, and away.</summary>
    const float Gone = 3.4f;
    float _lean, _step;
    void Stay(float t, float dt = 9)
    {
        bool theirs = _won == false; float down = Ease(0, 1.25f, t), up = theirs ? 0 : Ease(2.2f, Gone, t), seen = Ease(.35f, 1.2f, t), lean, step; _share = down * (1 - up);
        // Forward over the table and staying there, or a breath, and back out of the light.
        if (theirs) { lean = Ease(1, 2.5f, t); step = lean; } else { float back = Ease(1.25f, 2.6f, t); lean = -.8f * back; step = -1.3f * back; seen *= 1 - Ease(1.4f, 2.5f, t); }
        float soon = 1 - MathF.Exp(-dt * 7), breath = MathF.Sin(t * 1.7f) * .006f; _lean += (lean - _lean) * soon; _step += (step - _step) * soon;
        _figure.Transform = new(new Basis(Vector3.Back, -.03f - _lean * K["lean"] * MathF.PI / 180) * Basis.FromScale(new(1, 1 + breath, 1)), new(_step * K["step"], 0, 0));
        Light(down * (theirs ? 1 : 1 - Ease(1.8f, 2.9f, t)), seen); foreach (var q in _quiet) if (IsInstanceValid(q)) q.Modulate = new(1, 1, 1, 1 - _share);
        if (!theirs && t >= Gone) Leave();
    }
    /// <summary>They are gone, and the table is as it was.</summary>
    void Leave() { if (_part == Part.Staying && View.Focus.DistanceTo(_found) < .05f) _b.BackToWinners(); /* unless the player has moved the view meanwhile */ _part = Part.Away; _share = 0; SetProcessInput(false); Light(0, 0); foreach (var q in _quiet) if (IsInstanceValid(q)) q.Modulate = Colors.White; _quiet.Clear(); }

    // ------------------------------------------------------------------ time, and being told to go

    public override void _Process(double d)
    {
        Linger((float)d); if (_frozen || _part == Part.Away) return; _t += (float)Math.Min(d, .05);
        if (_part is Part.Waiting or Part.Staying && (_b.Replaying || !_b.Over)) { Leave(); return; } if (_part == Part.Waiting) { if (_b.LastBlow) _t = 0; else if (_t > (_b.Stand != null ? 1.9f : .3f)) Fall(); return; } // The last blow is seen out first, and so are the winners.
        // Whoever moves the view wants to see the table.
        if (_part == Part.Staying) { if (_won == false && _t > 1.3f && View.Focus.DistanceTo(_left) > .4f) { _won = null; _t = 1.25f; } _left = View.Focus; Stay(_t, (float)Math.Min(d, .05)); return; }
        if (_b.Started) { Close(); return; } if (_part == Part.Opening && _t >= Hold) { _part = Part.Rising; _t = 0; } if (_part == Part.Rising && _t >= Rise) { Close(); if (!_brief) Echo(); return; } if (_part is Part.Opening or Part.Rising) Show_(_t);
    }

    /// <summary>Any key or click ends the opening at once. An order given with a key still counts; a click cannot, because nobody could have aimed it.</summary>
    public override void _Input(InputEvent e)
    {
        if (_frozen || Main.I.Covered || KeyWalk.Twice) return; bool key = e is InputEventKey { Pressed: true, Echo: false, Keycode: not (Key.Shift or Key.Ctrl or Key.Alt or Key.Meta) }, click = e is InputEventMouseButton { Pressed: true }; if (!key && !click) return;
        // Afterwards the mouse belongs to the result, and a key brings the table back.
        if (_part is Part.Waiting or Part.Staying) { if (key) Leave(); return; } bool early = _part == Part.Opening || _t < Rise * .5f; Close();
        if (click && early || e is InputEventKey { Keycode: Key.Space or Key.Enter or Key.KpEnter or Key.Escape }) GetViewport().SetInputAsHandled();
    }

    // ------------------------------------------------------------------ for looking at it

    /// <summary>For looking at a face nobody plays against here yet: whoever it is comes to the table of the fight that is open.</summary>
    static async void Bring(string who)
    {
        InScripts = true; Expect(who); for (int i = 0; i < 900 && Made(who) == null; i++) await Main.I.ToSignal(Main.I.GetTree(), SceneTree.SignalName.ProcessFrame);
        if (AutoPlay.Battle is not { } b || !IsInstanceValid(b)) return; foreach (var old in b.View.GetChildren().OfType<TableGuest>().ToList()) { old.Close(); old.Free(); } Meet(b, who, "Whatever they say goes here.");
    }
    /// <summary>For scripts: "on" lets guests into scripted games. Anything else is NAME=NUMBER pairs: the picture holds still with those numbers, at a moment of the way up (rise=0 to 1) or of the end (end=SECONDS).</summary>
    public static void Script(string arg)
    {
        if (arg is "on" or "") { InScripts = true; return; } if (!arg.Contains('=')) { Bring(arg); return; } float? rise = null, end = null;
        foreach (var ab in arg.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('='))) { float v = float.Parse(ab[1], System.Globalization.CultureInfo.InvariantCulture); if (ab[0] == "rise") rise = v; else if (ab[0] == "end") end = v; else if (K.ContainsKey(ab[0])) K[ab[0]] = v; else GD.PushError("No such number: " + ab[0]); }
        if (AutoPlay.Battle is not { } b || b.View.GetChildren().OfType<TableGuest>().FirstOrDefault() is not { _built: true, _part: not Part.Away } g) { GD.PushError("Nobody is at the table"); return; }
        g._frozen = true; if (end is { } e) { g.Fall(); g.Stay(e); } else { g._part = rise == null ? Part.Opening : Part.Rising; g.Frame_(); g.Show_(rise is { } r ? r * Rise : 1.2f); }
    }
}
