using System.Numerics; using System.Text.Json; using System.Text.Json.Serialization;
namespace Macrocraft.Sim;

/// <summary>What both sides bring from some round on, and where they meet.</summary>
public sealed record RivalStage(Ground Ground, (UnitKind Kind, int Count)[] Army, string News = "");

/// <summary>One of the opponents: how they begin, what they like, and what they would never do.</summary>
public sealed class RivalPerson
{
    public string Id = "", Name = "", Title = "", About = "", Tell = "";
    public RivalStage[] Stages = [];
    /// <summary>The package each kind of unit starts with, and what they switch to when they throw everything out.</summary>
    public Func<UnitKind, Package> Opening = null!; public Func<UnitKind, Package[]> Fresh = _ => [];
    /// <summary>How much they like a rule. Null means they would never use it.</summary>
    public Func<UnitKind, Rule, float?> Likes = (_, _) => 0;
    /// <summary>Often changes two things at once.</summary>
    public bool Two;
    public string[] Hello = [], OnWin = [], OnLoss = [], Stuck = [], Dull = []; public string WonMatch = "", LostMatch = "";
}

/// <summary>One finished round, as the score sheet shows it. Winner is 0 for you, 1 for them, -1 for level.</summary>
public sealed record RivalRound(int Winner, string Change);

/// <summary>A match against a rival: the score, their packages, and what they have seen of you.</summary>
public sealed class RivalMatch
{
    public const int Goal = 5, StageRounds = 3; public const float RoundTime = 90;
    public string Who { get; set; } = "rusk"; public int You { get; set; } public int Them { get; set; } public int Seed { get; set; } = 1;
    public Dictionary<UnitKind, Package> Theirs { get; set; } = new();
    /// <summary>What they have seen of each kind of your units, with the newest round counting for most.</summary>
    public Dictionary<UnitKind, Habit> Seen { get; set; } = new();
    /// <summary>They still have to make up their mind about the last round. Saved, so a match put down while they think can be picked up later.</summary>
    public bool Pondering { get; set; }
    /// <summary>Their packages from before they last did something out of boredom, until they change again.</summary>
    public Dictionary<UnitKind, Package>? Whim { get; set; }
    public List<RivalRound> Rounds { get; set; } = new(); public RivalThought? Thought { get; set; }
    /// <summary>The package each kind of your units ended the last round with, by name.</summary>
    public Dictionary<UnitKind, string> Yours { get; set; } = new();
    [JsonIgnore] public int Played => Rounds.Count; [JsonIgnore] public bool Over => You >= Goal || Them >= Goal; [JsonIgnore] public RivalPerson Person => Rivals.Get(Who);

    public static RivalMatch Start(string who, int seed = 1) { var m = new RivalMatch { Who = who, Seed = seed }; m.Arm(0); return m; }
    /// <summary>Gives every kind of unit in that round's army a package if it has none yet.</summary>
    void Arm(int round) { foreach (var (k, _) in StageAt(round).Army) if (!Theirs.ContainsKey(k)) Theirs[k] = Person.Opening(k); }
    public RivalStage StageAt(int round) => Person.Stages[Math.Min(round / StageRounds, Person.Stages.Length - 1)];
    /// <summary>What arrives after this round, if anything does.</summary>
    [JsonIgnore] public RivalStage? Coming => (Played + 1) % StageRounds == 0 && StageAt(Played + 1) != StageAt(Played) ? StageAt(Played + 1) : null;

    /// <summary>Writes down a round and what they saw of you in it. They change something after any round they did not win, and also once they are well ahead and bored of winning.</summary>
    public void Finish(int winner, Dictionary<UnitKind, Habit> saw)
    {
        Rounds.Add(new(winner, "")); if (winner == 0) You++; else if (winner == 1) Them++; foreach (var (k, h) in saw) Seen[k] = Habit.Blend(Seen.GetValueOrDefault(k), h);
        Thought = null; Arm(Played); Pondering = !Over && (winner != 1 || (Them - You >= 2 && Rounds.Count > 1 && Rounds[^2].Winner == 1));
    }
    /// <summary>Takes in what they worked out after a round.</summary>
    public void Take(RivalThought t) { Pondering = false; if (t.Changes.Count > 0) Whim = t.Bored ? t.Now.Keys.Where(Theirs.ContainsKey).ToDictionary(k => k, k => Theirs[k]) : null; Thought = t; foreach (var (k, p) in t.Now) Theirs[k] = p; Rounds[^1] = Rounds[^1] with { Change = t.Says }; }

