namespace Macrocraft.Sim;

/// <summary>A package by its name and the key it was on, so it can be found again after the player has edited it or changed the keys.</summary>
public sealed record OnKey(int Key, string Name);

/// <summary>
/// What each squad took into a fight, so the next try can start from it. That means what it was running when it first met the enemy:
/// changing your mind on the way there counts, and switching in the thick of it does not, because the next try begins at the beginning.
/// </summary>
public static class LastTry
{
    /// <param name="keyOf">Which key a package is on, or -1.</param>
    /// <returns>By squad, what each of its units had, in the order they were made. Null is no package.</returns>
    public static Dictionary<int, OnKey?[]> Of(Recording rec, Func<Package, int> keyOf)
    {
        var frames = rec.Frames; var all = new Dictionary<int, OnKey?[]>(); if (frames.Count == 0) return all;
        var squadOf = new Dictionary<int, int>(); var squads = frames[0].Units.Where(u => u.Team == 0).GroupBy(u => u.Tag).ToDictionary(g => g.Key, g => g.Select(u => u.Id).Order().ToArray()); foreach (var (tag, ids) in squads) foreach (int id in ids) squadOf[id] = tag;
        var met = new Dictionary<int, int>();
        for (int i = 0; i < frames.Count && met.Count < squads.Count; i++)
            foreach (var e in frames[i].Events) if (e.Kind is EvKind.Hit or EvKind.Blocked) { if (squadOf.TryGetValue(e.Unit, out int a)) met.TryAdd(a, i); if (squadOf.TryGetValue(e.Other, out int b)) met.TryAdd(b, i); }
        foreach (var (tag, ids) in squads)
        {
            // A squad caught before it had been given anything counts from when it got its first package.
            int at = met.GetValueOrDefault(tag, frames.Count - 1); while (at < frames.Count - 1 && !Any(at)) at++;
            var had = frames[at].Units.Where(u => u.Tag == tag && u.Team == 0).ToDictionary(u => u.Id, u => u.Package); var most = Most(had.Values.Where(p => p != null).Select(p => Name(p!)));
            all[tag] = ids.Select(id => had.TryGetValue(id, out var p) ? p == null ? null : Name(p) : most).ToArray();
            bool Any(int f) { foreach (var u in frames[f].Units) if (u.Package != null && squadOf.TryGetValue(u.Id, out int t) && t == tag) return true; return false; }
        }
        return all; OnKey Name(Package p) => new(keyOf(p), p.Name);
    }

    static OnKey? Most(IEnumerable<OnKey?> all) => all.GroupBy(x => x).MaxBy(g => g.Count())?.Key;

    /// <summary>The same package if it is still on a key, and otherwise whatever has taken its place there: usually the player's own edited copy.</summary>
    public static Package? Find(OnKey? had, Package?[] keys) => had == null ? null : keys.FirstOrDefault(p => p?.Name == had.Name) ?? (had.Key >= 0 && had.Key < keys.Length ? keys[had.Key] : null);

    /// <summary>Who starts a fresh fight with which package. If a squad has changed size since, everyone in it gets what most had.</summary>
    public static List<(Package P, int[] Units)> Deal(World w, IReadOnlyDictionary<int, OnKey?[]> had, Package?[] keys)
    {
        var by = new Dictionary<Package, List<int>>(ReferenceEqualityComparer.Instance as IEqualityComparer<Package>);
        foreach (var g in w.Units.Where(u => u.Team == 0).GroupBy(u => u.Tag))
        {
            if (!had.TryGetValue(g.Key, out var was)) continue; var ids = g.Select(u => u.Id).Order().ToList(); var most = Most(was);
            for (int i = 0; i < ids.Count; i++) if (Find(was.Length == ids.Count ? was[i] : most, keys) is { } p) { if (!by.TryGetValue(p, out var l)) by[p] = l = new(); l.Add(ids[i]); }
        }
        return by.Select(x => (x.Key, x.Value.ToArray())).ToList();
    }
}
