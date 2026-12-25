using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

/// <summary>Neither side may gain anything from its colour, from standing on the left, or from being listed first.</summary>
public class FairnessTests(ITestOutputHelper log)
{
    static readonly Tuning T = new(); static readonly int Starts = int.Parse(Environment.GetEnvironmentVariable("FAIR_STARTS") ?? "100");
    /// <summary>FAIR_ONLY picks the fights with that in their name.</summary>
    public static IEnumerable<object[]> Kinds() => All().Where(k => ((string)k[0]).Contains(Environment.GetEnvironmentVariable("FAIR_ONLY") ?? ""));
    static IEnumerable<object[]> All() => [["rifles", UnitKind.Rifle, null!], ["kiting rifles", UnitKind.Rifle, Packages.Kite()], ["pressing rifles", UnitKind.Rifle, Packages.Press()], ["brawlers", UnitKind.Brawler, null!], ["encircling brawlers", UnitKind.Brawler, Packages.Encircle()], ["runners", UnitKind.Runner, Packages.Chaser()], ["lobbers", UnitKind.Lobber, Packages.Gunner()], ["harpooners", UnitKind.Harpooner, Packages.HookAndHaul()], ["fishers", UnitKind.Harpooner, Packages.Fisher()], ["rifles who help each other", UnitKind.Rifle, new Package { Attack = { new(Act.AimAttackers), new(Act.AimNearest), new(Act.Shoot) } }], ["rifles who share targets", UnitKind.Rifle, new Package { Attack = { new(Act.AimShared) { Value = 3 }, new(Act.AimNearest), new(Act.Shoot) } }]];

    /// <summary>Two squads A and B, each a little out of place in its own way. Returns whether A won, or null for a draw.</summary>
    static bool? AWins(UnitKind k, Package? p, int start, bool aIsRed, bool aOnRight, bool aListedLast)
    {
        var r = new Random(start); Vector2[] Spots() => Enumerable.Range(0, 8).Select(i => new Vector2(14 - i / 4 * 1.1f + r.NextSingle() - .5f, 15 + (i % 4 - 1.5f) * 1.1f + r.NextSingle() - .5f)).ToArray(); var a = Spots(); var b = Spots(); float lead = r.NextSingle();
        var w = new World(new Map(48, 30), T, (ulong)start + 1) { TimeLimit = 60 }; var ids = new List<int>[2];
        foreach (bool isA in aListedLast ? new[] { false, true } : [true, false])
        {
            int team = isA == aIsRed ? 1 : 0; bool right = isA == aOnRight; ids[team] = (isA ? a : b).Select(s => w.Spawn(k, team, right ? new(48 - s.X, s.Y) : s, p, right ? MathF.PI : 0).Id).ToList();
        }
        void Go(bool isA) { int team = isA == aIsRed ? 1 : 0; bool right = isA == aOnRight; w.Issue(new(team, OrderKind.Attack, ids[team].ToArray(), new(right ? 14 : 34, 15))); }
        Go(true); for (int i = 0; i < lead * 15; i++) w.Step(); Go(false); while (w.Winner < 0) w.Step();
        int mine = w.Units.Count(u => u.Team == (aIsRed ? 1 : 0)), theirs = w.Units.Count - mine; return mine > 0 == theirs > 0 ? null : mine > 0;
    }

    [Theory, MemberData(nameof(Kinds))] public void AMirroredFightIsFair(string name, UnitKind k, Package? p)
    {
        // Every start is played all eight ways round, so luck cancels out and only a real advantage is left.
        var sum = new double[3]; var squares = new double[3]; object gate = new();
        Parallel.For(0, Starts, new ParallelOptions { MaxDegreeOfParallelism = 4 }, s =>
        {
            var d = new int[3]; for (int v = 0; v < 8; v++) if (AWins(k, p, s, (v & 1) != 0, (v & 2) != 0, (v & 4) != 0) is { } won) for (int f = 0; f < 3; f++) d[f] += won == ((v >> f & 1) != 0) ? 1 : -1;
            lock (gate) for (int f = 0; f < 3; f++) { sum[f] += d[f]; squares[f] += d[f] * d[f]; }
        });
        string[] what = ["red", "the right side", "being listed last"]; for (int f = 0; f < 3; f++) log.WriteLine($"{name}: {what[f]} wins {50 + sum[f] / Starts / 8 * 50:0.0}% (chance alone: 50 ± {Math.Sqrt(squares[f]) / Starts / 8 * 50:0.0})");
        for (int f = 0; f < 3; f++) Assert.True(Math.Abs(sum[f]) <= 3.5 * Math.Sqrt(Math.Max(1, squares[f])), $"{what[f]} is an advantage: {50 + sum[f] / Starts / 8 * 50:0.0}%");
    }
}
