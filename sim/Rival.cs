using System.Numerics; using System.Text.Json; using System.Text.Json.Serialization;
namespace Macrocraft.Sim;

/// <summary>What both sides bring from some round on, and where they meet.</summary>
public sealed record RivalStage(Ground Ground, (UnitKind Kind, int Count)[] Army, string News = "");

// The numbers of a match, for the tuning panel. A match keeps the ones it started with.
public sealed partial class Tuning
{
    public float RivalGoal = 5, RivalStage = 3, RivalTime = 90, RivalBored = 2, RivalAim = 58, RivalAimStep = 7, RivalAimWon = 4, RivalAimSame = 12, RivalQuit = 30, RivalQuitAfter = 6;
    void AddRivalEntries(List<TuningEntry> list)
    {
        void G(string label, float min, float max, float step, string field) { var f = typeof(Tuning).GetField(field)!; list.Add(new("Rival", label, min, max, step, () => (float)f.GetValue(this)!, v => f.SetValue(this, v), (float)f.GetValue(Defaults)!)); }
        G("Rounds to win a match", 1, 9, 1, "RivalGoal"); G("Rounds between new units", 1, 9, 1, "RivalStage"); G("Longest round (seconds)", 30, 240, 10, "RivalTime"); G("Bored when this many rounds ahead", 1, 9, 1, "RivalBored");
        G("How often their change should beat you (%)", 30, 95, 1, "RivalAim"); G("Added for each round you lead by (%)", 0, 20, 1, "RivalAimStep"); G("Added for each round you have won (%)", 0, 20, 1, "RivalAimWon"); G("Added for each round you fought just like the one before (%)", 0, 40, 1, "RivalAimSame");
        G("They give up below this share of your strength (%)", 0, 60, 5, "RivalQuit"); G("And hardly hurting you for (seconds)", 2, 20, 1, "RivalQuitAfter");
    }
}

/// <summary>One of the opponents: how they begin, what they like, and what they would never do.</summary>
public sealed class RivalPerson
{
    public string Id = "", Name = "", Title = "", About = "", Tell = "";
    /// <summary>The table they like to play on.</summary>
    public TableTop Table;
    public RivalStage[] Stages = [];
    /// <summary>The kind of unit they bring to every round.</summary>
    public UnitKind Main => Stages[0].Army[0].Kind;
    /// <summary>The package each kind of unit starts with, and what they switch to when they throw everything out.</summary>
    public Func<UnitKind, Package> Opening = null!; public Func<UnitKind, Package[]> Fresh = _ => [];
    /// <summary>How much they like a rule. Null means they would never think of it, unless nothing else helps.</summary>
    public Func<UnitKind, Rule, float?> Likes = (_, _) => 0;
    /// <summary>Often changes two things at once.</summary>
    public bool Two;
    /// <summary>Not above fighting the way the player was seen fighting.</summary>
    public bool Steals;
    public string[] Hello = [], OnWin = [], OnLoss = [], OnLevel = [], Stuck = [], Dull = [];
    /// <summary>With one round to go, for them or for you.</summary>
    public string OneMore = "", OneLeft = "";
    public string WonMatch = "", LostMatch = "";
    /// <summary>Said when nothing of their own helped and they take up your way of fighting, and when that wins them the next round.</summary>
    public string YourWay = "", WonYourWay = "";
}

/// <summary>One finished round, as the score sheet shows it. Winner is 0 for you, 1 for them, -1 for level. What each side changed afterwards, if anything.</summary>
/// <param name="Hoped">How many rounds of a hundred they had won in practice with what they had just changed, or -1 if they had changed nothing.</param>
public sealed record RivalRound(int Winner, string Change, string Yours = "", float Hoped = -1);

/// <summary>One of their packages, and how many rounds of a match it has won.</summary>
public sealed record RivalTrust(Package Package, int Won);
/// <summary>How the last match against somebody ended, and the package that did most of the work for them. Empty if they never won a round.</summary>
public sealed record RivalPast(int You, int Them, RivalTrust? Best)
{
    public string ToJson() => JsonSerializer.Serialize(this, RivalMatch.Opt);
    public static RivalPast? FromJson(string s) { try { return s == "" ? null : JsonSerializer.Deserialize<RivalPast>(s, RivalMatch.Opt); } catch (JsonException) { return null; } }
}

