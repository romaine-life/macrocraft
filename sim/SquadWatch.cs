using System.Numerics;
namespace Macrocraft.Sim;

public struct SquadState
{
    public int Alive, Size; public float Health; public Vector2 Where;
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

    /// <summary>Call once for each new frame, in order.</summary>
    public void See(Frame f, IReadOnlySet<int> ever, Tuning t)
    {
        if (f.Tick < _tick) { _recent.Clear(); _lost = _dealt = 0; _hitAt = _losingAt = -999; }
        _tick = f.Tick; float lost = 0, dealt = 0;
        foreach (var e in f.Events)
        {
            if (e.Kind is not (EvKind.Hit or EvKind.Blocked)) continue;
            // Compare in money, so trading a rifle for a lobber counts as winning.
            if (ever.Contains(e.Unit)) { lost += Worth(e.Unit, e.Value); _hitAt = f.Tick; } else if (ever.Contains(e.Other)) dealt += Worth(e.Unit, e.Value);
        }
        float Worth(int id, float dmg) => _kinds.TryGetValue(id, out var k) ? dmg / t[k].Hp * t[k].Cost : 0;
        _recent.Enqueue((f.Tick, lost, dealt)); _lost += lost; _dealt += dealt;
        while (_recent.Count > 0 && f.Tick - _recent.Peek().Tick > Window * World.Rate) { var (_, l, d) = _recent.Dequeue(); _lost -= l; _dealt -= d; }
        float hp = 0; int n = 0; Vector2 mid = default;
        foreach (var u in f.Units) { _kinds[u.Id] = u.Kind; if (ever.Contains(u.Id)) { hp += u.Hp; n++; mid += u.Pos; _max[u.Id] = u.MaxHp; } }
        float full = 0, worth = 0; foreach (int id in ever) { full += _max.GetValueOrDefault(id); if (_kinds.TryGetValue(id, out var k)) worth += t[k].Cost; }
        if (worth > 0 && _lost > worth * LosingLoss && _lost > _dealt * LosingRatio) _losingAt = f.Tick;
        State = new() { Alive = n, Size = ever.Count, Health = full > 0 ? hp / full : 0, Where = n > 0 ? mid / n : State.Where, Hit = n > 0 && f.Tick - _hitAt < HitFor * World.Rate, Losing = n > 0 && f.Tick - _losingAt < StayLosing * World.Rate };
    }
    readonly Dictionary<int, UnitKind> _kinds = new(); readonly Dictionary<int, float> _max = new();
}
