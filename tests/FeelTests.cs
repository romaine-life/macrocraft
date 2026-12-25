using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

public class RewindTests
{
    static (World W, Recording R) Play(string id, Action<World>? each = null, float max = 999)
    {
        var w = Campaign.All.First(s => s.Id == id).Build(new Tuning()); var r = new Recording(); r.Add(w);
        while (w.Winner < 0 && w.Time < max) { each?.Invoke(w); w.Step(); r.Add(w); }
        return (w, r);
    }
    static int[] Mine(World w, int g) => w.StartGroups[g].ToArray();

    [Theory, InlineData("change-of-plan"), InlineData("habits"), InlineData("home-fire")]
    public void TakingOverStartsFromExactlyWhatHappened(string id)
    {
        var kite = Packages.Kite(); var side = Packages.Sidestep();
        var (w, r) = Play(id, w =>
        {
            if (w.Tick == 20) w.Issue(new(0, OrderKind.Idle, Mine(w, 1), SetsPackage: true, Package: kite));
            if (w.Tick == 25) w.Issue(new(0, OrderKind.Attack, Mine(w, 1), new(30, 16)));
            if (w.Tick == 300) w.Issue(new(0, OrderKind.Idle, Mine(w, 1), SetsPackage: true, Package: side));
            if (w.Tick == 320) w.Issue(new(0, OrderKind.Move, Mine(w, 1), new(12, 12)));
        }, 60);
        int at = Math.Min(400, r.Frames.Count - 20); var again = World.Rerun(Campaign.All.First(s => s.Id == id), new Tuning(), w.Log, at); var was = r.Frames[at];
        Assert.Equal(was.Tick, again.Tick); Assert.Equal(was.Units.Select(u => (u.Id, u.Pos, u.Hp, u.Package)), again.Units.Select(u => (u.Id, u.Pos, u.Hp, u.Package)));
        // Left to itself it goes on as it did, so the player's new orders are the only difference.
        if (id != "home-fire") { for (int i = 0; i < 15; i++) again.Step(); Assert.Equal(r.Frames[at + 15].Units.Select(u => u.Pos), again.Units.Select(u => u.Pos)); }
    }

    [Fact] public void OrdersGivenBeforeTheClockRunsShowAtOnceAndChangeNothingElse()
    {
        World Run(bool flush) { var w = Campaign.All[0].Build(new Tuning()); for (int i = 0; i < 300; i++) { if (i == 50) { w.Issue(new(0, OrderKind.Move, Mine(w, 1), new(8, 8))); if (flush) { Assert.True(w.Flush()); Assert.All(w.Units.Where(u => u.Team == 0), u => Assert.Equal(OrderKind.Move, u.Order.Kind)); } } w.Step(); } return w; }
        Assert.Equal(Run(false).Units.Select(u => (u.Pos, u.Hp)), Run(true).Units.Select(u => (u.Pos, u.Hp)));
    }

    /// <summary>Some fights send a squad of yours somewhere themselves. That comes before any order of the same moment, with the clock standing still as well as in a replay, so the player always has the last word and the replay is the same fight.</summary>
    [Theory, InlineData(0), InlineData(30)] public void WhatTheFightDoesInAMomentComesBeforeTheOrdersOfThatMoment(int at)
    {
        // At one second another squad of yours arrives, a runner is through the gate, and a squad that has stood there from the start sets out.
        var s = new Scenario { Width = 60, Height = 40, Gates = [new(0, 2, 2, 8)], LetPast = 3, Squads = { new(0, UnitKind.Rifle, 4, 14, 20) { Group = 1, Attack = new(16, 20) }, new(0, UnitKind.Rifle, 4, 14, 30) { Group = 2, Attack = new(20, 30), Delay = 1 }, new(0, UnitKind.Rifle, 2, 30, 34) { Group = 3, At = 1, Attack = new(34, 34) }, new(1, UnitKind.Runner, 1, 5, 6) { Attack = new(1, 6), Package = Packages.Raider() }, new(1, UnitKind.Rifle, 1, 56, 5) } };
        static string State(World w) => string.Join("\n", w.Units.Select(u => $"{u.Id} {u.Pos.X:R} {u.Pos.Y:R} {u.Hp:R} {u.Order.Kind} {u.Package?.Name} {u.Queue.Count}")); static string Told(World w) => string.Join(", ", w.Events.Where(e => e.Kind != EvKind.PackageSet).Select(e => $"{e.Kind} {e.Unit}"));
        var live = s.Build(new Tuning()); var was = new List<string> { State(live) }; var told = new List<string>(); var kite = Packages.Kite();
        for (int i = 0; i < 150; i++)
        {
            if (live.Tick == at) { string before = Told(live); live.Issue(new(0, OrderKind.Move, Mine(live, 1), new(14, 12))); live.Flush(); live.Issue(new(0, OrderKind.Move, Mine(live, 2), new(14, 38))); live.Issue(new(0, OrderKind.Idle, Mine(live, 2), Queue: true, SetsPackage: true, Package: kite)); live.Flush(); Assert.Equal(before, Told(live)); }
            live.Step(); was.Add(State(live)); told.Add(Told(live));
        }
        Assert.All(Mine(live, 1), id => Assert.InRange(Vector2.Distance(live.Get(id)!.Pos, new(14, 12)), 0, 2)); if (at == 30) Assert.All(Mine(live, 2), id => Assert.True(live.Get(id)!.Pos.Y > 33)); Assert.Contains(told, t => t.Contains("Through")); Assert.Contains(told, t => t.Contains("Spawn"));
        var again = s.Build(new Tuning()); int n = 0; for (int i = 0; i < 150; i++) { while (n < live.Log.Count && live.Log[n].Tick <= again.Tick) again.Issue(live.Log[n++].Cmd); again.Step(); Assert.Equal(was[i + 1], State(again)); Assert.Equal(told[i], Told(again)); }
    }