    public Scenario Scenario() => ScenarioAt(Played);
    public Scenario ScenarioAt(int round)
    {
        var stage = StageAt(round); var m = new Matchup { Ground = stage.Ground, OurOrder = LabOrder.Attack, TheirOrder = LabOrder.Attack };
        foreach (var (k, n) in stage.Army) { m.Ours.Add(new() { Kind = k, Count = n }); m.Theirs.Add(new() { Kind = k, Count = n, Package = Theirs.GetValueOrDefault(k) }); }
        var s = m.Build().Scenario; s.Id = "rival"; s.Title = $"Round {round + 1} against {Person.Name}"; s.TimeLimit = RoundTime; s.Given = Offer(stage);
        s.Brief = $"The same army on both sides: {RivalWords.Army(stage)}. After {RoundTime:0} seconds, whoever has more left takes the round."; return s;
    }
    /// <summary>The same matchup for the lab, with their packages in it.</summary>
    public Matchup ForLab(Func<UnitKind, Package?> yours)
    {
        var stage = StageAt(Played); var m = new Matchup { Ground = stage.Ground }; foreach (var (k, n) in stage.Army) { m.Ours.Add(new() { Kind = k, Count = n, Package = yours(k) }); m.Theirs.Add(new() { Kind = k, Count = n, Package = Theirs[k].Clone() }); } return m;
    }
    static List<Package> Offer(RivalStage s)
    {
        var l = new List<Package> { Packages.Kite(), Packages.Press() }; var has = s.Army.Select(a => a.Kind).ToHashSet();
        if (has.Contains(UnitKind.Brawler) || has.Contains(UnitKind.Runner)) l.Add(Packages.Encircle()); if (has.Contains(UnitKind.Lobber)) l.Add(Packages.Bombard()); if (has.Contains(UnitKind.Shieldbearer)) l.Add(Packages.Bulwark()); if (l.Count < 4) l.Add(Packages.Headhunter()); return l;
    }

    static readonly JsonSerializerOptions Opt = new() { Converters = { new JsonStringEnumConverter() } };
    public string ToJson() => JsonSerializer.Serialize(this, Opt);
    public static RivalMatch? FromJson(string s) { try { var m = s == "" ? null : JsonSerializer.Deserialize<RivalMatch>(s, Opt); if (m == null || Rivals.All.All(r => r.Id != m.Who)) return null; m.Arm(m.Played); return m; } catch (JsonException) { return null; } }
}

/// <summary>Gives a side's idle units their next attack order: at the nearest enemy it can see, or else to where one might be.</summary>
public sealed class RivalLeader
{
    readonly int _team; readonly bool _waits; readonly List<Vector2> _places; int _next;
    public RivalLeader(int team, Scenario s, bool waits = false)
    {
        _team = team; _waits = waits; float w = s.Width, h = s.Height; bool left = team == 0;
        _places = s.Squads.Where(q => q.Team != team).Select(q => new Vector2(q.X, q.Y)).ToList(); foreach (var (x, y) in new[] { (.8f, .2f), (.8f, .8f), (.5f, .5f), (.2f, .2f), (.2f, .8f) }) _places.Add(new(w * (left ? x : 1 - x), h * y));
    }
    /// <summary>Call once before each step.</summary>
    public void Act(World w)
    {
        if (w.Tick % 15 != 0 || w.Winner >= 0 || (_waits && w.Time < 25 && w.SeenBy(_team).Count == 0)) return;
        foreach (var g in w.Units.Where(u => u.Team == _team && u.Order.Kind == OrderKind.Idle && u.Kind.IsSoldier()).GroupBy(u => u.Kind))
        {
            Vector2 mid = default; int n = 0; foreach (var u in g) { mid += u.Pos; n++; } mid /= n; Vector2? goal = null; float bd = float.MaxValue;
            foreach (var e in w.SeenBy(_team)) { float d = Vector2.Distance(e.Pos, mid); if (d < bd) { bd = d; goal = e.Pos; } }
            if (goal == null) { if (Vector2.Distance(_places[_next], mid) < 3.5f) _next = (_next + 1) % _places.Count; goal = _places[_next]; }
            w.Issue(new(_team, OrderKind.Attack, g.Select(u => u.Id).ToArray(), goal.Value));
        }
    }
}

