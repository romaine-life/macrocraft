using System.Numerics; using System.Text.Json; using Macrocraft.Sim; using Xunit;
namespace Macrocraft.Tests;

public class EndlessTests
{
    static readonly Tuning T = new();

    [Fact] public void TheDeadStayDeadAndTheRestAreHealed()
    {
        var run = EndlessRun.New(0); int Had(UnitKind k) => EndlessRun.Starts[0].Army.Single(a => a.Kind == k).Count; var w = run.Fight(T).Build(T); var mine = w.Units.Where(u => u.Team == 0).ToList(); Assert.Equal(EndlessRun.Starts[0].Army.Sum(a => a.Count), mine.Count);
        foreach (var u in mine.Where(u => u.Kind == UnitKind.Rifle).Take(4)) w.Units.Remove(u); mine[^1].Hp = 1; run.Begin(); run.Win(w); run.Take(2, T);
        Assert.Equal(2, run.Round); Assert.Equal(Had(UnitKind.Rifle) - 4, run.Army.Single(a => a.Kind == UnitKind.Rifle).Count); Assert.Equal(Had(UnitKind.Shieldbearer), run.Army.Single(a => a.Kind == UnitKind.Shieldbearer).Count);
        var next = run.Fight(T).Build(T); Assert.All(next.Units.Where(u => u.Team == 0), u => Assert.Equal(1, u.HpShare, 3)); Assert.Equal(run.Army.Sum(a => a.Count), next.Units.Count(u => u.Team == 0));
    }
    [Fact] public void WhoeverIsPickedJoinsOnce()
    {
        var run = EndlessRun.New(0); var w = run.Fight(T).Build(T); run.Begin(); run.Win(w); Assert.True(run.Owed); var offer = run.Offers(T)[0]; int before = run.Army.Sum(a => a.Count);
        run.Take(0, T); run.Take(0, T); Assert.False(run.Owed); Assert.Equal(before + offer.Sum(o => o.Count), run.Army.Sum(a => a.Count));
    }
    [Fact] public void ThreeLossesEndTheRunAndLeavingCounts()
    {
        var run = EndlessRun.New(1); run.Begin(); Assert.Equal(2, run.Tries); run.Begin(); Assert.False(run.Over); run.Begin(); Assert.True(run.Over); Assert.Equal(0, run.Beaten);
        // Winning on the last try saves the run.
        run = EndlessRun.New(1); run.Begin(); run.Begin(); var w = run.Fight(T).Build(T); run.Begin(); run.Win(w); Assert.Equal(1, run.Tries); Assert.Equal(1, run.Beaten);
    }
    [Fact] public void EveryFifthRoundGivesATryBack()
    {
        var run = EndlessRun.New(0); run.Begin(); while (run.Round <= 5) { int had = run.Tries, round = run.Round; var w = run.Fight(T).Build(T); run.Begin(); run.Win(w); Assert.Equal(round == 5 ? had + 1 : had, run.Tries); run.Take(0, T); }
        Assert.Equal(EndlessRun.MaxTries, run.Tries); var last = run.Fight(T).Build(T); run.Begin(); run.Win(last); Assert.Equal(EndlessRun.MaxTries, run.Tries);
    }
    [Fact] public void ARunSurvivesTheSaveFile()
    {
        var run = EndlessRun.New(2); run.Begin(); run.Win(run.Fight(T).Build(T)); var back = JsonSerializer.Deserialize<EndlessRun>(JsonSerializer.Serialize(run))!;
        Assert.Equal(run.Round, back.Round); Assert.Equal(run.Tries, back.Tries); Assert.Equal(run.Army, back.Army); Assert.True(back.Owed); Assert.Equal(run.Offers(T).Select(Troop.List), back.Offers(T).Select(Troop.List));
    }
    static List<(float At, Flag Flag)> Raised(EndlessRun run) => run.Fight(T).Squads.Where(q => q.Captain != Flag.None).Select(q => (q.At, q.Captain)).ToList();
    [Fact] public void TheFlagsStayPutUntilTheClockStartsAndChangeWithTheNextTry()
    {
        // What the page between the rounds is made from and what is then fought are one and the same.
        var run = EndlessRun.New(0, 5); Assert.NotEmpty(Raised(run)); Assert.Equal(Raised(run), Raised(run)); var back = JsonSerializer.Deserialize<EndlessRun>(JsonSerializer.Serialize(run))!; Assert.Equal(Raised(run), Raised(back));
        var seen = new HashSet<Flag>(); for (int i = 0; i < 20; i++) { seen.Add(Raised(run)[0].Flag); run.Fought++; } Assert.Equal(2, seen.Count);
        int fought = run.Fought; run.Begin(); Assert.Equal(fought + 1, run.Fought); back = JsonSerializer.Deserialize<EndlessRun>(JsonSerializer.Serialize(run))!; Assert.Equal(run.Fought, back.Fought); Assert.Equal(run.Seed, back.Seed);
    }
    [Fact] public void EveryRoundHasAFlagAndWhoeverComesTogetherFollowsOne()
    {
        bool mixed = false;
        for (int seed = 0; seed < 12; seed++) for (int round = 1; round <= 20; round++)
        {
            var run = EndlessRun.New(0, seed); run.Round = round; var s = run.Fight(T); var raised = Raised(run); Assert.NotEmpty(raised); Assert.DoesNotContain(s.Squads, q => q.Team == 0 && (q.Captain != Flag.None || q.Band != 0));
            Assert.Equal(raised.Count, s.Squads.Where(q => q.Band > 0).Select(q => q.Band).Distinct().Count()); Assert.Equal(raised.Count, s.Build(T).Horns.Count(h => h.Flag != Flag.None && h.Captain != 0) + s.Squads.Where(q => q.Captain != Flag.None && q.At > 0).Count());
            if (round < EndlessRun.Mixed) Assert.Single(raised.Select(r => r.Flag).Distinct()); else mixed |= raised.Select(r => r.Flag).Distinct().Count() > 1;
        }
        Assert.True(mixed);
    }
    [Fact] public void EveryRoundIsSoundAndBiggerThanTheOneBefore()
    {
        float last = 0;
        for (int round = 1; round <= 40; round++)
        {
            var run = EndlessRun.New(round % 3); run.Round = round; run.Army = [new(UnitKind.Rifle, 12 + round), new(UnitKind.Brawler, 4 + round), new(UnitKind.Shieldbearer, 6), new(UnitKind.Lobber, 4), new(UnitKind.Runner, 8), new(UnitKind.Medic, 3), new(UnitKind.Keg, 6), new(UnitKind.Harpooner, 3), new(UnitKind.Jammer, 1)];
            var s = run.Fight(T); Assert.Equal("endless", s.Id); Assert.StartsWith($"Round {round}: ", s.Title); Assert.NotEmpty(s.Brief); Assert.NotEmpty(s.Hint); Assert.DoesNotContain(EndlessRounds.Enemies(s), e => e.Count <= 0);
            // Nobody starts, arrives or is sent inside a wall or off the ground.
            var map = new Map(s.Width, s.Height, s.Walls); foreach (var q in s.Squads) { Assert.True(q.X > 0 && q.Y > 0 && q.X < s.Width && q.Y < s.Height, $"{s.Title}: {q.Kind} at {q.X},{q.Y}"); if (q.Attack is { } a) Assert.False(s.Walls.Any(w => a.X > w.X && a.X < w.X + w.W && a.Y > w.Y && a.Y < w.Y + w.H), $"{s.Title}: {q.Kind} sent into a wall"); }
            var world = s.Build(T); while (world.Tick < 60) world.Step(); Assert.All(world.Units, u => Assert.True(u.Pos.X > 0 && u.Pos.Y > 0 && u.Pos.X < s.Width && u.Pos.Y < s.Height && !s.Walls.Any(w => u.Pos.X > w.X + .05f && u.Pos.X < w.X + w.W - .05f && u.Pos.Y > w.Y + .05f && u.Pos.Y < w.Y + w.H - .05f), $"{s.Title}: {u.Kind} at {u.Pos}"));
            float worth = EndlessRounds.Enemies(s).Sum(e => T[e.Kind].Cost * e.Count); Assert.True(worth > last * .97f, $"{s.Title} is worth {worth}, the one before {last}"); last = worth;
        }
    }
    [Fact] public void ABigArmyFitsBehindItsFrontLine()
    {
        var run = EndlessRun.New(0); run.Army = [new(UnitKind.Rifle, 34), new(UnitKind.Brawler, 14), new(UnitKind.Shieldbearer, 9), new(UnitKind.Lobber, 9), new(UnitKind.Runner, 12), new(UnitKind.Medic, 5), new(UnitKind.Harpooner, 6), new(UnitKind.Keg, 15), new(UnitKind.Jammer, 3)];
        for (int round = 1; round <= 10; round++)
        {
            run.Round = round; var s = run.Fight(T); var w = s.Build(T); var mine = w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).ToList(); Assert.Equal(107, mine.Count);
            Assert.All(mine, u => { Assert.True(u.Pos.X > .3f && u.Pos.Y > .3f && u.Pos.Y < s.Height - .3f, $"{s.Title}: {u.Kind} at {u.Pos}"); Assert.True(u.Pos.X < s.Muster.X + .6f, $"{s.Title}: {u.Kind} in front of the line"); });
            Assert.True(mine.Where(u => u.Kind == UnitKind.Shieldbearer).Min(u => u.Pos.X) > mine.Where(u => u.Kind == UnitKind.Lobber).Max(u => u.Pos.X), "the lobbers stand in front of the shields");
        }
    }
    [Fact] public void ASquadKeepsItsNumberFromRoundToRound()
    {
        var run = EndlessRun.New(0); run.Army = Enum.GetValues<UnitKind>().Where(k => k.IsSoldier() && k != UnitKind.Decoy).Select(k => new Troop(k, 2)).ToList();
        for (int round = 1; round <= 10; round++) { run.Round = round; var groups = run.Fight(T).Squads.Where(q => q.Team == 0 && q.Group > 0).ToList(); Assert.All(groups, q => Assert.Equal(EndlessRun.Number(q.Kind), q.Group)); Assert.Equal(groups.Count, groups.Select(q => q.Group).Distinct().Count()); }
    }

    [Fact] public void MoreJoinWhenNoEnemyHornWasBlown()
    {
        var run = EndlessRun.New(0, 3); var w = run.Fight(T).Build(T); Assert.Contains(w.Horns, h => h.Team == 1); int Offered(bool blown) { foreach (var h in w.Horns) h.Blown = blown ? 1 : 0; var r = EndlessRun.New(0, 3); r.Begin(); r.Win(w); Assert.Equal(!blown, r.Quiet); int n = r.Offers(T).Sum(o => o.Sum(x => x.Count)); r.Take(0, T); Assert.False(r.Quiet); return n; }
        Assert.True(Offered(false) > Offered(true));
    }
}
