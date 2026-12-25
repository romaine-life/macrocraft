using System.Text.Json;
using System.Text.Json.Serialization;
namespace Macrocraft.Sim;

public enum Cond
{
    Always, WeaponReady, Reloading, MovedSinceShot, HealthBelow, HealthAbove, TargetedBy,
    EnemyWithin, NoEnemyWithin, TargetWithin, TargetBeyond, TargetIs, TargetHealthBelow, TargetComingAtMe,
    EnemiesSeen, FewerEnemiesThan, AlliesNear, FewerAlliesThan, WeOutnumber, TheyOutnumber, SurroundedOn,
    ShellComing, EnemyDodgedInARow, EnemyHeldInARow, EnemyLedInARow, EnemyAimedStraightInARow, Chance, FightingFor, NearWall,
    AbilityReady, TargetClear, HookComing, HooksSpent, TargetCrowd, FriendHurt, MendingAbove,
    // Places, friends, habits and squads. What they mean is in Words.cs.
    EnemyNearSpot, FarFromSpot, EnemyNearBase, FriendWithin, FriendAttacked, TheyBackedOff, TheyChased, SquadFighting, NoSquadFighting,
    // What anyone can see of a captain's charge. There is no piece for his flag, and there never may be.
    EnemyCharging, TargetWorn,
    // Somebody on their way past us.
    TargetPassing
}

public enum Act
{
    // Aim rules pick a target and let later rules decide what to do about it.
    AimNearest, AimWeakest, AimMostDangerous, AimType, AimWithSquad, AimFarthest, AimFinishable,
    // Do rules decide what the unit does this instant.
    Shoot, ShootAhead, ShootStraight, Chase, BackAway, BackToSquad, BackToStart, HoldStill, Dodge, Surround, Regroup, Spread, Flank, Continue,
    // For kegs, harpooners, medics and jammers. AimCrowd is an Aim rule in spite of its place.
    AimCrowd, ThrowHook, ThrowHookAhead, Sidestep, LightFuse, MendWorst, MendNearest, MendType, MendSame, RaiseField, LowerField,
    // The four from AimAttackers on are Aim rules too.
    ShootInRange, BackToSpot, AimAttackers, AimShared, AimNearSpot, AimNearBase,
    GetInFront,
    // For a squad whose captain waits to be told. There is no piece for what flags show, and there never may be.
    BlowHorn
}

public sealed class Condition
{
    public Cond Kind { get; set; }
    public float Value { get; set; }
    /// <summary>Only used by the counting conditions, as the distance they count within.</summary>
    public float Within { get; set; }
    /// <summary>Null means any kind of unit.</summary>
    public UnitKind? Type { get; set; }
    public Condition() { }
    public Condition(Cond k, float v = 0, UnitKind? type = null, float within = 0) { Kind = k; Value = v; Type = type; Within = within; }
    public Condition Clone() => (Condition)MemberwiseClone();
}

public sealed class Rule
{
    public List<Condition> When { get; set; } = new();
    public Act Do { get; set; }
    public float Value { get; set; }
    public UnitKind? Type { get; set; }
    /// <summary>Once followed, a Do rule is kept up for this many seconds. Zero means it is weighed again every instant, like any other.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float For { get; set; }
    public bool On { get; set; } = true;
    public Rule() { }
    public Rule(Act a, params Condition[] when) { Do = a; When = when.ToList(); }
    [JsonIgnore] public bool IsAim => Do is <= Act.AimFinishable or Act.AimCrowd or >= Act.AimAttackers and <= Act.AimNearBase;
    public Rule Clone() => new() { Do = Do, Value = Value, Type = Type, For = For, On = On, When = When.Select(c => c.Clone()).ToList() };
}

public enum Part { Attack, LeftAlone, Reflexes }

