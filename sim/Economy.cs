using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>One standing order: keep making something once there is enough money, up to a number. The simplest line a build plan can have.</summary>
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
}

public sealed partial class Unit
{
    // A worker's job: 0 none, 1 to the minerals, 2 mining, 3 carrying home, 4 on the way to build, 5 building.
    public int Node = -1, Site; public Plot? Plot; public bool Hiding, Scouting;
    /// <summary>The building it is busy with was ordered by hand, so no line of a plan calls it away.</summary>
    public bool ByHand;
    public bool IsIdleWorker => Kind == UnitKind.Worker && Job == 0 && Order.Kind == OrderKind.Idle && !Hiding;
    /// <summary>Seconds of work left before a building is finished. Zero means it is ready.</summary>
    public float BuildLeft; public bool Ready => BuildLeft <= 0;
    public Doctrine? Learning; public float LearnLeft;
    /// <summary>Ordered by hand: twice as fast for a moment, and a depot is paid more for what is brought in. Then it has to rest.</summary>
    public float OvertimeLeft, OvertimeWait;
    /// <summary>Somebody decided what soldiers from this building start with, even if that is nothing.</summary>
    public bool Chosen;
    /// <summary>The squad a build plan put it in, and whether that squad's orders have it out fighting.</summary>
    public int Squad; public PlanAct? Mission;
    /// <summary>Which of the last attacks it belongs to, counted by when they set out, so that the first does not wait for the next.</summary>
    public int Wave;
    /// <summary>How near it has come to where its squad is going, and when it last came nearer. Nobody waits for somebody who is stuck.</summary>
    public float Closest; public int CloserAt; public Vector2 ClosestTo;
}

/// <summary>A building that has been paid for but not started: a worker is on its way, or has something else to do first.</summary>
public sealed class Plot { public int Id, Team, Worker; public UnitKind Kind; public Vector2 Pos; public float Paid; }

/// <summary>Everything one side's base knows and is told, apart from its money.</summary>
public sealed class Side
{
    public BuildPlan? Plan; public bool PlanOn = true; public LineState[] States = [];
    /// <summary>The lines of the plan whose scout has gone, since each goes only once. Kept here because replays and copies of a fight share the plan itself.</summary>
    public readonly HashSet<int> Scouted = new();
    /// <summary>The last time a worker came to build something and found the place taken, and what it was. The money comes back.</summary>
    public (int Tick, UnitKind Kind) Refused;
    public Doctrine? Doctrine; public Vector2 Home, Front;
    public readonly List<Plot> Plots = new(); public UnitStats[]? Stats;
    /// <summary>Every enemy ever seen, and when it was last in view.</summary>
    public readonly Dictionary<int, int> Met = new(); /* where each was seen last */ public readonly Dictionary<int, Vector2> MetAt = new(); public readonly Dictionary<UnitKind, int> MetKinds = new();
    public int DangerTick = -99999; public Vector2 Danger; public int[] LookedAt = [];
    /// <summary>When a worker last left to look at the enemy, and when one last got there.</summary>
    public int ScoutLeft = -99999, ScoutSaw = -99999;
    /// <summary>When it first sent everyone it had, and when the workers went after them. Below zero: not yet. And the most who were ever out there at once since then.</summary>
    public int AllOut = -1, WorkersOut = -1, Sent;
    /// <summary>When a plan last called overtime.</summary>
    public int OvertimeTick = -99999;
    /// <summary>Whether it gave up, and since when it has been far enough behind to do so.</summary>
    public bool GaveUp; public int BeatenSince = -1;
    /// <summary>When a crowd of their workers was last in the base, and when it came.</summary>
    public int CrowdAt = -99999, CrowdCame = -99999;
    /// <summary>For the summary at the end.</summary>
    public float Mined, Spent; public int WorkersLost, SoldiersLost, UnitsMade;
    /// <summary>Whether new soldiers start with a package that suits them when nobody chose one.</summary>
    public bool Suits; public readonly Dictionary<UnitKind, Package> Suited = new();
}