/// <summary>A match against a rival: the score, their packages, and what they have seen of you.</summary>
public sealed class RivalMatch
{
    public int Goal { get; set; } = 5; public int StageRounds { get; set; } = 3; public float RoundTime { get; set; } = 90; public int BoredAt { get; set; } = 2;
    public string Who { get; set; } = "rusk"; public int You { get; set; } public int Them { get; set; } public int Seed { get; set; } = 1;
    public Dictionary<UnitKind, Package> Theirs { get; set; } = new();
    /// <summary>What they have seen of each kind of your units, with the newest round counting for most.</summary>
    public Dictionary<UnitKind, Habit> Seen { get; set; } = new();
    /// <summary>What they saw in the last round alone, and for how many rounds running it has looked just like the round before.</summary>
    public Dictionary<UnitKind, Habit> Latest { get; set; } = new(); public int Same { get; set; }
    /// <summary>They still have to make up their mind about the last round. Saved, so a match put down while they think can be picked up later.</summary>
    public bool Pondering { get; set; }
    /// <summary>A round is being fought. Saved as it starts, so closing the game cannot undo a round that goes badly.</summary>
    public bool Running { get; set; }
    /// <summary>Their packages from before they last did something out of boredom, until they change again.</summary>
    public Dictionary<UnitKind, Package>? Whim { get; set; }
    public List<RivalRound> Rounds { get; set; } = new(); public RivalThought? Thought { get; set; }
    /// <summary>The package each kind of your units ended the last round with, by name.</summary>
    public Dictionary<UnitKind, string> Yours { get; set; } = new();
    /// <summary>What each kind of your units ran in the last round, for the score sheet alone: <see cref="RivalMind"/> never looks here.</summary>
    public Dictionary<UnitKind, Package?> Used { get; set; } = new();
    /// <summary>The packages that have won them rounds, for the kind of unit that is there from the first round to the last.</summary>
    public List<RivalTrust> Trust { get; set; } = new();
    [JsonIgnore] public RivalTrust? Best => Trust.MaxBy(t => t.Won);
    [JsonIgnore] public int Played => Rounds.Count; [JsonIgnore] public bool Over => You >= Goal || Them >= Goal; [JsonIgnore] public RivalPerson Person => Rivals.Get(Who);

    /// <summary>A package goes by another name now, or the player's own copy has taken its place. Whoever was to start with it still does. True if that was anybody.</summary>
    public bool Renamed(string old, string now) { var with = Yours.Where(y => y.Value == old).Select(y => y.Key).ToList(); foreach (var k in with) Yours[k] = now; return with.Count > 0; }

    public static RivalMatch Start(string who, int seed = 1, Tuning? t = null)
    {
        t ??= new(); var m = new RivalMatch { Who = who, Seed = seed, Goal = (int)t.RivalGoal, StageRounds = (int)t.RivalStage, RoundTime = t.RivalTime, BoredAt = (int)t.RivalBored, Pondering = true }; m.Arm(0); return m;
    }
    /// <summary>Gives every kind of unit in that round's army a package if it has none yet.</summary>
    void Arm(int round) { foreach (var (k, _) in StageAt(round).Army) if (!Theirs.ContainsKey(k)) Theirs[k] = Person.Opening(k); }
    /// <summary>The setting of a round. Before the first one it is the first one's, because that is where they start thinking.</summary>
    public RivalStage StageAt(int round) => Person.Stages[Math.Clamp(round / StageRounds, 0, Person.Stages.Length - 1)];
    /// <summary>The kinds of unit nobody has met before that round.</summary>
    public UnitKind[] NewAt(int round) => StageAt(round).Army.Select(a => a.Kind).Where(k => Enumerable.Range(0, round).All(r => StageAt(r).Army.All(a => a.Kind != k))).ToArray();
    /// <summary>Well ahead, with the last two rounds won, and about to play the very same setting a third time.</summary>
    [JsonIgnore] public bool Bored => !Over && Played > 1 && Rounds[^1].Winner == 1 && Rounds[^2].Winner == 1 && Them - You >= BoredAt && StageAt(Played) == StageAt(Played - 2);
    /// <summary>What arrives after this round, if anything does.</summary>
    [JsonIgnore] public RivalStage? Coming => (Played + 1) % StageRounds == 0 && StageAt(Played + 1) != StageAt(Played) ? StageAt(Played + 1) : null;

