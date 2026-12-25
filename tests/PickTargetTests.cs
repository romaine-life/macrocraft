using System.Numerics; using Macrocraft.Sim; using Xunit;
/// <summary>Fight 6. The package it hands out goes for the wrong kind and only just fails. One changed word wins it, and so does a rule that walks round the wall.</summary>
public class PickTargetTests
{
    static readonly Scenario S = Campaign.All.First(s => s.Id == "pick-your-target");
    static readonly Package Round = new() { Name = "Round the wall", Attack = { new(Act.AimNearest), new(Act.Flank), new(Act.Shoot) } };

    /// <summary>Press for the rifles and one package or another for the runners, both sent in at once.</summary>
    static Solutions.Step[] Runners(Package p) => [new(0, 1, Packages.Press(), new(29, 17)), new(0, 2, p, new(33, 17))];
    static int Wins(Package p) { int won = 0; Parallel.For(1, 25, i => { if (Solutions.Run(S, (ulong)i, .4f, null, Runners(p)).Winner == 0) Interlocked.Increment(ref won); }); return won; }

    [Fact] public void ThePackageHandedOutOnlyJustFails()
    {
        var w = Solutions.Run(S, 1, 0, null, Runners(Packages.ShieldBreaker())); Assert.Equal(1, w.Winner); Assert.InRange(w.Units.Count(u => u.Team == 1), 1, 4); Assert.DoesNotContain(w.Units, u => u.Team == 1 && u.Kind != UnitKind.Shieldbearer);
        Assert.InRange(Wins(Packages.ShieldBreaker()), 0, 5);
    }
    [Fact] public void OneWordWins() => Assert.InRange(Wins(Solutions.OneWord), 20, 24);
    [Fact] public void SoDoesWalkingRoundTheWall() => Assert.InRange(Wins(Round), 15, 24);

    /// <summary>However late the orders come, the card never blames the rifles for hitting rifles, and whenever it gives the lesson it has just named the runners or both squads.</summary>
    [Theory, InlineData(0, 0), InlineData(.4f, .5f), InlineData(.4f, 1.3f), InlineData(1.1f, 1.3f)] public void TheCardNamesTheRunnersAndWhomTheyWentFor(float first, float then)
    {
        var film = new Recording(); film.Add(S.Build(new Tuning(), 1, 0)); var w = Solutions.Run(S, 1, 0, null, Runners(Packages.ShieldBreaker()).Select((x, i) => x with { At = first + i * then }).ToArray(), null, film.Add); if (w.Winner == 0) return; // Now and then it just makes it.
        var card = new Inquest(S, w.T, w.Log, film, film.Frames.Count - 1, S.Given).Hold(); string said = string.Join(" ", card.Lines); Assert.DoesNotContain("hits into rifles", said);
        if (first + then == 0) Assert.StartsWith("Squad 2's Shield breaker put 100% of its hits into shieldbearers", card.Cause?.Text); if (card.Advice != null) Assert.False(card.Cause!.Text.StartsWith("Squad 1"), card.Cause.Text);
    }
    /// <summary>The whole answer waits for the second loss.</summary>
    [Fact] public void TheFirstLossOnlyNudges() { Assert.NotEqual("", S.Nudge); foreach (string word in new[] { "rifle", "shieldbearer", "behind", "change" }) Assert.DoesNotContain(word, S.Nudge, StringComparison.OrdinalIgnoreCase); }
}
