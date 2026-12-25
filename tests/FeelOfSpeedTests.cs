using System.Numerics; using Macrocraft.Sim; using Xunit;
namespace Macrocraft.Tests;

/// <summary>What fast hands ran into: a split squad in trouble, and keys that StarCraft players press without looking.</summary>
public class FeelOfASplitSquadTests
{
    static readonly HashSet<int> Squad = Enumerable.Range(1, 7).ToHashSet();
    /// <summary>Four in the north and three in the south, with some of them being hit.</summary>
    static Frame Split(int tick, params int[] hit)
    {
        var us = Squad.Select(id => new UnitFrame { Id = id, Kind = UnitKind.Rifle, Hp = 40, MaxHp = 40, Pos = id <= 4 ? new(10 + id * .5f, 10) : new(10 + id * .5f, 40) }).ToArray();
        return new() { Tick = tick, Units = us, Events = hit.Select(id => new Ev(EvKind.Hit, us[id - 1].Pos, default, id, 99, 5)).ToArray() };
    }
    static bool North(Vector2 p) => Vector2.Distance(p, new(11, 10)) < 3; static bool South(Vector2 p) => Vector2.Distance(p, new(13, 40)) < 3;

    [Fact] public void TheViewNeverGoesBetweenTheTwoHalves()
    {
        var w = new SquadWatch(); var t = new Tuning(); w.See(Split(1), Squad, t); Assert.True(North(w.State.Where), w.State.Where.ToString()); Assert.False(w.State.Hit); Assert.Empty(w.Fires); // most of them are there
        w.See(Split(2, 6), Squad, t); Assert.True(w.State.Hit); Assert.True(South(w.State.Where), w.State.Where.ToString()); Assert.True(South(Assert.Single(w.Fires))); // but that is where they are being hit
    }
    [Fact] public void BothHalvesCanBeInTroubleAtOnceAndTheWorseComesFirst()
    {
        var w = new SquadWatch(); var t = new Tuning(); w.See(Split(1), Squad, t); w.See(Split(2, 1), Squad, t); w.See(Split(3, 5, 6, 7), Squad, t); Assert.Equal(2, w.Fires.Count); Assert.True(South(w.Fires[0])); Assert.True(North(w.Fires[1]));
        // Once nobody has been hit for a while, there is nothing to look at any more.
        for (int i = 4; i < 4 + 8 * World.Rate; i++) w.See(Split(i), Squad, t); Assert.False(w.State.Hit || w.State.Losing); Assert.Empty(w.Fires); Assert.True(North(w.State.Where));
    }
    [Fact] public void WhereItIsLosingCanBeFoundForAsLongAsItSaysSo()
    {
        var w = new SquadWatch(); var t = new Tuning(); w.See(Split(1), Squad, t); int i = 2; for (; i < 40; i++) w.See(Split(i, 5, 6, 7), Squad, t); Assert.True(w.State.Losing);
        int quiet = 0; while (w.State.Losing) { Assert.True(South(w.Fires[0])); Assert.True(South(w.State.Where)); w.See(Split(i++), Squad, t); quiet++; } Assert.True(quiet > SquadWatch.HitFor * World.Rate, "It stopped losing as soon as nobody was hit, so this proves nothing.");
    }
    [Fact] public void InAWholeGameASquadIsCountedFromItsLastFightOn()
    {
        // Two fell in a fight, then nobody was hit for a while, and one new man came. In a whole game the old losses no longer show, in a short fight they do.
        var ever = new HashSet<int>(Squad); var whole = new SquadWatch { Forgets = true }; var short_ = new SquadWatch(); var t = new Tuning(); int i = 1; void See(Frame f) { whole.See(f, ever, t); short_.See(f, ever, t); }
        Frame Without(Frame f, params int[] gone) => new() { Tick = f.Tick, Units = f.Units.Where(u => !gone.Contains(u.Id)).ToArray(), Events = f.Events };
        for (; i < 30; i++) See(Split(i, 6, 7)); See(Without(Split(i++, 5), 6, 7)); Assert.Equal((5, 7), (whole.State.Alive, whole.State.Size)); // still in the fight they fell in
        for (int to = i + (int)(SquadWatch.FightOver * World.Rate) + 2; i < to; i++) See(Without(Split(i), 6, 7)); Assert.Equal((5, 5), (whole.State.Alive, whole.State.Size)); Assert.Equal(1, whole.State.Health, 3); Assert.Equal((5, 7), (short_.State.Alive, short_.State.Size));
        // Losing is measured by who is there now. After a long game it used to take a whole army of losses before the game said so.
        for (int id = 100; id < 160; id++) ever.Add(id); for (int id = 100; id < 160; id++) { var f = Split(i++); See(new() { Tick = f.Tick, Units = [.. f.Units.Take(5), new UnitFrame { Id = id, Kind = UnitKind.Rifle, Hp = 40, MaxHp = 40, Pos = new(11, 10) }], Events = [] }); }
        for (int to = i + (int)(SquadWatch.FightOver * World.Rate) + 2; i < to; i++) See(Without(Split(i), 6, 7)); for (int n = 0; n < 12; n++) See(Without(Split(i++, 1), 6, 7)); Assert.True(whole.State.Losing); Assert.False(short_.State.Losing);
    }
    [Fact] public void TheThickOfACrowdIsItsBiggestClump()
    {
        Assert.Empty(SquadWatch.Thick([])); Assert.Equal(new(3, 4), Assert.Single(SquadWatch.Thick([new(3, 4)])));
        var all = SquadWatch.Thick([new(0, 0), new(30, 0), new(31, 0), new(32, 0), new(1, 0)]); Assert.Equal(2, all.Count); Assert.Equal(31, all[0].X, 3); Assert.Equal(.5f, all[1].X, 3);
    }
}

