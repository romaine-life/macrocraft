using System.Numerics; using System.Runtime.InteropServices; using System.Runtime.Intrinsics;
namespace Macrocraft.Sim;

/// <summary>
/// Where a list of units stands, laid out so that eight of them can be measured at once. It is a copy, right only until one of them moves.
/// Everything here finds units in list order and with the same sums as <see cref="World.Gap"/>, so a fight comes out the same as with a plain loop.
/// </summary>
sealed partial class Positions
{
    float[] _x = new float[40], _y = new float[40], _r = new float[40]; public int Count { get; private set; }
    /// <summary>Eight places past the end hold somebody who is far from everyone, so the last few need no special care.</summary>
    const float Nowhere = 1e15f;
    /// <summary>Farther than anyone on a map can be. A distance without end is cut to this, or it would reach those eight places too.</summary>
    const float Everywhere = 1e6f;

    void Size(int n)
    {
        if (_x.Length < n + 8) { int size = n * 2 + 8; _x = new float[size]; _y = new float[size]; _r = new float[size]; }
        Count = n; _x.AsSpan(n, 8).Fill(Nowhere); _y.AsSpan(n, 8).Fill(Nowhere); _r.AsSpan(n, 8).Clear();
    }
    public Positions Fill(List<Unit> list, bool backwards = false)
    {
        var us = CollectionsMarshal.AsSpan(list); Size(us.Length);
        for (int i = 0; i < us.Length; i++) { var u = us[backwards ? us.Length - 1 - i : i]; _x[i] = u.Pos.X; _y[i] = u.Pos.Y; _r[i] = u.S.Radius; }
        return this;
    }
    /// <summary>One side's units with how far each can see in place of its size. Everyone else is put out of the way, so numbers still match the list.</summary>
    public void FillEyes(List<Unit> list, int team, bool everything)
    {
        var us = CollectionsMarshal.AsSpan(list); Size(us.Length);
        for (int i = 0; i < us.Length; i++) { var u = us[i]; if (u.Team != team) { _x[i] = _y[i] = Nowhere; _r[i] = 0; continue; } _x[i] = u.Pos.X; _y[i] = u.Pos.Y; _r[i] = everything ? Everywhere : u.S.Sight; }
    }
    public bool Match(List<Unit> list) { if (Count != list.Count) return false; for (int i = 0; i < Count; i++) if (list[i].Pos != new Vector2(_x[i], _y[i])) return false; return true; }
    public void Put(int i, Vector2 p) { _x[i] = p.X; _y[i] = p.Y; }

    /// <summary>The gap between a unit and everyone on the list, exactly as <see cref="World.Gap"/> has it. <paramref name="to"/> needs eight places to spare.</summary>
    public void Gaps(Unit u, float[] to)
    {
        var px = Vector256.Create(u.Pos.X); var py = Vector256.Create(u.Pos.Y); var pr = Vector256.Create(u.S.Radius); ref float x = ref MemoryMarshal.GetArrayDataReference(_x), y = ref MemoryMarshal.GetArrayDataReference(_y), r = ref MemoryMarshal.GetArrayDataReference(_r), o = ref MemoryMarshal.GetArrayDataReference(to);
        for (nuint i = 0; i < (nuint)Count; i += 8) { var dx = px - Vector256.LoadUnsafe(ref x, i); var dy = py - Vector256.LoadUnsafe(ref y, i); (Vector256.Sqrt(dx * dx + dy * dy) - pr - Vector256.LoadUnsafe(ref r, i)).StoreUnsafe(ref o, i); }
    }

    /// <summary>The next one from <paramref name="from"/> on that <paramref name="i"/> may be touching, or <see cref="Count"/> if there is none: the squares around them overlap.</summary>
    public int Touching(int i, int from)
    {
        var px = Vector256.Create(_x[i]); var py = Vector256.Create(_y[i]); var pr = Vector256.Create(_r[i]); ref float x = ref MemoryMarshal.GetArrayDataReference(_x), y = ref MemoryMarshal.GetArrayDataReference(_y), r = ref MemoryMarshal.GetArrayDataReference(_r);
        for (; from < Count; from += 8)
        {
            var min = pr + Vector256.LoadUnsafe(ref r, (nuint)from); var hit = Vector256.LessThan(Vector256.Abs(Vector256.LoadUnsafe(ref x, (nuint)from) - px), min) & Vector256.LessThan(Vector256.Abs(Vector256.LoadUnsafe(ref y, (nuint)from) - py), min);
            uint m = hit.ExtractMostSignificantBits(); if (m != 0) return from + BitOperations.TrailingZeroCount(m);
        }
        return Count;
    }

