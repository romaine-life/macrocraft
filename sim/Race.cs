using System.Globalization; using System.Text.Json; using System.Text.Json.Nodes;
namespace Macrocraft.Sim;

// Racing the player's own best try. A fight plays out the same every time until the player does something else, so what the best try stood at in the same second is a fair thing to run against.

public sealed partial class Tuning
{
    /// <summary>How much sooner or later the same soldier may fall in two tries before it counts for anything, and how long the words beside the bar stay at least, so that they can be read.</summary>
    public float RaceSlack = 1, RaceStay = 1;
    void AddRaceEntries(List<TuningEntry> list)
    {
        void G(string label, float min, float max, float step, string field) { var f = typeof(Tuning).GetField(field)!; list.Add(new(Race.Group, label, min, max, step, () => (float)f.GetValue(this)!, v => f.SetValue(this, v), (float)f.GetValue(Defaults)!)); }
        G("The same loss may come this much sooner or later (seconds)", 0, 5, 0.25f, "RaceSlack"); G("The words stay at least this long (seconds)", 0, 5, 0.25f, "RaceStay");
    }
}

/// <summary>Soldiers down on each side so far, and enemies who got through a gate.</summary>
public readonly record struct Fallen(int Yours, int Theirs, int Through)
{
    /// <summary>How the player stands, in soldiers. An enemy who got through counts against them like one of their own down.</summary>
    public int Stands => Theirs - Yours - Through;
}

/// <summary>One try at a fight that was played to its end: how it came out, and every moment in which somebody fell or got through. This is what the save keeps.</summary>
public sealed class RaceTry
{
    /// <summary>Which fight it was: see <see cref="Race.Print"/>.</summary>
    public string Fight { get; set; } = "";
    public bool Won { get; set; }
    /// <summary>The tick it ended in, and how many soldiers the player had left.</summary>
    public int End { get; set; } public int Left { get; set; }
    /// <summary>Four numbers for every such moment: the tick, then yours down, theirs down and how many got through, all counted from the start.</summary>
    public List<int> Changes { get; set; } = new();

    /// <summary>How it stood at a tick. Before the start nobody was down, and after its end the last numbers stand.</summary>
    public Fallen At(int tick) { int i = Changes.Count - 4; while (i >= 0 && Changes[i] > tick) i -= 4; return i < 0 ? default : new(Changes[i + 1], Changes[i + 2], Changes[i + 3]); }
    /// <summary>False when there is no sense in it, because the save was damaged. Nobody gets up again, so no number ever falls.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool Sound { get { if (End <= 0 || Left < 0 || Changes.Count % 4 != 0 || Changes.Any(n => n < 0)) return false; for (int i = 4; i < Changes.Count; i++) if (Changes[i] < Changes[i - 4]) return false; return Changes.Count == 0 || Changes[^4] <= End; } }
}

/// <summary>Counts who is down while a try goes on, moment by moment, from the recording.</summary>
public sealed class RaceCount
{
    readonly List<int> _changes = new(); Frame? _at; int _next;
    public Fallen Now { get; private set; } public int Tick => _at?.Tick ?? 0;

    /// <summary>Takes in the next moment of the recording. False when there is none up to this one yet.</summary>
    public bool Read(Recording r, int upTo)
    {
        if (_next > upTo || _next >= r.Frames.Count) return false; var before = _at; _at = r.Frames[_next++]; var was = Now;
        foreach (var e in _at.Events)
            if (e.Kind == EvKind.Through && e.Other == 1) Now = Now with { Through = Now.Through + 1 };
            else if (e.Kind == EvKind.Death && Soldier(before, e.Unit)) Now = e.Other == 0 ? Now with { Yours = Now.Yours + 1 } : Now with { Theirs = Now.Theirs + 1 };
        if (Now != was) _changes.AddRange([_at.Tick, Now.Yours, Now.Theirs, Now.Through]); return true;
    }
    /// <summary>Whoever fell is gone from the moment that tells of it, so what they were stands in the one before.</summary>
    static bool Soldier(Frame? before, int id) { if (before != null) for (int i = 0; i < before.Units.Length; i++) if (before.Units[i].Id == id) return before.Units[i].Kind.IsSoldier(); return true; }

    /// <summary>The whole try, once its last moment has been taken in.</summary>
    public RaceTry Done(string fight) { int left = 0; if (_at != null) for (int i = 0; i < _at.Units.Length; i++) if (_at.Units[i].Team == 0 && _at.Units[i].Kind.IsSoldier()) left++; return new() { Fight = fight, Won = _at?.Winner == 0, End = Tick, Left = left, Changes = _changes.ToList() }; }
    public static RaceTry Of(Recording r, string fight = "") { var c = new RaceCount(); while (c.Read(r, int.MaxValue)) { } return c.Done(fight); }
}

