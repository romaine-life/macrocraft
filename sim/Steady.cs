using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>
/// Where a soldier is drawn. Two rules that pull him to and fro, such as a leash that calls him back as soon as he steps out, can turn him round twenty times a second.
/// He gets nowhere and goes on shooting, so what a player sees of that is somebody who stands there and shoots, not somebody who trembles. The fight itself knows nothing of this.
/// Whoever goes somewhere is drawn exactly where he is, and backing off between shots is going somewhere.
/// </summary>
public sealed class Steady
{
    /// <summary>He trembles when his last few turns lie within this many steps of the fight, and the newest is this fresh.</summary>
    public const int Turns = 4, Within = 30, Fresh = 8;
    /// <summary>At the end of a leash the same soldier starts again and again, with a shot in between. Whoever was held a moment ago is held again after fewer turns.</summary>
    public const int Memory = 150, Again = 2, Soon = 12;
    /// <summary>He is let go when he goes somewhere: when he has been farther away than he may be drawn for a few steps, or at all when he hasn't turned for a while. Whoever only stands there stays where he is drawn, or he would be seen to slide.</summary>
    public const int Gone = 3, Stay = 12;
    /// <summary>He is never drawn farther than this from where he is: less than the width of a soldier.</summary>
    public const float Most = .3f;
    readonly int[] _turned = new int[Turns]; int _next, _tick = -1, _held = -999, _gone; Vector2 _way, _rest, _look; bool _knows, _off;

    /// <summary>0: he is drawn where he is. 1: he is held where he trembles.</summary>
    public float Still { get; private set; }
    /// <summary>After a jump in a replay.</summary>
    public void Forget() { _tick = -1; Still = 0; _knows = false; Sent(); }
    /// <summary>He has been given another order, so he is let go: three steps of the fight later, a tenth of a second, he is drawn exactly where he is.</summary>
    public void Sent() { _way = default; Array.Fill(_turned, -999); _held = -999; _off = true; }
    /// <summary>How many steps ago he turned round, counted from his last turn.</summary>
    int Ago(int turn) => _tick - _turned[(_next + Turns - turn) % Turns];

    /// <summary>Call this for every step of the fight that is drawn. Calling it more than once for the same step does no harm.</summary>
    /// <param name="foe">Where the one he is after stands, if he is after anybody.</param>
    public void See(Vector2 was, Vector2 pos, float facing, Vector2? foe, int tick)
    {
        if (tick == _tick) return; if (_tick < 0 || tick < _tick) Forget(); _tick = tick;
        var step = pos - was; if (step.LengthSquared() > 1e-6f) { if (Vector2.Dot(step, _way) < 0) { _turned[_next] = tick; _next = (_next + 1) % Turns; } _way = step; }
        float far = Vector2.Distance(pos, _rest); _gone = far > Most ? _gone + 1 : 0;
        // He is held where he is drawn at this moment, so nothing jumps.
        if (Ago(1) <= Fresh && (Ago(Turns) <= Within || tick - _held <= Memory && Ago(Again) <= Soon)) { if (Still < 1) { _rest = Place(pos); far = Vector2.Distance(pos, _rest); } Still = 1; _off = false; }
        else if (Still < 1 || _off || _gone >= Gone || _gone > 0 && Ago(1) > Stay) Still = MathF.Max(0, Still - .34f);
        if (Still == 1) _held = tick; if (Still == 0) _rest = pos; else if (far > Most) _rest += (pos - _rest) * (1 - Most / far);
        // While he is held he looks at the one he is after, or where that one was last. If there is nobody, he looks halfway between the ways he is pulled.
        var look = new Vector2(MathF.Cos(facing), MathF.Sin(facing)); if (foe is { } f && f != pos) (_look, _knows) = (Vector2.Normalize(f - pos), true); else if (Still == 0) (_look, _knows) = (look, false); else if (!_knows) _look += (look - _look) * .15f;
    }
    public Vector2 Place(Vector2 at) => Still == 0 ? at : Exact.Between(at, _rest, Still);
    public float Turned(float facing) => Still == 0 ? facing : MathF.Atan2((1 - Still) * MathF.Sin(facing) + Still * _look.Y, (1 - Still) * MathF.Cos(facing) + Still * _look.X);
}
