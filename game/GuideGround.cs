using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>Plays the guide's small tables, whole, from one place, with the marks a real fight has on its ground.</summary>
public partial class GroundStage : MenuStage, IStage
{
    static readonly Scenario None = new(); Scenario IStage.Sc => Playing ?? None; Frame IStage.Now => Moment; BattleView IStage.View => Table; int IStage.Guarded => 0; bool IStage.AtRisk => Fight?.GoalAtRisk ?? false;
    public bool Set => Playing != null;
    protected override World Make(Scenario s, int run, Tuning t) => GroundGuide.Build(s, t, (ulong)run + 1);
    protected override void Lead(World w, Scenario s, bool due) { if (due) GroundGuide.Lead(w, s); }
    protected override (string, string) Words(Scenario s) => ("", "");
    protected override (V2 At, float Zoom) Aim() => Playing is { } s ? (new(s.Width / 2, s.Height / 2 + .6f), 71) : base.Aim();
    public override void _Process(double d)
    {
        base._Process(d); if (Playing is not { } s) return; Table.OnlySeen = s.Id == "guide-fog"; Lamp.Position = new(s.Width / 2, 24, s.Height / 2 + 7); Lamp.SpotRange = 46; Lamp.LightEnergy = 7;
    }
}

/// <summary>What there is on the ground besides soldiers: gates, rings, walls and fog, each with a small table that shows it.</summary>
public partial class GuideGround : GuidePage
{
    static int _pick; readonly GroundStage _stage = new(); readonly Control _cover = new() { MouseFilter = MouseFilterEnum.Ignore }, _window = new() { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore }, _over = new() { MouseFilter = MouseFilterEnum.Ignore }, _side = new() { MouseFilter = MouseFilterEnum.Ignore }; readonly List<(Button B, Control Face)> _tiles = new(); GoalMarks? _marks; Label _under = null!;
    public override string Keys => "Left and Right pick one   ·   Enter plays it yourself   ·   Up and Down turn the page   ·   Esc closes";
    static GroundGuide.Table Now => GroundGuide.All[_pick];

