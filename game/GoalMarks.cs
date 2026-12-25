using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>Marks on the ground for fights about more than killing: the ring to hold and where it goes next, where the walkers are heading, the gate to keep shut, what has to burn and what has to stand.</summary>
public partial class GoalMarks : Control
{
    readonly BattleScreen _b; readonly List<(int Team, V2[] Route)> _routes; readonly bool _burn;
    public GoalMarks(BattleScreen b) { _b = b; _routes = b.Sc.Routes.ToList(); _burn = b.Sc.Squads.Any(q => q.Target); MouseFilter = MouseFilterEnum.Ignore; this.Full(); }
    static Color Tint(int team) => team == 0 ? Ui.Good : Ui.Bad;
    static float Beat => .5f + .5f * MathF.Sin(Time.GetTicksMsec() * .004f);
    static Font Font => Ui.Theme.DefaultFont ?? ThemeDB.FallbackFont;
    public override void _Process(double d) { if (_b.Sc.HasObjective || _b.World.Protect != 0) QueueRedraw(); }

    /// <summary>How many of the player's units stand in the ring, and how many have to. Read from the moment on screen, so replays show it too.</summary>
    static (int On, int Need, bool Held) InRing(BattleScreen b)
    {
        var at = b.Sc.SpotAt(b.Now.Tick * World.Dt); int all = 0, on = 0; foreach (var u in b.Now.Units) if (u.Team == 0 && u.Kind.IsSoldier()) { all++; if (V2.Distance(u.Pos, at) <= b.Sc.SpotSize) on++; } int need = b.Sc.NeededInRing(all); return (on, need, all > 0 && on >= need);
    }

    public override void _Draw()
    {
        if (_b.Sc.Holds) Hold();
        if (_b.Sc.Gate is { } gate) Ring(gate, _b.Sc.GateSize, Ui.Bad, .16f, 3);
        foreach (var (team, way) in _routes)
        {
            if (team == 0) { var left = Ahead(_b, way); for (int i = 1; i < left.Count; i++) Line(left[i - 1], left[i], Tint(0)); }
            Ring(way[^1], World.ExitSize, Tint(team), .16f, 3);
        }
        foreach (var u in _b.Now.Units)
        {
            if (_burn && u.Team == 1 && u.Kind == UnitKind.Depot) Ring(u.Pos, u.Radius + .7f + .25f * Beat, Ui.Bad, 0, 3);
            if (u.Id == _b.World.Protect) Ring(u.Pos, u.Radius + .6f, Ui.Good, 0, 2);
            // A marker over the porter, so it can be found in a crowd.
            if (_b.Sc.BringHome > 0 && u.Team == 0 && u.Kind == UnitKind.Worker && Spot(u.Pos, 2.1f) is { } p) { p.Y -= 4 * Beat; DrawColoredPolygon([p + new Vector2(-10, -13), p + new Vector2(10, -13), p + new Vector2(0, 2)], Ui.Good); DrawPolyline([p + new Vector2(-10, -13), p + new Vector2(10, -13), p + new Vector2(0, 2), p + new Vector2(-10, -13)], new(0, 0, 0, .7f), 1.5f, true); }
        }
    }

    void Hold()
    {
        float t = _b.Now.Tick * World.Dt; var at = _b.Sc.SpotAt(t); var (on, need, held) = InRing(_b); var c = held ? Ui.Good : Ui.Accent; float size = _b.Sc.SpotSize; Ring(at, size, c, .13f, 4);
        if (_b.Sc.SpotMovesIn(t) is { } secs)
        {
            // Where it goes next shows all the time, and calls out once it is about to move.
            bool soon = secs < 6; var next = _b.Sc.SpotAfter(t); Ring(next, size, Colors.White with { A = soon ? .35f + .5f * Beat : .3f }, 0, soon ? 3 : 1.5f, true); Arc(at, size + .55f, secs / _b.Sc.SpotEvery, Colors.White with { A = .85f }, 5);
            Say(next - new V2(0, size), "Next", Colors.White with { A = soon ? 1 : .6f }); if (soon && Spot(at) is { } a && Spot(next) is { } b) DrawDashedLine(a, b, Colors.White with { A = .3f + .4f * Beat }, 2, 12);
        }
        Say(at - new V2(0, size + .7f), held ? $"{on} in the ring" : $"{on} in the ring, {need} needed", c);
    }
    void Say(V2 at, string s, Color c)
    {
        if (Spot(at) is not { } p) return; var z = Font.GetStringSize(s, HorizontalAlignment.Left, -1, 18); var box = new Rect2(p.X - z.X / 2 - 8, p.Y - 26, z.X + 16, 26); DrawRect(box, new(.04f, .05f, .06f, .7f)); DrawString(Font, new(p.X - z.X / 2, p.Y - 7), s, HorizontalAlignment.Left, -1, 18, c);
    }

