using System.Numerics; using System.Runtime.CompilerServices; using System.Runtime.InteropServices; using System.Runtime.Intrinsics;
namespace Macrocraft.Sim;

// Flowing round one another: whoever walks looks a second ahead and turns just enough to pass.
// Every walking unit asks this at every step, so everyone is laid out in rows and eight are measured at once. The sums are the same as one by one.

public sealed partial class World
{
    const float Ahead = .9f; const int Near = 12;
    readonly Traffic _traffic = new();

    /// <summary>Turns a unit's way just enough to pass whoever is in front of it: slower friends, friends who stand and shoot, another squad crossing.</summary>
    /// <param name="me">Its number in <see cref="Units"/>.</param>
    Vector2 Steer(Unit u, int me, Vector2 dir, float dist, ref float pace)
    {
        var t = _traffic; if (t.Tick != Tick) t.See(Units, Tick); float look = pace * Ahead, hurry = pace;
        // On the march, whoever is ahead of its place in the squad takes it a little easier, so the squad closes up on the way. Never with an enemy about.
        if (u.Order.Way != default && u.SinceEnemy > 1 && u.Order.Kind is OrderKind.Move or OrderKind.Attack)
        {
            float mine = Vector2.Dot(u.Order.Point - u.Prev, u.Order.Way), lead = 0; int mates = 0;
            if (mine > 3) foreach (int i in _moving.Near(u.Prev, u.S.Radius + MathF.Max(6, look * 1.6f)))
                if (t.Group[i] == u.Order.Group && i != me && Units[i] is var o && o.MoveTo != null) { lead += Vector2.Dot(o.Order.Point - o.Prev, u.Order.Way) - mine; mates++; }
            if (mates > 0) pace *= 1 - Math.Clamp(lead / mates * .12f, 0, .12f);
        }
        _moving.InTheWay(t, u.Prev, u.S.Radius, look * 1.6f, dir); if (t.Hits == 0) return dir;
        // Kegs do not go round enemies: rolling into the middle of them is the point. Nor does anybody go round the one it wants to hit.
        bool ghost = Ghost(u), keg = u.Kind == UnitKind.Keg; int prey = u.Fire == null && u.Order.Kind != OrderKind.Move ? u.Target : 0, n = 0;
        for (int h = 0; h < t.Hits; h++)
        {
            int i = t.Hit[h]; bool ours = t.Team[i] == u.Team; if (i == me || (keg && !ours) || (prey != 0 && t.Id[i] == prey) || (ghost && ours && Ghost(Units[i]))) continue;
            // Friends with nothing to do can be nudged aside; those who fight cannot. Someone from the same squad who is only a little slower is followed, not overtaken.
            bool goes = t.Vx[i] != 0 || t.Vy[i] != 0; t.Add(n++, i, _moving.At(i) - u.Prev, u.S.Radius + _moving.Radius(i) + (ours ? .03f : .08f), ours && t.Idle[i] ? .45f : 1, ours && goes && t.Group[i] == u.Order.Group ? .3f * hurry : 0);
        }
        if (n == 0) return dir;
        t.Ready(n); float now = t.Worst(n, dir, pace, dist); if (now <= 0) return dir;
        // Only the nearest few matter in a crowd.
        if (n > Near) { n = t.Nearest(n, Near); t.Ready(n); now = t.Worst(n, dir, pace, dist); if (now <= 0) return dir; }

        ref var f = ref u.Feet; int side = Tick - f.SideTick < 20 ? f.Side : 0; float best = now * 1.7f, was = now; var way = dir; int took = 0;
        for (int k = 0; k < Turns.Length; k++)
        {
            var (s, cos, sin, turned) = Turns[k]; float cost = turned + (side != 0 && side != s ? .25f : 0) + (s < 0 ? .02f : 0); if (cost >= best - 1e-4f) continue;
            var d = new Vector2(dir.X * cos - dir.Y * sin, dir.X * sin + dir.Y * cos); if (Map.Walls.Length > 0 && Map.Blocked(u.Pos + d * .5f, u.S.Radius * .9f)) continue;
            float hit = t.Worst(n, d, pace, dist); cost = hit * 1.7f + turned + (side != 0 && side != s ? .25f : 0) + (s < 0 ? .02f : 0);
            if (cost < best - 1e-4f) { best = cost; way = d; took = s; was = hit; }
        }
        if (took != 0) { f.Side = took; f.SideTick = Tick; }
        // Nowhere to go: ease off rather than shove.
        if (was > .8f) pace *= 1 - (was - .8f) * 2.5f;
        return way;
    }

