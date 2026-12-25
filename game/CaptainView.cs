using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2; using Shape = Macrocraft.Game.Effects.Shape;
namespace Macrocraft.Game;

// Captains: who he is, which flag he carries, and the three things that follow when he lifts his horn.
public partial class BattleView
{
    sealed class Command { public Flag Shows; public Banner Flag = null!; public MeshInstance3D Horn = null!; public float Lift; }
    readonly List<(Banner B, Vector3 At, float T)> _lost = new();
    /// <summary>The colour of a chance to strike, and of nothing else.</summary>
    static readonly Color Chance = new("ffe27a");

    /// <summary>Bends a soldier into a charge, or slumps him after one, on top of his usual pose.</summary>
    static void PoseHeart(UnitView v, in UnitFrame f, bool moving, float dt)
    {
        v.Rush = Mathf.MoveToward(v.Rush, f.Charging > 0 ? 1 : 0, dt * 9); v.Tired = Mathf.MoveToward(v.Tired, f.WornOut > 0 ? 1 : 0, dt * (f.WornOut > 0 ? 3.5f : 6)); var body = v.M.Body; var arm = v.M.Arm; float size = v.Lead != null ? Models.CaptainSize : 1;
        if (v.Rush > 0) { body.Rotation = body.Rotation with { Z = -.34f * v.Rush }; if (v.Kick <= 0 && f.Phase != Phase.Windup) arm.Rotation = arm.Rotation with { Z = arm.Rotation.Z + (.75f + .12f * MathF.Sin(v.Walk * 2)) * v.Rush }; }
        if (v.Tired > 0)
        {
            // Bent double, weapon on the ground, shoulders heaving.
            float breath = MathF.Sin(v.Lung += dt * 7.5f), q = v.Tired * v.Tired * (3 - 2 * v.Tired); body.Rotation = body.Rotation with { Z = body.Rotation.Z - (.42f + .06f * breath) * q }; body.Position += new Vector3(0, -.05f * q, 0); arm.Rotation = arm.Rotation with { Z = arm.Rotation.Z - .62f * q }; body.Scale = Vector3.One * size * new Vector3(1 + .05f * breath * q, 1 - (.08f - .045f * breath) * q, 1 + .05f * breath * q);
        }
        else body.Scale = Vector3.One * size;
    }

    void DrawCaptains(Frame b, float dt)
    {
        float now = Time.GetTicksMsec() * .001f; _flags.Clear();
        for (int i = 0; i < b.Units.Length; i++)
        {
            ref var u = ref b.Units[i]; if (!_views.TryGetValue(u.Id, out var v)) continue; bool seen = v.M.Root.Visible; var at = v.At; bool mine = u.Team == 0;
            if (u.Captain)
            {
                var c = v.Lead ??= Promote(v, u); c.Flag.Visible = seen; c.Lift = Mathf.MoveToward(c.Lift, u.Horn > 0 ? 1 : 0, dt * (u.Horn > 0 ? 7 : 2.2f)); Models.Blow(c.Horn, u.Kind, c.Lift * c.Lift * (3 - 2 * c.Lift)); if (c.Lift > 0) v.M.Body.Rotation = v.M.Body.Rotation with { Z = v.M.Body.Rotation.Z + .26f * c.Lift };
                if (c.Shows != u.Flag) Change(v, c, u); c.Flag.Turn = u.Turning; c.Flag.Step(at, dt, u.Horn, u.Charging > 0, u.WornOut > 0 && u.Turning <= 0); if (!seen) continue; _flags.Add((c.Flag, u.Id));
                // A second, brass ring round his base: he is the one to kill.
                _fx.Flat(Shape.Ring, at + new Vector3(0, .028f, 0), u.Radius * 1.7f, new("e8b95a"), .13f, .25f, 1.15f);
                if (u.Horn > 0) Warn(at, u, mine, now);
            }
            else if (v.Lead != null) { Lower(v); }
            if (!seen) continue;
            if (u.Charging > 0) Trail(v, u, mine);
            else if (u.WornOut > 0)
            {
                // The moment to strike, running out like a clock.
                _fx.Flat(Shape.Clock, at + new Vector3(0, .04f, 0), u.Radius * 1.75f, Chance with { A = .95f }, MathF.Min(1, u.WornOut / MathF.Max(.1f, v.WornFor)), .17f, 1.35f);
                if ((v.Gasp -= dt) < 0) { v.Gasp = _fx.R(.38f, .62f); var fwd = new Vector3(MathF.Cos(v.Yaw), 0, MathF.Sin(v.Yaw)); _fx.Smoke(at + fwd * .42f + new Vector3(0, .82f, 0), fwd * .9f + new Vector3(0, .5f, 0), new(.96f, .97f, 1, .55f), .07f, .34f, .5f); }
            }
        }
        Arrange(dt); for (int i = _lost.Count - 1; i >= 0; i--) { var (f, at, t) = _lost[i]; t += dt; if (t > 5.6f) { f.QueueFree(); _lost.RemoveAt(i); continue; } f.Down = MathF.Min(1, t / .55f); f.Step(at - new Vector3(0, MathF.Max(0, t - 5) * .9f, 0), dt, 0, false, false); _lost[i] = (f, at, t); }
    }

