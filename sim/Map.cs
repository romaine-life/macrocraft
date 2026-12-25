using System.Numerics;
namespace Macrocraft.Sim;

public readonly record struct Wall(float X, float Y, float W, float H);

/// <summary>A rectangular arena with box walls, plus grid pathfinding around them.</summary>
public sealed class Map
{
    public readonly float Width, Height;
    public readonly Wall[] Walls;
    public const float Cell = 0.5f;
    /// <summary>Null on open ground, where every way is straight.</summary>
    readonly Ways? _ways;

    public Map(float width, float height, params Wall[] walls) { Width = width; Height = height; Walls = walls; _ways = walls.Length == 0 ? null : Ways.For(width, height, walls); }

    public Vector2 Clamp(Vector2 p, float r) => new(Math.Clamp(p.X, r, Width - r), Math.Clamp(p.Y, r, Height - r));

    public bool Blocked(Vector2 p, float r)
    {
        if (p.X < r || p.Y < r || p.X > Width - r || p.Y > Height - r) return true;
        foreach (ref readonly var w in Walls.AsSpan()) if (p.X > w.X - r && p.X < w.X + w.W + r && p.Y > w.Y - r && p.Y < w.Y + w.H + r) return true;
        return false;
    }

    /// <summary>Moves a circle out of any wall it overlaps.</summary>
    public Vector2 PushOut(Vector2 p, float r)
    {
        foreach (ref readonly var w in Walls.AsSpan())
        {
            // Well clear of this wall, as nearly everybody is. The margin leaves close calls to the exact test.
            if (p.X < w.X - r - .01f || p.X > w.X + w.W + r + .01f || p.Y < w.Y - r - .01f || p.Y > w.Y + w.H + r + .01f) continue;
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
        foreach (ref readonly var w in Walls.AsSpan())
        {
            float x0 = w.X - r, x1 = w.X + w.W + r, y0 = w.Y - r, y1 = w.Y + w.H + r, t0 = 0, t1 = 1;
            // A line with both ends past the same edge cannot touch the wall. The full test would say so too, but takes much longer.
            if ((a.X <= x0 && b.X <= x0) || (a.X >= x1 && b.X >= x1) || (a.Y <= y0 && b.Y <= y0) || (a.Y >= y1 && b.Y >= y1)) continue;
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

    /// <summary>The point to walk straight at right now in order to reach <paramref name="to"/>.</summary>
    public Vector2 Next(Vector2 from, Vector2 to, float r) => _ways == null || Clear(from, to, r * 0.95f) ? to : _ways.Next(this, from, to, r * 0.95f);
}