public static class RivalFight
{
    /// <summary>Who took the round: 0 for you, 1 for them, -1 if time ran out with both about as strong.</summary>
    public static int Judge(World w) => Judge(w, out _);
    public static int Judge(World w, out float margin, float tough = 1)
    {
        float a = 0, b = 0; bool mine = false, theirs = false; foreach (var u in w.Units) { if (u.Kind == UnitKind.Decoy) continue; float s = u.S.Cost * u.HpShare; if (u.Team == 0) { a += s / tough; mine = true; } else { b += s; theirs = true; } }
        margin = a + b <= 0 ? 0 : (b - a) / (a + b); if (!mine && !theirs) return -1; if (!theirs) return 0; if (!mine) return 1; if (w.Winner < 0) return -1; return a > b * 1.05f ? 0 : b > a * 1.05f ? 1 : -1;
    }

    /// <summary>Plays a whole round with nobody at the keyboard. Returns how it went for them: 1 for a win, half for level, plus a little for how clear it was.</summary>
    public static (float Win, float Score) Play(Scenario s, Tuning t, Func<UnitKind, Package?> yours, Func<UnitKind, Package?> theirs, ulong seed, bool youWait = false, float tough = 1, Recording? rec = null, CancellationToken stop = default)
    {
        var w = s.Build(t, seed + 1, seed == 0 ? 0 : LabFight.Shift, q => q.Team == 0 ? yours(q.Kind) : theirs(q.Kind)); if (tough != 1) foreach (var u in w.Units) if (u.Team == 0) u.Hp *= tough;
        // With nobody telling them otherwise, both sides are sent in at the start.
        var a = new RivalLeader(0, s, youWait); var b = new RivalLeader(1, s); rec?.Add(w);
        while (w.Winner < 0) { if ((w.Tick & 63) == 0) stop.ThrowIfCancellationRequested(); a.Act(w); b.Act(w); w.Step(); rec?.Add(w); }
        int won = Judge(w, out float margin, tough); float win = won == 1 ? 1 : won == 0 ? 0 : .5f; return (win, win + margin * .25f);
    }
}

