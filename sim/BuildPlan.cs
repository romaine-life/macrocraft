using System.Numerics; using System.Text.Json; using System.Text.Json.Serialization;
namespace Macrocraft.Sim;

public enum PlanCond { Minerals, After, Before, Have, HaveFewer, Seen, UnderAttack, Quiet, Waiting, FewLeft, Stronger, Dry, BeatenOff, Crowded, Outnumbered, Mobbed }
/// <summary>From March on, lines do for an enemy what a player does by hand. Only the enemy's plans have those: the player's army answers to the player.</summary>
public enum PlanAct { Train, Build, Learn, SendNew, HideWorkers, Scout, March, Raid, BringHome, Overtime, Captain, AllOut, HitBack, GiveUp }
public enum Place { NearHome, Front, AtMinerals, Spot }
/// <summary>A side can learn one of these and never another.</summary>
public enum Doctrine { LongBarrels, HeavyPlates, QuickLoaders }

public sealed class PlanWhen
{
    public PlanCond Kind { get; set; } public float Value { get; set; }
    /// <summary>Null means any soldier.</summary>
    public UnitKind? Type { get; set; }
    public PlanWhen() { }
    public PlanWhen(PlanCond k, float v = 0, UnitKind? t = null) { Kind = k; Value = v; Type = t; }
    public PlanWhen Clone() => (PlanWhen)MemberwiseClone();
}

/// <summary>One line of a build plan: conditions, then one thing for the base to do.</summary>
public sealed class PlanLine
{
    public List<PlanWhen> When { get; set; } = new();
    public PlanAct Do { get; set; }
    public UnitKind Make { get; set; } = UnitKind.Worker;
    /// <summary>Stop once this many are standing or on their way.</summary>
    public float UpTo { get; set; } = 1;
    public Place Where { get; set; }
    public float X { get; set; } public float Y { get; set; }
    public int Squad { get; set; } = 1;
    /// <summary>Name of the package new units get. Empty means whatever their building has.</summary>
    public string Package { get; set; } = "";
    /// <summary>The package itself, looked up by name before a fight.</summary>
    [JsonIgnore] public Package? Pack { get; set; }
    /// <summary>The package as it was when the plan was saved. A plan learned from a general names packages that nobody else has.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Kept
    {
        get => Package == "" ? null : Pack?.ToJson();
        set { if (value != null) try { Pack = Macrocraft.Sim.Package.FromJson(value); } catch (JsonException) { /* the name is still there */ } }
    }
    public Doctrine Doctrine { get; set; }
    public bool On { get; set; } = true;
    public PlanLine() { }
    public PlanLine(PlanAct a, params PlanWhen[] when) { Do = a; When = when.ToList(); }
    public PlanLine Clone() { var l = (PlanLine)MemberwiseClone(); l.When = When.Select(w => w.Clone()).ToList(); return l; }
}

/// <summary>How a line stands right now, for the list on screen.</summary>
public enum LineState { Off, NotYet, Done, Saving, Busy, NoBuilding, Full, Active, Waiting, /* nowhere to put it */ NoPlace, /* nobody to send */ NoWorker }

/// <summary>What the base does without being told. Read from the top twice a second; the first line that is due gets the money, and holds on to it until it has enough.</summary>
public sealed class BuildPlan
{
    public string Name { get; set; } = "New plan"; public string Note { get; set; } = "";
    public List<PlanLine> Lines { get; set; } = new();
    public BuildPlan Clone() => new() { Name = Name, Note = Note, Lines = Lines.Select(l => l.Clone()).ToList() };
    static readonly JsonSerializerOptions Opt = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public string ToJson() => JsonSerializer.Serialize(this, Opt);
    public static BuildPlan FromJson(string s) => JsonSerializer.Deserialize<BuildPlan>(s, Opt) ?? new();
    /// <summary>Finds each line's package by name.</summary>
    public BuildPlan With(IEnumerable<Package> known)
    {
        // Copies, because editing a package later must not change a fight that is already going on, or its replay.
        var all = known.ToList(); var own = new Dictionary<string, Package?>(); foreach (var l in Lines) if (l.Package != "") { if (!own.TryGetValue(l.Package, out var p)) own[l.Package] = p = all.Find(x => x.Name == l.Package)?.Clone(); l.Pack = p ?? l.Pack; }
        return this;
    }

