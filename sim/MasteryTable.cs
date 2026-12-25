namespace Macrocraft.Sim;

// Written by the balance tool, so don't edit it by hand: dotnet run -c Release --project tools/balance -- marks write [fight ids...]
// A fight that has changed since shows no marks until that has been run again for it. The first number is the fight and the numbers of the game as they were (Mastery.Print), the second adds how the usual answers went.
public static partial class Mastery
{
    public static readonly Dictionary<string, (uint Fight, uint Proved, MarkGoal[] Goals)> Table = new()
    {
        ["overrun"] = (0x336a676f, 0x98cad94d, [new(Mark.ByHand)]),
        ["two-fronts"] = (0x06441bf3, 0x4a0e1d7a, [new(Mark.QuickKeys, 2)]),
        ["change-of-plan"] = (0x5435d7e0, 0xfafdb03f, [new(Mark.ByHand), new(Mark.Clean, 5)]),
        ["pick-your-target"] = (0x16833e6a, 0x541d0ff8, [new(Mark.QuickKeys, 3)]),
        ["the-bet"] = (0x5af89be8, 0x6e7abd18, [new(Mark.Lean, 2)]),
        ["stop-running"] = (0x90c32a15, 0x251c3a08, [new(Mark.Lean, 1)]),
    };
}
