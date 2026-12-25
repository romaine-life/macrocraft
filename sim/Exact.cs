using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>
/// Sums that come out the same on every processor. <c>Vector2.Lerp</c> and <c>float.Lerp</c> leave it to the processor whether they round once or twice,
/// and one bit is enough to turn a fight around: a solved fight could then be a lost one on somebody else's PC.
/// </summary>
static class Exact
{
    /// <summary>The value a share <paramref name="t"/> of the way from one to the other. Always rounded once, as the ready-made ones do on any newer PC.</summary>
    public static float Between(float a, float b, float t) => MathF.FusedMultiplyAdd(a, 1 - t, b * t);
    public static Vector2 Between(Vector2 a, Vector2 b, float t) => new(Between(a.X, b.X, t), Between(a.Y, b.Y, t));
}