    /// <summary>
    /// Writes down a round and what they saw of you in it. They change something after any round they did not win, and also once they are bored of winning.
    /// Before new units take the field, the first round included, they try those out whatever the score.
    /// </summary>
    /// <param name="used">What your units ran, to write down what you changed since the round before.</param>
    public void Finish(int winner, Dictionary<UnitKind, Habit> saw, Dictionary<UnitKind, Package?>? used = null)
    {
        if (used != null) { if (Played > 0) Rounds[^1] = Rounds[^1] with { Yours = RivalWords.Yours(Used, used, k => StageAt(Played).Army.Any(a => a.Kind == k && a.Count == 1)) }; foreach (var (k, p) in used) Used[k] = p?.Clone(); }
        if (winner == 1) { var p = Theirs[Person.Main]; int i = Trust.FindIndex(t => RivalWords.Diff(t.Package, p) is { Gone.Count: 0, Added.Count: 0 }); if (i < 0) Trust.Add(new(p.Clone(), 1)); else Trust[i] = Trust[i] with { Won = Trust[i].Won + 1 }; }
        Running = false; Rounds.Add(new(winner, "", "", Thought is { Changes.Count: > 0, Of: > 0 } t ? t.With / t.Of * 100 : -1)); if (winner == 0) You++; else if (winner == 1) Them++; if (saw.Count > 0) Same = Alike(Latest, saw) is >= 0 and < Habit.Alike ? Same + 1 : 0; foreach (var (k, h) in saw) { Seen[k] = Habit.Blend(Seen.GetValueOrDefault(k), h); if (h.Shots >= 4) Latest[k] = h; }
        Thought = null; Arm(Played); Pondering = !Over && (winner != 1 || Bored || NewAt(Played).Length > 0);
    }
    /// <summary>How differently the units behaved that were seen both times, going by the one that differed most. -1 if there were none.</summary>
    public static float Alike(Dictionary<UnitKind, Habit> was, Dictionary<UnitKind, Habit> now) => now.Where(x => x.Value.Shots >= 4 && was.ContainsKey(x.Key)).Select(x => Habit.Apart(was[x.Key], x.Value)).DefaultIfEmpty(-1).Max();
    /// <summary>Takes in what they worked out after a round.</summary>
    public void Take(RivalThought t) { Pondering = false; if (t.Warm) { foreach (var (k, p) in t.Now) Theirs[k] = p; return; } if (t.Changes.Count > 0) Whim = t.Bored ? t.Now.Keys.Where(Theirs.ContainsKey).ToDictionary(k => k, k => Theirs[k]) : null; Thought = t; foreach (var (k, p) in t.Now) Theirs[k] = p; Rounds[^1] = Rounds[^1] with { Change = t.Says }; }

    public Scenario Scenario() => ScenarioAt(Played);
    public Scenario ScenarioAt(int round)
    {
        var stage = StageAt(round); var m = new Matchup { Ground = stage.Ground, OurOrder = LabOrder.Attack, TheirOrder = LabOrder.Attack };
        foreach (var (k, n) in stage.Army) { m.Ours.Add(new() { Kind = k, Count = n }); m.Theirs.Add(new() { Kind = k, Count = n, Package = Theirs.GetValueOrDefault(k) }); }
        var s = m.Build().Scenario; s.Id = "rival"; s.Table = Person.Table; s.Title = $"Round {round + 1} against {Person.Name}"; s.TimeLimit = RoundTime; s.MoreLeftWins = true; s.Given = Offer(stage); s.Varied = 1_000_000 + (ulong)Seed * 100 + (ulong)(round + 1);
        s.Brief = $"The same army on both sides: {RivalWords.Army(stage)}. After {RoundTime:0} seconds, whoever has more left takes the round."; return s;
    }
    /// <summary>The same matchup for the lab, with their packages in it. What new units do is found out by meeting them, so until then the lab has only a guess.</summary>
    public Matchup ForLab(Func<UnitKind, Package?> yours)
    {
        var stage = StageAt(Played); var fresh = NewAt(Played); var m = new Matchup { Ground = stage.Ground }; foreach (var (k, n) in stage.Army) { m.Ours.Add(new() { Kind = k, Count = n, Package = yours(k) }); m.Theirs.Add(new() { Kind = k, Count = n, Package = fresh.Contains(k) ? Guess(k) : Theirs[k].Clone() }); } return m;
    }
    static Package Guess(UnitKind k) { var p = First(k).Clone(); p.Name = "Only a guess"; p.Note = "You haven't met these yet, so this is just what everybody starts with."; return p; }
    /// <summary>What each kind of the player's units starts a match with, until the player picks something else.</summary>
    public static Package First(UnitKind k) => k switch { UnitKind.Runner => Packages.Headhunter(), _ => Packages.Usual(k, false) };
    static List<Package> Offer(RivalStage s)
    {
        // One that suits each kind of unit they bring, then others worth trying.
        var l = s.Army.Select(a => First(a.Kind)).ToList(); foreach (var p in new[] { Packages.Press(), Packages.Kite(), Packages.Headhunter(), Packages.Encircle() }) if (l.Count < 6 && l.All(x => x.Name != p.Name)) l.Add(p); return l.DistinctBy(p => p.Name).ToList();
    }