public sealed partial class World
{
    public const float TripLoad = 3, MineTime = 2.0f;
    public readonly float[] Minerals = new float[2];
    public readonly Side[] Bases = { new(), new() };
    public IReadOnlyList<Vector2> MineralNodes = [];
    /// <summary>What is left in each mineral patch. Empty when they never run out.</summary>
    public float[] NodeLeft = []; public float NodeSize;
    /// <summary>Good places for a depot.</summary>
    public IReadOnlyList<Vector2> BaseSites = [];
    /// <summary>A whole game: buildings can be placed, minerals run out, and losing the last depot loses.</summary>
    public bool FullBase;
    public static readonly UnitKind[] FromBarracks = [UnitKind.Rifle, UnitKind.Brawler, UnitKind.Shieldbearer, UnitKind.Lobber];
    static readonly UnitKind[] ByHall = [UnitKind.Rifle, UnitKind.Brawler, UnitKind.Shieldbearer, UnitKind.Runner, UnitKind.Medic], ByShop = [UnitKind.Lobber, UnitKind.Keg, UnitKind.Harpooner, UnitKind.Jammer], ByDepot = [UnitKind.Worker];
    public static readonly UnitKind[] Buildings = [UnitKind.Depot, UnitKind.Barracks, UnitKind.Workshop, UnitKind.Tower];
    /// <summary>Everyone a base can train, in the order of the buildings that do it.</summary>
    public static readonly UnitKind[] Trainable = [.. ByDepot, .. ByHall, .. ByShop];

    /// <summary>What a kind of building can train.</summary>
    public UnitKind[] MadeBy(UnitKind b) => b switch { UnitKind.Depot => ByDepot, UnitKind.Barracks => FullBase ? ByHall : FromBarracks, UnitKind.Workshop => ByShop, _ => [] };

    public void SetUpEconomy(Scenario s)
    {
        FullBase = Bases[0].Suits = s.FullBase; foreach (var (k, p) in s.Suited ?? []) Bases[0].Suited[k] = p; BaseSites = s.Sites; MineralNodes = s.Minerals; Minerals[0] = s.StartMinerals; NodeSize = s.NodeSize; _miner = new int[s.Minerals.Count]; _crowd = new int[2, s.Minerals.Count];
        if (NodeSize > 0) NodeLeft = s.Minerals.Select(_ => NodeSize).ToArray();
        if (s.StandingOrders.Count > 0) SetPlan(0, BuildPlan.From(s.StandingOrders));
        if (FullBase)
        {
            Minerals[1] = s.StartMinerals; Bases[0].LookedAt = new int[s.Sites.Count]; Bases[1].LookedAt = new int[s.Sites.Count];
            for (int t = 0; t < 2; t++)
            {
                var tough = Enum.GetValues<UnitKind>().Select(k => { var x = T[k].Clone(); if (x.Building) x.Hp *= T.BuildingToughness; return x; }).ToArray(); Bases[t].Stats = tough;
                foreach (var u in Units) if (u.Team == t) { u.S = tough[(int)u.Kind]; u.Hp = u.S.Hp; if (u.Kind == UnitKind.Depot) Bases[t].Home = u.Pos; }
                Bases[t].Front = Map.PushOut(Bases[t].Home + Dir(new Vector2(Map.Width, Map.Height) / 2 - Bases[t].Home) * 11, 1);
            }
        }
        if (s.Minerals.Count > 0) foreach (var u in Units) if (u.Kind == UnitKind.Worker) u.Job = 1;
        if (s.Rally is { } r) foreach (var u in Units) if (u.S.Building && u.Team == 0) u.Rally = r;
    }

    UnitStats StatsFor(UnitKind k, int team) => Bases[team].Stats?[(int)k] ?? T[k];
    public void SetPlan(int team, BuildPlan? p)
    {
        // Looking at a plan, or changing a word in it, is no reason to send its scouts all over again.
        var s = Bases[team]; var gone = new List<int>(); if (p != null && s.Plan is { } was && was.Name == p.Name)
        {
            var now = p.Lines.Select((l, i) => (l, i)).Where(x => x.l.Do == PlanAct.Scout).Select(x => x.i).ToList(); int n = 0; for (int i = 0; i < was.Lines.Count; i++) if (was.Lines[i].Do == PlanAct.Scout) { if (s.Scouted.Contains(i) && n < now.Count) gone.Add(now[n]); n++; }
        }
        s.Plan = p; s.States = new LineState[p?.Lines.Count ?? 0]; s.Scouted.Clear(); s.Scouted.UnionWith(gone);
    }

