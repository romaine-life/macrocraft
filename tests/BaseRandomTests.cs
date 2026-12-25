using System.Numerics; using Macrocraft.Sim; using Xunit;
/// <summary>A whole game in which the player presses every button of the base at random. Nothing may break, no mineral may get lost, and the replay is the same game.</summary>
public class BaseRandomTests
{
    static T Any<T>(Random r, IReadOnlyList<T> from) => from[r.Next(from.Count)];
    static string State(World w) => string.Join("\n", w.Units.Select(u => $"{u.Id} {u.Kind} {BitConverter.SingleToInt32Bits(u.Pos.X)} {BitConverter.SingleToInt32Bits(u.Pos.Y)} {BitConverter.SingleToInt32Bits(u.Hp)} {u.Job} {u.Order.Kind} {u.Queue.Count} {u.Making.Count} {u.BuildLeft}")) + $"\n{w.Minerals[0]} {w.Minerals[1]}";

    static Command Order(Random r, World w, List<BuildPlan> plans)
    {
        var ours = w.Units.Where(u => u.Team == 0).ToList(); int[] Some(bool building, int oneIn) => ours.Where(u => u.S.Building == building && r.Next(oneIn) == 0).Select(u => u.Id).ToArray(); var home = Skirmish.Home + new Vector2(r.NextSingle() * 44 - 20, r.NextSingle() * 30 - 15); bool shift = r.Next(2) == 0;
        if (r.Next(40) == 0) return new(0, OrderKind.Idle, [], Plan: Any(r, plans).Clone(), StandingOn: r.Next(3) > 0);
        return r.Next(9) switch
        {
            0 or 1 => new(0, OrderKind.Idle, Some(false, 5), w.FindSpot(UnitKind.Tower, 0, Place.Spot, home) ?? home, Queue: shift, Build: Any(r, World.Buildings)),
            2 or 3 => new(0, OrderKind.Idle, Some(true, 2), Train: Any(r, World.Trainable)), 4 => new(0, OrderKind.Idle, Some(true, 3), Cancel: true), 5 => new(0, OrderKind.Idle, Some(true, 2), Overtime: true, Learn: r.Next(3) == 0 ? Any(r, Enum.GetValues<Doctrine>()) : null),
            6 => new(0, OrderKind.Move, Some(false, 3), Any(r, w.MineralNodes), Queue: shift), 7 when ours.Any(u => !u.Ready) => new(0, OrderKind.Move, Some(false, 3), Any(r, ours.Where(u => !u.Ready).ToList()).Pos, Queue: shift), _ => new(0, Any(r, [OrderKind.Idle, OrderKind.Move, OrderKind.Hold, OrderKind.Attack]), Some(false, 3), home, Queue: shift),
        };
    }

    /// <summary>In the ninth a worker falls late in a step, right after a site of his was paid for. RANDOM_SEEDS=60 plays the first sixty instead.</summary>
    public static IEnumerable<object[]> Games() => (int.TryParse(Environment.GetEnvironmentVariable("RANDOM_SEEDS"), out int n) ? Enumerable.Range(1, n) : [1, 2, 3, 4, 9]).Select(i => new object[] { i });
    [Theory, MemberData(nameof(Games))] public void NoMineralIsLostWhateverThePlayerDoes(int seed)
    {
        var r = new Random(seed * 7919); var plans = Skirmish.ForPlayer().Append(new BuildPlan()).ToList(); var sc = Skirmish.Make(Skirmish.Enemy(Any(r, Enum.GetValues<Level>()), Any(r, Enum.GetValues<Opening>())), "random"); sc.StartMinerals = 600; var t = new Tuning(); var w = sc.Build(t.Clone()); var was = new List<string> { State(w) };
        while (w.Winner < 0 && w.Tick < 150 * World.Rate)
        {
            if (r.Next(12) == 0) for (int n = r.Next(1, 4); n > 0; n--) { w.Issue(Order(r, w, plans)); if (r.Next(2) == 0) w.Flush(); } w.Step(); was.Add(State(w));
            for (int team = 0; team < 2; team++)
            {
                var s = w.Bases[team]; string when = $"side {team}, tick {w.Tick}"; Assert.True(w.Minerals[team] >= 0, when); Assert.True(MathF.Abs(sc.StartMinerals + s.Mined - s.Spent - w.Minerals[team]) < .5f, $"{when}: {sc.StartMinerals} + {s.Mined} - {s.Spent} is not {w.Minerals[team]}");
                // Everything that is paid for has somebody who will put it up. If he fell in this very step, the money comes back in the next one.
                foreach (var p in s.Plots) Assert.True(w.Get(p.Worker) is { } u ? u.Plot == p || u.Queue.Any(o => o.Kind == OrderKind.Build && o.Target == p.Id) : w.Events.Any(e => e.Kind == EvKind.Death && e.Unit == p.Worker), when); foreach (var u in w.Units) if (u.Plot != null && u.Team == team) Assert.Contains(u.Plot, s.Plots);
            }
        }
        foreach (float share in new[] { .4f, 1 }) { int at = (int)(w.Tick * share); Assert.Equal(was[at], State(World.Rerun(sc, t, w.Log, at))); }
    }
}