    /// <summary>What is left of the porter's way, starting where it stands.</summary>
    static List<V2> Ahead(BattleScreen b, V2[] way)
    {
        var u = b.Now.Units.FirstOrDefault(x => x.Team == 0 && x.Kind == UnitKind.Worker); if (u.Id == 0) return [];
        // The leg it is on is the one it stands closest to.
        int at = 0; float best = 1e9f; for (int i = 0; i < way.Length; i++) { var a = i == 0 ? b.Sc.Squads.First(q => q.Team == 0 && q.March == way) is var q ? new V2(q.X, q.Y) : way[0] : way[i - 1]; float d = Off(u.Pos, a, way[i]); if (d < best - .01f) { best = d; at = i; } }
        var r = new List<V2> { u.Pos }; for (int i = at; i < way.Length; i++) r.Add(way[i]); return r;
    }
    static float Off(V2 p, V2 a, V2 b) { var d = b - a; float l = d.LengthSquared(), t = l < 1e-4f ? 0 : Math.Clamp(V2.Dot(p - a, d) / l, 0, 1); return V2.Distance(p, a + d * t); }

    Vector2? Spot(V2 p, float y = 0) { var at = new Vector3(p.X, y, p.Y); return _b.View.Cam.IsPositionBehind(at) ? null : _b.View.Cam.UnprojectPosition(at); }
    void Ring(V2 at, float r, Color c, float fill, float wide, bool dashed = false)
    {
        var pts = new Vector2[49]; for (int i = 0; i < 49; i++) { float a = i * MathF.Tau / 48; if (Spot(at + new V2(MathF.Cos(a), MathF.Sin(a)) * r) is not { } p) return; pts[i] = p; }
        if (fill > 0) DrawColoredPolygon(pts[..48], c with { A = fill * (.7f + .3f * Beat) }); if (dashed) for (int i = 0; i < 48; i += 2) DrawLine(pts[i], pts[i + 1], c, wide, true); else DrawPolyline(pts, c with { A = .9f }, wide, true);
    }
    void Arc(V2 at, float r, float share, Color c, float wide)
    {
        int n = Math.Max(2, (int)(48 * share) + 1); var pts = new Vector2[n]; for (int i = 0; i < n; i++) { float a = -MathF.PI / 2 + MathF.Tau * share * i / (n - 1); if (Spot(at + new V2(MathF.Cos(a), MathF.Sin(a)) * r) is not { } p) return; pts[i] = p; } DrawPolyline(pts, c, wide, true);
    }
    void Line(V2 a, V2 b, Color c) { if (Spot(a) is { } p && Spot(b) is { } q) DrawDashedLine(p, q, c with { A = .55f }, 2.5f, 12); }

    /// <summary>The same on the small map.</summary>
    public static void OnMap(CanvasItem m, BattleScreen b, Func<V2, Vector2> at, float scale)
    {
        void Circle(V2 p, float r, Color c, float wide = 2) => m.DrawArc(at(p), Math.Max(5, r * scale), 0, MathF.Tau, 28, c, wide, true); float t = b.Now.Tick * World.Dt;
        if (b.Sc.Holds) { var c = InRing(b).Held ? Ui.Good : Ui.Accent; var p = b.Sc.SpotAt(t); m.DrawCircle(at(p), Math.Max(5, b.Sc.SpotSize * scale), c with { A = .25f }); Circle(p, b.Sc.SpotSize, c); if (b.Sc.SpotMovesIn(t) is { } secs) Circle(b.Sc.SpotAfter(t), b.Sc.SpotSize, Colors.White with { A = secs < 6 ? .3f + .6f * Beat : .3f }, 1); }
        if (b.Sc.Gate is { } gate) Circle(gate, b.Sc.GateSize, Ui.Bad);
        foreach (var (team, way) in b.Sc.Routes) { if (team == 0) { var left = Ahead(b, way); for (int i = 1; i < left.Count; i++) m.DrawDashedLine(at(left[i - 1]), at(left[i]), Tint(0) with { A = .6f }, 1.5f, 5); } Circle(way[^1], World.ExitSize, Tint(team)); }
        if (b.Sc.Squads.Any(q => q.Target)) foreach (var u in b.Now.Units) if (u.Team == 1 && u.Kind == UnitKind.Depot) m.DrawArc(at(u.Pos), 8 + 2 * Beat, 0, MathF.Tau, 28, Ui.Bad, 2, true);
    }
}

/// <summary>The one line that says what the fight is about, under the balance of strength. A ring to hold also shows how far along it is.</summary>
public partial class GoalBar : Drawn
{
    public GoalBar(BattleScreen b) : base(b) { SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); OffsetTop = 52; OffsetBottom = 112; MouseFilter = MouseFilterEnum.Ignore; Theme = Ui.Theme; }
    public override void _Draw()
    {
        if (B.Replaying) return; string s = B.World.GoalText(); if (s == "") return; bool warn = B.World.GoalAtRisk && B.Started; float w = Font.GetStringSize(s, HorizontalAlignment.Left, -1, 20).X, x = Size.X / 2 - w / 2, y = B.Waves.Any ? 23 : 0; /* The count of waves comes first. */ Back(new(x - 18, y, w + 36, 36)); Text(new(x, y + 25), s, 20, warn ? Ui.Accent : Ui.Text);
        if (B.Sc.Holds) { float share = Math.Clamp(B.World.HeldSeconds / B.Sc.HoldFor, 0, 1); DrawRect(new(x - 17, y + 32, (w + 34) * share, 3), B.World.Held ? Ui.Good : Ui.Dim); }
    }
}
