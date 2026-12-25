using Godot;
namespace Macrocraft.Game;

public enum Detail { Low, Medium, High }

/// <summary>How much the PC is asked to draw. Every table on show follows a change at once.</summary>
public static class Quality
{
    public static Detail Now { get; private set; } = Detail.High; public static event Action? Changed;
    /// <summary>How much of the smoke and flying debris is drawn.</summary>
    public static float Dust => Now switch { Detail.High => 1, Detail.Medium => .7f, _ => .35f };
    public static void Use(Detail d) { if (d == Now) return; Now = d; Changed?.Invoke(); }
}

/// <summary>Sits in a table and sets its light, shadows and sharpness to what the player asked for, whichever window that table is drawn in.</summary>
public partial class Dresser(Godot.Environment air, DirectionalLight3D sun) : Node
{
    public override void _EnterTree() { Quality.Changed += Put; Colours.Changed += Paint; Put(); }
    public override void _ExitTree() { Quality.Changed -= Put; Colours.Changed -= Paint; }
    void Paint() => (GetParent() as BattleView)?.Repaint();
    void Put()
    {
        var q = Quality.Now; var v = GetViewport(); bool high = q == Detail.High, low = q == Detail.Low;
        v.Msaa3D = high ? Viewport.Msaa.Msaa4X : low ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa2X; v.ScreenSpaceAA = low ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled; v.Scaling3DScale = low ? .7f : 1;
        air.SsaoEnabled = high; air.GlowEnabled = !low; sun.ShadowEnabled = !low; sun.DirectionalShadowMode = high ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Orthogonal; sun.LightAngularDistance = high ? .5f : 0; sun.ShadowBlur = high ? .8f : 1;
    }
}
