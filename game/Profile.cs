using System.Text.Json; using System.Text.Json.Serialization; using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>What is kept between runs: progress, the player's packages and what is on their keys, tuning and settings.</summary>
public sealed partial class Profile
{
    public HashSet<string> Won { get; set; } = new(); public HashSet<string> LostTo { get; set; } = new();
    public Dictionary<string, float> Best { get; set; } = new();
    public List<string> PackageJson { get; set; } = new();
    /// <summary>Names of the packages on the four keys of a matchup of the player's own. Every fight used to have four here; now see KeysProfile.cs.</summary>
    public Dictionary<string, string[]> Slots { get; set; } = new();
    /// <summary>What each squad took into the last try, per fight, and how many of its waves have ever been seen.</summary>
    public Dictionary<string, Dictionary<int, OnKey?[]>> Began { get; set; } = new(); public Dictionary<string, int> WavesSeen { get; set; } = new();
    /// <summary>The squads the player had made in the last try, per fight. Nothing for a fight played with the squads it gives.</summary>
    public Dictionary<string, Numbered> Squads { get; set; } = new();
    /// <summary>What the last try of each fight said to do next, if it was lost. Empty if it had nothing to say, and gone once the fight is won.</summary>
    public Dictionary<string, string> Told { get; set; } = new();
    /// <summary>Lab progress: drills whose goal was met, the best result out of 100 for each, the player's package each was left with, and the last matchup set up.</summary>
    public HashSet<string> DrillsDone { get; set; } = new(); public Dictionary<string, int> DrillBest { get; set; } = new(); /* The fewest rules a dependable package for it had. */ public Dictionary<string, int> DrillRules { get; set; } = new(); public Dictionary<string, string> DrillPackage { get; set; } = new(); public string Matchup { get; set; } = "";
    /// <summary>Packages the player has looked at in a list, by name, and whether the first drills show everything the lab has.</summary>
    public HashSet<string> PackagesSeen { get; set; } = new(); public bool LabMore { get; set; }
    public string TuningJson { get; set; } = "{}"; public float Volume { get; set; } = .7f; public float MusicVolume { get; set; } = .5f; public bool EdgeScroll { get; set; } = true; public bool UnlockAll { get; set; } public bool FullScreen { get; set; }
    /// <summary>Quicker keys the player has been told about or already uses.</summary>
    public HashSet<string> KeysKnown { get; set; } = new();
    /// <summary>Keys the player has changed.</summary>
    public Dictionary<string, string> Keys { get; set; } = new();

    /// <summary>The match against a rival that is still going, matches won and lost against each, and how the last one went.</summary>
    public string Rival { get; set; } = ""; public Dictionary<string, string> RivalPast { get; set; } = new(); public Dictionary<string, int> RivalWins { get; set; } = new(); public Dictionary<string, int> RivalLosses { get; set; } = new();

    /// <summary>What a newer version of the game keeps in the save. This one does nothing with it but carry it along.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Newer { get; set; }

    public static Profile I = new(); public static Tuning Tuning = new(); public static List<Package> Mine = new();
    /// <summary>Scripted runs use their own save so they never touch the player's.</summary>
    public static string Path = "user://save.json"; public static string File => ProjectSettings.GlobalizePath(Path);
    /// <summary>A scripted run has thrown its save away and is closing. Whatever is still open must not write it again.</summary>
    public static bool Gone;

    /// <summary>What the game found when it opened the save.</summary>
    public static Save<Profile> Found = new(I, Opened.New); /// <summary>False when the save could not be opened, or when another copy of the game has it open. Then nothing is written, so that it stays as it was.</summary>
    public static bool Kept => Found.How is not (Opened.Locked or Opened.Busy);
    /// <summary>Why nothing can be saved right now, or null when all is well.</summary>
    public static string? Unsaved; static string _written = "";