    public int CountOf(UnitKind k, int team)
    {
        int n = 0; foreach (var u in Units) if (u.Team == team) { if (u.Kind == k) n++; foreach (var m in u.Making) if (m == k) n++; }
        foreach (var p in Bases[team].Plots) if (p.Kind == k) n++; return n;
    }
    /// <summary>How many mouths there are, counting everyone being trained.</summary>
    public int People(int team) { int n = 0; foreach (var u in Units) if (u.Team == team) n += (u.S.Building ? 0 : 1) + u.Making.Count; return n; }
    /// <summary>How many the finished depots can feed. Without a full base there is no limit.</summary>
    public int Room(int team) { if (!FullBase) return 999; int n = 0; foreach (var u in Units) if (u.Team == team && u.Kind == UnitKind.Depot && u.Ready) n += (int)T.PeoplePerDepot; return n; }

    // ---------------------------------------------------------------- orders to the base

    /// <summary>Handles the orders that are about the base. Returns whether this was one.</summary>
    bool ApplyBase(Command c)
    {
        if (c.Standing != null) SetPlan(c.Team, BuildPlan.From(c.Standing));
        if (c.Plan != null) SetPlan(c.Team, c.Plan);
        if (c.StandingOn is { } on) Bases[c.Team].PlanOn = on;
        if (c.Build is { } what)
        {
            // One of those selected, or else whoever is free. With nobody free it waits for the one with the least to do.
            Unit? Of(IEnumerable<Unit> us) => us.Where(u => u.Kind == UnitKind.Worker && u.Team == c.Team).MinBy(u => Vector2.Distance(u.Pos, c.Point) + 100 * ToDo(u));
            if (Of(c.Units.Select(Get).OfType<Unit>()) is { } picked) StartPlot(picked, what, c.Point, true, c.Queue); else if ((SpareWorker(c.Team, c.Point) ?? Of(Units)) is { } free) StartPlot(free, what, c.Point, true, true); return true;
        }
        if (c.Cancel || c.Overtime || c.Learn != null)
        {
            foreach (int id in c.Units) if (Get(id) is { } b && b.Team == c.Team && b.S.Building)
            {
                if (c.Cancel) Cancel(b); else if (c.Overtime) Overtime(b); else if (Learn(b, c.Learn!.Value)) break;
            }
            return true;
        }
        return c.Plan != null || c.Standing != null || c.StandingOn != null;
    }

    /// <summary>Queues a unit at a building if there is money and room. Returns whether it did.</summary>
    bool Train(Unit b, UnitKind k)
    {
        if (!b.Ready || b.Learning != null || !MadeBy(b.Kind).Contains(k) || b.Making.Count >= 5 || Minerals[b.Team] < T[k].Cost || People(b.Team) >= Room(b.Team)) return false;
        Pay(b.Team, T[k].Cost); b.Making.Add(k); if (b.Making.Count == 1) b.MakeLeft = T[k].BuildTime; return true;
    }
    void Pay(int team, float cost) { Minerals[team] -= cost; Bases[team].Spent += cost; }

    /// <summary>Trains at whichever of these buildings has the shortest queue.</summary>
    bool TrainAt(IEnumerable<Unit> buildings, UnitKind k)
    {
        foreach (var b in buildings.Where(b => b.S.Building).OrderBy(b => b.Making.Count).ThenBy(b => b.Id)) if (Train(b, k)) return true;
        return false;
    }

    /// <summary>Takes back the last thing a building was told to make, or the building itself while it is going up.</summary>
    void Cancel(Unit b)
    {
        if (!b.Ready) { Pay(b.Team, -b.S.Cost * .75f); b.Hp = 0; return; }
        if (b.Learning != null) { b.Learning = null; Pay(b.Team, -T.DoctrineCost); return; }
        if (b.Making.Count == 0) return; Pay(b.Team, -T[b.Making[^1]].Cost); b.Making.RemoveAt(b.Making.Count - 1);
    }

    /// <summary>Only a player's hands can do this. It is what looking after the base yourself is worth.</summary>
    void Overtime(Unit b) { if (!b.Ready || b.OvertimeWait > 0 || MadeBy(b.Kind).Length == 0) return; b.OvertimeLeft = T.OvertimeFor; b.OvertimeWait = T.OvertimeRest; Events.Add(new(EvKind.PackageSet, b.Pos, b.Pos, b.Id, 1, 0)); }

