using System.Numerics; using Macrocraft.Sim; using Xunit;

/// <summary>Random packages and random orders, to find crashes, units leaving the map, and replays that differ from the fight.</summary>
public class RandomPlayTests
{
    static readonly int Seeds = int.Parse(Environment.GetEnvironmentVariable("RANDOM_SEEDS") ?? "2");
    static T Any<T>(Random r, IReadOnlyList<T> all) => all[r.Next(all.Count)];
    static float Value(Random r, RuleText.Info i) => i.Max <= i.Min ? i.Default : i.Min + (i.Max - i.Min) * r.NextSingle();

    /// <summary>Anything the editor or a pasted line of text could make, sensible or not. Parts are often empty.</summary>
    static Package Odd(Random r)
    {
        var p = new Package { Name = $"Odd {r.Next(1000)}" }; UnitKind Kind() => Any(r, Enum.GetValues<UnitKind>());
        foreach (var part in Enum.GetValues<Part>()) for (int n = r.Next(5); n > 0; n--)
        {
            var a = Any(r, Enum.GetValues<Act>()); var rule = RuleGuide.New(a); rule.Value = Value(r, RuleText.Acts[a]); rule.On = r.Next(8) > 0; if (r.Next(3) == 0) rule.Type = Kind(); if (RuleText.CanKeep(a) && r.Next(3) == 0) rule.For = Value(r, RuleText.Keep);
            for (int c = r.Next(3); c > 0; c--) { var k = Any(r, Enum.GetValues<Cond>()); var fresh = RuleGuide.New(k); fresh.Value = Value(r, RuleText.Conds[k]); fresh.Within = 1 + r.NextSingle() * 13; if (r.Next(3) == 0) fresh.Type = Kind(); rule.When.Add(fresh); } p[part].Add(rule);
        }
        return p;
    }

    static Command Order(Random r, World w, Package?[] packs)
    {
        var ours = w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToList(); var ids = ours.Where(_ => r.Next(3) == 0).Append(r.Next(1, 90)).Where(id => w.GetAny(id) is not { Team: 1 }).ToArray(); var at = new Vector2(r.NextSingle() * 70 - 5, r.NextSingle() * 50 - 5);
        if (r.Next(4) == 0) return new(0, OrderKind.Idle, ids, Queue: r.Next(3) == 0, SetsPackage: true, Package: Any(r, packs)); if (r.Next(12) == 0) return new(0, OrderKind.Idle, ids, Group: r.Next(1, 9)); int target = r.Next(3) == 0 ? r.Next(1, 90) : w.Units.Count == 0 ? 0 : Any(r, w.Units).Id;
        return new(0, Any(r, Enum.GetValues<OrderKind>()), ids, at, target, r.Next(3) == 0, Loop: r.Next(6) == 0);
    }

    static string State(World w) => string.Join("\n", w.Units.Select(u => $"{u.Id} {u.Kind} {BitConverter.SingleToInt32Bits(u.Pos.X)} {BitConverter.SingleToInt32Bits(u.Pos.Y)} {BitConverter.SingleToInt32Bits(u.Hp)} {BitConverter.SingleToInt32Bits(u.Facing)} {u.Phase} {u.Order.Kind} {u.Queue.Count} {u.Target} {u.RulePart} {u.RuleIndex} {u.Package?.Name}"));

    static readonly Scenario[] All = [.. Campaign.All, .. Challenges.All];
    public static IEnumerable<object[]> Fights() => All.SelectMany(s => Enumerable.Range(1, Seeds).Select(i => new object[] { s.Id, i }));

    [Theory, MemberData(nameof(Fights))] public void AFightWithRandomOrdersNeverBreaksAndReplaysExactly(string id, int seed)
    {
        var sc = All.First(s => s.Id == id); var r = new Random(seed * 7919 + id.Length); var t = new Tuning(); var w = sc.Build(t.Clone()); var packs = Enumerable.Range(0, 6).Select(_ => Odd(r)).Append(new Package()).Append(null).ToArray(); var was = new List<string> { State(w) }; var rec = new Recording(); rec.Add(w);
        // Some orders are carried out at once, as they are while somebody who took over is planning, and the rest on the next step.
        while (w.Winner < 0 && w.Tick < 900)
        {
            if (r.Next(10) == 0) for (int n = r.Next(1, 4); n > 0; n--) { w.Issue(Order(r, w, packs)); if (r.Next(2) == 0) w.Flush(); }
            // Asking the units what they are thinking must not change what they do.
            w.Watching = r.Next(3) == 0 ? (u, near) => w.Think(u, near, u.Package) : null; w.Step(); was.Add(State(w)); rec.Add(w);
            foreach (var u in w.Units) Assert.True(u.Pos.X >= 0 && u.Pos.Y >= 0 && u.Pos.X <= sc.Width && u.Pos.Y <= sc.Height && float.IsFinite(u.Facing) && float.IsFinite(u.Hp), $"{u.Kind} {u.Id} at {u.Pos}, facing {u.Facing}, health {u.Hp}, tick {w.Tick}");
        }
        Assert.NotEmpty(w.Log);
        foreach (float share in new[] { .3f, .7f, 1 }) { int at = (int)(w.Tick * share); Assert.Equal(was[at], State(World.Rerun(sc, t, w.Log, at))); }
        // What the player is told afterwards has to cope with any fight as well.
        var story = Story.Of(rec, t, w.Winner, w.Protect); Assert.NotEmpty(story.Lines); Assert.All(story.Lines, l => Assert.DoesNotMatch("NaN|∞|-[0-9]|  ", l)); LastTry.Of(rec, _ => -1); for (int i = 0; i < 5; i++) { var at = Story.Action(rec, r.Next(rec.Frames.Count)); Assert.True(float.IsFinite(at.X) && float.IsFinite(at.Y)); }
    }
}
