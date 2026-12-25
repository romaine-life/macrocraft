using System.Numerics;
namespace Macrocraft.Sim;

// How units move as an army: giving ground together, gathering on the march, and flowing round one another.
// World.cs and Brain.cs only call in here.

public sealed partial class World
{
    /// <summary>The way out that squadmates nearby are taking, so a squad gives ground as one body. Longer when more of them agree, zero when there is nobody to keep to.</summary>
    Vector2 SquadWay(Unit u, ReadOnlySpan<Vector2> foes)
    {
        Vector2 mid = u.Pos, ways = default; float n = 1, with = 0;
        foreach (int k in Around(u, KeepWithin))
        {
            var o = Units[k]; if (o == u || o.Team != u.Team || !o.Alive || o.S.Building || o.Kind == UnitKind.Worker) continue;
            float d = Vector2.Distance(o.Pos, u.Pos); if (d > KeepWithin) continue;
            float w = 1 - d / (KeepWithin * 1.5f); mid += o.Pos * w; n += w;
            if (Tick - o.AwayTick < 12) { ways += o.AwayDir * w; with += w; }
        }
        if (with <= 0) return default; // nobody else is backing off, so this unit is on its own
        mid /= n; Vector2 foe = default; foreach (var f in foes) foe += f; foe /= foes.Length;
        // Straight back from the enemy, as seen from the middle of the squad, settles it when they disagree.
        var sum = ways + Dir(mid - foe) * (1.5f * with / (n - 1)); float l = sum.Length(); if (l < .3f) return default;
        // A unit that has strayed leans back towards the others as well.
        var stray = mid - u.Pos; float far = stray.Length();
        return sum / l * MathF.Min(1, l / 2) + (far > 1.5f ? stray / far * MathF.Min(.8f, (far - 1.5f) * .35f) : default);
    }
    const float KeepWithin = 7;

    /// <summary>
    /// The unit stands where it was sent. A move is over, but an attack lasts as long as there is somebody to attack, so a squad
    /// does not swap its Attack rules for its Left alone rules in the middle of a fight. It ends once no enemy has been near for a moment.
    /// </summary>
    void Reached(Unit u)
    {
        // A package change waiting for this spot has its turn now, and the attack goes on with it.
        if (u.Order.Kind == OrderKind.Attack && !u.Order.Loop && u.SinceEnemy < FightOver && !MovesOn(u)) { SwapsDue(u); if (NearestSeen(u, u.S.Sight + 2) is { } e) Engage(u, e); return; }
        Finish(u);
    }
    const float FightOver = 1.5f;
    /// <summary>Whether another place to go is waiting behind the order it has now.</summary>
    static bool MovesOn(Unit u) => u.Queue.Exists(o => o.Kind != OrderKind.Swap);

    // ---------------------------------------------------------------- where a group ends up