    bool Learn(Unit b, Doctrine d)
    {
        if (b.Kind != UnitKind.Workshop || !b.Ready || b.Making.Count > 0 || b.Learning != null || Knows(b.Team) != null || Minerals[b.Team] < T.DoctrineCost) return false;
        Pay(b.Team, T.DoctrineCost); b.Learning = d; b.LearnLeft = T.DoctrineTime; return true;
    }
    /// <summary>The doctrine a side has or is learning.</summary>
    public Doctrine? Knows(int team) { if (Bases[team].Doctrine is { } d) return d; foreach (var u in Units) if (u.Team == team && u.Learning is { } l) return l; return null; }

    void Learned(int team, Doctrine d)
    {
        Bases[team].Doctrine = d; var st = Bases[team].Stats ??= Enum.GetValues<UnitKind>().Select(k => T[k].Clone()).ToArray();
        void Change(UnitKind k, Action<UnitStats> f) { float was = st[(int)k].Hp; f(st[(int)k]); foreach (var u in Units) if (u.Team == team && u.Kind == k) { u.S = st[(int)k]; u.Hp *= u.S.Hp / was; } }
        if (d == Doctrine.LongBarrels) Change(UnitKind.Rifle, s => s.Range += T.LongBarrels);
        else if (d == Doctrine.HeavyPlates) foreach (var k in new[] { UnitKind.Brawler, UnitKind.Shieldbearer }) Change(k, s => s.Hp *= 1 + T.HeavyPlates);
        else Change(UnitKind.Lobber, s => s.Cooldown /= 1 + T.QuickLoaders);
    }

    // ---------------------------------------------------------------- placing buildings

    /// <summary>Whether a building fits here: on open ground, clear of other buildings, with room to walk around it and to mine. A side goes by what it has seen, so a place that looks taken never gives away a building nobody has found. Whoever stands on the spot sees <paramref name="all"/> there is.</summary>
    public bool CanPlace(UnitKind k, int team, Vector2 p, bool all = false)
    {
        float r = T[k].Radius; if (Map.Blocked(p, r + .5f) || AtTheirDepot(k, team, p, all)) return false;
        foreach (var u in Units) if (u.S.Building && (all || u.Team == team || Knows(team, u)) && Vector2.Distance(u.Pos, p) < u.S.Radius + r + 1.25f) return false;
        foreach (var q in Bases[team].Plots) if (Vector2.Distance(q.Pos, p) < T[q.Kind].Radius + r + 1.25f) return false;
        foreach (var m in MineralNodes) if (Vector2.Distance(m, p) < r + (k == UnitKind.Depot ? 2.6f : 1.3f)) return false;
        return true;
    }

    /// <summary>Towers keep away from the enemy's depots. One worker with three of them won any game in two minutes, before anybody was there to be sent.</summary>
    public bool AtTheirDepot(UnitKind k, int team, Vector2 p, bool all = false) { if (k == UnitKind.Tower) foreach (var u in Units) if (u.Team != team && u.Kind == UnitKind.Depot && (all || Knows(team, u)) && Vector2.Distance(u.Pos, p) < T.TowersKeepOff) return true; return false; }

    /// <summary>Pays for a building and sends a worker to put it up. One that is building already, or is told to wait its turn, gets to it after everything else it has to do.</summary>
    bool StartPlot(Unit w, UnitKind k, Vector2 at, bool byHand = false, bool after = false)
    {
        if (!FullBase || !Buildings.Contains(k) || Minerals[w.Team] < T[k].Cost || !CanPlace(k, w.Team, at)) return false;
        if (k == UnitKind.Workshop && !Has(UnitKind.Barracks, w.Team)) return false; bool waits = ToDo(w) > 0 && (after || w.Job >= 4); if (!waits) Drop(w);
        Pay(w.Team, T[k].Cost); var p = new Plot { Id = ++_plots, Team = w.Team, Worker = w.Id, Kind = k, Pos = at, Paid = T[k].Cost }; Bases[w.Team].Plots.Add(p); w.ByHand = byHand; if (waits) { w.Queue.Add(new() { Kind = OrderKind.Build, Target = p.Id, Point = at, Spot = at, Group = _nextGroup++ }); return true; }
        w.Plot = p; w.Order = default; w.Queue.Clear(); w.Job = 4; w.Hiding = w.Scouting = w.Fending = false; return true;
    }
    int _plots;
    /// <summary>How much a worker has to do before it could begin with something new. Mining can wait, and so can running away.</summary>
    static int ToDo(Unit w) => w.Hiding || w.Scouting ? 0 : (w.Job >= 4 || w.Order.Kind != OrderKind.Idle ? 1 : 0) + w.Queue.Count;
    public bool Has(UnitKind k, int team) { foreach (var u in Units) if (u.Team == team && u.Kind == k && u.Ready) return true; return false; }

