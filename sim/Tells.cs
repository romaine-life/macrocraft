namespace Macrocraft.Sim;

/// <summary>What the first look at an enemy's base gives away.</summary>
public enum Tell { SecondDepot, Growing, Coming, TwoBarracks, Tower, Workshop }

public sealed partial class World
{
    /// <summary>What a side can tell from everything it has seen of the other so far. What isn't there counts as well, once a scout has been round.</summary>
    public IEnumerable<Tell> Tells(int team)
    {
        var s = Bases[team]; int Met(UnitKind k) => s.MetKinds.GetValueOrDefault(k); bool first = Time < 135;
        if (Met(UnitKind.Depot) > 1) yield return Tell.SecondDepot; else if (first && s.ScoutSaw > 0 && Met(UnitKind.Barracks) == 0) yield return Tell.Growing;
        // Only somebody in a hurry trains brawlers before anything else.
        if (first && Met(UnitKind.Brawler) > 0 && Met(UnitKind.Tower) == 0) yield return Tell.Coming; if (Time < 270 && Met(UnitKind.Barracks) > 1 && Met(UnitKind.Depot) < 2) yield return Tell.TwoBarracks;
        if (Met(UnitKind.Tower) > 0) yield return Tell.Tower; if (Met(UnitKind.Workshop) > 0) yield return Tell.Workshop;
    }
}