    public static void Load()
    {
        Found = SaveFile.Open<Profile>(File); if (Found.How != Opened.New) I = Found.It; _written = "";
        Tuning = new(); try { Tuning.LoadJson(I.TuningJson); } catch (JsonException e) { GD.PushWarning("The saved tuning could not be read: " + e.Message); }
        (Mine, _unread) = Package.ReadAll(I.PackageJson.OfType<string>()); _were.Clear(); _once.Clear(); MakerScreen.Forget(); Follow(); LoadPlans(); if (I.Four == null) CarryKeys(); if (_unread.Count > 0) GD.PushWarning($"{_unread.Count} saved packages could not be read. They are kept in the save."); Sfx.Volume = I.Volume; Music.Volume = I.MusicVolume;
        Game.Keys.Map.Changed = I.Keys.Where(k => KeyMap.Actions.Any(a => a.Id == k.Key) && KeyMap.Fits(k.Key, k.Value)).ToDictionary();
        // One that was not whole is put right at once: the copy is already made, and the next start should find a good one.
        if (Found.How == Opened.Fine) _written = Text(); else if (Found.How is Opened.Partly or Opened.Older or Opened.Damaged) { GD.PushWarning($"The save could not be read ({Found.How}). It is kept as {Found.Copy}."); Save(); }
        if (Found.Trouble is { } why) { _written = ""; Failed(why); }
    }
    /// <summary>Each of the player's packages as it was when everything was last kept, so that a change can be told, whichever page made it. And everything they have been since the game was started.</summary>
    static readonly Dictionary<Package, string> _were = new(ReferenceEqualityComparer.Instance); static readonly Dictionary<string, Package> _once = new();
    /// <summary>The player's own fights and their matchup hold copies of packages, and those that were just like a package go on being like it.</summary>
    static void Follow()
    {
        foreach (var p in Mine) { string now = ShareText.Write(p); if (_were.TryGetValue(p, out var was) && was != now) { MakerScreen.Follow(was, p); if (Macrocraft.Sim.Matchup.FromJson(I.Matchup) is var m && m.Follow(was, p)) I.Matchup = m.ToJson(); } _were[p] = now; _once[now] = p; }
    }
    static string Text() { SavePlans(); I.TuningJson = Tuning.ToJson(); I.PackageJson = Mine.Select(p => p.ToJson()).Concat(_unread).ToList(); I.Volume = Sfx.Volume; I.MusicVolume = Music.Volume; I.Keys = Game.Keys.Map.Changed; return JsonSerializer.Serialize(I); }
    public static void Save()
    {
        Follow(); if (Gone || !Kept) return; string text = Text(); if (text == _written) { Unsaved = null; return; } // With nothing new there is nothing to write.
        if (SaveFile.Write(File, text) is { } why) Failed(why); else { _written = text; Unsaved = null; }
    }
    static void Failed(string why) { if (Unsaved == null) GD.PushWarning("Could not save. " + why); Unsaved = why; SaveCards.Watch(); }
    /// <summary>Packages in the save that this version cannot read. They are written back as they were.</summary>
    static List<string> _unread = new();

    /// <summary>What can be on a key in a fight: the packages it gives you, or once editing is unlocked your own and everything else the picker offers.</summary>
    public static List<Package> Available(Scenario s) => s.CanEdit ? Mine.Concat(s.Given).Concat(Shelf.Everything()).DistinctBy(p => p.Name).ToList() : s.Given.ToList();
    /// <summary>Fights, matchups and replays hold copies of packages. A copy that is just like a package of the player's own is that package, so whoever changes it changes the real one.</summary>
    public static Package Live(Package p) => Mine.Find(m => m.Name == p.Name) is { } own && ShareText.Same(own, p) ? own : p;
    /// <summary>What has become of a copy: the player's own package as it is now, if it was just like the copy at any time since the game was started. Null if it never was.</summary>
    public static Package? Now(Package p) => Mine.Contains(p) ? p : Live(p) is var own && own != p ? own : _once.TryGetValue(ShareText.Write(p), out var once) && Mine.Contains(once) ? once : null;

    /// <summary>What the player has been handed so far. Lists show this. A fight that is to be tried by hand first keeps its package until then.</summary>
    public static Shelf Shelf => new(s => MenuScreen.Open(Campaign.All.TakeWhile(x => x != s).Count()) && !ByHand(s), Knows, I.Won, I.DrillsDone, I.PackagesSeen, I.UnlockAll);
    /// <summary>The packages that the game's own plans hand out. Whoever changes a plan may choose from these too.</summary>
    public static IEnumerable<Package> InPlans() => ShippedPlans.Concat(Plans).SelectMany(p => p.Lines).Select(l => l.Package).Where(n => n != "").Distinct().Select(n => PackagePicker.Shipped().Find(p => p.Name == n)).OfType<Package>();
    /// <summary>The player has looked at a package, so it is not new any more.</summary>
    public static void Seen(Package p) => I.PackagesSeen.Add(p.Name);

