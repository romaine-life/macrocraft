using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>One unit as a spectator sees it: no orders, no package, no rules. Spotted when the other side could see it at that moment.</summary>
public readonly record struct Dot(int Id, int Team, UnitKind Kind, Vector2 Pos, Vector2 Vel, float Hp, float Radius, bool Spotted);
/// <summary>A shot, a blow or a shell leaving the barrel, and who it went for.</summary>
public readonly record struct Blow(int By, int At, Vector2 To, bool Shell, float Flight);
public sealed record Glimpse(int Tick, Dot[] Units, Blow[] Blows)
{
    static bool Seen(EvKind k) => k is EvKind.Shot or EvKind.Melee or EvKind.ShellFired;
    static Blow Blow(in Ev e) => new(e.Unit, e.Other, e.B, e.Kind == EvKind.ShellFired, e.Value);
    public static Glimpse Of(Frame f) => new(f.Tick, f.Units.Select(u => new Dot(u.Id, u.Team, u.Kind, u.Pos, u.Vel, u.Hp, u.Radius, u.Spotted)).ToArray(), f.Events.Where(e => Seen(e.Kind)).Select(e => Blow(e)).ToArray());
    /// <summary>The same facts straight from a practice fight, without keeping a recording of it.</summary>
    public static Glimpse Of(World w)
    {
        var d = new Dot[w.Units.Count]; for (int i = 0; i < d.Length; i++) { var u = w.Units[i]; d[i] = new(u.Id, u.Team, u.Kind, u.Pos, u.Vel, u.Hp, u.S.Radius, w.Sees(1 - u.Team, u)); }
        int n = 0; foreach (var e in w.Events) if (Seen(e.Kind)) n++; var b = n == 0 ? Array.Empty<Blow>() : new Blow[n]; n = 0; foreach (var e in w.Events) if (Seen(e.Kind)) b[n++] = Blow(e); return new(w.Tick, d, b);
    }
}

/// <summary>How one kind of unit was seen to behave. Shares run from 0 to 1, and -1 means there was no chance to see it.</summary>
public sealed class Habit
{
    public int Shots { get; set; }
    /// <summary>Between shots: how much of the time it moved away from, toward, or neither: sideways, or not at all.</summary>
    public float Back { get; set; } public float Forward { get; set; } public float Side { get; set; } public float Still { get; set; }
    /// <summary>How far apart it was when it had backed off about as far as it goes.</summary>
    public float BackTo { get; set; }
    public float Nearest { get; set; } = -1; public float Weakest { get; set; } = -1; public float Together { get; set; } = -1;
    public float Dodge { get; set; } = -1; public float Ahead { get; set; } = -1;
    /// <summary>How long it usually took from one shot to the next, in reload times. A rifle that stands still reloads slowly, so this tells a side that always keeps moving from one that only looks like it.</summary>
    public float Pace { get; set; } = -1;
    /// <summary>With more than one kind of enemy in reach: how often it went for each of them.</summary>
    public Dictionary<UnitKind, float> Picks { get; set; } = new();
    /// <summary>
    /// Whether it goes to meet the other side: its share of the ground covered from when it set out until it was in view.
    /// 0 is an army that was still standing there by then, though there was time to set out. Anything that could be read either way is <see cref="Unsure"/>.
    /// </summary>
    public float Came { get; set; } = Unsure; public const float Unsure = .3f, Waits = .2f, Comes = .35f;

    /// <summary>Where it stood when the first blow fell: how far toward the other side, and how far to the left (below 0) or right of the straight way there.</summary>
    public float Along { get; set; } public float Aside { get; set; } public const float Far = 6;

