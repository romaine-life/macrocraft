using System.Security.Cryptography; using System.Text; using System.Text.Json; using System.Text.Json.Serialization;
namespace Macrocraft.Sim;

/// <summary>
/// What is remembered about "Every fight": how each package did the last time, how it did before its latest change, and the package that has won the most.
/// Part of the save, so what a change today does to a fight from last week still shows.
/// </summary>
public sealed class DareBook
{
    /// <summary>How one package did, fight by fight. The wins are kept start by start, see <see cref="EveryFight.Text"/>.</summary>
    public sealed class Page { public string Rules { get; set; } = ""; public Dictionary<string, string> Now { get; set; } = new(); public Dictionary<string, string>? Was { get; set; } public string From { get; set; } = ""; public int No { get; set; } }
    /// <summary>The package that won the most fights, as it was then, and the fights there were to win.</summary>
    public sealed class Record { public string Name { get; set; } = ""; public string Json { get; set; } = ""; public int Won { get; set; } public List<string> Fights { get; set; } = new(); }

    /// <summary>The game these results come from. Under any other they say nothing.</summary>
    public string Game { get; set; } = "";
    public Dictionary<string, Page> Pages { get; set; } = new(); public Record? Best { get; set; }
    /// <summary>Everything tried since the game started, by its rules, so that taking a change back shows the old numbers at once.</summary>
    readonly Dictionary<string, Dictionary<string, string>> _tried = new(); const int Most = 40;

    /// <summary>Called before anything is looked up. After an update, or with other numbers in the tuning panel, old results are thrown away, and the best has to prove itself again.</summary>
    public void Open(string game) { if (Game == game) return; Game = game; Pages.Clear(); _tried.Clear(); Best?.Fights.Clear(); }

    /// <summary>A short mark for what a package's rules say, whatever it is called.</summary>
    public static string Mark(Package p) { var c = p.Clone(); c.Name = c.Note = ""; return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(c.ToJson())))[..16]; }
    Page? Same(string rules) => Pages.Values.FirstOrDefault(x => x.Rules == rules);
    static Dictionary<string, UInt128> Read(Dictionary<string, string> from) { var d = new Dictionary<string, UInt128>(); foreach (var (id, s) in from) if (EveryFight.Read(s, out var wins)) d[id] = wins; return d; }

    /// <summary>What is already known about exactly these rules, under any name.</summary>
    public Dictionary<string, UInt128> Known(Package p) { string rules = Mark(p); return Same(rules) is { } x ? Read(x.Now) : _tried.TryGetValue(rules, out var old) ? Read(old) : new(); }

    /// <summary>How the package did before its latest change, and what it was called then. A fresh copy is compared with the package it was made from.</summary>
    public (Dictionary<string, UInt128> Wins, string Name)? Before(Package p)
    {
        string rules = Mark(p); const string made = "Made from "; Page? had = Pages.GetValueOrDefault(p.Name) ?? Same(rules);
        if (had != null) return had.Rules != rules ? (Read(had.Now), p.Name) : had.Was != null ? (Read(had.Was), had.From) : null;
        string from = p.Note.StartsWith(made) ? p.Note[made.Length..].TrimEnd('.') : ""; return Pages.TryGetValue(from, out var old) && old.Rules != rules ? (Read(old.Now), from) : null;
    }

    /// <summary>Writes down a finished list, for the rules it was played with.</summary>
    public void Note(EveryFight list)
    {
        var p = list.Package; var was = Before(p); var now = list.Rows.Where(r => r.Done).ToDictionary(r => r.Fight.Id, r => EveryFight.Text(r.Wins)); string rules = Mark(p);
        // Fights that were not on the list this time keep what is known about them.
        if (Same(rules) is { } same) foreach (var (id, s) in same.Now) now.TryAdd(id, s); _tried[rules] = now;
        Pages[p.Name] = new() { Rules = rules, Now = now, Was = was?.Wins.ToDictionary(x => x.Key, x => EveryFight.Text(x.Value)), From = was?.Name ?? "", No = Pages.Values.Select(x => x.No).DefaultIfEmpty(0).Max() + 1 };
        while (Pages.Count > Most) Pages.Remove(Pages.MinBy(x => x.Value.No).Key);
    }

    static List<string> Counted(EveryFight list) => list.Rows.Where(r => !r.Yours).Select(r => r.Fight.Id).Order().ToList();
    /// <summary>Whether the best was set on other fights than these, so that it has to be played again before anything is compared with it.</summary>
    public bool Stale(EveryFight list) => Best != null && !Best.Fights.SequenceEqual(Counted(list));
    /// <summary>The best package, played again on the fights there are now.</summary>
    public void Renew(EveryFight again) { if (Best != null) (Best.Won, Best.Fights) = (again.Won, Counted(again)); }
    /// <summary>Compares a finished list with the best so far. Only more fights are better: a tie leaves the old one standing. A package without a rule is none at all.</summary>
    public bool Beats(EveryFight list) { var p = list.Package; if (Best != null && list.Won <= Best.Won || Mark(p) == Mark(new())) return false; bool first = Best == null; Best = new() { Name = p.Name, Json = p.ToJson(), Won = list.Won, Fights = Counted(list) }; return !first; }
    /// <summary>The best package as it was when it set the record, or nothing if this version can't read it.</summary>
    [JsonIgnore] public Package? Winner { get { if (Best == null) return null; try { return Package.FromJson(Best.Json); } catch (JsonException) { return null; } } }
}