    public override void _Ready()
    {
        Stand.Doing = null; Stand.Show(); var p = GuideScreen.Picture;
        // The picture is the middle of a taller view, because the camera leaves room for a frame round it.
        var port = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false }; port.AddChild(_stage); _stage.Middle = new(0, -20); var view = new SubViewportContainer { Stretch = true, MouseFilter = MouseFilterEnum.Ignore }; view.AddChild(port);
        _window.AddChild(view.At(0, -p.Size.Y * .4f, p.Size.X, p.Size.Y * 1.8f)); _window.AddChild(_over.At(0, -p.Size.Y * .4f, p.Size.X, p.Size.Y * 1.8f));
        _cover.Draw += () => { float c = _stage.Cover, ink = Math.Clamp(c * 2 - 1, 0, 1); _cover.DrawRect(new(Vector2.Zero, _cover.Size), Ui.Ink with { A = MathF.Min(1, c * 2) }); if (ink > 0) MenuParts.Plan(_cover, new(90, 120, _cover.Size.X - 180, _cover.Size.Y - 260), Now.Fight, .62f * ink, 2.6f); };
        Behind.With(_window.At(p.Position.X, p.Position.Y, p.Size.X, p.Size.Y), _cover.At(p.Position.X, p.Position.Y, p.Size.X, p.Size.Y)); AddChild(_side.Full());
        RowName("What there is on the ground besides soldiers", X(0), Across(10)); float w = (Across(10) - MenuScreen.Gap * 3) / 4; const float h = 152; var f = ThemeDB.FallbackFont;
        for (int i = 0; i < GroundGuide.All.Length; i++)
        {
            int k = i; var t = GroundGuide.All[i]; var (b, face) = MenuParts.Plate(t.Name, () => Choose(k), w, h); AddChild(b.At(X(0) + i * (w + MenuScreen.Gap), GuideScreen.Base + 48)); _tiles.Add((b, face)); face.Draw += () =>
            {
                bool on = _pick == k; Sign(face, k, new(18, 18, 112, h - 36), on ? 1 : b.IsHovered() ? .95f : .8f); face.DrawString(Ui.Heading, new(150, 64), t.Name, HorizontalAlignment.Left, w - 162, 27, on ? Colors.White : Ui.Text); int size = MenuParts.Width(f, t.Short, 18) > w - 164 ? 17 : 18; face.DrawString(f, new(150, 94), t.Short, HorizontalAlignment.Left, w - 160, size, new("b4bfc7")); if (on) face.DrawRect(new(1, -1, w - 2, 4), Ui.Accent);
            };
        }
        _under = Go("Play it yourself", X(10), Across(2)).Under; Choose(_pick);
    }
    public override void _Process(double d) { _cover.QueueRedraw(); if (_marks == null && _stage.Set) _over.AddChild(_marks = new GoalMarks(_stage)); if (_marks != null) _marks.Visible = _stage.Cover < .5f; }

    void Choose(int i)
    {
        _pick = i; foreach (var (b, face) in _tiles) { MenuParts.Stand(b, _tiles.IndexOf((b, face)) == i, false); face.QueueRedraw(); } var t = Now; _stage.Show(t.Fight); _side.Clear(); var p = GuideScreen.Picture;
        _side.AddChild(Ui.Label(t.Name, 46).At(p.Position.X + 24, p.Position.Y + 12)); _side.AddChild(Ui.Label(t.Rule, MenuParts.Fit(ThemeDB.FallbackFont, t.Rule, p.Size.X - 48, 20)).At(p.Position.X + 24, p.End.Y - 46, p.Size.X - 48, 28));
        var v = Words(7, 5, _side); Head(v, "How it works"); foreach (var s in t.Works(Profile.Tuning)) { Point(v, s); Space(v, 5); } Space(v, 11); v.AddChild(new Hairline(Ui.Line)); Space(v, 14); Head(v, "What to do"); foreach (var s in t.Hand) { Point(v, Game.Keys.Map.InWords(s)); Space(v, 5); }
        Space(v, 11); v.AddChild(new Hairline(Ui.Line)); Space(v, 14); Head(v, "What the marks mean"); for (int n = 0; n < t.Marks.Length; n++) { var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; line.AddThemeConstantOverride("separation", 12); line.AddChild(new GroundMark(i, n)); var says = Ui.Label(t.Marks[n], 18, new("c9d2d9")); says.SizeFlagsVertical = SizeFlags.ShrinkCenter; line.AddChild(says); v.AddChild(line); Space(v, 4); }
        // Which fights have one is looked up, so this stays true when a fight changes.
        var all = Campaign.All.Concat(Challenges.All).ToList(); var met = all.Where(t.Has).Select(s => s.Title).ToList(); if (met.Count > 0) { Space(v, 9); v.AddChild(new Hairline(Ui.Line)); Space(v, 14); Head(v, "Where you meet it"); var l = Ui.Label(met.Count > 5 ? $"In {met.Count} of {all.Count} fights, {MenuText.List(met.Take(3).ToList())} among them." : MenuText.List(met) + ".", 18, new("c9d2d9"), true); l.AddThemeConstantOverride("line_spacing", 0); v.AddChild(l); }
        _under.Text = $"{MapPicture.Army(t.Fight.Squads.Where(q => q.Team == 0))} against {MapPicture.Army(t.Fight.Squads.Where(q => q.Team == 1))}"; _cover.QueueRedraw();
    }
    public override void Side(int by) => Choose(Math.Clamp(_pick + by, 0, GroundGuide.All.Length - 1));
    public override void Enter() { var s = Now.Fight; Leave(() => GuideFight.Begin(s)); }

    /// <summary>A sign for each, drawn in the colours they have in a fight.</summary>
    static void Sign(Control c, int which, Rect2 r, float light)
    {
        Color L(Color q, float a = 1) => new(q.R * light, q.G * light, q.B * light, a); c.DrawRect(r, new("0a0e12")); c.DrawRect(r, new(1, 1, 1, .1f), false); var m = r.GetCenter(); Color us = Ui.Mine, them = Ui.Theirs;
        switch (which)
        {
            case 0: c.DrawRect(new(r.Position.X + 8, r.Position.Y + 14, 16, r.Size.Y - 28), L(Ui.Bad, .35f)); c.DrawRect(new(r.Position.X + 8, r.Position.Y + 14, 16, r.Size.Y - 28), L(Ui.Bad), false, 2); for (int i = 0; i < 3; i++) { float y = m.Y - 26 + i * 26, x = m.X + 34 - (i == 1 ? 20 : 0); c.DrawLine(new(x - 6, y), new(x - 26, y), L(them, .6f), 2, true); c.DrawPolyline([new(x - 21, y - 5), new(x - 27, y), new(x - 21, y + 5)], L(them, .9f), 2, true); c.DrawCircle(new(x + 3, y), 5, L(them), true, -1, true); } break;
            case 1: c.DrawCircle(m, 38, L(Ui.Good, .16f), true, -1, true); c.DrawArc(m, 38, 0, MathF.Tau, 48, L(Ui.Good), 2.5f, true); c.DrawArc(m, 45, -MathF.PI / 2, MathF.PI * .75f, 40, L(Colors.White, .7f), 2, true); foreach (var o in new[] { new Vector2(-13, -9), new(9, -15), new(-4, 12), new(17, 9) }) c.DrawCircle(m + o, 5, L(us), true, -1, true); break;
            case 2: { c.DrawRect(new(m.X - 6, r.Position.Y + 30, 12, r.Size.Y - 44), L(new("6d7a85"))); c.DrawRect(new(m.X - 6, r.Position.Y + 30, 12, 3), L(new("a9b6bf"))); Vector2 a = new(m.X - 38, m.Y + 26), b = new(m.X + 38, m.Y + 26); c.DrawCircle(a, 6, L(us), true, -1, true); c.DrawCircle(b, 6, L(them), true, -1, true); var way = new Vector2[15]; for (int i = 0; i < 15; i++) { float t = .1f + .8f * i / 14f; way[i] = a.Lerp(b, t) + new Vector2(0, -78 * 4 * t * (1 - t) * .82f); } for (int i = 0; i < 14; i += 2) c.DrawLine(way[i], way[i + 1], L(new("ffd79a")), 2.5f, true); break; }
            default: for (int i = 12; i > 0; i--) c.DrawCircle(m - new Vector2(16, 0), 16 + i * 2.6f, L(new("5d7f9c"), .055f), true, -1, true); c.DrawCircle(m - new Vector2(16, 0), 6, L(us), true, -1, true); c.DrawArc(m - new Vector2(16, 0), 42, 0, MathF.Tau, 48, L(new("8fb0c9"), .5f), 1.5f, true); foreach (var o in new[] { new Vector2(38, -26), new(42, 4), new(36, 32) }) c.DrawArc(m + o, 5, 0, MathF.Tau, 16, L(them, .45f), 1.5f, true); break;
        }
    }
}

