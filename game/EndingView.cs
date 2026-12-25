using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2; using Shape = Macrocraft.Game.Effects.Shape;
namespace Macrocraft.Game;

// The last picture of a fight. Whoever ended it stays on the table, and rings close in on the place, so one look says why it is over.
public partial class BattleView
{
    /// <summary>Where the fight was decided, while its result is on screen, and whether that was the player's doing.</summary>
    public V2? Decided; public bool DecidedWell; float _decidedFor;
    /// <summary>Those whose leaving the table ended the fight: through a gate, or away down a road.</summary>
    readonly List<(UnitView V, Vector3 From, Vector3 To, float Yaw, float T)> _staying = new(); bool _ended, _deciding;

    /// <summary>He is off the table by the rules, and that ended the fight. He stops in the open doorway, or where he got to, and turns round to the player.</summary>
    bool Stay(UnitView v)
    {
        bool shown = v.M.Root.Visible || ShowsAll, gate = SlipThrough(v, false); var to = v.At; float yaw = v.Yaw;
        if (gate && GateBy(v) is { } g) { int n = _staying.Count; to = g.Door + g.Front * (.5f + n / 3 * .9f) + g.Front.Cross(Vector3.Up) * ((n % 3 + 1) / 2 * (n % 3 == 1 ? 1 : -1) * .85f); yaw = MathF.Atan2(g.Front.Z, g.Front.X); }
        if (!shown) return false; v.M.Root.Visible = true; v.Tint(0); _staying.Add((v, v.At, to, yaw, 0)); return true;
    }

    void DrawEnding(float dt)
    {
        for (int i = 0; i < _staying.Count; i++)
        {
            var (v, from, to, yaw, t) = _staying[i]; t += dt; float way = MathF.Max(.12f, from.DistanceTo(to) / 7), k = Math.Min(1, t / way); bool there = k >= 1; var at = from.Lerp(to, k); v.M.Root.Position = v.At = at;
            // Two hops with the weapon up once he is there, then he stands and waits.
            float since = t - way - .25f, cheer = since is > 0 and < 1.1f ? MathF.Abs(MathF.Sin(since / 1.1f * MathF.Tau)) : 0, up = there ? Math.Clamp((t - way) * 5, 0, 1) * (since > 1.3f ? .55f : 1) : 0;
            v.Yaw = there ? Mathf.LerpAngle(v.Yaw, yaw, 1 - MathF.Exp(-dt * 12)) : from.DistanceTo(to) > .05f ? MathF.Atan2(to.Z - from.Z, to.X - from.X) : v.Yaw;
            v.M.Body.Position = new(0, there ? cheer * .34f : MathF.Abs(MathF.Sin(t * 15)) * .1f, 0); v.M.Body.Rotation = new(0, -v.Yaw, 0); v.M.Arm.Rotation = new(0, 0, up * .8f); v.M.Base.Position = new(0, there ? cheer * .2f : 0, 0);
            _fx.Flat(Shape.Disc, at + new Vector3(.06f, .015f, .06f), v.F.Radius * 1.45f, new(0, 0, 0, .42f)); _staying[i] = (v, from, to, yaw, t);
        }
        if (Decided is not { } d) return; _decidedFor += (float)Math.Min(.1, GetProcessDeltaTime()); var spot = _staying.Count > 0 ? _staying[0].V.At : W(d); spot.Y = .07f; var c = DecidedWell ? new Color("ffd76a") : Alarm;
        // Three rings close in while the camera arrives. The last one stays.
        for (int i = 0; i < 3; i++) { float q = (_decidedFor - .35f - i * .55f) / .9f; if (q is > 0 and < 1) _fx.Mark(Shape.Ring, spot, 1.3f + 3.6f * (1 - q) * (1 - q), c with { A = .95f * MathF.Min(1, q * 4) }, .13f, 0, 2); }
        float on = Math.Clamp((_decidedFor - 1.9f) * 3, 0, 1); if (on > 0) _fx.Mark(Shape.Ring, spot, 1.3f, c with { A = on * (.7f + .2f * MathF.Sin(_decidedFor * 3)) }, .1f, 0, 1.7f);
    }

    void ClearEnding() { foreach (var s in _staying) s.V.M.Root.QueueFree(); _staying.Clear(); _ended = _deciding = false; Decided = null; _decidedFor = Low = 0; }
}
