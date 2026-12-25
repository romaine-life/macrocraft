using System.Text.Json.Serialization;
namespace Macrocraft.Sim;

// The last of the seven has watched the other six fights the way a spectator does: they know what your units did, never your packages, your rules or a key you did not press.
// They change one thing because of it, and it is always the same thing for the same habit, so what you show them is a choice.
public sealed partial class ShortWar
{
    /// <summary>What was to be seen of each kind of your units in every fight you won, in order. A lost try is played again, so it does not count.</summary>
    public List<Dictionary<UnitKind, Habit>> Shown { get; set; } = new();
    /// <summary>From which share of the time between two shots on a kind counts as giving ground, and from which share of shells as jumping out of their way.</summary>
    public const float GivesGround = .3f, Jumps = .5f;

    /// <summary>The kind there is most of, whose package matters most.</summary>
    [JsonIgnore] public UnitKind Main => Starts[Start].Army[0].Kind;
    /// <summary>In how many of the fights where it could be seen a kind did something.</summary>
    (int Did, int Of) Count(UnitKind k, Func<Habit, bool> could, Func<Habit, bool> did) { int n = 0, all = 0; foreach (var d in Shown) if (d.TryGetValue(k, out var h) && could(h)) { all++; if (did(h)) n++; } return (n, all); }
    (int Did, int Of) Gave => Count(Main, _ => true, h => h.Back >= GivesGround);
    (int Did, int Of) Jumped => Count(Main, h => h.Dodge >= 0, h => h.Dodge >= Jumps);

    /// <summary>What they have noticed so far, in short sentences.</summary>
    [JsonIgnore] public IReadOnlyList<string> Seen
    {
        get
        {
            var l = new List<string>(); string who = RuleText.TypeNames(Main); void Say(string did, (int Did, int Of) c) { if (c.Did > 0) l.Add($"Your {who} {did} {In(c.Did, c.Of)}."); }
            var gave = Gave; if (gave.Did * 2 >= gave.Of) Say("gave ground between shots", gave); else Say("stood their ground", (gave.Of - gave.Did, gave.Of));
            var weak = Count(Main, h => h.Weakest >= 0, h => h.Weakest > h.Nearest); if (weak.Did * 2 >= weak.Of) Say("went for whoever was hurt worst", weak); else Say("went for whoever was nearest", (weak.Of - weak.Did, weak.Of));
            Say("jumped out of the way of shells", Jumped); if (Main != UnitKind.Lobber) { who = RuleText.TypeNames(UnitKind.Lobber); Say("aimed ahead of people", Count(UnitKind.Lobber, h => h.Ahead >= 0, h => h.Ahead >= .5f)); } return l;
        }
    }

    /// <summary>The one thing they changed because of what they saw, in their own words. Empty before the last fight.</summary>
    [JsonIgnore] public string Changed => Round < Fights - 1 || Owed ? "" : Answer().Says;
    /// <summary>Whether they are still thinking about it. The answer is there at once, so this is never so.</summary>
    [JsonIgnore] public bool Thinking => false;
}
