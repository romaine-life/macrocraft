using System.Text.Json; using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>What is kept between runs: progress, the player's packages, hotkey slots, tuning and settings.</summary>
public sealed partial class Profile
{
    public HashSet<string> Won { get; set; } = new(); public HashSet<string> LostTo { get; set; } = new();
    public Dictionary<string, float> Best { get; set; } = new();
    public List<string> PackageJson { get; set; } = new();
    /// <summary>Names of the packages on the four keys, per fight.</summary>
    public Dictionary<string, string[]> Slots { get; set; } = new();
    /// <summary>What each squad took into the last try, per fight, and how many of its waves have ever been seen.</summary>
    public Dictionary<string, Dictionary<int, OnKey?[]>> Began { get; set; } = new(); public Dictionary<string, int> WavesSeen { get; set; } = new();
    /// <summary>What the last lost try of each fight said to do next. Empty if it had nothing to say.</summary>
    public Dictionary<string, string> Told { get; set; } = new();
    /// <summary>Lab progress: drills whose goal was met, the best result out of 100 for each, the player's package each was left with, and the last matchup set up.</summary>
    public HashSet<string> DrillsDone { get; set; } = new(); public Dictionary<string, int> DrillBest { get; set; } = new(); /* The fewest rules a dependable package for it had. */ public Dictionary<string, int> DrillRules { get; set; } = new(); public Dictionary<string, string> DrillPackage { get; set; } = new(); public string Matchup { get; set; } = "";
    public string TuningJson { get; set; } = "{}"; public float Volume { get; set; } = .7f; public float MusicVolume { get; set; } = .5f; public bool EdgeScroll { get; set; } = true; public bool UnlockAll { get; set; } public bool FullScreen { get; set; }
    /// <summary>Quicker keys the player has been told about or already uses.</summary>
    public HashSet<string> KeysKnown { get; set; } = new();
    /// <summary>Keys the player has changed.</summary>
    public Dictionary<string, string> Keys { get; set; } = new();

    /// <summary>The match against a rival that is still going, matches won and lost against each, and how the last one went.</summary>
    public string Rival { get; set; } = ""; public Dictionary<string, string> RivalPast { get; set; } = new(); public Dictionary<string, int> RivalWins { get; set; } = new(); public Dictionary<string, int> RivalLosses { get; set; } = new();

    public static Profile I = new(); public static Tuning Tuning = new(); public static List<Package> Mine = new();
    /// <summary>Scripted runs use their own save so they never touch the player's.</summary>
    public static string Path = "user://save.json";
    /// <summary>A scripted run has thrown its save away and is closing. Whatever is still open must not write it again.</summary>
    public static bool Gone;

    public static void Load()
    {
        try { if (FileAccess.FileExists(Path)) I = JsonSerializer.Deserialize<Profile>(FileAccess.GetFileAsString(Path)) ?? new(); }
        catch (JsonException e) { GD.PushWarning("The save could not be read, keeping a copy: " + e.Message); DirAccess.CopyAbsolute(Path, Path + ".bad"); I = new(); }
        Tuning = new(); try { Tuning.LoadJson(I.TuningJson); } catch (JsonException e) { GD.PushWarning("The saved tuning could not be read: " + e.Message); }
        (Mine, _unread) = Package.ReadAll(I.PackageJson); LoadPlans(); if (_unread.Count > 0) GD.PushWarning($"{_unread.Count} saved packages could not be read. They are kept in the save."); Sfx.Volume = I.Volume; Music.Volume = I.MusicVolume;
        Game.Keys.Map.Changed = I.Keys.Where(k => KeyMap.Actions.Any(a => a.Id == k.Key && !a.Fixed)).ToDictionary();
    }
    public static void Save()
    {
        if (Gone) return; SavePlans(); I.TuningJson = Tuning.ToJson(); I.PackageJson = Mine.Select(p => p.ToJson()).Concat(_unread).ToList(); I.Volume = Sfx.Volume; I.MusicVolume = Music.Volume; I.Keys = Game.Keys.Map.Changed;
        // Written beside the old save, then put in its place, so a crash or a full disk halfway never costs the player anything.
        string fresh = Path + ".new"; using (var f = FileAccess.Open(fresh, FileAccess.ModeFlags.Write)) { if (f == null) { GD.PushWarning("Could not save."); return; } f.StoreString(JsonSerializer.Serialize(I)); f.Flush(); if (f.GetError() != Error.Ok) { GD.PushWarning("Could not save: " + f.GetError()); return; } }
        if (DirAccess.RenameAbsolute(fresh, Path) is not Error.Ok and var bad) GD.PushWarning("Could not save: " + bad);
    }
    /// <summary>Packages in the save that this version cannot read. They are written back as they were.</summary>
    static List<string> _unread = new();

