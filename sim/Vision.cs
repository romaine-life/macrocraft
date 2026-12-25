using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>
/// Which ground one side can see, on a fine grid, by the rule the units themselves use: within sight, and no wall between.
/// Worked out from recorded frames, so a replay shows exactly what the fight showed.
/// </summary>
public sealed class Vision
{
    /// <summary>Cells per unit of ground, and how many units wide the edge of sight is.</summary>
    public const int Res = 2; const float Edge = 1.2f;
    public readonly int W, H, Side;
    /// <summary>1 where somebody sees the ground, 0 where nobody does, a half exactly at the edge of sight.</summary>
    public readonly float[] Seen;
    /// <summary>The first tick each cell was seen, so that going back in time also forgets.</summary>
    public readonly int[] First;
    readonly Map _map; readonly float[] _tmp; readonly bool[] _rock; readonly int[] _rocks;

    public Vision(float width, float height, Wall[] walls, int side = 0)
    {
        Side = side; W = (int)MathF.Ceiling(width * Res); H = (int)MathF.Ceiling(height * Res); _map = new(width, height, walls); Seen = new float[W * H]; _tmp = new float[W * H]; First = new int[W * H]; Array.Fill(First, int.MaxValue); _rock = new bool[W * H];
        for (int c = 0; c < _rock.Length; c++) { var p = Center(c); foreach (var w in walls) if (p.X > w.X && p.X < w.X + w.W && p.Y > w.Y && p.Y < w.Y + w.H) _rock[c] = true; }
        _rocks = Enumerable.Range(0, _rock.Length).Where(c => _rock[c]).ToArray();
    }
    Vector2 Center(int c) => new((c % W + .5f) / Res, (c / W + .5f) / Res);

    /// <summary>Works out what is seen in this frame, and remembers it.</summary>
    public void Look(Frame f)
    {
        Array.Clear(Seen); bool walls = _map.Walls.Length > 0;
        foreach (var u in f.Units)
        {
            if (u.Team != Side) continue; float r = u.Sight + Edge / 2, r2 = r * r;
            int x0 = Math.Max(0, (int)((u.Pos.X - r) * Res)), x1 = Math.Min(W - 1, (int)((u.Pos.X + r) * Res)), y0 = Math.Max(0, (int)((u.Pos.Y - r) * Res)), y1 = Math.Min(H - 1, (int)((u.Pos.Y + r) * Res));
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
            {
                int c = y * W + x; if (Seen[c] >= 1 || _rock[c]) continue; var p = new Vector2((x + .5f) / Res, (y + .5f) / Res); float d2 = Vector2.DistanceSquared(p, u.Pos); if (d2 > r2) continue;
                float v = Math.Clamp((u.Sight - MathF.Sqrt(d2)) / Edge + .5f, 0, 1); if (v > Seen[c] && (!walls || _map.Clear(u.Pos, p, 0))) Seen[c] = v;
            }
        }
        // The near side of a wall is as visible as the ground at its foot.
        for (int pass = 0; pass < 3; pass++)
        {
            foreach (int c in _rocks) { int x = c % W, y = c / W; float m = Seen[c]; if (x > 0) m = MathF.Max(m, Seen[c - 1]); if (x < W - 1) m = MathF.Max(m, Seen[c + 1]); if (y > 0) m = MathF.Max(m, Seen[c - W]); if (y < H - 1) m = MathF.Max(m, Seen[c + W]); _tmp[c] = m; }
            foreach (int c in _rocks) Seen[c] = _tmp[c];
        }
        Soften(Seen, _tmp, W, H); for (int c = 0; c < First.Length; c++) if (Seen[c] >= .5f && f.Tick < First[c]) First[c] = f.Tick;
    }
    /// <summary>Forget whatever was first seen after this moment, when a fight is taken over from a replay.</summary>
    public void Forget(int after) { for (int c = 0; c < First.Length; c++) if (First[c] > after) First[c] = int.MaxValue; }

    /// <summary>How well a point is seen, from 0 to 1.</summary>
    public float At(Vector2 p) => Seen[Math.Clamp((int)(p.Y * Res), 0, H - 1) * W + Math.Clamp((int)(p.X * Res), 0, W - 1)];

    /// <summary>One light blur along each axis, which rounds the steps of the grid off the shadows behind walls.</summary>
    static void Soften(float[] a, float[] t, int w, int h)
    {
        for (int y = 0; y < h; y++) { int o = y * w; t[o] = a[o]; t[o + w - 1] = a[o + w - 1]; for (int x = 1; x < w - 1; x++) t[o + x] = (a[o + x - 1] + 2 * a[o + x] + a[o + x + 1]) * .25f; }
        for (int x = 0; x < w; x++) { a[x] = t[x]; a[(h - 1) * w + x] = t[(h - 1) * w + x]; }
        for (int y = 1; y < h - 1; y++) for (int o = y * w, e = o + w; o < e; o++) a[o] = (t[o - w] + 2 * t[o] + t[o + w]) * .25f;
    }
}