    internal static readonly JsonSerializerOptions Opt = new() { Converters = { new JsonStringEnumConverter() } };
    public string ToJson() => JsonSerializer.Serialize(this, Opt);
    public static RivalMatch? FromJson(string s) { try { var m = s == "" ? null : JsonSerializer.Deserialize<RivalMatch>(s, Opt); if (m == null || Rivals.All.All(r => r.Id != m.Who)) return null; m.Arm(m.Played); return m; } catch (JsonException) { return null; } }
}

/// <summary>How a side opens a round: it goes straight in, waits where it stands, or first goes off to one side and lets them come there.</summary>
public readonly record struct RivalOpening(bool Waits, float Along = 0, float Aside = 0) { public static implicit operator RivalOpening(bool waits) => new(waits); }

/// <summary>Gives a side's idle units their next attack order: at the nearest enemy it can see, or else to where one might be.</summary>
public sealed class RivalLeader
{
    readonly int _team; readonly bool _waits; readonly List<Vector2> _places; readonly Vector2? _spot; int _next;
    public RivalLeader(int team, Scenario s, RivalOpening open = default)
    {
        _team = team; _waits = open.Waits; if (open.Aside != 0) { var own = s.Squads.Where(q => q.Team == team).ToList(); float ahead = team == 0 ? 1 : -1; _spot = new(Math.Clamp(own.Average(q => q.X) + open.Along * ahead, 2, s.Width - 2), Math.Clamp(own.Average(q => q.Y) + open.Aside * ahead, 2, s.Height - 2)); } float w = s.Width, h = s.Height; bool left = team == 0;
        _places = s.Squads.Where(q => q.Team != team).Select(q => new Vector2(q.X, q.Y)).ToList(); foreach (var (x, y) in new[] { (.8f, .2f), (.8f, .8f), (.5f, .5f), (.2f, .2f), (.2f, .8f) }) _places.Add(new(w * (left ? x : 1 - x), h * y));
    }
    /// <summary>Call once before each step.</summary>
    public void Act(World w)
    {
        if (w.Tick % 15 != 0 || w.Winner >= 0) return; bool quiet = w.Time < 25 && w.SeenBy(_team).Count == 0;
        if (_spot is { } spot && quiet)
        {
            foreach (var g in w.Units.Where(u => u.Team == _team && u.Order.Kind == OrderKind.Idle && u.Kind.IsSoldier() && Vector2.Distance(u.Pos, spot) > 5).GroupBy(u => u.Kind)) w.Issue(new(_team, OrderKind.Attack, g.Select(u => u.Id).ToArray(), spot)); return;
        }
        if (_waits && quiet) return;
        foreach (var g in w.Units.Where(u => u.Team == _team && u.Order.Kind == OrderKind.Idle && u.Kind.IsSoldier()).GroupBy(u => u.Kind))
        {
            Vector2 mid = default; int n = 0; foreach (var u in g) { mid += u.Pos; n++; } mid /= n; Vector2? goal = null; float bd = float.MaxValue;
            foreach (var e in w.SeenBy(_team)) { float d = Vector2.Distance(e.Pos, mid); if (d < bd) { bd = d; goal = e.Pos; } }
            if (goal == null) { if (Vector2.Distance(_places[_next], mid) < 3.5f) _next = (_next + 1) % _places.Count; goal = _places[_next]; }
            w.Issue(new(_team, OrderKind.Attack, g.Select(u => u.Id).ToArray(), goal.Value));
        }
    }
}