    [Fact] public void PatrolGoesThereAndBackAgain()
    {
        var s = new Scenario { Squads = { new(0, UnitKind.Rifle, 1, 10, 10), new(1, UnitKind.Depot, 1, 44, 28) } }; var w = s.Build(new Tuning()); var u = w.Units[0]; float right = 0; int turns = 0, dir = 1;
        w.Issue(new(0, OrderKind.Attack, [u.Id], new(18, 10), Loop: true));
        for (int i = 0; i < 900; i++) { w.Step(); right = MathF.Max(right, u.Pos.X); int d = MathF.Sign(u.Vel.X); if (d != 0 && d != dir) { dir = d; turns++; } }
        Assert.InRange(right, 17.5f, 18.5f); Assert.True(turns >= 3); w.Issue(new(0, OrderKind.Idle, [u.Id])); w.Step(); Assert.Empty(u.Queue);
    }
}

public class StoryTests(ITestOutputHelper log)
{
    static (Story S, Recording R, World W) Play(Scenario s, Action<World> start)
    {
        var w = s.Build(new Tuning()); start(w); var r = new Recording(); r.Add(w); while (w.Winner < 0) { w.Step(); r.Add(w); }
        return (new Inquest(s, w.T, w.Log, r, r.Frames.Count - 1, []).Hold(), r, w);
    }
    static int[] Mine(World w) => w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray();
    /// <summary>As the player does it, so that the fight can be played again from its orders.</summary>
    static void Give(World w, Package? p) => w.Issue(new(0, OrderKind.Idle, Mine(w), SetsPackage: true, Package: p));
    static Package Only(string name, params Rule[] rules) => new() { Name = name, Attack = rules.ToList(), LeftAlone = rules.Select(r => r.Clone()).ToList() };

