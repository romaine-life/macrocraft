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
    EnemyNearSpot, FarFromSpot, EnemyNearBase, FriendWithin, FriendAttacked, FewerOnTarget, TheyBackedOff, TheyChased, SquadFighting, NoSquadFighting,
    // What anyone can see of a captain's charge. There is no piece for his flag, and there never may be.
    EnemyCharging, TargetWorn
}

public enum Act
{
    // Aim rules pick a target and let later rules decide what to do about it.
    AimNearest, AimWeakest, AimMostDangerous, AimType, AimWithSquad, AimFarthest, AimFinishable,
    // Do rules decide what the unit does this instant.
    Shoot, ShootAhead, ShootStraight, Chase, BackAway, BackToSquad, BackToStart, HoldStill, Dodge, Surround, Regroup, Spread, Flank, Continue,
    // For kegs, harpooners, medics and jammers. AimCrowd is an Aim rule in spite of its place.
    AimCrowd, ThrowHook, ThrowHookAhead, Sidestep, LightFuse, MendWorst, MendNearest, MendType, MendSame, RaiseField, LowerField,
    // The last four are Aim rules too.
    ShootInRange, BackToSpot, AimAttackers, AimShared, AimNearSpot, AimNearBase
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
    public List<Rule> LeftAlone { get; set; } = new();
    public List<Rule> Reflexes { get; set; } = new();
    public List<Rule> this[Part p] => p switch { Part.Attack => Attack, Part.LeftAlone => LeftAlone, _ => Reflexes };
    public Package Clone() => new() { Name = Name, Note = Note, Attack = Copy(Attack), LeftAlone = Copy(LeftAlone), Reflexes = Copy(Reflexes) };
    static List<Rule> Copy(List<Rule> r) => r.Select(x => x.Clone()).ToList();

    public string ToJson() => JsonSerializer.Serialize(this, OptAll);
    static readonly JsonSerializerOptions OptAll = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public static Package FromJson(string s) => JsonSerializer.Deserialize<Package>(s, OptAll) ?? new();
    /// <summary>Reads what it can. A package written by another version, with a rule this one does not have, is handed back untouched.</summary>
    public static (List<Package> Read, List<string> Unread) ReadAll(IEnumerable<string> all)
    {
        var ok = new List<Package>(); var bad = new List<string>(); foreach (string s in all) try { ok.Add(FromJson(s)); } catch (JsonException) { bad.Add(s); } return (ok, bad);
    }
}

/// <summary>Words and slider limits for each rule piece. The editor and the inspector both read from here.</summary>
public static class RuleText
{
    /// <summary>{v} is the value, {t} the unit type, {ts} its plural, {n} the bare noun, {w} the distance counted within. For our own side, {f} is "a friendly lobber", {fs} "friendly lobbers" and {ks} just "lobbers".</summary>
    public sealed record Info(string Text, float Min = 0, float Max = 0, float Step = 0, float Default = 0, float WithinDefault = 0);

