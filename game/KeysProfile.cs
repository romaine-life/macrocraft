using Macrocraft.Sim;
namespace Macrocraft.Game;

// The player's four package keys, the same in every fight. Which package belongs on which key is decided in sim/HomeKeys.cs.
public sealed partial class Profile
{
    /// <summary>The four keys. Nothing here means a save from when every fight had four of its own.</summary>
    public FourKeys? Four { get; set; }
    static FourKeys Hand => I.Four ??= new();
    /// <summary>Stands for no fight in particular, for the packages page when it is opened from a menu.</summary>
    public static readonly Scenario Anywhere = new() { CanEdit = true };
    static Func<string, Package?> Known(Scenario s) { var have = Available(s); return n => have.Find(p => p.Name == n); }
    static int Home(Package p) => HomeKeys.Home(p, PackagePicker.Shipped());
    /// <summary>A matchup set up in the lab has keys of its own. The word alone would mean the save's own matchup here.</summary>
    const string OwnMatchup = Macrocraft.Sim.Matchup.Id;

    /// <summary>What the player can give in a fight: the four keys, and what the fight lends besides.</summary>
    public static Dealt Keyed(Scenario s)
    {
        if (ByHand(s)) return new(new Package?[HomeKeys.Count], new(), new()); var find = Known(s); var d = Hand.On(s, find);
        // A matchup of the player's own has the packages of its squads on the keys, and changes nothing anywhere else.
        if (s.Id == OwnMatchup) return I.Slots.TryGetValue(s.Id, out var names) ? new(Enumerable.Range(0, HomeKeys.Count).Select(i => find(names.ElementAtOrDefault(i) ?? "")).ToArray(), names.Skip(HomeKeys.Count).Select(find).OfType<Package>().ToList(), names.Select(find).OfType<Package>().DistinctBy(p => p.Name).ToList()) : d;
        // In a menu a key stays empty until the campaign has handed over what belongs on it. A package learned from an enemy can be put there too.
        if (ReferenceEquals(s, Anywhere)) { var shelf = Shelf; var have = shelf.Game().Concat(shelf.Foes()).Select(x => x.P.Name).ToHashSet(); return d with { Keys = d.Keys.Select(p => p != null && (have.Contains(p.Name) || Mine.Contains(p)) ? p : null).ToArray() }; }
        return s.Id == RivalScreen.Place ? HomeKeys.Seat(d, RivalScreen.Starting(), Home) : WithAlong(s, d, find);
    }
    public static Package?[] SlotsFor(Scenario s) => Keyed(s).Keys;
    public static void SetSlot(Scenario s, int i, Package? p)
    {
        if (s.Id == OwnMatchup) { var now = Keyed(s).Keys.Select(x => x?.Name ?? "").ToArray(); now[i] = p?.Name ?? ""; I.Slots[s.Id] = now; Save(); return; }
        // In a match, whoever was to start with what was on this key starts with what is there now. Otherwise their package would be put back at once.
        if (s.Id == RivalScreen.Place && Keyed(s).Keys[i] is { } was) RivalScreen.Replaced(was.Name, p?.Name ?? ""); Hand.Put(s, i, p, Known(s)); Save();
    }

    /// <summary>Puts the packages of the player's own matchup on its keys, each where it belongs.</summary>
    public static void Seat(Scenario s, IEnumerable<Package> used) { var own = HomeKeys.Seat(Hand.On(s, Known(s)), used, Home); I.Slots[s.Id] = own.Keys.Select(p => p?.Name ?? "").Concat(own.Spare.Select(p => p.Name)).ToArray(); Save(); }

    /// <summary>A fight's own text, naming the keys that really hold its packages. Where the player has other letters on them, <see cref="KeyMap.InWords"/> puts those in afterwards.</summary>
    public static string Spelled(Scenario s, string text) => HomeKeys.Spell(text, ByHand(s) ? Hand.On(s, Known(s)) : Keyed(s));

