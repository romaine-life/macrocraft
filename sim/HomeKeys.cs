using System.Collections.Concurrent;
using System.Text.RegularExpressions;
namespace Macrocraft.Sim;

/// <summary>
/// Which of the four package keys a package belongs on. A key means the same thing in every fight, so that fingers can learn it: the first gives ground,
/// the second stands, the third goes round the enemy, and the fourth is the fight's own and holds what it lends. This is the only place that decides about keys.
/// </summary>
public static class HomeKeys
{
    public const int Back = 0, Stand = 1, Round = 2, Lent = 3, Count = 4;
    /// <summary>What the first three keys hold until the player puts something else there.</summary>
    public static readonly string[] First = ["Kite", "Press", "Encircle"];
    /// <summary>What each key is for. Fits after "This key is for".</summary>
    public static readonly string[] For = ["packages that give ground", "packages that stand and fight", "packages that go round the enemy", "what a fight lends you"];

    // Picking a target, moving and shooting. A package with nothing else in it is one of the three ways to fight.
    static readonly HashSet<Act> Plain = [Act.AimNearest, Act.AimWeakest, Act.AimWithSquad, Act.Shoot, Act.Chase, Act.BackAway, Act.Surround, Act.Spread, Act.Regroup];
    static readonly HashSet<Cond> Common = [Cond.Always, Cond.WeaponReady, Cond.Reloading, Cond.MovedSinceShot, Cond.EnemyWithin, Cond.NoEnemyWithin, Cond.TargetWithin, Cond.TargetBeyond];

    /// <summary>
    /// The key of one of the game's packages, read from its rules. A plain way to fight has a key of its own. Anything with more to it is what a fight lends:
    /// a reflex, a spot to keep to, one kind of unit to look for, shells, hooks, something kept up for seconds, or standing in front when left alone.
    /// </summary>
    public static int Of(Package p) => p.Reflexes.Any(r => r.On) || p.LeftAlone.Any(r => r.On && r.Do == Act.HoldStill)
        || p.Attack.Any(r => r.On && (!Plain.Contains(r.Do) || r.Type != null || r.For > 0 || r.When.Any(c => c.Type != null || !Common.Contains(c.Kind)))) ? Lent : Way(p);

    /// <summary>How a squad moves under a package when it is told to attack.</summary>
    public static int Way(Package p)
    {
        var does = p.Attack.Where(r => r.On).ToList(); bool Any(Act a) => does.Exists(r => r.Do == a); if (Any(Act.Surround) || Any(Act.Flank)) return Round;
        // A short step back that goes with a step forward is only a way of never standing still between shots.
        float back = does.Where(r => r.Do == Act.BackAway).Select(r => r.Value).DefaultIfEmpty().Max(); return back > 2 || back > 0 && !Any(Act.Chase) ? Back : Stand;
    }

    /// <summary>Which package a player's own one began as, from its note, or null.</summary>
    public static string? MadeFrom(Package p) => p.Note.StartsWith("Made from ") && p.Note.EndsWith('.') ? p.Note[10..^1] : null;
    /// <summary>The key a package goes to when nobody says which. A copy goes where the original belongs, and one the player built from nothing goes by how it moves.</summary>
    public static int Home(Package p, IEnumerable<Package> shipped) { string name = MadeFrom(p) ?? p.Name; return shipped.FirstOrDefault(x => x.Name == name) is { } from ? Of(from) : Way(p); }

    /// <summary>The keys in a fight that hands out everything: each package on its own key, and the other keys dark. If two want one key, the later one goes to the fourth.</summary>
    public static Dealt HandedOut(IReadOnlyList<Package> given)
    {
        var keys = new Package?[Count]; var left = new List<Package>(); foreach (var p in given) if (keys[Of(p)] == null) keys[Of(p)] = p; else left.Add(p);
        if (keys[Lent] == null && left.Count > 0) { keys[Lent] = left[0]; left.RemoveAt(0); } return new(keys, left, given.ToList());
    }

    /// <summary>Makes sure that packages which are about to be used are on keys: each on its own key, or else the fourth, or else any key that holds none of them. What finds no key shares the fourth.</summary>
    public static Dealt Seat(Dealt d, IEnumerable<Package> wanted, Func<Package, int> home)
    {
        var keys = d.Keys.ToArray(); var spare = d.Spare.ToList(); var all = wanted.DistinctBy(p => p.Name).ToList(); bool Free(int k) => keys[k] is not { } on || all.TrueForAll(p => p.Name != on.Name);
        foreach (var p in all)
        {
            if (keys.Any(x => x?.Name == p.Name)) continue; int k = new[] { home(p), Lent, Back, Stand, Round }.Where(Free).DefaultIfEmpty(-1).First(); spare.RemoveAll(x => x.Name == p.Name);
            if (k < 0) spare.Insert(0, p); else { if (k == Lent && keys[k] is { } out_) spare.Add(out_); keys[k] = p; }
        }
        return new(keys, spare, all.Concat(d.InOrder).DistinctBy(p => p.Name).ToList());
    }

    /// <summary>Every skirmish counts as one fight.</summary>
    public static string Place(Scenario s) => s.FullBase ? "skirmish" : s.Id;

