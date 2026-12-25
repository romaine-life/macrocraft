using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>While the player reads a rule about "where I was sent", that place and the rule's distance are drawn on the ground.</summary>
public partial class Overlay
{
    void SpotRings()
    {
        if (_b.SpotRulers.Count == 0) return; var spots = _b.Now.Units.Where(u => _b.Sel.Contains(u.Id) && !u.Kind.IsBuilding()).Select(u => u.Spot).ToList(); if (spots.Count == 0) return;
        // Most of a squad was sent to the same spot. Ten circles for ten spots would say nothing.
        var spot = spots.GroupBy(s => new V2(MathF.Round(s.X), MathF.Round(s.Y))).MaxBy(g => g.Count())!.First(); var mid = _b.View.Screen(spot, .05f);
        foreach (var (far, tint) in _b.SpotRulers) Ring(new UnitFrame { Pos = spot }, far, tint, $"{far:0.##}", true);
        DrawLine(mid + new Vector2(0, -22), mid, Colors.White, 2, true); DrawColoredPolygon([mid + new Vector2(0, -22), mid + new Vector2(15, -17), mid + new Vector2(0, -12)], Colors.White); Label(mid + new Vector2(0, 26), "sent here", Colors.White);
    }
}
