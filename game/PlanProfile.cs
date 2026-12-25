using Godot; using Macrocraft.Sim; using System.Text.Json;
namespace Macrocraft.Game;

// The player's build plans, and which plan is on which key.
public sealed partial class Profile
{
    /// <summary>The player's own plans, what is on the three plan keys and which one runs, per kind of fight.</summary>
    public List<string> PlanJson { get; set; } = new(); public Dictionary<string, string[]> PlanKeys { get; set; } = new(); public Dictionary<string, int> PlanRunning { get; set; } = new();
    /// <summary>Enemy plans from games played to the end, which can then be read.</summary>
    public HashSet<string> PlansSeen { get; set; } = new();
    /// <summary>What was chosen last time on the skirmish screen.</summary>
    public string SkirmishLevel { get; set; } = ""; public string SkirmishOpening { get; set; } = "";

    public static List<BuildPlan> Plans = new(); static List<string> _unreadPlans = new(); public static readonly List<BuildPlan> ShippedPlans = Skirmish.ForPlayer();
    static void LoadPlans()
    {
        // A plan that cannot be read is kept in the save as it is, never thrown away.
        Plans = new(); _unreadPlans = new(); foreach (string s in I.PlanJson.OfType<string>()) try { Plans.Add(BuildPlan.FromJson(s)); } catch (JsonException) { _unreadPlans.Add(s); }
        RenameLevels();
        if (_unreadPlans.Count > 0) GD.PushWarning($"{_unreadPlans.Count} saved build plans could not be read. They are kept in the save.");
    }
    /// <summary>Progress from before the middle kind of enemy got its present name, and the name the game itself gave to a copy of one of his plans.</summary>
    static void RenameLevels()
    {
        HashSet<string> Set(HashSet<string> s) => s.Select(Skirmish.Renamed).ToHashSet(); Dictionary<string, T> Map<T>(Dictionary<string, T> d) { var n = new Dictionary<string, T>(); foreach (var (k, v) in d) n[Skirmish.Renamed(k)] = v; return n; }
        I.SkirmishLevel = Skirmish.Renamed(I.SkirmishLevel); I.PlansSeen = Set(I.PlansSeen); I.Won = Set(I.Won); I.LostTo = Set(I.LostTo); I.Best = Map(I.Best); I.Slots = Map(I.Slots); I.Began = Map(I.Began); I.WavesSeen = Map(I.WavesSeen); I.Told = Map(I.Told);
        foreach (var p in Plans)
        {
            const string from = "Made from ", my = "My captain's "; if (p.Note.StartsWith(from)) p.Note = from + Skirmish.Renamed(p.Note[from.Length..]); if (!p.Name.StartsWith(my)) continue;
            string old = p.Name, now = "My sergeant's " + old[my.Length..]; p.Name = now; foreach (var keys in I.PlanKeys.Values) for (int i = 0; i < keys.Length; i++) if (keys[i] == old) keys[i] = now;
        }
    }
    static void SavePlans() => I.PlanJson = Plans.Select(p => p.ToJson()).Concat(_unreadPlans).ToList();

    // Every skirmish shares one set of keys.
    static string PlanPlace(Scenario s) => s.FullBase ? "skirmish" : s.Id;
    public static BuildPlan?[] PlansFor(Scenario s)
    {
        var all = Plans.Concat(ShippedPlans).ToList(); var names = I.PlanKeys.GetValueOrDefault(PlanPlace(s)) ?? (s.FullBase ? ["Steady", "Greedy", "Rush"] : ["Barracks only", "", ""]); return Enumerable.Range(0, 3).Select(i => all.Find(p => p.Name == names.ElementAtOrDefault(i))).ToArray();
    }
    public static void SetPlanKey(Scenario s, int i, BuildPlan p) { var now = PlansFor(s).Select(x => x?.Name ?? "").ToArray(); now[i] = p.Name; I.PlanKeys[PlanPlace(s)] = now; Save(); }
    /// <summary>Which key's plan runs, or -1 for none. A whole game starts with one running; other fights leave it to the player.</summary>
    public static int PlanOn(Scenario s) => I.PlanRunning.TryGetValue(PlanPlace(s), out int n) && n < 3 ? n : s.FullBase ? 0 : -1;
    public static void SetPlanOn(Scenario s, int i) { I.PlanRunning[PlanPlace(s)] = i; Save(); }
    public static void PlanRenamed(string old, string now) { foreach (var keys in I.PlanKeys.Values) for (int i = 0; i < keys.Length; i++) if (keys[i] == old) keys[i] = now; Save(); }
    /// <summary>Plans of skirmish enemies that have been played to the end.</summary>
    public static List<BuildPlan> EnemyPlans() => Enum.GetValues<Level>().SelectMany(l => Enum.GetValues<Opening>().Select(o => Skirmish.Enemy(l, o))).Where(p => I.PlansSeen.Contains(p.Name)).ToList();
}