    /// <summary>The ways it tries: a little left, a little right, and wider. The last number is what turning that far costs.</summary>
    static readonly (int Side, float Cos, float Sin, float Cost)[] Turns = Enumerable.Range(1, 4).SelectMany(k => new[] { -1, 1 }.Select(s => (s, MathF.Cos(k * .42f * s), MathF.Sin(k * .42f * s), (1 - MathF.Cos(k * .42f)) * .9f))).ToArray();
}

/// <summary>Everyone as the others see them while all take their step, and whoever is in front of the unit that asks.</summary>
sealed class Traffic
{
    public int Tick = -1, Hits;
    // By number in World.Units: how they move, whose they are, and whether they can be nudged aside.
    public float[] Vx = [], Vy = []; public int[] Team = [], Group = [], Id = [], Hit = []; public bool[] Idle = [];
    // Those in the way: where they are, how they move, how near is too near, how much they matter, and how fast they have to be caught up with to count.
    float[] _x = [], _y = [], _vx = [], _vy = [], _size = [], _soft = [], _slack = [], _l2 = [], _l = [], _c = []; int[] _who = [];

    public void See(List<Unit> units, int tick)
    {
        var us = CollectionsMarshal.AsSpan(units); Tick = tick;
        if (Vx.Length < us.Length + 8)
        {
            int size = us.Length * 2 + 8; Vx = new float[size]; Vy = new float[size]; Team = new int[size]; Group = new int[size]; Id = new int[size]; Hit = new int[size]; Idle = new bool[size]; _who = new int[size];
            _x = new float[size]; _y = new float[size]; _vx = new float[size]; _vy = new float[size]; _size = new float[size]; _soft = new float[size]; _slack = new float[size]; _l2 = new float[size]; _l = new float[size]; _c = new float[size];
        }
        for (int i = 0; i < us.Length; i++) See(i, us[i]);
    }
    /// <summary>Somebody who sets off just now counts as already on the way, so a squad starts as one.</summary>
    public void See(int i, Unit o)
    {
        var v = o.MoveTo is not { } goes || o.Phase == Phase.Windup ? default : o.Was != default ? o.Was : World.Towards(goes - o.Prev) * o.S.Speed;
        Vx[i] = v.X; Vy[i] = v.Y; Team[i] = o.Team; Group[i] = o.Order.Group; Id[i] = o.Id; Idle[i] = v == default && o.Fire == null && o.Phase == Phase.Ready && o.Order.Kind == OrderKind.Idle && !o.S.Building;
    }

    public void Add(int n, int i, Vector2 at, float size, float soft, float slack) { _x[n] = at.X; _y[n] = at.Y; _vx[n] = Vx[i]; _vy[n] = Vy[i]; _size[n] = size; _soft[n] = soft; _slack[n] = slack; }
    /// <summary>What is the same whichever way the unit turns.</summary>
    public void Ready(int n)
    {
        // Places past the end hold somebody who is nowhere near being hit.
        for (int i = n; (i & 7) != 0; i++) _x[i] = _y[i] = _vx[i] = _vy[i] = _size[i] = _soft[i] = _slack[i] = 0;
        ref float x = ref First(_x), y = ref First(_y), size = ref First(_size), l2 = ref First(_l2), l = ref First(_l), c = ref First(_c);
        for (nuint i = 0; i < (nuint)n; i += 8)
        {
            var ax = Vector256.LoadUnsafe(ref x, i); var ay = Vector256.LoadUnsafe(ref y, i); var s = Vector256.LoadUnsafe(ref size, i); var far = ax * ax + ay * ay;
            far.StoreUnsafe(ref l2, i); Vector256.Sqrt(far).StoreUnsafe(ref l, i); (far - s * s).StoreUnsafe(ref c, i);
        }
    }
    static ref float First(float[] a) => ref MemoryMarshal.GetArrayDataReference(a);