    /// <summary>All fights the player draws go by one name, so what they put on the fourth key in the last one is forgotten.</summary>
    public static void FreshKeys(Scenario s) { Hand.There.Remove(HomeKeys.Place(s)); I.Slots.Remove(s.Id); }
    /// <summary>The key that a package handed out by a fight is on, or -1 if it shares the fourth one. The player's own version of it counts.</summary>
    public static int KeyOf(Scenario s, Package given)
    {
        // A page may ask for every unit in every picture, so the answer is kept until something changes.
        string now = $"{HomeKeys.Place(s)}|{s.CanEdit}|{string.Join('|', s.Given.Select(g => g.Name))}|{string.Join('|', Hand.Names)}|{Hand.There.GetValueOrDefault(HomeKeys.Place(s))}|{string.Join('|', Hand.Own.Values)}"; if (_keyOf.For != now) _keyOf = (now, new());
        if (_keyOf.Of.TryGetValue(given.Name, out int known)) return known; var keys = Keyed(s).Keys; string mine = s.CanEdit ? Yours(given, s).Name : given.Name; return _keyOf.Of[given.Name] = Array.FindIndex(keys, p => p != null && (p.Name == given.Name || p.Name == mine));
    }
    static (string For, Dictionary<string, int> Of) _keyOf = ("", new());

    /// <summary>The player's version of one of the game's packages.</summary>
    public static Package Yours(Package p, Scenario s) => Hand.Yours(p, Known(s), Home);
    /// <summary>What soldiers start with that are trained by hand: the player's version of the package that suits their kind. What is on a key is the very package that the key gives.</summary>
    public static Dictionary<UnitKind, Package> Suited(Scenario s, List<Package> onKeys) => Enum.GetValues<UnitKind>().Where(k => k.IsSoldier()).Select(k => (Kind: k, Was: Packages.Usual(k, false))).Select(x => (x.Kind, x.Was, Now: Yours(x.Was, s))).Where(x => x.Now.Name != x.Was.Name)
        .ToDictionary(x => x.Kind, x => onKeys.Find(p => p.Name == x.Now.Name) ?? x.Now.Clone());
    /// <summary>A plan ready to run: where it names one of the game's packages, new units get the player's version of it.</summary>
    public static BuildPlan Ready(BuildPlan plan, Scenario s)
    {
        var c = plan.Clone(); var have = Available(s); foreach (var l in c.Lines) if (l.Package != "" && have.Find(p => p.Name == l.Package) is { } p) l.Package = Yours(p, s).Name; return c.With(have);
    }

