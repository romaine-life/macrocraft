using System.Numerics;
namespace Macrocraft.Sim;

// How the simulated player baits a captain. One unit does what his flag is waiting for while the others stay out of his sight,
// so the charge goes after that one alone. Then everybody strikes, while the enemy is worn out and the horn has to rest.
public sealed partial class HumanBot
{
    const int BaitKey = 9800; int _bait, _baits;
    /// <summary>The unit it has set apart, or zero.</summary>
    public int Bait => _bait;
    bool IsBait(Squad q) => q.Key >= BaitKey && q.Key < 9900;

    /// <summary>The gap between two units as the player saw them.</summary>
    float Between(in Sight a, in Sight b) => Vector2.Distance(Now(a), Now(b)) - Stats(a.Kind).Radius - Stats(b.Kind).Radius;

    /// <summary>Sets one unit apart when a captain who is ready to blow comes into sight. Later in the fight only if the enemy is still the stronger side. It goes back to its squad once he has blown.</summary>
    void PickBait()
    {
        if (!_p.Baits) return; bool ready = false, charging = false; foreach (ref readonly var f in Each(_v.Foes)) if (f.Flag != Flag.None) { ready |= f.HornReady || f.HornUp; charging |= f.Charging; }
        if (_bait != 0) { bool lives = false; foreach (ref readonly var m in Each(_v.Mine)) lives |= m.Id == _bait; if (!charging && (!ready || !lives)) _bait = 0; return; }
        if (!ready || charging) return; float best = 17, theirs = 0, ours = 0; int one = 0, n = 0; foreach (ref readonly var f in Each(_v.Foes)) if (f.Kind.IsSoldier()) theirs += Stats(f.Kind).Cost * f.Share;
        foreach (ref readonly var m in Each(_v.Mine))
        {
            if (!m.Kind.IsSoldier() || m.Id == _w.Protect) continue; n++; ours += Stats(m.Kind).Cost * m.Share;
            foreach (ref readonly var f in Each(_v.Foes)) if (f.Flag != Flag.None && Between(m, f) is var g && g < best) { best = g; one = m.Id; }
        }
        if (one != 0 && n > 4 && (_baits == 0 || theirs > ours)) { _bait = one; _baits++; }
    }

    /// <summary>Where to run with somebody on your heels for a while: away from them, with room to go on. The bait also runs away from the squad.</summary>
    Vector2 Roomy(Squad q, float far, Vector2? shun = null)
    {
        Vector2 best = q.Mid, mid = new(_w.Map.Width / 2, _w.Map.Height / 2); float bs = float.MinValue;
        for (int i = 0; i < 24; i++)
        {
            float a = i * MathF.Tau / 24; var p = _w.Map.Clamp(q.Mid + new Vector2(MathF.Cos(a), MathF.Sin(a)) * far, 1.5f); if (_w.Map.Blocked(p, .8f) || !_w.Map.Clear(q.Mid, p, .4f)) continue;
            float near = 14; foreach (ref readonly var f in Each(_v.Foes)) if (Stats(f.Kind).Damage > 0) near = MathF.Min(near, Vector2.Distance(p, Now(f)));
            float s = near + (shun is { } o ? MathF.Min(Vector2.Distance(p, o), 12) * .6f : 0) - .15f * Vector2.Distance(p, mid); if (s > bs) { bs = s; best = p; }
        }
        return best;
    }

    /// <summary>What a squad does while a bait is out, and at the moment the enemy is worn out. Few orders and long ones: every order to the bait is one the squad does not get.</summary>
    bool Luring(Squad q, bool contact, in Sight near, out Want? want)
    {
        want = null; if (!_p.Baits) return false; float gap = float.MaxValue; Sight foe = default; bool charging = false, hound = false, worn = false;
        foreach (ref readonly var f in Each(_v.Foes)) if (f.Flag != Flag.None) { charging |= f.Charging; worn |= f.Worn; hound = f.Flag == Flag.Hound; foreach (ref readonly var u in Each(q.Us)) if (Between(u, f) is var g && g < gap) { gap = g; foe = f; } }
        if (_bait == 0)
        {
            if (!worn || contact && q.Attacking || gap > 30) return false;
            if (_w.Tick < q.NextAt && q.Attacking) return false; want = Strike(q, 4.5f, near, false, n => q.NextAt = n + Ticks(.8f)); return want != null;
        }
        if (gap > 30) return false; if (_w.Tick < q.NextAt) return true; float reach = _w.T.HornReach;
        if (!IsBait(q))
        {
            if (gap < reach + 5) want = Go(q, 4.3f, Roomy(q, 6), n => q.NextAt = n + Around(1.3f));
            else if (!Idle(q)) want = new(1, new(0, OrderKind.Hold, Ids(q)), n => { q.Attacking = false; q.NextAt = n + Around(.8f); });
            return true;
        }
        Vector2 others = default; int k = 0; foreach (var o in _squads.Values) if (o != q && o.Us.Count > 0 && o.Kind.IsSoldier()) { others += o.Mid; k++; }
        // For a hound it lets them come close first, so that the squad gets away and the bait is the nearest prey.
        if (charging || (hound && gap < 5.2f)) want = Go(q, 4.2f, Roomy(q, 6, k == 0 ? null : others / k), n => q.NextAt = n + Around(1.1f));
        else if (gap >= reach - .3f) want = Go(q, 3.7f, Now(foe), n => q.NextAt = n + Around(.3f));
        else if (!hound && q.Pkg != -1) want = new(4.1f, SetPackage(q, -1), n => q.NextAt = n + 3);
        else if (q.Us[0].Vel.LengthSquared() > .01f) want = new(4, new(0, OrderKind.Hold, Ids(q)), n => { q.Attacking = false; q.NextAt = n + Around(.6f); });
        return true;
    }
}