    [Fact] public void SaysSoWhenASquadStoodStillUnderFire()
    {
        // One lobber shells them from farther away than they can shoot, and they were told to hold their ground. With no orders at all they would go after it.
        var t = new Tuning(); var (s, _, w) = Play(new() { Squads = { new(0, UnitKind.Rifle, 6, 14, 15) { Group = 1 }, new(1, UnitKind.Lobber, 1, 14 + t[UnitKind.Lobber].Range + 1.5f, 15) { Attack = new(14, 15), Package = Packages.Straight() } } }, w => w.Issue(new(0, OrderKind.Hold, Mine(w))));
        Assert.Equal(1, w.Winner); Assert.Contains("stood still for", s.Lines[0]); Assert.Contains("without firing back", s.Lines[0]);
    }
    [Fact] public void SaysSoWhenThePackageOnlyEverRan()
    {
        var (s, _, w) = Play(new() { TimeLimit = 40, Squads = { new(0, UnitKind.Rifle, 5, 14, 15) { Group = 1 }, new(1, UnitKind.Runner, 9, 26, 15) { Attack = new(12, 15), Package = Packages.Chaser() } } }, w => { Give(w, Only("Coward", new Rule(Act.BackAway) { Value = 14 })); w.Issue(new(0, OrderKind.Attack, Mine(w), new(20, 15))); });
        Assert.Equal(1, w.Winner); Assert.Contains("Coward backed away from runners", s.Lines[0]); Assert.Contains("moving away", s.Lines[0]); Assert.True(s.Squads[0].Backing > .5f);
    }
    [Fact] public void SaysSoWhenHitsWentIntoShields()
    {
        // Brawlers by hand against shields: whoever goes round wins, so in the first of these that is lost it has to be the shields.
        for (int n = 3; n < 12; n++)
        {
            var (s, _, w) = Play(new() { Squads = { new(0, UnitKind.Brawler, 8, 14, 15) { Group = 1 }, new(1, UnitKind.Shieldbearer, n, 26, 15) { Attack = new(12, 15), Package = Packages.Wall() } } }, w => w.Issue(new(0, OrderKind.Attack, Mine(w), new(24, 15)))); if (w.Winner == 0) continue;
            Assert.Contains("landed on the front of a shield", s.Lines[0]); return;
        }
        Assert.Fail("Eight brawlers walk through eleven shieldbearers now, so this needs another fight.");
    }
    [Fact] public void NamesTheSquadThatNeverFoughtIfItWasNeeded()
    {
        // Over before the brawlers, with nobody left in sight, would come looking for the other squad.
        (Story, World) With(int brawlers) { var (s, _, w) = Play(new() { TimeLimit = 20, Width = 60, Squads = { new(0, UnitKind.Rifle, 3, 30, 15) { Group = 1 }, new(0, UnitKind.Rifle, 8, 4, 28) { Group = 2 }, new(1, UnitKind.Brawler, brawlers, 40, 15) { Attack = new(28, 15) } } }, _ => { }); return (s, w); }
        var (s, w) = With(3); Assert.Equal(1, w.Winner); Assert.Contains(s.Lines, l => l == "Squad 2 never attacked anything."); Assert.Equal(0, s.Squads[1].Shots);
        // Against a crowd that would have beaten everybody, it made no difference.
        (s, w) = With(20); Assert.Equal(1, w.Winner); Assert.DoesNotContain(s.Lines, l => l.Contains("Squad 2 never"));
    }
    [Fact] public void TheSameTroubleInEverySquadIsToldOnce()
    {
        var (s, _, w) = Play(Worlds.TwoRoads(), _ => { }); Assert.Equal(1, w.Winner); Assert.Equal(2, s.Squads.Count);
        Assert.Contains(s.Lines, l => l.StartsWith("Both squads")); Assert.DoesNotContain(s.Lines, l => l.StartsWith("Squad 1 ") || l.StartsWith("Squad 2 "));
    }
    [Fact] public void SaysSoWhenNobodyMet()
    {
        var (s, _, w) = Play(new() { TimeLimit = 5, Squads = { new(0, UnitKind.Rifle, 3, 6, 15), new(1, UnitKind.Brawler, 3, 42, 15) } }, _ => { });
        Assert.Equal(1, w.Winner); Assert.Equal(["Time ran out with 3 enemies still standing. The two sides never met."], s.Lines);
    }
    [Fact] public void CountsHowManyWereAliveWhenTheyGotClose()
    {
        var (s, r, _) = Play(Campaign.All.First(x => x.Id == "overrun"), _ => { }); var line = s.Lines.First(l => l.StartsWith("Brawlers reached")); var m = System.Text.RegularExpressions.Regex.Match(line, @"at 0:(\d\d) with all (\d+)");
        var at = r.Frames.First(f => f.Events.Any(e => e.Kind == EvKind.Hit && f.Units.Any(u => u.Id == e.Unit && u.Team == 0))); Assert.Equal(at.Tick / World.Rate, int.Parse(m.Groups[1].Value)); Assert.Equal(at.Units.Count(u => u.Team == 1), int.Parse(m.Groups[2].Value)); Assert.Equal(r.Frames[0].Units.Count(u => u.Team == 1), int.Parse(m.Groups[2].Value));
    }
    /// <summary>A campaign fight attacked straight ahead with one of the packages it hands out, or with none.</summary>
    /// <param name="Us">What each side lost from the turn on, as a share of the most it ever had.</param>
    sealed record Straight(Scenario Sc, Package? P, Story S, float Us, float Them, int Winner, float Time, int Left, IReadOnlyList<World.Passed> Through);
    /// <summary>All of them, each played once and looked at by the two tests below.</summary>
    static readonly Lazy<List<Straight>> Straights = new(() =>
    {
        var all = Campaign.All.SelectMany(sc => sc.Given.Append(null).Select(p => (sc, p))).ToList(); var got = new Straight[all.Count];
        Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(Enumerable.Range(0, all.Count), System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering), n =>
        {
            var (sc, p) = all[n]; var (s, r, w) = Play(sc, w => { Give(w, p); w.Issue(new(0, OrderKind.Attack, Mine(w), new(sc.Width * .7f, sc.Height / 2))); });
            float Lost(Func<Frame, float> of) { float sum = 0; for (int i = s.TurnedAt + 1; i < r.Frames.Count; i++) sum += MathF.Max(0, of(r.Frames[i - 1]) - of(r.Frames[i])); return sum / r.Frames.Max(of); }
            got[n] = new(sc, p, s, Lost(f => f.Strength0), Lost(f => f.Strength1), w.Winner, w.Time, w.Units.Count(u => u.Team == 0 && u.Kind.IsSoldier()), w.Through);
        });
        return [.. got];
    });
    [Fact] public void TheTurnAlwaysGoesAgainstTheLoser()
    {
        foreach (var x in Straights.Value)
        {
            var s = x.S;
            foreach (var l in s.Lines) { Assert.DoesNotContain(" 1 seconds", l); Assert.DoesNotContain("  ", l); Assert.EndsWith(".", l); }
            // A fight lost at the gate turned when the first of them was about to go through, whoever was winning elsewhere.
            if (x.Through.Count > x.Sc.LetPast) { Assert.InRange(s.TurnedAt, 0, x.Through[0].Tick); Assert.Contains("through the gate", s.Lines[0]); continue; }
            // Where the card is about one squad or one attack, HonestCardTests looks at just that.
            float us = x.Us, them = x.Them;
            // Out of time while they were losing more than we were: nothing turned, so the card must not say it did.
            if (!s.Won && s.Lines[0].StartsWith("Time ran out") && them >= us) { Assert.True(x.Sc.TimeLimit > 0 && x.Time >= x.Sc.TimeLimit - .1f, s.Lines[0]); Assert.DoesNotContain(s.Lines, l => l.Contains("It turned")); continue; }
            if (s.Cause is not { Band: >= 0 } and not { Squad: > 0 } && !s.Lines.Any(l => l.Contains("did the most harm"))) Assert.True(s.Won ? them > us : us > them, $"{x.Sc.Id} with {x.P?.Name ?? "nothing"} turned at {s.TurnedAt / World.Rate}: we lost {us:0%} from there on, they lost {them:0%}. {string.Join(" / ", s.Lines)}");
        }
    }
    [Fact] public void NumbersAddUp()
    {
        foreach (var x in Straights.Value)
        {
            var s = x.S;
            Assert.InRange(s.Lines.Count, 1, 2); Assert.All(s.Squads, q => { Assert.InRange(q.Fighting + q.Moving + q.Backing + q.Waiting, 0, 1.001f); Assert.InRange(q.Left, 0, q.Size); });
            Assert.Equal(x.Left, s.Squads.Sum(q => q.Left));
            log.WriteLine($"{x.Sc.Id} with {x.P?.Name ?? "nothing"}, winner {x.Winner}: {string.Join(" / ", s.Lines)}" + string.Concat(s.Squads.Select(q => $"\n   {q.Name} {q.Package} {q.Left}/{q.Size} dealt {q.Dealt:0} took {q.Taken:0} fight {q.Fighting:P0} move {q.Moving:P0} back {q.Backing:P0} wait {q.Waiting:P0} shots {q.Shots}")));
        }
    }
    [Fact] public void TheCameraGoesToAClashAndNotBetweenTwo()
    {
        var (_, r, _) = Play(Worlds.TwoRoads(), _ => { }); int at = r.TurningPoint(); var p = Story.Action(r, at);
        Assert.True(p.Y is < 26 or > 36, p.ToString()); Assert.Contains(r.Frames[at].Units, u => Vector2.Distance(u.Pos, p) < 8);
    }
}

