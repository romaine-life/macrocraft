using System.Numerics;
using Macrocraft.Sim;

/// <summary>Fights for tests that are about how something works, not about a fight of the campaign. They stay as they are when the campaign changes.</summary>
static class Worlds
{
    /// <summary>Two squads, each with a road, an attack and a fight of its own, too far apart to help one another. Left alone, both lose.</summary>
    public static Scenario TwoRoads() => new()
    {
        Id = "two-roads", Title = "Two roads", Width = 46, Height = 62, Walls = [new(8, 29.5f, 30, 3)], Gates = [new(0, 43, 2, 10)], Given = { Packages.Kite(), Packages.Guard() },
        Squads =
        {
            new(0, UnitKind.Rifle, 6, 13, 14) { Group = 1 }, new(0, UnitKind.Rifle, 6, 13, 48) { Group = 2 },
            new(1, UnitKind.Brawler, 5, 38, 14) { Attack = new(12, 14), Delay = 2.5f, Package = Packages.Chaser() },
            new(1, UnitKind.Decoy, 1, 34, 38) { Attack = new(14, 44), Package = Packages.Lure() }, new(1, UnitKind.Brawler, 3, 38, 55) { Attack = new(1, 48), Delay = 4, Package = Packages.Raider() },
        },
    };
}
