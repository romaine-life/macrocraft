namespace Macrocraft.Sim;

/// <summary>What sort of thing a kind of unit is. Ask here instead of comparing with the enum's order, which new units do not follow.</summary>
public static class KindInfo
{
    public static bool IsBuilding(this UnitKind k) => k is UnitKind.Depot or UnitKind.Barracks or UnitKind.Workshop or UnitKind.Tower;
    /// <summary>Part of the army: not a worker and not a building.</summary>
    public static bool IsSoldier(this UnitKind k) => k != UnitKind.Worker && !k.IsBuilding();
}
