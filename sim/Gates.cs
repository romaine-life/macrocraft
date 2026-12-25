using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>A strip of ground the enemy wants to cross. Whoever sets foot on it is through, and out of the fight.</summary>
public readonly record struct Gate(float X, float Y, float W, float H)
{
    public Vector2 Middle => new(X + W / 2, Y + H / 2);
    public bool Covers(Vector2 p) => p.X >= X && p.X <= X + W && p.Y >= Y && p.Y <= Y + H;
    /// <summary>The point of it closest to somewhere else.</summary>
    public Vector2 Nearest(Vector2 p) => new(Math.Clamp(p.X, X, X + W), Math.Clamp(p.Y, Y, Y + H));
    public float Distance(Vector2 p) => Vector2.Distance(p, Nearest(p));
    /// <summary>From one spot a squad keeps a gate shut that is up to this long. Any longer, and it has to go where they come.</summary>
    public const float OneSpot = 16;
    public bool Long => MathF.Max(W, H) > OneSpot;
    /// <summary>Where somebody will come through if he goes on the way he is going. For somebody who stands there, the point closest to him. Null when he is going away from it.</summary>
    public Vector2? Ahead(Vector2 p, Vector2 speed)
    {
        var to = Nearest(p); if (speed.LengthSquared() < .25f) return to; var d = Vector2.Normalize(speed); float far = Vector2.Dot(to - p, d); return far < 0 ? null : Nearest(p + d * far);
    }
    /// <summary>Where to stand in his way: a few steps in front of the place he will come through at.</summary>
    public Vector2? InTheWay(Vector2 p, Vector2 speed) => Ahead(p, speed) is not { } to ? null : Vector2.Distance(p, to) <= 4 ? p : to + Vector2.Normalize(p - to) * 4;
    /// <summary>What people call the part of the gate a point is at: one of its two ends, or null for its middle.</summary>
    public string? EndAt(Vector2 p) => !Long ? null : H > W ? (p.Y < Y + H / 3 ? "north" : p.Y > Y + H * 2 / 3 ? "south" : null) : p.X < X + W / 3 ? "west" : p.X > X + W * 2 / 3 ? "east" : null;
}

public sealed partial class Scenario
{
    /// <summary>Strips of ground to keep them off. <see cref="LetPast"/> says how many may get through before the fight is lost. Rules cannot see them: only the player knows what a squad is guarding.</summary>
    public Gate[] Gates = [];
    /// <summary>A squad that starts this near a gate is there to look after it.</summary>
    public const float GuardWithin = 18;
    /// <summary>Whether whoever starts here has a gate to look after, so that whoever stands in for the player keeps them at their post.</summary>
    public bool HasPost(Vector2 start) { foreach (var g in Gates) if (Vector2.Distance(g.Middle, start) < GuardWithin) return true; return false; }
    /// <summary>Where a squad belongs that starts far from the gate it has to look after: the rally point, if that lies by a gate. Null for everybody else.</summary>
    public Vector2? CaughtOut(Vector2 start) => Gates.Length > 0 && Rally is { } home && HasPost(home) && !HasPost(start) ? home : null;
    /// <summary>The gate closest to a point.</summary>
    public Gate? GateNear(Vector2 p) { Gate? best = null; float bd = float.MaxValue; foreach (var g in Gates) { float d = g.Distance(p); if (d < bd) { bd = d; best = g; } } return best; }
}

public sealed partial class World
{
    /// <summary>Somebody who got through a gate: when, what it was, how far off the player's nearest unit stood, and where it was.</summary>
    public readonly record struct Passed(int Tick, UnitKind Kind, float Nearest, Vector2 At);
    public readonly List<Passed> Through = new();
    /// <summary>The moment the fight was decided. The world goes on for a while after that, only for show, so the goal line keeps to what counted.</summary>
    public int DecidedAt = -1;
    float Counted => DecidedAt >= 0 ? DecidedAt * Dt : Time;
    int ThroughInTime => DecidedAt < 0 ? Through.Count : Through.Count(x => x.Tick < DecidedAt);
    /// <summary>More of them got through the gate than may.</summary>
    public bool GateLost => Winner == 1 && _goal is { Gates.Length: > 0 } g && ThroughInTime > g.LetPast;

