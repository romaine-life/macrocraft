namespace Macrocraft.Sim;

/// <summary>
/// Names a quicker way once, right after the player has done something the long way twice. The held keys are the fastest in the
/// game, and nobody finds them alone. Each hint is told once ever, and never to someone who already uses the key.
/// </summary>
public sealed class KeyHints(ISet<string> told)
{
    public const string Borrow = "borrow a package", Visit = "visit a squad", Walk = "walking into fire";
    /// <summary>In seconds: how quick a round trip has to be, how long the first one is remembered, and how long a squad may walk into fire before anyone says so.</summary>
    public const double Quick = 5, Remember = 60, WalkFor = 2;
    (double At, string Key, string From, string To)? _switch; (double At, string Key, int From, int To, bool Ordered)? _trip; double _walked; readonly Dictionary<string, double> _once = new();

    public bool Knows(string hint) => told.Contains(hint);
    /// <summary>The player has found this one without help.</summary>
    public void Learned(string hint) => told.Add(hint);
    bool Again(string hint, double now)
    {
        if (told.Contains(hint)) return false; if (_once.TryGetValue(hint, out double at) && now - at < Remember) return told.Add(hint); _once[hint] = now; return false;
    }

    /// <summary>The selection was put on another package. There and back again is what holding the key is for.</summary>
    public string? Switched(double now, string key, string? from, string to)
    {
        if (from == null) { _switch = null; return null; } if (from == to) return null;
        if (_switch is { } s && now - s.At < Quick && s.From == to && s.To == from) { _switch = null; return Again(Borrow, now) ? $"Try holding {s.Key} instead of tapping it. {to} comes back when you let go." : null; }
        _switch = (now, key, from, to); return null;
    }

    /// <summary>A squad was picked by number. Over to another, one order, and back again is what holding its number is for.</summary>
    /// <param name="before">The squad that was selected until now, if it was one.</param>
    public string? Picked(double now, string key, int squad, int? before)
    {
        if (before == squad) return null;
        if (_trip is { Ordered: true } t && now - t.At < Quick && t.From == squad && t.To == before) { _trip = null; return Again(Visit, now) ? $"Try holding {t.Key} while you give the order. Squad {squad} comes back when you let go." : null; }
        _trip = before is { } b ? (now, key, b, squad, false) : null; return null;
    }
    public void Ordered() { if (_trip is { } t) _trip = t with { Ordered = true }; }

    /// <summary>Call for every step of the fight.</summary>
    /// <param name="into">A squad that can't shoot on the move was sent towards the enemy, and is being hit while it walks.</param>
    public string? Walking(double dt, bool into, string attackKey)
    {
        _walked = into ? _walked + dt : 0; return _walked >= WalkFor && told.Add(Walk) ? $"Right-click only walks. Press {attackKey}, then click, and they fight on the way." : null;
    }
}
