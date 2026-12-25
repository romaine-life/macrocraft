using System.Numerics;
namespace Macrocraft.Sim;

// What a fight can be about besides killing everyone. Each is a few fields on the Scenario (or on one Squad), and any mix of them works:
//   hold a ring that may move       Spots, HoldFor, and TimeLimit for how long there is to do it
//   walk somebody home              Squad.March (and Squad.Porter) on your side, and BringHome
//   catch whoever runs away         Squad.March on theirs, and LetPast
//   keep a gate shut                Gates and LetPast, and SurviveFor for how long, if not until they are all beaten (see Gates.cs)
//   win before time runs out        a TimeLimit of a minute or less
//   burn one thing before the bell  Squad.Target and TimeLimit
//   keep one thing standing         Squad.Protect and SurviveFor
// GoalText is the one line shown on screen. game/GoalMarks.cs draws the marks on the ground and on the small map.

public sealed partial record Squad
{
    /// <summary>Walks this route and leaves at the end of it instead of fighting. Takes no orders.</summary>
    public Vector2[]? March { get; init; }
    /// <summary>Walks slowly under a heavy load, and is much tougher than a worker. Its numbers are in the tuning panel.</summary>
    public bool Porter { get; init; }
    /// <summary>The fight is won when every one of these is gone, whatever else is left.</summary>
    public bool Target { get; init; }
}

public sealed partial class Scenario
{
    /// <summary>Where the ring to hold is. With more than one place it moves on to the next every <see cref="SpotEvery"/> seconds, round and round.</summary>
    public Vector2[] Spots = [];
    public float SpotSize = 5, SpotEvery = 20;
    /// <summary>Seconds the ring has to be held, all added up. The fight is lost as soon as there is not enough time left for that.</summary>
    public float HoldFor;
    /// <summary>Share of the units still alive that must stand in the ring for it to count as held.</summary>
    public float SpotShare = 0.5f;
    /// <summary>How many enemies may get through a gate, or to the end of their route, before the fight is lost.</summary>
    public int LetPast;
    /// <summary>How many of the player's walkers must reach the end of their route.</summary>
    public int BringHome;
    /// <summary>What the walkers or the target are called on screen, as one and as many.</summary>
    public string One = "porter", Many = "porters";

    public bool Holds => HoldFor > 0 && Spots.Length > 0;
    public bool HasObjective => Holds || Gates.Length > 0 || Squads.Any(q => q.March != null || q.Target);
    /// <summary>What sets a fight apart when everybody only has to be beaten, in a few words.</summary>
    public string? About;
    /// <summary>What it takes to win, in a few words, for lists of fights.</summary>
    public string GoalName => About ?? (Holds ? Spots.Length > 1 ? "Hold a ring that moves" : "Hold the ring" : BringHome > 0 ? $"Walk the {One} home" : Gates.Length > 0 ? "Keep a gate shut" : Squads.Any(q => q.Team == 1 && q.March != null) ? $"Catch the {Many}" : Squads.Any(q => q.Target) ? $"Destroy the {One} in time" : Squads.Any(q => q.Protect) ? "Keep it standing" : SurviveFor > 0 ? "Hold out" : "Beat them all");
    /// <summary>Where each side's walkers are heading.</summary>
    public IEnumerable<(int Team, Vector2[] Route)> Routes => Squads.Where(q => q.March != null).Select(q => (q.Team, q.March!)).DistinctBy(x => (x.Team, x.Item2[^1]));
    int SpotNumber(float time) => (int)(time / SpotEvery) % Spots.Length;
    public Vector2 SpotAt(float time) => Spots[SpotNumber(time)];
    public Vector2 SpotAfter(float time) => Spots[(SpotNumber(time) + 1) % Spots.Length];
    /// <summary>Seconds until the ring moves, or nothing if it stays where it is.</summary>
    public float? SpotMovesIn(float time) => Spots.Length < 2 ? null : SpotEvery - time % SpotEvery;
    /// <summary>How many of the units left must stand in the ring.</summary>
    public int NeededInRing(int alive) => Math.Max(1, (int)MathF.Ceiling(alive * SpotShare - 0.001f));
}