    /// <summary>How badly the unit would run into somebody within the next second if it went this way: 0 not at all, 1 at once.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public float Worst(int n, Vector2 d, float speed, float dist)
    {
        const float Ahead = .9f; var wx = Vector256.Create(d.X * speed); var wy = Vector256.Create(d.Y * speed); var pace = Vector256.Create(speed); var room = Vector256.Create(dist + .1f); var ahead = Vector256.Create(Ahead); var worst = Vector256<float>.Zero; var zero = Vector256<float>.Zero;
        ref float x = ref First(_x), y = ref First(_y), gx = ref First(_vx), gy = ref First(_vy), soft = ref First(_soft), slack = ref First(_slack), root = ref First(_l), rest = ref First(_c);
        for (nuint i = 0; i < (nuint)n; i += 8)
        {
            var vx = wx - Vector256.LoadUnsafe(ref gx, i); var vy = wy - Vector256.LoadUnsafe(ref gy, i); var l = Vector256.LoadUnsafe(ref root, i);
            var b = Vector256.LoadUnsafe(ref x, i) * vx + Vector256.LoadUnsafe(ref y, i) * vy; var hit = Vector256.GreaterThan(b, zero) & Vector256.GreaterThanOrEqual(b, Vector256.LoadUnsafe(ref slack, i) * l); if (hit == Vector256<float>.Zero) continue;
            var a = vx * vx + vy * vy; var c = Vector256.LoadUnsafe(ref rest, i); var touching = Vector256.LessThanOrEqual(c, zero); var q = b * b - a * c;
            hit &= Vector256.ConditionalSelect(touching, Vector256.GreaterThanOrEqual(b, Vector256.Create(.12f) * l), Vector256.GreaterThanOrEqual(q, zero));
            var t = Vector256.ConditionalSelect(touching, zero, (b - Vector256.Sqrt(Vector256.Max(q, zero))) / a);
            hit &= Vector256.LessThanOrEqual(t * pace, room) & Vector256.LessThan(t, ahead);
            worst = Vector256.Max(worst, hit & ((Vector256<float>.One - t / ahead) * Vector256.LoadUnsafe(ref soft, i)));
        }
        float most = 0; for (int k = 0; k < 8; k++) most = MathF.Max(most, worst.GetElement(k)); return most;
    }

    /// <summary>Keeps only the nearest of those in the way.</summary>
    public int Nearest(int n, int most)
    {
        int m = 0;
        for (int i = 0; i < n; i++) { int k; if (m < most) k = m++; else if (_l2[_who[most - 1]] < _l2[i]) continue; else k = most - 1; for (; k > 0 && _l2[_who[k - 1]] > _l2[i]; k--) _who[k] = _who[k - 1]; _who[k] = i; }
        // In the order they were found, so nobody is written over before it has been read.
        Array.Sort(_who, 0, m); for (int k = 0; k < m; k++) { int i = _who[k]; _x[k] = _x[i]; _y[k] = _y[i]; _vx[k] = _vx[i]; _vy[k] = _vy[i]; _size[k] = _size[i]; _soft[k] = _soft[i]; _slack[k] = _slack[i]; }
        return m;
    }
}

sealed partial class Positions
{
    public Vector2 At(int i) => new(_x[i], _y[i]); public float Radius(int i) => _r[i];

    /// <summary>Finds everyone in front of a walking unit or beside it, near enough that it could run into them, itself among them.</summary>
    public void InTheWay(Traffic t, Vector2 p, float radius, float look, Vector2 dir)
    {
        var px = Vector256.Create(p.X); var py = Vector256.Create(p.Y); var pr = Vector256.Create(radius); var far = Vector256.Create(look); var dx = Vector256.Create(dir.X); var dy = Vector256.Create(dir.Y); int n = 0; var hits = t.Hit;
        ref float x = ref MemoryMarshal.GetArrayDataReference(_x), y = ref MemoryMarshal.GetArrayDataReference(_y), r = ref MemoryMarshal.GetArrayDataReference(_r);
        for (int at = 0; at < Count; at += 8)
        {
            var rx = Vector256.LoadUnsafe(ref x, (nuint)at) - px; var ry = Vector256.LoadUnsafe(ref y, (nuint)at) - py; var reach = pr + Vector256.LoadUnsafe(ref r, (nuint)at); var most = reach + far;
            uint m = (Vector256.LessThanOrEqual(rx * rx + ry * ry, most * most) & Vector256.GreaterThanOrEqual(rx * dx + ry * dy, reach * -.5f)).ExtractMostSignificantBits();
            for (; m != 0; m &= m - 1) { int i = at + BitOperations.TrailingZeroCount(m); hits[n++] = i; }
        }
        t.Hits = n;
    }
}
