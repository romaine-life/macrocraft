using System.Numerics;
namespace Macrocraft.Sim;

// How the simulated player turns back on purpose. It walks up to the edge of what they can reach, over it if its plan says so, turns round, and comes again.
// It does that until most of them have dropped their guard, or until it has done it as often as its plan says, and then goes in for good.
// It may try this in every fight and is never told where it helps: some gunners stop believing it and rest, most enemies don't mind at all.
public sealed partial record BotPlan
{
    /// <summary>How often it steps up to the edge of their reach and turns back, on purpose, before it goes in for good. It goes in at once when most of them have dropped their guard. Zero: never.</summary>
    public int Feints { get; init; }
    /// <summary>How far over that edge it goes each time. Below zero it turns round before it gets there.</summary>
    public float Dare { get; init; }
    /// <summary>How far out of their reach it goes before it comes again.</summary>
    public float Retreat { get; init; }
    /// <summary>When they are awake again and at least this many are left, it goes out and does it all once more. Zero: it stays and fights.</summary>
    public int Again { get; init; }

    /// <summary>The same plan, but first it turns back a few times on purpose.</summary>
    public BotPlan Feigning(Random r) => this with { Feints = 1 + r.Next(6), Dare = r.Next(9) * .5f - 1, Retreat = r.Next(9) * .5f, Again = r.Next(4) * 2 };
    string FeintWords => $"turns back up to {Feints} {(Feints == 1 ? "time" : "times")} {(Dare < 0 ? $"{-Dare:0.#} short of" : $"{Dare:0.#} over")} the edge of their reach, and {Retreat:0.#} out of it each time{(Again > 0 ? $", and all over again if {Again} wake up" : "")}";
}

public sealed partial class HumanBot
{
    /// <summary>Seconds a run back may take with somebody still at its heels. After that nobody has been fooled, and it fights.</summary>
    const float LongRun = 2.4f;

    /// <summary>What a squad does at the edge of their reach before it goes in for good. True while that is all it thinks about.</summary>
    bool Feinting(Squad q, in Sight near, out Want? want)
    {
        want = null; if (_p.Feints <= 0 || q.Key >= 8000 || Stats(q.Kind).Damage <= 0 || (q.WentIn && !(q.Fooled && _p.Again > 0))) return false;
        // How far the nearest of them is from being able to hit us, below zero once he can. Whoever has to touch us counts from where this player thinks he is too close.
        int all = 0, off = 0, t = _w.Tick; float room = float.MaxValue, gap = float.MaxValue; Vector2 at = default;
        foreach (ref readonly var f in Each(_v.Foes))
        {
            // Canvas can't hurt anybody, and a person can see that it is canvas.
            if (!f.Kind.IsSoldier() || f.Kind == UnitKind.Decoy || Stats(f.Kind).Damage <= 0) continue;
            float g = float.MaxValue; foreach (ref readonly var u in Each(q.Us)) g = MathF.Min(g, Between(u, f)); if (g > 17) continue; all++; if (f.OffGuard) off++;
            if (g < gap) { gap = g; at = Now(f); } room = MathF.Min(room, g - (Shooter(f.Kind) ? Stats(f.Kind).Range : _p.Room));
        }
        if (all == 0) return false; bool fooled = off * 2 >= all; var way = Dir(at - q.Mid); bool falling = Falling(q, way);
        Want Back(float pri) => Go(q, pri, Behind(q, way), n => { q.GoingBack = q.Walks = true; q.TurnAt = n; q.Turned++; q.NextAt = n + Around(.15f); });
        if (q.WentIn)
        {
            // They are awake again. With enough of them left it runs, and starts all over.
            if (fooled || all < _p.Again) return false; if (t < q.NextAt) return true; want = Back(4.4f); q.WentIn = q.MoveNext = false; q.Turned = 0; return true;
        }
        // They have dropped their guard, or never will: in with everybody, but not under the last shells they fired.
        if ((fooled && !(q.GoingBack && falling)) || (q.Turned >= _p.Feints && !q.GoingBack) || (q.GoingBack && room < 0 && t - q.TurnAt > Ticks(LongRun)))
        {
            q.WentIn = true; q.Fooled = fooled; q.MoveNext = false; want = Strike(q, 4.5f, near, false, n => q.NextAt = n + Ticks(.4f)); return true;
        }
        if (t < q.NextAt) return true;
        if (q.GoingBack)
        {
            if (room > _p.Retreat && !falling) { q.GoingBack = false; if (q.Turned >= _p.Feints) return Feinting(q, near, out want); want = Forth(q, at); }
            else if (Idle(q) && room < _p.Retreat) want = Go(q, 4.2f, Behind(q, way), n => q.NextAt = n + Around(.2f));
            return true;
        }
        bool fired = false; foreach (var s in _v.Shells) if (s.Fired > q.TurnAt && Vector2.Distance(s.At, q.Mid) < 9) fired = true;
        if (room < -q.Nerve || fired) want = Back(4.2f); else if (!q.Walks || Idle(q)) want = Forth(q, at);
        return true;
    }

    /// <summary>Whether something in the air comes down where the squad would be by then if it walked that way now.</summary>
    bool Falling(Squad q, Vector2 way)
    {
        foreach (var s in _v.Shells) { float left = (s.Lands - _w.Tick) * World.Dt, d = Vector2.Distance(s.At, q.Mid); if (left > .1f && d < 9 && d - 3.5f < left * Stats(q.Kind).Speed && Vector2.Dot(s.At - q.Mid, way) > -1) return true; } return false;
    }
    /// <summary>Up to the edge. Where it turns round is a matter of timing, and hands are never quite on time.</summary>
    Want Forth(Squad q, Vector2 at) => Go(q, 4.1f, at, n => { q.Walks = true; q.TurnAt = n; q.Nerve = _p.Dare + Gauss() * _k.Timing * Stats(q.Kind).Speed; q.NextAt = n + Around(.15f); });
    /// <summary>A click straight behind the squad, or wherever there is room.</summary>
    Vector2 Behind(Squad q, Vector2 way) { var to = _w.Map.Clamp(q.Mid - way * 8, 1); return Vector2.Distance(to, q.Mid) > 4 && _w.Map.Clear(q.Mid, to, .5f) ? to : Away(q, 6); }
}
