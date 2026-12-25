namespace Macrocraft.Sim;

/// <summary>The player's squads from one moment on, until they were changed again: by number, everybody who had been in each.</summary>
public sealed record SquadsAt(int Tick, IReadOnlyDictionary<int, IReadOnlySet<int>> Squads)
{
    public static SquadsAt Of<T>(IEnumerable<KeyValuePair<int, T>> squads, int tick = 0) where T : IEnumerable<int> => new(tick, squads.ToDictionary(g => g.Key, g => (IReadOnlySet<int>)g.Value.ToHashSet()));
}

/// <summary>
/// Numbered squads. Remembers how many each had when it was made, so losses show, and what the squads were at every moment of the fight,
/// so that going back in time finds them as they were then and not as they were numbered last.
/// </summary>
/// <param name="clock">Which step the fight is at.</param>
public sealed class ControlGroups(Func<int>? clock = null)
{
    readonly SortedDictionary<int, HashSet<int>> _all = new(); readonly Dictionary<int, HashSet<int>> _ever = new(); readonly List<SquadsAt> _past = new(); int _shown = -1;
    public IEnumerable<int> Keys => _all.Keys;
    public IReadOnlySet<int> this[int g] => _all.TryGetValue(g, out var s) ? s : None;
    static readonly HashSet<int> None = new();
    /// <summary>Everyone who has been in the squad since it was last set, alive or not.</summary>
    public IReadOnlySet<int> Ever(int g) => _ever.TryGetValue(g, out var s) ? s : None;
    /// <summary>Every time the squads were changed, the oldest first. The last of these are the squads of now, whatever moment a replay shows.</summary>
    public IReadOnlyList<SquadsAt> Past => _past;

    /// <param name="steal">Also take the units out of any other squad they are in.</param>
    public void Set(int g, IEnumerable<int> ids, bool steal = false)
    {
        var s = ids.ToHashSet(); if (s.Count == 0) return;
        if (steal) Leave(s, g);
        _all[g] = s; _ever[g] = new(s); Note();
    }
    public void Add(int g, IEnumerable<int> ids, bool steal = false)
    {
        var s = ids.ToHashSet(); if (s.Count == 0) return;
        if (!_all.TryGetValue(g, out var have)) { Set(g, s, steal); return; }
        if (steal) Leave(s, g);
        have.UnionWith(s); _ever[g].UnionWith(s); Note();
    }
    void Leave(HashSet<int> ids, int except)
    {
        foreach (int g in _all.Keys.Where(k => k != except).ToList())
        {
            if (!_all[g].Overlaps(ids)) continue;
            _all[g].ExceptWith(ids); _ever[g].ExceptWith(ids); if (_all[g].Count == 0) { _all.Remove(g); _ever.Remove(g); }
        }
    }
    /// <summary>What was to come after this moment does not come any more.</summary>
    void Note() { int now = clock?.Invoke() ?? 0; _past.RemoveAll(p => p.Tick >= now); _past.Add(SquadsAt.Of(_ever, now)); _shown = _past.Count - 1; }
    /// <summary>Which of them were the squads at this moment.</summary>
    public static int At(IReadOnlyList<SquadsAt> past, int tick) { int i = past.Count - 1; while (i > 0 && past[i].Tick > tick) i--; return i; }
    /// <summary>
    /// The groups with others in them than they had then, each with everybody who is in it now. Rules can ask about "another of my squads", so a fight has to be told, and of the groups
    /// that units were taken from as well.
    /// </summary>
    /// <param name="was">What <see cref="Last"/> was before.</param>
    public List<(int Group, int[] Units)> Since(IReadOnlyDictionary<int, IReadOnlySet<int>> was)
        => _all.Keys.Union(was.Keys).Order().Where(g => !(was.TryGetValue(g, out var had) ? had : None).SetEquals(Ever(g))).Select(g => (g, Ever(g).Order().ToArray())).ToList();
    /// <summary>The squads as they were numbered last.</summary>
    public IReadOnlyDictionary<int, IReadOnlySet<int>> Last => _past.Count == 0 ? Nobody : _past[^1].Squads; static readonly Dictionary<int, IReadOnlySet<int>> Nobody = new();