/// <summary>A unit's program: what Attack means, what it does when left alone, and what may interrupt a move.</summary>
public sealed class Package
{
    public string Name { get; set; } = "New package";
    public string Note { get; set; } = "";
    public List<Rule> Attack { get; set; } = new();
    /// <summary>Only read when the package has Left alone rules of its own.</summary>
    public List<Rule> LeftAlone { get; set; } = new();
    /// <summary>Left alone, the same as Attack, once an enemy is this close. Zero means it has <see cref="LeftAlone"/> rules of its own instead, as every package saved before this did.</summary>
    public float AloneWithin { get; set; }
    /// <summary>How close, unless somebody chose otherwise.</summary>
    public const float UsualAlone = 6;
    [JsonIgnore] public bool AloneLikeAttack => AloneWithin > 0;
    public List<Rule> Reflexes { get; set; } = new();
    public List<Rule> this[Part p] => p switch { Part.Attack => Attack, Part.LeftAlone => LeftAlone, _ => Reflexes };
    public Package Clone() => new() { Name = Name, Note = Note, Attack = Copy(Attack), LeftAlone = Copy(LeftAlone), AloneWithin = AloneWithin, Reflexes = Copy(Reflexes) };
    static List<Rule> Copy(List<Rule> r) => r.Select(x => x.Clone()).ToList();
    /// <summary>Left alone, the same as Attack from here on. Without a distance, the last one its own rules mention is kept.</summary>
    public Package Alone(float within = 0)
    {
        if (within <= 0) within = LeftAlone.SelectMany(r => r.When).LastOrDefault(c => c.Kind == Cond.EnemyWithin && c.Type == null)?.Value ?? UsualAlone;
        AloneWithin = Math.Clamp(within, RuleText.Alone.Min, RuleText.Alone.Max); LeftAlone.Clear(); return this;
    }
    /// <summary>
    /// Left alone rules of its own from here on. They start as a copy of the Attack rules, so nothing changes until one of them is edited.
    /// Aiming, backing away and rules that look elsewhere (its spot, its base, its friends) never waited for the distance, so they are copied as they are.
    /// </summary>
    public Package AloneByItself()
    {
        if (!AloneLikeAttack) return this; LeftAlone = Copy(Attack); foreach (var r in LeftAlone) if (!r.IsAim && r.Do != Act.BackAway && !World.SeesFar(r)) r.When.Add(new(Cond.EnemyWithin, AloneWithin)); AloneWithin = 0; return this;
    }
    /// <summary>
    /// Packages used to write the Attack rules out twice, the second time with "any enemy is within" added here and there. Those become
    /// "the same as Attack", so that each number is there once. Left alone rules that say anything else are left as they are.
    /// </summary>
    public Package JoinUp()
    {
        if (AloneLikeAttack || Attack.Count == 0 || LeftAlone.Count != Attack.Count) return this; float within = 0;
        for (int i = 0; i < Attack.Count; i++)
        {
            Rule a = Attack[i], b = LeftAlone[i]; var extra = b.When.Count == a.When.Count + 1 ? b.When[^1] : null; if (extra is { } x && (x.Kind != Cond.EnemyWithin || x.Type != null || (within != 0 && within != x.Value))) return this;
            if (extra != null) within = extra.Value; if (a.Do != b.Do || a.Value != b.Value || a.Type != b.Type || a.For != b.For || a.On != b.On || b.When.Count - a.When.Count is not (0 or 1) || !a.When.Zip(b.When).All(z => z.First.Kind == z.Second.Kind && z.First.Value == z.Second.Value && z.First.Within == z.Second.Within && z.First.Type == z.Second.Type)) return this;
        }
        return Alone(within == 0 ? RuleText.Alone.Max : within);
    }

    public string ToJson() => JsonSerializer.Serialize(this, OptAll);
    static readonly JsonSerializerOptions OptAll = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public static Package FromJson(string s) => JsonSerializer.Deserialize<Package>(s, OptAll) ?? new();
    /// <summary>Reads what it can. A package written by another version, with a rule this one does not have, is handed back untouched.</summary>
    public static (List<Package> Read, List<string> Unread) ReadAll(IEnumerable<string> all)
    {
        var ok = new List<Package>(); var bad = new List<string>(); foreach (string s in all) try { ok.Add(s.Contains(nameof(AloneWithin)) ? FromJson(s) : FromJson(s).JoinUp()); } catch (JsonException) { bad.Add(s); } return (ok, bad);
    }
}

/// <summary>Words and slider limits for each rule piece. The editor and the inspector both read from here.</summary>
public static class RuleText
{
    /// <summary>{v} is the value, {t} the unit type, {ts} its plural, {n} the bare noun, {w} the distance counted within. For our own side, {f} is "a friendly lobber", {fs} "friendly lobbers" and {ks} just "lobbers".</summary>
    public sealed record Info(string Text, float Min = 0, float Max = 0, float Step = 0, float Default = 0, float WithinDefault = 0)
    {
        /// <summary>What has to be true before the action does anything. Without it the rule is skipped, so it belongs in the sentence.</summary>
        public Need[] Needs { get; init; } = [];
        /// <summary>The action named by itself, where the words of the sentence would not be clear alone.</summary>
        public string Alone { get; init; } = "";
        /// <summary>The value is a distance on the ground.</summary>
        public bool Far { get; init; }
    }
    /// <summary><see cref="Said"/> is the condition that says the same, so it is not repeated when the player has written it.</summary>
    public sealed record Need(string Text, Cond? Said = null);

