using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

/// <summary>After a win: which press of a package key won it, and that nothing is claimed that was not tried.</summary>
public class WonByTests(ITestOutputHelper log)
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null) => new(k, v, t);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Package P(string name, params Rule[] r) => new() { Name = name, Attack = r.ToList(), LeftAlone = r.Select(x => x.Clone()).ToList() };
    // Packages and fights of its own, and lopsided ones, so that a change to the game's numbers does not upset what is tested here.
    static readonly Package Asleep = P("Asleep", R(Act.HoldStill)), Awake = P("Awake", R(Act.AimNearest), R(Act.Shoot)), Alert = P("Alert", R(Act.AimNearest), R(Act.Shoot), R(Act.HoldStill));
    /// <summary>Only shoots at runners. Everybody else may walk up to it.</summary>
    static readonly Package Picky = P("Picky", new Rule(Act.AimType, []) { Type = UnitKind.Runner }, R(Act.Shoot, C(Cond.TargetIs, 0, UnitKind.Runner)), R(Act.HoldStill));

    /// <summary>Ten riflemen, and somebody coming for them.</summary>
    static Scenario One(params Squad[] more) => new() { Id = "one", Title = "One", Width = 60, Height = 40, TimeLimit = 90, Squads = [new(0, UnitKind.Rifle, 10, 12, 20) { Group = 1 }, new(1, UnitKind.Brawler, 3, 30, 20) { Attack = new(12, 20), Package = Packages.Chaser() }, .. more] };
    /// <summary>Two lanes, far apart, with a gate behind each squad. Neither squad can be in both places, so each lane has to be held by its own.</summary>
    static Scenario Two() => new()
    {
        Id = "two", Title = "Two", Width = 60, Height = 60, TimeLimit = 90, Gates = [new(0, 8, 2, 8), new(0, 44, 2, 8)],
        Squads = [new(0, UnitKind.Rifle, 10, 12, 12) { Group = 1 }, new(0, UnitKind.Rifle, 10, 12, 48) { Group = 2 }, new(1, UnitKind.Brawler, 4, 30, 12) { Attack = new(1, 12), Package = Packages.Chaser() }, new(1, UnitKind.Brawler, 4, 30, 48) { Attack = new(1, 48), Package = Packages.Chaser() }],
    };
    static int[] Mine(World w, int squad = 0) => w.Units.Where(u => u.Team == 0 && u.Alive && (squad == 0 || u.Tag == squad)).Select(u => u.Id).ToArray();
    static void Give(World w, Package? p, int squad = 0, bool back = false) => w.Issue(new(0, OrderKind.Idle, Mine(w, squad), SetsPackage: true, Package: p, Loop: back));

    /// <summary>Plays a fight. The hand is told how long ago the first blow fell in the first squad's part of it, which is less than zero before that.</summary>
    static (World W, Recording Rec) Play(Scenario s, Action<World, int> hand)
    {
        var w = s.Build(new Tuning()); var rec = new Recording(); rec.Add(w); int first = -1;
        while (w.Winner < 0) { hand(w, first < 0 ? -1 : w.Tick - first); w.Step(); rec.Add(w); if (first < 0 && w.Events.Any(e => e.Kind is EvKind.Hit or EvKind.Blocked && (w.StartGroups[1].Contains(e.Unit) || w.StartGroups[1].Contains(e.Other)))) first = w.Tick; } return (w, rec);
    }
    WonBy Ask(Scenario s, World w, out WonWith? won, int off = 0) { var look = new WonBy(new(s, new Tuning(), w.Log, [], w.Tick + off)); won = look.Look(default, 60); log.WriteLine($"{won?.Text ?? "nothing"}   ({string.Join(", ", look.Changes.Select(c => (c.Late ? "" : "went in: ") + c.InWords))}; {look.Fights} fights)"); return look; }
    /// <summary>The same orders without some of them, given just as they were, in a fight of its own.</summary>
    static int Without(Scenario s, World w, Func<int, Command, bool> leave) { var x = s.Build(new Tuning()); int i = 0; while (x.Winner < 0) { for (; i < w.Log.Count && w.Log[i].Tick <= x.Tick; i++) if (!leave(w.Log[i].Tick, w.Log[i].Cmd)) x.Issue(w.Log[i].Cmd); x.Step(); } return x.Winner; }
    static string At(int tick) => $"{tick / World.Rate / 60}:{tick / World.Rate % 60:00}";

    [Fact]
    public void ThePressThatWonIsNamed()
    {
        int at = 0; var s = One(); var (w, rec) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Asleep); if (since == 15) { at = w.Tick; Give(w, Awake); } }); Assert.Equal(0, w.Winner);
        Ask(s, w, out var won); Assert.Equal($"Awake at {At(at)} won this. Without it you lose.", won?.Text); Assert.Equal(at, won!.At);
        // And that is true: the same orders without that one lose.
        Assert.Equal(1, Without(s, w, (tick, c) => tick == at && c.SetsPackage)); Assert.Equal(0, Without(s, w, (_, _) => false));
        Assert.Equal($"Asleep, then Awake at {At(at)}", Story.Of(rec, new(), 0).Squads.Single().Ran[0]);
    }

    [Fact]
    public void ItSaysTheSameEveryTime()
    {
        var s = Two(); var (w, _) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Asleep); if (since == 15) Give(w, Awake, 1); if (since == 25) Give(w, Alert, 2); if (since == 60) Give(w, Alert, 1); }); Assert.Equal(0, w.Winner);
        int was = SideWork.Threads; var all = new HashSet<string?>(); try { foreach (int n in new[] { 1, 2, 4, 1, 4 }) { SideWork.Threads = n; Ask(s, w, out var won); all.Add(won?.Text); } } finally { SideWork.Threads = was; } Assert.NotNull(Assert.Single(all));
    }

    [Fact]
    public void AUselessPressIsNeverNamed()
    {
        // Two packages that do the same, so the change cannot have mattered.
        var s = One(); var (w, _) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Awake); if (since == 20) Give(w, Alert); }); Assert.Equal(0, w.Winner); Ask(s, w, out var won); Assert.DoesNotContain(" at ", won?.Text ?? ""); Assert.Empty(won?.Named ?? []);
        // The first press won it. The second came when only runners were left, and either package can deal with those.
        int press = 0; s = Lent(); (w, _) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Asleep); if (since == 15) { press = w.Tick; Give(w, Awake); } if (since == 240) Give(w, Picky); }); Assert.Equal(0, w.Winner); var look = Ask(s, w, out won); Assert.Equal(2, look.Changes.Count(c => c.Late)); Assert.Equal($"Awake at {At(press)} won this. Without it you lose.", won?.Text);
    }

    [Fact]
    public void ChangesThatOnlyWonItTogetherAreToldTogether()
    {
        // Either one would have been in time, so nothing is lost by leaving out one of them.
        var s = One(); var (w, _) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Asleep); if (since == 10) Give(w, Awake); if (since == 25) Give(w, Alert); }); Assert.Equal(0, w.Winner); Ask(s, w, out var won); Assert.Equal("Your package changes won this together. No single one decided it.", won?.Text);
    }

    [Fact]
    public void APressBeforeTheFirstBlowIsHowTheyWentIn()
    {
        // Everybody would lose with their rifles asleep, and the change came in time. But it was no change of plan, because nothing had happened yet.
        var s = One(); var (w, rec) = Play(s, (w, _) => { if (w.Tick == 0) Give(w, Asleep); if (w.Tick == 30) Give(w, Awake); }); Assert.Equal(0, w.Winner); var look = Ask(s, w, out var won); Assert.DoesNotContain(look.Changes, c => c.Late); Assert.Empty(won?.Named ?? []); Assert.Equal("Awake", Story.Of(rec, new(), 0).Squads.Single().Ran[0]);
    }

    /// <summary>Brawlers first, whom only the lent package shoots at, and a few runners later on, whom the old one can deal with.</summary>
    static Scenario Lent() => One(new Squad(1, UnitKind.Runner, 2, 50, 20) { At = 16, Attack = new(12, 20), Package = Packages.Chaser() });

    [Fact]
    public void AHeldKeyIsOneThing()
    {
        int at = 0, up = 0; var s = Lent(); var (w, _) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Picky); if (since == 15) { at = w.Tick; Give(w, Awake); } if (since == 240) { up = w.Tick; Give(w, Picky, 0, true); } }); Assert.Equal(0, w.Winner); Assert.True(w.Tick > up + 60, "It was over before the key came up.");
        var look = Ask(s, w, out var won); Assert.Equal(2, look.Changes.Count); Assert.Equal($"Awake at {At(at)} won this. Without it you lose.", won?.Text); Assert.Equal(1, Without(s, w, (tick, c) => tick == at || tick == up));
    }

    [Fact]
    public void AKeyThatCameUpWithTheNextOneDownIsOverAsWell()
    {
        // One key put them to sleep, the next one woke them, and then the first came up, which changes nothing by itself. When the second comes up, they are back on what they had before both.
        int at = 0; var s = One(); var (w, _) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Awake); if (since == 15) Give(w, Asleep); if (since == 25) { at = w.Tick; Give(w, Alert); } if (since == 40) Give(w, Awake, 0, true); }); Assert.Equal(0, w.Winner);
        // Without the second key they sleep a moment longer and win all the same, so it is not what won.
        Assert.Equal(0, Without(s, w, (tick, _) => tick == at)); var look = Ask(s, w, out var won); Assert.Equal(["Awake", "Asleep", "Alert"], look.Changes.Select(c => c.Name)); Assert.Empty(won?.Named ?? []);
    }

    [Fact]
    public void AKeyHitTwiceIsOnePress()
    {
        int at = 0; var s = One(); var (w, _) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Asleep); if (since is 15 or 18 or 21) { if (since == 15) at = w.Tick; Give(w, Awake); } }); Assert.Equal(0, w.Winner);
        var look = Ask(s, w, out var won); Assert.Equal(2, look.Changes.Count); Assert.Equal($"Awake at {At(at)} won this. Without it you lose.", won?.Text);
    }

    [Fact]
    public void WithSeveralSquadsItSaysWhich()
    {
        int one = 0, two = 0; var s = Two(); var (w, rec) = Play(s, (w, since) => { if (w.Tick == 0) { Give(w, Asleep, 1); Give(w, Awake, 2); } if (since == 15) { one = w.Tick; Give(w, Awake, 1); } }); Assert.Equal(0, w.Winner);
        Ask(s, w, out var won); Assert.Equal($"Awake for squad 1 at {At(one)} won this. Without it you lose.", won?.Text); Assert.Equal([1], won!.Named[0].Squads); Assert.Equal([$"Asleep, then Awake at {At(one)}", "Awake"], Story.Of(rec, new(), 0).Squads.Select(q => q.Ran[0]));
        // Both squads were woken in time, and either one left asleep is a fight lost.
        (w, _) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Asleep); if (since == 15) { one = w.Tick; Give(w, Awake, 1); } if (since == 40) { two = w.Tick; Give(w, Alert, 2); } }); Assert.Equal(0, w.Winner);
        Ask(s, w, out won); Assert.Equal($"Awake for squad 1 at {At(one)} and Alert for squad 2 at {At(two)} won this. Without either one you lose.", won?.Text);
        // Everybody at once.
        (w, _) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Asleep); if (since == 15) { one = w.Tick; Give(w, Awake); } }); Assert.Equal(0, w.Winner); Ask(s, w, out won); Assert.Equal($"Awake for everyone at {At(one)} won this. Without it you lose.", won?.Text);
    }

    /// <summary>The numbers are the player's, and may be on other soldiers by the end of the fight.</summary>
    [Fact]
    public void ASquadIsWhoeverHadTheNumberThen()
    {
        int one = 0, later = 0; var s = Two(); int[] a = [], b = []; var (w, _) = Play(s, (w, since) => { if (w.Tick == 0) { a = Mine(w, 1); b = Mine(w, 2); Give(w, Asleep, 1); Give(w, Awake, 2); } if (since == 15) { one = w.Tick; Give(w, Awake, 1); } if (since == 60) later = w.Tick; }); Assert.Equal(0, w.Winner); Assert.InRange(later, one + 1, w.Tick - 1);
        WonWith? Won(params SquadsAt[] squads) => new WonBy(new(s, new Tuning(), w.Log, [], w.Tick, squads)).Look(default, 60);
        SquadsAt As(int[] first, int[] second, int from = 0) => SquadsAt.Of(new Dictionary<int, int[]> { [1] = first, [2] = second }, from);
        // With the two numbers swapped from the start it was squad 2, and what is swapped later on changes nothing about it.
        var won = Won(As(b, a)); Assert.Equal($"Awake for squad 2 at {At(one)} won this. Without it you lose.", won?.Text); Assert.Equal([2], won!.Named[0].Squads); Assert.Equal(a.Order(), won.Named[0].Units.Order());
        won = Won(As(a, b), As(b, a, later)); Assert.Equal($"Awake for squad 1 at {At(one)} won this. Without it you lose.", won?.Text); Assert.Equal([1], won!.Named[0].Squads); Assert.Equal(a.Order(), won.Named[0].Units.Order());
    }

    [Fact]
    public void APackageThatWonItAloneIsSaidToHave()
    {
        // Kite against brawlers is the first thing the game teaches: standing still loses, backing off wins.
        var s = Kiters(); var (w, _) = Play(s, (w, _) => { if (w.Tick == 0) { Give(w, Packages.Kite()); w.Issue(new(0, OrderKind.Attack, Mine(w), new(40, 20))); } }); Assert.Equal(0, w.Winner); Ask(s, w, out var won); Assert.Equal("Kite won this. The same orders without it lose.", won?.Text); Assert.Equal(1, Without(s, w, (_, c) => c.SetsPackage));
    }

    /// <summary>Brawlers who never move and never hit anybody. Left alone they stand there until the time is up.</summary>
    static Squad Sleepers(int count, float x) => new(1, UnitKind.Brawler, count, x, 20) { Package = Asleep };

    [Fact]
    public void RunningOutOfTimeIsLosingToo()
    {
        int at = 0; var s = One(Sleepers(2, 15.5f)); s.Squads[1] = new(1, UnitKind.Runner, 2, 30, 20) { Attack = new(12, 20), Package = Packages.Chaser() };
        var (w, _) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Picky); if (since == 15) { at = w.Tick; Give(w, Awake); } }); Assert.Equal(0, w.Winner); Assert.True(w.Time < s.TimeLimit - 65);
        Ask(s, w, out var won); Assert.Equal($"Awake at {At(at)} won this. Without it you lose.", won?.Text); Assert.Equal(1, Without(s, w, (tick, _) => tick == at));
    }

    [Fact]
    public void OrdersByHandGetTheirDue()
    {
        // Everybody comes for the one gate, and the second squad stands far away from it. Any package would do, and so would none, but somebody has to send that squad over in time.
        foreach (var p in new[] { Awake, null })
        {
            var s = new Scenario { Id = "apart", Title = "Apart", Width = 60, Height = 60, TimeLimit = 90, Gates = [new(0, 8, 2, 8)], Squads = [new(0, UnitKind.Rifle, 9, 14, 12) { Group = 1 }, new(0, UnitKind.Rifle, 9, 14, 44) { Group = 2 }, new(1, UnitKind.Brawler, 9, 50, 12) { At = 9, Attack = new(1, 12), Package = Packages.Chaser() }] };
            var (w, _) = Play(s, (w, _) => { if (w.Tick == 0 && p != null) Give(w, p); if (w.Tick == 30) w.Issue(new(0, OrderKind.Move, Mine(w, 2), new(14, 16))); }); Assert.Equal(0, w.Winner);
            Ask(s, w, out var won); Assert.Equal($"Your own orders won this. {(p == null ? "Attacking alone loses." : "The packages alone lose.")}", won?.Text); Assert.Equal(1, Without(s, w, (_, c) => !c.SetsPackage));
        }
    }

    /// <summary>More brawlers than riflemen can shoot down standing still.</summary>
    static Scenario Kiters() => new() { Id = "kiters", Title = "Kiters", Width = 60, Height = 40, TimeLimit = 90, Squads = [new(0, UnitKind.Rifle, 8, 30, 20) { Group = 1 }, new(1, UnitKind.Brawler, 8, 50, 20) { Attack = new(30, 20), Package = Packages.Chaser() }] };

    [Fact]
    public void AFightThatDoesNotComeOutTheSameSaysNothing()
    {
        var s = One(); var (w, _) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Asleep); if (since == 15) Give(w, Awake); }); var look = Ask(s, w, out var won, 40); Assert.Null(won); Assert.True(look.Differs);
    }

    [Fact]
    public void ALossSaysNothingAndItStopsWhenToldTo()
    {
        var s = One(); var (w, _) = Play(s, (w, _) => { if (w.Tick == 0) Give(w, Asleep); }); Assert.Equal(1, w.Winner); Ask(s, w, out var won); Assert.Null(won);
        (w, _) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Asleep); if (since == 15) Give(w, Awake); }); using var stop = new CancellationTokenSource(); stop.Cancel(); Assert.ThrowsAny<OperationCanceledException>(() => new WonBy(new(s, new Tuning(), w.Log, [], w.Tick)).Look(stop.Token));
        var look = new WonBy(new(s, new Tuning(), w.Log, [], w.Tick)); Assert.Null(look.Look(default, 0)); Assert.True(look.GaveUp);
    }

    [Fact]
    public void ARowNamesTwoPackagesAtMost()
    {
        var s = One(); var (_, rec) = Play(s, (w, since) => { if (w.Tick == 0) Give(w, Asleep); if (since is 15 or 25 or 35 or 45) Give(w, since % 20 == 15 ? Awake : Alert); }); var ran = Story.Of(rec, new(), 0).Squads.Single().Ran;
        Assert.Matches(@"^Asleep, then Awake at \d:\d\d and 3 more$", ran[0]); Assert.Equal("Asleep, then Awake and 3 more", ran[1]); Assert.Equal("Asleep and 4 more", ran[2]);
    }
}