    /// <summary>The worker lets go of whatever it was building or still had to build. Anything not started is refunded.</summary>
    void Drop(Unit w) { w.Plot = null; w.Site = 0; var all = Bases[w.Team].Plots; for (int i = all.Count - 1; i >= 0; i--) if (all[i].Worker == w.Id) { Pay(w.Team, -all[i].Paid); all.RemoveAt(i); } }
    /// <summary>Done with a building: on to whatever waits behind it, or else back to the minerals.</summary>
    void Next(Unit w) { w.Plot = null; w.Site = 0; w.Job = 0; if (w.Queue.Count > 0) Finish(w); if (w.Job == 0 && w.Order.Kind == OrderKind.Idle) w.Job = 1; }
    /// <summary>The turn of something a worker had waiting. Walking to minerals or to an unfinished building ends in working there.</summary>
    void TakeUp(Unit w)
    {
        if (w.Order.Kind == OrderKind.Move) PutToWork(w, w.Order.Spot); if (w.Order.Kind != OrderKind.Build) return; int id = w.Order.Target; w.Order = default;
        if (Bases[w.Team].Plots.Find(p => p.Id == id && p.Worker == w.Id) is { } plot) { w.Plot = plot; w.Job = 4; } else Finish(w);
    }

    Unit? SpareWorker(int team, Vector2 near)
    {
        Unit? best = null; float bd = float.MaxValue;
        foreach (var u in Units) if (u.Team == team && u.Kind == UnitKind.Worker && u.Job < 4 && u.Order.Kind == OrderKind.Idle && !u.Hiding) { float d = Vector2.Distance(u.Pos, near) + (u.Carry > 0 ? 4 : 0); if (d < bd) { bd = d; best = u; } }
        return best;
    }

    /// <summary>A free place for a building, chosen the way a careful but unimaginative clerk would.</summary>
    public Vector2? FindSpot(UnitKind k, int team, Place where, Vector2 spot = default)
    {
        var s = Bases[team];
        if (k == UnitKind.Depot && where != Place.Spot)
        {
            Vector2? best = null; float bd = float.MaxValue;
            foreach (var p in BaseSites) { if (!CanPlace(k, team, p) || (KnownNear(team, p, 12))) continue; float d = Walk(s.Home, p); if (d < bd) { bd = d; best = p; } }
            return best;
        }
        var home = s.Home; if (Depots(team).OrderBy(d => Vector2.Distance(d.Pos, home)).FirstOrDefault() is { } alive) home = alive.Pos;
        if (where == Place.AtMinerals)
        {
            // The mineral line with the fewest towers so far.
            float least = float.MaxValue; foreach (var d in Depots(team)) { float n = Units.Count(u => u.Team == team && u.Kind == UnitKind.Tower && Vector2.Distance(u.Pos, d.Pos) < 11) * 100 + Vector2.Distance(d.Pos, home); if (n < least) { least = n; home = d.Pos; } }
        }
        var toward = Dir(new Vector2(Map.Width, Map.Height) / 2 - home); var near = MineralNodes.Where(m => Vector2.Distance(m, home) < 10).ToList(); var ore = near.Count > 0 ? near.Aggregate(Vector2.Zero, (a, m) => a + m) / near.Count : home - toward * 6;
        var c = where switch { Place.Spot => spot, Place.Front => Depots(team).Count() > 1 ? Post(team) : home + toward * 9, Place.AtMinerals => home + Dir(home - ore) * 1.5f + Rotate(Dir(ore - home), MathF.PI / 2) * 4.5f, _ => home + Dir(home - ore) * 5 };
        for (int ring = 0; ring < 14; ring++) for (int i = 0; i < Math.Max(1, ring * 6); i++)
        {
            var p = c + Rotate(new(1, 0), MathF.Atan2(toward.Y, toward.X) + i * MathF.Tau / Math.Max(1, ring * 6)) * ring * 1.1f; if (!CanPlace(k, team, p)) continue;
            // The army gathers in front of the base, so that ground stays open.
            if (where == Place.NearHome && FullBase && Vector2.Distance(p, s.Front) < T[k].Radius + 3.2f) continue;
            // Keep out of the way between a depot and its minerals.
            if (k != UnitKind.Tower && near.Any(m => ToLine(p, home, m) < T[k].Radius + .7f)) continue; if (!Map.Clear(home, p, .3f) && Walk(home, p) > 26) continue; return p;
        }
        return null;
    }
    static float ToLine(Vector2 p, Vector2 a, Vector2 b) { var d = b - a; float t = Math.Clamp(Vector2.Dot(p - a, d) / MathF.Max(1e-6f, d.LengthSquared()), 0, 1); return Vector2.Distance(p, a + d * t); }
    /// <summary>Roughly how far it is on foot.</summary>
    float Walk(Vector2 a, Vector2 b) { float n = 0; for (int i = 0; i < 30 && Vector2.Distance(a, b) > .5f; i++) { var c = Map.Next(a, b, .5f); n += Vector2.Distance(a, c); a = c; } return n; }
    public IEnumerable<Unit> Depots(int team) => Units.Where(u => u.Team == team && u.Kind == UnitKind.Depot && u.Ready);