public class SquadTests
{
    [Fact] public void GoingOnFromAnEarlierMomentForgetsWhoeverWasTrainedLater()
    {
        // Unit 3 died since, 8 and 9 were trained later. From here on somebody else may be number 9, and it need not be a soldier of this squad.
        int now = 0; var g = new ControlGroups(() => now); g.Set(1, [1, 2, 3]); now = 50; g.Add(1, [9]); g.Set(4, [8, 9]); g.Prune(id => id != 3); g.Back(20); g.Revive(id => id < 8); Assert.Equal([1, 2, 3], g[1].Order()); Assert.Equal([1, 2, 3], g.Ever(1).Order()); Assert.Equal([1], g.Keys);
    }
    [Fact] public void GroupsBehaveLikeStarcraft()
    {
        var g = new ControlGroups(); g.Set(1, [1, 2, 3]); g.Set(2, [3, 4]); Assert.Equal([1, 2, 3], g[1]); // units can be in two squads
        g.Set(3, [2, 4], steal: true); Assert.Equal([1, 3], g[1]); Assert.Equal([3], g[2]); g.Add(1, [9]); Assert.Contains(9, g[1]);
        g.Prune(id => id != 9); Assert.DoesNotContain(9, g[1]); Assert.Contains(9, g.Ever(1)); g.Set(1, []); Assert.NotEmpty(g[1]);
        g.Set(4, [3], steal: true); Assert.DoesNotContain(2, g.Keys);
    }
    [Fact] public void TabGoesThroughEachKindAndBackToEveryone()
    {
        UnitKind[] k = [UnitKind.Runner, UnitKind.Rifle, UnitKind.Rifle]; Assert.Equal(UnitKind.Rifle, KindCycle.Next(k, null)); Assert.Equal(UnitKind.Runner, KindCycle.Next(k, UnitKind.Rifle));
        Assert.Null(KindCycle.Next(k, UnitKind.Runner)); Assert.Equal(UnitKind.Runner, KindCycle.Next(k, null, back: true)); Assert.Null(KindCycle.Next([UnitKind.Rifle], null));
    }
    [Fact] public void WarnsAboutTheSquadThatIsLosingAndOnlyThatOne()
    {
        var w = Worlds.TwoRoads().Build(new Tuning()); var kite = Packages.Kite(); var a = w.StartGroups[1].ToHashSet(); var b = w.StartGroups[2].ToHashSet();
        w.Issue(new(0, OrderKind.Idle, a.ToArray(), SetsPackage: true, Package: kite)); w.Issue(new(0, OrderKind.Attack, a.ToArray(), new(30, 14)));
        var wa = new SquadWatch(); var wb = new SquadWatch(); bool aLost = false, bLost = false, bHit = false; wb.See(Frame.Of(w), b, w.T); Assert.Equal(1, wb.State.Health, 3);
        while (w.Winner < 0 && w.Time < 60) { w.Step(); var f = Frame.Of(w); wa.See(f, a, w.T); wb.See(f, b, w.T); aLost |= wa.State.Losing; bLost |= wb.State.Losing; bHit |= wb.State.Hit; }
        Assert.True(bHit); Assert.True(bLost); Assert.False(aLost);
    }
}

