using System.Numerics;
namespace Macrocraft.Sim;

public struct SquadState
{
    public int Alive, Size; public float Health;
    /// <summary>Where to look: the thick of the hits while it is hit or losing, and otherwise the thick of the squad. Never between two halves of it, where nobody stands.</summary>
    public Vector2 Where;
    /// <summary>Hit in the last second or so.</summary>
    public bool Hit;
    /// <summary>Being ground down: losing clearly more than it deals out.</summary>
    public bool Losing;
}

/// <summary>Watches one squad so the player does not have to: is it being hit, and is it losing?</summary>
public sealed class SquadWatch
{
    /// <summary>How far back it looks, in seconds, and what counts as losing.</summary>
    public const float Window = 4, LosingLoss = 0.14f, LosingRatio = 1.4f, HitFor = 1.2f, StayLosing = 1.5f;
    readonly Queue<(int Tick, float Lost, float Dealt)> _recent = new(); float _lost, _dealt; int _hitAt = -999, _losingAt = -999, _tick = -1;
    public SquadState State;
    /// <summary>For whole games, where soldiers keep coming: whoever fell before the last fight no longer counts, neither for the numbers nor for what counts as losing. In a short fight every loss goes on showing.</summary>
    public bool Forgets;
    /// <summary>For how many seconds nobody may be hit before a fight is over.</summary>
    public const float FightOver = 8;
    readonly HashSet<int> _here = new(), _now = new();
    /// <summary>The places where it is being hit, the worst first. A squad that is split can be hit in two at once. They stay for as long as it is called hit or losing.</summary>
    public IReadOnlyList<Vector2> Fires => _fires;
    List<Vector2> _fires = new(); readonly List<(int Unit, Vector2 At, int Tick)> _hits = new(); readonly List<Vector2> _at = new();

    /// <summary>Call once for each new frame, in order.</summary>
    public void See(Frame f, IReadOnlySet<int> ever, Tuning t)
    {
        if (f.Tick < _tick) { _recent.Clear(); _hits.Clear(); _lost = _dealt = 0; _hitAt = _losingAt = -999; }
        _tick = f.Tick; float lost = 0, dealt = 0;
        foreach (var e in f.Events)
        {
            if (e.Kind is not (EvKind.Hit or EvKind.Blocked)) continue;
            // Compare in money, so trading a rifle for a lobber counts as winning.
            if (ever.Contains(e.Unit)) { lost += Worth(e.Unit, e.Value); _hitAt = f.Tick; _hits.Add((e.Unit, e.A, f.Tick)); } else if (ever.Contains(e.Other)) dealt += Worth(e.Unit, e.Value);
        }
        float Worth(int id, float dmg) => _kinds.TryGetValue(id, out var k) ? dmg / t[k].Hp * t[k].Cost : 0;
        _recent.Enqueue((f.Tick, lost, dealt)); _lost += lost; _dealt += dealt;
        while (_recent.Count > 0 && f.Tick - _recent.Peek().Tick > Window * World.Rate) { var (_, l, d) = _recent.Dequeue(); _lost -= l; _dealt -= d; }
        float hp = 0; int n = 0; _at.Clear(); _now.Clear();
        foreach (var u in f.Units)
        {
            _kinds[u.Id] = u.Kind; if (!ever.Contains(u.Id)) continue; hp += u.Hp; n++; _at.Add(u.Pos); _now.Add(u.Id); _max[u.Id] = u.MaxHp;
            for (int i = 0; i < _hits.Count; i++) if (_hits[i].Unit == u.Id) _hits[i] = _hits[i] with { At = u.Pos }; // The place of a hit goes along with whoever was hit.
        }
        if (Forgets) { _here.IntersectWith(ever); if (f.Tick - _hitAt > FightOver * World.Rate) _here.Clear(); _here.UnionWith(_now); } var count = Forgets ? _here : ever;
        float full = 0, worth = 0; foreach (int id in count) { full += _max.GetValueOrDefault(id); if (_kinds.TryGetValue(id, out var k)) worth += t[k].Cost; }
        if (worth > 0 && _lost > worth * LosingLoss && _lost > _dealt * LosingRatio) _losingAt = f.Tick;
        // The last second of being hit counts, not the last second of the fight, so a squad that is still losing can still be found.
        bool hit = n > 0 && f.Tick - _hitAt < HitFor * World.Rate, losing = n > 0 && f.Tick - _losingAt < StayLosing * World.Rate; _hits.RemoveAll(h => h.Tick < _hitAt - HitFor * World.Rate); _fires = hit || losing ? Thick(_hits.ConvertAll(h => h.At)) : None;
        State = new() { Alive = n, Size = count.Count, Health = full > 0 ? hp / full : 0, Where = _fires.Count > 0 ? _fires[0] : n > 0 ? Middle(_at) : State.Where, Hit = hit, Losing = losing };
    }
    static readonly List<Vector2> None = new();
    /// <summary>How close together men are one crowd, and how far off another crowd is a place of its own.</summary>
    const float Near = 6, Apart = 10;
    /// <summary>The middle of a squad, or of the thick of it when it is spread out.</summary>
    static Vector2 Middle(List<Vector2> at)
    {
        Vector2 mid = default; foreach (var p in at) mid += p; mid /= at.Count; foreach (var p in at) if (Vector2.DistanceSquared(p, mid) > Near * Near) return Thick(at)[0]; return mid;
    }
    /// <summary>The middle of the biggest crowd among these points, then of the biggest one well away from it, and so on.</summary>
    public static List<Vector2> Thick(IReadOnlyCollection<Vector2> at)
    {
        var rest = at.ToList(); var all = new List<Vector2>();
        while (rest.Count > 0)
        {
            Vector2 best = default; int most = 0; foreach (var p in rest) { int n = 0; foreach (var q in rest) if (Vector2.DistanceSquared(p, q) < Near * Near) n++; if (n > most) (best, most) = (p, n); }
            Vector2 sum = default; foreach (var q in rest) if (Vector2.DistanceSquared(best, q) < Near * Near) sum += q; all.Add(sum / most); rest.RemoveAll(q => Vector2.DistanceSquared(best, q) < Apart * Apart);
        }
        return all;
    }
    readonly Dictionary<int, UnitKind> _kinds = new(); readonly Dictionary<int, float> _max = new();
}
