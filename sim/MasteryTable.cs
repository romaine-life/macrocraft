namespace Macrocraft.Sim;

// Written by the balance tool, so don't edit it by hand: dotnet run -c Release --project tools/balance -- marks write [fight ids...]
// A fight that has changed since shows no marks until that has been run again for it. The first number is the fight and the numbers of the game as they were (Mastery.Print), the second adds how the usual answers went.
public static partial class Mastery
{
    public static readonly Dictionary<string, (uint Fight, uint Proved, MarkGoal[] Goals)> Table = new()
    {
        ["overrun"] = (0xd3ec8a99, 0xb4b40eff, [new(Mark.ByHand)]),
        ["ring"] = (0x40a21de8, 0x62a84b05, [new(Mark.ByHand)]),
        ["two-fronts"] = (0x8a0a2b2d, 0x00760da4, [new(Mark.QuickKeys, 2)]),
        ["change-of-plan"] = (0x5fdcaafe, 0xa74b8709, [new(Mark.ByHand), new(Mark.Clean, 5)]),
        ["pick-your-target"] = (0x16833e6a, 0x541d0ff8, [new(Mark.QuickKeys, 3)]),
        ["the-bet"] = (0x5af89be8, 0x6e7abd18, [new(Mark.Lean, 2)]),
        ["stop-running"] = (0x90c32a15, 0x251c3a08, [new(Mark.Lean, 1)]),
        ["three-fronts"] = (0x7a97e437, 0x5f1f4d68, [new(Mark.Lean, 5), new(Mark.QuickKeys, 4), new(Mark.Swift, 37)]),
        ["home-fire"] = (0xf5710dcf, 0x5c49864b, [new(Mark.Lean, 2), new(Mark.QuickKeys, 4), new(Mark.HandsOff)]),
    };
}
