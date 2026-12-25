using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2; using Shape = Macrocraft.Game.Effects.Shape;
namespace Macrocraft.Game;

// Gunners who watch and learn. Their eyes follow you, their lids sink a little each time you turn back, and shut when they stop believing you.
// While they are awake, a red line on the ground shows how far they reach. It goes when their eyes shut.
public partial class Overlay
{
    sealed class Eye { public float Open = 1, Aim = 1, Jolt = 9; public Vector2 Look; }
    readonly Dictionary<int, Eye> _eyes = new(); readonly Vector2[] _lid = new Vector2[34], _ball = new Vector2[22], _edge = new Vector2[17]; ulong _eyeTick;
    static readonly Color Rim = new("140d0b"), White = new("fff1d6"), Skin = new("8f3a1c"), Iris = new("ff7a2e"), Awake = new("ffe27a");

    /// <param name="p">Just above the unit's head, where its health is shown.</param>
    /// <param name="near">Where the nearest of the player's soldiers is on the screen, or null.</param>
    void DrawEye(Vector2 p, in UnitFrame u, Vector2? near)
    {
        if (!_eyes.TryGetValue(u.Id, out var e)) { if (_eyes.Count > 200) _eyes.Clear(); _eyes[u.Id] = e = new() { Open = u.Belief, Aim = u.Belief }; } float dt = (float)Math.Min(.1, GetProcessDeltaTime()); e.Jolt += dt;
        if (MathF.Abs(e.Aim - u.Belief) > .01f) { e.Aim = u.Belief; e.Jolt = 0; } e.Open = Mathf.MoveToward(e.Open, e.Aim, dt * 5);
        var at = p + new Vector2(0, -15); float s = 1 + .45f * MathF.Exp(-e.Jolt * 7), a = 15 * s, up = 10.5f * s, down = 7.5f * s, open = e.Open; const int n = 16;
        e.Look = e.Look.Lerp(near is { } q ? (q - at).LimitLength(1) : Vector2.Zero, 1 - MathF.Exp(-dt * 12));
        if (!this.Near(p)) return;
        // The upper lid comes down to meet the lower one.
        float Top(float x) => at.Y + Mathf.Lerp(down * .82f, -up, open) * (1 - x * x); float Low(float x) => at.Y + down * (1 - x * x);
        void Almond(float grow, Color c, bool lid) { for (int i = 0; i <= n; i++) { float x = i / (n / 2f) - 1; _lid[i] = new(at.X + x * (a + grow), (lid ? at.Y - up * (1 - x * x) : Top(x)) - grow); _lid[n * 2 + 1 - i] = new(at.X + x * (a + grow), Low(x) + grow); } DrawColoredPolygon(_lid, c); }
        if (open < .05f) { Shut(6.4f, White); Shut(2.9f, Rim); return; }
        Almond(2.6f, Rim with { A = .92f }, true); Almond(0, Skin, true); Almond(0, White, false); var pupil = at + e.Look * new Vector2(a * .42f, down * .4f);
        void Ball(float r, Color c) { bool any = false; for (int i = 0; i < _ball.Length; i++) { var v = Vector2.FromAngle(i * MathF.Tau / _ball.Length) * r + pupil; float x = Math.Clamp((v.X - at.X) / a, -1, 1), hi = Top(x), lo = Low(x); if (v.Y > hi && v.Y < lo) any = true; _ball[i] = new(v.X, Math.Clamp(v.Y, MathF.Min(hi, lo - .05f) - i % 2 * .02f, lo)); } if (any && Geometry2D.TriangulatePolygon(_ball).Length > 0) DrawColoredPolygon(_ball, c); }
        Ball(6.2f * s, Iris); Ball(3.1f * s, Rim); for (int i = 0; i <= n; i++) { float x = i / (n / 2f) - 1; _edge[i] = new(at.X + x * a, Top(x)); } DrawPolyline(_edge, Rim, 2.4f, true);

        // Shut: one line that hangs down, with lashes. First wide and light, then thin and dark, so it reads on snow and on dirt.
        void Shut(float wide, Color c)
        {
            for (int i = 0; i <= n; i++) { float x = i / (n / 2f) - 1; _edge[i] = new(at.X + x * a, Low(x) - 3); } DrawPolyline(_edge, c, wide, true);
            for (int k = -2; k <= 2; k++) { float x = k * .42f; var foot = new Vector2(at.X + x * a, Low(x) - 3); var way = new Vector2(x * 1.1f, 1).Normalized(); DrawLine(foot, foot + way * (7 * s + (wide > 4 ? 1.7f : 0)), c, wide, true); }
        }
    }