public class FeelOfTheStarcraftKeysTests
{
    [Fact] public void ViewsAreWhereStarcraftHasThemAndNothingNearThemEndsAFight()
    {
        var k = new KeyMap(); for (int i = 1; i <= 4; i++) foreach (bool ctrl in new[] { false, true }) Assert.Equal("spot" + i, k.Find("F" + (i + 4), ctrl, false, false, KeyWhen.Fight).Id);
        string again = k["restart"]; Assert.Equal("restart", k.Find(again, false, false, false, KeyWhen.Fight).Id); Assert.Null(k.Find(again, true, false, false, KeyWhen.Fight).Id); Assert.Null(k.Find(again, false, true, false, KeyWhen.Fight).Id); Assert.Null(k.Find(again, false, false, true, KeyWhen.Fight).Id);
        k.Put("restart", "Ctrl+Home"); Assert.Equal("restart", k.Find("Home", true, false, false, KeyWhen.Fight).Id); Assert.Null(k.Find("Home", false, false, false, KeyWhen.Fight).Id);
    }
    [Fact] public void AllOfStarcraftsKeysAtOnceClashWithNothing()
    {
        var k = new KeyMap { Changed = new(KeyMap.StarCraft) }; Assert.True(k.IsStarCraft); Assert.False(k.AnyClash, string.Join(", ", KeyMap.Actions.Where(a => k.Clashes(a.Id).Count > 0).Select(a => a.Id))); Assert.False(new KeyMap().IsStarCraft);
        string? At(string key, KeyWhen when = KeyWhen.Fight) => k.Find(key, false, false, false, when).Id; Assert.Equal("patrol", At("P")); Assert.Equal("pause", At("Pause")); Assert.Equal("menu2", At("F10")); Assert.Equal("idle", At("F1", KeyWhen.Fight | KeyWhen.Base)); Assert.Null(At("F1"));
    }
    [Fact] public void AKeyWithoutANameDoesNothing() { var k = new KeyMap(); Assert.Equal("", k["menu2"]); Assert.Null(k.Find("", false, false, false, KeyWhen.Fight).Id); Assert.Empty(k.Clashes("menu2")); Assert.Equal("None", k.Cap("menu2")); }
}
