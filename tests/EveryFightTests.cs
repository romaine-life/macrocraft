using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
public class EveryFightTests(ITestOutputHelper log)
{
    static readonly Tuning T = new();
    static Scenario Fight(string id) => Campaign.All.Concat(Challenges.All).First(s => s.Id == id);
    static EveryFight Play(Package p, int starts, params string[] ids) { var l = new EveryFight(p, ids.Select(Fight), T, null, starts); l.Work.Wait(); return l; }

    /// <summary>The promise of the page: the numbers are what "tools/balance dare" says, which plays the same starts plainly, one after another.</summary>
    [Fact] public void KitesNumbersAreWhatThePlainWayGives()
    {
        const int starts = 24; string[] ids = ["overrun", "ring", "change-of-plan", "three-fronts", "stop-running", "mind-the-corners"]; var list = Play(Packages.Kite(), starts, ids); Assert.True(list.Finished);
        foreach (var r in list.Rows)
        {
            var set = EveryFight.Setup(r.Fight, Packages.Kite()); UInt128 plain = 0; for (int i = 0; i < starts; i++) if (set.Run(T, (ulong)i + 1).Won) plain |= UInt128.One << i;
            log.WriteLine($"{r.Fight.Title}: {r.Won} of {starts}"); Assert.Equal(plain, r.Wins); Assert.Equal(EveryFight.Count(plain), r.Won); Assert.Equal(starts, r.Played);
        }
        Assert.Contains(list.Rows, r => r.Won > 0); Assert.Contains(list.Rows, r => r.Won < starts); // Otherwise this would compare nothing with nothing.
    }

    /// <summary>A click on a line opens the lab, which plays the starts 1 to 100 of the very same fight.</summary>
    [Fact] public async Task TheLabShowsTheSameNumber()
    {
        var list = Play(Packages.Kite(), 100, "overrun"); var lab = new Batch(EveryFight.Setup(Fight("overrun"), Packages.Kite()), T); await lab.Work; Assert.Equal(lab.Results.Count(r => r.Won), list.Rows[0].Won); Assert.Equal(1, list.Of); Assert.Equal(list.Rows[0].Won >= 50 ? 1 : 0, list.Won);
    }