public sealed partial class World
{
    /// <summary>How near the end of its route a walker must come to be away.</summary>
    public const float ExitSize = 2.5f;
    sealed class Walker
    {
        public Vector2[] Way = []; public int At, From; public Vector2 Start;
        float Left(Vector2 from, int i) { float d = Vector2.Distance(from, Way[i]); for (; i + 1 < Way.Length; i++) d += Vector2.Distance(Way[i], Way[i + 1]); return d; }
        public float Share(Vector2 p) => 1 - Left(p, At) / MathF.Max(0.1f, Left(Start, 0));
    }
    readonly Dictionary<int, Walker> _march = new(); readonly HashSet<int> _targets = new();
    Scenario? _goal; float _walked, _homeHealth; bool _runaways, _hasTargets; int _heldTicks;

    /// <summary>Units of each side that reached the end of their route, or the gate.</summary>
    public readonly int[] GotAway = new int[2];
    /// <summary>The strength those units left with. They are off the field, but nobody beat them, so it is not a loss.</summary>
    public readonly float[] AwayStrength = new float[2];
    /// <summary>Seconds the ring has been held so far, and whether it is being held this instant.</summary>
    public float HeldSeconds => _heldTicks * Dt; public bool Held { get; private set; }
    /// <summary>Seconds the player can still afford to spend outside the ring.</summary>
    public float SpareSeconds => _goal is { Holds: true } g ? TimeLimit - Counted - (g.HoldFor - HeldSeconds) : 0;
    public bool IsTarget(int id) => _targets.Contains(id);
    public bool IsMarching(int id) => _march.ContainsKey(id);

    internal void SetUpObjective(Scenario s)
    {
        _goal = s.HasObjective ? s : null; _runaways = s.Squads.Any(q => q.Team == 1 && q.March != null); _hasTargets = s.Squads.Any(q => q.Target);
    }

    void Enlist(Unit u, Squad s)
    {
        if (s.Porter) { u.S = u.S.Clone(); u.S.Hp = T.PorterHp; u.S.Speed = T.PorterSpeed; u.S.Radius = 0.6f; u.S.Threat = 1; u.Hp = u.S.Hp; }
        if (s.Target) _targets.Add(u.Id);
        if (s.March != null) { u.Carry = 1; _march[u.Id] = new() { Way = s.March, Start = u.Pos, From = Tick + (int)(s.Delay * Rate) }; }
    }

    void StepMarch()
    {
        if (_goal == null) return; List<Unit>? gone = null;
        foreach (var u in Units)
        {
            if (!_march.TryGetValue(u.Id, out var m)) { if (IsThrough(_goal, u)) { NoteThrough(u); (gone ??= new()).Add(u); } continue; }
            if (Tick < m.From) continue; bool last = m.At == m.Way.Length - 1; float d = Vector2.Distance(u.Pos, m.Way[m.At]);
            if (last && d < ExitSize) { (gone ??= new()).Add(u); continue; }
            if (!last && d < 2.6f) m.At++; if (u.Team == 0) _walked = MathF.Max(_walked, m.Share(u.Pos));
            u.Order = new() { Kind = OrderKind.Move, Point = m.Way[m.At], Group = -1 };
        }
        if (gone != null) foreach (var u in gone) { GotAway[u.Team]++; if (u.Fights) AwayStrength[u.Team] += u.S.Cost * u.HpShare; if (u.Team == 0) _homeHealth = u.HpShare; Units.Remove(u); u.Gone = true; u.LastSeen = 0; _march.Remove(u.Id); _seen[0].Remove(u); _seen[1].Remove(u); }
    }

