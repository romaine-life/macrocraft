using System.Numerics; using Macrocraft.Sim; using Xunit;
/// <summary>Fight 5. The guards set off after the decoys by themselves, under any package the player knows by now. One number in the package it lends is wrong: any sensible one in its place wins.</summary>
public class ShortLeashTests
{
    static readonly Scenario S = Campaign.All.First(s => s.Id == "short-leash"); static readonly Vector2 Post = new(10, 16), Carts = new(19, 16), UpTheRoad = new(30, 16), Gate = new(4, 16);
    static Package AsLent => Packages.LongLeash();
    /// <summary>The same with nothing but the length of the leash changed.</summary>
    static Package OnLeash(float far) { var p = AsLent; foreach (var c in p.Attack.Concat(p.LeftAlone).SelectMany(r => r.When)) if (c.Kind == Cond.FarFromSpot) c.Value = far; return p; }

    /// <summary>One key pressed after so many seconds and, if there is a place, a click there with A one second later. Otherwise the guards keep the orders they started with.</summary>
    static World Play(Package? p, Vector2? click = null, float key = .5f, ulong seed = 1, float shift = 0, Action<World>? watch = null)
    {
        var w = S.Build(new Tuning(), seed, shift); var ids = w.StartGroups[1].ToArray(); int at = (int)(key * World.Rate);
        while (w.Winner < 0)
        {
            if (w.Tick == at && p != null) w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: p));
            if (w.Tick == at + World.Rate && click is { } to) w.Issue(new(0, OrderKind.Attack, ids.Where(i => w.Get(i) != null).ToArray(), to));
            w.Step(); watch?.Invoke(w);
        }
        return w;
    }
    /// <summary>How many of twelve slightly shifted copies are won.</summary>
    static int Wins(Package? p, Vector2? click = null, float key = .5f) { int won = 0; Parallel.For(1, 13, i => { if (Play(p, click, key, (ulong)i, .4f).Winner == 0) Interlocked.Increment(ref won); }); return won; }

    /// <summary>With no package, with those of the fights before, and with the one it lends as it is.</summary>
    public static TheoryData<string> Known => ["", "Kite", "Press", "Encircle", "Hold the line", "Long leash"];
    [Theory, MemberData(nameof(Known))] public void EverythingYouKnowRunsAfterTheDecoys(string name)
    {
        var p = name == "Long leash" ? AsLent : Packages.Starter().Find(x => x.Name == name); Assert.Equal(name == "", p == null); var w = Play(p); Assert.Equal(1, w.Winner); Assert.True(w.GotAway[1] > S.LetPast);
        foreach (float key in new[] { .5f, 4, 8 }) Assert.InRange(Wins(p, null, key), 0, 1); foreach (var click in new[] { Post, Carts, UpTheRoad, Gate }) Assert.InRange(Wins(p, click), 0, 1);
    }
    [Theory, InlineData(1), InlineData(2), InlineData(3), InlineData(4), InlineData(5), InlineData(6), InlineData(8), InlineData(10)] public void AnyShorterLeashWins(float far)
    {
        foreach (float key in new[] { .5f, 3 }) Assert.InRange(Wins(OnLeash(far), null, key), 11, 12);
    }
    /// <summary>Whoever reads that the guards count from the last click sends them to the gate. With decoys in view they never quite get there, and the leash has to hold on the way too.</summary>
    [Theory, InlineData(1), InlineData(3), InlineData(5)] public void SendingThemHomeIsNoMistake(float far) { foreach (var click in new[] { Gate, Post }) Assert.InRange(Wins(OnLeash(far), click), 11, 12); }
    /// <summary>Those who only dare a little still get there, as long as the guards are back at the junction in time. Nearly as long as it was is too long.</summary>
    [Theory, InlineData(11, 0), InlineData(17, 1), InlineData(19, 1)] public void ALittleShorterIsEnoughButNotNearlyAsLong(float far, int winner) => Assert.Equal(winner, Play(OnLeash(far)).Winner);
    [Fact] public void SoDoesTheGuardFromTheSouth() => Assert.InRange(Wins(Packages.Guard()), 11, 12);
    /// <summary>The package counts from where the squad was sent, so the player still has to know what they are guarding.</summary>
    [Fact] public void AShortLeashOnlyHelpsWhereYouPutIt() => Assert.InRange(Wins(OnLeash(6), UpTheRoad), 0, 1);

    /// <summary>However it was lost, the card says how far they had gone, and points at the rule.</summary>
    [Theory, InlineData("", 0), InlineData("Kite", 0), InlineData("Press", 30), InlineData("Long leash", 0), InlineData("Long leash", 10), InlineData("Long leash", 19), InlineData("Long leash", 30), InlineData("Edited", 30)] public void TheCardPointsAtTheLeash(string name, float click)
    {
        var p = name switch { "Long leash" => AsLent, "Edited" => OnLeash(6), _ => Packages.Starter().Find(x => x.Name == name) };
        var film = new Recording(); film.Add(S.Build(new Tuning(), 1, 0)); var w = Play(p, click == 0 ? null : new(click, 16), watch: film.Add); Assert.Equal(1, w.Winner);
        var card = new Inquest(S, w.T, w.Log, film, film.Frames.Count - 1, [Packages.Kite(), Packages.Press(), Packages.Encircle(), name == "Edited" ? p! : AsLent]).Hold(); Assert.Contains("away from the gate", card.Cause?.Text); Assert.Equal(S.Lesson, card.Advice);
    }
    [Fact] public void NothingGivesTheNumberAway() { foreach (string t in new[] { S.Brief, S.Hint, S.Nudge, S.Lesson, AsLent.Note }) Assert.DoesNotContain(t.Replace("F4", ""), char.IsDigit); Assert.NotEqual("", S.Nudge); Assert.DoesNotContain("lower", S.Nudge, StringComparison.OrdinalIgnoreCase); }
}
