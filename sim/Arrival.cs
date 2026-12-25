using System.Numerics;
namespace Macrocraft.Sim;

public sealed partial class Unit
{
    /// <summary>How close it has come to the point it is walking to, and when, once it is nearly there.</summary>
    internal Vector2 NearPoint; internal float Nearest = 99; internal int NearTick;
}

public sealed partial class World
{
    /// <summary>
    /// A squad sent to one point can ring it so tightly that nobody ever stands on it, and then the order would never end.
    /// Whoever is nearly there and has come no closer for a second and a half has arrived.
    /// </summary>
    bool Settled(Unit u, float d)
    {
        if (d >= 2.6f || u.NearPoint != u.Order.Point) { u.NearPoint = u.Order.Point; u.Nearest = d; u.NearTick = Tick; return false; }
        if (d < u.Nearest - 0.05f) { u.Nearest = d; u.NearTick = Tick; return false; }
        return Tick - u.NearTick > 1.5f * Rate;
    }
}