    /// <summary>The one line that stands for a whole Left alone part.</summary>
    public static readonly Info Alone = new("The same as Attack, once an enemy is within {v}.", 1, 14, 0.25f, Package.UsualAlone);
    public static string DescribeAlone(Package p) => Fill(Alone.Text, p.AloneWithin, 0, null);

    public static readonly Dictionary<Cond, Info> Conds = new()
    {
        [Cond.Always] = new("always"),
        [Cond.WeaponReady] = new("my weapon is ready"),
        [Cond.Reloading] = new("my weapon is reloading"),
        [Cond.MovedSinceShot] = new("I have moved since my last shot"),
        [Cond.HealthBelow] = new("my health is below {v}%", 5, 100, 5, 35),
        [Cond.HealthAbove] = new("my health is above {v}%", 0, 95, 5, 50),
        [Cond.TargetedBy] = new("{v} or more enemies are attacking me", 1, 12, 1, 2),
        [Cond.EnemyWithin] = new("{t} is closer than {v}", 0.5f, 14, 0.25f, 4) { Far = true },
        [Cond.NoEnemyWithin] = new("no {n} is closer than {v}", 0.5f, 14, 0.25f, 4) { Far = true },
        [Cond.TargetWithin] = new("my target is closer than {v}", 0.5f, 14, 0.25f, 4) { Far = true },
        [Cond.TargetBeyond] = new("my target is farther than {v}", 0.5f, 14, 0.25f, 4) { Far = true },
        [Cond.TargetIs] = new("my target is {t}"),
        [Cond.TargetHealthBelow] = new("my target's health is below {v}%", 5, 100, 5, 40),
        [Cond.TargetComingAtMe] = new("my target is coming at me"),
        [Cond.EnemiesSeen] = new("{v} or more {ts} are within {w}", 1, 30, 1, 3, 10),
        [Cond.FewerEnemiesThan] = new("fewer than {v} {ts} are within {w}", 1, 30, 1, 3, 10),
        [Cond.AlliesNear] = new("{v} or more {fs} are within {w}", 1, 30, 1, 3, 4),
        [Cond.FewerAlliesThan] = new("fewer than {v} {fs} are within {w}", 1, 30, 1, 3, 4),
        [Cond.WeOutnumber] = new("we are at least {v} times as strong within {w}", 0.5f, 4, 0.1f, 1.5f, 9),
        [Cond.TheyOutnumber] = new("they are at least {v} times as strong within {w}", 0.5f, 4, 0.1f, 1.5f, 9),
        [Cond.SurroundedOn] = new("my target is attacked from {v} or more sides", 1, 6, 1, 3),
        [Cond.ShellComing] = new("a shell is coming at me"),
        [Cond.EnemyDodgedInARow] = new("they dodged the last {v} shells", 1, 6, 1, 2),
        [Cond.EnemyHeldInARow] = new("they held still for the last {v} shells", 1, 6, 1, 2),
        [Cond.EnemyLedInARow] = new("their last {v} shells were aimed ahead", 1, 6, 1, 2),
        [Cond.EnemyAimedStraightInARow] = new("their last {v} shells were aimed straight at us", 1, 6, 1, 2),
        [Cond.Chance] = new("a {v}% coin flip comes up", 5, 95, 5, 50),
        [Cond.FightingFor] = new("this fight has lasted {v} seconds", 1, 60, 1, 5),
        [Cond.NearWall] = new("a wall is within {v} behind me", 0.5f, 6, 0.25f, 2) { Far = true },
        [Cond.AbilityReady] = new("my hook is ready"),
        [Cond.TargetClear] = new("nobody stands between me and my target"),
        [Cond.HookComing] = new("a hook is aimed at me"),
        [Cond.HooksSpent] = new("their harpooners have all just thrown"),
        [Cond.TargetCrowd] = new("{v} or more enemies are within {w} of my target", 1, 12, 1, 2, 2),
        [Cond.FriendHurt] = new("a friend within {w} is below {v}% health", 5, 100, 5, 60, 6),
        [Cond.MendingAbove] = new("the friend I am mending is above {v}% health", 5, 95, 5, 80),
        [Cond.EnemyNearSpot] = new("{t} is within {v} of where I was sent", 1, 20, 0.5f, 8),
        [Cond.FarFromSpot] = new("I have strayed more than {v} from where I was sent", 1, 20, 0.5f, 6),
        [Cond.EnemyNearBase] = new("{t} is within {v} of my base", 1, 20, 0.5f, 10),
        [Cond.FriendWithin] = new("{f} is within {v}", 0.5f, 14, 0.25f, 5) { Far = true },
        [Cond.FriendAttacked] = new("{f} within {v} is under attack", 1, 14, 0.5f, 8) { Far = true },
        [Cond.TheyBackedOff] = new("they have backed away {v} times in a row", 1, 6, 1, 3),
        [Cond.TheyChased] = new("they have chased us {v} times in a row", 1, 6, 1, 3),
        [Cond.SquadFighting] = new("another of my squads has been fighting for {v} seconds", 0.5f, 20, 0.5f, 2),
        [Cond.NoSquadFighting] = new("another of my squads has yet to start the fight"),
        [Cond.EnemyCharging] = new("a charging enemy is within {v}", 0.5f, 14, 0.25f, 8),
        [Cond.TargetWorn] = new("my target is worn out or resting"),
        [Cond.TargetPassing] = new("my target is heading past me"),
    };

