using System.Numerics; using Macrocraft.Sim; using Xunit;

/// <summary>Copying a fight, giving a player's orders again, and finding the last moment that one key press would still have won.</summary>
public class LastChanceTests
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null) => new(k, v, t);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Package P(string name, params Rule[] r) => new() { Name = name, Attack = r.ToList(), LeftAlone = r.Select(x => x.Clone()).ToList() };
    // Packages and fights of its own, and lopsided ones, so that a change to the game's numbers does not upset what is tested here.
    static readonly Package Asleep = P("Asleep", R(Act.HoldStill)), Awake = P("Awake", R(Act.AimNearest), R(Act.Shoot)), Coward = P("Coward", R(Act.AimNearest), new Rule(Act.BackAway, C(Cond.EnemyWithin, 12)) { Value = 14 }, R(Act.HoldStill));

    /// <summary>Riflemen asleep on their feet, and somebody coming for them.</summary>
    static Scenario Sleepers(int mine = 10, int theirs = 4, params Squad[] more) => new()
    {
        Id = "sleepers", Title = "Sleepers", Width = 60, Height = 40, TimeLimit = 90,
        Squads = [new(0, UnitKind.Rifle, mine, 12, 20) { Group = 1, Package = Asleep }, new(1, UnitKind.Brawler, theirs, 34, 20) { Attack = new(12, 20), Package = Packages.Chaser() }, .. more],
    };
    /// <summary>Somebody far away who does nothing, so that the fight goes on once the others are dead.</summary>
    static readonly Squad Far = new(1, UnitKind.Brawler, 1, 50, 6) { Package = Asleep };
    static Command Pack(IEnumerable<int> ids, Package? p) => new(0, OrderKind.Idle, ids.ToArray(), SetsPackage: true, Package: p);
    static int[] Mine(World w, int squad = 0) => w.Units.Where(u => u.Team == 0 && u.Alive && u.Kind.IsSoldier() && (squad == 0 || u.Tag == squad)).Select(u => u.Id).ToArray();
    static World Play(Scenario s, Action<World>? each = null) { var w = s.Build(new Tuning()); while (w.Winner < 0) { each?.Invoke(w); w.Step(); } return w; }

    // ---------------------------------------------------------------- copying a fight

    static ulong Print(World w)
    {
        ulong h = 14695981039346656037; void Mix(int v) { h ^= (uint)v; h *= 1099511628211; } void F(float v) => Mix(BitConverter.SingleToInt32Bits(v));
        Mix(w.Tick); Mix(w.Winner); foreach (var u in w.Units) { Mix(u.Id); F(u.Pos.X); F(u.Pos.Y); F(u.Hp); F(u.Facing); Mix((int)u.Order.Kind); Mix(u.Target); } foreach (var x in w.Shells) { F(x.Impact.X); Mix(x.Lands); } F(w.Minerals[0]); F(w.Minerals[1]); return h;
    }
    public static IEnumerable<object[]> EveryFight() => Campaign.All.Concat(Challenges.All).Select(s => s.Id).Concat(["abilities", "skirmish"]).Select(x => new object[] { x });
    static Scenario Find(string id) => id switch
    {
        "abilities" => new() { Width = 60, Height = 40, TimeLimit = 60, Squads = { new(0, UnitKind.Harpooner, 3, 14, 20) { Group = 1 }, new(0, UnitKind.Medic, 3, 12, 24) { Group = 2 }, new(0, UnitKind.Keg, 4, 16, 16) { Group = 3 }, new(1, UnitKind.Harpooner, 3, 40, 20) { Attack = new(14, 20), Package = Packages.Chaser() }, new(1, UnitKind.Jammer, 2, 42, 22) { Attack = new(14, 20) }, new(1, UnitKind.Lobber, 3, 44, 18) { Attack = new(14, 20), Package = Packages.Behind() } } },
        "skirmish" => Skirmish.Make(Level.Sergeant, Opening.Rush),
        _ => Campaign.All.Concat(Challenges.All).First(s => s.Id == id),
    };

    /// <summary>A copy taken in the middle of a fight must play on exactly like the fight it was taken from, and leave that one alone.</summary>
    [Theory, MemberData(nameof(EveryFight))]
    public void ACopyPlaysOnTheSame(string id)
    {
        const int most = 75 * World.Rate; var s = Find(id); var t = new Tuning(); var w = s.Build(t); var bot = new HumanBot(s, BotSkill.Good, new(), 3); var prints = new List<ulong>(); while (w.Winner < 0 && w.Tick < most) { bot.Act(w); w.Step(); prints.Add(Print(w)); }
        var log = w.Log.ToList(); w = s.Build(t); int at = 0; var copies = new List<(World W, int At)>(); void Next(World x, ref int i) { while (i < log.Count && log[i].Tick <= x.Tick) x.Issue(log[i++].Cmd); x.Step(); }
        while (w.Tick < prints.Count)
        {
            if (w.Tick == prints.Count / 6 || w.Tick == prints.Count / 2 || w.Tick == prints.Count * 5 / 6) { var c = w.Fork(); int i = at; while (c.Tick < prints.Count) { Next(c, ref i); if (Print(c) != prints[c.Tick - 1]) Assert.Fail($"The copy taken at {w.Tick} went another way at {c.Tick}."); } }
            Next(w, ref at); if (Print(w) != prints[w.Tick - 1]) Assert.Fail($"The fight itself went another way at {w.Tick}, so a copy of it changed something.");
        }
    }

    /// <summary>The simulated player above has no rules that are kept up for a while, so those get a test of their own: a copy taken in the middle of one carries on with it.</summary>
    [Theory, InlineData(UnitKind.Rifle, UnitKind.Brawler), InlineData(UnitKind.Brawler, UnitKind.Rifle), InlineData(UnitKind.Lobber, UnitKind.Runner)]
    public void ACopyGoesOnWithARuleThatIsBeingKeptUp(UnitKind mine, UnitKind theirs)
    {
        // Once hurt they leave for three seconds, and a reflex of its own takes them out of it for one and a half.
        var p = Packages.CatchBreath(); p.Reflexes.Add(new(Act.BackAway, C(Cond.EnemyWithin, 1), C(Cond.HealthBelow, 80)) { Value = 4, For = 1.5f }); int kept = 0; var copies = new List<World>();
        var s = new Scenario { Width = 60, Height = 40, TimeLimit = 40, Squads = [new(0, mine, 9, 16, 20) { Group = 1, Package = p }, new(1, theirs, 9, 34, 20) { Attack = new(12, 20), Package = Packages.Chaser() }] };
        var w = s.Build(new Tuning()); w.Issue(new(0, OrderKind.Attack, Mine(w), new(34, 20)));
        while (w.Winner < 0)
        {
            if (w.Tick % 10 == 5 && w.Units.Any(u => u.Keep.Rule != null || u.KeepReflex.Rule != null)) { kept++; copies.Add(w.Fork()); } if (copies.Count > 12) copies.RemoveAt(0);
            w.Step(); foreach (var c in copies) { c.Step(); if (Print(c) != Print(w)) Assert.Fail($"A copy went another way at {w.Tick}."); }
        }
        Assert.True(kept > 3, $"Only {kept} copies were made while a rule was kept up.");
    }

    // ---------------------------------------------------------------- giving the old orders again

    /// <summary>A lost fight in which the squad is woken up at one second instead, up to just after the tick given.</summary>
    static (World W, Echo E, OrderBook B) Again(Scenario s, World lost, int until, Package? press, bool handsOff = false, Action<World, Echo>? then = null)
    {
        var book = new OrderBook(s, new Tuning(), lost.Log, [Awake]); Assert.True(book.Read()); Assert.Equal(lost.Tick, book.End); var w = s.Build(new Tuning()); var e = new Echo(book, 0, handsOff);
        while (w.Tick <= until && w.Winner < 0) { e.Give(w); if (w.Tick == 30) { var c = Pack(Mine(w, 1), press); w.Issue(c); e.Took(c); then?.Invoke(w, e); } w.Step(); }
        return (w, e, book);
    }

    [Fact]
    public void WithNothingNewTheOldOrdersGiveTheOldFight()
    {
        var s = Campaign.All.First(x => x.Squads.Count(q => q.Team == 0) > 1); var t = new Tuning(); var w = s.Build(t); var bot = new HumanBot(s, BotSkill.Good, new(), 5); while (w.Winner < 0) { bot.Act(w); w.Step(); }
        var book = new OrderBook(s, t, w.Log, []); Assert.True(book.Read()); var again = s.Build(t); var e = new Echo(book, 0); while (again.Winner < 0) { e.Give(again); again.Step(); } Assert.Equal(Print(w), Print(again));
    }

    [Fact]
    public void AnOrderToWhatWasLeftOfASquadIsAnOrderToTheSquad()
    {
        // One brawler among six sleepers: some are gone by the time of the order, but not all.
        int left = 0; int[] two = []; var s = Sleepers(6, 1, Far); var lost = Play(s, w => { if (w.Tick == 600) { var us = Mine(w); left = us.Length; w.Issue(new(0, OrderKind.Move, us, new(20, 8))); } if (w.Tick == 640) { two = Mine(w)[..2]; w.Issue(new(0, OrderKind.Move, two, new(8, 32))); } });
        Assert.InRange(left, 3, 5); var (now, _, _) = Again(s, lost, 602, Awake); Assert.Equal(6, Mine(now).Length); Assert.All(now.Units.Where(u => u.Team == 0), u => { Assert.Equal(OrderKind.Move, u.Order.Kind); Assert.InRange(Vector2.Distance(u.Order.Point, new(20, 8)), 0, 4); });
        // Two picked out by hand are just those two.
        (now, _, _) = Again(s, lost, 642, Awake); Assert.Equal(two, now.Units.Where(u => u.Team == 0 && Vector2.Distance(u.Order.Point, new(8, 32)) < 4).Select(u => u.Id));
    }

    [Fact]
    public void AClickOnSomebodyDeadBecomesAnAttackOnThatPlace()
    {
        var where = Vector2.Zero; var s = Sleepers(6, 1, Far);
        var lost = Play(s, w => { if (w.Tick == 600) { var foe = w.Units.First(u => u.Team == 1); where = foe.Pos; w.Issue(new(0, OrderKind.AttackUnit, Mine(w), default, foe.Id)); } });
        var (now, _, _) = Again(s, lost, 601, Awake); Assert.Single(now.Units, u => u.Team == 1); Assert.All(now.Units.Where(u => u.Team == 0), u => { Assert.NotEqual(OrderKind.AttackUnit, u.Order.Kind); if (u.Order.Kind == OrderKind.Attack) Assert.InRange(Vector2.Distance(u.Order.Point, where), 0, 4); });
    }

    [Theory, InlineData(0), InlineData(80)]
    public void SomebodyWhoGotAwayDoesNotHideThoseAfterHim(int from)
    {
        // A runner is through the gate long before the click, and gone. Whoever has a later number than his is still known by it, also to somebody who only comes in after that.
        int foe = 0; var s = Sleepers(6, 2); s.Gates = [new(0, 2, 2, 8)]; s.LetPast = 2; s.Squads.InsertRange(1, [new(1, UnitKind.Runner, 1, 5, 6) { Attack = new(1, 6), Package = Packages.Raider() }, new(1, UnitKind.Shieldbearer, 1, 19, 20) { Package = Asleep }]);
        var lost = Play(s, w => { if (w.Tick == 80) Assert.Equal(1, w.GotAway[1]); if (w.Tick == 90) w.Issue(new(0, OrderKind.AttackUnit, Mine(w), default, foe = w.Units.First(u => u.Kind == UnitKind.Shieldbearer).Id)); }); Assert.Equal(1, lost.Winner);
        var book = new OrderBook(s, new Tuning(), lost.Log, [Awake]); Assert.True(book.Read()); var now = World.Rerun(s, new Tuning(), lost.Log, from); var e = new Echo(book, from); e.Took(new(0, OrderKind.Idle, [], SetsPackage: true));
        while (now.Tick <= 90) { e.Give(now); now.Step(); } Assert.All(now.Units.Where(u => u.Team == 0), u => Assert.Equal((OrderKind.AttackUnit, foe), (u.Order.Kind, u.Order.Target)));
    }

    [Fact]
    public void UnitsThePlayerTouchesGetNoMoreOfTheOldOrders()
    {
        var s = Sleepers(6, 1, Far); var lost = Play(s, w => { if (w.Tick == 300) w.Issue(new(0, OrderKind.Move, Mine(w), new(20, 8))); }); int mine = 0;
        var (now, _, _) = Again(s, lost, 301, Awake, false, (w, e) => { mine = Mine(w)[0]; var c = new Command(0, OrderKind.Hold, [mine]); w.Issue(c); e.Took(c); });
        foreach (var u in now.Units.Where(u => u.Team == 0)) Assert.Equal(u.Id == mine ? OrderKind.Hold : OrderKind.Move, u.Order.Kind);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void HandsOffKeepsOnlyTheAttacks(bool handsOff)
    {
        var s = Sleepers(6, 1, Far); var lost = Play(s, w => { if (w.Tick == 200) w.Issue(new(0, OrderKind.Attack, Mine(w), new(30, 8))); if (w.Tick == 240) w.Issue(new(0, OrderKind.Move, Mine(w), new(8, 32))); if (w.Tick == 250) w.Issue(Pack(Mine(w), Asleep)); });
        var (now, _, _) = Again(s, lost, 251, Awake, handsOff); Assert.All(now.Units.Where(u => u.Team == 0), u => { Assert.Equal(handsOff ? OrderKind.Attack : OrderKind.Move, u.Order.Kind); Assert.Equal(handsOff ? "Awake" : "Asleep", u.Package?.Name); });
    }

    // ---------------------------------------------------------------- what counts as a chance

    [Fact]
    public void APressThatWinsOnlyAtOneMomentIsNoChance()
    {
        Assert.Null(LastChance.Sure(100, (at, _) => at == 100)); Assert.Null(LastChance.Sure(100, (at, _) => at is >= 92 and <= 108));
        Assert.Equal((90, 100), LastChance.Sure(100, (at, _) => at is >= 90 and <= 110));
        // One moment that loses, in the third of a second before, moves it forward to where every single one wins.
        Assert.Equal((80, 105), LastChance.Sure(100, (at, _) => at is >= 80 and <= 120 and not 107));
        // Winning in most of the nudged copies is enough, winning in half of them is not.
        Assert.Equal((80, 110), LastChance.Sure(100, (at, copy) => at is >= 80 and <= 120 && copy <= LastChance.Enough)); Assert.Null(LastChance.Sure(100, (at, copy) => at is >= 80 and <= 120 && copy < LastChance.Enough));
        // The very first moment has nothing before it, and a long run of winning moments does not mean going back to its beginning.
        Assert.Equal((0, 10), LastChance.Sure(0, (at, _) => at <= 20)); Assert.Equal(75, LastChance.Sure(1000, (at, _) => at <= 1000) is { } x ? x.Last - x.From : -1);
    }

    /// <summary>Presses the key in a fight of its own, without any help from the search.</summary>
    static bool WinsAt(Scenario s, World lost, Chance c, int at)
    {
        var w = World.Rerun(s, new Tuning(), lost.Log, at); w.Issue(Pack(Mine(w, c.Squad ?? 0), c.Package)); while (w.Winner < 0) w.Step(); return w.Winner == 0;
    }

    [Fact]
    public void FindsTheLastMomentToWakeUp()
    {
        var s = Sleepers(); var lost = Play(s); Assert.Equal(1, lost.Winner); var search = new LastChance(new(s, new Tuning(), lost.Log, [Awake, Coward])); var c = search.Look(); Assert.NotNull(c); Assert.False(c.HandsOff); Assert.True(search.Holds(c));
        // Without a package a rifle also shoots at the nearest, so taking the sleeping one away wakes them up just as well, and either can hold out a few steps longer.
        Assert.Contains(c.Package?.Name, new[] { "Awake", null });
        Assert.InRange(c.Last, 60, lost.Tick - LastChance.Slack); foreach (int at in new[] { c.From, (c.From + c.Last) / 2, c.Last, c.Last + LastChance.Slack }) Assert.True(WinsAt(s, lost, c, at), $"Lost when pressed at {at}."); Assert.False(WinsAt(s, lost, c, lost.Tick - 5));
        // The answer does not depend on which thread was first.
        Assert.Equal(c.Last, new LastChance(new(s, new Tuning(), lost.Log, [Awake, Coward])).Look()!.Last);
    }

    [Fact]
    public void SaysSoWhenNoKeyWouldHaveDone()
    {
        var s = Sleepers(1, 12); var lost = Play(s); Assert.Null(new LastChance(new(s, new Tuning(), lost.Log, [Awake, Coward])).Look());
    }

    /// <summary>A press that won by luck is not told as a chance. But it did win, so what is said instead may not deny it.</summary>
    [Fact]
    public void WhatOnlyLuckWouldHaveWonIsNotDenied()
    {
        // Which of these sizes needs luck depends on the game's numbers, so the first one that does is taken.
        static bool OnlyLuck(int mine) { var s = Sleepers(mine); var lost = Play(s); if (lost.Winner != 1) return false; var x = new LastChance(new(s, new Tuning(), lost.Log, [Awake, Coward])); return x.Look() == null && x.Tries.Any(t => t.LastWin >= 0); }
        Assert.Contains(new[] { 7, 8, 6, 9, 5 }, OnlyLuck); Assert.Contains("for sure", LastChance.None);
    }

    /// <summary>Somebody who keeps putting the squad back to sleep would undo any press, so the result has to ask for hands off. It only does so when it must.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void AsksForHandsOffOnlyWhenTheOldHandsWouldUndoIt(bool toTheEnd)
    {
        var s = Sleepers(); var lost = Play(s, w => { if (w.Tick % 20 == 10 && (toTheEnd || w.Tick < 60)) w.Issue(Pack(Mine(w), Asleep)); }); Assert.Equal(1, lost.Winner);
        var search = new LastChance(new(s, new Tuning(), lost.Log, [Awake, Asleep])); var c = search.Look(); Assert.NotNull(c); Assert.Contains(c.Package?.Name, new[] { "Awake", null }); Assert.Equal(toTheEnd, c.HandsOff); Assert.True(search.Holds(c));
    }

    [Fact]
    public void ASquadIsWhoeverHadTheNumberAtThatMoment()
    {
        // Long after it was decided the player gathers the last two under 1. The key that wins is one for the ten who were squad 1 when there was still a chance.
        var s = Sleepers(10, 4, Far); int late = 0; int[] all = [], two = []; var lost = Play(s, w => { if (w.Tick == 0) all = Mine(w); if (late == 0 && Mine(w) is { Length: < 4 } left) { late = w.Tick; two = left[..2]; w.Issue(SquadNumbers.Order(1, two)); } });
        var search = new LastChance(new(s, new Tuning(), lost.Log, [Awake], lost.Tick, [SquadsAt.Of([KeyValuePair.Create(1, all)]), SquadsAt.Of([KeyValuePair.Create(1, two)], late)])); var c = search.Look(); Assert.NotNull(c); Assert.Equal(1, c.Squad); Assert.InRange(c.Last, 1, late - 1);
        // Once the key is pressed more of them live, and squad 1 does not shrink to two all the same.
        var (w, e) = search.Open(c); var press = search.Answer(w, c)!; Assert.InRange(press.Units.Length, 5, 10); w.Issue(press); e.Took(press); while (w.Winner < 0) { w.Step(); e.Give(w); } Assert.Equal(0, w.Winner); Assert.True(w.Tick > late, $"won at {w.Tick}, before the numbers changed at {late}"); Assert.All(w.Units.Where(u => u.Team == 0), u => Assert.Equal(0, u.Regrouped));
    }

    [Fact]
    public void ASquadThatArrivesLaterCanBeTheOne()
    {
        // The first squad is far too small. The second arrives at six seconds, and could have won it.
        var s = Sleepers(1, 4, new Squad(0, UnitKind.Rifle, 12, 6, 20) { Group = 2, At = 6, Package = Asleep, Attack = new(12, 20) }); var lost = Play(s); Assert.Equal(1, lost.Winner); var c = new LastChance(new(s, new Tuning(), lost.Log, [Awake])).Look();
        Assert.NotNull(c); Assert.True(c.Last > 6 * World.Rate); Assert.True(c.Squad is 2 or null); Assert.True(WinsAt(s, lost, c, c.Last));
    }

    [Fact]
    public void TheGoalDecidesNotTheBodyCount()
    {
        // Cowards run out of the ring and live. Whoever is awake stays and holds it, and nobody has to be killed for that.
        var s = Sleepers(10, 2); s.Spots = [new(12, 20)]; s.SpotSize = 5; s.HoldFor = 20; s.TimeLimit = 32; var lost = Play(s, w => { if (w.Tick == 0) w.Issue(Pack(Mine(w), Coward)); }); Assert.Equal(1, lost.Winner); Assert.NotEmpty(Mine(lost));
        var c = new LastChance(new(s, new Tuning(), lost.Log, [Coward, Awake])).Look(); Assert.NotNull(c); Assert.True(WinsAt(s, lost, c, c.Last));
    }

    [Fact]
    public void AFightThatDoesNotComeOutTheSameIsLeftAlone()
    {
        var s = Sleepers(); var lost = Play(s); Assert.False(new OrderBook(s, new Tuning(), lost.Log, [], lost.Tick + 40).Read()); Assert.Throws<InvalidOperationException>(() => new LastChance(new(s, new Tuning(), lost.Log, [Awake], lost.Tick + 40)).Look());
    }

    [Fact]
    public void StopsWhenToldTo()
    {
        var s = Sleepers(12, 30, new Squad(1, UnitKind.Brawler, 20, 54, 20) { Attack = new(12, 20), At = 50 }); s.Squads[0] = s.Squads[0] with { Package = Coward }; var lost = Play(s); using var stop = new CancellationTokenSource(); stop.CancelAfter(30);
        // Counted in fights and not in seconds, because a busy PC takes its time to say so. Nobody stops this one: it plays 2835 of them.
        var look = new LastChance(new(s, new Tuning(), lost.Log, Packages.Starter())); Assert.Throws<OperationCanceledException>(() => look.Look(stop.Token)); Assert.InRange(look.Fights, 0, 1000);
    }

    [Fact]
    public void ToldToStopBeforeItBeginsItLeavesAtOnceAndCanBeAskedAgain()
    {
        var s = Sleepers(); var lost = Play(s, w => { if (w.Tick == 0) w.Issue(Pack(Mine(w), Asleep)); }); OrderBook Book() => new(s, new Tuning(), lost.Log, [Awake]); using var stop = new CancellationTokenSource(); stop.Cancel();
        var book = Book(); var look = new LastChance(book); Assert.Throws<OperationCanceledException>(() => look.Look(stop.Token)); Assert.Equal(-1, book.Winner); Assert.Equal(0, look.Fights);
        // Whatever it had read by then must not count twice.
        var c = look.Look(); var fresh = new LastChance(Book()).Look(); Assert.NotNull(c); Assert.NotNull(fresh); Assert.Equal((fresh.From, fresh.Last, fresh.Squad, fresh.HandsOff, fresh.Package?.Name), (c.From, c.Last, c.Squad, c.HandsOff, c.Package?.Name));
    }

    /// <summary>In real fights, whichever way they go: whatever the search promises has to come true when the fight is played from the start, at any moment it was promised for.</summary>
    [Theory, InlineData("three-fronts"), InlineData("the-big-one"), InlineData("change-of-plan"), InlineData("habits"), InlineData("false-face"), InlineData("follow-the-ring")]
    public void PromisesComeTrueInRealFights(string id)
    {
        var s = Find(id); var t = new Tuning(); var w = s.Build(t); var keys = Packages.Starter().Take(4).ToList(); w.Issue(Pack(Mine(w), keys[0])); while (w.Winner < 0) { if (w.Tick % 45 == 0) foreach (var g in w.Units.Where(u => u.Team == 0 && u.Order.Kind == OrderKind.Idle).GroupBy(u => u.Tag)) w.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), w.Units.Where(u => u.Team == 1).Select(u => u.Pos).DefaultIfEmpty(g.First().Pos).MinBy(p => Vector2.Distance(p, g.First().Pos)))); w.Step(); }
        if (w.Winner == 0) return; var search = new LastChance(new(s, t, w.Log, keys)); if (search.Look() is not { } c) return; Assert.InRange(c.Last - c.From, Math.Min(c.Last, LastChance.Slack), 75); Assert.True(search.Holds(c)); Assert.True(search.Holds(c, Enumerable.Range(c.From, c.Last - c.From).Where(at => at % 3 == 1).ToArray()));
    }
}