    static float Mix(float old, float now, float k) => old < 0 ? now : now < 0 ? old : old + (now - old) * k;
    /// <summary>What was seen before and what was seen now, with now counting for more.</summary>
    public static Habit Blend(Habit? old, Habit now)
    {
        if (old == null || old.Shots == 0) return now; if (now.Shots == 0) return old; const float k = .7f;
        return new() { Shots = now.Shots, Back = Mix(old.Back, now.Back, k), Forward = Mix(old.Forward, now.Forward, k), Side = Mix(old.Side, now.Side, k), Still = Mix(old.Still, now.Still, k), BackTo = now.Back < .1f ? old.BackTo : old.Back < .1f ? now.BackTo : Mix(old.BackTo, now.BackTo, k), Nearest = Mix(old.Nearest, now.Nearest, k), Weakest = Mix(old.Weakest, now.Weakest, k), Together = Mix(old.Together, now.Together, k), Dodge = Mix(old.Dodge, now.Dodge, k), Ahead = Mix(old.Ahead, now.Ahead, k), Pace = Mix(old.Pace, now.Pace, k), Came = Mix(old.Came, now.Came, k), Along = old.Along + (now.Along - old.Along) * k, Aside = old.Aside + (now.Aside - old.Aside) * k, Picks = old.Picks.Keys.Union(now.Picks.Keys).ToDictionary(x => x, x => Mix(old.Picks.GetValueOrDefault(x, -1), now.Picks.GetValueOrDefault(x, -1), k)) };
    }
    /// <summary>Two rounds closer together than this look like the same way of fighting.</summary>
    public const float Alike = .6f;
    static float Off(float a, float b) => a < 0 || b < 0 ? 0 : MathF.Abs(a - b);
    /// <summary>How differently two units behave. Zero is the same.</summary>
    public static float Apart(Habit a, Habit b)
    {
        float d = Off(a.Back, b.Back) + Off(a.Forward, b.Forward) + Off(a.Side, b.Side) * .7f + Off(a.Still, b.Still) * .7f + Off(a.Nearest, b.Nearest) * .8f + Off(a.Weakest, b.Weakest) * .8f + Off(a.Together, b.Together) * .5f + Off(a.Ahead, b.Ahead) * .8f + MathF.Min(1, Off(a.Pace, b.Pace)); foreach (var (k, share) in a.Picks) if (b.Picks.TryGetValue(k, out float other)) d += MathF.Abs(share - other) * .8f / a.Picks.Count;
        if (a.Back > .12f && b.Back > .12f) d += MathF.Min(1, MathF.Abs(a.BackTo - b.BackTo) / 3); return d;
    }
}

/// <summary>
/// The only way a rival learns about the player. It keeps what a spectator could see of a finished fight and leaves the rest behind,
/// so nothing that works from it can know the player's packages, rules or orders. Whoever the rival's own units could not see at a moment does not count for that moment.
/// </summary>
public static class RivalEyes
{
    public static List<Glimpse> Watch(Recording rec) => rec.Frames.Select(Glimpse.Of).ToList();
    /// <summary>Straight through a recording, holding on to nothing.</summary>
    public static Dictionary<UnitKind, Habit> Habits(Recording rec, int team, Tuning t) { var w = new Spectator(team, t); foreach (var f in rec.Frames) w.See(Glimpse.Of(f)); return w.Habits(); }
    public static Dictionary<UnitKind, Habit> Habits(List<Glimpse> film, int team, Tuning t) { var w = new Spectator(team, t); foreach (var g in film) w.See(g); return w.Habits(); }
}

/// <summary>Watches one side of a fight as it goes by and counts what it does where the other side could see it. Only the moment before is remembered.</summary>
public sealed class Spectator(int team, Tuning t)
{
    sealed class Count { public int Shots, Back, Forward, Side, Still, Pick, Near, Weak, Mates, Same, Shells, Dodged, Lobs, Lead; public readonly List<float> Gaps = new(), Rests = new(); public readonly Dictionary<UnitKind, (int Of, int N)> Sorts = new(); }
    readonly Dictionary<UnitKind, Count> _n = new(); readonly Dictionary<int, int> _fired = new(); readonly Dictionary<int, (int At, int Tick, UnitKind Kind)> _aim = new(); readonly List<(int Victim, Vector2 From, int Lands, UnitKind Kind)> _flying = new();
    Glimpse? _first, _last; int _i = -1, _met = -1; readonly Dictionary<int, (float Mine, float Theirs)> _out = new(); /* below zero: no telling */ readonly Dictionary<int, float> _came = new(); (float Along, float Aside)? _stood; Count Of(UnitKind k) => _n.TryGetValue(k, out var c) ? c : _n[k] = new();
    static float Gap(in Dot a, in Dot b) => Vector2.Distance(a.Pos, b.Pos) - a.Radius - b.Radius;
    static int Find(Dot[] all, int id) { for (int i = 0; i < all.Length; i++) if (all[i].Id == id) return i; return -1; }

