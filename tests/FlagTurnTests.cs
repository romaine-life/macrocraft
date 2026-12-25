using System.Numerics; using Macrocraft.Sim; using Xunit;
namespace Macrocraft.Tests;

/// <summary>A captain who changes his flag: when he does it, that he can't charge meanwhile, and that rules know nothing of it.</summary>
public class FlagTurnTests
{
    static World Fight(Flag f, bool turns, Package ours, int us = 8, int them = 6)
    {
        var s = new Scenario { Id = "t", Width = 54, Height = 34, TimeLimit = 120, Squads = { new(0, UnitKind.Rifle, us, 12, 17) { Group = 1 }, new(1, UnitKind.Brawler, them, 30, 17) { Captain = f, Turns = turns, Attack = new(10, 17), Package = Packages.Chaser() } } };
        var w = s.Build(new Tuning(), 3, 0, q => q.Team == 0 ? ours : q.Package); foreach (var u in w.Units) u.Hp = 9999; return w;
    }
    static (List<(float At, EvKind Kind, Flag Flag)> Seen, World W) Watch(World w, float seconds, Action<World>? each = null)
    {
        var l = new List<(float, EvKind, Flag)>(); for (int i = 0; i < seconds * 30 && w.Winner < 0; i++) { w.Step(); each?.Invoke(w); foreach (var e in w.Events) if (e.Kind is EvKind.FlagDown or EvKind.FlagUp or EvKind.HornRaised or EvKind.HornBlown) l.Add((w.Time, e.Kind, (Flag)e.Other)); } return (l, w);
    }

    [Fact] public void HeKeepsHisFlagUnlessHeIsOneWhoChangesIt()
    {
        var (seen, w) = Watch(Fight(Flag.Ram, false, Packages.HoldTheLine()), 40); Assert.Contains(seen, e => e.Kind == EvKind.HornBlown); Assert.DoesNotContain(seen, e => e.Kind is EvKind.FlagDown or EvKind.FlagUp); Assert.Equal(Flag.Ram, w.Horns[0].Flag);
    }
    [Fact] public void AfterAChargeTheOtherFlagGoesUpWhileHisMenAreWornOut()
    {
        float end = -1; bool worn = false; var (seen, _) = Watch(Fight(Flag.Ram, true, Packages.HoldTheLine()), 14, w => { if (end < 0 && w.Events.Any(e => e.Kind == EvKind.FlagUp)) { end = w.Time; worn = w.Horns[0].Men.All(m => m.Worn > 0); } });
        int blown = seen.FindIndex(e => e.Kind == EvKind.HornBlown), down = seen.FindIndex(e => e.Kind == EvKind.FlagDown), up = seen.FindIndex(e => e.Kind == EvKind.FlagUp); Assert.True(blown >= 0 && down > blown && up > down); Assert.Equal(Flag.Ram, seen[down].Flag); Assert.Equal(Flag.Hound, seen[up].Flag); Assert.True(worn, "the other flag has to be up before they have their breath back");
    }
    [Fact] public void WithoutAChanceToChargeHeChangesItAsWell()
    {
        // They hold their ground in front of a hound, and he can only wait.
        var (seen, _) = Watch(Fight(Flag.Hound, true, Packages.HoldTheLine()), 14); Assert.Equal(EvKind.FlagDown, seen[0].Kind); Assert.Equal((EvKind.FlagUp, Flag.Ram), (seen[1].Kind, seen[1].Flag)); Assert.Equal(EvKind.HornRaised, seen[2].Kind);
        var t = new Tuning(); Assert.True(seen[2].At - seen[1].At >= t.HornPatience - .1f, "he watches first, so there is time to answer the new flag");
    }
    [Fact] public void NoHornSoundsWhileTheFlagIsDown()
    {
        var (seen, _) = Watch(Fight(Flag.Hound, true, Packages.Kite()), 60); bool down = false; Assert.True(seen.Count(e => e.Kind == EvKind.FlagUp) >= 3);
        foreach (var e in seen) { if (e.Kind == EvKind.FlagDown) down = true; else if (e.Kind == EvKind.FlagUp) down = false; else Assert.False(down, $"{e.Kind} at {e.At:0.0} with the flag down"); }
    }
    /// <summary>Second thoughts is about nothing else: whoever answers each flag wins, and one package from start to finish does not.</summary>
    [Fact] public void OnlyWhoeverReadsHimWinsSecondThoughts()
    {
        var s = Challenges.All.First(x => x.Id == "second-thoughts"); int Wins(ChallengeSolutions.Step[] steps) => Enumerable.Range(1, 16).AsParallel().WithDegreeOfParallelism(4).Count(i => ChallengeSolutions.Run(s, steps, (ulong)i, .5f).Winner == 0);
        Assert.InRange(Wins(ChallengeSolutions.For[s.Id]), 13, 16); foreach (var p in s.Given) Assert.InRange(Wins([new(0, 1, p)]), 0, 4);
    }
    [Fact] public void InEndlessItBeginsWithALaterRound()
    {
        for (int seed = 0; seed < 6; seed++) for (int round = 1; round <= 14; round++) { var run = EndlessRun.New(0, seed); run.Round = round; Assert.Equal(round >= EndlessRun.Changing, run.Fight(new Tuning()).Squads.Any(q => q.Turns)); }
    }
    [Fact] public void YourOwnCaptainNeverChangesHis()
    {
        var s = new Scenario { Id = "t", Width = 54, Height = 34, Squads = { new(0, UnitKind.Brawler, 6, 12, 17) { Captain = Flag.Own, Turns = true }, new(1, UnitKind.Rifle, 6, 26, 17) } }; Assert.False(s.Build(new Tuning()).Horns[0].Turns);
    }
}