/// <summary>Knows when a rival is beaten: hardly anything left, and hardly any harm done with it for a while. Then they give up, so nobody has to chase the last two round the table.</summary>
public sealed class RivalNerve
{
    float _since = -1, _you;
    /// <summary>Call once before each step. True once they give up.</summary>
    public bool Gone(World w)
    {
        if (w.Tick % 6 != 0 || w.Winner >= 0) return false; var (you, them) = RivalFight.Left(w); if (them <= 0 || them >= you * w.T.RivalQuit / 100) { _since = -1; return false; }
        // At less than a tenth of your strength in all that time they could not win any more, however long it took.
        if (_since < 0) { _since = w.Time; _you = you; } if (w.Time - _since < w.T.RivalQuitAfter) return false; if (you > _you * .9f) return true; _since = w.Time; _you = you; return false;
    }
}

public static class RivalFight
{
    /// <summary>What is left of each side: what its units cost, for the health they still have.</summary>
    public static (float You, float Them) Left(World w) { float a = 0, b = 0; foreach (var u in w.Units) if (!World.CannotWin(u.Kind)) { float s = u.S.Cost * u.HpShare; if (u.Team == 0) a += s; else b += s; } return (a, b); }
    /// <summary>Who took the round: 0 for you, 1 for them, -1 if time ran out with both about as strong. As in every other fight, a side with nothing but a medic left has lost.</summary>
    public static int Judge(World w) => Judge(w, out _);
    /// <param name="ended">Judge it as it stands now, as if time had run out.</param>
    public static int Judge(World w, out float margin, bool ended = false)
    {
        float a = 0, b = 0; bool mine = false, theirs = false; foreach (var u in w.Units) { if (World.CannotWin(u.Kind)) continue; float s = u.S.Cost * u.HpShare; if (u.Team == 0) { a += s; mine = true; } else { b += s; theirs = true; } }
        margin = a + b <= 0 ? 0 : (b - a) / (a + b); if (!mine && !theirs) return -1; if (!theirs) return 0; if (!mine) return 1; if (w.Winner < 0 && !ended) return -1; return a > b * 1.05f ? 0 : b > a * 1.05f ? 1 : -1;
    }
    /// <summary>Both sides still have somebody who could win it, so only the clock can end this round.</summary>
    public static bool BothStand(World w) => Left(w) is { You: > 0, Them: > 0 };
    /// <summary>Gives a side more or less health. What counts as full moves along with it, so a rule that asks how hurt or how strong somebody is gets the same answer as before.</summary>
    public static void Toughen(World w, int team, float by)
    {
        var made = new Dictionary<UnitKind, UnitStats>(); foreach (var u in w.Units) if (u.Team == team) { if (!made.TryGetValue(u.Kind, out var s)) { made[u.Kind] = s = u.S.Clone(); s.Hp *= by; } u.S = s; u.Hp = s.Hp; }
    }

    /// <summary>
    /// Plays a round with nobody at the keyboard. Returns how it went for them: 1 for a win, half for level, plus a little for how clear it was.
    /// Unless it is recorded, a round stops early once one side has almost everything that is left, or nobody has been hurt for half a minute.
    /// </summary>
    public static (float Win, float Score) Play(Scenario s, Tuning t, Func<UnitKind, Package?> yours, Func<UnitKind, Package?> theirs, ulong seed, RivalOpening you = default, float tough = 1, Recording? rec = null, CancellationToken stop = default, Spectator? eyes = null)
    {
        var w = s.Build(t, seed + 1, seed == 0 ? 0 : LabFight.Shift, q => q.Team == 0 ? yours(q.Kind) : theirs(q.Kind)); if (tough != 1) Toughen(w, 0, tough);
        // With nobody telling them otherwise, both sides are sent in at the start.
        var a = new RivalLeader(0, s, you); var b = new RivalLeader(1, s); rec?.Add(w); eyes?.See(Glimpse.Of(w));
        float before = -1; int calm = 0; bool cut = false;
        while (w.Winner < 0 && !cut)
        {
            if (w.Tick % World.Rate == 0) { stop.ThrowIfCancellationRequested(); if (rec == null) { Judge(w, out float m); float hp = w.Units.Sum(u => u.Hp); calm = hp == before ? calm + 1 : 0; before = hp; cut = MathF.Abs(m) > .86f || calm > 30; if (cut) break; } }
            a.Act(w); b.Act(w); w.Step(); rec?.Add(w); eyes?.See(Glimpse.Of(w));
        }
        int won = Judge(w, out float margin, cut); float win = won == 1 ? 1 : won == 0 ? 0 : .5f; return (win, win + margin * .25f);
    }
}