    public void See(Glimpse m)
    {
        _i++; _first ??= m; if (m.Tick % 6 == 0) Meet(m); if (_last == null) { _last = m; return; } var before = _last.Units; _last = m;
        if (_stood == null && m.Blows.Length > 0) _stood = Stood(m);
        foreach (var b in m.Blows)
        {
            int by = Find(before, b.By), at = Find(before, b.At); if (by < 0 || at < 0) continue; var u = before[by]; var v = before[at];
            if (u.Team != team) { if (b.Shell && v.Team == team) _flying.Add((v.Id, v.Pos, m.Tick + (int)(b.Flight * World.Rate), v.Kind)); continue; }
            if (!u.Spotted) continue; var c = Of(u.Kind); c.Shots++; float full = t[u.Kind].Cooldown * World.Rate; if (_fired.TryGetValue(u.Id, out int shot) && m.Tick - shot < full * 3) c.Rests.Add((m.Tick - shot) / full); _fired[u.Id] = m.Tick; if (b.Shell) { c.Lobs++; if (Vector2.Distance(b.To, v.Pos) > .5f) c.Lead++; }
            float reach = MathF.Max(t[u.Kind].Range, 1.2f) + .6f, near = float.MaxValue, weak = float.MaxValue; int choice = 0, kinds = 0;
            foreach (var e in before) if (e.Team != team) { float g = Gap(u, e); if (g > reach) continue; choice++; kinds |= 1 << (int)e.Kind; near = MathF.Min(near, g); weak = MathF.Min(weak, e.Hp); }
            if (choice > 1) { c.Pick++; if (Gap(u, v) <= near + .3f) c.Near++; if (v.Hp <= weak + .1f) c.Weak++; }
            if ((kinds & (kinds - 1)) != 0) for (int s = 0; kinds >> s != 0; s++) if ((kinds >> s & 1) != 0) { var (of, took) = c.Sorts.GetValueOrDefault((UnitKind)s); c.Sorts[(UnitKind)s] = (of + 1, took + (s == (int)v.Kind ? 1 : 0)); }
            foreach (var (id, a) in _aim) if (id != u.Id && a.Kind == u.Kind && m.Tick - a.Tick < 30) { c.Mates++; if (a.At == v.Id) c.Same++; }
            _aim[u.Id] = (v.Id, m.Tick, u.Kind);
        }
        for (int k = _flying.Count - 1; k >= 0; k--) if (_flying[k].Lands <= m.Tick)
        {
            var s = _flying[k]; _flying.RemoveAt(k); int at = Find(m.Units, s.Victim); if (at < 0 || !m.Units[at].Spotted) continue; var c = Of(s.Kind); c.Shells++; if (Vector2.Distance(m.Units[at].Pos, s.From) > .9f) c.Dodged++;
        }
        if (_i % 3 != 0) return;
        foreach (var u in m.Units)
        {
            if (u.Team != team || !u.Spotted || !_fired.TryGetValue(u.Id, out int shot) || m.Tick - shot < 3 || m.Tick - shot > t[u.Kind].Cooldown * World.Rate) continue;
            float near = 10; Vector2 foe = default; foreach (var e in m.Units) if (e.Team != team && t[e.Kind].Threat >= .3f) { float g = Gap(u, e); if (g < near) { near = g; foe = e.Pos; } } if (near >= 10) continue;
            var c = Of(u.Kind); float speed = u.Vel.Length(), toward = speed < .4f ? 0 : Vector2.Dot(u.Vel / speed, Vector2.Normalize(foe - u.Pos));
            if (toward < -.3f) { c.Back++; c.Gaps.Add(near); } else if (toward > .3f) c.Forward++; else if (speed < .4f) c.Still++; else c.Side++;
        }
    }

