using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>One standing order: keep making something once there is enough money, up to a number.</summary>
public sealed class StandingOrder
{
    public UnitKind Make { get; set; } = UnitKind.Rifle;
    /// <summary>Only when at least this much is in the bank.</summary>
    public float AtMinerals { get; set; } = 100;
    /// <summary>Stop once this many are alive or being made.</summary>
    public float UpTo { get; set; } = 10;
    /// <summary>Not before this many seconds into the fight.</summary>
    public float After { get; set; }
    public bool On { get; set; } = true;
    public StandingOrder Clone() => (StandingOrder)MemberwiseClone();
    public string Describe() => (After > 0 ? $"After {(int)After / 60}:{(int)After % 60:00}, train" : "Train") + $" a {Make.ToString().ToLowerInvariant()} whenever we have {AtMinerals:0} minerals, until we have {UpTo:0}";
}

public sealed partial class World
{
    public const float TripLoad = 3, MineTime = 2.0f;
    public readonly float[] Minerals = new float[2];
    public IReadOnlyList<Vector2> MineralNodes = [];
    /// <summary>The player's production plan. Checked twice a second, top to bottom.</summary>
    public List<StandingOrder> Standing = new();
    public bool StandingOn = true;
    public static readonly UnitKind[] FromBarracks = [UnitKind.Rifle, UnitKind.Brawler, UnitKind.Shieldbearer, UnitKind.Lobber];

    public void SetUpEconomy(Scenario s)
    {
        MineralNodes = s.Minerals; Minerals[0] = s.StartMinerals; Standing = s.StandingOrders.Select(x => x.Clone()).ToList();
        if (s.Minerals.Count > 0) foreach (var u in Units) if (u.Kind == UnitKind.Worker) u.Job = 1;
        if (s.Rally is { } r) foreach (var u in Units) if (u.S.Building && u.Team == 0) u.Rally = r;
    }

    public int CountOf(UnitKind k, int team) => Units.Sum(u => u.Team != team ? 0 : (u.Kind == k ? 1 : 0) + u.Making.Count(m => m == k));

    /// <summary>Queues a unit at a building if there is money and room. Returns whether it did.</summary>
    bool Train(Unit b, UnitKind k)
    {
        bool can = b.Kind == UnitKind.Barracks ? FromBarracks.Contains(k) : b.Kind == UnitKind.Depot && k == UnitKind.Worker;
        if (!can || b.Making.Count >= 5 || Minerals[b.Team] < T[k].Cost) return false;
        Minerals[b.Team] -= T[k].Cost; b.Making.Add(k); if (b.Making.Count == 1) b.MakeLeft = T[k].BuildTime; return true;
    }

    /// <summary>Trains at whichever of these buildings has the shortest queue.</summary>
    bool TrainAt(IEnumerable<Unit> buildings, UnitKind k)
    {
        foreach (var b in buildings.Where(b => b.S.Building).OrderBy(b => b.Making.Count).ThenBy(b => b.Id)) if (Train(b, k)) return true;
        return false;
    }

    void StepEconomy()
    {
        if (MineralNodes.Count == 0) return;
        if (StandingOn && Tick % 15 == 0)
            foreach (var o in Standing)
            {
                if (!o.On || Time < o.After || Minerals[0] < MathF.Max(o.AtMinerals, T[o.Make].Cost) || CountOf(o.Make, 0) >= o.UpTo) continue;
                // Keep queues short, so money is not locked up in units that are minutes away.
                if (TrainAt(Units.Where(u => u.Team == 0 && u.Making.Count < 2), o.Make)) break;
            }
        for (int i = 0; i < Units.Count; i++)
        {
            var u = Units[i];
            if (u.Making.Count > 0 && (u.MakeLeft -= Dt) <= 0)
            {
                var k = u.Making[0]; u.Making.RemoveAt(0); if (u.Making.Count > 0) u.MakeLeft = T[u.Making[0]].BuildTime;
                var dir = Dir(u.Rally - u.Pos); if (dir == default) dir = new(1, 0);
                var n = Spawn(k, u.Team, u.Pos + dir * (u.S.Radius + T[k].Radius + 0.1f), k == UnitKind.Worker ? null : u.Package, MathF.Atan2(dir.Y, dir.X)); n.Tag = u.Tag;
                if (k == UnitKind.Worker) n.Job = 1; else if (Vector2.Distance(u.Rally, u.Pos) > 1) n.Order = new() { Kind = OrderKind.Attack, Point = Map.PushOut(u.Rally, n.S.Radius) };
                Events.Add(new(EvKind.Spawn, n.Pos, n.Pos, n.Id, n.Team, 1));
            }
            if (u.Job != 0) Work(u);
        }
    }

    void Work(Unit u)
    {
        if (u.Order.Kind != OrderKind.Idle) { u.Job = 0; return; }
        if (u.Job is 1 or 2)
        {
            // Spread out: each worker sticks to its own node.
            var node = MineralNodes[u.Id % MineralNodes.Count];
            if (Vector2.Distance(u.Pos, node) > 1.1f) { u.Job = 1; u.MoveTo = node; return; }
            if (u.Job == 1) { u.Job = 2; u.WorkLeft = MineTime; }
            Face(u, node); if ((u.WorkLeft -= Dt) <= 0) { u.Carry = TripLoad; u.Job = 3; }
        }
        else
        {
            Unit? home = null; foreach (var b in Units) if (b.Team == u.Team && b.Kind == UnitKind.Depot && (home == null || Gap(u, b) < Gap(u, home))) home = b;
            if (home == null) return;
            if (Gap(u, home) > 0.25f) { u.MoveTo = home.Pos; return; }
            Minerals[u.Team] += u.Carry; Events.Add(new(EvKind.Mined, u.Pos, home.Pos, u.Id, home.Id, u.Carry)); u.Carry = 0; u.Job = 1;
        }
    }
}
