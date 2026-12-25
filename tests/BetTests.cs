using System.Numerics; using Macrocraft.Sim; using Xunit;

/// <summary>Dodge or hold: the jump that saves one squad kills the other, and halfway along it is the other way round.</summary>
public class BetTests
{
    static readonly Tuning T = new(); static Scenario Bet => Campaign.All.First(s => s.Id == "the-bet");
    static Package Remembers() { var p = Packages.AlwaysDodge(); p.Reflexes[0].When.Add(new(Cond.EnemyAimedStraightInARow, 1)); return p; }

    /// <summary>How many of twelve slightly shifted copies are won when each squad is sent along its own side of the walls. It changes to its second package some time after the first guns on its side are gone, or by an order given at the start.</summary>
    static int Won(Package? north, Package? south, Package? northThen, Package? southThen, float after = .6f, bool queued = false) => Enumerable.Range(1, 12).AsParallel().Count(seed =>
    {
        var s = Bet; var w = s.Build(T, (ulong)seed, .4f, q => q.Team == 0 ? null : q.Package); var gone = new float[3];
        foreach (int g in new[] { 1, 2 })
        {
            var ids = w.StartGroups[g].ToArray(); float y = w.Get(ids[4])!.Pos.Y; void Send(float x, bool then) => w.Issue(new(0, OrderKind.Attack, ids, new(x, y), Queue: then));
            w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: g == 1 ? north : south)); Send(queued ? 27 : s.Width - 4, false);
            if (queued) { w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: g == 1 ? northThen : southThen, Queue: true)); Send(s.Width - 4, true); }
        }
        while (w.Winner < 0)
        {
            foreach (int g in new[] { 1, 2 })
            {
                bool Mine(Unit u) => u.Team == 1 && u.Start.X < s.Width / 2 && u.Start.Y < s.Height / 2 == (g == 1); if (queued || gone[g] < 0 || w.Units.Any(Mine)) continue;
                if (gone[g] == 0) gone[g] = w.Time; if (w.Time >= gone[g] + after) { gone[g] = -1; w.Issue(new(0, OrderKind.Idle, w.StartGroups[g].ToArray(), SetsPackage: true, Package: g == 1 ? northThen : southThen)); }
            }
            w.Step();
        }
        return w.Winner == 0;
    });
    static int All(Package? p) => Won(p, p, p, p);

    [Fact] public void OnePackageForEverybodyLoses()
    {
        // Rules that go by their last shells hear about both sides at once, so they are wrong on one of them.
        foreach (var p in new[] { null, Packages.AlwaysDodge(), Packages.NeverDodge(), Packages.Sidestep(), Packages.Press(), Packages.Kite(), Remembers() }) Assert.InRange(All(p), 0, 1);
    }

    [Fact] public void TheRightPackageForEachSquadIsWrongHalfway()
    {
        Package a = Packages.AlwaysDodge(), n = Packages.NeverDodge(); Assert.InRange(Won(a, n, a, n), 0, 1); Assert.InRange(Won(n, a, n, a), 0, 1); Assert.InRange(Won(n, a, a, n), 0, 1);
    }

    [Fact] public void ChangingBothInTimeWins()
    {
        Package a = Packages.AlwaysDodge(), n = Packages.NeverDodge();
        Assert.InRange(Won(a, n, n, a), 9, 12); Assert.InRange(Won(a, n, n, a, 1.5f), 9, 12);
        Assert.InRange(Won(a, n, n, a, queued: true), 8, 12); // all of it ordered before the first shell
        Assert.InRange(Won(a, null, null, a), 8, 12); // no package at all does as well as Never dodge
    }

    [Fact] public void GuessersExpectSomebodyWhoComesCloserToJumpBack()
    {
        Shell Fire(float value, Vector2 to)
        {
            var w = new World(new Map(60, 40, []), new Tuning()) { TimeLimit = 99 }; w.Spawn(UnitKind.Lobber, 0, new(20, 20), new() { Attack = { new(Act.ShootAhead) { Value = value } }, AloneWithin = Packages.Guesser().AloneWithin }); var f = w.Spawn(UnitKind.Rifle, 1, new(32, 20), null);
            w.Issue(new(1, OrderKind.Move, [f.Id], to)); while (w.Shells.Count == 0) { Assert.True(w.Time < 20, "the lobber never fires"); w.Step(); } return w.Shells[0];
        }
        var guess = Fire(1, new(22, 20)); Assert.True(guess.Ahead && guess.Impact.X > guess.VictimAt.X + 2);
        var lead = Fire(0, new(22, 20)); Assert.True(lead.Ahead && lead.Impact.X < lead.VictimAt.X - 2);
        Assert.True(Fire(1, new(30, 38)) is var across && across.Impact.Y > across.VictimAt.Y + 1); // somebody who walks past is led by both
    }
}
