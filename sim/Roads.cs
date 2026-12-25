using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>
/// The roads on a table are the ways the enemy will take: from where they come in, round the walls, to you or your gate, and the way of anybody who is walked home.
/// Nothing else gets a road, so a road always tells the player something, and an ambush has none.
/// </summary>
public static class Roads
{
    const int Most = 5; const float Aside = 1;

    /// <summary>Each road as points along it, the busiest first. The same fight always gets the same roads.</summary>
    public static Vector2[][] Of(Scenario s)
    {
        var map = new Map(s.Width, s.Height, s.Walls); var ways = new List<(List<Vector2> Way, float Busy)>();
        foreach (var q in s.Squads)
        {
            var from = new Vector2(q.X, q.Y); if (q.March is { } m) ways.Add((Walk(map, from, m), 99));
            else if (q.Team == 1 && q.Attack is { } to && q.Kind.IsSoldier() && q.Kind != UnitKind.Decoy) ways.Add((Walk(map, from, to), q.Count));
        }
        // In a skirmish nobody has set out yet, but there is only one way they will come.
        if (s.FullBase && s.Squads.Find(q => q.Team == 1 && q.Kind == UnitKind.Depot) is { } theirs && s.Squads.Find(q => q.Team == 0 && q.Kind == UnitKind.Depot) is { } ours) ways.Add((Walk(map, new(theirs.X, theirs.Y), new Vector2(ours.X, ours.Y)), 1));
        var made = new List<List<Vector2>>();
        foreach (var (whole, _) in ways.OrderByDescending(x => x.Busy))
        {
            var way = whole; if (made.Count == Most || way.Count < 4) continue; bool Known(Vector2 p, float r) => made.Exists(o => o.Exists(x => Vector2.DistanceSquared(x, p) < r * r));
            // Whoever walks nearly the same way uses the road that is there. Otherwise it is a road of its own as far as the place where the two meet.
            if (way.Count(p => Known(p, 5)) > way.Count * .6f) continue; int end = way.Count; while (end > 4 && Known(way[end - 1], 2.5f) && Known(way[end - 2], 2.5f)) end--; way = way.GetRange(0, Math.Min(way.Count, end + 2)); ComeIn(map, way); made.Add(way);
        }
        return made.Select(w => w.ToArray()).ToArray();
    }

    static List<Vector2> Walk(Map map, Vector2 at, params Vector2[] stops)
    {
        var way = new List<Vector2> { at };
        foreach (var to in stops) for (int i = 0; i < 400 && Vector2.Distance(at, to) > .8f; i++) { var d = map.Next(at, to, Aside) - at; float l = d.Length(); if (l < .001f) break; way.Add(at = map.PushOut(at + d / l * MathF.Min(l, .8f), Aside * .9f)); }
        return way;
    }

    /// <summary>They came from somewhere: the road starts at the edge of the table, if that is near and nothing stands in between.</summary>
    static void ComeIn(Map map, List<Vector2> way)
    {
        var back = way[0] - way[Math.Min(6, way.Count - 1)]; if (back.LengthSquared() < .01f) return; back /= back.Length(); var out_ = new List<Vector2>();
        for (float t = .8f; t < 14; t += .8f) { var p = way[0] + back * t; if (p.X < -.5f || p.Y < -.5f || p.X > map.Width + .5f || p.Y > map.Height + .5f) { out_.Reverse(); way.InsertRange(0, out_); return; } if (p.X > 1 && p.Y > 1 && p.X < map.Width - 1 && p.Y < map.Height - 1 && map.Blocked(p, .6f)) return; out_.Add(p); }
    }
}
