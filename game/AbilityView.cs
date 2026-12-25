using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2; using Shape = Macrocraft.Game.Effects.Shape;
namespace Macrocraft.Game;

public partial class Effects
{
    /// <summary>A strip of flat paint on the table with soft edges, drawn for one frame.</summary>
    public void Lane(Vector3 a, Vector3 b, float half, Color c) { var d = (b - a) / 2; if (d.LengthSquared() < 1e-4f) return; Put(_flat, ref _n, Cap, d, Vector3.Up.Cross(d).Normalized() * half, Vector3.Up, (a + b) / 2, c, (float)Shape.Dash, 0, 0, 1); }
    /// <summary>A straight streak lying on the table, drawn for one frame.</summary>
    public void Strip(Vector3 a, Vector3 b, float half, Color c, float add = 0, float energy = 1) { var d = (b - a) / 2; if (d.LengthSquared() < 1e-4f) return; Put(_flat, ref _n, Cap, d, Vector3.Up.Cross(d).Normalized() * half, Vector3.Up, (a + b) / 2, c, (float)Shape.Beam, -1, add, energy); }
}

// Ropes, beams, fields and fuses: how the four special units show what they are doing.
public partial class BattleView
{
    static readonly Color Rope = new("d9c08a"); static Color Alarm => Ui.Alarm; static Color Calm => Ui.MinePale;

    static void PoseAbility(UnitView v, in UnitFrame f, bool moving, float dt)
    {
        var arm = v.M.Arm;
        switch (f.Kind)
        {
            // The barrel turns as far as it has rolled.
            case UnitKind.Keg: v.Raise = 0; v.Puff = (v.Puff - (moving ? f.Vel.Length() * dt / .38f : 0)) % MathF.Tau; arm.Rotation = new(0, 0, v.Puff); arm.Scale = Vector3.One * (1 + .14f * f.Fuse * MathF.Abs(MathF.Sin(f.Fuse * 22))); break;
            // Draws the harpoon back while aiming. It is gone from his hand while it is out.
            case UnitKind.Harpooner: arm.Visible = !f.Thrown; arm.Position = new(.02f - f.HookAim * .45f + v.Kick * .35f, .95f, .3f); arm.Rotation = new(0, 0, f.HookAim > 0 ? .08f : .35f - v.Kick * .5f); break;
            case UnitKind.Medic: arm.Rotation = new(0, 0, Mathf.MoveToward(arm.Rotation.Z, f.Mends != 0 ? -.45f : 0, dt * 5)); break;
            case UnitKind.Jammer: v.Puff += dt * (f.Field >= 1 ? 7 : f.Field * 5); arm.Rotation = new(MathF.Sin(v.Puff * 1.7f) * .05f * f.Field, -v.Puff, 0); arm.Scale = Vector3.One * (.82f + .18f * f.Field); break;
        }
    }