    // ---------------------------------------------------------------- every step

    float[]? _shares; /// <summary>How much of each patch is left, worked out once a second and shared by the frames in between.</summary>
    public float[]? OreShares() => NodeSize <= 0 ? null : _shares == null || Tick % 30 == 0 ? _shares = NodeLeft.Select(n => n / NodeSize).ToArray() : _shares;

    int[] _miner = [], _taken = []; int[,] _crowd = new int[2, 0];

    void StepEconomy()
    {
        if (MineralNodes.Count == 0) return;
        if (Tick % 15 == 0) for (int t = 0; t < 2; t++) { if (FullBase) Notice(t); RunPlan(t); }
        Array.Clear(_miner); Array.Clear(_crowd); FindDepots();
        foreach (var u in Units) if (u.Node >= 0 && u.Job is 1 or 2 or 3 && u.Node >= 0) { _crowd[u.Team, u.Node]++; if (u.Job == 2) _miner[u.Node] = u.Id; }
        for (int i = 0; i < Units.Count; i++)
        {
            var u = Units[i];
            if (u.S.Building) { if (u.Alive) Produce(u); }
            else if (u.Job != 0) Work(u);
            else if (u.Fending) { if (u.Order.Kind == OrderKind.Idle) { u.Fending = false; u.Job = 1; } }
            else if (u.Scouting) { if (u.Order.Kind == OrderKind.Idle) { u.Scouting = false; u.Job = 1; } else if (u.Queue.Count == 1 && Bases[u.Team].ScoutSaw < Bases[u.Team].ScoutLeft) Bases[u.Team].ScoutSaw = Tick; }
            else if (u.Plot != null || u.Site != 0) Drop(u);
        }
        for (int t = 0; t < 2; t++) for (int i = Bases[t].Plots.Count - 1; i >= 0; i--)
        {
            // The worker who was to build it has died, or been given something else to do.
            var p = Bases[t].Plots[i]; if (Get(p.Worker) is { } w && (w.Plot == p || w.Queue.Exists(o => o.Kind == OrderKind.Build && o.Target == p.Id))) continue; Bases[t].Plots.RemoveAt(i); Pay(t, -p.Paid);
        }
    }

    void Produce(Unit u)
    {
        if (!u.Ready) return;
        float dt = Dt * (u.OvertimeLeft > 0 ? 2 : 1); u.OvertimeLeft -= Dt; u.OvertimeWait -= Dt;
        if (u.Learning is { } d && (u.LearnLeft -= dt) <= 0) { u.Learning = null; Learned(u.Team, d); Events.Add(new(EvKind.Built, u.Pos, u.Pos, u.Id, u.Team, 1)); }
        // A tower is a building that shoots.
        if (u.Fights && (Keep(u) is { } same && CanHit(u, same) ? same : PickDefault(u, u.S.Range, true)) is { } t) { u.Target = t.Id; u.Fire = t; }
        if (u.Making.Count == 0 || (u.MakeLeft -= dt) > 0) return;
        var k = u.Making[0]; u.Making.RemoveAt(0); if (u.Making.Count > 0) u.MakeLeft = T[u.Making[0]].BuildTime;
        var dir = Dir(u.Rally - u.Pos); if (dir == default) dir = new(1, 0);
        var n = Spawn(k, u.Team, u.Pos + dir * (u.S.Radius + T[k].Radius + 0.1f), StartsWith(u, k), MathF.Atan2(dir.Y, dir.X)); n.Tag = u.Tag; Bases[u.Team].UnitsMade++;
        if (k == UnitKind.Worker) n.Job = 1;
        else
        {
            if (Joins(u.Team, k) is { } line) { n.Squad = line.Squad; if (line.Pack != null) n.Package = line.Pack; }
            if (Vector2.Distance(u.Rally, u.Pos) > 1) n.Order = new() { Kind = OrderKind.Attack, Point = Map.PushOut(u.Rally, n.S.Radius) };
        }
        Events.Add(new(EvKind.Spawn, n.Pos, n.Pos, n.Id, n.Team, 1));
    }