    int Walking(int team) { int n = 0; foreach (var u in Units) if (u.Team == team && _march.ContainsKey(u.Id)) n++; return n; }
    int StillToCome(int team, Func<Squad, bool> which) => _waves.Sum(x => x.Units == null && x.S.Team == team && which(x.S) ? x.S.Count : 0);

    /// <summary>Decides the fight if its goal is met or out of reach. True means the usual rule, that killing everyone wins, does not apply.</summary>
    bool JudgeObjective()
    {
        if (_goal is not { } g) return false;
        if (g.BringHome > 0) { if (GotAway[0] >= g.BringHome) Winner = 0; else if (GotAway[0] + Walking(0) + StillToCome(0, q => q.March != null) < g.BringHome) Winner = 1; }
        if (Winner < 0 && (_runaways || g.Gates.Length > 0)) { if (GotAway[1] > g.LetPast) Winner = 1; else if (g.Gates.Length == 0 && Walking(1) + StillToCome(1, q => q.March != null) == 0) Winner = 0; }
        if (Winner < 0 && _hasTargets) { bool left = StillToCome(1, q => q.Target) > 0; foreach (var u in Units) left |= _targets.Contains(u.Id); if (!left) Winner = 0; }
        if (!g.Holds || Winner >= 0) return Winner >= 0;

        var at = g.SpotAt(Time - Dt); int all = 0, on = 0; foreach (var u in Units) if (u.Team == 0 && u.Kind.IsSoldier()) { all++; if (Vector2.Distance(u.Pos, at) <= g.SpotSize) on++; }
        Held = all > 0 && on >= g.NeededInRing(all); if (Held) _heldTicks++;
        if (HeldSeconds >= g.HoldFor - 0.001f) Winner = 0; else if (all == 0 || (Protect != 0 && Get(Protect) == null) || SpareSeconds < 0) Winner = 1;
        return true;
    }

    static string Clock(float s) { int n = Math.Max(0, (int)MathF.Ceiling(s)); return $"{n / 60}:{n % 60:00}"; }
    static string Secs(float s) { int n = Math.Max(0, (int)MathF.Ceiling(s)); return n == 1 ? "1 second" : $"{n} seconds"; }

    /// <summary>The goal line and the words for the result, written when the fight is decided. On screen the world goes on for a moment after that, only for show.</summary>
    string? _lastLine, _told;
    void Decided() { DecidedAt = Tick; _lastLine = GoalText(); _told = HowItWent(); }

    /// <summary>What this fight is about and how it stands, in one line. Empty when it is simply about winning.</summary>
    public string GoalText()
    {
        if (_lastLine != null) return _lastLine; bool over = Winner >= 0, won = Winner == 0;
        if (_goal is { } g)
        {
            if (g.Holds) return won ? $"You held the ring, with {Secs(SpareSeconds)} to spare" : over ? $"You held the ring for {Secs(MathF.Floor(HeldSeconds))} of the {g.HoldFor:0}" : $"Hold the ring for {Secs(g.HoldFor - HeldSeconds)} more. {Secs(SpareSeconds)} to spare{(Held || Tick == 0 ? "" : ", and running out")}";
            if (g.BringHome > 0)
            {
                if (over) return won ? GotAway[0] >= g.BringHome ? $"The {g.One} is home" : $"All beaten, and the {g.One} is safe" : Walking(0) > 0 ? "Time ran out" : $"The {g.One} didn't make it";
                int all = GotAway[0] + Walking(0) + StillToCome(0, q => q.March != null);
                return g.BringHome == 1 && all <= 1 ? $"Get the {g.One} to the marked ring" : $"Get {g.BringHome} {g.Many} to the marked ring: {GotAway[0]} there, {all - GotAway[0]} on the way";
            }
            int spare = g.LetPast - GotAway[1];
            if (g.Gates.Length > 0) return GateLine(spare);
            if (_runaways && over) return $"{(GotAway[1] == 0 ? "Nobody" : GotAway[1])} got away";
            if (_runaways) { int left = Walking(1) + StillToCome(1, q => q.March != null); return $"{left} {(left == 1 ? g.One : g.Many)} left. {(spare <= 0 ? "No more may get away" : $"{spare} may still get away")}"; }
            if (_hasTargets) return won ? $"The {g.One} came down with {Clock(TimeLimit - Counted)} to spare" : over ? $"The {g.One} is still standing" : $"Destroy the {g.One}. {Clock(TimeLimit - Time)} left";
        }
        if (Protect != 0 && SurviveFor > 0) return $"Keep the {GetAny(Protect)?.S.Name.ToLowerInvariant() ?? "depot"} standing for {Clock(SurviveFor - Counted)}";
        return SurviveFor > 0 ? $"Hold out for {Clock(SurviveFor - Counted)}" : HurryLine();
    }

