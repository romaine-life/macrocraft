using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>Pictures of the miniatures themselves. Each kind is photographed once for each side, and every screen shares the result.</summary>
public static class UnitPicture
{
    const int Side = 256; static readonly Dictionary<(UnitKind, int, Flag, bool), ImageTexture> All = new(); static readonly Queue<(UnitKind Kind, int Team, Flag Flag, bool Whole)> Waiting = new(); static bool _busy, _stopped; static int _coming; static GradientTexture2D? _back;
    /// <summary>The graphics card still owes us a picture.</summary>
    public static bool Coming => _coming > 0;
    /// <summary>The game is closing: no more pictures are asked for.</summary>
    public static void Stop() => _stopped = true;

    /// <summary>The picture alone, on a clear background. The very first time it is asked for it stays blank for a frame or two, then fills in by itself.</summary>
    /// <param name="flag">Shows him as the captain who carries this flag.</param>
    public static Texture2D Of(UnitKind kind, int team = 0, Flag flag = Flag.None) => Get((kind, team, flag, false));
    /// <summary>The whole miniature on its base, seen from lower down, with every kind of soldier at the same scale. For standing an army in ranks.</summary>
    public static Texture2D Whole(UnitKind kind, int team = 0) => Get((kind, team, Flag.None, true));
    static ImageTexture Get((UnitKind Kind, int Team, Flag Flag, bool Whole) key)
    {
        if (All.TryGetValue(key, out var t)) return t;
        using var blank = Image.CreateEmpty(Side, Side, true, Image.Format.Rgba8); t = All[key] = ImageTexture.CreateFromImage(blank); Waiting.Enqueue(key);
        if (!_busy) { _busy = true; Callable.From(Shoot).CallDeferred(); } return t;
    }

    /// <summary>The sides changed colour. Everyone is photographed again into the same pictures.</summary>
    public static void Repaint() { foreach (var key in All.Keys) if (!Waiting.Contains(key)) Waiting.Enqueue(key); if (Waiting.Count == 0 || _busy) return; _busy = true; Callable.From(Shoot).CallDeferred(); }

    /// <summary>The picture in a dark steel frame with its side's colour along the bottom.</summary>
    public static Control Framed(UnitKind kind, int team, float size, Flag flag = Flag.None)
    {
        var frame = new PanelContainer { CustomMinimumSize = new(size, size), MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, ClipContents = true };
        var box = Ui.Box(Ui.Inset, 0, 2, Ui.Line); box.BorderWidthBottom = size < 40 ? 2 : 3; box.BorderColor = team == 0 ? Ui.Mine : Ui.Theirs; box.BorderWidthLeft = box.BorderWidthRight = box.BorderWidthTop = 0; box.ContentMarginBottom = box.BorderWidthBottom; frame.AddThemeStyleboxOverride("panel", box);
        frame.AddChild(new TextureRect { Texture = _back ??= new GradientTexture2D { Width = 4, Height = 64, FillFrom = new(0, 0), FillTo = new(0, 1), Gradient = new() { Offsets = [0, 1], Colors = [new("0b0e12"), new("242d36")] } }, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore });
        frame.AddChild(new TextureRect { Texture = Of(kind, team, flag), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore });
        if (flag != Flag.None) { var t = FlagArt.Icon(flag, team); float high = MathF.Max(17, size * .44f); frame.AddChild(new TextureRect { Texture = t, CustomMinimumSize = new(high * t.GetWidth() / t.GetHeight(), high), SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore }); }
        return frame;
    }

