using System.Collections.Concurrent; using System.Numerics;
namespace Macrocraft.Sim;

public readonly record struct Wall(float X, float Y, float W, float H);

/// <summary>A rectangular arena with box walls, plus grid pathfinding around them.</summary>
public sealed class Map
{
    public readonly float Width, Height;
    public readonly Wall[] Walls;
    public const float Cell = 0.5f;
    readonly int _cw, _ch;
    readonly bool[] _solid;
    readonly Dictionary<int, float[]> _fields = new();
    readonly Queue<int> _fieldOrder = new();

    public Map(float width, float height, params Wall[] walls)
    {
        Width = width; Height = height; Walls = walls; _shared = SharedFor(width, height, walls);
        _cw = (int)MathF.Ceiling(width / Cell); _ch = (int)MathF.Ceiling(height / Cell);
        _solid = new bool[_cw * _ch];
        const float pad = 0.42f;
        for (int y = 0; y < _ch; y++) for (int x = 0; x < _cw; x++)
        {
            var p = new Vector2((x + .5f) * Cell, (y + .5f) * Cell);
            foreach (var w in walls)
                if (p.X > w.X - pad && p.X < w.X + w.W + pad && p.Y > w.Y - pad && p.Y < w.Y + w.H + pad) { _solid[y * _cw + x] = true; break; }
        }
    }

    public Vector2 Clamp(Vector2 p, float r) => new(Math.Clamp(p.X, r, Width - r), Math.Clamp(p.Y, r, Height - r));

    public bool Blocked(Vector2 p, float r)
    {
        if (p.X < r || p.Y < r || p.X > Width - r || p.Y > Height - r) return true;
        foreach (var w in Walls) if (p.X > w.X - r && p.X < w.X + w.W + r && p.Y > w.Y - r && p.Y < w.Y + w.H + r) return true;
        return false;
    }

    /// <summary>Moves a circle out of any wall it overlaps.</summary>
    public Vector2 PushOut(Vector2 p, float r)
    {
        foreach (var w in Walls)
        {
            var c = new Vector2(Math.Clamp(p.X, w.X, w.X + w.W), Math.Clamp(p.Y, w.Y, w.Y + w.H));
            var d = p - c; float l2 = d.LengthSquared();
            if (l2 >= r * r) continue;
            if (l2 > 1e-8f) { float l = MathF.Sqrt(l2); p = c + d / l * r; continue; }
            float left = p.X - w.X, right = w.X + w.W - p.X, up = p.Y - w.Y, down = w.Y + w.H - p.Y;
            float m = MathF.Min(MathF.Min(left, right), MathF.Min(up, down));
            if (m == left) p.X = w.X - r; else if (m == right) p.X = w.X + w.W + r; else if (m == up) p.Y = w.Y - r; else p.Y = w.Y + w.H + r;
        }
        return Clamp(p, r);
    }

    /// <summary>True if a straight line of the given half-width is free of walls.</summary>
    public bool Clear(Vector2 a, Vector2 b, float r)
    {
        foreach (var w in Walls)
        {
            float x0 = w.X - r, x1 = w.X + w.W + r, y0 = w.Y - r, y1 = w.Y + w.H + r, t0 = 0, t1 = 1;
            var d = b - a;
            if (!Slab(a.X, d.X, x0, x1, ref t0, ref t1) || !Slab(a.Y, d.Y, y0, y1, ref t0, ref t1)) continue;
            return false;
        }
        return true;
    }
    static bool Slab(float o, float d, float lo, float hi, ref float t0, ref float t1)
    {
        if (MathF.Abs(d) < 1e-7f) return o > lo && o < hi;
        float a = (lo - o) / d, b = (hi - o) / d; if (a > b) (a, b) = (b, a);
        t0 = MathF.Max(t0, a); t1 = MathF.Min(t1, b); return t0 < t1;
    }

    int CellOf(Vector2 p) => Math.Clamp((int)(p.Y / Cell), 0, _ch - 1) * _cw + Math.Clamp((int)(p.X / Cell), 0, _cw - 1);
    Vector2 Center(int c) => new((c % _cw + .5f) * Cell, (c / _cw + .5f) * Cell);