    public static readonly Dictionary<Act, Info> Acts = new()
    {
        [Act.AimNearest] = new("aim at the nearest"),
        [Act.AimWeakest] = new("aim at the one with least health"),
        [Act.AimMostDangerous] = new("aim at the most dangerous-looking"),
        [Act.AimType] = new("aim at it") { Needs = [new("{t} is in sight")], Alone = "aim at {ts}" },
        [Act.AimWithSquad] = new("aim at the one most of them chose") { Needs = [new("friends are aiming at someone near me")], Alone = "aim where my squad aims" },
        [Act.AimFarthest] = new("aim at the farthest one") { Needs = [new("any enemy is in range")], Alone = "aim at the farthest in range" },
        [Act.AimFinishable] = new("aim at that one") { Needs = [new("my next shot would kill someone in range")], Alone = "aim at one my next shot would kill" },
        [Act.Shoot] = new("move in and attack"),
        [Act.ShootAhead] = new("shoot where they will dodge"),
        [Act.ShootStraight] = new("shoot straight at them"),
        [Act.Chase] = new("close in", 0, 12, 0.25f, 2) { Far = true, Needs = [new("my target is farther than {v}")] },
        [Act.BackAway] = new("back away", 1, 14, 0.25f, 4.5f) { Far = true, Needs = [new("any enemy is closer than {v}")] },
        [Act.BackToSquad] = new("fall back to it") { Needs = [new("I'm away from my squad")], Alone = "fall back to my squad" },
        [Act.BackToStart] = new("run back there") { Needs = [new("I'm away from where I started")], Alone = "run back to where I started" },
        [Act.HoldStill] = new("hold still"),
        [Act.Dodge] = new("dodge the shell") { Needs = [new("a shell is about to hit me", Cond.ShellComing)] },
        [Act.Surround] = new("take a free side of my target and attack") { Alone = "take a free side" },
        [Act.Regroup] = new("wait for it to gather") { Needs = [new("my squad is strung out")], Alone = "wait for my squad to gather" },
        [Act.Spread] = new("spread out", 0.5f, 5, 0.25f, 2) { Far = true, Needs = [new("a friend is closer than {v}")] },
        [Act.Flank] = new("circle behind it") { Needs = [new("I'm not behind my target yet")], Alone = "circle behind the target" },
        [Act.Continue] = new("keep following it") { Needs = [new("I have an order to go somewhere")], Alone = "keep going where I was told" },
        [Act.AimCrowd] = new("aim at the thickest crowd"),
        [Act.ThrowHook] = new("throw it straight at them") { Needs = [new("my hook is ready", Cond.AbilityReady), new("it can reach my target")], Alone = "throw my hook straight at the target" },
        [Act.ThrowHookAhead] = new("throw it where they are heading") { Needs = [new("my hook is ready", Cond.AbilityReady), new("it can reach my target")], Alone = "throw my hook where the target is heading" },
        [Act.Sidestep] = new("step out of its path") { Needs = [new("a hook is aimed at me", Cond.HookComing)], Alone = "step out of the hook's path" },
        [Act.LightFuse] = new("light my fuse"),
        [Act.MendWorst] = new("mend whoever is worst off") { Needs = [new("a friend nearby is hurt", Cond.FriendHurt)] },
        [Act.MendNearest] = new("mend the nearest one") { Needs = [new("a friend nearby is hurt", Cond.FriendHurt)], Alone = "mend the nearest hurt friend" },
        [Act.MendType] = new("mend it") { Needs = [new("{t} nearby is hurt")], Alone = "mend hurt {ts}" },
        [Act.MendSame] = new("keep mending the same friend") { Needs = [new("the friend I was mending is still hurt")] },
        [Act.RaiseField] = new("raise it") { Needs = [new("my jamming field isn't up")], Alone = "raise my jamming field" },
        [Act.LowerField] = new("lower it") { Needs = [new("my jamming field is up")], Alone = "lower my jamming field" },
        [Act.ShootInRange] = new("shoot that enemy") { Needs = [new("my weapon is ready", Cond.WeaponReady), new("an enemy is in range")], Alone = "shoot whoever is in range" },
        [Act.BackToSpot] = new("go back there") { Needs = [new("I'm away from where I was sent", Cond.FarFromSpot)], Alone = "go back to where I was sent" },
        [Act.AimAttackers] = new("aim at whoever is attacking it") { Needs = [new("{f} nearby is under attack")], Alone = "aim at whoever is attacking my {ks}" },
        [Act.AimShared] = new("aim at the nearest of those", 1, 12, 1, 4) { Needs = [new("fewer than {v} of us are aiming at someone")], Alone = "aim at the nearest that fewer than {v} of us are aiming at" },
        [Act.AimNearSpot] = new("aim at whoever is closest to where I was sent"),
        [Act.AimNearBase] = new("aim at whoever is closest to it") { Needs = [new("we have a base", Cond.EnemyNearBase)], Alone = "aim at whoever is closest to my base" },
        [Act.GetInFront] = new("get in front of it") { Needs = [new("my target is on the move", Cond.TargetPassing)], Alone = "get in front of the target" },
        [Act.BlowHorn] = new("blow the horn") { Needs = [new("our captain is ready")], Alone = "blow our captain's horn" },
    };

