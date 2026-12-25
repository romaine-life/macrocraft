using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>
/// Ways round one set of walls. They depend on the walls and nothing else, so every fight on the same ground shares what any of them has worked out,
/// and which one got there first cannot change a result.
/// </summary>
sealed class Ways
{
    readonly int _cw, _ch; readonly bool[] _solid;
    /// <summary>For each cell, which of the eight around it can be stepped to. One bit each, in reading order.</summary>
    readonly byte[] _steps;
    static readonly int[] Dx = [-1, 0, 1, -1, 1, -1, 0, 1], Dy = [-1, -1, -1, 0, 0, 1, 1, 1];
    static readonly float[] Far = [1.41421f, 1f, 1.41421f, 1f, 1f, 1.41421f, 1f, 1.41421f];
    readonly int[] _by = new int[8];
    /// <summary>The nearest open cell to each cell, plus one. Zero is not worked out yet.</summary>
    readonly int[] _open;

    Ways(float width, float height, Wall[] walls)
    {
        _cw = (int)MathF.Ceiling(width / Map.Cell); _ch = (int)MathF.Ceiling(height / Map.Cell); int n = _cw * _ch; _solid = new bool[n]; _steps = new byte[n]; _open = new int[n]; _known = new byte[]?[n]; _order = new int[Math.Max(64, Memory / n)];
        const float pad = 0.42f;
        for (int y = 0; y < _ch; y++) for (int x = 0; x < _cw; x++)
        {
            var p = Center(x, y); foreach (var w in walls) if (p.X > w.X - pad && p.X < w.X + w.W + pad && p.Y > w.Y - pad && p.Y < w.Y + w.H + pad) { _solid[y * _cw + x] = true; break; }
        }
        for (int k = 0; k < 8; k++) _by[k] = Dy[k] * _cw + Dx[k];
        for (int y = 0; y < _ch; y++) for (int x = 0; x < _cw; x++) for (int k = 0; k < 8; k++)
        {
            int nx = x + Dx[k], ny = y + Dy[k]; if (nx < 0 || ny < 0 || nx >= _cw || ny >= _ch || _solid[ny * _cw + nx]) continue;
            // No cutting corners.
            if (Dx[k] != 0 && Dy[k] != 0 && (_solid[y * _cw + nx] || _solid[ny * _cw + x])) continue; _steps[y * _cw + x] |= (byte)(1 << k);
        }
    }

    static Vector2 Center(int x, int y) => new((x + .5f) * Map.Cell, (y + .5f) * Map.Cell);
    int CellOf(Vector2 p) => Math.Clamp((int)(p.Y / Map.Cell), 0, _ch - 1) * _cw + Math.Clamp((int)(p.X / Map.Cell), 0, _cw - 1);

    int NearestOpen(int c)
    {
        if (!_solid[c]) return c; if (_open[c] > 0) return _open[c] - 1;
        int cx = c % _cw, cy = c / _cw, best = -1;
        for (int r = 1; r < Math.Max(_cw, _ch) && best < 0; r++)
        {
            int bd = int.MaxValue;
            for (int y = Math.Max(0, cy - r); y <= Math.Min(_ch - 1, cy + r); y++) for (int x = Math.Max(0, cx - r); x <= Math.Min(_cw - 1, cx + r); x++)
            {
                int k = y * _cw + x; if (_solid[k]) continue;
                int d = (x - cx) * (x - cx) + (y - cy) * (y - cy); if (d < bd) { bd = d; best = k; }
            }
        }
        if (best < 0) best = c; _open[c] = best + 1; return best;
    }

    /// <summary>The point to walk straight at right now, when there is a wall on the straight line to <paramref name="to"/>.</summary>
    public Vector2 Next(Map map, Vector2 from, Vector2 to, float r)
    {
        int goal = NearestOpen(CellOf(to)), c = NearestOpen(CellOf(from)), x = c % _cw, y = c / _cw; var best = Center(x, y);
        // With no open ground anywhere there is only one step that could help.
        if (_solid[goal]) return c != goal && (Math.Abs(goal % _cw - x) + Math.Abs(goal / _cw - y)) == 1 ? Center(goal % _cw, goal / _cw) : best;
        var way = Way(goal, c);
        // Follow the way and aim at the farthest cell still in a straight line.
        for (int i = 0; i < 40; i++)
        {
            int k = way[c]; if (k >= Here) break;
            c += _by[k]; x += Dx[k]; y += Dy[k]; var p = Center(x, y);
            if (i > 0 && !map.Clear(from, p, r)) break;
            best = p;
        }
        return best;
    }

    // ---------------------------------------------------------------- finding the ways to one goal