    /// <summary>Changing one of the game's packages has just made a copy of the player's own. From now on the copy is what they use, wherever they used the original.</summary>
    public static void Replaced(Package old, Package now)
    {
        Hand.Replace(old.Name, now.Name, Known(Anywhere)); if (I.Slots.TryGetValue(OwnMatchup, out var own)) for (int i = 0; i < own.Length; i++) if (own[i] == old.Name) own[i] = now.Name;
        foreach (var l in Plans.SelectMany(p => p.Lines)) if (l.Package == old.Name) l.Package = now.Name; RivalScreen.Replaced(old.Name, now.Name); AlongRenamed(old.Name, now.Name);
    }
    /// <summary>"It's on Q from now on, wherever you can bring your own." Nothing if it is on no key.</summary>
    public static string Seated(Package p)
    {
        int k = Array.FindIndex(SlotsFor(Anywhere), x => x?.Name == p.Name); if (k >= 0) return $" It's on {Cap(k)} from now on, wherever {(k == HomeKeys.Lent ? "a fight lends you nothing" : "you can bring your own")}.";
        if (!Hand.Own.ContainsValue(p.Name)) return ""; bool Is(Package? x) => x?.Name == p.Name; string shared = $" It's on {Cap(HomeKeys.Lent)}, second press";
        // Where a fight lends two packages they share a key, so in one fight it can be the first press and in another the second.
        if (Main.I.Current is BattleScreen b) { var d = Keyed(b.Sc); if (d.Spare.Exists(Is)) return shared + "."; if (Array.FindIndex(d.Keys, Is) is var at and >= 0) return $" It's on {Cap(at)}."; }
        string from = HomeKeys.MadeFrom(p) ?? p.Name, there = $"wherever a fight lends you {from}."; var lends = Campaign.All.Concat(Challenges.All).Where(s => s.CanEdit && s.Given.Exists(g => g.Name == from)).Select(Keyed).ToList(); bool second = lends.Exists(d => d.Spare.Exists(Is)), first = lends.Exists(d => d.Keys.Any(Is));
        return second && !first ? $"{shared}, {there}" : $" It's on {Cap(lends.Select(d => Array.FindIndex(d.Keys, Is)).FirstOrDefault(k => k >= 0, Home(p)))} from now on, {there}{(second ? $" If {Cap(HomeKeys.Lent)} has two packages, press it again." : "")}";
    }
    /// <summary>How long a package stays on a key once it is put there.</summary>
    public static string Stays(Scenario s, int key) => s.Id == OwnMatchup ? "Only for this matchup." : key != HomeKeys.Lent ? "It stays there until you change it, in every fight where you can bring your own." : Hand.Lends(s, Known(s)) ? "Only in this fight. This key belongs to the fight." : "It stays there in every fight that lends you nothing.";
    /// <summary>Said once, before the first fight that lets the player bring packages: what the four keys are from then on.</summary>
    public static string? NewKeys(Scenario s) => s.Id == Campaign.All.FirstOrDefault(x => x.CanEdit)?.Id && !I.Won.Contains(s.Id) && !I.LostTo.Contains(s.Id)
        ? $"From now on these four keys are yours in every fight: {Cap(0)} gives ground, {Cap(1)} stands, {Cap(2)} goes round them, and {Cap(3)} is what the fight lends you." : null;
    /// <summary>For scripted runs: what is on the keys in one fight, and in all of them.</summary>
    public static string KeyLine(Scenario s) => Keyed(s) is var d ? $"{s.Id}: {string.Join(", ", d.Keys.Select((p, i) => $"{Cap(i)} {p?.Name ?? "-"}"))}{(d.Spare.Count == 0 ? "" : " spare " + string.Join(", ", d.Spare.Select(p => p.Name)))}{(s.Suited is { Count: > 0 } n ? " new ones " + string.Join(", ", n.Select(x => $"{x.Key} {x.Value.Name}")) : "")}" : "";
    public static string KeyTable() => string.Join("\n", Campaign.All.Concat(Challenges.All).Append(EndlessRounds.Make(1, Tuning)).Append(Skirmish.Make(Level.Sergeant, Opening.Steady)).Append(Anywhere).Select(s => "keys: " + KeyLine(s)));
    static string Cap(int key) => Game.Keys.Map.Cap("package" + (key + 1));

    /// <summary>A save from when every fight had keys of its own. What the player wrote themselves is kept.</summary>
    static void CarryKeys()
    {
        var shipped = PackagePicker.Shipped(); I.Four = FourKeys.Carry(I.Slots, [.. Campaign.All, .. Challenges.All, .. Enum.GetValues<Level>().Select(l => Skirmish.Make(l, Opening.Rush)), EndlessRounds.Make(1, Tuning)], Mine, shipped);
        // What a squad took into its last try is found again by name, or else by its key, and that key was one of the old ones.
        foreach (var units in I.Began.Values.SelectMany(squads => squads.Values)) for (int i = 0; i < units.Length; i++) if (units[i] is { } had) units[i] = had with { Key = Mine.Concat(shipped).FirstOrDefault(p => p.Name == had.Name) is { } p ? Home(p) : -1 };
        // So was the one that the first two fights told them to press.
        foreach (var s in Campaign.All) if (s.HandsFirst && I.Told.TryGetValue(s.Id, out var said) && said.Contains("Press ")) I.Told[s.Id] = s.Lesson;
    }
}
