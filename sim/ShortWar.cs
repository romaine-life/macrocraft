using System.Text.Json; using System.Text.Json.Serialization;
namespace Macrocraft.Sim;

// The short war: seven even fights in a row. Both sides always bring the same army, so only packages and hands decide.
// You begin with one rule of your own. After a win you take one rule from the package you have just beaten and put it on the first or the second key.
// Who the seven are, what they run and who joins both sides on the way is in WarEnemies.cs. What the last of them makes of you is in WarWatcher.cs.

/// <summary>One of the seven. The id says whose face it is.</summary>
/// <param name="Line">What they say before the fight, in one sentence.</param>
public sealed record WarEnemy(string Id, string Name, string Line, TableTop Table)
{
    /// <summary>What they say once they are beaten, and once they have beaten you.</summary>
    public string Beaten { get; init; } = ""; public string Won { get; init; } = "";
}

/// <summary>One short war from its first fight to its last, kept in the save.</summary>
public sealed partial class ShortWar
{
    /// <summary>Fights in a war, places for rules on a key, and how many fights may be lost before the next loss ends it.</summary>
    public const int Fights = 7, Places = 3, Chances = 2;
    /// <summary>Which army, the fight to come (0 to 6), and how many losses it can still take.</summary>
    public int Start { get; set; } public int Round { get; set; } public int Left { get; set; } = Chances; public int Seed { get; set; }
    /// <summary>The rules on the first and the second key, in the order units read them. Attacking whoever is nearest is what everybody falls back on, so it takes no place.</summary>
    public List<Rule> First { get; set; } = new(); public List<Rule> Second { get; set; } = new();
    /// <summary>The last fight was won, and nobody has taken a rule for it yet.</summary>
    public bool Owed { get; set; }
    public bool Over { get; set; } public bool Won { get; set; }
    /// <summary>What whoever ended a lost war leaves behind for the next one.</summary>
    public Rule? Gift { get; set; }

    public static ShortWar New(int start, int seed = 0, Rule? gift = null)
    {
        var w = new ShortWar { Start = Math.Clamp(start, 0, Starts.Length - 1), Seed = seed }; w.First.Add(w.Own.Clone()); if (gift != null && !w.Holds(gift)) w.Second.Add(gift.Clone()); return w;
    }
    [JsonIgnore] public Rule Own => Starts[Start].Own;

    // ---------------------------------------------------------------- the two keys

    public List<Rule> On(int key) => key == 0 ? First : Second;
    /// <summary>The package a key makes: its rules, and under them what everybody does anyway.</summary>
    public Package Key(int k) => Make(k, On(k));
    /// <summary>The same with one more rule, and rule number <paramref name="gone"/> thrown out. The war stays as it is.</summary>
    public Package With(int k, Rule take, int gone = -1) => Make(k, Put(On(k), take, gone));
    static Package Make(int key, List<Rule> held) => WarRules.Package(key == 0 ? "First" : "Second", held);
    static List<Rule> Put(List<Rule> held, Rule take, int gone) { var l = held.ToList(); int clash = l.FindIndex(x => WarRules.Clash(x, take)); if (clash >= 0) gone = clash; if (gone >= 0 && gone < l.Count) l.RemoveAt(gone); l.Insert(0, take.Clone()); return WarRules.Sort(l); }
    /// <summary>The rule on a key that has to make way for this one even if there is room, because only the upper of the two would ever be read: the same rule twice, two that say whom to aim at in every case, or two things to do at the same moment. Below zero when there is none.</summary>
    public int Clash(int k, Rule take) => On(k).FindIndex(x => WarRules.Clash(x, take));
    /// <summary>Whether a key has a free place.</summary>
    public bool Room(int k) => On(k).Count < Places;
    bool Holds(Rule r) => First.Any(x => WarRules.Same(x, r)) || Second.Any(x => WarRules.Same(x, r));

    // ---------------------------------------------------------------- fight by fight

    [JsonIgnore] public WarEnemy Enemy => Enemies[Math.Min(Round, Fights - 1)];
    /// <summary>Every rule their units ran in a fight, the main kind's first, each once.</summary>
    List<Rule> Offered(int round) { var l = new List<Rule>(); foreach (var p in Packs(round).OrderBy(x => x.Key != Main).Select(x => x.Value)) foreach (var r in WarRules.Worth(p)) if (!l.Any(x => WarRules.Same(x, r))) l.Add(r); return l; }
    /// <summary>What can be taken after this win: every rule of the packages that were beaten, but none that is on both keys already.</summary>
    public List<Rule> Spoils() => Owed ? Offered(Round).Where(r => !(First.Any(x => WarRules.Same(x, r)) && Second.Any(x => WarRules.Same(x, r)))).Select(r => r.Clone()).ToList() : [];
    /// <summary>Puts a rule on a key for good and goes on to the next fight. When the key is full, rule number <paramref name="gone"/> leaves it for good.</summary>
    public void Take(Rule rule, int key, int gone = -1)
    {
        if (!Owed) return; var l = Put(On(key), rule, Room(key) ? -1 : Math.Clamp(gone, 0, Places - 1)); if (key == 0) First = l; else Second = l; Next();
    }
    /// <summary>Takes nothing and goes on.</summary>
    public void Leave() { if (Owed) Next(); }
    void Next() { Owed = false; Round = Math.Min(Round + 1, Fights - 1); }