/// <summary>One mark as it looks on the ground, small, for the list that says what they mean.</summary>
public partial class GroundMark : Control
{
    readonly int _table, _mark; public GroundMark(int table, int mark) { (_table, _mark) = (table, mark); CustomMinimumSize = new(34, 28); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double d) { if (_table == 0 && _mark == 1) QueueRedraw(); }
    public override void _Draw()
    {
        var m = Size / 2; float beat = Options.Beat(.004f);
        switch (_table, _mark)
        {
            case (0, _): { var r = new Rect2(m.X - 6, m.Y - 13, 12, 26); DrawRect(r, Ui.Bad with { A = _mark == 0 ? .2f : .2f + .3f * beat }); DrawRect(r, Ui.Bad with { A = _mark == 0 ? .8f : .6f + .4f * beat }, false, 2); break; }
            case (1, 2): for (int i = 0; i < 10; i++) DrawArc(m, 11, i * MathF.Tau / 10, (i + .55f) * MathF.Tau / 10, 6, Colors.White with { A = .8f }, 2, true); break;
            case (1, _): { var c = _mark == 0 ? Ui.Good : Ui.Accent; DrawCircle(m, 11, c with { A = .16f }, true, -1, true); DrawArc(m, 11, 0, MathF.Tau, 32, c, 2.5f, true); break; }
            case (2, 0): DrawArc(m, 11, 0, MathF.Tau, 32, Ui.MinePale with { A = .85f }, 2, true); break;
            case (2, _): DrawCircle(m, 11, Ui.Alarm with { A = .3f }, true, -1, true); DrawCircle(m, 6, Ui.Alarm with { A = .55f }, true, -1, true); DrawArc(m, 11, 0, MathF.Tau, 32, Ui.Alarm, 2, true); break;
            default: { var r = new Rect2(m.X - 13, m.Y - 11, 26, 22); DrawRect(r, new("5c6a37")); if (_mark == 1) DrawRect(r, new(.1f, .14f, .19f, .72f)); DrawRect(r, new(1, 1, 1, .18f), false); break; }
        }
    }
}

/// <summary>One of the guide's small tables, fought by the player. It leaves no mark on the campaign, and leaving it goes back to the guide.</summary>
public partial class GuideFight : BattleScreen
{
    public GuideFight(Scenario s) : base(s) { }
    public static bool Is(Scenario s) => s.Id.StartsWith("guide-");
    public static void Begin(Scenario s) { var ours = s.Given; for (int i = 0; i < 4; i++) Profile.SetSlot(s, i, ours.ElementAtOrDefault(i)); Main.I.Fight(s); }
    public static Control Back() { Callable.From(() => GuideScreen.Open("Ground")).CallDeferred(); return new MenuScreen(); }
    protected override void End() { base.End(); Profile.I.Won.Remove(Sc.Id); Profile.I.LostTo.Remove(Sc.Id); Profile.I.Best.Remove(Sc.Id); Profile.Save(); }
}