    /// <summary>Forget the dead. The squad keeps its number, so its card can say it is gone.</summary>
    public void Prune(Func<int, bool> alive) { foreach (var s in _all.Values) s.RemoveWhere(id => !alive(id)); }
    /// <summary>Back to everyone who was ever in, for going back to a moment when they were alive.</summary>
    public void Revive(Func<int, bool> alive) { foreach (var (g, s) in _all) { s.Clear(); s.UnionWith(_ever[g].Where(alive)); } }
    /// <summary>For a replay: the squads as they were at this moment. Nothing is forgotten.</summary>
    /// <returns>Whether they are other squads than the ones shown before.</returns>
    public bool Show(int tick)
    {
        int at = At(_past, tick); if (at == _shown) return false; _shown = at; _all.Clear(); _ever.Clear(); foreach (var (g, ids) in _past[at].Squads) { _all[g] = [.. ids]; _ever[g] = [.. ids]; } return true;
    }
    /// <summary>The fight goes on from this moment. Whatever happened to the squads after it has not happened, and whoever joined one after it is still to come.</summary>
    public void Back(int tick) { Show(tick); _past.RemoveRange(_shown + 1, _past.Count - _shown - 1); }
    /// <summary>A fight is told again from this moment, with the squads it had. They change when they did the first time, until the player does something else.</summary>
    public void Tell(IReadOnlyList<SquadsAt> past, int tick) { _past.Clear(); _past.AddRange(past); _shown = -1; Show(tick); }
    public bool Any(int id) { foreach (var s in _all.Values) if (s.Contains(id)) return true; return false; }
}

/// <summary>Tab through the kinds in a mixed selection: everyone, then each kind in turn.</summary>
public static class KindCycle
{
    public static UnitKind? Next(IEnumerable<UnitKind> kinds, UnitKind? now, bool back = false)
    {
        var all = kinds.Distinct().OrderBy(k => k).ToList(); if (all.Count < 2) return null;
        int i = now is { } n ? all.IndexOf(n) + 1 : 0, m = all.Count + 1; i = ((i + (back ? -1 : 1)) % m + m) % m; return i == 0 ? null : all[i - 1];
    }
}

/// <summary>Tap a package key to switch. Hold it, and letting go gives back what each unit ran before.</summary>
public sealed class HeldPackages
{
    public const float HoldFor = 0.35f;
    sealed record Loan(string Key, double At, Package? Lent, Dictionary<int, Package?> Before) { public bool Long(double now) => now - At >= HoldFor; }
    readonly List<Loan> _down = new(); // In the order the keys went down.

    /// <param name="before">Everybody the package goes to, and what they ran until now.</param>
    public void Down(string key, double now, Package? lent, Dictionary<int, Package?> before) { _down.RemoveAll(l => l.Key == key); _down.Add(new(key, now, lent, before)); }
    /// <param name="runs">The package a unit is on.</param>
    /// <returns>Who gets which package back. Nobody, if the key was only tapped.</returns>
    public Dictionary<int, Package?> Up(string key, double now, Func<int, Package?> runs)
    {
        var back = new Dictionary<int, Package?>(); int i = _down.FindIndex(l => l.Key == key); if (i < 0) return back; var over = _down[i]; _down.RemoveAt(i); if (!over.Long(now)) return back;
        foreach (var (unit, before) in over.Before)
        {
            // Fingers roll: the next key is often down before this one comes up. What that one found was then only lent, so it gives back what was there before the loan.
            if (_down.Skip(i).FirstOrDefault(l => l.Before.ContainsKey(unit)) is { } next) { if (ReferenceEquals(next.Before[unit], over.Lent)) next.Before[unit] = before; }
            // Whoever has been put on something else since keeps it.
            else if (ReferenceEquals(runs(unit), over.Lent) && !ReferenceEquals(before, over.Lent)) back[unit] = before;
        }
        return back;
    }
    /// <summary>Lets go of every key at once, for when their releases will never arrive.</summary>
    public Dictionary<int, Package?> UpAll(double now, Func<int, Package?> runs) { var back = new Dictionary<int, Package?>(); while (_down.Count > 0) foreach (var (unit, p) in Up(_down[0].Key, now, runs)) back[unit] = p; return back; }
    public bool Held(string key, double now, Package? lent) => _down.Exists(l => l.Key == key && l.Long(now) && ReferenceEquals(l.Lent, lent));
    /// <summary>Whether the package this unit is on goes back when a key comes up.</summary>
    public bool Borrowed(int unit, Package? runs, double now) => _down.Exists(l => l.Long(now) && l.Before.ContainsKey(unit) && ReferenceEquals(runs, l.Lent));
}

