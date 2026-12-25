using Godot; using Macrocraft.Sim;
namespace Macrocraft.Game;

/// <summary>
/// The paints, light and scatter of one kind of table. Ground stays darker and duller than any unit on it, on every table:
/// blue, orange, flashes and tracers all have to stand out against it.
/// </summary>
public sealed record TableLook
{
    // The ground, in the order the brush lays it down. These are linear light, not screen colours.
    public Vector3 Deep = new(.036f, .049f, .024f), Moss = new(.050f, .064f, .028f), Dry = new(.098f, .090f, .046f), Earth = new(.056f, .047f, .033f), Worn = new(.092f, .078f, .053f), Pebble = new(.135f, .115f, .087f), Lip = new(.118f, .101f, .058f), Edge = new(.045f, .034f, .024f);
    /// <summary>How much the fine grain shows in the colour and in the relief, how strong the soft swells are, and the ripples the wind leaves.</summary>
    public float Speckle = .85f, Grain = .9f, Swell = .9f, Ripple; public float Sparkle;
    // What lies about on it. Lush is how much of the tall stuff there is.
    public Color Grass = new("4f5a2a"), Straw = new("6b6437"), Stone = new("5c584e"), Chip = new("4b4840"); public float Lush = 1;
    // Ruins: a tint over the stonework, what gathers on top of it and how often, and what fills the middle.
    public Color Wall = Colors.White, Cap = new("4f5830"), Rubble = new("453d2d"); public float Capped = .3f;
    // The lamp, the light from behind and the light of the room.
    public Vector3 SunAt = new(-48, -46, 0); public Color Sun = new("ffdfb4"), Rim = new("9db8e6"), Air = new("8fa3bd"); public float SunPower = 2.1f, RimPower = .5f, AirPower = .36f;
    /// <summary>What feet, shells and hooks throw up.</summary>
    public Color Dust = new("8a7a5e");
    /// <summary>The ground on the minimap.</summary>
    public Color Map = new("2f3a2c");

    static readonly TableLook Meadow = new();
    static readonly TableLook Snow = new()
    {
        Deep = new(.108f, .128f, .158f), Moss = new(.150f, .172f, .202f), Dry = new(.196f, .214f, .236f), Earth = new(.080f, .077f, .076f), Worn = new(.120f, .115f, .112f), Pebble = new(.12f, .12f, .125f), Lip = new(.22f, .24f, .26f), Edge = new(.07f, .075f, .085f),
        Speckle = .16f, Grain = .22f, Swell = 1.9f, Sparkle = 1, Grass = new("4a4e3d"), Straw = new("6a6756"), Stone = new("5f656d"), Chip = new("4f545b"), Lush = .4f,
        Wall = new("dfe6f2"), Cap = new("b9c6d6"), Rubble = new("7f8a97"), Capped = 1, SunAt = new(-40, -52, 0), Sun = new("fff0dc"), SunPower = 1.95f, Rim = new("a9c6f5"), RimPower = .7f, Air = new("93acd0"), AirPower = .46f, Dust = new("c3cddb"), Map = new("515a66"),
    };
    static readonly TableLook Desert = new()
    {
        Deep = new(.092f, .077f, .056f), Moss = new(.118f, .099f, .072f), Dry = new(.150f, .128f, .094f), Earth = new(.060f, .049f, .038f), Worn = new(.090f, .074f, .056f), Pebble = new(.118f, .100f, .080f), Lip = new(.128f, .110f, .082f), Edge = new(.055f, .044f, .032f),
        Speckle = .34f, Grain = .4f, Swell = 1.2f, Ripple = 1, Grass = new("55543a"), Straw = new("736549"), Stone = new("6b6151"), Chip = new("5a5143"), Lush = .22f,
        Wall = new("ffe9c8"), Cap = new("9c8a68"), Rubble = new("8a785a"), Capped = .75f, SunAt = new(-55, -40, 0), Sun = new("fff0d0"), SunPower = 2.2f, Air = new("a9a6a0"), AirPower = .34f, Dust = new("b8a47e"), Map = new("534a39"),
    };
    static readonly TableLook Dusk = new()
    {
        // The light is warm, so the ground is mixed cool, or it would turn the colour of the enemy.
        Deep = new(.024f, .046f, .042f), Moss = new(.032f, .060f, .052f), Dry = new(.056f, .078f, .068f), Earth = new(.033f, .046f, .040f), Worn = new(.055f, .074f, .062f), Pebble = new(.085f, .098f, .100f), Lip = new(.085f, .100f, .096f), Edge = new(.032f, .032f, .034f), Grass = new("425038"), Straw = new("5a5a45"),
        Stone = new("565a62"), Chip = new("484c53"), Wall = new("d8deea"), SunAt = new(-27, -56, 0), Sun = new("ffb078"), SunPower = 2.5f, Rim = new("7f92f0"), RimPower = .9f, Air = new("6f7cc4"), AirPower = .52f, Dust = new("85776c"), Map = new("2d2f3b"),
    };
    public static TableLook Of(TableTop t) => t switch { TableTop.Snow => Snow, TableTop.Desert => Desert, TableTop.Dusk => Dusk, _ => Meadow };

    public void Paint(ShaderMaterial m)
    {
        foreach (var (name, c) in new[] { ("deep", Deep), ("moss", Moss), ("dry", Dry), ("earth_dark", Earth), ("earth_light", Worn), ("pebble", Pebble), ("lip_light", Lip), ("edge", Edge) }) m.SetShaderParameter(name, c);
        foreach (var (name, v) in new[] { ("speckle", Speckle), ("grain", Grain), ("swell", Swell), ("ripple", Ripple), ("sparkle", Sparkle) }) m.SetShaderParameter(name, v);
    }
}
