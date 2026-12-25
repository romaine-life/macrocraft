using System.Numerics;
namespace Macrocraft.Sim;

public static class Campaign
{
    static readonly Lazy<List<Scenario>> _all = new(() => new() { Overrun() });
    public static IReadOnlyList<Scenario> All => _all.Value;

    static Scenario Overrun() => new()
    {
        Id = "overrun", Title = "Overrun", Width = 44, Height = 30,
        Brief = "Six brawlers are coming and you have eight rifles. Standing still, a rifle's recoil slows its reload, so keep them moving between shots.",
        Lesson = "The Kite package backs off while reloading and stops only to shoot.",
        Hint = "Right-click to move, A then click to attack.",
        Given = { Packages.Kite() },
        Squads =
        {
            new(0, UnitKind.Rifle, 8, 14, 15) { Group = 1 },
            new(1, UnitKind.Brawler, 6, 37, 15) { Attack = new(12, 15), Delay = 2 },
        },
    };
}
