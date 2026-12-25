namespace Macrocraft.Sim;

/// <summary>Numbered squads. Remembers how many each had when it was made, so losses show.</summary>
public sealed class ControlGroups
{
    readonly SortedDictionary<int, HashSet<int>> _all = new(); readonly Dictionary<int, HashSet<int>> _ever = new();
    public IEnumerable<int> Keys => _all.Keys;
    public IReadOnlySet<int> this[int g] => _all.TryGetValue(g, out var s) ? s : None;
    static readonly HashSet<int> None = new();
    /// <summary>Everyone who has been in the squad since it was last set, alive or not.</summary>
    public IReadOnlySet<int> Ever(int g) => _ever.TryGetValue(g, out var s) ? s : None;

    /// <param name="steal">Also take the units out of any other squad they are in.</param>
    public void Set(int g, IEnumerable<int> ids, bool steal = false)
    {
        var s = ids.ToHashSet(); if (s.Count == 0) return;
        if (steal) Leave(s, g);
        _all[g] = s; _ever[g] = new(s);
    }
    public void Add(int g, IEnumerable<int> ids, bool steal = false)
    {
        var s = ids.ToHashSet(); if (s.Count == 0) return;
        if (steal) Leave(s, g);
        if (!_all.TryGetValue(g, out var have)) { Set(g, s); return; }
        have.UnionWith(s); _ever[g].UnionWith(s);
    }
    void Leave(HashSet<int> ids, int except)
    {
        foreach (int g in _all.Keys.Where(k => k != except).ToList())
        {
            if (!_all[g].Overlaps(ids)) continue;
            _all[g].ExceptWith(ids); _ever[g].ExceptWith(ids); if (_all[g].Count == 0) { _all.Remove(g); _ever.Remove(g); }
        }
    }
    /// <summary>Forget the dead. The squad keeps its number, so its card can say it is gone.</summary>
    public void Prune(Func<int, bool> alive) { foreach (var s in _all.Values) s.RemoveWhere(id => !alive(id)); }
    /// <summary>Back to everyone who was ever in, for going back to a moment when they were alive.</summary>
    public void Revive(Func<int, bool> alive) { foreach (var (g, s) in _all) { s.Clear(); s.UnionWith(_ever[g].Where(alive)); } }
    /// <summary>The game goes on from an earlier moment. Whoever was trained after it is forgotten, since somebody else will get that number.</summary>
    public void Forget(Func<int, bool> born) { foreach (int g in _all.Keys.ToList()) { _all[g].RemoveWhere(id => !born(id)); _ever[g].RemoveWhere(id => !born(id)); if (_ever[g].Count == 0) { _all.Remove(g); _ever.Remove(g); } } }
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

/// <summary>Tap a key to switch. Hold it, and letting go puts things back.</summary>
public sealed class HoldToBorrow<T> where T : class
{
    public const float HoldFor = 0.35f;
    readonly Dictionary<string, (double At, T Was)> _down = new();
    public void Down(string key, double now, T was) => _down[key] = (now, was);
    /// <returns>What to put back, or null if the key was only tapped.</returns>
    public T? Up(string key, double now) => _down.Remove(key, out var d) && now - d.At >= HoldFor ? d.Was : null;
    /// <summary>Lets go of every key at once, for when their releases will never arrive. Gives what to put back, by key.</summary>
    public List<(string Key, T Was)> UpAll(double now) { var held = _down.Where(d => now - d.Value.At >= HoldFor).Select(d => (d.Key, d.Value.Was)).ToList(); _down.Clear(); return held; }
    /// <summary>What letting go of this key would put back, if it is held long enough.</summary>
    public T? Was(string key) => _down.TryGetValue(key, out var d) ? d.Was : null;
    public bool Held(string key, double now) => _down.TryGetValue(key, out var d) && now - d.At >= HoldFor;
    public bool Any(double now) => _down.Values.Any(d => now - d.At >= HoldFor);
    /// <summary>What will be put back for every key that is still held.</summary>
    public IEnumerable<T> Out(double now) { foreach (var d in _down.Values) if (now - d.At >= HoldFor) yield return d.Was; }
    public void Clear() => _down.Clear();
}
