using Godot;
namespace Macrocraft.Game;

/// <summary>
/// The lamp over the table, as in the main menu but a third as strong: the middle of the view is warm and clear, and the corners fall away.
/// It hangs over whatever the player looks at. For the last look at a fight it closes in on the spot.
/// </summary>
public partial class Lamp : CanvasLayer
{
    readonly BattleView _view; readonly ShaderMaterial _mat = new() { Shader = _shader ??= GD.Load<Shader>("res://shaders/lamp.gdshader") }; static Shader? _shader; float _was = -1; Vector2 _size;
    readonly SpotLight3D _light = new() { SpotAngle = 37, SpotAngleAttenuation = 1.1f, SpotAttenuation = .35f, LightColor = new("ffdcae"), LightSpecular = .6f, RotationDegrees = new(-76, 0, 0) };

    public Lamp(BattleView v)
    {
        _view = v; Layer = -1; AddChild(new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = _mat }.Full()); v.AddChild(_light);
        foreach (var sun in v.GetChildren().OfType<DirectionalLight3D>()) sun.LightEnergy *= .88f;
    }
    public override void _Process(double d)
    {
        float z = _view.Zoom, k = _view.Low; _light.Position = new(_view.Focus.X, z * .74f, _view.Focus.Y + z * .16f); _light.SpotRange = z * 1.5f; _light.LightEnergy = 1.75f + .8f * k;
        var v = GetViewport().GetVisibleRect().Size; if (_was == k && _size == v || v.X < 1) return; _was = k; _size = v;
        _mat.SetShaderParameter("middle", new Vector2(.5f, .47f).Lerp(ResultCard.Free(v) / v, k)); _mat.SetShaderParameter("dark", Mathf.Lerp(.24f, .42f, k)); _mat.SetShaderParameter("reach", Mathf.Lerp(1, .84f, k));
    }
}
