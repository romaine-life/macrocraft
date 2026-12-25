namespace Macrocraft.Sim;

// A captain who changes his flag. After every charge, while his men stand worn out, his flag comes down and the other one goes up. The same happens
// when he has gone without a chance to charge for a while. It is done in plain sight and takes a second. No rule piece may ask about it.

public sealed partial record Squad
{
    /// <summary>This block's captain changes his flag during the fight.</summary>
    public bool Turns { get; init; }
}

public sealed partial class Tuning
{
    /// <summary>Seconds it takes to change a flag, and how long such a captain goes without a chance to charge before he does it.</summary>
    public float FlagChange = 1f, FlagWait = 4f;
}

public sealed partial class Horn
{
    /// <summary>He changes his flag. Spent: he has charged under this one.</summary>
    public bool Turns, Spent;
    /// <summary>Seconds until the other flag is up, and for how long he has had nobody to charge.</summary>
    public float Turning, Idle;
}

public sealed partial class World
{
    /// <summary>True while he is busy with his flag. He can't lift his horn then.</summary>
    bool ChangesFlag(Horn h, Unit c)
    {
        if (h.Turning > 0)
        {
            float half = T.FlagChange / 2; bool first = h.Turning > half; h.Turning = MathF.Max(0, h.Turning - Dt); if (first && h.Turning <= half) h.Flag = h.Flag == Flag.Hound ? Flag.Ram : Flag.Hound;
            if (h.Turning <= 0) { h.Watched = 0; Events.Add(new(EvKind.FlagUp, c.Pos, c.Pos, c.Id, (int)h.Flag, 0)); } return true;
        }
        if (h.Raised || !(h.Spent && c.Charge <= 0 || h.Idle >= T.FlagWait)) return false;
        h.Spent = false; h.Idle = 0; h.Turning = MathF.Max(2 * Dt, T.FlagChange); Events.Add(new(EvKind.FlagDown, c.Pos, c.Pos, c.Id, (int)h.Flag, h.Turning)); return true;
    }
}