    int NearestOpen(int c)
    {
        if (!_solid[c]) return c;
        int cx = c % _cw, cy = c / _cw;
        for (int r = 1; r < Math.Max(_cw, _ch); r++)
        {
            int best = -1; int bd = int.MaxValue;
            for (int y = Math.Max(0, cy - r); y <= Math.Min(_ch - 1, cy + r); y++) for (int x = Math.Max(0, cx - r); x <= Math.Min(_cw - 1, cx + r); x++)
            {
                int k = y * _cw + x; if (_solid[k]) continue;
                int d = (x - cx) * (x - cx) + (y - cy) * (y - cy); if (d < bd) { bd = d; best = k; }
            }
            if (best >= 0) return best;
        }
        return c;
    }

    float[] Field(int goal)
    {
        if (_fields.TryGetValue(goal, out var f)) return f;
        if (_shared.TryGetValue(goal, out f)) { Remember(goal, f); return f; }
        f = new float[_solid.Length]; Array.Fill(f, float.MaxValue);
        var q = new PriorityQueue<int, float>(); f[goal] = 0; q.Enqueue(goal, 0);
        while (q.TryDequeue(out int c, out float d))
        {
            if (d > f[c]) continue;
            int x = c % _cw, y = c / _cw;
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= _cw || ny >= _ch) continue;
                int n = ny * _cw + nx; if (_solid[n]) continue;
                if (dx != 0 && dy != 0 && (_solid[y * _cw + nx] || _solid[ny * _cw + x])) continue;
                float nd = d + (dx != 0 && dy != 0 ? 1.41421f : 1f);
                if (nd < f[n]) { f[n] = nd; q.Enqueue(n, nd); }
            }
        }
        if (_shared.Count < SharedMax) _shared[goal] = f;
        Remember(goal, f); return f;
    }
    void Remember(int goal, float[] f) { _fields[goal] = f; _fieldOrder.Enqueue(goal); if (_fieldOrder.Count > 160) _fields.Remove(_fieldOrder.Dequeue()); }

    // A field depends only on the walls, so the lab's hundred runs of one fight share what they work out. Which run got there first cannot change a result.
    const int SharedMax = 1500;
    readonly ConcurrentDictionary<int, float[]> _shared;
    static readonly List<(float W, float H, Wall[] Walls, ConcurrentDictionary<int, float[]> Fields)> Known = new();
    static ConcurrentDictionary<int, float[]> SharedFor(float w, float h, Wall[] walls)
    {
        if (walls.Length == 0) return new();
        lock (Known)
        {
            int at = Known.FindIndex(k => k.W == w && k.H == h && k.Walls.AsSpan().SequenceEqual(walls)); if (at >= 0) return Known[at].Fields;
            if (Known.Count >= 2) Known.RemoveAt(0); var f = new ConcurrentDictionary<int, float[]>(); Known.Add((w, h, walls, f)); return f;
        }
    }

    /// <summary>The point to walk straight at right now in order to reach <paramref name="to"/>.</summary>
    public Vector2 Next(Vector2 from, Vector2 to, float r)
    {
        if (Walls.Length == 0 || Clear(from, to, r * 0.95f)) return to;
        var f = Field(NearestOpen(CellOf(to)));
        int c = NearestOpen(CellOf(from)); var best = Center(c);
        // Walk down the field and aim at the farthest cell still in a straight line.
        for (int i = 0; i < 40; i++)
        {
            int x = c % _cw, y = c / _cw, n = -1; float bd = f[c];
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
            {
                int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= _cw || ny >= _ch) continue;
                if (dx != 0 && dy != 0 && (_solid[y * _cw + nx] || _solid[ny * _cw + x])) continue;
                int k = ny * _cw + nx; if (f[k] < bd) { bd = f[k]; n = k; }
            }
            if (n < 0) break;
            c = n; var p = Center(c);
            if (i > 0 && !Clear(from, p, r * 0.95f)) break;
            best = p;
        }
        return best;
    }
}
