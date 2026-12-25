using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>A block of units that starts, or arrives, together.</summary>
public sealed partial record Squad(int Team, UnitKind Kind, int Count, float X, float Y)
{
    public Package? Package { get; init; }
    /// <summary>Seconds into the fight that it appears. Zero means it is there from the start.</summary>
    public float At { get; init; }
    /// <summary>Where it attacks toward, or null to stay put until something comes into view.</summary>
    public Vector2? Attack { get; init; }
    /// <summary>Seconds after appearing that it sets off.</summary>
    public float Delay { get; init; }
    public int PerRow { get; init; } = 4;
    /// <summary>Stands in a ring this far from its middle, faces outward, instead of in rows. Nought means rows.</summary>
    public float Ring { get; init; }
    public float Facing { get; init; }
    /// <summary>Control group the player's units start in.</summary>
    public int Group { get; init; }
    public bool Protect { get; init; }
}

/// <summary>One fight, always the same: map, squads, what the player is given and what wins.</summary>
public sealed partial class Scenario
{
    public string Id = "", Title = "", Brief = "", Lesson = "", Hint = "";
    /// <summary>What the result says in place of the lesson after the very first loss, for a fight whose lesson gives the answer away. The lesson itself comes with the second loss.</summary>
    public string Nudge = "";
    /// <summary>The mistakes the lesson is about. After a loss it is only given to a player who was shown to have made one of them.</summary>
    public Fault[] Answers = [];
    /// <summary>The squad the lesson is about, or 0 if it is about nobody in particular. When several causes mattered about as much, the one about this squad is told, and the lesson never stands under a cause that is about another squad.</summary>
    public int LessonSquad;
    public float Width = 48, Height = 32; public Wall[] Walls = []; /// <summary>Paint and light only.</summary>
    public TableTop Table;
    public List<Squad> Squads = new();
    public List<Package> Given = new();
    /// <summary>The packages go on the keys in the order they are listed, because the player decided which key each is on. Everywhere else a package has a key of its own (HomeKeys.cs).</summary>
    public bool KeysInOrder;
    /// <summary>In a fight with a whole base: what new soldiers of a kind start with, where the player has a version of their own of the package that suits them.</summary>
    public Dictionary<UnitKind, Package>? Suited;
    public bool CanEdit, Economy;
    /// <summary>The fight asks for a rule of the player's own: it is lost with everything they have been handed, by hand, without hands and with both, and won by one thing they write themselves. `Balance.dll campaign` and OwnRuleTests hold it to that.</summary>
    public bool OwnRule;
    /// <summary>The first try is by hand. The package is handed over once the player has lost, or won without it.</summary>
    public bool HandsFirst;
    public float SurviveFor, TimeLimit = 240;
    /// <summary>A clear day over open ground: both sides see each other from the start, and there is no fog.</summary>
    public bool ClearDay;
    /// <summary>When the time is up, whoever has more left wins, as in a round against a rival.</summary>
    public bool MoreLeftWins;
    public float StartMinerals;
    /// <summary>A whole game with two bases. Minerals run out after <see cref="NodeSize"/>, and depots go on <see cref="Sites"/>.</summary>
    public bool FullBase; public float NodeSize; public List<Vector2> Sites = new(); public BuildPlan? EnemyPlan;
    public List<Vector2> Minerals = new(); public List<StandingOrder> StandingOrders = new(); public Vector2? Rally;

    /// <summary>Anything but zero: everybody starts a little out of line, always in the same way for the same number. That way a fight can come round again without being the same to the last hit point, and still be watched, taken over and opened in the lab.</summary>
    public ulong Varied; /// <summary>How far out of line. There is .25 between units, so nobody stands in anybody.</summary>
    public const float Loose = .12f;

    /// <param name="jitter">Zero gives the fixed fight. The lab uses small shifts to test how sturdy a package is.</param>
    public World Build(Tuning tuning, ulong seed = 1, float jitter = 0, Func<Squad, Package?>? pick = null)
    {
        if (jitter == 0 && Varied != 0) (seed, jitter) = (Varied, Loose);
        var w = new World(new Map(Width, Height, Walls), tuning, seed) { SurviveFor = SurviveFor, TimeLimit = TimeLimit, NoFog = ClearDay, MoreLeftWins = MoreLeftWins };
        w.SetUpObjective(this); w.Schedule(Squads, jitter, pick);
        w.SetUpEconomy(this); if (EnemyPlan != null) w.SetPlan(1, EnemyPlan.Clone());
        return w;
    }
}

public sealed partial class World
{
    readonly List<(int Tick, Squad S, int[]? Units)> _waves = new();
    float _jitter; Func<Squad, Package?>? _pick;
    /// <summary>Control groups the player starts with.</summary>
    public readonly Dictionary<int, List<int>> StartGroups = new();

    public void Schedule(IEnumerable<Squad> squads, float jitter = 0, Func<Squad, Package?>? pick = null)
    {
        _jitter = jitter; _pick = pick;
        foreach (var s in squads) if (s.At <= 0) Arrive(s); else _waves.Add(((int)(s.At * Rate), s, null));
        MoreComing = _waves.Any(x => x.Units == null && x.S.Team == 1);
        Look();
    }

    void Arrive(Squad s)
    {
        float gap = T[s.Kind].Radius * 2 + 0.25f; int rows = (s.Count + s.PerRow - 1) / s.PerRow; var ids = new List<int>();
        for (int i = 0; i < s.Count; i++)
        {
            int row = i / s.PerRow, col = i % s.PerRow, inRow = Math.Min(s.PerRow, s.Count - row * s.PerRow);
            var p = new Vector2(s.X + (row - (rows - 1) / 2f) * gap * (s.Team == 0 ? -1 : 1), s.Y + (col - (inRow - 1) / 2f) * gap);
            float look = s.Facing != 0 ? s.Facing : s.Team == 0 ? 0 : MathF.PI; if (s.Ring > 0) { look += i * MathF.Tau / s.Count; p = new Vector2(s.X, s.Y) + new Vector2(MathF.Cos(look), MathF.Sin(look)) * s.Ring; }
            if (_jitter > 0) p += new Vector2(Rand() - .5f, Rand() - .5f) * 2 * _jitter;
            var u = Spawn(s.Kind, s.Team, p, _pick != null ? _pick(s) : s.Package, look);
            u.Tag = s.Group; u.Arrived = _arrivals; ids.Add(u.Id); if (s.Protect) Protect = u.Id; Enlist(u, s);
            Events.Add(new(EvKind.Spawn, u.Pos, u.Pos, u.Id, s.Team, 0));
        }
        _arrivals++; GiveHorn(s, ids);
        if (s.Group > 0) { if (!StartGroups.TryGetValue(s.Group, out var g)) StartGroups[s.Group] = g = new(); g.AddRange(ids); }
        if (s.Attack != null) _waves.Add((Tick + (int)((s.Delay + (_jitter > 0 ? Rand() * _jitter : 0)) * Rate), s, ids.ToArray()));
    }

    void StepWaves()
    {
        StepMarch(); if (_waves.Count == 0) return;
        for (int i = 0; i < _waves.Count; i++)
        {
            var (t, s, ids) = _waves[i]; if (t > Tick) continue;
            _waves.RemoveAt(i--);
            if (ids == null) Arrive(s);
            else { Apply(new(s.Team, OrderKind.Attack, ids, s.Attack!.Value)); if (s.Team == 1) _sent.UnionWith(ids); }
        }
        MoreComing = _waves.Any(x => x.Units == null && x.S.Team == 1);
    }
}