public class KeyTests
{
    [Fact] public void NothingClashesToBeginWith() { var k = new KeyMap(); foreach (var a in KeyMap.Actions) Assert.True(k.Clashes(a.Id).Count == 0, a.Id + " clashes with " + string.Join(", ", k.Clashes(a.Id).Select(x => x.Id))); }
    [Fact] public void WarnsOnAClashAndSwapsItAway()
    {
        var k = new KeyMap(); k.Put("stop", "Q"); Assert.Equal("package1", Assert.Single(k.Clashes("stop")).Id); Assert.True(k.AnyClash); k.Put("stop", "S"); Assert.Empty(k.Changed);
        k.Swap("stop", "package1"); Assert.Equal("Q", k["stop"]); Assert.Equal("S", k["package1"]); Assert.False(k.AnyClash);
        k.Put("rules", "Ctrl+1"); Assert.Contains(k.Clashes("rules"), a => a.Id == "squad1"); // Ctrl with a squad's number sets that squad
    }
    [Fact] public void OneKeyCanDoOneThingInAFightAndAnotherInAReplay() { var k = new KeyMap(); Assert.Equal("alert", k.Find("Space", false, false, false, KeyWhen.Fight).Id); Assert.Equal("play", k.Find("Space", false, false, false, KeyWhen.Replay).Id); }
    [Fact] public void AModifierLeftDownDoesNotEatAnOrder() { var k = new KeyMap(); Assert.Equal(("package1", "Ctrl+"), k.Find("Q", true, false, false, KeyWhen.Fight)); k.Put("stop", "Ctrl+Q"); Assert.Equal("stop", k.Find("Q", true, false, false, KeyWhen.Fight).Id); }
    [Fact] public void AnOrderWithCtrlGoesBeforeTheBaseOnTheSameKeyWithoutIt()
    {
        var k = new KeyMap(); const KeyWhen both = KeyWhen.Fight | KeyWhen.Base; k.Put("hold", "Ctrl+Z"); Assert.Empty(k.Clashes("hold"));
        Assert.Equal("hold", k.Find("Z", true, false, false, both).Id); Assert.False(KeyMap.ForBase("hold")); Assert.Equal("train1", k.Find("Z", false, false, false, both).Id); Assert.True(KeyMap.ForBase("train1"));
    }
    [Fact] public void EnterCannotBeGivenToAnythingInAFight()
    {
        // It starts the fight and leads on after it, so an order on it would never be heard. A replay hears it.
        var k = new KeyMap(); foreach (string key in new[] { "Enter", "Kp Enter", "Shift+Enter" }) foreach (var a in KeyMap.Actions) { string was = k[a.Id]; k.Put(a.Id, key); Assert.Equal(a.When == KeyWhen.Replay ? key : was, k[a.Id]); k.Changed.Clear(); }
    }
    [Fact] public void TextsNameTheKeysThePlayerHasNow()
    {
        var k = new KeyMap(); const string kite = "Press A, then click, to attack. A package does it: Kite. Press Q to give it to your squad.", squads = "Press 1 or 2 to pick a squad of 8, and press the number twice. Space jumps to where you're being hit.", train = "Click a barracks and press Z, X, C or V to train. F3 shows your build plan, F4 your packages.";
        Assert.Equal(kite, k.InWords(kite)); k.Put("package1", "F"); k.Put("attack", "Mouse"); Assert.Equal("Press Mouse, then click, to attack. A package does it: Kite. Press F to give it to your squad.", k.InWords(kite));
        k.Put("squad2", "Comma"); k.Put("alert", "Tab"); Assert.Equal("Press 1 or , to pick a squad of 8, and press the number twice. Tab jumps to where you're being hit.", k.InWords(squads));
        k.Put("train2", "J"); k.Put("orders", "F9"); Assert.Equal("Click a barracks and press Z, J, C or V to train. F9 shows your build plan, F4 your packages.", k.InWords(train));
    }
    [Fact] public void NoTextOfAFightLosesAWordToAKey()
    {
        // Every key is moved, so whatever is taken for a key shows up in brackets. A key is named where a sentence or a part of it starts, or after words like "press". A letter anywhere else, as in "Plan B", is more likely not one.
        var k = new KeyMap(); foreach (var a in KeyMap.Actions) k.Put(a.Id, "[" + a.Id + "]"); int named = 0;
        foreach (var s in Campaign.All.Concat(Challenges.All)) foreach (string t in new[] { s.Brief, s.Hint, s.Nudge, s.Lesson })
        {
            string said = k.InWords(t);
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(said, @"\[\w+\]")) { named++; Assert.True(System.Text.RegularExpressions.Regex.IsMatch(said[..m.Index], @"(^|[.,:;!?(] ?|\b([Pp]ress|[Hh]old|[Tt]ap|[Uu]se|[Ww]ith|and|or|then|on) )$"), $"Is {m.Value} a key in \"{said}\"?"); }
        }
        Assert.InRange(named, 10, 1000);
    }
}

public class WordsTests
{
    static readonly Tuning T = new();
    static UnitFrame One(UnitKind k, Act a, bool walking = false) => new() { Kind = k, Package = new() { Attack = { new(a) } }, Rule = 0, Part = Part.Attack, Phase = Phase.Ready, Vel = walking ? new(2, 0) : default, Order = OrderKind.Attack };

    [Fact] public void OnlyThoseWithGunsShoot()
    {
        Assert.Equal("shoot", Words.Doing(One(UnitKind.Rifle, Act.Shoot), T)); Assert.Equal("hit", Words.Doing(One(UnitKind.Brawler, Act.Shoot), T)); Assert.Equal("hit", Words.Doing(One(UnitKind.Runner, Act.Shoot), T));
        string s = RuleText.Describe(new Rule(Act.Shoot, new Condition(Cond.MovedSinceShot))); Assert.Equal(s, Words.For(s, false)); Assert.DoesNotContain("shoot", Words.For(s, true)); Assert.DoesNotContain("shot", Words.For(s, true));
    }
    [Fact] public void WalkingToTheEnemyIsNotShooting() => Assert.Equal("move in", Words.Doing(One(UnitKind.Rifle, Act.Shoot, true), T));
    [Fact] public void WithoutARuleItSaysWhatItWasTold()
    {
        var u = new UnitFrame { Kind = UnitKind.Rifle, Rule = -1, Order = OrderKind.Idle }; Assert.Equal("no orders", Words.Doing(u, T)); u.Order = OrderKind.Move; Assert.Equal("go where told", Words.Doing(u, T));
        u.Package = Packages.Kite(); Assert.Equal("go where told", Words.Doing(u, T)); u.Order = OrderKind.Idle; Assert.Equal("", Words.Doing(u, T));
    }
    [Fact] public void EveryActionHasAShortName()
    {
        foreach (var a in Enum.GetValues<Act>()) { string s = Words.Short(a); Assert.InRange(s.Length, 1, 14); Assert.DoesNotContain(s, c => char.IsUpper(c)); }
    }
    [Fact] public void FindsTheDistancesInARule() => Assert.Equal([4.5f, 6f], Words.Distances(new Rule(Act.BackAway, new Condition(Cond.Reloading), new Condition(Cond.EnemyWithin, 6)) { Value = 4.5f }));
}