    /// <summary>What can be on a key in a fight: the packages it gives you, or once editing is unlocked your own and everything else the picker offers.</summary>
    public static List<Package> Available(Scenario s) => s.CanEdit ? Mine.Concat(s.Given).Concat(PackagePicker.Shipped()).Concat(PackagePicker.Enemies().Select(e => e.P)).DistinctBy(p => p.Name).ToList() : s.Given.ToList();

    public static bool ByHand(Scenario s) => s.HandsFirst && !I.LostTo.Contains(s.Id) && !I.Won.Contains(s.Id);

    public static Package?[] SlotsFor(Scenario s)
    {
        if (ByHand(s)) return new Package?[4];
        var have = Available(s); var r = new Package?[4];
        if (s.CanEdit && I.Slots.TryGetValue(s.Id, out var names)) for (int i = 0; i < 4; i++) r[i] = have.Find(p => p.Name == names[i]);
        else for (int i = 0; i < 4 && i < s.Given.Count; i++) r[i] = have.Find(p => p.Name == s.Given[i].Name) ?? s.Given[i];
        return r;
    }
    public static void SetSlot(Scenario s, int i, Package? p) { var cur = SlotsFor(s); cur[i] = p; I.Slots[s.Id] = cur.Select(x => x?.Name ?? "").ToArray(); Save(); }
    /// <summary>Keeps a renamed package on the keys it was on.</summary>
    public static void Renamed(string old, string now) { foreach (var keys in I.Slots.Values) for (int i = 0; i < keys.Length; i++) if (keys[i] == old) keys[i] = now; foreach (var (d, p) in I.DrillPackage.ToList()) if (p == old) I.DrillPackage[d] = now; Save(); }
    /// <summary>What to try next in this fight, word for word as the result card said it, or nothing if it has not been lost.</summary>
    public static string Advice(Scenario s) => I.Told.TryGetValue(s.Id, out var said) ? said : I.LostTo.Contains(s.Id) ? s.Lesson : "";
    /// <summary>Who starts a try with which package: what they took into the last one, as it is on the keys now.</summary>
    public static List<(Package P, int[] Units)> StartWith(Scenario s, World w, Package?[] keys) => I.Began.TryGetValue(s.Id, out var had) ? LastTry.Deal(w, had, keys) : new();
    /// <summary>Called when a fight is left, however it is left, so any way back in starts from the same setup.</summary>
    public static void Remember(BattleScreen b)
    {
        if (!b.Remembers || b.Rec == null) return; var had = LastTry.Of(b.Rec, b.SlotOf); if (had.Values.Any(q => q.Any(x => x != null))) I.Began[b.Sc.Id] = had; else I.Began.Remove(b.Sc.Id);
        if (b.Waves.Any) I.WavesSeen[b.Sc.Id] = b.Waves.Seen; if (b.Over && b.World.Winner != 0 && b.TookOverAt == null) I.Told[b.Sc.Id] = (b.Handed ? b.Sc.Lesson : b.Story?.Advice) ?? ""; Save();
    }
    /// <summary>A fight's enemy packages can be read once it has been played to the end.</summary>
    public static bool Knows(Scenario s) => I.LostTo.Contains(s.Id) || I.Won.Contains(s.Id);
}