    /// <summary>Where a captain's flag is on screen, or null while it isn't on show.</summary>
    public Rect2? FlagAt(int captain)
    {
        foreach (var (f, id) in _flags) if (id == captain)
        {
            var mid = f.Rest + f.Way * f.Lift; var p = Cam.UnprojectPosition(mid); float k = p.DistanceTo(Cam.UnprojectPosition(mid + Cam.GlobalBasis.X)); var half = f.Half * k; var r = new Rect2(p - half, half * 2); if (!f.Horn || f.Away) return r;
            // His animal in the air counts too where it hangs level with the flag, as it does near the top of the screen.
            var g = Cam.UnprojectPosition(f.Ghost + f.Nudge); float w = f.Wide * f.Size * k * .6f; return MathF.Abs(g.Y - p.Y) > half.Y + w * .7f ? r : new(MathF.Min(r.Position.X, g.X - w), r.Position.Y, MathF.Max(r.End.X, g.X + w) - MathF.Min(r.Position.X, g.X - w), r.Size.Y);
        }
        return null;
    }

    readonly List<(Banner B, int Captain)> _flags = new(); readonly List<(Vector2 At, Vector2 Half)> _hung = new();
    /// <summary>Where the captains' flags hang, in pixels from the middle of the screen, downward. The small flags of the squads keep clear of them.</summary>
    public void Hung(List<Rect2> into) { foreach (var (at, half) in _hung) into.Add(new(at.X - half.X, -at.Y - half.Y, half.X * 2, half.Y * 2)); }
    /// <summary>
    /// Keeps the flags readable and out of the way: none leaves the top of the screen, none covers another, and the cloth lets show whoever stands behind it.
    /// They slide along their poles, so they stay where their captains are.
    /// </summary>
    void Arrange(float dt)
    {
        _hung.Clear(); if (_flags.Count == 0) return; var cam = Cam.GlobalTransform; var view = GetViewport().GetVisibleRect().Size; float lens = view.Y / 2 / MathF.Tan(Mathf.DegToRad(Cam.Fov / 2)), ease = 1 - MathF.Exp(-dt * 7);
        // Pixels from the middle of the screen, upward, and the size of one unit there.
        (Vector2 P, float K) Px(Vector3 p) { p -= cam.Origin; float k = lens / MathF.Max(1, -p.Dot(cam.Basis.Z)); return (new(p.Dot(cam.Basis.X) * k, p.Dot(cam.Basis.Y) * k), k); }
        // The lowest first. Whoever would cover one that is already up goes above it, and stays the upper one until he is clearly the lower.
        float Order(Banner f) { var (p, k) = Px(f.Rest); return p.Y + f.Lift * .35f * k; }
        _flags.Sort((a, b) => Order(a.B).CompareTo(Order(b.B)));
        foreach (var (f, id) in _flags)
        {
            var (at, k) = Px(f.Rest); float step = MathF.Max(1, Px(f.Rest + f.Way).P.Y - at.Y), top = view.Y / 2 - 48; var half = f.Half * k; float cap = MathF.Min(2.6f, (top - half.Y - at.Y) / step);
            // How far it has to slide, up or down, to be clear of all the others.
            float Clear(float slide, int way)
            {
                for (int pass = 0; pass < 4; pass++)
                {
                    bool moved = false;
                    foreach (var (p, h) in _hung) { float y = at.Y + slide * step; if (MathF.Abs(at.X - p.X) >= half.X + h.X - 4 || y - half.Y >= p.Y + h.Y + 4 || y + half.Y <= p.Y - h.Y - 4) continue; slide = (p.Y + way * (h.Y + half.Y + 5) - at.Y) / step; moved = true; }
                    if (!moved) break;
                }
                return slide;
            }
            float want = Clear(MathF.Min(0, cap), 1); if (want > cap) { float low = Clear(MathF.Min(0, cap), -1); want = MathF.Max(-f.Room, low >= -f.Room ? low : cap); } // No room above: below, if there is any.
            f.Lift = f.Hung ? Mathf.Lerp(f.Lift, want, ease) : want; f.Hung = true; _hung.Add((new(at.X, at.Y + want * step), half));
            // Somebody behind the cloth: a point at chest height that falls inside it.
            var now = new Rect2(new Vector2(at.X, at.Y + f.Lift * step) - half - new Vector2(7, 7), half * 2 + new Vector2(14, 14)); bool hides = false; if (!f.Horn) foreach (var v in _views.Values) if (v.M.Root.Visible && v.F.Id != id && now.HasPoint(Px(v.At + new Vector3(0, .65f, 0)).P)) { hides = true; break; }
            f.Thin = Mathf.Lerp(f.Thin, hides ? 1 : 0, 1 - MathF.Exp(-dt * (hides ? 8 : 4)));
            var him = Px(f.Position + new Vector3(0, .65f, 0)).P; f.Away = MathF.Abs(him.X) > view.X / 2 || him.Y > view.Y / 2 || him.Y < 160 - view.Y / 2; f.Size = MathF.Min(1, view.Y * .185f / (f.Wide * k));
            if (f.Horn) { var (g, gk) = Px(f.Ghost); var most = new Vector2(MathF.Max(0, view.X / 2 - 80), MathF.Max(0, view.Y / 2 - 100)); var stay = g.Clamp(new(-most.X, MathF.Min(0, 210 - view.Y / 2)), most); /* Not under the panels. The small picture on the result has no room for that. */ f.Nudge = (cam.Basis.X * (stay.X - g.X) + cam.Basis.Y * (stay.Y - g.Y)) / gk; }
        }
    }