    /// <summary>What a new unit starts with. Until somebody chooses a package for the building, a side run by hand gets the one that suits each kind.</summary>
    Package? StartsWith(Unit b, UnitKind k)
    {
        var s = Bases[b.Team]; if (k == UnitKind.Worker) return null; if (b.Chosen || !s.Suits) return b.Package; if (!s.Suited.TryGetValue(k, out var p)) s.Suited[k] = p = Packages.Usual(k, false); return p;
    }

    /// <summary>Sending a worker to minerals, or to a building that is not finished, puts it to work there. Mining never ends, so with something else to do afterwards it only walks there.</summary>
    void PutToWork(Unit u, Vector2 at)
    {
        FindDepots(); if (!MovesOn(u)) for (int i = 0; i < MineralNodes.Count; i++) if (Vector2.Distance(MineralNodes[i], at) < 1.6f) { u.Order = default; u.Node = PickNode(u, MineralNodes[i]); u.Job = u.Carry > 0 ? 3 : 1; return; }
        foreach (var b in Units) if (b.Team == u.Team && b.S.Building && !b.Ready && Vector2.Distance(b.Pos, at) < b.S.Radius + .3f) { u.Order = default; u.Site = b.Id; u.Job = 5; u.ByHand = true; return; }
    }

    /// <summary>Every depot of both sides, finished or not, so that workers need not go through everybody to find theirs. Brought up to date before anyone asks.</summary>
    readonly List<Unit> _depots = new();
    void FindDepots() { _depots.Clear(); foreach (var u in Units) if (u.Kind == UnitKind.Depot) _depots.Add(u); }

    /// <summary>The least crowded patch, preferring ones close by and near a depot of ours.</summary>
    int PickNode(Unit u, Vector2 from)
    {
        int best = -1; float bs = float.MaxValue;
        for (int i = 0; i < MineralNodes.Count; i++)
        {
            if (NodeSize > 0 && NodeLeft[i] <= 0) continue; float home = float.MaxValue; foreach (var b in _depots) if (b.Team == u.Team && b.Ready) home = MathF.Min(home, Vector2.Distance(b.Pos, MineralNodes[i]));
            float s = _crowd[u.Team, i] + Vector2.Distance(from, MineralNodes[i]) / 12 + (home > 11 ? 5 + home / 10 : 0); if (s < bs) { bs = s; best = i; }
        }
        if (best >= 0) _crowd[u.Team, best]++; return best;
    }

    void Work(Unit u)
    {
        if (u.Order.Kind != OrderKind.Idle) { u.Job = 0; Drop(u); return; }
        if (u.Job >= 4) { Construct(u); return; }
        // Whoever was called away with his hands full brings that in before he digs again.
        if (u.Job is 1 or 2 && u.Carry > 0) u.Job = 3;
        if (u.Job is 1 or 2)
        {
            if (u.Node < 0 || (NodeSize > 0 && NodeLeft[u.Node] <= 0)) { u.Job = 1; u.Node = PickNode(u, u.Pos); if (u.Node < 0) { u.Job = 0; return; } }
            var node = MineralNodes[u.Node]; bool wait = u.Job == 1 && _miner[u.Node] != 0 && _miner[u.Node] != u.Id;
            if (Vector2.Distance(u.Pos, node) > (wait ? 1.7f : 1.1f)) { u.Job = 1; u.MoveTo = node; return; }
            // One at a time: anyone else waits for the patch to come free.
            Face(u, node); if (wait) return;
            if (u.Job == 1) { u.Job = 2; u.WorkLeft = MineTime; _miner[u.Node] = u.Id; }
            if ((u.WorkLeft -= Dt) <= 0) { u.Carry = TripLoad; if (NodeSize > 0) { u.Carry = MathF.Min(TripLoad, NodeLeft[u.Node]); NodeLeft[u.Node] -= u.Carry; } u.Job = 3; _miner[u.Node] = 0; }
        }
        else
        {
            Unit? home = null; foreach (var b in _depots) if (b.Team == u.Team && b.Ready && (home == null || Gap(u, b) < Gap(u, home))) home = b;
            if (home == null) return;
            if (Gap(u, home) > 0.25f) { u.MoveTo = home.Pos; return; }
            // Overtime at a depot pays: whatever is brought in while it lasts counts for more.
            float load = u.Carry * (home.OvertimeLeft > 0 ? T.OvertimePay : 1); Minerals[u.Team] += load; Bases[u.Team].Mined += load; Events.Add(new(EvKind.Mined, u.Pos, home.Pos, u.Id, home.Id, load)); u.Carry = 0; u.Job = 1;
            // Think again after every trip, so workers drift from a crowded base to a new one.
            if (u.Node >= 0) _crowd[u.Team, u.Node]--; u.Node = PickNode(u, u.Pos);
        }
    }