/// <summary>
/// The fourth key when a fight lends two packages. A press gives the upper one, and a press while everybody selected has that one already gives the lower, so the key goes back and forth between the two.
/// Many hands hammer a key, and that must not leave anybody on the wrong package: presses that follow each other within a quarter of a second are one press.
/// </summary>
public sealed class SharedKey
{
    public const float OnePress = .25f; double _at = double.NegativeInfinity; Package? _gave; HashSet<int> _to = new();

    /// <param name="who">Everybody the package will go to.</param>
    /// <param name="has">What a unit is on once the orders given so far are done.</param>
    public Package? Press(double now, IReadOnlyCollection<int> who, Package? upper, Package lower, Func<int, Package?> has)
    {
        bool again = now - _at < OnePress && _to.SetEquals(who); _at = now; if (again) return _gave; _to = who.ToHashSet(); return _gave = Next(who, upper, lower, has);
    }
    /// <summary>What the next press would give.</summary>
    public static Package? Next(IReadOnlyCollection<int> who, Package? upper, Package lower, Func<int, Package?> has) => upper == null || who.Count > 0 && who.All(u => has(u)?.Name == upper.Name) ? lower : upper;
}

/// <summary>Hold a squad's number while it gets an order, and letting go selects again whoever was selected before. After a tap, or without an order, the squad stays selected.</summary>
public sealed class HeldSquads
{
    sealed class Visit { public int Squad; public double At; public HashSet<int> Before = new(); public bool Ordered; public bool Counts(double now) => Ordered && now - At >= HeldPackages.HoldFor; }
    readonly List<Visit> _down = new(); // In the order the numbers went down.

    public void Down(int squad, double now, IEnumerable<int> selected) { _down.RemoveAll(v => v.Squad == squad); _down.Add(new() { Squad = squad, At = now, Before = selected.ToHashSet() }); }
    /// <summary>Whoever is selected got an order.</summary>
    public void Ordered() { if (_down.Count > 0) _down[^1].Ordered = true; }
    /// <returns>Whom to select again, or null to leave the selection as it is.</returns>
    public HashSet<int>? Up(int squad, double now)
    {
        int i = _down.FindIndex(v => v.Squad == squad); if (i < 0) return null; var over = _down[i];
        // Picked for good, so letting go of a number held since before that changes nothing any more either.
        if (!over.Counts(now)) { _down.RemoveRange(0, i + 1); return null; }
        // With a finger on the next number already, it is that one that leads back to before the first.
        _down.RemoveAt(i); if (i == _down.Count) return over.Before; _down[i].Before = over.Before; return null;
    }
    public HashSet<int>? UpAll(double now) { HashSet<int>? back = null; while (_down.Count > 0) back = Up(_down[0].Squad, now); return back; }
    /// <summary>The number that brings another selection back when it comes up, and who that is.</summary>
    public (int Squad, HashSet<int> Before)? Visiting(double now) => _down.Count > 0 && _down[^1] is var v && v.Counts(now) ? (v.Squad, v.Before) : null;
}