    /// <summary>A canvas cart wants nothing at the gate, so it never counts.</summary>
    static bool IsThrough(Scenario s, Unit u) { if (u.Team != 1 || !u.Kind.IsSoldier() || u.Kind == UnitKind.Decoy) return false; foreach (var g in s.Gates) if (g.Covers(u.Pos)) return true; return false; }
    void NoteThrough(Unit u)
    {
        float near = 999; foreach (var o in Units) if (o.Team == 0 && o.Kind.IsSoldier() && o.Alive) near = MathF.Min(near, Gap(u, o));
        Through.Add(new(Tick, u.Kind, near, u.Pos)); Events.Add(new(EvKind.Through, u.Pos, u.Pos, u.Id, u.Team, Through.Count));
    }

    /// <summary>
    /// For whoever stands in for the player: idle units with a gate to look after are told to attack from where they started, each at its own place, once
    /// somebody comes near or when they have wandered off. That place is then the one their rules go by. A squad caught far from its gate is told to attack its way there. False when this squad has no gate to look after.
    /// </summary>
    public bool MindPost(Scenario s, IReadOnlyList<Unit> squad, IEnumerable<Unit> foes)
    {
        if (s.Gates.Length == 0 || squad.Count == 0) return false; Vector2 mid = default, post = default; foreach (var u in squad) { mid += u.Pos; post += u.Start; } mid /= squad.Count; post /= squad.Count;
        var home = s.HasPost(post) ? null : s.CaughtOut(post); if (home == null && !s.HasPost(post)) return false; float near = float.MaxValue; foreach (var e in foes) near = MathF.Min(near, Vector2.Distance(e.Pos, mid));
        if (home is { } gate) { if (near <= 14 || Vector2.Distance(mid, gate) >= 3) Issue(new(0, OrderKind.Attack, squad.Select(u => u.Id).ToArray(), gate)); return true; }
        if (near <= 14 || Vector2.Distance(mid, post) >= 3) foreach (var u in squad) Issue(new(0, OrderKind.Attack, [u.Id], u.Start)); return true;
    }

    /// <summary>When the time is up, whoever has more left wins. Nobody has to beat them all, so nothing on screen may say so.</summary>
    public bool MoreLeftWins;
    /// <summary>A fight against the clock, or any fight whose time is nearly up.</summary>
    bool Hurry => !MoreLeftWins && SurviveFor <= 0 && _goal is not { Holds: true } && !FullBase && (TimeLimit <= 60 || TimeLimit - Counted < 30);
    string HurryLine() => !Hurry ? "" : Winner == 0 ? $"All beaten with {Clock(TimeLimit - Counted)} to spare" : Winner < 0 ? $"Beat them all before time runs out. {Clock(TimeLimit - Time)} left" : Counted >= TimeLimit - Dt / 2 ? "Time ran out" : "";
    string GateLine(int spare)
    {
        int n = ThroughInTime; string who = n == 0 ? "Nobody" : n.ToString(), gate = _goal?.Gates.Length > 1 ? "the gates" : "the gate"; if (Winner >= 0 || spare < 0) return $"{who} through {gate}";
        string left = spare > 0 ? $"{spare} {(n > 0 ? "more " : "")}may still pass" : n == 0 ? "If one gets there, you lose" : "If one more gets there, you lose";
        return $"{(SurviveFor > 0 ? $"Hold {gate} for {Clock(SurviveFor - Time)}. " : "")}{who} through{(SurviveFor > 0 ? "" : $" {gate}")}. {left}{(Hurry ? $". {Clock(TimeLimit - Time)} left" : "")}";
    }
    /// <summary>How the gate went, in one line for the result card. Null when the fight was lost some other way.</summary>
    string? GateStory(Scenario g, bool won)
    {
        int n = ThroughInTime; if (won) return n == 0 ? $"Nobody got through the {(g.Gates.Length > 1 ? "gates" : "gate")}." : $"{n} got through the gate. {(g.LetPast - n <= 0 ? "One more and you'd have lost." : $"You could spare {g.LetPast - n} more.")}";
        if (n <= g.LetPast) return null; var last = Through[n - 1]; float near = MathF.Round(Through.Take(n).Skip(Math.Max(0, n - g.LetPast - 1)).Min(x => x.Nearest));
        string who = n == 1 ? $"A {RuleText.TypeNoun(last.Kind)}" : Through.Take(n).All(x => x.Kind == last.Kind) ? $"{n} {RuleText.TypeNames(last.Kind)}" : $"{n} of them";
        return $"{who} got through the gate, {(n == 1 ? "at" : "the last at")} {PlanText.Clock(last.Tick * Dt)}. {(near >= 900 ? "Nobody was left to stop them." : near < 2.5f ? "Your units were right beside them." : $"The nearest of yours was {near:0} away.")}";
    }
}
