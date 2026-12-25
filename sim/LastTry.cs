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
    /// <param name="number">The number the player gave a unit, if any. Squads they split off meet the enemy at a moment of their own.</param>
    /// <returns>By squad, what each of its units had, in the order they were made. Null is no package.</returns>
    public static Dictionary<int, OnKey?[]> Of(Recording rec, Func<Package, int> keyOf, IReadOnlyDictionary<int, int>? number = null)
    {
        var frames = rec.Frames; if (frames.Count == 0) return new(); var start = frames[0].Units.Where(u => u.Team == 0).OrderBy(u => u.Id).ToList();
        var squads = start.GroupBy(u => (u.Tag, Own: number?.GetValueOrDefault(u.Id) ?? 0)).Select(g => g.Select(u => u.Id).ToHashSet()).ToList(); var squadOf = new Dictionary<int, int>(); for (int i = 0; i < squads.Count; i++) foreach (int id in squads[i]) squadOf[id] = i;
        var met = new Dictionary<int, int>(); var took = new Dictionary<int, OnKey?>();
        for (int i = 0; i < frames.Count && met.Count < squads.Count; i++)
            foreach (var e in frames[i].Events) if (e.Kind is EvKind.Hit or EvKind.Blocked) { if (squadOf.TryGetValue(e.Unit, out int a)) met.TryAdd(a, i); if (squadOf.TryGetValue(e.Other, out int b)) met.TryAdd(b, i); }
        for (int s = 0; s < squads.Count; s++)
        {
            // A squad caught before it had been given anything counts from when it got its first package.
            var ids = squads[s]; int at = met.GetValueOrDefault(s, frames.Count - 1); while (at < frames.Count - 1 && !Any(at)) at++;
            var had = frames[at].Units.Where(u => ids.Contains(u.Id)).ToDictionary(u => u.Id, u => u.Package); var most = Most(had.Values.Where(p => p != null).Select(p => Name(p!)));
            foreach (int id in ids) took[id] = had.TryGetValue(id, out var p) ? p == null ? null : Name(p) : most;
            bool Any(int f) { foreach (var u in frames[f].Units) if (u.Package != null && ids.Contains(u.Id)) return true; return false; }
        }
        return start.GroupBy(u => u.Tag).ToDictionary(g => g.Key, g => g.Select(u => took[u.Id]).ToArray()); OnKey Name(Package p) => new(keyOf(p), p.Name);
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

/// <summary>The squads a player had made. Units go by the order they were made in, which is the same in every try.</summary>
/// <param name="Army">Who was there at the start, and in which squads. For any other army the numbers mean nothing.</param>
/// <param name="Latest">The number of the squad each unit was in, or zero if the player never gave it one. A unit in several is in the smallest of them.</param>
public sealed record Numbered(string Army, Dictionary<int, int[]> Squads, int[] Latest);

/// <summary>
/// Keeps the numbers a player gives to squads, so the next try can start with them. Like packages they count as they were when the fighting began:
/// whoever gathers the last three survivors under 1 does not want squad 1 to be those three next time. A number first used after that is kept
/// as well, because it takes nothing away from the others.
/// </summary>
public sealed class SquadNumbers
{
    readonly int[] _ids; readonly string _army; readonly Dictionary<int, List<int>> _given; (int Tick, Numbered Then)? _met;

    /// <param name="fresh">The fight before its first step.</param>
    public SquadNumbers(World fresh)
    {
        var mine = fresh.Units.Where(u => u.Team == 0).OrderBy(u => u.Id).ToList(); _ids = mine.Select(u => u.Id).ToArray(); _given = fresh.StartGroups.ToDictionary(g => g.Key, g => g.Value.ToList());
        var rows = new List<(UnitKind Kind, int Tag, int Count)>(); foreach (var u in mine) if (rows.Count > 0 && rows[^1] is var r && r.Kind == u.Kind && r.Tag == u.Tag) rows[^1] = r with { Count = r.Count + 1 }; else rows.Add((u.Kind, u.Tag, 1)); _army = string.Join(", ", rows.Select(r => $"{r.Count} {r.Kind} {r.Tag}"));
    }

    static int Code(int squad) => squad == 0 ? 10 : squad;
    /// <summary>Tells the battle who is in a squad the player made, and that nobody else is. Key 0 counts as ten, because zero means no number, and an order without one makes everybody stop.</summary>
    public static Command Order(int squad, int[] units) => new(0, OrderKind.Idle, units, Group: Code(squad));

    /// <summary>Numbers the squads for a new try: the way the player had them, or else the way the fight gives them. The orders it returns tell the battle, so that a replay knows them too.</summary>
    public List<Command> Start(Numbered? had, ControlGroups groups)
    {
        if (had?.Squads == null || had.Army != _army || had.Latest?.Length != _ids.Length || had.Squads.Count == 0 || had.Squads.Values.Any(q => q == null || q.Any(i => i < 0 || i >= _ids.Length))) { foreach (var (g, ids) in _given) groups.Set(g, ids); return new(); }
        foreach (var (g, who) in had.Squads) groups.Set(g, who.Select(i => _ids[i]));
        // The battle knows the squads it comes with, so it hears only of the others, and always of whole squads.
        return _given.Keys.Union(had.Squads.Keys).Where(g => !_given.TryGetValue(g, out var was) || !was.ToHashSet().SetEquals(groups[g])).Order().Select(g => Order(g, groups[g].Order().ToArray())).ToList();
    }

    /// <summary>To be told after every step.</summary>
    public void See(World w, ControlGroups groups) { if (_met == null && w.Events.Any(e => e.Kind is EvKind.Hit or EvKind.Blocked)) _met = (w.Tick, Now(w, groups.Keys.ToDictionary(g => g, groups.Ever))); }
    /// <summary>The player has gone back to an earlier moment and may do things differently from there. The squads have to go back with them: see <see cref="ControlGroups.Back"/>.</summary>
    public void Back(int tick) { if (_met?.Tick > tick) _met = null; }

    Numbered Now(World w, IReadOnlyDictionary<int, IReadOnlySet<int>> squads) => new(_army, squads.ToDictionary(g => g.Key, g => Enumerable.Range(0, _ids.Length).Where(i => g.Value.Contains(_ids[i])).ToArray()).Where(x => x.Value.Length > 0).ToDictionary(), _ids.Select(id => w.GetAny(id)?.Numbered ?? 0).ToArray());

    /// <summary>What to keep for the next try, or null if the squads are the ones the fight gives.</summary>
    public Numbered? Kept(World w, ControlGroups groups)
    {
        var kept = Now(w, groups.Last); // A replay may be showing the squads of an earlier moment.
        if (_met is { Then: var then })
        {
            var squads = then.Squads.ToDictionary(); var latest = then.Latest.ToArray();
            foreach (var (g, who) in kept.Squads) if (squads.TryAdd(g, who)) foreach (int i in who) if (kept.Latest[i] == Code(g)) latest[i] = Code(g);
            kept = kept with { Squads = squads, Latest = latest };
        }
        bool plain = kept.Latest.All(x => x == 0) && kept.Squads.Count == _given.Count && kept.Squads.All(q => _given.TryGetValue(q.Key, out var ids) && ids.ToHashSet().SetEquals(q.Value.Select(i => _ids[i]))); return plain ? null : kept;
    }
    /// <summary>
    /// What to call each squad of the fight, by its number there, so that it is the squad on the player's key of that number: the way they were when the fighting began, as in the next try.
    /// A squad that is on no key as it is, because the player split it or put it together with another, is told by who is in it. Null if every squad still has the number the fight gave it.
    /// </summary>
    public Dictionary<int, string>? Names(World w, ControlGroups groups)
    {
        if (Kept(w, groups) is not { } kept) return null; var names = new Dictionary<int, string>(); bool other = false;
        foreach (var (squad, ids) in _given)
        {
            // The number of a barracks is no squad's: whom it trains is new, see Story.Called.
            var who = Enumerable.Range(0, _ids.Length).Where(i => ids.Contains(_ids[i])).ToHashSet(); if (!who.Any(i => w.GetAny(_ids[i])!.Kind.IsSoldier())) continue; var on = kept.Squads.Where(q => who.SetEquals(q.Value)).Select(q => q.Key).ToList();
            var kinds = who.GroupBy(i => w.GetAny(_ids[i])!.Kind).Select(k => k.Count() == 1 ? $"1 {RuleText.TypeNoun(k.Key)}" : $"{k.Count()} {RuleText.TypeNames(k.Key)}").ToList();
            // A squad can be on several keys. Its old number is still the best name, then the lowest.
            names[squad] = on.Count == 0 ? $"Your squad of {(kinds.Count == 1 ? kinds[0] : string.Join(", ", kinds.SkipLast(1)) + " and " + kinds[^1])}" : $"Squad {(on.Contains(squad) ? squad : on.Min(Code) % 10)}"; other |= names[squad] != $"Squad {squad}";
        }
        return other ? names : null;
    }
    /// <summary>The player's own number for each unit that has one.</summary>
    public Dictionary<int, int> NumberOf(Numbered? kept) => kept == null ? new() : Enumerable.Range(0, _ids.Length).Where(i => kept.Latest[i] > 0).ToDictionary(i => _ids[i], i => kept.Latest[i]);
}
