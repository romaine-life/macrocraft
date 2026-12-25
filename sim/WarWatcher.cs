using System.Text.Json.Serialization;
namespace Macrocraft.Sim;

// The last of the seven has watched the other six fights, as a spectator would: what your units did, never your packages or your rules.
public sealed partial class ShortWar
{
    /// <summary>What they have noticed so far, in short sentences.</summary>
    [JsonIgnore] public IReadOnlyList<string> Seen => Watched.OrderBy(x => Array.FindIndex(Kinds(Fights - 1), k => k == x.Key)).Where(x => x.Value is { Shots: > 0 }).SelectMany(x => Notes(x.Key, x.Value)).ToList();
    static IEnumerable<string> Notes(UnitKind k, Habit h)
    {
        string who = "Your " + RuleText.TypeNames(k); bool shells = k == UnitKind.Lobber;
        if (h.Weakest > .6f && h.Weakest > h.Nearest) yield return $"{who} go for whoever is hurt worst."; else if (h.Nearest > .6f) yield return $"{who} go for whoever is nearest.";
        if (h.Back > .35f) yield return $"{who} back away between {(k is UnitKind.Rifle or UnitKind.Lobber ? "shots" : "blows")}."; else if (h.Forward > .5f) yield return $"{who} keep coming closer."; else if (h.Still > .6f) yield return $"{who} stand still to fight.";
        if (h.Dodge > .5f) yield return $"{who} jump out of the way of shells."; if (shells && h.Ahead > .5f) yield return $"{who} aim ahead of whoever is moving."; else if (shells && h.Ahead is >= 0 and < .3f) yield return $"{who} aim straight at people.";
    }
    /// <summary>The one thing they changed because of it, in their own words. Empty before the last fight.</summary>
    [JsonIgnore] public string Changed => Round < Fights - 1 || Owed ? "" : Answer().Says;
    /// <summary>Whether the change is still being worked out. It is ready at once, so this is never so.</summary>
    [JsonIgnore] public bool Thinking => false;

    (string Says, Action<Dictionary<UnitKind, Package>> Do) Answer()
    {
        var h = Watched.GetValueOrDefault(Starts[Start].Army[0].Kind); if (h == null || h.Shots == 0) return ("I have seen nothing of you yet. So I changed nothing.", _ => { });
        if (h.Back > .35f) return ("You always back away between shots, so mine keep coming.", p => p[UnitKind.Rifle].Attack.Insert(1, new Rule(Act.Chase, new Condition(Cond.Reloading)) { Value = 1.5f }));
        return ("You always go for whoever is nearest, so mine step back when they are hurt.", p => p[UnitKind.Rifle].Attack.Insert(1, new Rule(Act.BackAway, new Condition(Cond.HealthBelow, 40)) { Value = 6 }));
    }
}