/// <summary>
/// The first line on the result of a win, checked in many fights by somebody who has not read how it was found: every fight is played again with the log as it is, only without what the line names, and then it has to be lost.
/// WINS=300 looks at that many random fights instead of the usual handful, and SEED=1234 at one of them.
/// </summary>
public class HonestWinTests(ITestOutputHelper log)
{
    static int Env(string name, int usual) => int.TryParse(Environment.GetEnvironmentVariable(name), out int n) ? n : usual;

    [Fact]
    public void WhatWonItIsTrue()
    {
        int one = Env("SEED", -1), n = one >= 0 ? 1 : Env("WINS", 40); var said = new string?[n + Campaign.All.Count]; int won = 0, told = 0, named = 0, wrong = 0;
        Parallel.For(0, one >= 0 ? 1 : said.Length, new() { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
        {
            Scenario s; World w; List<Package> keys; if (i < n) { var g = Macrocraft.Tests.Game.Play(one >= 0 ? one : i); (s, w, keys) = (g.S, g.W, g.Offer); } else { s = Campaign.All[i - n]; if (!Solutions.For.TryGetValue(s.Id, out var steps)) return; keys = s.Given; w = Solutions.Run(s, 1, 0, null, steps); }
            if (w.Winner != 0 || s.Economy) return; Interlocked.Increment(ref won); var look = new WonBy(new(s, w.T, w.Log, keys, w.Tick)); var it = look.Look(default, 120); string who = i < n ? $"seed {(one >= 0 ? one : i)} {s.Id}" : s.Id;
            if (it == null) { said[i] = $"{who}: nothing{(look.Differs ? ", IT DID NOT COME OUT THE SAME" : "")}"; return; } Interlocked.Increment(ref told); if (it.Named.Count > 0) Interlocked.Increment(ref named);
            var bad = Lies(s, w, it).ToList(); if (bad.Count > 0) Interlocked.Increment(ref wrong); said[i] = $"{who}: {it.Text}{string.Concat(bad.Select(b => "\n   ** " + b))}";
        });
        foreach (var x in said) if (x != null) log.WriteLine(x); log.WriteLine($"{won} wins, {told} explained, {named} by a key that was pressed, {wrong} of them wrongly."); Assert.True(wrong == 0, string.Join("\n", said.Where(x => x?.Contains("**") == true)));
        Assert.DoesNotContain(said, x => x?.Contains("NOT COME OUT") == true); if (one < 0) Assert.True(told > 0, "no win was explained, so nothing was checked");
    }

    static IEnumerable<string> Lies(Scenario s, World w, WonWith it)
    {
        bool Sets(Command c) => c.Team == 0 && c.SetsPackage; string Clock(int tick) => $"{tick / World.Rate / 60}:{tick / World.Rate % 60:00}";
        int Again(Func<int, Command, Command?> give, bool bare = false)
        {
            var x = s.Build(w.T); int i = 0; while (x.Winner < 0)
            {
                for (; i < w.Log.Count && w.Log[i].Tick <= x.Tick; i++) if (give(i, w.Log[i].Cmd) is { } c) x.Issue(c);
                if (bare && x.Units.Where(u => u.Team == 0 && u.Package != null).Select(u => u.Id).ToArray() is { Length: > 0 } on) x.Issue(new(0, OrderKind.Idle, on, SetsPackage: true)); x.Step();
            }
            return x.Winner;
        }
        if (Again((_, c) => c) != 0) yield return "the same orders do not win";
        foreach (var x in it.Named)
        {
            var press = w.Log.Select((l, i) => (l.Tick, l.Cmd, i)).Where(l => l.Tick == x.Tick && Sets(l.Cmd) && (l.Cmd.Package?.Name ?? "Manual") == x.Name).ToList(); if (press.Count == 0) { yield return $"nobody pressed {x.Name} at {x.Tick}"; continue; }
            if (it.Named.Count <= 2 && !it.Text.Contains($"{x.Name}{x.Who} at {Clock(x.Tick)}")) yield return "it says another time or name";
            // The press and every later one of the same key for the same squad, up to the next change: hitting it twice is no second idea.
            var ids = press.SelectMany(p => p.Cmd.Units).ToHashSet(); var gone = press.Select(p => p.i).ToHashSet(); foreach (var (l, i) in w.Log.Select((l, i) => (l, i)).Where(y => y.l.Tick >= x.Tick && Sets(y.l.Cmd) && !gone.Contains(y.i) && y.l.Cmd.Units.Any(ids.Contains))) { if (l.Cmd.Package?.Name != x.Package?.Name) break; gone.Add(i); }
            if (Again((i, c) => gone.Contains(i) ? null : c) == 0) yield return $"without {x.InWords} the same orders win all the same";
        }
        if (it.Named.Count > 0) yield break;
        if (it.Text.StartsWith("Your own orders")) { if (Again((_, c) => Sets(c) || c.Kind == OrderKind.Attack || c.Team != 0 ? c : null) == 0) yield return "attacking alone wins"; }
        else if (Again((_, c) => Sets(c) ? null : c, true) == 0) yield return "without any package the same orders win";
    }
}