    /// <summary>The goal is close to being lost, so its line should stand out.</summary>
    public bool GoalAtRisk => Winner != 0 && (Hurry && TimeLimit - Counted < 8 || _goal is { } g && (g.Holds ? SpareSeconds < 8 || (!Held && Tick > 0) : g.Gates.Length > 0 || _runaways ? GotAway[1] >= g.LetPast && GotAway[1] > 0 : _hasTargets ? TimeLimit - Counted < 15 : g.BringHome > 0 && Units.Any(u => u.Team == 0 && _march.ContainsKey(u.Id) && u.HpShare < .4f)));

    /// <summary>Puts how the goal went first in the story of the fight, in place of the usual line about time running out.</summary>
    public void TellGoal(Story s)
    {
        if ((DecidedAt >= 0 ? _told : HowItWent()) is not { } line) return;
        s.Lines.RemoveAll(l => l.StartsWith("Time ran out with") || l.StartsWith("You took down") || l.StartsWith("You lost")); s.Lines.Insert(0, line); if (s.Lines.Count > 2) s.Lines.RemoveRange(2, s.Lines.Count - 2);
    }
    string? HowItWent()
    {
        if (_goal is not { } g) return null; bool won = Winner == 0, alive = Units.Any(u => u.Team == 0 && u.Kind.IsSoldier()); static string Pct(float x) => $"{MathF.Round(x * 100):0}%";
        if (g.Holds) return won ? $"You held the ring for {Secs(g.HoldFor)}, with {Secs(SpareSeconds)} to spare." : $"You held the ring for {Secs(MathF.Floor(HeldSeconds))} of the {g.HoldFor:0} you needed{(alive ? ", and there wasn't time for the rest." : ".")}";
        if (g.BringHome > 0)
        {
            var walker = Units.Find(u => u.Team == 0 && _march.ContainsKey(u.Id)); if (won && GotAway[0] >= g.BringHome) return $"The {g.One} got there with {Pct(MathF.Max(.01f, _homeHealth))} of its health left.";
            if (won) return walker == null ? $"You beat them all before the {g.One} set off." : $"You beat them all with the {g.One} still on its way. It had {Pct(MathF.Max(.01f, walker.HpShare))} of its health left.";
            return $"{(walker == null ? $"The {g.One} was killed" : $"Time ran out with the {g.One}")} {Pct(_walked)} of the way there.";
        }
        if (g.Gates.Length > 0) return GateStory(g, won);
        if (_runaways) { int n = GotAway[1]; return $"{(n == 0 ? $"None of the {g.Many}" : $"{n} {(n == 1 ? g.One : g.Many)}")} got away."; }
        if (_hasTargets) return won ? $"The {g.One} came down with {Clock(TimeLimit - Counted)} to spare." : alive ? $"Time ran out with {Pct(Units.Where(u => IsTarget(u.Id)).Sum(u => u.HpShare))} of the {g.One} still standing." : null;
        return null;
    }
}
