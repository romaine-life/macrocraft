using System.Text.Json; using Macrocraft.Sim; using Xunit;

public class SquadNumbersTests
{
    // Nine rifles in one squad and a wounded lot walking at them. No campaign numbers here: those change.
    static Scenario Nine() => new() { Id = "nine", Width = 60, Height = 40, Squads = { new(0, UnitKind.Rifle, 9, 12, 20) { Group = 1 }, new(1, UnitKind.Brawler, 6, 34, 20) { Attack = new(10, 20) } } };
    static readonly Package A = Packages.Kite(), B = Packages.Press(); static readonly Package?[] Slots = [A, B, null, null]; static int KeyOf(Package p) => Array.FindIndex(Slots, x => x?.Name == p.Name);

    /// <summary>One try, played the way the game plays it: squads and packages from the last one, then whatever the player does at a moment.</summary>
    sealed class Try
    {
        public World W; public readonly ControlGroups G; public readonly SquadNumbers N; public readonly Recording Rec = new(); public readonly int[] Ids; readonly Scenario _s;
        public Numbered? Squads; public Dictionary<int, OnKey?[]> Had = new(); public int Met = -1;
        public Try(Scenario s, Try? last = null)
        {
            // What is kept goes through the save file.
            var squads = last?.Squads == null ? null : JsonSerializer.Deserialize<Numbered>(JsonSerializer.Serialize(last.Squads));
            _s = s; G = new(() => W!.Tick); W = s.Build(new Tuning()); Rec.Add(W); N = new(W); Ids = W.Units.Where(u => u.Team == 0).Select(u => u.Id).Order().ToArray(); foreach (var c in N.Start(squads, G)) W.Issue(c);
            if (last != null) foreach (var (p, ids) in LastTry.Deal(W, last.Had, Slots)) W.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: p)); W.Flush(); Rec.Frames[^1] = Frame.Of(W);
        }
        public void Number(int g, params int[] who) { var was = G.Last; G.Set(g, who.Select(i => Ids[i])); foreach (var (n, ids) in G.Since(was)) W.Issue(SquadNumbers.Order(n, ids)); }
        public void Give(Package? p, params int[] who) => W.Issue(new(0, OrderKind.Idle, who.Select(i => Ids[i]).ToArray(), SetsPackage: true, Package: p));
        /// <param name="after">Moments counted from the first hit, in steps.</param>
        public Try Play(params (int After, Action<Try> Do)[] after)
        {
            while (W.Winner < 0 && W.Time < 60) { foreach (var (n, act) in after) if (Met >= 0 && W.Tick == Met + n) act(this); W.Step(); Rec.Add(W); if (Met < 0 && W.Events.Any(e => e.Kind == EvKind.Hit)) Met = W.Tick; N.See(W, G); }
            Assert.True(Met > 30, "they met too early for this test to mean anything"); Squads = N.Kept(W, G); Had = LastTry.Of(Rec, KeyOf, N.NumberOf(Squads)); return this;
        }
        /// <summary>The player plays on from this moment of the replay, the way the game does it.</summary>
        public Try Back(int at)
        {
            var w = World.Rerun(_s, new Tuning(), W.Log, at); w.Repack(Rec.Frames[at], W.Log); W = w; N.Back(at); G.Back(at); G.Revive(id => w.Get(id) != null); Rec.Frames.RemoveRange(at + 1, Rec.Frames.Count - at - 1); if (Met > at) Met = -1; return this;
        }
        public string Who(int g) => string.Concat(G[g].Select(id => Array.IndexOf(Ids, id)).Order()); public string? On(int i) => W.Get(Ids[i])!.Package?.Name; public int Own(int i) => W.Get(Ids[i])!.Numbered;
    }

    [Fact] public void ASquadMadeBeforeTheFightIsThereInEveryTryAfterIt()
    {
        var first = new Try(Nine()); first.Give(A, 0, 1, 2, 3, 4, 5, 6, 7, 8); first.Number(2, 5, 6, 7, 8); first.Give(null, 5, 6, 7, 8); first.Play();
        // Not only in the next one: nothing may get lost however often it is lost.
        var t = first; for (int n = 0; n < 4; n++)
        {
            t = new Try(Nine(), t); Assert.Equal("012345678", t.Who(1)); Assert.Equal("5678", t.Who(2)); Assert.Equal([1, 2], t.G.Keys); for (int i = 0; i < 9; i++) { Assert.Equal(i < 5 ? A.Name : null, t.On(i)); Assert.Equal(i < 5 ? 0 : 2, t.Own(i)); } t.Play();
        }
    }
    [Fact] public void GatheringTheSurvivorsDoesNotShrinkTheSquadNextTime()
    {
        var first = new Try(Nine()); first.Number(2, 0, 1, 2); var was = first.Play((40, t => t.Number(1, 7, 8)), (45, t => t.Number(2, 7)));
        var next = new Try(Nine(), was); Assert.Equal("012345678", next.Who(1)); Assert.Equal("012", next.Who(2)); Assert.Equal(0, next.Own(7)); Assert.Equal(2, next.Own(0));
    }
    [Fact] public void ANumberFirstUsedInTheThickOfItIsKeptToo()
    {
        var next = new Try(Nine(), new Try(Nine()).Play((20, t => t.Number(3, 2, 3)))); Assert.Equal("012345678", next.Who(1)); Assert.Equal("23", next.Who(3)); Assert.Equal(3, next.Own(2)); Assert.Equal(0, next.Own(4));
    }
    [Fact] public void ASplitSquadMeetsTheEnemyAtItsOwnMoment()
    {
        // The other half stays home and changes its mind after the first half has met them.
        var s = Nine(); s.Squads[1] = s.Squads[1] with { Attack = null, X = 40 }; var t = new Try(s); t.Give(A, 0, 1, 2, 3, 4, 5, 6, 7, 8); t.Number(2, 5, 6, 7, 8); t.W.Issue(new(0, OrderKind.Attack, t.Ids.Take(5).ToArray(), new(40, 20)));
        t.Play((5, x => x.Give(B, 5, 6, 7, 8))); Assert.Equal(Enumerable.Repeat(A.Name, 5).Concat(Enumerable.Repeat(B.Name, 4)), t.Had[1].Select(x => x!.Name));
    }
    [Fact] public void TheFightsOwnSquadsAreNotKept()
    {
        var t = new Try(Nine()).Play(); Assert.Null(t.Squads); var next = new Try(Nine(), t); Assert.Equal("012345678", next.Who(1)); Assert.Empty(next.W.Log);
        t = new Try(Nine()); t.Number(2, 0, 1); t.Number(2, 0, 1); t.Play(); Assert.NotNull(t.Squads);
    }
    [Fact] public void AnotherArmyStartsWithTheSquadsItComesWith()
    {
        var t = new Try(Nine()); t.Number(2, 5, 6, 7, 8); t.Play();
        var more = Nine(); more.Squads[0] = more.Squads[0] with { Count = 10 }; var split = Nine(); split.Squads[0] = split.Squads[0] with { Count = 5 }; split.Squads.Insert(1, new(0, UnitKind.Rifle, 4, 12, 30) { Group = 2 }); var other = Nine(); other.Squads[0] = other.Squads[0] with { Kind = UnitKind.Brawler };
        Assert.Equal("0123456789", new Try(more, t).Who(1)); Assert.Equal("01234", new Try(split, t).Who(1)); var o = new Try(other, t); Assert.Equal("012345678", o.Who(1)); Assert.Equal("", o.Who(2));
    }
    [Fact] public void ASaveThatMakesNoSenseIsLeftAlone()
    {
        var good = new Try(Nine()); good.Number(2, 0); good.Play(); var n = good.Squads!;
        foreach (var bad in new[] { n with { Squads = null! }, n with { Latest = null! }, n with { Latest = [1] }, n with { Squads = new() { [1] = [0, 99] } }, n with { Squads = new() { [1] = null! } }, n with { Squads = new() } })
        { var w = Nine().Build(new Tuning()); var g = new ControlGroups(); Assert.Empty(new SquadNumbers(w).Start(bad, g)); Assert.Equal(9, g[1].Count); }
    }
    [Fact] public void LeavingFromAReplayKeepsWhatWasNumberedLast()
    {
        // The replay stands at a moment before anybody had a number of his own.
        var t = new Try(Nine()); t.Play((20, x => x.Number(3, 2, 3))); t.G.Show(5); Assert.Equal("", t.Who(3)); Assert.Equal([2, 3], t.N.Kept(t.W, t.G)!.Squads[3]); t.G.Show(t.W.Tick); Assert.Equal("23", t.Who(3));
    }
    [Fact] public void GoingBackBringsBackTheSquadsOfThatMoment()
    {
        // Everybody is squad 1. After the first blow the last two are gathered under 1 and one gets a number of his own, the fight is lost, and the player plays on from before the first blow.
        var t = new Try(Nine()); t.Play((10, x => { x.Number(1, 0, 1); x.Number(3, 2); })); t.Back(t.Met - 5); Assert.Equal("012345678", t.Who(1)); Assert.Equal("", t.Who(3)); t.Play(); Assert.Equal("012345678", new Try(Nine(), t).Who(1));
    }
    [Fact] public void GoingBackToTheVeryBeginningKeepsTheNumbers()
    {
        var first = new Try(Nine()); first.Number(2, 5, 6, 7, 8); var t = new Try(Nine(), first.Play()); Assert.Equal(2, t.Own(5)); t.Play();
        foreach (int at in new[] { 100, 1, 0 }) { t.Back(at); Assert.True(t.Own(5) == 2, $"going back to {at} forgot the numbers"); Assert.Equal(0, t.Own(0)); t.Play(); Assert.Equal(2, new Try(Nine(), t).Own(5)); }
    }
    // Eight rifles as squad 1 and five brawlers as squad 2, against too many.
    static Scenario Pair() => new() { Id = "pair", Width = 60, Height = 40, Squads = { new(0, UnitKind.Rifle, 8, 12, 14) { Group = 1 }, new(0, UnitKind.Brawler, 5, 12, 26) { Group = 2 }, new(1, UnitKind.Brawler, 14, 36, 14) { Attack = new(10, 14) }, new(1, UnitKind.Rifle, 9, 36, 26) { Attack = new(10, 26) } } };
    static readonly int[] Rifles = [0, 1, 2, 3, 4, 5, 6, 7], Brawlers = [8, 9, 10, 11, 12];

    [Fact] public void TheCardCallsASquadByTheNumberOnItsKey()
    {
        static List<(string, int)> Card(Try t) { t.Play(); t.Rec.Names = t.N.Names(t.W, t.G); return Story.Of(t.Rec, new Tuning(), t.W.Winner).Squads.Select(q => (q.Name, q.Size)).ToList(); }
        var t = new Try(Pair()); Assert.Null(t.N.Names(t.W, t.G)); Assert.Equal([("Squad 1", 8), ("Squad 2", 5)], Card(t)); Assert.Null(t.Rec.Names);
        t = new Try(Pair()); t.Number(3, Rifles); t.Number(1, Brawlers); t.Number(2, Rifles); Assert.Equal([("Squad 1", 5), ("Squad 2", 8)], Card(t));
        Assert.Equal("Send squad 2. Squad 1 waits, and there is no squad 7.", t.Rec.Named("Send squad 1. Squad 2 waits, and there is no squad 7."));
        // The next try starts with these squads, so its card and its advice call them the same.
        t = new Try(Pair(), t); Assert.Equal("squad 2", new Recording { Names = t.N.Names(t.W, t.G) }.Named("squad 1")); Assert.Equal([("Squad 1", 5), ("Squad 2", 8)], Card(t));
        // Key 0 comes after 9. The brawlers are on 1 as well, but their old number still picks them.
        t = new Try(Pair()); t.Number(0, Rifles); t.Number(1, Brawlers); Assert.Equal([("Squad 2", 5), ("Squad 0", 8)], Card(t));
        // Two rifles went to the brawlers, so no key picks just the five any more.
        t = new Try(Pair()); t.Number(2, [0, 1, .. Brawlers]); Assert.Equal([("Squad 1", 8), ("Your squad of 5 brawlers", 5)], Card(t));
    }
    /// <summary>A barracks has a number too, and whom it trains carries it. No key picks them by it.</summary>
    [Fact] public void WhoeverWasTrainedInTheFightIsStillNew()
    {
        var s = Pair(); s.Squads.Add(new(0, UnitKind.Barracks, 1, 6, 34) { Group = 4 }); var t = new Try(s); t.Number(1, Brawlers); t.Number(2, Rifles); t.Rec.Names = t.N.Names(t.W, t.G);
        Assert.Equal(["Squad 2", "Squad 1", "New squad", "New units"], new[] { 1, 2, 4, 0 }.Select(tag => Story.Called(t.Rec, tag)));
    }
    [Fact] public void NumberingASquadNeverStopsIt()
    {
        var w = Nine().Build(new Tuning()); var ids = w.StartGroups[1].ToArray(); w.Issue(new(0, OrderKind.Attack, ids, new(34, 20))); w.Flush();
        foreach (int g in Enumerable.Range(0, 10)) { w.Issue(SquadNumbers.Order(g, ids)); w.Flush(); Assert.All(ids, id => Assert.Equal(OrderKind.Attack, w.Get(id)!.Order.Kind)); Assert.All(ids, id => Assert.True(w.Get(id)!.In(g == 0 ? 10 : g))); }
    }
    [Fact] public void ATryWithKeptSquadsReplaysExactly()
    {
        var first = new Try(Nine()); first.Number(2, 5, 6, 7, 8); first.Give(B, 5, 6, 7, 8); var t = new Try(Nine(), first.Play()).Play(); var again = World.Rerun(Nine(), new Tuning(), t.W.Log, t.W.Tick);
        Assert.Equal(t.W.Units.Select(u => (u.Id, u.Pos, u.Hp, u.SquadKey, u.Package)), again.Units.Select(u => (u.Id, u.Pos, u.Hp, u.SquadKey, u.Package)));
    }
}