    [Fact] public void EverySoldierCarriesThePackageAlsoTheOnesTrainedLater()
    {
        var p = Packages.Kite(); foreach (var s in Campaign.All.Concat(Challenges.All).Where(s => !EveryFight.NeedsOrders(s))) { var f = EveryFight.Setup(s, p); for (int i = 0; i < f.Packages.Length; i++) if (s.Squads[i] is { Team: 0 } q && q.Kind.IsSoldier()) Assert.Same(p, f.Packages[i]); }
        var home = EveryFight.Setup(Fight("home-fire"), p); var r = new LabRun(home, T, 1); int first = r.W.Units.Max(u => u.Id); while (!r.Over && r.W.Time < 60) r.Step(); var ours = r.W.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).ToList(); log.WriteLine($"{ours.Count} soldiers after {r.W.Time:0} seconds"); Assert.Contains(ours, u => u.Id > first); Assert.All(ours, u => Assert.Equal(p.Name, u.Package?.Name));
    }

    /// <summary>Holding a place, bringing somebody home, a march or a target that walks away: a package alone can't know about any of these.</summary>
    [Fact] public void FightsWithAGoalNoRuleCanSeeDontCount()
    {
        var yours = Campaign.All.Concat(Challenges.All).Where(EveryFight.NeedsOrders).Select(s => s.Id).ToList(); log.WriteLine(string.Join(", ", yours)); Assert.All(Campaign.All, s => Assert.DoesNotContain(s.Id, yours)); Assert.Contains("the-slow-walk", yours); Assert.Contains("stop-thief", yours);
        var list = Play(Packages.Kite(), 4, "overrun", "the-slow-walk"); Assert.True(list.Rows[1].Yours); Assert.Equal(0, list.Rows[1].Played); Assert.Equal(1, list.Of); Assert.Equal(4, list.Total);
    }

    /// <summary>The player drags a number while the list is still being played. The results are those of the rules that were played, and the new rules have none yet.</summary>
    [Fact] public async Task ResultsBelongToTheRulesThatWerePlayed()
    {
        var p = Packages.Kite(); string played = p.ToJson(); var list = new EveryFight(p, [Fight("overrun")], T, null, 4); var back = p.Attack.First(r => r.Do == Act.BackAway); back.Value = 1.5f; await list.Work;
        var b = new DareBook(); b.Note(list); Assert.Empty(b.Known(p)); Assert.Equal(["overrun"], b.Known(Package.FromJson(played)).Keys); b.Beats(list); Assert.Equal(played, b.Best!.Json);
    }

    [Fact] public void ItStopsAtOnce() { var l = new EveryFight(Packages.Kite(), Campaign.All, T); l.Cancel(); Assert.ThrowsAny<Exception>(() => l.Work.Wait(8000)); Assert.False(l.Finished); Assert.True(l.Done < l.Total); }

    [Fact] public void WhatIsKnownIsNotPlayedAgain()
    {
        var first = Play(Packages.Kite(), 100, "overrun"); var again = new EveryFight(Packages.Kite(), [Fight("overrun"), Fight("two-fronts")], T, new Dictionary<string, UInt128> { ["overrun"] = first.Rows[0].Wins }); Assert.Equal(100, again.Total); Assert.Equal(first.Rows[0].Won, again.Rows[0].Won); Assert.True(again.Rows[0].Done); again.Cancel();
    }

    [Fact] public void OnlyMoreThanLuckIsAChange()
    {
        static UInt128 First(int n) => (UInt128.One << n) - 1; Assert.True(EveryFight.Changed(First(5), First(17))); Assert.True(EveryFight.Changed(First(14), First(1))); Assert.False(EveryFight.Changed(First(14), First(14))); Assert.False(EveryFight.Changed(First(14), First(16))); Assert.True(EveryFight.Changed(First(50), First(49))); Assert.True(EveryFight.Changed(First(47), First(52)));
        // Halfway through, only what is plain: here the first twenty starts are played.
        Assert.True(EveryFight.Plainly(First(20), 0, First(20))); Assert.True(EveryFight.Plainly(0, First(12), First(20))); Assert.False(EveryFight.Plainly(First(60), First(20), First(20))); Assert.False(EveryFight.Plainly(0, First(6), First(20)));
        // As many wins as before, but in other starts: that is luck, not a change.
        Assert.False(EveryFight.Changed(First(20), First(20) << 20)); foreach (var x in new[] { UInt128.Zero, First(100), First(3) << 97 }) { Assert.True(EveryFight.Read(EveryFight.Text(x), out var back)); Assert.Equal(x, back); }
    }

    static EveryFight Fake(Package p, params (string Id, int Won)[] wins) { var l = new EveryFight(p, wins.Select(w => Fight(w.Id)), T, wins.ToDictionary(w => w.Id, w => (UInt128.One << w.Won) - 1)); l.Work.Wait(); return l; }
    static Package Named(string name, int rules) { var p = Packages.Kite(); p.Name = name; while (p.Attack.Count > rules) p.Attack.RemoveAt(p.Attack.Count - 1); return p; }

    [Fact] public void TheBookRemembersWhatAChangeDid()
    {
        var b = new DareBook(); b.Open("1"); var before = Named("Mine", 2); Assert.Null(b.Before(before)); b.Note(Fake(before, ("overrun", 5))); Assert.Null(b.Before(before)); Assert.Equal(5, EveryFight.Count(b.Known(before)["overrun"]));
        var after = Named("Mine", 1); Assert.Empty(b.Known(after)); Assert.Equal(5, EveryFight.Count(b.Before(after)!.Value.Wins["overrun"])); b.Note(Fake(after, ("overrun", 17)));
        // Looking again later still shows what the change did, and so does the save.
        b = System.Text.Json.JsonSerializer.Deserialize<DareBook>(System.Text.Json.JsonSerializer.Serialize(b))!; b.Open("1"); Assert.Equal(17, EveryFight.Count(b.Known(after)["overrun"])); Assert.Equal(5, EveryFight.Count(b.Before(after)!.Value.Wins["overrun"])); b.Note(Fake(after, ("overrun", 17))); Assert.Equal(5, EveryFight.Count(b.Before(after)!.Value.Wins["overrun"]));
        // Taking the change back needs no new fights.
        Assert.Equal(5, EveryFight.Count(new DareBook { Pages = b.Pages }.Before(after)!.Value.Wins["overrun"])); var c = new DareBook(); c.Note(Fake(before, ("overrun", 5))); c.Note(Fake(after, ("overrun", 17))); Assert.Equal(5, EveryFight.Count(c.Known(before)["overrun"])); Assert.Equal(17, EveryFight.Count(c.Before(before)!.Value.Wins["overrun"]));
        // A copy is compared with what it was made from, once it says something else.
        var copy = Named("Mine 2", 1); copy.Note = "Made from Mine."; Assert.Equal(17, EveryFight.Count(b.Known(copy)["overrun"])); var other = Named("Mine 2", 0); other.Note = "Made from Mine."; Assert.Equal("Mine", b.Before(other)!.Value.Name);
        // After an update nothing old is believed.
        b.Open("2"); Assert.Empty(b.Known(after)); Assert.Null(b.Before(after));
    }

    [Fact] public void OnlyMoreFightsBeatTheBest()
    {
        var b = new DareBook(); b.Open("1"); var p = Named("First", 2); var q = Named("Second", 1); var one = Fake(p, ("overrun", 90), ("ring", 10)); var two = Fake(q, ("overrun", 60), ("ring", 50)); Assert.False(b.Beats(Fake(new Package { Name = "No package" }, ("overrun", 60), ("ring", 50)))); Assert.Null(b.Best); Assert.False(b.Beats(one)); Assert.Equal(("First", 1), (b.Best!.Name, b.Best.Won)); Assert.False(b.Beats(Fake(q, ("overrun", 99), ("ring", 49)))); Assert.Equal("First", b.Best.Name);
        Assert.True(b.Beats(two)); Assert.Equal(("Second", 2), (b.Best.Name, b.Best.Won)); Assert.Equal(DareBook.Mark(q), DareBook.Mark(b.Winner!)); Assert.False(b.Stale(two));
        Assert.NotEqual(EveryFight.Game(T), EveryFight.Game(new Tuning { ShellReveal = T.ShellReveal + 1 })); Assert.Equal(EveryFight.Game(T), EveryFight.Game(new Tuning { GameSpeed = T.GameSpeed + .5f }));
        // One more fight on the list, or an update: the best has to show it again first.
        Assert.True(b.Stale(Fake(q, ("overrun", 90), ("ring", 10), ("habits", 0)))); b.Open("2"); Assert.True(b.Stale(two)); b.Renew(one); Assert.Equal(1, b.Best.Won); Assert.False(b.Stale(two));
    }
}