    void DrawAbilities(Frame b, float k)
    {
        float now = Time.GetTicksMsec() * .001f; bool ringed = false;
        for (int i = 0; i < b.Units.Length; i++)
        {
            var u = b.Units[i]; if (!_views.TryGetValue(u.Id, out var v) || !v.M.Root.Visible) continue; var at = v.At; bool mine = u.Team == 0, chosen = Selected.Contains(u.Id);
            switch (u.Kind)
            {
                case UnitKind.Keg:
                    if (u.Fuse > 0) _fx.Flat(Shape.Danger, at + new Vector3(0, .05f, 0), u.Reach, mine ? Calm : Alarm, u.Fuse, .35f, 1.35f); else if (chosen) _fx.Flat(Shape.Ring, at + new Vector3(0, .04f, 0), u.Reach, Calm with { A = .16f }, .03f, .3f, 1);
                    if (mine && u.Fuse <= 0 && u.Order == OrderKind.Ability) _fx.Flat(Shape.Danger, W(u.OrderPoint, .05f), u.Reach, Calm with { A = .7f }, .2f, .3f, 1);
                    _fx.Facing(Shape.Glow, at + new Vector3(0, .95f + MathF.Sin(now * 31 + u.Id) * .02f, 0), .16f + .3f * u.Fuse, Fire, 0, 1, 1.4f + u.Fuse * 2); if (u.Fuse > 0 && _fx.R() < .6f) _fx.Chip(at + new Vector3(0, 1, 0), new(_fx.R(-2, 2), _fx.R(1, 3), _fx.R(-2, 2)), Fire, .04f, .25f); break;
                case UnitKind.Harpooner:
                    if (u.HookAim > 0) Line(at, W(u.HookDir), u.Reach, mine ? Calm : Alarm, u.HookAim); else if (chosen && u.AbilityLeft <= 0 && !ringed) { ringed = true; _fx.Flat(Shape.Ring, at + new Vector3(0, .04f, 0), u.Reach, Calm with { A = .2f }, .012f, .3f, 1); } break;
                case UnitKind.Medic when u.Mends != 0 && _views.TryGetValue(u.Mends, out var f):
                {
                    var from = at + new Vector3(0, 1.15f, 0); var to = f.At + new Vector3(0, .7f, 0); int n = (int)(from.DistanceTo(to) / .16f) + 2; float w = .10f + .16f * u.Warmth; var c = Models.Healing;
                    for (int j = 0; j <= n; j++) { float t = j / (float)n, run = MathF.Pow(.5f + .5f * MathF.Sin(t * 9 - now * 9), 3); var p = from.Lerp(to, t) + new Vector3(0, MathF.Sin(t * MathF.PI) * .35f + MathF.Sin(now * 12 + j * 1.3f) * .03f, 0); _fx.Facing(Shape.Glow, p, w * (.75f + .7f * run), c with { A = .3f + .45f * u.Warmth }, 0, .95f, .7f + 1.1f * run * u.Warmth); }
                    _fx.Flat(Shape.Ring, f.At + new Vector3(0, .035f, 0), f.F.Radius * (1.25f + .1f * MathF.Sin(now * 6)), c with { A = .35f + .5f * u.Warmth }, .16f, .6f, 1.2f); if (u.Warmth > .6f && _fx.R() < .12f) _fx.Glow(f.At + new Vector3(_fx.R(-.3f, .3f), _fx.R(.4f, 1.1f), _fx.R(-.3f, .3f)), c, .16f, .4f, 1.6f, Shape.Star); break;
                }
                case UnitKind.Jammer:
                    if (u.Field > 0)
                    {
                        // The edge matters most: a unit is either under it or not.
                        float r = u.Reach * MathF.Min(1, u.Field); var c = Models.Violet; bool up = u.Field >= 1; var low = at + new Vector3(0, .05f, 0); _fx.Flat(Shape.Zone, low, r, c with { A = up ? .8f : .5f }, up ? .13f : .05f, .055f / r);
                        if (up) { float t = now * .45f % 1; _fx.Flat(Shape.Ring, low, r * t, c with { A = .16f * (1 - t) }, .04f, .5f, 1); }
                    }
                    else if (chosen) _fx.Flat(Shape.Ring, at + new Vector3(0, .04f, 0), u.Reach, Models.Violet with { A = .3f }, .02f, .3f, 1); break;
            }
            // A crackle over the head: this one's package is off.
            if (u.Jammed) for (int j = 0; j < 3; j++) { float a = MathF.Floor(now * 14 + j * 5 + u.Id) * 2.4f; _fx.Facing(Shape.Star, at + new Vector3(MathF.Cos(a) * .22f, 1.42f + MathF.Sin(a * 1.7f) * .1f, MathF.Sin(a) * .1f), .17f, Models.Violet, 0, 1, 1.8f, a); }
            if (u.Dazed) for (int j = 0; j < 3; j++) { float a = now * 6 + j * 2.1f; _fx.Facing(Shape.Star, at + new Vector3(MathF.Cos(a) * .34f, 1.4f, MathF.Sin(a) * .34f), .15f, new("ffe28a"), 0, .9f, 1.6f, a); }
        }
        foreach (var h in b.Hooks)
        {
            if (!_views.TryGetValue(h.From, out var v) || !v.M.Root.Visible) continue; var a = v.At + new Vector3(0, .95f, 0); var z = W(h.Pos, .75f); var d = z - a; float len = d.Length(); if (len < .1f) continue; int n = (int)(len / .17f) + 1;
            for (int j = 0; j < n; j++) { float t = j / (float)n; _fx.Facing(Shape.Disc, a + d * t - new Vector3(0, MathF.Sin(t * MathF.PI) * (h.Caught ? .04f : .18f), 0), j % 2 == 0 ? .085f : .06f, j % 2 == 0 ? Rope : new("8a7040"), 0, 0, 1); }
            _fx.Facing(Shape.Star, z, .42f, new("eaf4ff"), 0, .8f, 1.3f, now * 5); _fx.Facing(Shape.Disc, z, .16f, new("aab4ba"), 0, 0, 1); _fx.Flat(Shape.Disc, new(z.X, .03f, z.Z), .3f, new(0, 0, 0, .4f));
        }
    }

