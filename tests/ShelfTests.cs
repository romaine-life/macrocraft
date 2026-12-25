using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
/// <summary>Which packages the lists offer, the first drills with their one number, and the failed runs in piles.</summary>
public class LabShelfTests(ITestOutputHelper log)
{
    static readonly Tuning T = new();
    static IEnumerable<Scenario> Fights => Campaign.All.Concat(Challenges.All);
    static Shelf Have(IEnumerable<string> won, IEnumerable<string>? solved = null, IEnumerable<string>? lost = null, IEnumerable<string>? seen = null, bool all = false)
    {
        var w = won.ToHashSet(); var l = (lost ?? []).ToHashSet(); int Place(Scenario s) => Campaign.All.TakeWhile(x => x != s).Count(); bool Met(Scenario s) => w.Contains(s.Id) || l.Contains(s.Id);
        return new(s => (all || Place(s) == 0 || w.Contains(s.Id) || w.Contains(Campaign.All[Place(s) - 1].Id)) && !(s.HandsFirst && !Met(s)), Met, w, (solved ?? []).ToHashSet(), (seen ?? []).ToHashSet(), all);
    }
    static string Rules(Package p) { var c = p.Clone(); c.Name = c.Note = ""; return c.ToJson(); }

    [Fact] public void AtTheFirstEditTheListHoldsWhatThePlayerWasHanded()
    {
        int first = Campaign.All.TakeWhile(s => !s.CanEdit).Count(); var shelf = Have(Campaign.All.Take(first).Select(s => s.Id)); var names = shelf.Game().Select(x => x.P.Name).ToList(); log.WriteLine(string.Join(", ", names) + ". " + shelf.MoreToFind());
        Assert.Equal(Campaign.All.Take(first + 1).SelectMany(s => s.Given).Select(p => p.Name).Distinct().Order(), names.Order()); Assert.True(names.Count <= 6, $"{names.Count} packages are a lot to choose from"); Assert.True(shelf.ToFind() > 10); Assert.Empty(Have([]).Foes());
        // Nobody finds a package in a list before they have been told to do the same by hand.
        if (Campaign.All[0].HandsFirst) Assert.Empty(Have([]).Game());
    }

    [Fact] public void EveryPackageCanBeEarned()
    {
        var all = Have(Fights.Select(s => s.Id), Drills.All.Select(d => d.Id)); var names = all.Game().Select(x => x.P.Name).ToHashSet(); foreach (var p in Shelf.Shipped()) Assert.Contains(p.Name, names); Assert.Equal(0, all.ToFind()); Assert.Equal("", all.MoreToFind());
        // What no fight hands out is the reward of a drill. (If this fails, a fight has stopped handing out a package: give it to a drill in Drills.Rewards.)
        var given = Fights.SelectMany(s => s.Given).Concat(Drills.Rewards.Values).Select(p => p.Name).ToHashSet(); Assert.Empty(Shelf.Shipped().Select(p => p.Name).Where(n => !given.Contains(n))); Assert.All(Drills.Rewards.Keys, id => Assert.Contains(Drills.All, d => d.Id == id));
        foreach (var (id, p) in Drills.Rewards) log.WriteLine($"{Drills.All.First(d => d.Id == id).Title}: {p.Name}");
    }

    /// <summary>A key holds a package by its name. One that a list offers and that nobody finds by its name would turn into another package in every other fight.</summary>
    [Fact] public void WhateverAListOffersIsFoundByItsName()
    {
        var found = Shelf.Everything().Select(p => p.Name).ToHashSet(); var every = Fights.Select(s => s.Id).ToList(); foreach (var shelf in new[] { Have(every, Drills.All.Select(d => d.Id)), Have([], all: true), Have([], lost: every) }) Assert.All(shelf.Game().Concat(shelf.Foes()), x => Assert.Contains(x.P.Name, found));
        Assert.Contains(Challenges.All.SelectMany(s => s.Given), p => Shelf.Shipped().All(x => x.Name != p.Name)); // Harder fights do lend packages that no other list has, so this is about something.
    }

    [Fact] public void NoAnswerComesBeforeItsDrillIsSolved()
    {
        var shipped = Shelf.Shipped().Select(p => p.Name).ToHashSet(); var everything = Have([], all: true); var names = everything.Game().Select(x => x.P.Name).ToHashSet(); foreach (var d in Drills.All) if (!shipped.Contains(d.Answer.Name)) Assert.DoesNotContain(d.Answer.Name, names); Assert.Subset(names, shipped);
        foreach (var d in Drills.All) { var item = Have([], [d.Id]).Game().First(x => x.P.Name == d.Answer.Name); Assert.True(item.New); Assert.Contains(d.Title, item.Says); }
        Assert.DoesNotContain(everything.Game().Concat(everything.Foes()), x => x.New);
    }