    /// <summary>Where the nearest soldier of the player is, on the screen.</summary>
    Vector2? NearestOfUs(V2 to) { float best = float.MaxValue; int who = 0; foreach (var u in _b.Now.Units) if (u.Team == 0 && u.Kind.IsSoldier()) { float d = V2.DistanceSquared(u.Pos, to); if (d < best) { best = d; who = u.Id; } } return who != 0 && _b.View.At(who) is { } at ? _b.View.Cam.UnprojectPosition(at) : null; }
}

public partial class BattleView
{
    readonly Dictionary<int, float> _reach = new(); int _doubt; bool _dozed;

    /// <summary>The edge of what watchers can reach, as one dashed line round all of them. Only those who are awake count.</summary>
    void DrawReach(Frame b, float real)
    {
        bool any = false; for (int i = 0; i < b.Units.Length; i++) { ref var u = ref b.Units[i]; if (!u.Watches || u.Team == 0 || !_views.TryGetValue(u.Id, out var v) || !v.M.Root.Visible) continue; any = true; _reach[u.Id] = Mathf.MoveToward(_reach.GetValueOrDefault(u.Id), u.WornOut > 0 ? 0 : 1, real * 4); } if (!any) return;
        const float step = 1.25f, dash = .42f; bool light = Look.Light; var red = new Color(light ? "a01400" : "ff3b1f");
        for (int i = 0; i < b.Units.Length; i++)
        {
            ref var u = ref b.Units[i]; if (!u.Watches || u.Team == 0 || !_reach.TryGetValue(u.Id, out float on) || on <= .02f) continue; float r = Profile.Tuning[u.Kind].Range + u.Radius; int n = (int)(MathF.Tau * r / step);
            for (int k = 0; k < n; k++)
            {
                float t = k * MathF.Tau / n; var way = new V2(MathF.Cos(t), MathF.Sin(t)); var p = u.Pos + way * r; if (p.X < .5f || p.Y < .5f || p.X > _w - .5f || p.Y > _h - .5f) continue;
                bool inside = false; for (int j = 0; j < b.Units.Length && !inside; j++) { ref var o = ref b.Units[j]; inside = j != i && o.Watches && o.Team != 0 && _reach.GetValueOrDefault(o.Id) > .5f && V2.Distance(o.Pos, p) < r - .02f; } if (inside) continue;
                _fx.MarkDash(W(p, .045f), new Vector3(-way.Y, 0, way.X) * dash, red with { A = on * (light ? .8f + .2f * Options.Beat(.004f) : .56f + .34f * Options.Beat(.004f)) }, .085f);
            }
        }
    }

    /// <summary>A low note for every step their belief sinks, and a snap when they are wide awake again. Called once for every recorded frame.</summary>
    void HearEyes(Frame f, bool sound)
    {
        int all = 0, dozing = 0; float sum = 0; V2 mid = default; foreach (var u in f.Units) if (u.Watches && u.Team == 1) { all++; sum += u.Belief; mid += u.Pos; if (u.WornOut > 0) dozing++; }
        if (all == 0) { _doubt = 0; _dozed = false; return; } int now = (int)MathF.Round((1 - sum / all) * 3); bool doze = dozing * 2 >= all;
        if (sound && now > _doubt && !doze) Say("doubt", mid / all, .55f, now == 1 ? 1.12f : 1); if (sound && _dozed && dozing == 0) Say("wake", mid / all, .7f); if (doze) _dozed = true; else if (dozing == 0) _dozed = false; _doubt = now;
    }
}

public partial class Effects
{
    /// <summary>One dash of a painted line.</summary>
    /// <param name="half">From its middle to its end.</param>
    public void MarkDash(Vector3 at, Vector3 half, Color c, float wide) => Put(_mark, ref _m, MarkCap, half, Vector3.Up.Cross(half.Normalized()) * wide, Vector3.Up, at, c, (float)Shape.Dash, 0, 0, 1);
}
