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
}