    /// <summary>The simplest plan: train these, each once there is enough money.</summary>
    public static BuildPlan From(IEnumerable<StandingOrder> orders) => new() { Name = "Standing orders", Lines = orders.Select(o => { var l = new PlanLine(PlanAct.Train) { Make = o.Make, UpTo = o.UpTo, On = o.On }; l.When.Add(new(PlanCond.Minerals, o.AtMinerals)); if (o.After > 0) l.When.Add(new(PlanCond.After, o.After)); return l; }).ToList() };
}

/// <summary>Words and limits for each piece of a plan.</summary>
public static class PlanText
{
    /// <summary>{v} number, {time} seconds shown as a clock, {t} a kind, {ts} its plural, {d} a doctrine, {w} a place, {s} a squad number, {p} a package, {n} how many at most.</summary>
    public sealed record Info(string Text, string Help, float Min = 0, float Max = 0, float Step = 1, float Default = 0);

    public static readonly Dictionary<PlanCond, Info> Conds = new()
    {
        [PlanCond.Minerals] = new("we have {v} minerals", "Leaves the money for the lines below until then.", 25, 1000, 25, 200),
        [PlanCond.After] = new("{time} has passed", "Later in the game.", 0, 900, 15, 120),
        [PlanCond.Before] = new("less than {time} has passed", "Only early on.", 15, 900, 15, 120),
        [PlanCond.Have] = new("we have {v} or more {ts}", "Counts the ones that are finished.", 1, 60, 1, 6),
        [PlanCond.HaveFewer] = new("we have fewer than {v} {ts}", "Counts the ones that are finished.", 1, 60, 1, 6),
        [PlanCond.Seen] = new("we have seen {v} or more enemy {ts}", "You have to have looked. Scouting pays.", 1, 40, 1, 1),
        [PlanCond.UnderAttack] = new("our base is under attack", "Enemy soldiers in sight of our buildings.", 0, 0),
        [PlanCond.Mobbed] = new("their workers attack us", "Enemy workers who came to fight, and not one who only looks around.", 0, 0),
        [PlanCond.Quiet] = new("our base is not under attack", "No enemy soldiers in sight of our buildings.", 0, 0),
        [PlanCond.Waiting] = new("{v} or more of the squad are waiting at home", "", 1, 60, 1, 8),
        [PlanCond.FewLeft] = new("fewer than {v} of the squad are left out there", "", 1, 60, 1, 4),
        [PlanCond.Stronger] = new("our army is {v} times what we have seen of theirs", "Goes by the last minute, so somebody has to have looked.", 0.5f, 4, 0.1f, 1.5f),
        [PlanCond.Outnumbered] = new("they look {v} times as strong as us, or more", "Goes by the last minute, so somebody has to have looked.", 0.5f, 4, 0.1f, 1),
        [PlanCond.BeatenOff] = new("we have just beaten off an attack", "For half a minute after the last enemy soldier near our buildings is gone.", 0, 0),
        [PlanCond.Crowded] = new("there is room for fewer than {v} more people", "Each depot feeds only so many.", 1, 20, 1, 4),
        [PlanCond.Dry] = new("less than {v}% of the minerals by our depots are left", "Time to move on.", 5, 95, 5, 30),
    };
    public static readonly Dictionary<PlanAct, Info> Acts = new()
    {
        [PlanAct.Train] = new("train {t} until we have {n}", "Any building that can make one will do.", 1, 60, 1, 10),
        [PlanAct.Build] = new("build {t} {w} until we have {n}", "A worker is sent to put it up.", 1, 6, 1, 1),
        [PlanAct.Learn] = new("learn {d}", "Needs a workshop. One for the whole game.", 0, 0),
        [PlanAct.SendNew] = new("new {ts} join squad {s} with {p}", "Costs nothing. Applies as each one steps out.", 0, 0),
        [PlanAct.HideWorkers] = new("workers near the enemy run for it", "They go back to work once it is quiet.", 0, 0),
        [PlanAct.Scout] = new("send a worker to look at their base", "It goes once and comes back, if they let it. What it sees can set off other lines.", 0, 0),
        [PlanAct.March] = new("squad {s} marches on their nearest base", "", 0, 0),
        [PlanAct.Raid] = new("squad {s} goes after their workers", "", 0, 0),
        [PlanAct.BringHome] = new("squad {s} comes home to defend", "", 0, 0),
        [PlanAct.Overtime] = new("every building works overtime, once every {n} seconds", "", 10, 300, 5, 60),
        [PlanAct.Captain] = new("a captain with a flag leads squad {s} whenever it marches", "", 0, 0),
        [PlanAct.AllOut] = new("everybody marches on their nearest base, and nobody comes home", "", 0, 0),
        [PlanAct.HitBack] = new("workers fight for the base when there are enough of them", "", 0, 0),
        [PlanAct.GiveUp] = new("give up once hardly anybody is left", "", 0, 0),
    };
    public static string Name(Doctrine d) => d switch { Doctrine.LongBarrels => "Long barrels", Doctrine.HeavyPlates => "Heavy plates", _ => "Fast reload" };
    public static string Help(Doctrine d, Tuning t) => d switch { Doctrine.LongBarrels => $"Rifles reach {Num(t.LongBarrels)} farther.", Doctrine.HeavyPlates => $"Brawlers and shieldbearers have {t.HeavyPlates * 100:0}% more health.", _ => $"Lobbers reload {t.QuickLoaders * 100:0}% faster." };
    public static string Name(Place p) => p switch { Place.NearHome => "near home", Place.Front => "out in front", Place.AtMinerals => "by the minerals", _ => "at my spot" };
    public static string Clock(float s) => $"{(int)s / 60}:{(int)s % 60:00}";
    static string Num(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    public static string Kinds(UnitKind? k) => k is null ? "soldiers" : k == UnitKind.Barracks ? "barracks" : RuleText.TypeNames(k);
    public static string Kind(UnitKind? k) => k is null ? "a soldier" : RuleText.TypeName(k);
    public static string Describe(PlanWhen w) => Conds[w.Kind].Text.Replace("{v}", Num(w.Value)).Replace("{time}", Clock(w.Value)).Replace("{ts}", Kinds(w.Type));
    public static string DescribeAct(PlanLine l) => Acts[l.Do].Text.Replace("{ts}", Kinds(l.Make)).Replace("{t}", Kind(l.Make)).Replace("{n}", Num(l.UpTo)).Replace("{d}", Name(l.Doctrine).ToLowerInvariant()).Replace("{w}", Name(l.Where)).Replace("{s}", l.Squad.ToString()).Replace("{p}", l.Package == "" ? "their building's package" : l.Package);
    public static string Describe(PlanLine l) { var a = DescribeAct(l); return l.When.Count == 0 ? char.ToUpperInvariant(a[0]) + a[1..] : "When " + string.Join(" and ", l.When.Select(Describe)) + ", " + a; }
    /// <summary>The building a line cannot do without.</summary>
    static string Lacks(PlanLine l) => l.Do == PlanAct.Learn || World.Trainable.SkipWhile(k => k != UnitKind.Lobber).Contains(l.Make) ? "a workshop" : l.Do == PlanAct.Build || l.Make != UnitKind.Worker ? "a barracks" : "a depot";
    public static string Say(LineState s, PlanLine l) => s switch { LineState.Off => "off", LineState.NotYet => "not yet", LineState.Done => "done", LineState.Saving => "saving up", LineState.Busy => "building is busy", LineState.NoBuilding => "needs " + Lacks(l), LineState.Full => "needs another depot", LineState.Active => "on it", LineState.NoPlace => "no good place left", LineState.NoWorker => "no worker is free", _ => "waiting its turn" };
    /// <summary>What a plan does about somebody who trains brawlers this early, for the moment a scout reports them. Null if it does nothing about it.</summary>
    public static string? Answer(BuildPlan p)
    {
        var what = new List<string>(); foreach (var l in p.Lines) if (l.On && l.Do is PlanAct.Train or PlanAct.Build && l.When.Any(w => w.Kind == PlanCond.Seen && (w.Type ?? UnitKind.Brawler) == UnitKind.Brawler)) { string s = l.Do == PlanAct.Build ? Kind(l.Make) : Kinds(l.Make); if (!what.Contains(s)) what.Add(s); }
        if (what.Count > 0) return "Your plan answers with " + (what.Count == 1 ? what[0] : string.Join(", ", what[..^1]) + " and " + what[^1]) + ".";
        // Or it was going to have soldiers before it grows anyway.
        int First(Func<PlanLine, bool> f) { int i = p.Lines.FindIndex(l => l.On && l.When.Count == 0 && f(l)); return i < 0 ? 999 : i; }
        int grows = First(l => l.Do == PlanAct.Build && l.Make == UnitKind.Depot); if (First(l => l.Do == PlanAct.Train && l.Make.IsSoldier()) >= grows) return null;
        return First(l => l.Do == PlanAct.Build && l.Make == UnitKind.Tower) < grows ? "Your plan has a tower and soldiers coming." : "Your plan has soldiers coming.";
    }
    /// <summary>What a player does by hand. Only an enemy's plan has these lines.</summary>
    public static bool IsArmyOrder(PlanAct a) => a >= PlanAct.March;
}
