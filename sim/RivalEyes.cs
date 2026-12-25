using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>One unit as a spectator sees it: no orders, no package, no rules.</summary>
public readonly record struct Dot(int Id, int Team, UnitKind Kind, Vector2 Pos, Vector2 Vel, float Hp, float Radius);
/// <summary>A shot, a blow or a shell leaving the barrel, and who it went for.</summary>
public readonly record struct Blow(int By, int At, Vector2 To, bool Shell, float Flight);
public sealed record Glimpse(int Tick, Dot[] Units, Blow[] Blows);

/// <summary>How one kind of unit was seen to behave. Shares run from 0 to 1, and -1 means there was no chance to see it.</summary>
public sealed class Habit
{
    public int Shots { get; set; }
    /// <summary>Between shots: how much of the time it moved away from, toward, or not at all.</summary>
    public float Back { get; set; } public float Forward { get; set; } public float Still { get; set; }
    /// <summary>How far apart it was when it had backed off about as far as it goes.</summary>
    public float BackTo { get; set; }
    public float Nearest { get; set; } = -1; public float Weakest { get; set; } = -1; public float Together { get; set; } = -1;
    public float Dodge { get; set; } = -1; public float Ahead { get; set; } = -1;
    /// <summary>Of the ground covered before the sides met, how much was covered by this side.</summary>
    public float Came { get; set; } = .5f;

    static float Mix(float old, float now, float k) => old < 0 ? now : now < 0 ? old : old + (now - old) * k;
    /// <summary>What was seen before and what was seen now, with now counting for more.</summary>
    public static Habit Blend(Habit? old, Habit now)
    {
        if (old == null || old.Shots == 0) return now; if (now.Shots == 0) return old; const float k = .7f;
        return new() { Shots = now.Shots, Back = Mix(old.Back, now.Back, k), Forward = Mix(old.Forward, now.Forward, k), Still = Mix(old.Still, now.Still, k), BackTo = now.Back < .1f ? old.BackTo : old.Back < .1f ? now.BackTo : Mix(old.BackTo, now.BackTo, k), Nearest = Mix(old.Nearest, now.Nearest, k), Weakest = Mix(old.Weakest, now.Weakest, k), Together = Mix(old.Together, now.Together, k), Dodge = Mix(old.Dodge, now.Dodge, k), Ahead = Mix(old.Ahead, now.Ahead, k), Came = Mix(old.Came, now.Came, k) };
    }
    static float Off(float a, float b) => a < 0 || b < 0 ? 0 : MathF.Abs(a - b);
    /// <summary>How differently two units behave. Zero is the same.</summary>
    public static float Apart(Habit a, Habit b)
    {
        float d = Off(a.Back, b.Back) + Off(a.Forward, b.Forward) + Off(a.Still, b.Still) * .7f + Off(a.Nearest, b.Nearest) * .8f + Off(a.Weakest, b.Weakest) * .8f + Off(a.Together, b.Together) * .5f + Off(a.Ahead, b.Ahead) * .8f;
        if (a.Back > .12f && b.Back > .12f) d += MathF.Min(1, MathF.Abs(a.BackTo - b.BackTo) / 3); return d;
    }
}

/// <summary>
/// The only way a rival learns about the player. It keeps what a spectator could see of a finished fight and leaves the rest behind,
/// so nothing that works from it can know the player's packages, rules or orders.
/// </summary>
public static class RivalEyes
{
    public static List<Glimpse> Watch(Recording rec) => rec.Frames.Select(f => new Glimpse(f.Tick,
        f.Units.Select(u => new Dot(u.Id, u.Team, u.Kind, u.Pos, u.Vel, u.Hp, u.Radius)).ToArray(),
        f.Events.Where(e => e.Kind is EvKind.Shot or EvKind.Melee or EvKind.ShellFired).Select(e => new Blow(e.Unit, e.Other, e.B, e.Kind == EvKind.ShellFired, e.Value)).ToArray())).ToList();

    sealed class Count { public int Shots, Back, Forward, Still, Pick, Near, Weak, Mates, Same, Shells, Dodged, Lobs, Lead; public readonly List<float> Gaps = new(); }

