using System.Numerics;
namespace Macrocraft.Sim;

public struct UnitFrame
{
    public int Id, Team, Target; public UnitKind Kind; public Vector2 Pos, Vel; public float Facing, Hp, MaxHp, Radius, Reload;
    public Phase Phase; public OrderKind Order; public Vector2 OrderPoint; public Package? Package; public Part Part; public int Rule, Aim; public bool ShellComing; public int Sides, Tag; public bool Carrying; public int Making; public float MakeShare; public UnitKind MakingKind;
}
public struct ShellFrame { public Vector2 Src, Impact, VictimAt; public int Team, Fired, Lands; public float Splash; public bool Revealed; }

/// <summary>Everything needed to draw one instant of a fight. The live game and the replay both draw from these.</summary>
public sealed class Frame
{
    public int Tick; public UnitFrame[] Units = []; public ShellFrame[] Shells = []; public Ev[] Events = []; public int Winner = -1;
    /// <summary>Total fighting strength left on each side.</summary>
    public float Strength0, Strength1;
    public bool[] Seen = []; public float Minerals;

    public static Frame Of(World w)
    {
        var f = new Frame { Tick = w.Tick, Minerals = w.Minerals[0], Units = new UnitFrame[w.Units.Count], Shells = new ShellFrame[w.Shells.Count], Events = w.Events.ToArray(), Winner = w.Winner, Seen = new bool[w.Units.Count] };
        var seen = new HashSet<int>(w.SeenBy(0).Select(u => u.Id));
        for (int i = 0; i < f.Units.Length; i++)
        {
            var u = w.Units[i];
            f.Units[i] = new() { Id = u.Id, Team = u.Team, Kind = u.Kind, Pos = u.Pos, Vel = u.Vel, Facing = u.Facing, Hp = u.Hp, MaxHp = u.S.Hp, Radius = u.S.Radius, Reload = u.Reload / u.S.Cooldown, Phase = u.Phase, Target = u.Target, Order = u.Order.Kind, OrderPoint = u.Order.Point, Package = u.Package, Part = u.RulePart, Rule = u.RuleIndex, Aim = u.AimIndex, ShellComing = u.Shell != null, Sides = w.Sides(u), Tag = u.Tag, Carrying = u.Carry > 0, Making = u.Making.Count, MakingKind = u.Making.Count > 0 ? u.Making[0] : default, MakeShare = u.Making.Count > 0 ? 1 - u.MakeLeft / w.T[u.Making[0]].BuildTime : 0 };
            f.Seen[i] = u.Team == 0 || seen.Contains(u.Id);
            if (u.Fights) { if (u.Team == 0) f.Strength0 += u.S.Cost * u.HpShare; else f.Strength1 += u.S.Cost * u.HpShare; }
        }
        for (int i = 0; i < f.Shells.Length; i++)
        {
            var s = w.Shells[i];
            f.Shells[i] = new() { Src = s.Src, Impact = s.Impact, VictimAt = s.VictimAt, Team = s.Team, Fired = s.Fired, Lands = s.Lands, Splash = s.Splash, Revealed = s.Team == 0 || (s.Lands - w.Tick) * World.Dt <= w.T.ShellReveal };
        }
        return f;
    }
}

public sealed class Recording
{
    public readonly List<Frame> Frames = new();
    public void Add(World w) => Frames.Add(Frame.Of(w));

    /// <summary>
    /// The frame where the fight turned: after it, our share of the strength on the field never again recovers to what it was.
    /// Found as the start of the steepest two-second slide that ends in the losing side staying behind.
    /// </summary>
    public int TurningPoint(int loser = 0)
    {
        if (Frames.Count < 10) return 0;
        float Share(Frame f) { float t = f.Strength0 + f.Strength1; if (t <= 0) return .5f; float s = f.Strength0 / t; return loser == 0 ? s : 1 - s; }
        int span = 2 * World.Rate, best = 0; float worst = 0;
        for (int i = 0; i + 5 < Frames.Count; i++)
        {
            float drop = Share(Frames[i]) - Share(Frames[Math.Min(Frames.Count - 1, i + span)]);
            // Early slides matter more than the final rout.
            drop *= 0.35f + Share(Frames[i]);
            if (drop > worst + 0.004f) { worst = drop; best = i; }
        }
        return best;
    }
}