    /// <summary>What stands in a way besides a direction: go no farther from here, or not looked at.</summary>
    const byte Here = 8, Unknown = 9;
    /// <summary>For each goal, the direction to step in from every cell that has been asked about, and from all cells nearer than those.</summary>
    readonly byte[]?[] _known;
    // The oldest ways are forgotten once they take up this many bytes.
    const int Memory = 24 << 20; readonly int[] _order; int _added;

    byte[] Way(int goal, int from)
    {
        var way = Volatile.Read(ref _known[goal]); if (way != null && way[from] != Unknown) return way;
        // The first time only as far as needed. If somebody asks from farther out, the whole map.
        bool all = way != null; way = Explore(goal, all ? -1 : from); Volatile.Write(ref _known[goal], way);
        if (!all) { int old = Interlocked.Exchange(ref _order[(uint)Interlocked.Increment(ref _added) % (uint)_order.Length], goal + 1); if (old != 0 && old != goal + 1) Volatile.Write(ref _known[old - 1], null); }
        return way;
    }

    sealed class Scratch { public float[] Dist = []; public readonly int[][] Ring = [new int[256], new int[256], new int[256]]; public readonly int[] Count = new int[3]; public int[] Done = []; }
    [ThreadStatic] static Scratch? _scratch;

    /// <summary>
    /// Spreads out from the goal over open ground, then notes for each cell which neighbour is nearest to the goal.
    /// Every step is at least 1 long, so cells whose distances have the same whole part cannot shorten each other's way. They can be taken in any order,
    /// which needs no sorting and still finds exactly the shortest distances.
    /// </summary>
    byte[] Explore(int goal, int until)
    {
        var s = _scratch ??= new(); int n = _solid.Length; if (s.Dist.Length < n) { s.Dist = new float[n]; s.Done = new int[n]; }
        var dist = s.Dist.AsSpan(0, n); dist.Fill(float.MaxValue); var way = new byte[n]; way.AsSpan().Fill(Unknown); var done = s.Done; int seen = 0; var by = _by; var far = Far; var count = s.Count; Array.Clear(count);
        dist[goal] = 0; s.Ring[0][0] = goal; count[0] = 1; int last = int.MaxValue;
        for (int whole = 0; whole <= last; whole++)
        {
            int at = whole % 3; if (count[at] == 0) { if (count[(at + 1) % 3] == 0 && count[(at + 2) % 3] == 0) break; continue; }
            for (int i = 0; i < count[at]; i++)
            {
                // A cell is listed again each time a shorter way to it turns up. Only the first turn counts, which is the shortest.
                int c = s.Ring[at][i]; if (way[c] != Unknown) continue; way[c] = Here; done[seen++] = c; if (c == until) last = whole + 1; float d = dist[c]; int m = _steps[c];
                while (m != 0)
                {
                    int k = BitOperations.TrailingZeroCount(m); m &= m - 1; int o = c + by[k]; float nd = d + far[k]; if (!(nd < dist[o])) continue;
                    dist[o] = nd; int b = (int)nd % 3; ref var ring = ref s.Ring[b]; if (count[b] == ring.Length) Array.Resize(ref ring, ring.Length * 2); ring[count[b]++] = o;
                }
            }
            count[at] = 0;
        }
        for (int i = 0; i < seen; i++)
        {
            int c = done[i], best = Here, m = _steps[c]; float bd = dist[c];
            while (m != 0) { int k = BitOperations.TrailingZeroCount(m); m &= m - 1; float d = dist[c + by[k]]; if (d < bd) { bd = d; best = k; } }
            way[c] = (byte)best;
        }
        if (until < 0 || way[until] == Unknown) for (int c = 0; c < n; c++) if (way[c] == Unknown) way[c] = Here; // cannot be reached from the goal at all
        return way;
    }

    // ---------------------------------------------------------------- sharing

    /// <summary>The grounds most recently fought on. A hunt goes round and round the campaign, so this has to hold all of its walled fights.</summary>
    const int Most = 12; static readonly List<(float W, float H, Wall[] Walls, Ways Ways)> Recent = new();
    public static Ways For(float w, float h, Wall[] walls)
    {
        lock (Recent)
        {
            int at = Recent.FindIndex(k => k.W == w && k.H == h && k.Walls.AsSpan().SequenceEqual(walls)); var x = at >= 0 ? Recent[at] : (W: w, H: h, Walls: walls.ToArray(), Ways: new Ways(w, h, walls));
            if (at >= 0) Recent.RemoveAt(at); else if (Recent.Count >= Most) Recent.RemoveAt(0); Recent.Add(x); return x.Ways;
        }
    }
}
