using Godot;
namespace Macrocraft.Game;

/// <summary>A way to play besides the campaign. The main menu shows every line of <see cref="All"/>, in this order.</summary>
/// <param name="Help">One short sentence: what you do there.</param>
public sealed record Mode(string Name, string Help, Func<Node> Open)
{
    public static readonly List<Mode> All =
    [
        new("Skirmish", "A whole game: build a base, raise an army and destroy theirs.", () => new SkirmishScreen()),
        new("Harder fights", "For after the campaign. Every one is about something different, and has a catch.", () => new ChallengesScreen()),
        new("Endless", "One army, round after round of enemies. The dead stay dead.", () => new EndlessScreen()),
        new("Lab", "Drills, any matchup, and a hundred runs at a time.", () => new LabHome()),
        new("Rival", "The same army on both sides, against someone who studies how you fight and changes to beat you.", () => new RivalScreen()),
    ];
}