public class QueuedSwapTests
{
    static World One(out Unit u) { var s = new Scenario { Squads = { new(0, UnitKind.Rifle, 1, 10, 10), new(1, UnitKind.Depot, 1, 44, 28) } }; var w = s.Build(new Tuning()); u = w.Units[0]; return w; }

    [Fact] public void APackageCanWaitForTheUnitToArrive()
    {
        var w = One(out var u); var kite = Packages.Kite(); var press = Packages.Press();
        w.Issue(new(0, OrderKind.Idle, [u.Id], SetsPackage: true, Package: press)); w.Issue(new(0, OrderKind.Move, [u.Id], new(16, 10))); w.Issue(new(0, OrderKind.Idle, [u.Id], Queue: true, SetsPackage: true, Package: kite)); w.Issue(new(0, OrderKind.Move, [u.Id], new(16, 16), Queue: true)); w.Issue(new(0, OrderKind.Idle, [u.Id], Queue: true, SetsPackage: true));
        bool onKite = false; for (int i = 0; i < 400; i++)
        {
            w.Step(); if (u.Pos.X < 15) Assert.Same(press, u.Package); if (u.Pos.Y is > 11 and < 15) { Assert.Same(kite, u.Package); Assert.Equal(OrderKind.Move, u.Order.Kind); onKite = true; }
        }
        Assert.True(onKite); Assert.Null(u.Package); Assert.Equal(OrderKind.Idle, u.Order.Kind); Assert.Empty(u.Queue);
    }
    [Fact] public void WithNothingToWaitForItHappensAtOnce()
    {
        var w = One(out var u); var kite = Packages.Kite(); w.Issue(new(0, OrderKind.Idle, [u.Id], Queue: true, SetsPackage: true, Package: kite)); w.Step(); Assert.Same(kite, u.Package); Assert.Empty(u.Queue);
    }
    [Theory, InlineData(false), InlineData(true)] public void HoldingGroundIsNothingToWaitFor(bool stay)
    {
        // Holding never ends by itself, and a medic never leaves the friend it was told to stay with. So what is added with Shift happens at once, as it does for somebody without orders.
        var s = new Scenario { Squads = { new(0, stay ? UnitKind.Medic : UnitKind.Rifle, 1, 10, 10), new(0, UnitKind.Rifle, 1, 10, 13), new(1, UnitKind.Depot, 1, 44, 28) } }; var w = s.Build(new Tuning()); var u = w.Units[0]; var kite = Packages.Kite(); var press = Packages.Press(); void Tell(Command c) { w.Issue(c); w.Step(); }
        var still = stay ? new Command(0, OrderKind.Ability, [u.Id], default, w.Units[1].Id) : new(0, OrderKind.Hold, [u.Id]); Tell(still); var kind = u.Order.Kind; Assert.Equal(stay ? OrderKind.Ability : OrderKind.Hold, kind); Assert.False(World.MustWait(u));
        w.Issue(new(0, OrderKind.Idle, [u.Id], Queue: true, SetsPackage: true, Package: kite)); Assert.Same(kite, w.PackageToBe(u)); w.Step(); Assert.Same(kite, u.Package); Assert.Equal(kind, u.Order.Kind); Assert.Contains(w.Events, e => e.Kind == EvKind.PackageSet && e.Other == 1);
        Tell(new(0, OrderKind.Move, [u.Id], new(16, 10), Queue: true)); Assert.Equal(OrderKind.Move, u.Order.Kind); Assert.True(World.MustWait(u)); Tell(new(0, OrderKind.Idle, [u.Id], Queue: true, SetsPackage: true, Package: press)); Assert.Same(kite, u.Package); for (int i = 0; i < 200; i++) w.Step(); Assert.InRange(Vector2.Distance(u.Pos, new(16, 10)), 0, 1); Assert.Same(press, u.Package); Assert.Empty(u.Queue);
    }
    [Fact] public void ANewOrderForgetsIt()
    {
        var w = One(out var u); w.Issue(new(0, OrderKind.Move, [u.Id], new(30, 10))); w.Issue(new(0, OrderKind.Idle, [u.Id], Queue: true, SetsPackage: true, Package: Packages.Kite())); w.Step(); Assert.Single(u.Queue);
        w.Issue(new(0, OrderKind.Move, [u.Id], new(12, 10))); for (int i = 0; i < 200; i++) w.Step(); Assert.Null(u.Package);
    }
    [Fact] public void AskingAUnitWhyNeverTriggersIt()
    {
        var s = new Scenario { Squads = { new(0, UnitKind.Rifle, 1, 10, 10), new(1, UnitKind.Brawler, 1, 13, 10), new(1, UnitKind.Rifle, 1, 15, 10) } }; var w = s.Build(new Tuning()); var u = w.Units[0]; var kite = Packages.Kite(); var press = Packages.Press(); int foe = w.Units[1].Id;
        w.Issue(new(0, OrderKind.Idle, [u.Id], SetsPackage: true, Package: press)); w.Issue(new(0, OrderKind.AttackUnit, [u.Id], default, foe)); w.Issue(new(0, OrderKind.Idle, [u.Id], Queue: true, SetsPackage: true, Package: kite));
        bool asked = false; w.Watching = (x, near) => { if (x != u || w.Get(foe) != null || ReferenceEquals(x.Package, kite)) return; int events = w.Events.Count; w.Think(x, near, x.Package); Assert.Same(press, x.Package); Assert.Single(x.Queue); Assert.Equal(events, w.Events.Count); asked = true; };
        w.Get(foe)!.Hp = 1; for (int i = 0; i < 200 && u.Hp > 0 && !ReferenceEquals(u.Package, kite); i++) w.Step(); Assert.True(asked); Assert.Same(kite, u.Package);
    }
}

