using Macrocraft.Sim;
using Xunit;
namespace Macrocraft.Tests;
using Look = Macrocraft.Sim.Eyes;

public class PaletteTests
{
    static void Apart(Look e, string what, string a, string b, double least) { foreach (var s in Palette.MadeFor(e)) Assert.True(Palette.Apart(a, b, s) >= least, $"{e}: {what} look alike to {s}: {Palette.Apart(a, b, s):0.0}, at least {least}"); }

    [Theory, InlineData(Look.Usual), InlineData(Look.RedGreen), InlineData(Look.BlueYellow)]
    public void TheTwoSidesNeverLookAlike(Look e)
    {
        var p = Palette.Of(e); Apart(e, "the sides", p.Mine, p.Theirs, 25); Apart(e, "the sides on a map", p.Map[0], p.Map[1], 25); Apart(e, "their numbers", p.Pale[0], p.Pale[1], 12);
        Apart(e, "the paint", p.Ours.Team, p.Foes.Team, 22); Apart(e, "the rims", p.Ours.Rim, p.Foes.Rim, 25); Apart(e, "the flags", p.Ours.Band, p.Foes.Band, 25); Apart(e, "the lamps", p.Ours.Lamp, p.Foes.Lamp, 12);
    }
    [Theory, InlineData(Look.Usual), InlineData(Look.RedGreen), InlineData(Look.BlueYellow)]
    public void HealthAndWarningsAreClear(Look e)
    {
        var p = Palette.Of(e); Apart(e, "good and bad", p.Good, p.Bad, 23); Apart(e, "good and fair", p.Good, p.Fair, 11.5); Apart(e, "fair and bad", p.Fair, p.Bad, 14);
        Apart(e, "chosen and theirs", Palette.Accent, p.Theirs, 12); Apart(e, "chosen and bad", Palette.Accent, p.Bad, 14); Apart(e, "yours and good", p.Mine, p.Good, 20); Apart(e, "a warning on the ground and your own mark", p.Alarm, p.Pale[0], 25);
    }
    [Theory, InlineData(Look.Usual), InlineData(Look.RedGreen), InlineData(Look.BlueYellow)]
    public void NoTwoPackageKeysShareAColour(Look e)
    {
        var k = Palette.Of(e).Keys; for (int i = 0; i < k.Length; i++) { Apart(e, $"key {i + 1} and no package", k[i], Palette.NoPackage, 8); for (int j = 0; j < i; j++) Apart(e, $"keys {i + 1} and {j + 1}", k[i], k[j], 11.5); }
    }
    /// <summary>The usual colours are there because most people like them, not because they work for everyone. If that ever changes, the other two sets can go.</summary>
    [Fact]
    public void TheUsualColoursAreNotEnoughForEveryone()
    {
        var p = Palette.Of(Look.Usual); Assert.True(Palette.Apart(p.Good, p.Bad, Palette.Sight.NoGreen) < 10); Assert.True(Palette.Apart(p.Keys[0], p.Keys[2], Palette.Sight.NoGreen) < 3);
    }
    [Fact]
    public void TheMeasureKnowsWhatEyesKnow()
    {
        Assert.Equal(100, Palette.Apart("000000", "ffffff", Palette.Sight.Full), 1); Assert.Equal(0, Palette.Apart("3f8fe0", "3f8fe0", Palette.Sight.NoBlue), 3);
        Assert.True(Palette.Apart("b04a30", "6a7a2a", Palette.Sight.NoGreen) < Palette.Apart("b04a30", "6a7a2a", Palette.Sight.Full) / 2); Assert.True(Palette.Apart("2060d0", "20a090", Palette.Sight.NoBlue) < Palette.Apart("2060d0", "20a090", Palette.Sight.Full));
    }
}
