using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>A way to play besides the campaign. The main menu shows every line of <see cref="All"/>, those that open first at the top.</summary>
/// <param name="Help">One short sentence: what you do there.</param>
/// <param name="After">How many parts of the campaign come before it: 1 opens it as soon as fight 5 can be played, 2 with fight 9, 3 once fight 12 is won. With 0 it is open from the start. See sim/Doors.cs.</param>
public sealed record Mode(string Name, string Help, Func<Node> Open, int After = 0)
{
    public static readonly List<Mode> All =
    [
        new(Doors.Lab, "Drills, any matchup, and a hundred runs at a time.", () => new LabHome(), 1),
        new(Doors.Rival, "The same army each, and a rival who studies how you fight and changes to beat you.", () => new RivalScreen(), 1),
        new(Doors.Endless, "One army, round after round of enemies. The dead stay dead.", () => new EndlessScreen(), 2),
        // Short war goes here, under the name Doors.War. It opens together with Endless, so it ends with a 2 as well. Its page also belongs in Profile.WentTo.
        new(Doors.Harder, "For after the campaign. Every one is about something different, and has a catch.", () => new ChallengesScreen(), 3),
        new(Doors.Skirmish, "A whole game: build a base, raise an army and destroy theirs.", () => new SkirmishScreen(), 3),
    ];
}