    public static readonly Dictionary<Cond, Info> Conds = new()
    {
        [Cond.Always] = new("always"),
        [Cond.WeaponReady] = new("my weapon is ready"),
        [Cond.Reloading] = new("my weapon is reloading"),
        [Cond.MovedSinceShot] = new("I have moved since my last shot"),
        [Cond.HealthBelow] = new("my health is below {v}%", 5, 100, 5, 35),
        [Cond.HealthAbove] = new("my health is above {v}%", 0, 95, 5, 50),
        [Cond.TargetedBy] = new("{v} or more enemies are attacking me", 1, 12, 1, 2),
        [Cond.EnemyWithin] = new("{t} is within {v}", 0.5f, 14, 0.25f, 4),
        [Cond.NoEnemyWithin] = new("no {n} is within {v}", 0.5f, 14, 0.25f, 4),
        [Cond.TargetWithin] = new("my target is within {v}", 0.5f, 14, 0.25f, 4),
        [Cond.TargetBeyond] = new("my target is farther than {v}", 0.5f, 14, 0.25f, 4),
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
        [Cond.NearWall] = new("a wall is within {v} behind me", 0.5f, 6, 0.25f, 2),
        [Cond.AbilityReady] = new("my ability is ready"),
        [Cond.TargetClear] = new("nobody stands between me and my target"),
        [Cond.HookComing] = new("a hook is aimed at me"),
        [Cond.HooksSpent] = new("their harpooners have all just thrown"),
        [Cond.TargetCrowd] = new("{v} or more enemies are within {w} of my target", 1, 12, 1, 2, 2),
        [Cond.FriendHurt] = new("a friend within {w} is below {v}% health", 5, 100, 5, 60, 6),
        [Cond.MendingAbove] = new("the friend I am mending is above {v}% health", 5, 95, 5, 80),
        [Cond.EnemyNearSpot] = new("{t} is within {v} of where I was sent", 1, 20, 0.5f, 8),
        [Cond.FarFromSpot] = new("I have strayed more than {v} from where I was sent", 1, 20, 0.5f, 6),
        [Cond.EnemyNearBase] = new("{t} is within {v} of my base", 1, 20, 0.5f, 10),
        [Cond.FriendWithin] = new("{f} is within {v}", 0.5f, 14, 0.25f, 5),
        [Cond.FriendAttacked] = new("{f} within {v} is under attack", 1, 14, 0.5f, 8),
        [Cond.FewerOnTarget] = new("fewer than {v} of us are aiming at my target", 1, 12, 1, 4),
        [Cond.TheyBackedOff] = new("they have backed away {v} times in a row", 1, 6, 1, 3),
        [Cond.TheyChased] = new("they have chased us {v} times in a row", 1, 6, 1, 3),
        [Cond.SquadFighting] = new("another of my squads has been fighting for {v} seconds", 0.5f, 20, 0.5f, 2),
        [Cond.NoSquadFighting] = new("no other squad of mine is fighting"),
        [Cond.EnemyCharging] = new("a charging enemy is within {v}", 0.5f, 14, 0.25f, 8),
        [Cond.TargetWorn] = new("my target is worn out from charging"),
    };

    public static readonly Dictionary<Act, Info> Acts = new()
    {
        [Act.AimNearest] = new("aim at the nearest"),
        [Act.AimWeakest] = new("aim at the one with least health"),
        [Act.AimMostDangerous] = new("aim at the most dangerous-looking"),
        [Act.AimType] = new("aim at {ts} first"),
        [Act.AimWithSquad] = new("aim at what most of my squad is aiming at"),
        [Act.AimFarthest] = new("aim at the farthest in range"),
        [Act.AimFinishable] = new("aim at one my next shot would kill"),
        [Act.Shoot] = new("shoot, moving in if needed"),
        [Act.ShootAhead] = new("shoot where they will dodge"),
        [Act.ShootStraight] = new("shoot straight at them"),
        [Act.Chase] = new("close in until {v} apart", 0, 12, 0.25f, 0),
        [Act.BackAway] = new("back away until {v} apart", 1, 14, 0.25f, 6),
        [Act.BackToSquad] = new("fall back to my squad"),
        [Act.BackToStart] = new("run back to where I started"),
        [Act.HoldStill] = new("hold still"),
        [Act.Dodge] = new("dodge the shell"),
        [Act.Surround] = new("take a free side of the target"),
        [Act.Regroup] = new("wait for my squad to gather"),
        [Act.Spread] = new("spread out to {v} apart", 0.5f, 5, 0.25f, 2),
        [Act.Flank] = new("circle behind the target"),
        [Act.Continue] = new("keep going where I was told"),
        [Act.AimCrowd] = new("aim at the thickest crowd"),
        [Act.ThrowHook] = new("throw my hook straight at the target"),
        [Act.ThrowHookAhead] = new("throw my hook where the target is heading"),
        [Act.Sidestep] = new("step out of the hook's path"),
        [Act.LightFuse] = new("light my fuse"),
        [Act.MendWorst] = new("mend whoever is hurt worst"),
        [Act.MendNearest] = new("mend the nearest hurt friend"),
        [Act.MendType] = new("mend hurt {ts}"),
        [Act.MendSame] = new("keep mending the same friend"),
        [Act.RaiseField] = new("raise my jamming field"),
        [Act.LowerField] = new("lower my jamming field"),
        [Act.ShootInRange] = new("shoot whoever is in range"),
        [Act.BackToSpot] = new("go back to where I was sent"),
        [Act.AimAttackers] = new("aim at whoever is attacking my {ks}"),
        [Act.AimShared] = new("aim at the nearest that fewer than {v} of us are aiming at", 1, 12, 1, 4),
        [Act.AimNearSpot] = new("aim at whoever is closest to where I was sent"),
        [Act.AimNearBase] = new("aim at whoever is closest to my base"),
    };

