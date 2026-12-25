using Macrocraft.Sim;
namespace Macrocraft.Game;

// How far the player has come in the campaign, and which fights are waiting.
public sealed partial class Profile
{
    /// <summary>Fights that have been started and not won yet: how often, and what the player's packages were the last time.</summary>
    public Dictionary<string, Unwon> Unwon { get; set; } = new();
    static readonly string[] Ids = Campaign.All.Select(s => s.Id).ToArray();
    public static Progress Road => new(Ids, I.Won, I.Unwon, I.UnlockAll);
    static int Place(Scenario s) => Array.IndexOf(Ids, s.Id);
    /// <summary>Lost often enough, and the player has gone on to a later one.</summary>
    public static bool Left(Scenario s) => Place(s) is var i and >= 0 && Road.Left(i);
    static Unwon Of(Scenario s) { if (!I.Unwon.TryGetValue(s.Id, out var u)) I.Unwon[s.Id] = u = new(); return u; }

    /// <summary>A fight that counts was fought to the end.</summary>
    public static void Count(BattleScreen b, bool won)
    {
        if (Place(b.Sc) < 0) return;
        if (won) { I.Unwon.Remove(b.Sc.Id); foreach (var u in I.Unwon.Values) u.WonSince++; return; }
        if (I.Won.Contains(b.Sc.Id)) return; var it = Of(b.Sc); it.Tries++; it.Lost++; it.WonSince = 0; it.Packages = Mine.Select(ShareText.Write).ToList();
    }
    /// <summary>A fight was left or started over before its end. That is a try as well, but no loss.</summary>
    static void GaveUp(BattleScreen b) { if (b.Started && !b.Over && b.TookOverAt == null && b.World.Tick > 0 && Place(b.Sc) >= 0 && !I.Won.Contains(b.Sc.Id)) Of(b.Sc).Tries++; }
    /// <summary>The player goes into a fight. Any before it that has been lost often enough is left for now, and keeps its mark in the menu.</summary>
    public static void Went(Scenario s)
    {
        var road = Road; bool any = false; for (int i = 0; i < Place(s); i++) if (!road.Won(i) && road.Lost(i) >= Progress.Enough && I.Unwon[Ids[i]] is { Left: false } u) u.Left = any = true; if (any) Save();
    }

    /// <summary>Where Enter leads after a win, and whether that was the last of its list.</summary>
    public static (Scenario? Next, bool Last) Onward(Scenario won, IReadOnlyList<Scenario> all, int at) =>
        Place(won) < 0 ? at + 1 < all.Count ? (all[at + 1], false) : (null, true) : Road.After(at) is { } to ? (all[to], false) : (null, true);
    /// <summary>The same as a few words for the button.</summary>
    public static string OnwardSays(Scenario won, Scenario next) => Place(next) is var to && to >= 0 && to != Place(won) + 1 ? $"On to {next.Title}" : "Next fight";
    /// <summary>What opens a fight that is still locked: for the button, and as a sentence.</summary>
    public static string WinFirst(int i) => i == Ids.Length - 1 ? "Win the other eleven first" : $"Win “{Campaign.All[i - 1].Title}” first";
    public static string OpensWhen(int i) => i == Ids.Length - 1 ? "Opens when you have won the other eleven." : $"Opens when you win “{Campaign.All[i - 1].Title}”.";

    /// <summary>How often a fight was lost, and what that has opened. Nothing if it was only once or twice.</summary>
    public static string? LostOften(Scenario s)
    {
        int i = Place(s); var road = Road; if (i < 0 || road.Won(i) || road.Lost(i) < Progress.Enough) return null;
        string more = road.Left(i) ? Progress.Changed(RulesSince(s)) : i + 1 < Ids.Length && road.Open(i + 1) && !road.Won(i + 1) ? $"{Campaign.All[i + 1].Title} is open too." : ""; return $"Lost {road.Lost(i)} times. {more}".TrimEnd();
    }
    /// <summary>Rules the player has changed in their own packages since this fight was last lost.</summary>
    public static int RulesSince(Scenario s) => I.Unwon.TryGetValue(s.Id, out var u) ? Progress.RulesChanged(u.Packages, Mine, PackagePicker.Shipped().Concat(PackagePicker.Enemies().Select(e => e.P))) : 0;
}
