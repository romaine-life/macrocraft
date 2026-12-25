using Macrocraft.Sim; using Xunit;
/// <summary>The numbers the lab shows: how many there were, and what a hundred runs can and cannot tell.</summary>
public class LabNumbersTests
{
    [Fact] public void EveryEnemyThatCameIsCounted()
    {
        // Six more arrive a moment before the end.
        var s = new Scenario { SurviveFor = 5, Squads = { new(0, UnitKind.Rifle, 8, 6, 15), new(1, UnitKind.Rifle, 1, 44, 2) { Package = new() }, new(1, UnitKind.Rifle, 6, 44, 28) { Package = new(), At = 4.8f } } };
        var r = new LabFight(s, null, LabOrder.LeftAlone).Run(new Tuning()); Assert.True(r.Won); Assert.Equal((7, 7), (r.EnemyLeft, r.EnemyStarted)); Assert.Equal((8, 8), (r.Left, r.Started));
    }

    // ---- trying every value, played with weighted coins, so it is known which values are better

    static readonly float[] Values = Sweep.Range(1, 14, .25f, 4.5f); static readonly int Mine = Array.IndexOf(Values, 4.5f);
    static float Coin(int game, int v, ulong start)
    {
        ulong x = (ulong)game * 0x9E3779B97F4A7C15 ^ (ulong)v * 0xD6E8FEB86659FD93 ^ start * 0xA0761D6478BD642F; x ^= x >> 30; x *= 0xBF58476D1CE4E5B9; x ^= x >> 27; x *= 0x94D049BB133111EB; x ^= x >> 31; return (x >> 40) / (float)(1 << 24);
    }
    /// <summary>How often in a hundred sweeps the value in use is called worse.</summary>
    static float CalledWorse(Func<int, float> odds, bool early = false, int games = 400)
    {
        int worse = 0; for (int g = 1; g <= games; g++)
        {
            int game = g; var s = new Sweep(Values, Mine, (v, start, _) => { bool ok = Coin(game, v, start) < odds(v); return new(start, ok, ok, 1, 1, 0, 1, .5f, 1); }, 100, early); s.Work.Wait(); Assert.Equal(s.Total, s.Done);
            string say = s.Verdict(4.5f, v => v.ToString()); bool bad = say.EndsWith("You have 4.5, which is worse."); Assert.Equal(bad, !s.AsGood.Contains(Mine)); if (bad) worse++;
        }
        return 100f * worse / games;
    }
    // The second time as "Try every moment" plays them, which gives up early on what is hopeless.
    [Theory, InlineData(.3f, false), InlineData(.5f, false), InlineData(.9f, false), InlineData(.5f, true)] public void AValueThatIsJustAsGoodIsNotCalledWorse(float odds, bool early) => Assert.InRange(CalledWorse(_ => odds, early), 0, 2);
    [Fact] public void AValueThatIsWorseIsStillCalledWorse()
    {
        Assert.InRange(CalledWorse(v => v == Mine ? .5f : .75f), 90, 100); Assert.InRange(CalledWorse(v => v == Mine ? .93f : 1), 75, 100);
    }
}