    Command Promote(UnitView v, in UnitFrame u) { var c = new Command { Horn = Models.Promote(v.M, u.Kind, u.Team, u.Flag), Flag = new Banner(u.Flag, u.Team), Shows = u.Flag }; AddChild(c.Flag); v.Crowned = true; return c; }
    /// <summary>The other flag, and the helmet that goes with it. Halfway through the change both are down by his side, so nothing jumps.</summary>
    void Change(UnitView v, Command c, in UnitFrame u)
    {
        bool shown = c.Flag.Visible; c.Flag.QueueFree(); AddChild(c.Flag = new Banner(u.Flag, u.Team) { Visible = shown }); c.Shows = u.Flag; Models.Crest(v.M, u.Kind, u.Team, u.Flag); if (!shown) return;
        for (int i = 0; i < 6; i++) { float a = i * MathF.Tau / 6; var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); _fx.Smoke(v.At + new Vector3(.7f, .1f, 0) + d * .3f, d * _fx.R(.6f, 1.4f) + new Vector3(0, _fx.R(.3f, .8f), 0), Dust with { A = .4f }, .18f, _fx.R(.5f, .8f), _fx.R(.4f, .6f)); }
    }
    /// <summary>The cloth coming down, and the other one snapping open. Heard like a horn: from beyond the edge of the screen as well.</summary>
    void PlayFlag(in Ev e, bool sound)
    {
        bool seen = _views.TryGetValue(e.Unit, out var v) && v.M.Root.Visible, near = OnScreen(e.A, out float pan); if (!seen) return; bool up = e.Kind == EvKind.FlagUp;
        if (sound) Sfx.Play(up ? "flagup" : "flagdip", (up ? .7f : .5f) * (near ? 1 : .7f), 1, pan); if (up) { var c = v!.F.Team == 0 ? Calm : Alarm; _fx.Ring(W(e.A, .06f), c with { A = .7f }, .6f, 3.6f, .35f, .06f, 1.4f); }
    }
    /// <summary>He is dead, or no longer leads: his flag goes over.</summary>
    void Lower(UnitView v) { if (v.Lead is not { } c) return; v.Lead = null; c.Horn.Visible = false; if (c.Flag.Visible) _lost.Add((c.Flag, v.At, 0)); else c.Flag.QueueFree(); }

    /// <summary>The horn is up: half a second that nobody may miss.</summary>
    void Warn(Vector3 at, in UnitFrame u, bool mine, float now)
    {
        var c = mine ? Calm : Alarm; float t = u.Horn, r = Mathf.Lerp(5.2f, .9f, t * t * (3 - 2 * t)); _fx.Flat(Shape.Ring, at + new Vector3(0, .05f, 0), r, c with { A = .35f + .65f * t }, .05f + .1f * t, .5f, 1.6f); _fx.Flat(Shape.Glow, at + new Vector3(0, .045f, 0), 2.4f, c with { A = .3f + .5f * t }, 0, .8f, 1);
        var bell = at + new Vector3(MathF.Cos(u.Facing) * .75f, 1.75f, MathF.Sin(u.Facing) * .75f); _fx.Facing(Shape.Star, bell, .35f + .75f * t, new("ffe9b0"), 0, 1, 1.6f + 1.8f * t, now * 5); _fx.Facing(Shape.Glow, bell, .5f + .5f * t, c, 0, 1, 1.2f);
    }

    /// <summary>What a charging unit leaves behind: dust, and a hot streak on the ground.</summary>
    void Trail(UnitView v, in UnitFrame u, bool mine)
    {
        float sp = u.Vel.Length(); if (sp < .6f) return; var d = W(u.Vel / sp); var at = v.At; float len = MathF.Min(2.6f, .5f + sp * .32f);
        // A tail of hot light that thins out behind him.
        var c = mine ? Calm : Ui.TheirsMap; for (int i = 0; i < 6; i++) { float t = i / 5f; _fx.Flat(Shape.Glow, at - d * len * t + new Vector3(0, .05f, 0), u.Radius * Mathf.Lerp(1.5f, .55f, t), c with { A = .8f * (1 - t * .9f) }, 0, .85f, 1.5f); }
        if (_fx.R() < .3f) _fx.Smoke(at - d * u.Radius + new Vector3(_fx.R(-.15f, .15f), .1f, _fx.R(-.15f, .15f)), -d * _fx.R(.2f, 1.1f) + new Vector3(0, _fx.R(.4f, 1), 0), Dust with { A = .42f }, .16f, _fx.R(.5f, .8f), _fx.R(.4f, .65f));
    }

    void PlayHorn(in Ev e, bool sound)
    {
        var flag = (Flag)e.Other; bool seen = _views.TryGetValue(e.Unit, out var v) && v.M.Root.Visible, near = OnScreen(e.A, out float pan);
        // A horn carries. It is heard from beyond the edge of the screen, and faintly out of the fog, where nothing is shown.
        float gain = (near ? 1 : .75f) * (seen ? 1 : .55f);
        // Your own call starts as he lifts the horn, and its long note comes in with the charge.
        if (e.Kind == EvKind.HornRaised) { if (sound) Sfx.Play(flag == Flag.Own ? "onward" : "horn", (flag == Flag.Own ? .6f : .95f) * gain, 1, pan); return; }
        if (sound) { if (flag != Flag.Own) Sfx.Play(flag == Flag.Hound ? "hound" : "ram", .52f * gain, 1, pan); Sfx.Play("roar", .5f * gain, .95f + .1f * _fx.R(), pan); } if (!seen) return;
        var at = W(e.A, .06f); if (near) _shake = MathF.Max(_shake, flag == Flag.Ram ? .75f : .45f); var c = v!.F.Team == 0 ? Calm : Alarm; _fx.GroundLight(at, c, 4.6f, .34f, .85f); _fx.Glow(at + new Vector3(0, 1.8f, 0), new("ffe9b0"), 1.7f, .16f, 2.6f, Shape.Star);
        // The ram's blast rolls out as one heavy wave. The hound's leaps ahead in thin quick ones.
        if (flag != Flag.Hound) { _fx.Ring(at, c with { A = .8f }, .8f, 7.2f, .42f, .07f, 1.5f); _fx.Ring(at, flag == Flag.Own ? new("bfe0ff", .8f) : new("ffd9a0", .8f), .5f, 5.2f, .34f, .1f, 1.3f); } else for (int i = 0; i < 3; i++) _fx.Ring(at, i == 1 ? new("ffe9c0") : c, .4f, 9 - i * 2.2f, .26f + i * .09f, .035f, 1.8f);
        for (int i = 0; i < 14; i++) { float a = i * MathF.Tau / 14 + _fx.R(-.2f, .2f); var d = new Vector3(MathF.Cos(a), 0, MathF.Sin(a)); _fx.Smoke(at + d * .8f, d * _fx.R(3, 6) + new Vector3(0, _fx.R(.3f, .9f), 0), Dust with { A = .4f }, .25f, _fx.R(.8f, 1.2f), _fx.R(.5f, .8f)); }
        foreach (var m in _views.Values) if (m.F.Team == v.F.Team && m.F.Flag == flag && m.F.Charging > 0) { m.Pulse = 1; m.PulseC = c; }
    }

    /// <summary>A squad has run out of breath, or a captain has fallen. Called once for every recorded frame.</summary>
    void HearHearts(Frame f, bool sound)
    {
        V2 sum = default; int n = 0; for (int i = 0; i < f.Units.Length; i++) { ref var u = ref f.Units[i]; if (!_views.TryGetValue(u.Id, out var v)) continue; if (u.WornOut <= 0) { v.WornFor = 0; continue; } if (v.WornFor > 0) continue; v.WornFor = u.WornOut; if (v.M.Root.Visible) { sum += u.Pos; n++; } }
        if (n > 0 && sound) Say("spent", sum / n, .34f + .02f * Math.Min(8, n));
    }
}