    public static bool ByHand(Scenario s) => s.HandsFirst && !I.LostTo.Contains(s.Id) && !I.Won.Contains(s.Id);

    /// <summary>Keeps a renamed package on the keys it was on, with the squads of a match, and in the build plans that name it.</summary>
    public static void Renamed(string old, string now) { Hand.Renamed(old, now); foreach (var l in Plans.SelectMany(p => p.Lines)) if (l.Package == old) l.Package = now; foreach (var keys in I.Slots.Values) for (int i = 0; i < keys.Length; i++) if (keys[i] == old) keys[i] = now; foreach (var (d, p) in I.DrillPackage.ToList()) if (p == old) I.DrillPackage[d] = now; RivalScreen.Replaced(old, now); AlongRenamed(old, now); Save(); }
    /// <summary>What to try next in this fight, word for word as the result card said it, or nothing if the last try was not lost.</summary>
    public static string Advice(Scenario s) => I.Told.TryGetValue(s.Id, out var said) ? said : I.LostTo.Contains(s.Id) && !I.Won.Contains(s.Id) ? s.Lesson : "";
    /// <summary>Won, and not lost again since.</summary>
    public static bool Beaten(Scenario s) => I.Won.Contains(s.Id) && !I.Told.ContainsKey(s.Id);
    /// <summary>Whether what happens in this fight says anything about the next try. Playing on from the middle of a replay is practice.</summary>
    public static bool Counts(BattleScreen b) => b.Remembers && b.TookOverAt == null;
    /// <summary>Called when a fight ends, and again when the reason for it has been found.</summary>
    public static void Ended(BattleScreen b)
    {
        if (!Counts(b)) return; LateAdvice.Forget(b.Sc); if (b.World.Winner != 0) { Lost(b.Sc, b.Advice); return; }
        I.Told.Remove(b.Sc.Id); if (b is EndlessBattle) I.WavesSeen.Remove(b.Sc.Id); Save(); // The next round of an endless run is another fight under the same name.
    }
    public static void Lost(Scenario s, string? advice) { I.Told[s.Id] = advice ?? ""; Save(); }
    /// <summary>Another fight takes over this name, so nothing that was kept is about it.</summary>
    public static void Forget(string id) { I.Began.Remove(id); I.Along.Remove(id); I.Squads.Remove(id); I.Told.Remove(id); I.WavesSeen.Remove(id); }
    /// <summary>Who starts a try with which package: what they took into the last one, as it is on the keys now.</summary>
    public static List<(Package P, int[] Units)> StartWith(Scenario s, World w, Package?[] keys) => I.Began.TryGetValue(s.Id, out var had) ? LastTry.Deal(w, had, keys) : new();
    /// <summary>Called when a fight is left, however it is left, so any way back in starts from the same setup.</summary>
    public static void Remember(BattleScreen b)
    {
        if (!b.Remembers || b.Rec == null) return; GaveUp(b); var squads = b.Numbers.Kept(b.World, b.Groups); if (squads != null) I.Squads[b.Sc.Id] = squads; else I.Squads.Remove(b.Sc.Id);
        var had = LastTry.Of(b.Rec, b.PlaceOf, b.Numbers.NumberOf(squads)); if (had.Values.Any(q => q.Any(x => x != null))) I.Began[b.Sc.Id] = had; else I.Began.Remove(b.Sc.Id); LeaveBehind(b.Sc.Id);
        if (b.Waves.Any && !(b is EndlessBattle && b.World.Winner == 0)) I.WavesSeen[b.Sc.Id] = b.Waves.Seen; Save();
    }
    /// <summary>A fight's enemy packages can be read once it has been played to the end.</summary>
    public static bool Knows(Scenario s) => (GuideFight.Is(s) || s.Id == FightMaker.Id) ? !s.Squads.Any(q => q is { Team: 1, Package: { } p } && MakerScreen.Secret(p)) : I.LostTo.Contains(s.Id) || I.Won.Contains(s.Id);
}