    public Dictionary<UnitKind, Habit> Habits()
    {
        float came = _came.Values.Where(x => x >= 0).DefaultIfEmpty(Habit.Unsure).Average(); var all = _first == null ? [] : _first.Units.Where(u => u.Team == team).Select(u => u.Kind).Distinct();
        return all.ToDictionary(k => k, k =>
        {
            var c = Of(k); float moments = MathF.Max(1, c.Back + c.Forward + c.Side + c.Still); c.Gaps.Sort(); c.Rests.Sort(); float Share(int a, int of) => of < 3 ? -1 : (float)a / of;
            return new Habit { Shots = c.Shots, Back = c.Back / moments, Forward = c.Forward / moments, Side = c.Side / moments, Still = c.Still / moments, BackTo = c.Gaps.Count == 0 ? 0 : c.Gaps[(int)(c.Gaps.Count * .8f)], Nearest = Share(c.Near, c.Pick), Weakest = Share(c.Weak, c.Pick), Together = Share(c.Same, c.Mates), Dodge = Share(c.Dodged, c.Shells), Ahead = Share(c.Lead, c.Lobs), Pace = c.Rests.Count < 3 ? -1 : c.Rests[c.Rests.Count / 2], Came = came, Along = _stood?.Along ?? 0, Aside = _stood?.Aside ?? 0, Picks = c.Sorts.Where(x => x.Value.Of >= 5).ToDictionary(x => x.Key, x => (float)x.Value.N / x.Value.Of) };
        });
    }

    /// <summary>How far everybody in view has come from where they started: along the straight way to the other side, and off to one side of it. Nothing if nobody is in view yet.</summary>
    (float Along, float Aside)? Stood(Glimpse m)
    {
        var first = _first!.Units; Vector2 Mid(bool ours) { Vector2 s = default; int n = 0; foreach (var u in first) if (u.Team == team == ours) { s += u.Pos; n++; } return n == 0 ? s : s / n; }
        var way = Mid(false) - Mid(true); if (way.Length() < 1) return null; way = Vector2.Normalize(way); Vector2 gone = default; int seen = 0; foreach (var u in m.Units) if (u.Team == team && u.Spotted && Find(first, u.Id) is >= 0 and var at) { gone += u.Pos - first[at].Pos; seen++; }
        return seen == 0 ? null : (Vector2.Dot(gone / seen, way), Vector2.Dot(gone / seen, new(-way.Y, way.X)));
    }
    /// <summary>
    /// Notices who has set out by the time the two sides can see each other, and how far each of them and the other side have gone since when it comes into view itself.
    /// From then on units left alone go for the enemy by themselves, so nothing later can be told from an order. Whoever never comes into view does not count, because it could have been anywhere.
    /// </summary>
    void Meet(Glimpse m)
    {
        var first = _first!.Units; Vector2 Mid(bool ours) { Vector2 s = default; int n = 0; foreach (var u in first) if (u.Team == team == ours) { s += u.Pos; n++; } return n == 0 ? s : s / n; }
        var way = Mid(false) - Mid(true); if (way.Length() < 1) return; way = Vector2.Normalize(way); float Gone(in Dot u) => Find(first, u.Id) is >= 0 and var at ? Vector2.Dot(u.Pos - first[at].Pos, way) : 0;
        float theirs = 0; int foes = 0; foreach (var e in m.Units) if (e.Team != team) { theirs -= Gone(e); foes++; } if (foes > 0) theirs /= foes;
        if (_met < 0)
        {
            float near = float.MaxValue, sight = 0; foreach (var u in m.Units) { sight = MathF.Max(sight, t[u.Kind].Sight); if (u.Team != team) continue; if (Gone(u) is > .4f and var gone) _out.TryAdd(u.Id, (gone, theirs)); foreach (var e in m.Units) if (e.Team != team) near = MathF.Min(near, Vector2.Distance(u.Pos, e.Pos)); }
            if (near < sight) _met = m.Tick - _first.Tick;
        }
        foreach (var u in m.Units)
        {
            if (u.Team != team || !u.Spotted || _came.ContainsKey(u.Id)) continue;
            // When the sides come into view within a few seconds there was no time to look round and give an order, so standing there says nothing yet.
            if (!_out.TryGetValue(u.Id, out var o)) { _came[u.Id] = _met >= 3.5f * World.Rate ? 0 : -1; continue; }
            float x = MathF.Max(0, Gone(u) - o.Mine), y = MathF.Max(0, theirs - o.Theirs); _came[u.Id] = x + y > 1 ? x / (x + y) : -1;
        }
    }
}