    void Construct(Unit u)
    {
        if (u.Job == 4)
        {
            if (u.Plot is not { } p) { Next(u); return; }
            if (Vector2.Distance(u.Pos, p.Pos) > T[p.Kind].Radius + u.S.Radius + .35f) { u.MoveTo = p.Pos; return; }
            u.Plot = null; Bases[u.Team].Plots.Remove(p); if (!CanPlace(p.Kind, u.Team, p.Pos, true))
            {
                // Whatever is in the way is known from now on, or a plan would send somebody here again and again.
                foreach (var e in Units) if (e.Team != u.Team && e.S.Building && !Knows(u.Team, e) && Vector2.Distance(e.Pos, p.Pos) < MathF.Max(T.TowersKeepOff, 6)) Meet(Bases[u.Team], e);
                Pay(u.Team, -p.Paid); Bases[u.Team].Refused = (Tick, p.Kind); Next(u); return;
            }
            var b = Spawn(p.Kind, u.Team, p.Pos, null, u.Team == 0 ? 0 : MathF.PI); if (p.Kind == UnitKind.Depot) _depots.Add(b); b.BuildLeft = T[p.Kind].BuildTime; b.Hp = b.S.Hp * .1f; b.Rally = p.Kind == UnitKind.Depot ? p.Pos : Bases[u.Team].Front; if (Units.FirstOrDefault(x => x != b && x.Team == u.Team && x.Kind == p.Kind) is { } like) { b.Package = like.Package; b.Chosen = like.Chosen; }
            u.Site = b.Id; u.Job = 5; return;
        }
        if (Get(u.Site) is not { } site || site.Ready) { Next(u); return; }
        if (Gap(u, site) > .6f) { u.MoveTo = site.Pos; return; }
        Face(u, site.Pos); site.BuildLeft -= Dt; site.Hp = MathF.Min(site.S.Hp, site.Hp + site.S.Hp * .9f * Dt / T[site.Kind].BuildTime);
        if (site.Ready) { Next(u); Events.Add(new(EvKind.Built, site.Pos, site.Pos, site.Id, site.Team, 0)); }
    }

    /// <summary>With a full base, a side lives as long as one finished depot does, as long as there is anything it can still do, and as long as it does not give up.</summary>
    void JudgeBases()
    {
        if (!Has(UnitKind.Depot, 0)) Winner = 1; else if (!Has(UnitKind.Depot, 1)) Winner = 0; else if (Bases[1].GaveUp) Winner = 0; else if (Bases[0].GaveUp) Winner = 1;
        else if (Tick % Rate == 0 && (Helpless(0), Helpless(1)) is (true, _) or (_, true)) Winner = !Helpless(1) || Helpless(0) && Worth(1) >= Worth(0) ? 1 : 0;
        else if (TimeLimit > 0 && Time >= TimeLimit) Winner = Worth(0) > Worth(1) ? 0 : 1;
    }
}

public partial struct UnitFrame
{
    /// <summary>How much of a building is up: 1 once it is finished.</summary>
    public float Built;
    /// <summary>What a worker is at when nobody has told it anything: 1 to 3 minerals, 4 and 5 a building, 0 nothing.</summary>
    public int Job;
    /// <summary>On its way back and forth between two places.</summary>
    public bool Patrols;
    internal void FillBase(Unit u) { Built = u.Ready ? 1 : 1 - u.BuildLeft / u.S.BuildTime; Job = u.Job; Patrols = u.Order.Loop; }
}