    public static Dictionary<UnitKind, Habit> Habits(List<Glimpse> film, int team, Tuning t)
    {
        var n = new Dictionary<UnitKind, Count>(); Count Of(UnitKind k) => n.TryGetValue(k, out var c) ? c : n[k] = new();
        var fired = new Dictionary<int, int>(); var aim = new Dictionary<int, (int At, int Tick, UnitKind Kind)>(); var flying = new List<(int Victim, Vector2 From, int Lands, UnitKind Kind)>();
        for (int i = 1; i < film.Count; i++)
        {
            var m = film[i]; var before = film[i - 1].Units;
            foreach (var b in m.Blows)
            {
                int by = Array.FindIndex(before, u => u.Id == b.By), at = Array.FindIndex(before, u => u.Id == b.At); if (by < 0 || at < 0) continue; var u = before[by]; var v = before[at];
                if (u.Team != team) { if (b.Shell && v.Team == team) flying.Add((v.Id, v.Pos, m.Tick + (int)(b.Flight * World.Rate), v.Kind)); continue; }
                var c = Of(u.Kind); c.Shots++; fired[u.Id] = m.Tick; if (b.Shell) { c.Lobs++; if (Vector2.Distance(b.To, v.Pos) > .5f) c.Lead++; }
                float reach = MathF.Max(t[u.Kind].Range, 1.2f) + .6f, near = float.MaxValue, weak = float.MaxValue; int choice = 0;
                foreach (var e in before) if (e.Team != team) { float g = Gap(u, e); if (g > reach) continue; choice++; near = MathF.Min(near, g); weak = MathF.Min(weak, e.Hp); }
                if (choice > 1) { c.Pick++; if (Gap(u, v) <= near + .3f) c.Near++; if (v.Hp <= weak + .1f) c.Weak++; }
                foreach (var (id, a) in aim) if (id != u.Id && a.Kind == u.Kind && m.Tick - a.Tick < 30) { c.Mates++; if (a.At == v.Id) c.Same++; }
                aim[u.Id] = (v.Id, m.Tick, u.Kind);
            }
            for (int k = flying.Count - 1; k >= 0; k--) if (flying[k].Lands <= m.Tick)
            {
                var s = flying[k]; flying.RemoveAt(k); int at = Array.FindIndex(m.Units, u => u.Id == s.Victim); if (at < 0) continue; var c = Of(s.Kind); c.Shells++; if (Vector2.Distance(m.Units[at].Pos, s.From) > .9f) c.Dodged++;
            }
            if (i % 3 != 0) continue;
            foreach (var u in m.Units)
            {
                if (u.Team != team || !fired.TryGetValue(u.Id, out int shot) || m.Tick - shot < 3 || m.Tick - shot > t[u.Kind].Cooldown * World.Rate) continue;
                float near = 10; Vector2 foe = default; foreach (var e in m.Units) if (e.Team != team && t[e.Kind].Threat >= .3f) { float g = Gap(u, e); if (g < near) { near = g; foe = e.Pos; } } if (near >= 10) continue;
                var c = Of(u.Kind); float speed = u.Vel.Length(), toward = speed < .4f ? 0 : Vector2.Dot(u.Vel / speed, Vector2.Normalize(foe - u.Pos));
                if (toward < -.3f) { c.Back++; c.Gaps.Add(near); } else if (toward > .3f) c.Forward++; else c.Still++;
            }
        }
        var (mine, theirs) = Walked(film, team); float came = mine + theirs < 2 ? .5f : mine / (mine + theirs); var all = film.Count == 0 ? [] : film[0].Units.Where(u => u.Team == team).Select(u => u.Kind).Distinct();
        return all.ToDictionary(k => k, k =>
        {
            var c = Of(k); float moments = MathF.Max(1, c.Back + c.Forward + c.Still); c.Gaps.Sort(); float Share(int a, int of) => of < 3 ? -1 : (float)a / of;
            return new Habit { Shots = c.Shots, Back = c.Back / moments, Forward = c.Forward / moments, Still = c.Still / moments, BackTo = c.Gaps.Count == 0 ? 0 : c.Gaps[(int)(c.Gaps.Count * .8f)], Nearest = Share(c.Near, c.Pick), Weakest = Share(c.Weak, c.Pick), Together = Share(c.Same, c.Mates), Dodge = Share(c.Dodged, c.Shells), Ahead = Share(c.Lead, c.Lobs), Came = came };
        });
    }
    static float Gap(in Dot a, in Dot b) => Vector2.Distance(a.Pos, b.Pos) - a.Radius - b.Radius;

    /// <summary>How far each side's middle had moved when the two first came near each other.</summary>
    static (float Mine, float Theirs) Walked(List<Glimpse> film, int team)
    {
        if (film.Count == 0) return default; Vector2 Mid(Glimpse m, bool mine) { Vector2 s = default; int n = 0; foreach (var u in m.Units) if (u.Team == team == mine) { s += u.Pos; n++; } return n == 0 ? s : s / n; }
        foreach (var m in film)
        {
            if (m.Tick % 6 != 0) continue; bool met = false; foreach (var a in m.Units) { if (a.Team == team) foreach (var b in m.Units) if (b.Team != team && Gap(a, b) < 9) { met = true; break; } if (met) break; }
            if (met) return (Vector2.Distance(Mid(m, true), Mid(film[0], true)), Vector2.Distance(Mid(m, false), Mid(film[0], false)));
        }
        return default;
    }
}