    /// <summary>Everyone whose edge may be within a distance of a point. It leaves nobody out, but the caller still has to measure: a hair too far is let through.</summary>
    public Nearby Near(Vector2 p, float within) => new(this, p, within);
    public ref struct Nearby
    {
        readonly Positions _s; readonly Vector256<float> _px, _py, _pr; int _at; uint _mask;
        public Nearby(Positions s, Vector2 p, float within) { _s = s; _px = Vector256.Create(p.X); _py = Vector256.Create(p.Y); _pr = Vector256.Create(MathF.Min(within, Everywhere) + .01f); _at = -8; }
        public readonly Nearby GetEnumerator() => this; public int Current { get; private set; }
        public bool MoveNext()
        {
            while (_mask == 0)
            {
                if ((_at += 8) >= _s.Count) return false; nuint at = (nuint)_at; var dx = Vector256.LoadUnsafe(ref _s._x[0], at) - _px; var dy = Vector256.LoadUnsafe(ref _s._y[0], at) - _py; var reach = _pr + Vector256.LoadUnsafe(ref _s._r[0], at);
                _mask = (Vector256.LessThanOrEqual(dx * dx + dy * dy, reach * reach) & Vector256.GreaterThan(reach, Vector256<float>.Zero)).ExtractMostSignificantBits();
            }
            Current = _at + BitOperations.TrailingZeroCount(_mask); _mask &= _mask - 1; return true;
        }
    }
}

public sealed partial class Unit { internal int SideTick = -1, SideTo; internal float Side; }

public sealed partial class World
{
    // Units decide one after another, but nobody moves until all of them have decided. So for that time positions are laid out once, and what one unit measures is kept for its next question.
    readonly Positions _all = new(), _moving = new(); readonly Positions[] _foes = { new(), new() }, _eyes = { new(), new() }; bool _deciding; float[] _gaps = new float[40]; Unit? _gapsOf;

    void Deciding(bool on) { if (!on) StillThere(); _deciding = on; _gapsOf = null; if (on) { _all.Fill(Units); _foes[0].Fill(_seen[0]); _foes[1].Fill(_seen[1]); } }
    /// <summary>Tests and the game itself check that this holds. The tools leave it out.</summary>
    [System.Diagnostics.Conditional("DEBUG")] void StillThere() { if (!_all.Match(Units)) throw new InvalidOperationException("A unit moved, came or went while others were still deciding. Do that in a later part of the step; docs/architecture.md says why."); }

    /// <summary>The gap from a unit to each enemy its side sees, in the order of <c>_seen</c>. Use it up before asking for another unit's.</summary>
    ReadOnlySpan<float> Gaps(Unit u)
    {
        int n = _seen[u.Team].Count; if (_deciding && _gapsOf == u) return _gaps.AsSpan(0, n);
        if (_gaps.Length < n + 8) _gaps = new float[n * 2 + 8]; (_deciding ? _foes[u.Team] : _foes[u.Team].Fill(_seen[u.Team])).Gaps(u, _gaps); _gapsOf = u; return _gaps.AsSpan(0, n);
    }
    /// <summary>Numbers in <see cref="Units"/> of everyone, friend or foe, who may be within a distance of a unit's edge. The caller still has to measure.</summary>
    Positions.Nearby Around(Unit u, float within) => (_deciding ? _all : _all.Fill(Units)).Near(u.Pos, u.S.Radius + within);

    /// <summary>How many of the enemies a side sees stand close to one of them, itself not counted. All lobbers of a side ask the same, so the answers are kept while units decide.</summary>
    int CrowdAt(int team, int i, float within)
    {
        ref var c = ref _crowds[team]; var seen = _seen[team];
        if (!_deciding || c.Within != within || c.Tick != Tick || c.Look != _look) { c.Within = within; c.Tick = Tick; c.Look = _look; if (c.Plus1.Length < seen.Count) c.Plus1 = new int[seen.Count * 2]; else Array.Clear(c.Plus1); }
        return (c.Plus1[i] != 0 ? c.Plus1[i] : c.Plus1[i] = 1 + Crowd(team, seen[i], within)) - 1;
    }
    struct Crowds { public float Within; public int Tick, Look; public int[] Plus1; }
    readonly Crowds[] _crowds = [new() { Plus1 = [] }, new() { Plus1 = [] }];

    /// <summary>The direction from a unit to one that goes for it. Everyone around the same enemy asks about all the others, so it is kept while units decide.</summary>
    float SideOf(Unit t, Unit o)
    {
        if (_deciding && o.SideTick == Tick && o.SideTo == t.Id) return o.Side;
        float a = MathF.Atan2(o.Pos.Y - t.Pos.Y, o.Pos.X - t.Pos.X); if (_deciding) { o.SideTick = Tick; o.SideTo = t.Id; o.Side = a; } return a;
    }

    /// <summary>How many of a unit's own side near it go for each enemy, itself included. Counted by the enemy's number; <see cref="WipeHunters"/> has to follow.</summary>
    int[] Hunters(Unit u, float within)
    {
        if (_hunters.Length <= _byId.Count) _hunters = new int[_byId.Count * 2 + 8]; foreach (int k in Around(u, within)) { var o = Units[k]; if (o.Team == u.Team && (uint)o.Target < (uint)_hunters.Length && Gap(u, o) < within) _hunters[o.Target]++; } return _hunters;
    }
    void WipeHunters(Unit u, float within) { foreach (int k in Around(u, within)) { int t = Units[k].Target; if ((uint)t < (uint)_hunters.Length) _hunters[t] = 0; } }
    int[] _hunters = [];
}