    [Fact] public void ABeatenEnemyAddsItsPackagesAndALostFightDoesNot()
    {
        var s = Campaign.All.First(x => x.Squads.Any(q => q.Team == 1 && q.Package != null)); var theirs = s.Squads.Where(q => q.Team == 1 && q.Package != null).Select(q => q.Package!.Name).Distinct().Order().ToList();
        Assert.Empty(Have([], lost: [s.Id]).Foes()); var foes = Have([s.Id]).Foes(); Assert.Equal(theirs, foes.Select(x => x.P.Name).Order()); Assert.All(foes, x => Assert.True(x.New)); Assert.All(Have([s.Id], seen: theirs).Foes(), x => Assert.False(x.New));
    }

    [Fact] public void ANameStandsForOnePackage()
    {
        // Keys and plans find a package by its name.
        foreach (var g in Shelf.Shipped().Concat(Fights.SelectMany(s => s.Given)).Concat(Drills.All.Select(d => d.Answer)).GroupBy(p => p.Name)) Assert.True(g.Select(Rules).Distinct().Count() == 1, $"{g.Key} stands for {g.Select(Rules).Distinct().Count()} different packages");
        var ours = Shelf.Shipped().Concat(Drills.All.Select(d => d.Answer)).ToLookup(p => p.Name); foreach (var p in Fights.SelectMany(s => s.Squads.Where(q => q.Team == 1).Select(q => q.Package)).OfType<Package>()) foreach (var same in ours[p.Name]) Assert.Equal(Rules(same), Rules(p));
    }

    public static IEnumerable<object[]> OneNumber => Drills.All.Take(3).Select(d => new object[] { d.Id });
    [Theory, MemberData(nameof(OneNumber))] public void AFirstDrillIsSolvedByDraggingOneNumber(string id)
    {
        var d = Drills.All.First(x => x.Id == id); Assert.NotNull(d.Knob); var (part, i) = d.Knob!.Value; var info = RuleText.Acts[d.Starter[part][i].Do]; float bad = d.Starter[part][i].Value, good = d.Answer[part][i].Value; Assert.NotEqual(bad, good);
        Package With(float v) { var p = d.Starter.Clone(); p[part][i].Value = v; return p; } Assert.Equal(Rules(d.Answer), Rules(With(good)));
        // A few places on the slider do it, next to each other, so nobody has to hit one number to the hair.
        int wide = 0, best = 0; for (float v = info.Min; v <= info.Max + .001f; v += info.Step) { if (MathF.Abs(v - good) > 1.01f) continue; var f = d.Fight(With(v)); var b = new Batch(f, T); b.Work.Wait(); bool ok = b.PassRate >= Drills.Sturdy && f.Run(T).Passed; wide = ok ? wide + 1 : 0; best = Math.Max(best, wide); log.WriteLine($"{v:0.##}: {b.PassRate:0%}{(ok ? "" : ", not enough")}"); }
        Assert.True(best >= 3, $"only {best} places next to each other on the slider are good enough"); Assert.True(d.Counts(d.Fight(With(good)).Packages));
    }

    [Theory, InlineData("step-back"), InlineData("shield-wall"), InlineData("focus"), InlineData("decoy")] public void FailedRunsFallIntoPiles(string id)
    {
        var d = Drills.All.First(x => x.Id == id); var a = new Batch(d.Fight(), T); a.Work.Wait(); var b = new Batch(d.Fight(d.Answer), T); b.Work.Wait(); var piles = Pile.Of(a); foreach (var p in piles) log.WriteLine(p.Words); Assert.InRange(piles.Count, 1, 4); if (id == "decoy") Assert.Equal(Wrong.Fooled, piles[0].What);
        Assert.Equal(a.Failures.Count, piles.Sum(p => p.Now)); Assert.Equal(a.Failures.Select(r => r.Seed).Order(), piles.SelectMany(p => p.Runs).Order()); Assert.All(a.Results, r => Assert.Equal(r.Passed, r.Mishap.What == Wrong.Nothing));
        // A run says the same when it is recorded, and its moment is the one the lab jumps to.
        foreach (var r in a.Failures.Where(r => !r.Won && r.Left == 0).Take(5)) { var rec = new Recording(); Assert.Equal(r, d.Fight().Run(T, r.Seed, rec)); Assert.Equal(rec.TurningPoint() * World.Dt, r.Mishap.At, 2f * World.Dt); }
        log.WriteLine("after the answer:"); var moved = Pile.Of(b, a); foreach (var p in moved) log.WriteLine(p.Words); Assert.Equal(a.Failures.Count, moved.Sum(p => p.Was)); Assert.Equal(b.Failures.Count, moved.Sum(p => p.Now)); Assert.Contains(moved, p => p.Words.Contains(", now "));
    }
}