    // ---- keys in texts

    /// <summary>The keys of a fight for somebody who has changed nothing.</summary>
    public static Dealt OutOfTheBox(Scenario s) { var all = s.Given.Concat(Packages.Starter()).ToList(); return new FourKeys().On(s, n => all.Find(p => p.Name == n)); }
    /// <summary>The name of a package key as it comes out of the box.</summary>
    public static string Cap(int key) => KeyMap.Actions.First(a => a.Id == "package" + (key + 1)).Default;
    static readonly Regex Named = new(@"\{([^{}]+)\}", RegexOptions.Compiled);
    /// <summary>
    /// "Press {Kite}" becomes "Press Q": a text says which package it means, and the key is looked up. A name that is on no key in that fight stays as it is, and a test finds it.
    /// Keys the player has moved are put in later, by <see cref="KeyMap.InWords"/>.
    /// </summary>
    public static string Spell(string text, Scenario s) => !text.Contains('{') ? text : Named.Replace(text, m => Array.FindIndex(OutOfTheBox(s).Keys, p => p?.Name == m.Groups[1].Value) is var k and >= 0 ? Cap(k) : m.Value);
    public static List<Scenario> Spell(List<Scenario> all) { foreach (var s in all) (s.Brief, s.Hint, s.Lesson) = (Kept(s.Brief, s), Kept(s.Hint, s), Kept(s.Lesson, s)); return all; }

    /// <summary>What was written, by what it says out of the box, so that a text can be looked up again with the player's own keys.</summary>
    static readonly ConcurrentDictionary<string, string> _written = new();
    static string Kept(string text, Scenario s) { string said = Spell(text, s); if (said != text) _written[said] = text; return said; }
    /// <summary>
    /// The same text for somebody who has put other things on their keys. It names the key that holds the package now, or the player's own version of it. One that shares the fourth key takes a second press,
    /// and for one that is nowhere the text asks for a key.
    /// </summary>
    public static string Spell(string text, Dealt now) => !_written.TryGetValue(text, out var was) ? text : Named.Replace(was, m =>
    {
        string name = m.Groups[1].Value; bool It(Package? p) => p != null && (p.Name == name || MadeFrom(p) == name); int k = Array.FindIndex(now.Keys, p => p?.Name == name); if (k < 0) k = Array.FindIndex(now.Keys, It); if (k >= 0) return Cap(k);
        string said = !now.Spare.Exists(It) ? $"the key you give {name}" : was[..m.Index].TrimEnd().EndsWith(" on") ? $"the second press of {Cap(Lent)}" : $"{Cap(Lent)} twice"; return m.Index == 0 || was[..m.Index].TrimEnd() is [.., '.' or '!' or '?'] ? char.ToUpperInvariant(said[0]) + said[1..] : said;
    });
}

/// <summary>What the player can give in a fight.</summary>
/// <param name="Keys">What is on the four keys.</param>
/// <param name="Spare">What the fight lends that has no key of its own. It shares the fourth: another press gives it.</param>
/// <param name="InOrder">All of it, with what the fight is about first.</param>
public sealed record Dealt(Package?[] Keys, List<Package> Spare, List<Package> InOrder);

/// <summary>
/// The player's own four keys, the same in every fight that lets them bring packages. The first three hold what the player put there, for good.
/// The fourth holds what a fight lends, and what the player keeps there only where a fight lends nothing.
/// </summary>
public sealed class FourKeys
{
    /// <summary>Names of the packages the player put on the four keys. Null is a key they never touched, and an empty name is one they emptied.</summary>
    public List<string?> Names { get; set; } = new();
    /// <summary>What the player put on the fourth key in one fight, in place of what it lends.</summary>
    public Dictionary<string, string> There { get; set; } = new();
    /// <summary>The player's own version of packages that fights lend, by the name of the original.</summary>
    public Dictionary<string, string> Own { get; set; } = new();

    /// <summary>The player has put something on this key, and it still exists.</summary>
    bool Chosen(int k, Func<string, Package?> find) => k < Names.Count && Names[k] is { } n && (n == "" || find(n) != null);
    string Name(int k, Func<string, Package?> find) => Chosen(k, find) ? Names[k]! : k < HomeKeys.First.Length ? HomeKeys.First[k] : "";
    void Set(int k, string name) { while (Names.Count < HomeKeys.Count) Names.Add(null); Names[k] = name; }

    /// <summary>The keys before the fourth, and what the fight lends that is on none of them.</summary>
    (Package?[] Keys, List<Package> Lent, List<Package?> InOrder) Base(Scenario s, Func<string, Package?> find)
    {
        var keys = new Package?[HomeKeys.Count]; for (int k = 0; k < HomeKeys.First.Length; k++) keys[k] = find(Name(k, find)); var lent = new List<Package>(); var order = new List<Func<Package?>>();
        foreach (var g in s.Given)
        {
            if (Array.IndexOf(HomeKeys.First, g.Name) is var at and >= 0) { order.Add(() => keys[at]); continue; }
            // A plain way to fight that this fight brings takes the place of the game's own on that key, unless the fight brings that one too. What the player put there stays.
            var p = Own.TryGetValue(g.Name, out var mine) ? find(mine) ?? g : g; int home = HomeKeys.Of(g); order.Add(() => p); if (keys.Any(x => x?.Name == p.Name)) continue;
            if (home < HomeKeys.First.Length && !Chosen(home, find) && keys[home]?.Name == HomeKeys.First[home] && !s.Given.Exists(x => x.Name == HomeKeys.First[home])) keys[home] = p; else lent.Add(p);
        }
        return (keys, lent, order.Select(o => o()).ToList());
    }

