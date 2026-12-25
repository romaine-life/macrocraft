using Godot; using Macrocraft.Sim;
using V2 = System.Numerics.Vector2;
namespace Macrocraft.Game;

/// <summary>Draws what the player's side cannot see as dim, misty table. All it knows comes from <see cref="Vision"/>.</summary>
public partial class FogView : MeshInstance3D
{
    readonly Vision _see; readonly float[] _lit, _known; readonly byte[] _px; readonly Image _img; readonly ImageTexture _tex; readonly ShaderMaterial _mat;
    int _tick = int.MinValue; float _amount; bool _moving = true;

    /// <summary>The whole map from above, for drawing over a minimap in black: clear where the ground is seen, darker where it is only remembered, darkest where nobody has been.</summary>
    public Texture2D Map => _tex;
    /// <summary>False while everything is shown.</summary>
    public bool On { get; private set; }

    public FogView(float w, float h, Wall[] walls)
    {
        _see = new(w, h, walls); int n = _see.W * _see.H; _lit = new float[n]; _known = new float[n]; _px = new byte[n * 4]; _img = Image.CreateFromData(_see.W, _see.H, false, Image.Format.Rgba8, _px); _tex = ImageTexture.CreateFromImage(_img);
        _mat = new() { Shader = GD.Load<Shader>("res://shaders/fog.gdshader"), RenderPriority = 100 }; _mat.SetShaderParameter("seen", _tex); _mat.SetShaderParameter("soft", Terrain.Soft); _mat.SetShaderParameter("size", new Vector2(w, h)); _mat.SetShaderParameter("pad", new Vector2(_see.W, _see.H) / Vision.Res);
        // One square that always fills the screen, whatever the camera does.
        Mesh = new QuadMesh { Size = new(2, 2) }; MaterialOverride = _mat; CastShadow = ShadowCastingSetting.Off; ExtraCullMargin = 16384; CustomAabb = new(new(-500, -500, -500), new(1000, 1000, 1000)); Visible = false;
    }

    /// <summary>True for ground the player's side cannot see, while that matters.</summary>
    public bool Hides(V2 p) => On && _see.At(p) < .4f;

    /// <param name="live">The fight is being fought, not watched again.</param>
    public void Show(Frame f, bool on, bool live, float dt)
    {
        float dark = Profile.Tuning.FogDark; bool first = _tick == int.MinValue, was = On; On = on;
        if (live && f.Tick < _tick) { _see.Forget(f.Tick); _tick = int.MinValue; }
        // The units look around every third tick, and so does the fog. In a replay any jump counts.
        if (first || Math.Abs((long)f.Tick - _tick) >= 3) { _see.Look(f); _tick = f.Tick; _moving = true; }
        _amount = first ? (on ? 1 : 0) : Mathf.MoveToward(_amount, on && dark > 0 ? 1 : 0, dt * 2.5f); Visible = _amount > .002f && dark > 0; if (!Visible) return;
        if (_moving || on != was) Blend(first ? 1 : 1 - MathF.Exp(-dt * 9), f.Tick, dark);
        _mat.SetShaderParameter(Names.Amount, _amount); _mat.SetShaderParameter(Names.Dark, dark);
    }

    /// <summary>Slides the picture toward what is seen now, so the edge of sight glides instead of stepping.</summary>
    void Blend(float k, int tick, float dark)
    {
        float most = 0; var seen = _see.Seen; var first = _see.First;
        for (int c = 0; c < _lit.Length; c++)
        {
            float a = seen[c] - _lit[c], b = (first[c] <= tick ? 1 : 0) - _known[c]; _lit[c] += a * k; _known[c] += b * k; most = MathF.Max(most, MathF.Max(MathF.Abs(a), MathF.Abs(b)));
            int o = c * 4; _px[o] = (byte)(_lit[c] * 255); _px[o + 1] = (byte)(_known[c] * 255); _px[o + 3] = (byte)((1 - _lit[c]) * (.85f - .3f * _known[c]) * 255);
        }
        _moving = most > .004f; _img.SetData(_see.W, _see.H, false, Image.Format.Rgba8, _px); _tex.Update(_img);
    }
    protected override void Dispose(bool all) { if (all) _img.Dispose(); base.Dispose(all); }
}