    /// <summary>The path a hook will take, filling up as the throw gets near.</summary>
    void Line(Vector3 at, Vector3 dir, float len, Color c, float ready)
    {
        var low = at + new Vector3(0, .055f, 0); _fx.Lane(low, low + dir * len, .6f, c with { A = .2f }); _fx.Lane(low, low + dir * len * ready, .6f, c with { A = .34f });
        for (int j = 1; j <= (int)len; j++) _fx.Flat(Shape.Arc, low + dir * j, .42f, c with { A = j / len <= ready ? .9f : .35f }, .5f, .3f, 1.15f, MathF.Atan2(dir.Z, dir.X));
    }

    void PlayAbility(Ev e, bool sound)
    {
        _views.TryGetValue(e.Unit, out var v);
        switch (e.Kind)
        {
            case EvKind.Blast: if (v != null) v.M.Root.Visible = false; Explode(e.A, e.Value); for (int i = 0; i < 8; i++) _fx.Chip(W(e.A, .4f), new(_fx.R(-6, 6), _fx.R(3, 8), _fx.R(-6, 6)), i % 2 == 0 ? new("a5321f") : new("8a5c36"), _fx.R(.12f, .22f), _fx.R(.6f, 1.1f)); if (sound) Say("boom", e.A, .8f, 1.18f); break;
            case EvKind.FuseLit: if (sound) Say("fuse", e.A, .5f); break;
            case EvKind.HookAimed: if (sound) Say("creak", e.A, .45f); break;
            case EvKind.HookThrown: if (v != null) v.Kick = 1; for (int i = 0; i < 3; i++) _fx.Smoke(W(e.A, .5f), W(e.B - e.A).Normalized() * _fx.R(1, 3), Dust with { A = .4f }, .1f, .35f, .4f); if (sound) Say("throw", e.A, .55f); break;
            case EvKind.Hooked: if (v != null) { v.Flash = 1; v.Push = W(e.B - e.A).Normalized(); } _fx.Glow(W(e.A, .8f), new("eaf4ff"), .8f, .14f, 2.4f, Shape.Star); _fx.Ring(W(e.A, .06f), new("eaf4ff"), .3f, 1.1f, .2f); if (sound) Say("hooked", e.A, .65f); break;
            case EvKind.HookMissed: for (int i = 0; i < 5; i++) _fx.Chip(W(e.A, .15f), new(_fx.R(-1.5f, 1.5f), _fx.R(1, 3), _fx.R(-1.5f, 1.5f)), Dust, _fx.R(.05f, .1f), .5f); if (sound) Say("melee", e.A, .2f, 1.4f); break;
            case EvKind.FieldUp: _fx.Ring(W(e.A, .07f), Models.Violet, e.Value * .2f, e.Value * 1.04f, .35f, .08f, 1.8f); _fx.Light(W(e.A, 1.5f), 2); if (sound) Say("fieldup", e.A, .6f); break;
            case EvKind.FieldDown: _fx.Ring(W(e.A, .07f), Models.Violet, e.Value, e.Value * .1f, .3f, .05f, 1.2f); if (sound) Say("fielddown", e.A, .5f); break;
            case EvKind.MendOut: _fx.Ring(W(e.A, .07f), Models.Healing, 1.1f, .15f, .35f, .05f, 1.2f); if (sound) Say("spent", e.A, .3f); break;
            case EvKind.MendStart: _fx.Glow(W(e.B, .8f), Models.Healing, .55f, .25f, 1.4f); if (sound) Say("mend", e.B, .22f); break;
        }
    }
}
