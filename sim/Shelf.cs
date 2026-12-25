namespace Macrocraft.Sim;

/// <summary>
/// Which packages the player has been handed so far. Every fight reached adds what it hands out, every beaten enemy adds its own,
/// and every solved drill adds its answer and, where it has one, a reward. With everything unlocked all of them are there, except for the
/// answers of drills that nobody has solved yet: those come after the question.
/// </summary>
public sealed class Shelf(Func<Scenario, bool> open, Func<Scenario, bool> met, IReadOnlySet<string> won, IReadOnlySet<string> solved, IReadOnlySet<string> seen, bool all)
{
    /// <summary>A package, where it came from, and whether the player has not looked at it yet.</summary>
    public readonly record struct Item(Package P, string From, bool New)
    {
        /// <summary>What it does and where it came from, for a list.</summary>
        public string Says => From == "" ? P.Note : $"{P.Note} From {From}.";
    }

    static IEnumerable<Scenario> Fights => Campaign.All.Concat(Challenges.All);
    /// <summary>A fight of the campaign hands its packages out once it can be played, a harder one once it has been.</summary>
    bool Handed(Scenario s) => all || (Campaign.All.Contains(s) ? open(s) : met(s));

    /// <summary>What the game has handed over: what is new first, and the rest in the order it came.</summary>
    public List<Item> Game()
    {
        // What was on the keys of a fight is no news to somebody who has fought it.
        var used = Fights.Where(met).SelectMany(s => s.Given).Select(p => p.Name).ToHashSet(); var l = new List<(Package, string, bool)>();
        foreach (var s in Fights.Where(Handed)) foreach (var p in s.Given) l.Add((p, "", !all && !used.Contains(p.Name)));
        foreach (var d in Drills.All) { bool done = solved.Contains(d.Id); string from = $"the drill \"{d.Title}\""; if (done) l.Add((d.Answer, from, true)); if (Drills.Rewards.TryGetValue(d.Id, out var more) && (done || all)) l.Add((more, done ? from : "", done)); }
        // Fights change what they hand out. What nobody gives any more is there from the start, so nothing is ever out of reach.
        var given = Fights.SelectMany(s => s.Given).Concat(Drills.Rewards.Values).Select(p => p.Name).ToHashSet(); foreach (var p in Shipped()) if (all || !given.Contains(p.Name)) l.Add((p, "", false)); return Sorted(l);
    }
    /// <summary>Whether a list offers a package of this name.</summary>
    public bool Has(Package p) => Game().Concat(Foes()).Any(x => x.P.Name == p.Name);
    /// <summary>The packages of enemies the player has beaten.</summary>
    public List<Item> Foes() => Sorted(Fights.Where(s => all || won.Contains(s.Id)).SelectMany(s => s.Squads.Where(q => q.Team == 1 && q.Package != null).Select(q => (q.Package!, s.Title, won.Contains(s.Id)))));
    List<Item> Sorted(IEnumerable<(Package P, string From, bool Earned)> l) => l.DistinctBy(x => x.P.Name).Select(x => new Item(x.P, x.From, x.Earned && !seen.Contains(x.P.Name))).OrderByDescending(x => x.New).ToList();

    /// <summary>Every package that comes with the game for the player to use, apart from the answers of the drills.</summary>
    public static List<Package> Shipped() => Packages.Starter().Concat(Campaign.All.SelectMany(s => s.Given)).DistinctBy(p => p.Name).ToList();
    /// <summary>Everything a list may offer sooner or later, whatever the player has been handed so far. A key and a plan only know a package by its name, so whatever can be put there has to be found by it, in every fight.</summary>
    public static List<Package> Everything() => ToHand().Concat(Fights.SelectMany(s => s.Squads.Where(q => q.Team == 1).Select(q => q.Package)).OfType<Package>()).DistinctBy(p => p.Name).ToList();
    static IEnumerable<Package> ToHand() => Shipped().Concat(Challenges.All.SelectMany(s => s.Given)).Concat(Drills.All.Select(d => d.Answer)).Concat(Drills.Rewards.Values).DistinctBy(p => p.Name);
    /// <summary>How many of the packages that come with the game are still to be found.</summary>
    public int ToFind() { var have = Game().Select(x => x.P.Name).ToHashSet(); return ToHand().Count(p => !have.Contains(p.Name)); }
    /// <summary>A quiet line for the end of a list, or nothing once there is no more to find.</summary>
    public string MoreToFind() => ToFind() is > 0 and var n ? $"{n} more to find. Fights hand them out, and so does every drill you solve." : "";
}

public static partial class Drills
{
    /// <summary>Packages that no fight needs. Each comes with the drill about its idea, next to that drill's own answer.</summary>
    public static readonly IReadOnlyDictionary<string, Package> Rewards = new Dictionary<string, Package>
    {
        ["decoy"] = Packages.Bodyguard(), ["focus"] = Packages.ShareThemOut(), ["fight-or-run"] = Packages.CatchBreath(), ["wait-for-the-rest"] = Packages.SecondWave(),
        ["lead-them-on"] = Packages.NotFooled(), ["stand-for-a-hound"] = Packages.StandGuard(), ["lights-out"] = Packages.Blackout(),
    };
}
