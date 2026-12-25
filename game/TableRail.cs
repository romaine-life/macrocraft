using Godot;
namespace Macrocraft.Game;

/// <summary>
/// What the panels at the bottom of a fight are set into: the table's own rail with its dark wood under it, and a brass plate at each end. Without it they were
/// four loose boxes with the ground showing between them. The panels and the keys stay steel.
/// </summary>
public partial class TableRail : Control
{
    const float Plate = 46, Post = Grid.Gap;
    public TableRail(Minimap map)
    {
        this.Full(); MouseFilter = MouseFilterEnum.Ignore; float up = -map.OffsetTop + Grid.Rail; bool step = up > Grid.Shelf + 1;
        var all = Beam(step ? new(0, Plate) : new(Plate, Plate), default); all.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide); all.OffsetTop = -Grid.Shelf;
        // The small map is as tall as its table. Where it stands higher than the panels beside it, the rail goes up and round it.
        if (step) { var round = Beam(new(Plate, 0), new(Post, up - Grid.Shelf + 4)); round.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft); round.OffsetRight = Grid.Edge + Grid.MapWide + Post; round.OffsetTop = -up; }
    }

    ColorRect Beam(Vector2 plates, Vector2 post)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/rail.gdshader") }; m.SetShaderParameter("soft", Terrain.Soft); m.SetShaderParameter("rail", Grid.Rail); m.SetShaderParameter("plates", plates); m.SetShaderParameter("post", post);
        // Solid, so that a click on the wood gives no order to ground nobody can see.
        var r = new ColorRect { Material = m, MouseFilter = MouseFilterEnum.Stop }; void Fit() => m.SetShaderParameter("size", r.Size); r.Resized += Fit; r.Ready += Fit; AddChild(r); return r;
    }
}