/// <summary>
/// How a try that is still going stands against the best one, in soldiers. The same soldier may fall a little sooner or later in two tries, so everybody who fell in the best try may have done so
/// at any time from a second before to a second after. What the lead can be then is not one number but a stretch of them, and it only moves when it is outside of that stretch, and no further than to its edge.
/// So a blow that comes a little late moves nothing, and a real lead does not vanish for a moment each time the best try is about to lose or kill somebody. When all is quiet it is the plain difference.
/// </summary>
public sealed class RaceLead(RaceTry best, Tuning t)
{
    const int Never = -1_000_000; readonly int _slack = (int)MathF.Round(t.RaceSlack * World.Rate), _stay = (int)MathF.Round(t.RaceStay * World.Rate); int _side = Never, _since = Never;
    /// <summary>A new side has to last this long before the words turn to it: two soldiers who bring each other down are no news.</summary>
    public const int Sure = World.Rate / 3;
    /// <summary>Soldiers ahead of the best try, or behind it when below zero.</summary>
    public int Now { get; private set; }
    /// <summary>The same, held still long enough to be read.</summary>
    public int Shown { get; private set; }

    /// <summary>To be told of every tick, in order.</summary>
    public void See(int tick, Fallen us)
    {
        Fallen sooner = best.At(tick - _slack), later = best.At(tick + _slack); int was = Math.Sign(Now);
        Now = Math.Clamp(Now, us.Stands - (later.Theirs - sooner.Yours - sooner.Through), us.Stands - (sooner.Theirs - later.Yours - later.Through));
        if (Math.Sign(Now) != was) _side = tick;
        if (Now != Shown && tick - _since >= _stay && (Math.Sign(Now) == Math.Sign(Shown) || tick - _side >= Sure)) (Shown, _since) = (Now, tick);
    }
    /// <summary>The try is over, so there is nothing to wait for any more.</summary>
    public void Settle() => Shown = Now;
}

public static class Race
{
    public const string Group = "Best try";
    /// <summary>Whether counting soldiers says how this fight is going. It does not where a ring, a walker, one building or a whole base decides it, and no number is better than a wrong one.</summary>
    public static bool Fits(Scenario s) => !s.Holds && !s.Economy && !s.FullBase && s.Squads.All(q => q.March == null && !q.Target && !q.Protect);

    /// <summary>Whether a try beats the best one so far. A win beats any loss. Of two wins, the one with more soldiers left, then the quicker one. Of two losses, the one that stood better when it ended, then the longer one.</summary>
    public static bool Better(RaceTry a, RaceTry? b)
    {
        if (b == null) return true; if (a.Won != b.Won) return a.Won; if (a.Won) return a.Left != b.Left ? a.Left > b.Left : a.End < b.End;
        int x = a.At(a.End).Stands, y = b.At(b.End).Stands; return x != y ? x > y : a.End > b.End;
    }
    public static string Words(int lead) => lead == 0 ? "" : lead > 0 ? $"{lead} ahead" : $"{-lead} behind";

    // What a fight says and looks like, and what the player is handed for it, can change without changing how it goes.
    static readonly string[] Said = ["Id", "Title", "About", "Brief", "Hint", "Lesson", "Answers", "Table", "Given", "CanEdit", "HandsFirst", "One", "Many"], Elsewhere = ["Base", "Endless", "Rival", Group], Looks = ["Game speed", "Darkness of unseen ground (0 is off)"];
    static readonly JsonSerializerOptions Fields = new() { IncludeFields = true };

    /// <summary>
    /// A few letters that stay the same for as long as the fight does, so that a try at a fight that was changed since can be told and forgotten. They come from the fight, from every number that counts in it, whether or not the player
    /// ever touched it, and from how it goes when nobody gives an order, which catches a change in the rules of the game as well. That last part plays a whole fight, so this belongs on a thread beside the game.
    /// </summary>
    public static string Print(Scenario s, Tuning t, CancellationToken stop = default)
    {
        ulong h = 14695981039346656037; void Add(string x) { foreach (char c in x) h = (h ^ c) * 1099511628211; h = (h ^ '\n') * 1099511628211; } void Number(float v) => Add(v.ToString("R", CultureInfo.InvariantCulture));
        var fight = JsonNode.Parse(FightText.Plain(s))!.AsObject(); foreach (string x in Said) fight.Remove(x); Add(fight.ToJsonString());
        var kinds = s.Squads.Select(q => q.Kind).Distinct().Order().ToList(); foreach (var k in kinds) Add(JsonSerializer.Serialize(t[k], Fields));
        var here = kinds.Select(k => t[k].Name).ToHashSet(); var units = t.Units.Select(u => u.Name).ToHashSet(); foreach (var e in t.Entries()) if (!Elsewhere.Contains(e.Group) && !Looks.Contains(e.Label) && (here.Contains(e.Group) || !units.Contains(e.Group))) Number(e.Get());
        var w = s.Build(t); while (w.Winner < 0 && w.Time < 900) { stop.ThrowIfCancellationRequested(); w.Step(); }
        Add($"{w.Tick} {w.Winner} {w.Through.Count}"); foreach (var u in w.Units) { Add(u.Id.ToString(CultureInfo.InvariantCulture)); Number(u.Hp); } return h.ToString("x16");
    }
}