    /// <summary>
    /// A place for each unit round the spot it was sent to. Sent far, a squad gathers into a loose clump. Sent a short way, it keeps its rough shape.
    /// Sent to a spot inside itself, it closes up there. Left stays left and front stays front, so nobody has to cross over.
    /// </summary>
    Vector2[] Places(List<Unit> us, Vector2[] at, ref Vector2 spot, out Vector2 way)
    {
        int n = us.Count; var to = new Vector2[n]; float big = 0, area = 0; Vector2 mid = default;
        for (int i = 0; i < n; i++) { float r = us[i].S.Radius; big = MathF.Max(big, r); area += (r + Loose / 2) * (r + Loose / 2); mid += at[i] / n; }
        spot = Map.PushOut(spot, big); way = Dir(spot - mid); if (n == 1) { to[0] = Map.PushOut(spot, us[0].S.Radius); return to; }
        float wide = 0; var from = new float[n]; var order = new int[n]; for (int i = 0; i < n; i++) { from[i] = Vector2.Distance(at[i], mid); order[i] = i; wide = MathF.Max(wide, from[i]); }
        float trip = Vector2.Distance(mid, spot), round = MathF.Sqrt(area / .8f), gather = trip < wide + .6f ? 1 : Math.Clamp((trip - wide) / (6 + wide), 0, 1);
        // Those nearest the middle now get the innermost places. A little disorder keeps parade-ground rows from surviving the march.
        Array.Sort(order, (a, b) => from[a] != from[b] ? from[a].CompareTo(from[b]) : us[a].Id.CompareTo(us[b].Id));
        for (int k = 0; k < n; k++) { int i = order[k]; var o = at[i] - mid; float odd = us[i].Id * .618034f % 1 - .5f; to[i] = Vector2.Lerp(o, Rotate(Dir(o), odd * .5f) * (round * MathF.Sqrt((k + .5f + odd) / n)), gather); }
        // Friends already standing there keep their places, and so do buildings.
        var there = new List<Unit>(); foreach (var o in Units) if (o.Alive && (o.S.Building || (o.Team == us[0].Team && o.MoveTo == null && o.Order.Kind is OrderKind.Idle or OrderKind.Hold)) && Vector2.Distance(o.Pos, spot) < round + o.S.Radius + 1.5f && !us.Contains(o)) there.Add(o);
        for (int pass = 0; pass < 14; pass++)
        {
            // Close the holes, except right at the end, when only bodies that still touch are moved apart.
            if (pass < 10) for (int i = 0; i < n; i++) to[i] *= 1 - .05f * gather;
            for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++)
            {
                var d = to[j] - to[i]; float min = us[i].S.Radius + us[j].S.Radius + Loose + (us[i].Id * 7 + us[j].Id * 13) % 5 * .035f, l2 = d.LengthSquared(); if (l2 >= min * min) continue;
                float l = MathF.Sqrt(l2); var push = (l < 1e-4f ? Rotate(new(1, 0), us[i].Id) : d / l) * ((min - l) * .5f); to[i] -= push; to[j] += push;
            }
            foreach (var o in there) for (int i = 0; i < n; i++) { var d = spot + to[i] - o.Pos; float min = us[i].S.Radius + o.S.Radius + Loose, l = d.Length(); if (l < min) to[i] += (l < 1e-4f ? Rotate(new(1, 0), us[i].Id) : d / l) * (min - l); }
            if (Map.Walls.Length > 0 || pass == 13) for (int i = 0; i < n; i++) { var p = Map.PushOut(spot + to[i], us[i].S.Radius); if (Map.Walls.Length > 0 && !Map.Clear(spot, p, .1f)) p = Vector2.Lerp(p, spot, .35f); to[i] = p - spot; }
        }
        for (int i = 0; i < n; i++) to[i] = Map.PushOut(spot + to[i], us[i].S.Radius);
        return to;
    }
    /// <summary>The room left between bodies in a gathered squad.</summary>
    const float Loose = .1f;

    void Walk(Unit u)
    {
        ref var o = ref u.Order; float d = Vector2.Distance(u.Pos, o.Point);
        if (d < .12f || Settled(u, d)) { Reached(u); return; }
        // On the way to somewhere else a squad flows past a waypoint: near enough for the crowd that shares it counts as there.
        if (d < 3 && MovesOn(u)) { int with = 0; foreach (var m in Units) if (m.Team == u.Team && m.Order.Group == o.Group && m.Order.Kind == o.Kind) with++; if (d < u.S.Radius * 1.2f * MathF.Sqrt(with)) { Finish(u); return; } }
        // Close enough, and leaning on a friend who has already stopped: call it arrived.
        if (d < 2.6f && (o.Way == default || Tick - u.NearTick > 9))
            foreach (int k in Around(u, .08f))
                if (Units[k] is var m && m != u && m.Team == u.Team && m.MoveTo == null && m.Order.Kind is OrderKind.Idle or OrderKind.Attack && Gap(u, m) < .08f && (o.Way != default || Vector2.Distance(m.Pos, o.Point) < d)) { Reached(u); return; }
        u.MoveTo = o.Point; if (o.Way == default) return;
        // Everyone goes round a wall by the same way: the one that leads to the clicked spot.
        if (Map.Walls.Length > 0 && !Map.Clear(u.Pos, o.Point, u.S.Radius * .95f)) { u.MoveTo = o.Spot; return; }
        // In the open, a squad draws together early on its way instead of only at the end.
        float left = Vector2.Dot(o.Point - u.Pos, o.Way), look = Math.Clamp(left * .25f, 3.5f, 9); if (left < look + 1) return;
        var lane = o.Point - o.Way * (left - look); if (Map.Walls.Length == 0 || Map.Clear(u.Pos, lane, u.S.Radius * .95f)) u.MoveTo = lane;
    }

    // ---------------------------------------------------------------- flowing round one another

    /// <summary>Turns a unit's way just enough to pass whoever is in front of it: slower friends, friends who stand and shoot, another squad crossing.</summary>
    Vector2 Steer(Unit u, Vector2 dir, float dist, ref float pace)
    {
        const float Ahead = .9f; Span<Vector2> at = stackalloc Vector2[Near], going = stackalloc Vector2[Near]; Span<float> size = stackalloc float[Near], soft = stackalloc float[Near], slack = stackalloc float[Near]; int n = 0; float look = pace * Ahead;
        // On the march, whoever is ahead of its place in the squad takes it a little easier, so the squad closes up on the way. Never with an enemy about.
        bool march = u.Order.Way != default && u.SinceEnemy > 1 && u.Order.Kind is OrderKind.Move or OrderKind.Attack; float mine = march ? Vector2.Dot(u.Order.Point - u.Prev, u.Order.Way) : 0, lead = 0; int mates = 0;
        foreach (int i in _moving.Near(u.Prev, u.S.Radius + MathF.Max(6, look * 1.6f)))
        {
            var o = Units[i]; if (march && o != u && o.Order.Group == u.Order.Group && o.MoveTo != null) { lead += Vector2.Dot(o.Order.Point - o.Prev, u.Order.Way) - mine; mates++; }
            // Kegs do not go round enemies: rolling into the middle of them is the point.
            if (o == u || (Ghost(u) && Ghost(o) && u.Team == o.Team) || (o.Team != u.Team && u.Kind == UnitKind.Keg) || (u.Fire == null && o.Id == u.Target && u.Order.Kind != OrderKind.Move)) continue;
            var r = o.Prev - u.Prev; float reach = u.S.Radius + o.S.Radius, l2 = r.LengthSquared(), far = reach + look * 1.6f; if (l2 > far * far || Vector2.Dot(r, dir) < -reach * .5f) continue;
            // Somebody who sets off just now counts as already on the way, so a squad starts as one.
            var v = o.MoveTo is not { } goes || o.Phase == Phase.Windup ? default : o.Was != default ? o.Was : Dir(goes - o.Prev) * o.S.Speed;
            // Only the nearest few matter in a crowd.
            int k = n < Near ? n++ : Near - 1; if (k == Near - 1 && n == Near && at[k] != default && at[k].LengthSquared() < l2) continue;
            for (; k > 0 && at[k - 1].LengthSquared() > l2; k--) { at[k] = at[k - 1]; going[k] = going[k - 1]; size[k] = size[k - 1]; soft[k] = soft[k - 1]; slack[k] = slack[k - 1]; }
            // Friends with nothing to do can be nudged aside; those who fight cannot.
            at[k] = r; going[k] = v; size[k] = reach + (o.Team == u.Team ? .03f : .08f); soft[k] = o.Team == u.Team && v == default && o.Fire == null && o.Phase == Phase.Ready && o.Order.Kind == OrderKind.Idle && !o.S.Building ? .45f : 1;
            // Someone from the same squad who is only a little slower is followed, not overtaken.
            slack[k] = o.Team == u.Team && o.Order.Group == u.Order.Group && v != default ? .3f * pace : 0;
        }
        if (mates > 0 && mine > 3) pace *= 1 - Math.Clamp(lead / mates * .12f, 0, .12f);
        if (n == 0) return dir;
        float Blocked(Vector2 d, float speed, Span<Vector2> at, Span<Vector2> going, Span<float> size, Span<float> soft, Span<float> slack)
        {
            float worst = 0;
            for (int i = 0; i < n; i++)
            {
                var v = d * speed - going[i]; float b = Vector2.Dot(at[i], v), far = at[i].LengthSquared(), c = far - size[i] * size[i]; if (b <= 0 || b < slack[i] * MathF.Sqrt(far)) continue;
                float a = v.LengthSquared(), t; if (c <= 0) { if (b < .12f * MathF.Sqrt(far)) continue; t = 0; } else { float q = b * b - a * c; if (q < 0) continue; t = (b - MathF.Sqrt(q)) / a; }
                if (t * speed > dist + .1f) continue; if (t < Ahead) worst = MathF.Max(worst, (1 - t / Ahead) * soft[i]);
            }
            return worst;
        }
        float now = Blocked(dir, pace, at, going, size, soft, slack); if (now <= 0) { return dir; }
        ref var f = ref u.Feet; int side = Tick - f.SideTick < 20 ? f.Side : 0; float best = now * 1.7f, was = now; var way = dir; int took = 0;
        for (int k = 1; k <= 4; k++) for (int s = -1; s <= 1; s += 2)
        {
            float a = k * .42f; var d = Rotate(dir, a * s); if (Map.Walls.Length > 0 && Map.Blocked(u.Pos + d * .5f, u.S.Radius * .9f)) continue;
            float hit = Blocked(d, pace, at, going, size, soft, slack), cost = hit * 1.7f + (1 - MathF.Cos(a)) * .9f + (side != 0 && side != s ? .25f : 0) + (s < 0 ? .02f : 0);
            if (cost < best - 1e-4f) { best = cost; way = d; took = s; was = hit; }
        }
        if (took != 0) { f.Side = took; f.SideTick = Tick; }
        // Nowhere to go: ease off rather than shove.
        if (was > .8f) pace *= 1 - (was - .8f) * 2.5f;
        return way;
    }
    const int Near = 12;

    // ---------------------------------------------------------------- a place to fight from

    /// <summary>
    /// The way to where the unit can hit its target. If friends already fight from there, the nearest free place beside them:
    /// shooters line up along the edge of their reach, so the line bends into an arc, and melee units find an open side.
    /// </summary>
    Vector2 WayIn(Unit u, Unit t)
    {
        bool melee = u.S.Range < 2; float hit = melee ? u.S.Range * .5f : u.S.Range - .1f, ring = u.S.Radius + t.S.Radius + hit; var rel = u.Pos - t.Pos; ref var f = ref u.Feet; if (rel.Length() > ring + 5 || u.Kind == UnitKind.Keg) return t.Pos;
        if (f.PostOf == t.Id && Tick - f.PostTick < 5) return f.Post == default ? t.Pos : t.Pos + f.Post;
        var was = f.PostOf == t.Id && Tick - f.PostTick < 15 ? f.Post : default; f.PostOf = t.Id; f.PostTick = Tick; f.Post = default;
        // Friends who stand and fight keep their places. A place that a friend is walking to is taken as well, unless this unit is nearer to it.
        var mine = t.Pos + Dir(rel) * ring; f.PostAt = mine;
        Span<Vector2> at = stackalloc Vector2[48]; Span<float> size = stackalloc float[48]; int n = 0;
        foreach (int k in Around(u, 14))
        {
            var o = Units[k]; if (o == u || o.Team != u.Team || !o.Alive || n == 48) continue;
            bool stands = o.MoveTo == null || o.Fire != null || o.Phase != Phase.Ready; if (!stands && Tick - o.Feet.PostTick > 6) continue; var p = stands ? o.Pos : o.Feet.PostAt;
            if (!stands) { float his = Vector2.Distance(o.Pos, p), my = Vector2.Distance(u.Pos, p); if (his > my + .2f || (his > my - .2f && o.Id > u.Id)) continue; }
            at[n] = p; size[n++] = u.S.Radius + o.S.Radius + .03f;
        }
        if (n == 0) return t.Pos;
        // Whoever simply goes for the nearest enemy may fight from anywhere along the line. A chosen target has to be in reach.
        Span<Vector2> foe = stackalloc Vector2[12]; Span<float> reach = stackalloc float[12]; int m = 0; foe[m] = t.Pos; reach[m++] = ring; float gap = Gap(u, t);
        if (!melee) { foreach (var e in _seen[u.Team]) { if (e == t || !e.Alive) continue; float g = Gap(u, e); if (g < gap - .5f) { m = 1; break; } if (m < 12 && g < u.S.Range + 6) { foe[m] = e.Pos; reach[m++] = u.S.Radius + e.S.Radius + hit; } } }
        static bool Free(Vector2 p, ReadOnlySpan<Vector2> at, ReadOnlySpan<float> size) { for (int i = 0; i < at.Length; i++) if (Vector2.DistanceSquared(p, at[i]) < size[i] * size[i]) return false; return true; }
        if (Free(mine, at[..n], size[..n])) return t.Pos;
        float best = 99; Vector2 to = default, front = Dir(rel);
        // Left to themselves, melee units fill the near half of their target. Going all the way round it is what Encircle is for.
        if (melee) { for (int i = 0; i < n; i++) { var o = at[i] - t.Pos; if (MathF.Abs(o.Length() - ring) < size[i] * .6f) front += Dir(o); } front = Dir(front); }
        for (int i = 0; i < n; i++) for (int s = -1; s <= 1; s += 2)
        {
            // Right beside this friend, then out or in to the edge of reach.
            int e = 0; float ed = float.MaxValue; for (int k = 0; k < m; k++) { float d = Vector2.Distance(at[i], foe[k]) - reach[k]; if (d < ed) { ed = d; e = k; } }
            var o = at[i] - foe[e]; float r = o.Length(); if (r < .01f || MathF.Abs(r - reach[e]) >= size[i]) continue;
            float c = (reach[e] * reach[e] + r * r - size[i] * size[i]) / (2 * reach[e] * r); if (c >= 1) continue;
            var p = foe[e] + Rotate(o / r, (MathF.Acos(MathF.Max(-1, c)) + .02f) * s) * reach[e];
            // In front of the line, or too far to go: no.
            bool ahead = melee && Vector2.Dot(Dir(p - t.Pos), front) < NearHalf; for (int k = 0; k < m && !ahead; k++) ahead = k != e && Vector2.Distance(p, foe[k]) < reach[k] - .25f; if (ahead) continue;
            float cost = Vector2.Distance(p, u.Pos); if (melee) cost += MathF.Abs(Turned(p - t.Pos, rel)) * ring; if (was != default) cost += Vector2.Distance(p, t.Pos + was) * .3f; if (cost >= best || !Free(p, at[..n], size[..n])) continue;
            if (Map.Blocked(p, u.S.Radius) || (Map.Walls.Length > 0 && !Map.Clear(p, foe[e], 0))) continue;
            best = cost; to = p;
        }
        if (to == default || best > 12) return t.Pos;
        f.Post = to - t.Pos; f.PostAt = to; return to;
    }
    const float NearHalf = .2f;
    static float Turned(Vector2 a, Vector2 from) => Wrap(MathF.Atan2(a.Y, a.X) - MathF.Atan2(from.Y, from.X));
}

/// <summary>What a unit remembers about its own walking.</summary>
public struct Footing
{
    /// <summary>The side it last passed somebody on, so it does not dither between two ways round.</summary>
    public int Side, SideTick;
    /// <summary>The place it wants to fight from, seen from its target.</summary>
    public Vector2 Post; public int PostOf, PostTick;
    /// <summary>Where on the ground that is, for its friends to keep clear of.</summary>
    public Vector2 PostAt;
    /// <summary>The side of its target it has chosen to go round to.</summary>
    public float Way; public int WayTo, WayTick;
}

public sealed partial class Unit
{
    public Footing Feet;
    /// <summary>How it moved on the last step.</summary>
    public Vector2 Was;
}
