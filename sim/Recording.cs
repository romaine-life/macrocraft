using System.Numerics;
namespace Macrocraft.Sim;

[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)] public partial struct UnitFrame // Its fields are in several files, and none of them needs to be in a certain place.
{
    public int Id, Team, Target; public UnitKind Kind; public Vector2 Pos, Vel; public float Facing, Hp, MaxHp, Radius, Reload, Sight;
    public Phase Phase; public OrderKind Order; public Vector2 OrderPoint; public Package? Package; public Part Part; public int Rule, Aim; public bool ShellComing; public int Sides, Tag; /* the other side could see it at that moment */ public bool Spotted; public bool Carrying; public int Making; public float MakeShare; public UnitKind MakingKind;
}
public struct ShellFrame { public Vector2 Src, Impact, VictimAt; public int Team, Fired, Lands; public float Splash; public bool Revealed; }

/// <summary>Everything needed to draw one instant of a fight. The live game and the replay both draw from these.</summary>
public sealed partial class Frame
{
    public int Tick; public ShellFrame[] Shells = []; public Ev[] Events = []; public int Winner = -1;
    /// <summary>Total fighting strength left on each side, counting units that got away.</summary>
    public float Strength0, Strength1;
    public bool[] Seen = []; public float Minerals;
    /// <summary>Share left of each mineral patch, or null when they never run out.</summary>
    public float[]? Ore;
    /// <summary>How many enemies had got away or through a gate by now.</summary>
    public int GotPast;

    /// <summary>
    /// The world as it stands. Thirty of these a second are kept for as long as a fight lasts, and the units are most of it, so for those (kept) the units lie where the memory's cleaning never moves them.
    /// Moving half a minute of a big battle held everything up for 20 to 40 ms.
    /// </summary>
    public static Frame Of(World w, bool kept = false)
    {
        var f = new Frame { Tick = w.Tick, Minerals = w.Minerals[0], Ore = w.OreShares(), Units = kept ? GC.AllocateUninitializedArray<UnitFrame>(w.Units.Count, pinned: true) : new UnitFrame[w.Units.Count], Shells = new ShellFrame[w.Shells.Count], Events = w.Events.ToArray(), Winner = w.Winner, Seen = new bool[w.Units.Count], Strength0 = w.AwayStrength[0], Strength1 = w.AwayStrength[1], GotPast = w.GotAway[1] };
        for (int i = 0; i < f.Units.Length; i++)
        {
            var u = w.Units[i];
            f.Units[i] = new() { Id = u.Id, Team = u.Team, Kind = u.Kind, Pos = u.Pos, Vel = u.Vel, Facing = u.Facing, Hp = u.Hp, MaxHp = u.S.Hp, Radius = u.S.Radius, Sight = u.S.Sight, Reload = u.Reload / u.S.Cooldown, Phase = u.Phase, Target = u.Target, Order = u.Order.Kind, OrderPoint = u.Order.Point, Package = u.Package, Part = u.RulePart, Rule = u.RuleIndex, Aim = u.AimIndex, ShellComing = u.Shell != null, Sides = w.Sides(u), Tag = u.Tag, Spotted = w.Sees(1 - u.Team, u), Kept = u.KeptFor, Spot = u.Spot, Carrying = u.Carry > 0, Making = u.Making.Count, MakingKind = u.Making.Count > 0 ? u.Making[0] : default, MakeShare = u.Making.Count > 0 ? 1 - u.MakeLeft / w.T[u.Making[0]].BuildTime : 0 };
            f.Units[i].Fill(u, w); f.Units[i].FillBase(u); f.Units[i].FillHorn(u, w); f.Units[i].FillEyes(u, w); f.Seen[i] = u.Team == 0 || w.Sees(0, u) || w.Knows(0, u);
            if (u.Fights && !u.S.Building) { if (u.Team == 0) f.Strength0 += u.S.Cost * u.HpShare; else f.Strength1 += u.S.Cost * u.HpShare; }
        }
        for (int i = 0; i < f.Shells.Length; i++)
        {
            var s = w.Shells[i];
            f.Shells[i] = new() { Src = s.Src, Impact = s.Impact, VictimAt = s.VictimAt, Team = s.Team, Fired = s.Fired, Lands = s.Lands, Splash = s.Splash, Revealed = s.Team == 0 || (s.Lands - w.Tick) * World.Dt <= w.T.ShellReveal };
        }
        f.AddHooks(w); f.AddHorns(w); return f;
    }
}

public sealed partial class Recording
{
    public readonly List<Frame> Frames = new();
    /// <summary>What to call the squads of the fight when the player gave them numbers of their own, by the number each one has in the fight. Null when nobody did. See <see cref="SquadNumbers.Names"/>.</summary>
    public IReadOnlyDictionary<int, string>? Names;
    /// <summary>Puts the player's own numbers into words that were written for the fight, where "squad 1" is the one the fight calls so.</summary>
    public string Named(string words) => Names == null ? words : System.Text.RegularExpressions.Regex.Replace(words, @"\b([Ss])quad (\d+)", m => !Names.TryGetValue(int.Parse(m.Groups[2].Value), out var name) ? m.Value : m.Groups[1].Value == "S" ? name : Story.Lower(name));

    /// <summary>
    /// The frame where the fight turned: the last moment the losing side was still nearly as far ahead as it ever was,
    /// counting each side's losses as a share of everything it ever had on the field. From there it only slid.
    /// </summary>
    public int TurningPoint(int loser = 0)
    {
        if (Frames.Count < 10) return 0;
        float top0 = 1, top1 = 1; foreach (var f in Frames) { top0 = MathF.Max(top0, f.Strength0); top1 = MathF.Max(top1, f.Strength1); }
        // Reinforcements arriving are not a swing, so only count strength going down.
        var lead = new float[Frames.Count];
        for (int i = 1; i < lead.Length; i++) lead[i] = lead[i - 1] - MathF.Max(0, Frames[i - 1].Strength0 - Frames[i].Strength0) / top0 + MathF.Max(0, Frames[i - 1].Strength1 - Frames[i].Strength1) / top1;
        if (loser == 1) for (int i = 0; i < lead.Length; i++) lead[i] = -lead[i];
        float best = lead.Max(), line = best - 0.12f * (best - lead[^1]);
        for (int i = lead.Length - 2; i > 0; i--) if (lead[i] >= line) return i;
        return 0;
    }
}