public class SquadPackageTests
{
    /// <summary>What the result card says a squad ran, when its package changes at moments counted from the first hit.</summary>
    static SquadStory Told(float foe, params (int After, Package? P)[] changes)
    {
        Scenario s = new() { Id = "told", Width = 80, Height = 30, TimeLimit = 40, Squads = { new(0, UnitKind.Rifle, 8, 10, 15) { Group = 1 }, new(1, UnitKind.Brawler, 6, foe, 15) { Attack = foe < 60 ? new(8, 15) : null } } };
        Recording Run(int met) { var w = s.Build(new Tuning()); var r = new Recording(); r.Add(w); while (w.Winner < 0) { foreach (var (after, p) in changes) if (met >= 0 && w.Tick == Math.Max(0, met + after)) w.Issue(new(0, OrderKind.Idle, w.StartGroups[1].ToArray(), SetsPackage: true, Package: p)); w.Step(); r.Add(w); } return r; }
        var rec = Run(foe < 60 ? Run(-1).Frames.FindIndex(f => f.Events.Any(e => e.Kind == EvKind.Hit)) : 0); return Assert.Single(Story.Of(rec, new Tuning(), rec.Frames[^1].Winner).Squads);
    }
    [Fact] public void ASquadOnManualIsNotSaidToHaveRunAPackage() => Assert.Equal("", Told(40, (-999, Packages.Kite()), (-990, null)).Package);
    [Fact] public void TheWayThereDoesNotCount() => Assert.Equal("Kite", Told(50, (-10, Packages.Kite())).Package);
    [Fact] public void ChangingAtTheVeryEndDoesNotEither() => Assert.Equal("Press", Told(40, (-999, Packages.Press()), (200, Packages.Kite())).Package);
    [Fact] public void ASquadThatMetNobodySaysWhatItHad() { var q = Told(75, (-999, Packages.Kite())); Assert.Equal(0, q.Engaged); Assert.Equal("Kite", q.Package); }
}