public static class Rivals
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Package P(string name, params Rule[] r) => new() { Name = name, Attack = r.ToList(), AloneWithin = RuleText.Alone.Max };
    static readonly Condition Reload = C(Cond.Reloading);

    public static RivalPerson Get(string id) => All.First(r => r.Id == id);
    public static readonly RivalPerson[] All =
    [
        new()
        {
            Id = "rusk", Name = "Rusk", Table = TableTop.Desert, Title = "Always charging", About = "Rusk believes most fights are won by whoever gets there first. Left to themselves, nothing they own backs off to reload.", Tell = "Expect them to close in, hunt the hurt and gang up.",
            Stages =
            [
                new(Ground.Open, [(UnitKind.Rifle, 8)]), new(Ground.Open, [(UnitKind.Rifle, 8), (UnitKind.Brawler, 5)], "5 brawlers"),
                new(Ground.Pillars, [(UnitKind.Rifle, 8), (UnitKind.Brawler, 5), (UnitKind.Keg, 3)], "3 kegs, and the fight moves to ground with pillars"),
            ],
            Opening = k => k switch
            {
                UnitKind.Brawler => P("Rusk's brawlers", R(Act.AimWithSquad), R(Act.AimNearest), R(Act.Shoot)), UnitKind.Keg => P("Rusk's kegs", R(Act.AimNearest), R(Act.Shoot)),
                _ => P($"Rusk's {RuleText.TypeNames(k)}", R(Act.AimNearest), R(Act.Shoot)),
            },
            Fresh = k => k switch
            {
                UnitKind.Rifle => [P("", R(Act.AimWithSquad), R(Act.AimNearest), V(Act.Chase, 2.5f, Reload), R(Act.Shoot)), P("", R(Act.AimWeakest), V(Act.Chase, 0, C(Cond.TargetHealthBelow, 50)), R(Act.Shoot)), P("", R(Act.AimNearest), R(Act.Regroup, C(Cond.NoEnemyWithin, 7)), V(Act.Chase, 3, Reload), R(Act.Shoot))],
                UnitKind.Keg => [P("", R(Act.AimCrowd), R(Act.LightFuse, C(Cond.EnemiesSeen, 3, null, 1.5f)), R(Act.Shoot)), P("", new Rule(Act.AimType) { Type = UnitKind.Rifle }, R(Act.AimNearest), R(Act.Shoot))],
                _ => [P("", R(Act.AimWithSquad), R(Act.AimNearest), R(Act.Surround)), P("", new Rule(Act.AimType) { Type = UnitKind.Rifle }, R(Act.AimNearest), R(Act.Shoot))],
            },
            Likes = (k, r) => r.Do switch
            {
                Act.BackAway or Act.BackToSquad or Act.HoldStill or Act.BackToStart => null, Act.Spread => null,
                Act.Chase => .1f, Act.Surround => .08f, Act.AimWeakest or Act.AimFinishable => .08f, Act.AimWithSquad or Act.AimCrowd => .05f, _ => 0,
            },
            Dull = ["Too easy. Let me try something I've never tried."],
            Hello = ["Same army, same ground. I'll meet you in the middle. Then I'll keep walking."],
            OnWin = ["Told you. Forward.", "You blinked first.", "I'm not changing a thing.", "That's what walking gets you.", "Again. Same way."],
            OnLoss = ["Fine. I saw what you did.", "Good. Do that again and see.", "That works once.", "Hm. Harder, then.", "I liked that. I won't like it twice."],
            OnLevel = ["Nobody won that. I hate that."], OneMore = "One more and we're done here.", OneLeft = "One more for you? Come and take it.",
            Stuck = ["I tried everything I like and none of it helps. So I'm coming the same way, only angrier."],
            YourWay = "I've tried everything I like. Fine. Your way.", WonYourWay = "Your idea. My boots.", WonMatch = "You kept leaving. I kept arriving.", LostMatch = "You stood your ground better than anyone I've run at.",
        },
        new()
        {
            Id = "fen", Name = "Fen", Title = "Never in a hurry", About = "Fen shoots, gives ground and gathers up again. They have never chased anybody of their own accord.", Tell = "Expect distance, patience and very few gifts.",
            Stages =
            [
                new(Ground.Open, [(UnitKind.Rifle, 8), (UnitKind.Shieldbearer, 1)]), new(Ground.Choke, [(UnitKind.Rifle, 8), (UnitKind.Shieldbearer, 1), (UnitKind.Lobber, 2)], "2 lobbers, and the fight moves to a narrow gap"), // behind two shieldbearers nobody falls for half a minute
                new(Ground.Open, [(UnitKind.Rifle, 8), (UnitKind.Shieldbearer, 1), (UnitKind.Lobber, 2), (UnitKind.Medic, 1)], "a medic, back on open ground"), // two medics mend faster than anybody can hurt, and most rounds end level
            ],
            Opening = k => k switch
            {
                UnitKind.Rifle => P("Fen's rifles", R(Act.AimNearest), V(Act.BackAway, 3, Reload), R(Act.Shoot)), UnitKind.Lobber => P("Fen's lobbers", R(Act.AimNearest), V(Act.BackAway, 6, Reload), R(Act.ShootStraight)),
                UnitKind.Shieldbearer => P("Fen's shieldbearers", R(Act.AimNearest), R(Act.Regroup, C(Cond.NoEnemyWithin, 5)), R(Act.Shoot)), UnitKind.Medic => P("Fen's medic", R(Act.MendNearest), R(Act.BackToSquad)), _ => P($"Fen's {RuleText.TypeNames(k)}", R(Act.AimNearest), R(Act.Shoot)),
            },
            Fresh = k => k switch
            {
                UnitKind.Rifle => [P("", R(Act.AimWithSquad), R(Act.AimNearest), V(Act.BackAway, 4.5f, Reload), R(Act.Shoot)), P("", R(Act.AimWeakest), R(Act.HoldStill, C(Cond.NoEnemyWithin, 5)), V(Act.BackAway, 3, Reload), R(Act.Shoot)), P("", R(Act.AimNearest), V(Act.BackAway, 6, C(Cond.HealthBelow, 45)), V(Act.BackAway, 2, Reload), R(Act.Shoot))],
                UnitKind.Lobber => [P("", R(Act.AimNearest), R(Act.ShootAhead)), P("", R(Act.AimWeakest), V(Act.BackAway, 8, Reload), R(Act.ShootStraight))],
                UnitKind.Medic => [P("", R(Act.BackToSquad, C(Cond.EnemyWithin, 2)), R(Act.MendWorst, C(Cond.MendingAbove, 85)), R(Act.MendSame), R(Act.MendWorst), R(Act.BackToSquad))], _ => [P("", R(Act.AimNearest), R(Act.Shoot))],
            },
            Likes = (k, r) => r.Do switch
            {
                Act.Chase or Act.Flank or Act.BackToStart => null, Act.BackAway => .1f, Act.HoldStill => .06f, Act.Regroup or Act.BackToSquad => .08f, Act.Spread or Act.Dodge => .06f, _ => r.When.Any(c => c.Kind == Cond.Chance) ? null : 0,
            },
            Dull = ["You look tired. I'll try something new while you rest."],
            Hello = ["Take your time. I have plenty of it."],
            OnWin = ["No need to change what isn't broken.", "Slow is a kind of fast.", "I can do this all day.", "The ground does most of the work.", "Sit down. We're not finished."],
            OnLoss = ["Hm. Let me think about that.", "I watched it twice. I see it now.", "That was worth losing a round for.", "You moved well. I was watching your feet.", "Good. Now I know where you hurry."],
            OnLevel = ["A draw is a very patient answer."], OneMore = "One more. There's no rush.", OneLeft = "You need one more, so I'll give you nothing.",
            Stuck = ["I have thought about it, and I have nothing better. Perhaps you'll do something different."],
            YourWay = "I went through everything I know, and yours is better. So I'll use yours.", WonYourWay = "Thank you for the idea. It was a good one.", WonMatch = "Patience isn't a trick. It just looks like one from your side.", LostMatch = "You outwaited me. That doesn't happen.",
        },
        new()
        {
            Id = "quill", Name = "Quill", Table = TableTop.Dusk, Title = "Never the same twice", Steals = true, About = "Quill flips coins, circles behind and shoots the one you weren't watching. They get bored of their own ideas.", Tell = "Expect odd targets, chance, and two changes at once.", Two = true,
            Dull = ["This is getting predictable, and it's my fault. Watch this."],
            Stages =
            [
                new(Ground.Open, [(UnitKind.Lobber, 3)]), new(Ground.Open, [(UnitKind.Lobber, 3), (UnitKind.Runner, 6)], "6 runners"),
                new(Ground.Pillars, [(UnitKind.Lobber, 3), (UnitKind.Runner, 6), (UnitKind.Harpooner, 2)], "2 harpooners, and the fight moves to ground with pillars"),
            ],
            Opening = k => k switch
            {
                UnitKind.Rifle => P("Quill's rifles", R(Act.AimWeakest), V(Act.BackAway, 4, Reload, C(Cond.Chance, 50)), V(Act.Chase, 2, Reload), R(Act.Shoot)), UnitKind.Lobber => P("Quill's lobbers", R(Act.AimWeakest), R(Act.ShootAhead, C(Cond.Chance, 50)), R(Act.ShootStraight)),
                UnitKind.Harpooner => P("Quill's harpooners", R(Act.AimWeakest), R(Act.ThrowHook, C(Cond.AbilityReady), C(Cond.TargetClear), C(Cond.TargetBeyond, 2)), R(Act.Shoot)),
                _ => P($"Quill's {RuleText.TypeNames(k)}", R(Act.AimWeakest), R(Act.Shoot)),
            },
            Fresh = k => k switch
            {
                UnitKind.Rifle => [P("", R(Act.AimFarthest), V(Act.BackAway, 3, Reload), R(Act.Shoot)), P("", R(Act.AimMostDangerous), V(Act.Chase, 1, C(Cond.FightingFor, 6)), V(Act.BackAway, 5, Reload), R(Act.Shoot)), P("", R(Act.AimFinishable), R(Act.AimNearest), V(Act.BackAway, 5, Reload, C(Cond.Chance, 65)), R(Act.Shoot))],
                UnitKind.Lobber => [P("", R(Act.AimFarthest), V(Act.BackAway, 5, Reload), R(Act.ShootAhead)), P("", R(Act.AimNearest), R(Act.ShootStraight, C(Cond.EnemyHeldInARow, 1)), R(Act.ShootAhead))],
                UnitKind.Harpooner => [P("", R(Act.AimMostDangerous), R(Act.ThrowHookAhead, C(Cond.AbilityReady), C(Cond.TargetClear), C(Cond.TargetBeyond, 2)), R(Act.Shoot))], _ => [P("", new Rule(Act.AimType) { Type = UnitKind.Lobber }, R(Act.AimWeakest), R(Act.Shoot))],
            },
            Likes = (k, r) => r.Do switch
            {
                Act.HoldStill or Act.Regroup or Act.BackToStart => null, Act.Flank or Act.AimFarthest or Act.AimMostDangerous or Act.AimType or Act.ShootAhead or Act.ThrowHookAhead => .1f, _ => r.When.Any(c => c.Kind is Cond.Chance or Cond.FightingFor) ? .14f : 0,
            },
            Hello = ["I have a plan. I've also got a coin. Let's see which one wins."],
            OnWin = ["Oh, that one worked? I'll keep it, then.", "Did you see it coming? I barely did.", "Same again, just to be rude.", "The coin says hello.", "I'd explain it, but I don't know either."],
            OnLoss = ["Boring! New idea.", "Ooh. I'm stealing that. No, I'm breaking it.", "Right, throw that one out.", "Oh, you're good at that. Stop it.", "New page. New ink, too."],
            OnLevel = ["A tie! Nobody pays, nobody sings."], OneMore = "One more and I get to gloat. I've been practising.", OneLeft = "One more for you. Quick, somebody invent something.",
            Stuck = ["Nothing in the notebook works. Same again, and I'll act surprised."],
            YourWay = "I'm out of ink, so I copied your page. Spelling mistakes and all.", WonYourWay = "Beaten by your own homework! I'm framing this one.", WonMatch = "Next time, watch the coin and not my face.", LostMatch = "You read me. Rude, but well done.",
        },
    ];
}
