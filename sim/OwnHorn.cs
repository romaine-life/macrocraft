namespace Macrocraft.Sim;

// A captain of your own. The same charge as the enemy's and the same price, but he judges nobody's stance: he blows when he is told to,
// with the ability key or by a rule. When to commit is the whole of it, and no rule sees more than what units do.

public sealed partial class Tuning
{
    /// <summary>Seconds your own captain needs to lift his horn. The enemy's takes longer, because that time is there for you to see it.</summary>
    public float HornLift = 0.4f; /// <summary>Seconds between one blast of your own horn and the next.</summary>
    public float HornBreath = 20f; /// <summary>What its charge adds to blows against those who run away. The enemy's adds far more, but he has to have an answer to yours: backing off as one line.</summary>
    public float HornChase = 0.5f;
}

public sealed partial class World
{
    /// <summary>Whether this unit's captain waits for a word, is alive and free, and has his breath back.</summary>
    public bool HornReady(Unit u) => u.Horn is { Flag: Flag.Own, Rest: <= 0, Raised: false } h && Get(h.Captain) is { Helpless: false };

    /// <summary>Has the captain blow his horn. Any of his men can call for it.</summary>
    bool CallHorn(Unit u)
    {
        if (!HornReady(u)) return false; var c = Get(u.Horn!.Captain)!; u.Horn.Raise = MathF.Max(Dt, T.HornLift); Events.Add(new(EvKind.HornRaised, c.Pos, c.Pos, c.Id, (int)Flag.Own, u.Horn.Raise)); return true;
    }

    /// <summary>He stands still to blow it, and being caught by a hook takes it out of his hands.</summary>
    void StepOwnHorn(Horn h, Unit c)
    {
        if (!h.Raised) return; if (c.Helpless) { h.Raise = 0; return; }
        c.MoveTo = null; c.Fire = null; if ((h.Raise -= Dt) > 0) return; h.Raise = 0; Sound(h, c);
    }

    CondTruth AbleHorn(Unit u) => new(HornReady(u), u.Horn is not { Flag: Flag.Own } h ? "it has no captain to do that" : Get(h.Captain) == null ? "the captain has fallen" : h.Raised ? "he's lifting it now" : h.Rest > 0 ? $"ready in {h.Rest:0.0} seconds" : HornReady(u) ? "he's ready" : "he can't right now");
}