    /// <summary>A guess that counts on a jump back. It has words of its own, because they are the reason why its shells land behind whoever walks up to it.</summary>
    static readonly Info Behind = new("shoot behind them, where they would jump");
    static Info Of(Rule r) => r is { Do: Act.ShootAhead, Value: > 0 } ? Behind : Acts[r.Do];

    /// <summary>How a Do rule says that it is kept up, and the slider for how long.</summary>
    public static readonly Info Keep = new("and keep at it for {v} seconds", 0.5f, 10, 0.5f, 3);
    /// <summary>Whether keeping at it means anything for an action. Things done in an instant have nothing to keep up.</summary>
    public static bool CanKeep(Act a) => a is >= Act.Shoot and <= Act.Continue and not Act.Dodge or Act.ShootInRange or Act.BackToSpot or Act.GetInFront;

    public static string TypeName(UnitKind? t) => t is null ? "any enemy" : "a " + t.ToString()!.ToLowerInvariant();
    public static string TypeNoun(UnitKind? t) => t is null ? "enemy" : t.ToString()!.ToLowerInvariant();
    public static string TypeNames(UnitKind? t) => t switch { null => "enemies", UnitKind.Barracks => "barracks", _ => t.ToString()!.ToLowerInvariant() + "s" };
    internal static string Num(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    static string Fill(string s, float v, float w, UnitKind? t) => Kinds(s.Replace("{v}", Num(v)).Replace("{w}", Num(w)).Replace("last 1 shells were", "last shell was").Replace("last 1 shells", "last shell"), t);
    /// <summary>Puts a kind of unit into a phrase wherever it has room for one.</summary>
    public static string Kinds(string s, UnitKind? t)
    {
        foreach (string tag in KindTags) if (s.Contains(tag)) s = s.Replace(tag, KindWord(tag[1..^1], t)); return s;
    }
    static readonly string[] KindTags = ["{ts}", "{t}", "{n}", "{fs}", "{f}", "{ks}"];
    public static bool HasKind(Info i) => i.Needs.Select(n => n.Text).Append(i.Text).Any(s => KindTags.Any(s.Contains));
    public static string KindWord(string tag, UnitKind? t) => tag switch
    {
        "ts" => TypeNames(t), "n" => TypeNoun(t), "f" => t is null ? "a friend" : "a friendly " + TypeNoun(t), "fs" => t is null ? "friends" : "friendly " + TypeNames(t), "ks" => t is null ? "friends" : TypeNames(t), _ => TypeName(t),
    };
    public static string Describe(Condition c) => Fill(Conds[c.Kind].Text, c.Value, c.Within, c.Type);
    internal static string Up(string s) => s == "" ? s : char.ToUpperInvariant(s[0]) + s[1..];
    /// <summary>The action by itself, without saying when.</summary>
    public static string DescribeAct(Rule r) { var i = Of(r); return Fill(i.Alone != "" ? i.Alone : i.Text, r.Value, 0, r.Type) + Kept(r); }
    static string Kept(Rule r) => r.For > 0 ? ", " + Fill(Keep.Text, r.For, 0, null) : "";
    /// <summary>What the action needs and the player has not already written as a condition.</summary>
    public static Need[] Needs(Rule r) => Covered(r) ? [] : Acts[r.Do].Needs.Where(n => n.Said is not { } c || r.When.All(w => w.Kind != c)).ToArray();
    /// <summary>A condition of the player's own already sees to what the action needs, such as "any enemy is closer than 3" for backing away to 6.</summary>
    static bool Covered(Rule r) => r.When.Any(w => r.Do switch
    {
        Act.BackAway => w.Kind == Cond.EnemyWithin && w.Type == null && w.Value <= r.Value, Act.Chase => w.Kind == Cond.TargetBeyond && w.Value >= r.Value,
        Act.AimType => w.Type == r.Type && w.Kind is Cond.EnemyWithin or Cond.EnemiesSeen or Cond.EnemyNearSpot or Cond.EnemyNearBase, _ => false,
    });
    /// <summary>What the rule does, as it goes into its sentence. A distance that the conditions have made pointless is only named again when the rule is kept up, because then it is where the unit stops.</summary>
    public static string ActText(Rule r) => !Covered(r) ? Of(r).Text : r.Do == Act.AimType ? Acts[r.Do].Alone : r.For <= 0 ? Acts[r.Do].Text : r.Do == Act.Chase ? "close in until it is within {v}" : "back away until nobody is closer than {v}";
    public static string Describe(Rule r, Need n) => Fill(n.Text, r.Value, 0, r.Type);
    /// <summary>Everything that has to be true for the rule to be followed, in words.</summary>
    public static List<string> Whens(Rule r) => r.When.Where(c => c.Kind != Cond.Always).Select(Describe).Concat(Needs(r).Select(n => Describe(r, n))).ToList();
    /// <summary>Nothing to check, so it always goes ahead.</summary>
    public static bool Always(Rule r) => r.When.All(c => c.Kind == Cond.Always) && Acts[r.Do].Needs.Length == 0;
    /// <summary>Once it is reached, no later rule of its sort ever is.</summary>
    public static bool Closes(Rule r) => r.On && Always(r) && r.Do != Act.LightFuse;

    /// <summary>
    /// The word in front of a rule: "If" when it has something to check, "Always" or "Otherwise" when it does not, and "Never" when a rule
    /// above it already takes every case. Aim rules and Do rules are read separately, so each only looks at its own sort.
    /// </summary>
    public static string Lead(IReadOnlyList<Rule> part, int i)
    {
        var r = part[i]; bool any = false; for (int k = 0; k < i; k++) { if (!part[k].On || part[k].IsAim != r.IsAim) continue; if (Closes(part[k])) return Always(r) ? "Never" : "If"; any = true; }
        return !Always(r) ? "If" : any ? "Otherwise" : r.IsAim ? "" : "Always";
    }
    public static bool Reached(IReadOnlyList<Rule> part, int i) { for (int k = 0; k < i; k++) if (part[k].IsAim == part[i].IsAim && Closes(part[k])) return false; return true; }
    static string Say(Rule r, string lead) { string a = Fill(ActText(r), r.Value, 0, r.Type) + Kept(r); return lead switch { "If" => "If " + string.Join(" and ", Whens(r)) + ", " + a, "" => Up(a), "Always" => "Always " + a, "Never" => "Never reached: " + a, _ => lead + ", " + a }; }
    /// <summary>One rule by itself.</summary>
    public static string Describe(Rule r) => Say(r, !Always(r) ? "If" : r.IsAim ? "" : "Otherwise");
    /// <summary>A rule as a sentence, in its place among the others.</summary>
    public static string Describe(IReadOnlyList<Rule> part, int i) => Say(part[i], Lead(part, i));
}