public class WaypointTests
{
    [Theory, InlineData(6), InlineData(16)] public void ASquadFlowsPastAWaypointInsteadOfQueueingForIt(int n)
    {
        var s = new Scenario { Squads = { new(0, UnitKind.Rifle, n, 10, 14), new(1, UnitKind.Depot, 1, 44, 28) } }; var w = s.Build(new Tuning()); var ids = w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray();
        w.Issue(new(0, OrderKind.Move, ids, new(12, 14))); w.Issue(new(0, OrderKind.Move, ids, new(22, 14), Queue: true)); w.Issue(new(0, OrderKind.Move, ids, new(22, 22), Queue: true));
        // The way is about 19 long: allow a second and a half more than one unit alone needs.
        float alone = 20 / w.Units[0].S.Speed; for (int i = 0; i < (alone + 1.5f) * 30; i++) w.Step();
        Assert.All(w.Units.Where(u => u.Team == 0), u => { Assert.Equal(OrderKind.Idle, u.Order.Kind); Assert.InRange(System.Numerics.Vector2.Distance(u.Pos, new(22, 22)), 0, 3.5f); });
    }
}

public class TurnWordsTests(ITestOutputHelper log)
{
    static Recording Play(Scenario sc, out World w) { w = sc.Build(new Tuning()); var mine = w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(); w.Issue(new(0, OrderKind.Attack, mine, new(sc.Width * .7f, sc.Height / 2))); var r = new Recording(); r.Add(w); while (w.Winner < 0 && w.Tick < 60 * 90) { w.Step(); r.Add(w); } return r; }

    [Fact] public void EveryFightSaysWhatHappenedWhereItTurned()
    {
        foreach (var sc in Campaign.All)
        {
            var r = Play(sc, out var w); int at = r.TurningPoint(w.Winner == 0 ? 1 : 0); string s = TurnWords.Say(r, at, w.Winner == 0 ? 1 : 0); log.WriteLine($"{sc.Id} at {at}: {s}");
            if (s == "") continue; Assert.EndsWith(".", s); Assert.StartsWith(w.Winner == 0 ? "They lost" : s.StartsWith("Squad ") ? "Squad " : "Your ", s);
        }
    }
    [Fact] public void NamesTheSquadThatFellAndWhatDidIt()
    {
        var sc = new Scenario { Squads = { new(0, UnitKind.Rifle, 1, 10, 8) { Group = 1 }, new(0, UnitKind.Rifle, 3, 10, 24) { Group = 2 }, new(1, UnitKind.Brawler, 8, 14, 24) } }; var r = Play(sc, out var w); var mine = r.Frames[0].Units.Where(u => u.Team == 0).ToList(); const int crowd = 2;
        int fell = r.Frames.FindIndex(f => f.Events.Any(e => e.Kind == EvKind.Death && mine.Any(m => m.Id == e.Unit && m.Tag == crowd))); string s = TurnWords.Say(r, Math.Max(0, fell - 30), 0); log.WriteLine(s);
        Assert.Matches("^Squad 2 lost (all 3|[12] of 3) to brawlers in 3 seconds\\.$", s); Assert.Equal("", TurnWords.Say(r, 0, 0, 5));
    }
    [Fact] public void WhoeverFallsAfterTheEndIsNotCounted()
    {
        // The clock ends it while the last of them are being cut down, and what comes after it is only there to be looked at.
        Scenario Last(float limit) => new() { TimeLimit = limit, Squads = { new(0, UnitKind.Rifle, 6, 10, 24) { Group = 1 }, new(1, UnitKind.Brawler, 9, 14, 24) } }; var whole = Play(Last(60), out _); int Left(Frame f) => f.Units.Count(u => u.Team == 0);
        int end = whole.Frames.FindIndex(f => Left(f) <= 3); var sc = Last(end * World.Dt); var r = Play(sc, out var w); int over = r.Frames.Count - 1, left = Left(r.Frames[over]); Assert.Equal(1, w.Winner); Assert.InRange(left, 2, 3); for (int i = 0; i < 60; i++) { w.Step(); r.Add(w); } Assert.True(Left(r.Frames[^1]) < left, "nobody fell after the end, so this says nothing");
        int at = over - 45, were = Left(r.Frames[at]); string s = TurnWords.Say(r, at, 0); log.WriteLine(s); Assert.StartsWith($"Your squad lost {were - left} of {were} to brawlers", s); Assert.EndsWith(" in 2 seconds.", s);
    }
}

