using System.Numerics; using Macrocraft.Sim; using Xunit;

/// <summary>The camera shows where a fight was decided, so that place has to be the right one.</summary>
public class EndingTests
{
    /// <summary>Plays without a single order, as on screen: every step is recorded, and the question is asked on the step that decides it.</summary>
    static (World W, Recording Rec, Ending? At) Play(Scenario s, Action<World>? each = null)
    {
        var w = s.Build(new Tuning()); var rec = new Recording(); rec.Add(w); for (int i = 0; i < 400 * World.Rate && w.Winner < 0; i++) { each?.Invoke(w); w.Step(); rec.Add(w); }
        Assert.True(w.Winner >= 0, "It never ended"); return (w, rec, w.EndedAt(rec));
    }
    static Scenario Table(params Squad[] squads) { var s = new Scenario { Width = 50, Height = 30 }; foreach (var q in squads) s.Squads.Add(q); return s; }
    static void Near(Vector2 want, Ending? got, float within = .01f, bool goal = true) { Assert.NotNull(got); Assert.True(Vector2.Distance(want, got.Value.At) <= within, $"Expected {want}, got {got}"); Assert.Equal(goal, got.Value.Goal); }
    static Squad Mine(float x, float y, int n = 1) => new(0, UnitKind.Rifle, n, x, y); static Squad Theirs(float x, float y, int n = 1) => new(1, UnitKind.Rifle, n, x, y);

    [Fact] public void TheGateSomebodyGotThrough()
    {
        // The other gate is nearer to where the player's own unit stands, and stays shut.
        var s = Table(Mine(45, 3), new(1, UnitKind.Runner, 1, 20, 15) { Attack = new(1, 15), Package = Packages.Raider(3.5f) }); s.Gates = [new(48, 0, 2, 8), new(0, 10, 2, 10)]; var (w, _, at) = Play(s);
        Assert.Equal(1, w.Winner); Assert.Single(w.Through); Near(new(1, 15), at);
    }

    [Fact] public void TheEndOfTheRoadARunawayTook()
    {
        var s = Table(Mine(5, 3), new(1, UnitKind.Worker, 1, 30, 15) { March = [new(44, 27)] }); var (w, _, at) = Play(s); Assert.Equal(1, w.Winner); Near(new(44, 27), at, World.ExitSize + .5f);
    }

    [Fact] public void HomeForWhoeverWasWalkedThere()
    {
        var s = Table(Mine(5, 3), new(0, UnitKind.Worker, 1, 30, 15) { March = [new(44, 27)], Porter = true }, Theirs(48, 2)); s.BringHome = 1; var (w, _, at) = Play(s); Assert.Equal(0, w.Winner); Near(new(44, 27), at, World.ExitSize + .5f);
    }

    [Fact] public void WhereTheOneToKeepAliveFell()
    {
        var s = Table(Mine(5, 3, 3), new(0, UnitKind.Rifle, 1, 40, 25) { Protect = true }, Theirs(45, 25, 5)); s.SurviveFor = 60; var (w, rec, at) = Play(s); Assert.Equal(1, w.Winner); Assert.Contains(w.Units, u => u.Team == 0);
        Near(rec.Frames[^2].Units.Single(u => u.Id == w.Protect).Pos, at, .5f);
    }

    [Fact] public void WhoeverStillStoodWhenTimeRanOut()
    {
        // Five in one corner and a straggler in another: the camera goes to the five.
        var s = Table(Mine(3, 3), Theirs(45, 26, 5), Theirs(46, 2)); s.TimeLimit = 2; var (w, _, at) = Play(s, w => { foreach (var u in w.Units) u.Order = default; }); Assert.Equal(1, w.Winner); Near(new(45, 26), at, 4);
    }

    [Fact] public void TheRingThatWasHeld()
    {
        var s = Table(Mine(25, 15, 4), Theirs(48, 28)); s.Spots = [new(25, 15)]; s.HoldFor = 2; s.TimeLimit = 60; var (w, _, at) = Play(s); Assert.Equal(0, w.Winner); Near(new(25, 15), at);
    }

    [Fact] public void OtherwiseTheLastOneToFall()
    {
        foreach (var (mine, theirs) in new[] { (6, 1), (1, 6) })
        {
            var (w, rec, at) = Play(Table(Mine(20, 15, mine), Theirs(26, 15, theirs))); int lost = mine > theirs ? 1 : 0; Assert.Equal(1 - lost, w.Winner);
            Near(rec.Frames[^2].Units.Single(u => u.Team == lost).Pos, at, .5f, goal: false);
        }
    }

    /// <summary>In every fight there is, lost by doing nothing, the place named has something to show: a gate, the ring, somebody who has just left or died, or an enemy still standing.</summary>
    [Fact] public void EveryFightLostByDoingNothingEndsSomewhereWorthSeeing()
    {
        var bad = new List<string>();
        Parallel.ForEach(Campaign.All.Concat(Challenges.All), new() { MaxDegreeOfParallelism = Environment.ProcessorCount }, s =>
        {
            var (w, rec, at) = Play(s); if (at?.At is not { } p) return; var was = rec.Frames[^2].Units; var now = rec.Frames[^1];
            bool shown = s.Gates.Any(g => g.Middle == p) || s.Spots.Any(x => x == p) || now.Events.Any(e => e.Kind == EvKind.Death && Vector2.Distance(e.A, p) < 1) || was.Any(u => Vector2.Distance(u.Pos, p) < 6 && (u.Team == 1 || u.Id == w.Protect || now.Units.All(x => x.Id != u.Id)));
            if (!shown || p.X < 0 || p.Y < 0 || p.X > s.Width || p.Y > s.Height) lock (bad) bad.Add($"{s.Id}: {p}, winner {w.Winner}, at {w.Time:0.0}");
        });
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }
}
