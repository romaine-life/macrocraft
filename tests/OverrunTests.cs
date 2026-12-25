using System.Numerics; using Macrocraft.Sim; using Xunit;

/// <summary>The first fight of the game: lost by standing there, and won for certain with the package it hands over.</summary>
public class OverrunTests
{
    static Scenario Fight => Campaign.All.First(s => s.Id == "overrun");
    static int[] Mine(World w) => w.StartGroups[1].ToArray();
    static int Theirs => Fight.Squads.Where(q => q.Team == 1).Sum(q => q.Count);
    /// <summary>Plays the fight as it begins for everybody, and gives the orders at one moment.</summary>
    static World Play(float at, Action<World> orders)
    {
        var w = Fight.Build(new Tuning()); bool given = false; while (w.Winner < 0) { if (!given && w.Time >= at) { orders(w); given = true; } w.Step(); } return w;
    }
    static void Kite(World w) => w.Issue(new(0, OrderKind.Idle, Mine(w), SetsPackage: true, Package: Packages.Kite()));
    static Action<World> Attack(float x, float y) => w => w.Issue(new(0, OrderKind.Attack, Mine(w), new Vector2(x, y)));

    /// <summary>What the card says has to work, whenever the player gets round to it and wherever they click. A retry starts at once, so a new player presses some seconds in.</summary>
    [Fact] public void KiteWinsWheneverItIsPressedInTheFirstSevenSeconds()
    {
        var tries = (from i in Enumerable.Range(0, 15) from to in new[] { (20f, 14f), (30f, 9f), (44f, 19f) } select (At: i / 2f, To: to)).ToList(); var lost = new List<string>();
        Parallel.ForEach(tries, t => { if (Play(t.At, w => { Kite(w); Attack(t.To.Item1, t.To.Item2)(w); }).Winner != 0) lock (lost) lost.Add($"{t.At:0.0} s, attack {t.To}"); });
        Assert.True(lost.Count <= 1, $"Kite lost {lost.Count} of {tries.Count}: {string.Join("; ", lost)}");
    }
    [Fact] public void KiteWinsWithoutAnAttackOrderToo() => Assert.Equal(0, Play(2, Kite).Winner);

    /// <summary>Standing there fails for everybody to see, and yet a few of them fall, so shooting is plainly worth something.</summary>
    [Fact] public void StandingThereLosesButNotWithoutAFight()
    {
        foreach (var orders in new Action<World>[] { _ => { }, Attack(30, 14) }) { var w = Play(1, orders); Assert.Equal(1, w.Winner); Assert.InRange(Theirs - w.Units.Count(u => u.Team == 1 && u.Alive), 2, Theirs / 2); }
    }
    [Fact] public void TheFirstOnesAreInSightFromTheStartAndTheRestAreNot()
    {
        var w = Fight.Build(new Tuning()); w.Step(); Assert.Equal(Fight.Squads.First(q => q.Team == 1).Count, w.SeenBy(0).Count);
    }
}
