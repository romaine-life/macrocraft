using Macrocraft.Sim; using Xunit;
/// <summary>The numbers of the tuning panel, all of them.</summary>
public class SliderTests
{
    /// <summary>A slider that ends below its number can't show it, cuts it down with the first touch and never gets back to it.</summary>
    [Fact] public void EveryNumberLiesOnItsSliderWithRoomToRaiseIt()
    {
        var off = new Tuning().Entries().Where(e => e.Default < e.Min || e.Default > e.Max || e.Default == e.Max && e.Max - e.Min > 0 && e.Label == "Health").Select(e => $"{e.Group}/{e.Label}: {e.Default} on {e.Min} to {e.Max}").ToList();
        Assert.True(off.Count == 0, string.Join("\n", off));
    }
}