    public void Win(Recording rec, Tuning? t = null) => Win(rec.Frames.Count == 0 || Round >= Fights - 1 ? new() : RivalEyes.Habits(rec, 0, t ?? new()));
    /// <param name="seen">What each kind of your units was seen doing.</param>
    public void Win(Dictionary<UnitKind, Habit> seen)
    {
        if (Over || Owed) return; if (Round >= Fights - 1) { Over = Won = true; return; } Shown.Add(seen.Where(x => x.Value.Shots > 0).ToDictionary(x => x.Key, x => x.Value)); Owed = true;
    }
    /// <summary>The same fight again, exactly as it was, until there are no more chances.</summary>
    public void Lose(Recording? rec = null, Tuning? t = null)
    {
        if (Over || Owed) return; if (Left > 0) { Left--; return; } Over = true; Gift = Offered(Round).FirstOrDefault(r => !WarRules.Same(r, Own))?.Clone();
    }

    // ---------------------------------------------------------------- saving

    static readonly JsonSerializerOptions Opt = new() { Converters = { new JsonStringEnumConverter() } };
    public string ToJson() => JsonSerializer.Serialize(this, Opt);
    /// <summary>Whether a war that comes out of a save makes sense. If it doesn't, there is nothing to go on with.</summary>
    [JsonIgnore] public bool Sound => Start >= 0 && Start < Starts.Length && Round is >= 0 and < Fights && Left is >= 0 and <= Chances && First is { Count: <= Places } && Second is { Count: <= Places } && Shown != null && Shown.All(d => d != null && d.Values.All(h => h != null)) && (!Won || Over) && First.Concat(Second).All(WarRules.Sound);
    /// <summary>Reads a war from a save. One that is broken gives a new war, and <paramref name="trouble"/> is the sentence that says so. An empty text is no war at all.</summary>
    public static ShortWar? FromJson(string s, out string trouble)
    {
        trouble = ""; if (string.IsNullOrWhiteSpace(s)) return null;
        try { if (JsonSerializer.Deserialize<ShortWar>(s, Opt) is { Sound: true } w) return w; } catch (JsonException) { } catch (NotSupportedException) { }
        trouble = "Your short war could not be read from the save, so a new one begins."; return New(0);
    }
}

/// <summary>How the rules on one key become a package.</summary>
public static class WarRules
{
    /// <summary>A rule that may interrupt anything, even a move.</summary>
    public static bool IsReflex(Rule r) => r.Do is Act.Dodge or Act.Sidestep or Act.ShootInRange;
    /// <summary>The same rule, whatever its numbers say: those can be changed at any time.</summary>
    public static bool Same(Rule a, Rule b) => a.Do == b.Do && a.Type == b.Type && a.For > 0 == b.For > 0 && a.When.Where(c => c.Kind != Cond.Always).Select(c => (c.Kind, c.Type)).OrderBy(x => x).SequenceEqual(b.When.Where(c => c.Kind != Cond.Always).Select(c => (c.Kind, c.Type)).OrderBy(x => x));
    /// <summary>Two rules that can't stand on one key, because the lower one would never be read: the same rule twice, two that take every case, or two things to do at the same moment, like stepping closer and backing away while reloading.</summary>
    public static bool Clash(Rule a, Rule b) => Same(a, b) || (!IsReflex(a) && !IsReflex(b) && a.IsAim == b.IsAim && (RuleText.Closes(a) ? RuleText.Closes(b) : !a.IsAim && Moment(a).SequenceEqual(Moment(b))));
    static IEnumerable<(Cond, UnitKind?)> Moment(Rule r) => r.When.Where(c => c.Kind != Cond.Always).Select(c => (c.Kind, c.Type)).OrderBy(x => x);
    /// <summary>What everybody does anyway and nobody has to win.</summary>
    static bool Plain(Rule r) => RuleText.Always(r) && r.Do is Act.AimNearest or Act.Shoot or Act.ShootStraight && r.When.All(c => c.Kind == Cond.Always);
    /// <summary>The rules of a package that are worth taking.</summary>
    public static List<Rule> Worth(Package p) => p.Reflexes.Concat(p.Attack).Where(r => !Plain(r)).ToList();
    public static bool Sound(Rule r) => r is { When: not null } && RuleText.Acts.ContainsKey(r.Do) && r.When.All(c => c != null && RuleText.Conds.ContainsKey(c.Kind));

    /// <summary>
    /// The order units read them in: reflexes, then whom to aim at, then what to do. Rules with more to check come first and those without anything to check last,
    /// so none is ever shut out by one above it. Of two that check as much, the newer one goes first.
    /// </summary>
    public static List<Rule> Sort(IEnumerable<Rule> held) => held.OrderBy(r => IsReflex(r) ? 0 : r.IsAim ? 1 : 2).ThenBy(r => RuleText.Always(r)).ThenByDescending(r => IsReflex(r) ? 0 : r.When.Count(c => c.Kind != Cond.Always)).ToList();

    public static Package Package(string name, IEnumerable<Rule> held)
    {
        var p = new Package { Name = name }; foreach (var r in Sort(held)) (IsReflex(r) ? p.Reflexes : p.Attack).Add(r.Clone());
        // Under a rule that takes every case the plain one would never be reached, so it isn't shown.
        int aims = p.Attack.Count(r => r.IsAim); if (!p.Attack.Any(r => r.IsAim && RuleText.Closes(r))) p.Attack.Insert(aims, new(Act.AimNearest)); if (!p.Attack.Any(r => !r.IsAim && RuleText.Closes(r))) p.Attack.Add(new(Act.Shoot));
        return p.Alone(RuleText.Alone.Max);
    }
}