    /// <summary>One picture for each kind, with how many there are.</summary>
    public static HBoxContainer Row(IEnumerable<(UnitKind Kind, int Count)> who, int team, float size) => Row(who.Select(w => (w.Kind, w.Count, Flag.None)), team, size);
    /// <summary>The soldiers of one side, those under a captain with his flag.</summary>
    public static HBoxContainer Row(IEnumerable<Squad> squads, int team, float size) => Row(squads.Where(q => q.Team == team && q.Kind.IsSoldier()).GroupBy(q => (q.Kind, q.Captain)).Select(g => (g.Key.Kind, g.Sum(q => q.Count), g.Key.Captain)), team, size);
    /// <summary>One picture for each kind and flag, with how many there are.</summary>
    public static HBoxContainer Row(IEnumerable<(UnitKind Kind, int Count, Flag Flag)> who, int team, float size)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; row.AddThemeConstantOverride("separation", (int)(size / 9));
        foreach (var (kind, n, flag) in who)
        {
            var f = Framed(kind, team, size, flag); row.AddChild(f); f.TooltipText = $"{n} {(n == 1 ? RuleText.TypeNoun(kind) : RuleText.TypeNames(kind))}" + (flag == Flag.None ? "" : "\n" + Flags.Says(flag)); f.MouseFilter = Control.MouseFilterEnum.Pass;
            var l = Ui.Label(n.ToString(), Math.Max(14, (int)(size * .32f)), Colors.White); l.HorizontalAlignment = HorizontalAlignment.Right; l.VerticalAlignment = VerticalAlignment.Bottom; l.SizeFlagsVertical = Control.SizeFlags.Fill; l.MouseFilter = Control.MouseFilterEnum.Ignore; l.AddThemeColorOverride("font_outline_color", new(0, 0, 0, .9f)); l.AddThemeConstantOverride("outline_size", 6);
            var pad = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; pad.AddThemeConstantOverride("margin_right", 4); f.AddChild(pad.With(l));
        }
        return row;
    }

    /// <summary>Takes the pictures nobody has asked for yet, one at a time and never during a fight. Then a page or a pick that needs them has them at once.</summary>
    public static async void Ahead()
    {
        async System.Threading.Tasks.Task Rest(double s) => await Main.I.ToSignal(Main.I.GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
        await Rest(.6); foreach (bool whole in new[] { true, false }) foreach (var kind in Enum.GetValues<UnitKind>().Where(k => k.IsSoldier())) for (int team = 0; team < 2; team++)
        {
            while (_busy || Main.I.Current is BattleScreen { Over: false }) await Rest(.1); if (_stopped) return; if (All.ContainsKey((kind, team, Flag.None, whole))) continue; Get((kind, team, Flag.None, whole)); await Rest(.05);
        }
    }

    static async void Shoot()
    {
        // Everything asked for in the same moment is photographed in the same frame, each in a small studio of its own.
        while (Waiting.Count > 0)
        {
            var set = new List<((UnitKind, int, Flag, bool) Key, SubViewport V)>(); while (set.Count < 16 && Waiting.TryDequeue(out var w)) { var t = AutoPlay.Clock; set.Add((w, Studio(w.Kind, w.Team, w.Flag, w.Whole))); AutoPlay.Cost($"studio for {w.Kind} {w.Team}", t); }
            for (int i = 0; i < 2; i++) await Main.I.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var fetch = set.Select(x => (x.Key, x.V, Image: Fetch(x.V))).ToList();
            foreach (var (key, v, coming) in fetch) { using var img = await coming; if (img == null || !GodotObject.IsInstanceValid(v)) return; var back = AutoPlay.Clock; img.GenerateMipmaps(); All[key].SetImage(img); v.QueueFree(); AutoPlay.Cost("a picture put to use", back); }
        }
        _busy = false;
    }
    /// <summary>Brings a picture back from the graphics card. Asked for and picked up a few frames later it costs nothing. Waiting for it would stop the game until the card has done everything else it was given.</summary>
    static async System.Threading.Tasks.Task<Image?> Fetch(SubViewport v)
    {
        if (_stopped || !GodotObject.IsInstanceValid(v)) return null; v.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled; byte[]? got = null;
        if (RenderingServer.GetRenderingDevice() is { } card && RenderingServer.TextureGetRdTexture(v.GetTexture().GetRid()) is { IsValid: true } t && card.TextureGetFormat(t).Format == RenderingDevice.DataFormat.R8G8B8A8Unorm && card.TextureGetDataAsync(t, 0, Callable.From<byte[]>(d => { got = d; _coming--; })) == Error.Ok && ++_coming > 0)
            for (int i = 0; i < 90 && got == null; i++) await Main.I.ToSignal(Main.I.GetTree(), SceneTree.SignalName.ProcessFrame);
        if (got is { Length: Side * Side * 4 }) return Image.CreateFromData(Side, Side, false, Image.Format.Rgba8, got);
        if (!GodotObject.IsInstanceValid(v)) return null; var img = v.GetTexture().GetImage(); img.Convert(Image.Format.Rgba8); return img;
    }
    static SubViewport Studio(UnitKind kind, int team, Flag flag, bool whole)
    {
        var v = new SubViewport { Size = new(Side, Side), TransparentBg = true, OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always }; Main.I.AddChild(v);
        v.AddChild(new WorldEnvironment { Environment = _light ??= new() { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new(0, 0, 0, 0), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new("9db2cf"), AmbientLightEnergy = .5f, Sky = BattleView.Room(), ReflectedLightSource = Godot.Environment.ReflectionSource.Sky, TonemapMode = Godot.Environment.ToneMapper.Filmic, TonemapWhite = 4.5f, TonemapExposure = 1.1f } });
        v.AddChild(new DirectionalLight3D { RotationDegrees = new(-42, -38, 0), LightEnergy = 2.1f, LightColor = new("ffe2bd"), ShadowEnabled = true }); v.AddChild(new DirectionalLight3D { RotationDegrees = new(-24, 152, 0), LightEnergy = 1.3f, LightColor = new("8fb4f0") });
        var cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal }; v.AddChild(cam); cam.MakeCurrent(); var m = Models.Build(kind, team, kind.IsBuilding() ? 1.5f : .42f); m.Body.Rotation = new(0, team == 0 ? -.65f : -2.5f, 0); m.Base.MaterialOverride = _calm ??= Calm(); v.AddChild(m.Root); if (flag != Flag.None) Models.Blow(Models.Promote(m, kind, team, flag), kind, .8f); if (whole) Stand(cam, kind); else Frame(cam, m); return v;
    }
    static void Stand(Camera3D cam, UnitKind kind) { bool big = kind.IsBuilding(); var at = new Vector3(0, big ? 1.1f : .78f, 0); cam.Size = big ? 4.4f : 1.95f; cam.LookAtFromPosition(at + new Vector3(0, 1.7f, 5), at); }
    // The rings under the figures glow in a dark battle. In a picture that only draws the eye away from the figure.
    static ShaderMaterial Calm() { var c = (ShaderMaterial)Models.Paint.Duplicate(); c.SetShaderParameter("glow", .7f); return c; }
    static Godot.Environment? _light; static ShaderMaterial? _calm;
    /// <summary>Fits the figure to the picture, whatever its shape. The base may run off the bottom, so the figure itself can be larger.</summary>
    static void Frame(Camera3D cam, Models.Mini m)
    {
        cam.LookAtFromPosition(new(0, 3.2f, 6), Vector3.Zero); var b = cam.GlobalBasis; float l = 99, r = -99, lo = 99, hi = -99;
        foreach (var part in new[] { m.Body, m.Arm }.Concat(m.Body.GetChildren().OfType<MeshInstance3D>())) { if (part.Mesh == null) continue; var box = part.Mesh.GetAabb(); var to = part.GlobalTransform; for (int i = 0; i < 8; i++) { var p = to * box.GetEndpoint(i); float x = p.Dot(b.X), y = p.Dot(b.Y); l = MathF.Min(l, x); r = MathF.Max(r, x); lo = MathF.Min(lo, y); hi = MathF.Max(hi, y); } }
        cam.Size = MathF.Max(r - l, hi - lo) * 1.02f; cam.GlobalPosition = b.X * ((l + r) / 2) + b.Y * ((lo + hi) / 2) + b.Z * 6;
    }
}