public class WinWordsTests
{
    /// <summary>What the result says about a fight that is won by holding out, against a crowd that is too far away or only just gets there.</summary>
    static (string Line, int Killed, int Left) Held(float seconds, float from, UnitKind foe, int many)
    {
        var s = new Scenario { SurviveFor = seconds, Width = 90, Squads = { new(0, UnitKind.Rifle, 6, 10, 14) { Group = 1 }, new(1, foe, many, from, 14) { Attack = new(10, 14) } } }; var w = s.Build(new Tuning()); var r = new Recording(); r.Add(w); while (w.Winner < 0) { w.Step(); r.Add(w); }
        Assert.Equal(0, w.Winner); var card = Story.Of(r, w.T, w.Winner); Assert.Equal(0, card.Lost); return (string.Join(" ", card.Lines), card.Killed, w.Units.Count(u => u.Team == 1));
    }
    [Fact] public void AWinByTheClockDoesNotSayThatAllOfThemFell()
    {
        var (line, killed, left) = Held(5, 80, UnitKind.Brawler, 9); Assert.Equal(0, killed); Assert.Equal(9, left); Assert.Equal("Nobody fell on either side.", line);
        (line, killed, left) = Held(20, 24, UnitKind.Runner, 2); Assert.Equal(0, left); Assert.Equal($"You took down all {killed} without losing anybody.", line);
    }
}

public class KeyHintTests
{
    static KeyHints New(params string[] told) => new(told.ToHashSet());

    [Fact] public void BorrowingIsNamedAfterTwoQuickRoundTripsAndOnlyOnce()
    {
        var h = New(); Assert.Null(h.Switched(10, "T", "Kite", "Manual")); Assert.Null(h.Switched(12, "Q", "Manual", "Kite")); Assert.Null(h.Switched(20, "T", "Kite", "Manual"));
        Assert.Equal("Try holding T instead of tapping it. Kite comes back when you let go.", h.Switched(23, "Q", "Manual", "Kite"));
        for (int i = 0; i < 4; i++) { Assert.Null(h.Switched(30 + i * 4, "T", "Kite", "Manual")); Assert.Null(h.Switched(32 + i * 4, "Q", "Manual", "Kite")); }
    }
    [Fact] public void ChangingPlansIsNotBorrowing()
    {
        // A new package for each wave, a slow way back, and trips that are minutes apart.
        var h = New(); for (int i = 0; i < 6; i++) Assert.Null(h.Switched(i * 9, i % 2 == 0 ? "W" : "Q", i % 2 == 0 ? "Kite" : "Press", i % 2 == 0 ? "Press" : "Kite"));
        for (int i = 0; i < 3; i++) { Assert.Null(h.Switched(100 + i * 90, "T", "Kite", "Manual")); Assert.Null(h.Switched(102 + i * 90, "Q", "Manual", "Kite")); }
        // Three packages in a row lead nowhere twice, and neither does a selection on several.
        h = New(); Assert.Null(h.Switched(1, "Q", "Manual", "Kite")); Assert.Null(h.Switched(2, "W", "Kite", "Press")); Assert.Null(h.Switched(3, "E", "Press", "Encircle")); Assert.Null(h.Switched(4, "Q", null, "Kite")); Assert.Null(h.Switched(5, "E", "Kite", "Encircle"));
    }
    [Fact] public void VisitingASquadIsNamedAfterTwoTripsWithAnOrder()
    {
        var h = New(); Assert.Null(h.Picked(1, "2", 2, 1)); h.Ordered(); Assert.Null(h.Picked(2, "1", 1, 2)); h.Ordered(); Assert.Null(h.Picked(9, "2", 2, 1)); h.Ordered();
        Assert.Equal("Try holding 2 while you give the order. Squad 1 comes back when you let go.", h.Picked(10, "1", 1, 2)); Assert.Null(h.Picked(12, "2", 2, 1)); h.Ordered(); Assert.Null(h.Picked(13, "1", 1, 2));
    }
    [Fact] public void LookingAroundWithoutAnOrderIsNoVisit()
    {
        var h = New(); for (int i = 0; i < 5; i++) { Assert.Null(h.Picked(i * 4, "2", 2, 1)); Assert.Null(h.Picked(i * 4 + 1, "1", 1, 2)); Assert.Null(h.Picked(i * 4 + 1.2, "1", 1, 1)); }
    }
    [Fact] public void WhoeverUsesTheKeyIsNotToldAboutIt()
    {
        var h = New(); h.Learned(KeyHints.Borrow); for (int i = 0; i < 3; i++) { Assert.Null(h.Switched(i * 5, "T", "Kite", "Manual")); Assert.Null(h.Switched(i * 5 + 1, "Q", "Manual", "Kite")); }
        Assert.Null(New(KeyHints.Walk).Walking(9, true, "A"));
    }
    [Fact] public void WalkingIntoFireIsSaidOnceItLasts()
    {
        var h = New(); for (int i = 0; i < 50; i++) Assert.Null(h.Walking(1 / 30.0, true, "A")); Assert.Null(h.Walking(1 / 30.0, false, "A")); string? said = null; int n = 0;
        for (int i = 0; i < 300; i++) if (h.Walking(1 / 30.0, true, "A") is { } s) { said = s; n++; } Assert.Equal(1, n); Assert.Equal("Right-click only walks. Press A, then click, and they fight on the way.", said);
    }
}