    /// <summary>How a Do rule says that it is kept up, and the slider for how long.</summary>
    public static readonly Info Keep = new("and keep at it for {v} seconds", 0.5f, 10, 0.5f, 3);
    /// <summary>Whether keeping at it means anything for an action. Things done in an instant have nothing to keep up.</summary>
    public static bool CanKeep(Act a) => a is >= Act.Shoot and <= Act.Continue and not Act.Dodge or Act.ShootInRange or Act.BackToSpot;

    public static string TypeName(UnitKind? t) => t is null ? "any enemy" : "a " + t.ToString()!.ToLowerInvariant();
    public static string TypeNoun(UnitKind? t) => t is null ? "enemy" : t.ToString()!.ToLowerInvariant();
    public static string TypeNames(UnitKind? t) => t switch { null => "enemies", UnitKind.Barracks => "barracks", _ => t.ToString()!.ToLowerInvariant() + "s" };
    static string Num(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    static string Fill(string s, float v, float w, UnitKind? t) => Kinds(s.Replace("{v}", Num(v)).Replace("{w}", Num(w)), t);
    /// <summary>Puts a kind of unit into a phrase wherever it has room for one.</summary>
    public static string Kinds(string s, UnitKind? t)
    {
        foreach (string tag in KindTags) if (s.Contains(tag)) s = s.Replace(tag, KindWord(tag[1..^1], t)); return s;
    }
    static readonly string[] KindTags = ["{ts}", "{t}", "{n}", "{fs}", "{f}", "{ks}"];
    public static bool HasKind(Info i) => KindTags.Any(i.Text.Contains);
    /// <summary>Whether a phrase is about our own side, so that "any" means any friend and not any enemy.</summary>
    public static bool AboutFriends(Info i) => i.Text.Contains("{f}") || i.Text.Contains("{fs}") || i.Text.Contains("{ks}");
    public static string KindWord(string tag, UnitKind? t) => tag switch
    {
        "ts" => TypeNames(t), "n" => TypeNoun(t), "f" => t is null ? "a friend" : "a friendly " + TypeNoun(t), "fs" => t is null ? "friends" : "friendly " + TypeNames(t), "ks" => t is null ? "friends" : TypeNames(t), _ => TypeName(t),
    };
    public static string Describe(Condition c) => Fill(Conds[c.Kind].Text, c.Value, c.Within, c.Type);
    public static string DescribeAct(Rule r) => Fill(Acts[r.Do].Text, r.Value, 0, r.Type) + (r.For > 0 ? ", " + Fill(Keep.Text, r.For, 0, null) : "");
    public static string Describe(Rule r)
    {
        var w = r.When.Where(c => c.Kind != Cond.Always).Select(Describe).ToList();
        if (w.Count == 0) { var a = DescribeAct(r); return r.IsAim ? char.ToUpperInvariant(a[0]) + a[1..] : "Otherwise, " + a; }
        return "If " + string.Join(" and ", w) + ", " + DescribeAct(r);
    }
}