    /// <param name="find">Finds a package by its name, the player's own first.</param>
    public Dealt On(Scenario s, Func<string, Package?> find)
    {
        if (!s.CanEdit) return s.KeysInOrder ? new(Enumerable.Range(0, HomeKeys.Count).Select(i => s.Given.ElementAtOrDefault(i)).ToArray(), s.Given.Skip(HomeKeys.Count).ToList(), s.Given.ToList()) : HomeKeys.HandedOut(s.Given); var (keys, lent, order) = Base(s, find);
        keys[HomeKeys.Lent] = There.TryGetValue(HomeKeys.Place(s), out var put) && (put == "" || find(put) != null) ? find(put) : lent.FirstOrDefault() ?? find(Name(HomeKeys.Lent, find));
        lent.RemoveAll(p => p.Name == keys[HomeKeys.Lent]?.Name); return new(keys, lent, order.Concat(keys).Concat(lent).OfType<Package>().DistinctBy(p => p.Name).ToList());
    }

    /// <summary>Whether the fourth key is taken by something the fight lends, unless the player says otherwise.</summary>
    public bool Lends(Scenario s, Func<string, Package?> find) => s.CanEdit && Base(s, find).Lent.Count > 0;

    /// <summary>The player puts a package on a key. On the first three it stays there in every fight. The fourth belongs to the fight, so there it stays for that fight, or wherever nothing is lent if that fight lends nothing.</summary>
    public void Put(Scenario s, int key, Package? p, Func<string, Package?> find)
    {
        string name = p?.Name ?? "", place = HomeKeys.Place(s); if (key != HomeKeys.Lent) { Set(key, name); return; } There.Remove(place);
        // Their own version of what is lent here is their version from now on, wherever it is lent. Putting the original back undoes that.
        if (p != null && s.Given.Find(g => !HomeKeys.First.Contains(g.Name) && (g.Name == name || g.Name == HomeKeys.MadeFrom(p))) is { } from) { if (from.Name == name) Own.Remove(name); else Own[from.Name] = name; }
        if ((On(s, find).Keys[HomeKeys.Lent]?.Name ?? "") == name) return; if (Lends(s, find)) There[place] = name; else Set(key, name);
    }

    /// <summary>Changing one of the game's packages made a copy of the player's own. It takes the place of the original in every fight.</summary>
    public void Replace(string old, string now, Func<string, Package?> find)
    {
        for (int k = 0; k < HomeKeys.Count; k++) if (Name(k, find) == old) Set(k, now); foreach (var (place, n) in There.ToList()) if (n == old) There[place] = now;
        if (!HomeKeys.First.Contains(old) && !(Own.TryGetValue(old, out var mine) && find(mine) != null)) Own[old] = now;
    }
    public void Renamed(string old, string now)
    {
        for (int k = 0; k < Names.Count; k++) if (Names[k] == old) Names[k] = now; foreach (var all in new[] { There, Own }) foreach (var (key, n) in all.ToList()) if (n == old) all[key] = now;
    }

    /// <summary>The player's version of one of the game's packages: what they keep on its key, if that still does what the key is for, or else the copy they made of it.</summary>
    public Package Yours(Package p, Func<string, Package?> find, Func<Package, int> home) =>
        Array.IndexOf(HomeKeys.First, p.Name) is var k and >= 0 ? find(Name(k, find)) is { } on && home(on) == k ? on : p : Own.TryGetValue(p.Name, out var mine) ? find(mine) ?? p : p;

    /// <summary>
    /// The keys of somebody whose save still has four for every fight. What the fights handed out is left behind, and what the player wrote is kept, each on the key it belongs on.
    /// Where two of them want the same key, the one from the latest fight gets it.
    /// </summary>
    public static FourKeys Carry(IReadOnlyDictionary<string, string[]> old, IEnumerable<Scenario> fights, IReadOnlyCollection<Package> mine, IReadOnlyCollection<Package> shipped)
    {
        var four = new FourKeys(); var all = mine.Concat(shipped).ToList(); Package? Find(string n) => all.Find(p => p.Name == n);
        foreach (var s in fights) if (s.CanEdit && old.GetValueOrDefault(s.Id) is { } names)
            foreach (string n in names.OfType<string>().Distinct())
            {
                if (s.Given.Exists(g => g.Name == n) || Find(n) is not { } p) continue; int k = HomeKeys.Home(p, shipped); if (k == HomeKeys.Lent) four.Put(s, k, p, Find); else if (mine.Any(m => m.Name == n)) four.Put(s, k, p, Find);
            }
        return four;
    }
}