public static class Rivals
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Package P(string name, params Rule[] r) => new() { Name = name, Attack = r.ToList(), LeftAlone = r.Select(x => x.Clone()).ToList() };
    static readonly Condition Reload = C(Cond.Reloading);

    public static RivalPerson Get(string id) => All.First(r => r.Id == id);
    public static readonly RivalPerson[] All =
    [
        new()
        {
            Id = "rusk", Name = "Rusk", Title = "Always charging", About = "Rusk believes most fights are won by whoever gets there first. Nothing they own backs off to reload.", Tell = "Expect them to close in, hunt the hurt and gang up.",
            Stages =
            [
                new(Ground.Open, [(UnitKind.Rifle, 8)]), new(Ground.Open, [(UnitKind.Rifle, 8), (UnitKind.Brawler, 5)], "5 brawlers"),
                new(Ground.Pillars, [(UnitKind.Rifle, 8), (UnitKind.Brawler, 5), (UnitKind.Runner, 5)], "5 runners, and the fight moves to ground with pillars"),
            ],
            Opening = k => k switch
            {
                UnitKind.Brawler => P("Rusk's brawlers", R(Act.AimWithSquad), R(Act.AimNearest), R(Act.Shoot)), UnitKind.Runner => P("Rusk's runners", new Rule(Act.AimType) { Type = UnitKind.Rifle }, R(Act.AimNearest), R(Act.Shoot)),
                _ => P($"Rusk's {RuleText.TypeNames(k)}", R(Act.AimNearest), R(Act.Shoot)),
            },
            Fresh = k => k switch
            {
                UnitKind.Rifle => [P("", R(Act.AimWithSquad), R(Act.AimNearest), V(Act.Chase, 2.5f, Reload), R(Act.Shoot)), P("", R(Act.AimWeakest), V(Act.Chase, 0, C(Cond.TargetHealthBelow, 50)), R(Act.Shoot)), P("", R(Act.AimNearest), R(Act.Regroup, C(Cond.NoEnemyWithin, 7)), V(Act.Chase, 3, Reload), R(Act.Shoot))],
                _ => [P("", R(Act.AimWithSquad), R(Act.AimNearest), R(Act.Surround)), P("", new Rule(Act.AimType) { Type = UnitKind.Rifle }, R(Act.AimNearest), R(Act.Shoot))],
            },
            Likes = (k, r) => r.Do switch
            {
                Act.BackAway or Act.BackToSquad or Act.HoldStill or Act.BackToStart => null, Act.Spread => null,
                Act.Chase => .1f, Act.Surround => .08f, Act.AimWeakest or Act.AimFinishable => .08f, Act.AimWithSquad => .05f, _ => 0,
            },
            Dull = ["Too easy. Let me try something I've never tried."],
            Hello = ["Same army, same ground. I'll meet you in the middle. Then I'll keep walking."],
            OnWin = ["Told you. Forward.", "You blinked first.", "I'm not changing a thing."],
            OnLoss = ["Fine. I saw what you did.", "Good. Do that again and see.", "That works once."],
            Stuck = ["I tried everything I like and none of it helps. So I'm coming the same way, only angrier."],
            WonMatch = "You kept leaving. I kept arriving.", LostMatch = "You stood your ground better than anyone I've run at.",
        },
        new()
        {
            Id = "fen", Name = "Fen", Title = "Never in a hurry", About = "Fen gives ground, gathers up and lets you come. They have never ordered a charge.", Tell = "Expect distance, patience and very few gifts.",
            Stages =
            [
                new(Ground.Open, [(UnitKind.Rifle, 6), (UnitKind.Shieldbearer, 2)]), new(Ground.Choke, [(UnitKind.Rifle, 6), (UnitKind.Shieldbearer, 2), (UnitKind.Lobber, 2)], "2 lobbers, and the fight moves to a narrow gap"),
                new(Ground.Open, [(UnitKind.Brawler, 4), (UnitKind.Shieldbearer, 2), (UnitKind.Lobber, 2)], "4 brawlers in place of the rifles, back on open ground"),
            ],
            Opening = k => k switch
            {
                UnitKind.Rifle => P("Fen's rifles", R(Act.AimNearest), V(Act.BackAway, 3, Reload), R(Act.Shoot)), UnitKind.Lobber => P("Fen's lobbers", R(Act.AimNearest), V(Act.BackAway, 6, Reload), R(Act.ShootStraight)),
                UnitKind.Shieldbearer => P("Fen's shieldbearers", R(Act.AimNearest), R(Act.Regroup, C(Cond.NoEnemyWithin, 5)), R(Act.Shoot)), UnitKind.Brawler => P("Fen's brawlers", R(Act.AimNearest), R(Act.HoldStill, C(Cond.NoEnemyWithin, 5)), R(Act.Shoot)), _ => P($"Fen's {RuleText.TypeNames(k)}", R(Act.AimNearest), R(Act.Shoot)),
            },
            Fresh = k => k switch
            {
                UnitKind.Rifle => [P("", R(Act.AimWithSquad), R(Act.AimNearest), V(Act.BackAway, 4.5f, Reload), R(Act.Shoot)), P("", R(Act.AimWeakest), R(Act.HoldStill, C(Cond.NoEnemyWithin, 5)), V(Act.BackAway, 3, Reload), R(Act.Shoot)), P("", R(Act.AimNearest), V(Act.BackAway, 6, C(Cond.HealthBelow, 45)), V(Act.BackAway, 2, Reload), R(Act.Shoot))],
                UnitKind.Lobber => [P("", R(Act.AimNearest), R(Act.ShootAhead)), P("", R(Act.AimWeakest), V(Act.BackAway, 8, Reload), R(Act.ShootStraight))], _ => [P("", R(Act.AimNearest), R(Act.Shoot))],
            },
            Likes = (k, r) => r.Do switch
            {
                Act.Chase or Act.Flank or Act.BackToStart => null, Act.BackAway => .1f, Act.HoldStill => .06f, Act.Regroup or Act.BackToSquad => .08f, Act.Spread or Act.Dodge => .06f, _ => r.When.Any(c => c.Kind == Cond.Chance) ? null : 0,
            },
            Dull = ["You look tired. I'll try something new while you rest."],
            Hello = ["Take your time. I have plenty of it."],
            OnWin = ["No need to change what isn't broken.", "You came to me. Thank you.", "I'll wait here."],
            OnLoss = ["Hm. Let me think about that.", "I watched it twice. I see it now.", "That was worth losing a round for."],
            Stuck = ["I have thought about it, and I have nothing better. Perhaps you'll do something different."],
            WonMatch = "Patience isn't a trick. It just looks like one from your side.", LostMatch = "You outwaited me. That doesn't happen.",
        },
        new()
        {
            Id = "quill", Name = "Quill", Title = "Never the same twice", About = "Quill flips coins, circles behind and shoots the one you weren't watching. They get bored of their own ideas.", Tell = "Expect odd targets, chance, and two changes at once.", Two = true,
            Dull = ["This is getting predictable, and it's my fault. Watch this."],
            Stages =
            [
                new(Ground.Open, [(UnitKind.Lobber, 3)]), new(Ground.Open, [(UnitKind.Lobber, 3), (UnitKind.Runner, 6)], "6 runners"),
                new(Ground.Pillars, [(UnitKind.Lobber, 3), (UnitKind.Runner, 6), (UnitKind.Rifle, 6)], "6 rifles, and the fight moves to ground with pillars"),
            ],
            Opening = k => k switch
            {
                UnitKind.Rifle => P("Quill's rifles", R(Act.AimWeakest), V(Act.BackAway, 4, Reload, C(Cond.Chance, 50)), V(Act.Chase, 2, Reload), R(Act.Shoot)), UnitKind.Lobber => P("Quill's lobbers", R(Act.AimWeakest), R(Act.ShootAhead, C(Cond.Chance, 50)), R(Act.ShootStraight)),
                _ => P($"Quill's {RuleText.TypeNames(k)}", R(Act.AimWeakest), R(Act.Shoot)),
            },
            Fresh = k => k switch
            {
                UnitKind.Rifle => [P("", R(Act.AimFarthest), V(Act.BackAway, 3, Reload), R(Act.Shoot)), P("", R(Act.AimMostDangerous), V(Act.Chase, 1, C(Cond.FightingFor, 6)), V(Act.BackAway, 5, Reload), R(Act.Shoot)), P("", R(Act.AimFinishable), R(Act.AimNearest), V(Act.BackAway, 5, Reload, C(Cond.Chance, 65)), R(Act.Shoot))],
                UnitKind.Lobber => [P("", R(Act.AimFarthest), V(Act.BackAway, 5, Reload), R(Act.ShootAhead)), P("", R(Act.AimNearest), R(Act.ShootStraight, C(Cond.EnemyHeldInARow, 1)), R(Act.ShootAhead))], _ => [P("", new Rule(Act.AimType) { Type = UnitKind.Lobber }, R(Act.AimWeakest), R(Act.Shoot))],
            },
            Likes = (k, r) => r.Do switch
            {
                Act.HoldStill or Act.Regroup or Act.BackToStart => null, Act.Flank or Act.AimFarthest or Act.AimMostDangerous or Act.AimType or Act.ShootAhead => .1f, _ => r.When.Any(c => c.Kind is Cond.Chance or Cond.FightingFor) ? .14f : 0,
            },
            Hello = ["I have a plan. I've also got a coin. Let's see which one wins."],
            OnWin = ["Oh, that one worked? I'll keep it, then.", "Did you see it coming? I barely did.", "One more of the same, just to be rude."],
            OnLoss = ["Boring! New idea.", "Ooh. I'm stealing that. No, I'm breaking it.", "Right, throw that one out."],
            Stuck = ["Nothing in the notebook works. Same again, and I'll act surprised."],
            WonMatch = "Next time, watch the coin and not my face.", LostMatch = "You read me. Rude, but well done.",
        },
    ];
}
