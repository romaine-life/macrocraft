using System.Numerics; using System.Text.Json; using Macrocraft.Sim; using Xunit;

public class LastTryTests
{
    // Two squads far apart, each with somebody walking at it. No campaign numbers here: those change.
    static Scenario Two() => new() { Id = "two", Width = 60, Height = 60, Squads = { new(0, UnitKind.Rifle, 4, 14, 12) { Group = 1 }, new(0, UnitKind.Rifle, 4, 14, 48) { Group = 2 }, new(1, UnitKind.Brawler, 3, 30, 12) { Attack = new(12, 12) }, new(1, UnitKind.Brawler, 3, 44, 48) { Attack = new(12, 48) } } };
    static readonly Package A = Packages.Kite(), B = Packages.Press(), C = Packages.Encircle(); static readonly Package?[] Slots = [A, B, C, null];
    static int KeyOf(Package p) => Array.FindIndex(Slots, x => x?.Name == p.Name);
    static void Give(World w, int squad, Package? p, int n = 99) => w.Issue(new(0, OrderKind.Idle, w.StartGroups[squad].Take(n).ToArray(), SetsPackage: true, Package: p));
    /// <summary>Plays with changes at moments counted from when the first squad meets the enemy.</summary>
    static (Dictionary<int, OnKey?[]> Had, World W, int Met) Play(Scenario s, params (int After, Action<World> Do)[] acts)
    {
        World Run(int met, Recording r)
        {
            var w = s.Build(new Tuning()); r.Add(w); while (w.Winner < 0 && w.Time < 60) { foreach (var (after, act) in acts) if (met >= 0 && w.Tick == Math.Max(0, met + after)) act(w); w.Step(); r.Add(w); } return w;
        }
        int Met(Recording r) => r.Frames.FindIndex(f => f.Events.Any(e => e.Kind == EvKind.Hit));
        var plain = new Recording(); Run(-1, plain); var rec = new Recording(); var w = Run(Met(plain), rec); return (LastTry.Of(rec, KeyOf), w, Met(rec));
    }
    static string? All(OnKey?[] q) { Assert.Single(q.Distinct()); return q[0]?.Name; }

    [Fact] public void ASquadComesBackWithWhatItTookIn()
    {
        var (had, _, _) = Play(Two(), (-999, w => { Give(w, 1, A); Give(w, 2, B); })); Assert.Equal(A.Name, All(had[1])); Assert.Equal(B.Name, All(had[2]));
        var w = Two().Build(new Tuning()); foreach (var (p, ids) in LastTry.Deal(w, had, Slots)) w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: p)); w.Flush();
        Assert.All(w.StartGroups[1], id => Assert.Same(A, w.Get(id)!.Package)); Assert.All(w.StartGroups[2], id => Assert.Same(B, w.Get(id)!.Package));
    }

    [Fact] public void ChangingYourMindOnTheWayCountsAndSwitchingMidFightDoesNot()
    {
        var (had, _, _) = Play(Two(), (-999, w => Give(w, 1, A)), (-15, w => Give(w, 1, B)), (20, w => Give(w, 1, C))); Assert.Equal(B.Name, All(had[1]));
    }

    [Fact] public void ALateFirstPackageStillCounts()
    {
        // Given after the fighting had begun, when some of the squad may already be dead.
        var (had, _, _) = Play(Two(), (45, w => Give(w, 1, A))); Assert.Equal(A.Name, All(had[1])); Assert.Null(All(had[2]));
    }

    [Fact] public void ASquadLeftOnManualStaysOnManual() { var (had, _, _) = Play(Two()); Assert.Null(All(had[1])); Assert.Empty(LastTry.Deal(Two().Build(new Tuning()), had, Slots)); }

    [Fact] public void ASplitSquadStaysSplit()
    {
        var (had, _, _) = Play(Two(), (-999, w => { Give(w, 1, A); Give(w, 1, B, 2); })); Assert.Equal([B.Name, B.Name, A.Name, A.Name], had[1].Select(x => x!.Name));
    }

    [Fact] public void AnEditedCopyTakesThePlaceOfTheOriginal()
    {
        var had = new OnKey(0, "Loose kite"); var mine = Packages.Kite(); mine.Name = "My loose kite";
        Assert.Same(mine, LastTry.Find(had, [mine, B, null, null])); // the copy landed on the same key
        var same = Packages.Kite(); same.Name = "Loose kite"; Assert.Same(same, LastTry.Find(had, [B, same, null, null])); // moved to another key
        Assert.Null(LastTry.Find(had, [null, B, null, null])); Assert.Null(LastTry.Find(null, [mine, B, null, null])); Assert.Null(LastTry.Find(new(-1, "Gone"), [mine, B, null, null]));
    }

    [Fact] public void ASquadThatChangedSizeAllGetsWhatMostHad()
    {
        var (had, _, _) = Play(Two(), (-999, w => { Give(w, 1, A); Give(w, 1, B, 1); })); var s = Two(); s.Squads[0] = s.Squads[0] with { Count = 7 }; var deal = LastTry.Deal(s.Build(new Tuning()), had, Slots);
        Assert.Equal(7, Assert.Single(deal).Units.Length); Assert.Same(A, deal[0].P);
    }

    [Fact] public void SurvivesTheSaveFile()
    {
        var all = new Dictionary<string, Dictionary<int, OnKey?[]>> { ["two"] = new() { [1] = [new(0, "Kite"), null], [2] = [null] } }; var back = JsonSerializer.Deserialize<Dictionary<string, Dictionary<int, OnKey?[]>>>(JsonSerializer.Serialize(all))!;
        Assert.Equal(all["two"][1], back["two"][1]); Assert.Equal(all["two"][2], back["two"][2]);
    }

    [Fact] public void StartingWithPackagesReplaysExactly()
    {
        var w = Two().Build(new Tuning()); var ids = w.StartGroups[1].ToArray(); w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: A)); w.Flush(); for (int i = 0; i < 200; i++) w.Step();
        var again = World.Rerun(Two(), new Tuning(), w.Log, 200); Assert.Equal(w.Units.Select(u => (u.Id, u.Pos, u.Hp, u.Package)), again.Units.Select(u => (u.Id, u.Pos, u.Hp, u.Package)));
    }

    /// <summary>Taking over from a replay: whoever is on a package in the picture is on it in the fight as well, also when it was handed over at that very moment, with the clock standing still.</summary>
    [Fact] public void TakingOverKeepsThePackagesOnShow()
    {
        var s = Two(); var w = s.Build(new Tuning()); var rec = new Recording(); rec.Add(w); Give(w, 1, A); Paused(); Give(w, 2, B); Paused(); void Paused() { w.Flush(); rec.Frames[^1] = Frame.Of(w); }
        while (w.Winner < 0 && w.Time < 60) { w.Step(); rec.Add(w); if (w.Tick == 90) { Give(w, 1, C); Give(w, 2, null, 2); Paused(); } }
        foreach (int at in new[] { 0, 1, 89, 90, 91, 200 })
        {
            var over = World.Rerun(s, new Tuning(), w.Log, at); over.Repack(rec.Frames[at], w.Log); Assert.Equal(rec.Frames[at].Units.Select(u => (u.Id, u.Pos, u.Hp, u.Package)), over.Units.Select(u => (u.Id, u.Pos, u.Hp, u.Package)));
            // The fight that goes on from there can be replayed in its turn.
            for (int i = 0; i < 60; i++) over.Step(); var again = World.Rerun(s, new Tuning(), over.Log, over.Tick); Assert.Equal(over.Units.Select(u => (u.Id, u.Pos, u.Hp, u.Package)), again.Units.Select(u => (u.Id, u.Pos, u.Hp, u.Package)));
        }
    }
    /// <summary>And squads keep the numbers the player gave them, which a retry does before the clock runs.</summary>
    [Fact] public void TakingOverKeepsTheSquadNumbers()
    {
        var s = Two(); var w = s.Build(new Tuning()); var rec = new Recording(); rec.Add(w); void Number(int g, params int[] ids) { w.Issue(SquadNumbers.Order(g, ids)); w.Flush(); rec.Frames[^1] = Frame.Of(w); } var first = w.StartGroups[1].ToArray(); Number(5, first[..2]);
        while (w.Tick < 120) { w.Step(); rec.Add(w); if (w.Tick == 90) Number(7, first[1..]); }
        foreach (var (at, own) in new[] { (0, "5 5 1 1"), (1, "5 5 1 1"), (89, "5 5 1 1"), (90, "5 5 7 7"), (91, "5 5 7 7") }) { var over = World.Rerun(s, new Tuning(), w.Log, at); over.Repack(rec.Frames[at], w.Log); Assert.Equal(own, string.Join(" ", first.Select(id => over.Get(id)!.SquadKey))); }
    }
    /// <summary>The same for what the base does by itself: a plan that was started before the clock ran is running in the first picture.</summary>
    [Fact] public void TakingOverKeepsThePlanThatRan()
    {
        var s = Skirmish.Make(Level.Recruit, Opening.Steady); var w = s.Build(new Tuning()); var rec = new Recording(); rec.Add(w); w.Issue(new(0, OrderKind.Idle, [], Plan: new() { Name = "Workers", Lines = { new(PlanAct.Train) { UpTo = 30 } } }, StandingOn: true)); w.Flush(); rec.Frames[^1] = Frame.Of(w);
        while (w.Tick < 90) { if (w.Tick == 60) w.Issue(new(0, OrderKind.Idle, [], StandingOn: false)); w.Step(); rec.Add(w); }
        foreach (int at in new[] { 0, 1, 59, 70 }) { var over = World.Rerun(s, new Tuning(), w.Log, at); over.Repack(rec.Frames[at], w.Log); Assert.Equal("Workers", over.Bases[0].Plan?.Name); Assert.Equal(at < 60, over.Bases[0].PlanOn); }
    }
}

public class WaveTests
{
    static Scenario Waves(string brief = "") => new() { Brief = brief, Width = 80, Height = 30, Squads = { new(0, UnitKind.Rifle, 6, 8, 15) { Group = 1 }, new(1, UnitKind.Brawler, 1, 70, 15), new(1, UnitKind.Rifle, 3, 70, 15) { At = 5 }, new(1, UnitKind.Shieldbearer, 2, 74, 15) { At = 6 }, new(1, UnitKind.Runner, 8, 70, 15) { At = 12 } } };
    static WaveWatch After(Scenario s, float seconds, int seen = 0, bool sees = false)
    {
        var w = s.Build(new Tuning()); w.NoFog = sees; var v = new WaveWatch(s, seen); v.See(Frame.Of(w)); while (w.Time < seconds) { w.Step(); v.See(Frame.Of(w)); } return v;
    }

    [Fact] public void SquadsThatComeTogetherAreOneWave() { var all = Wave.Of(Waves()); Assert.Equal([0f, 5f, 12f], all.Select(w => w.At)); Assert.Equal("rifles and shieldbearers", all[1].Name); }
    [Fact] public void SaysOnlyWhatThePlayerMayKnow()
    {
        Assert.Equal("Wave 1 of 3, more to come", After(Waves(), 1).Say()); Assert.Equal("Wave 2 of 3, one more to come", After(Waves(), 8).Say());
        Assert.Equal("Wave 1 of 3, rifles and shieldbearers next", After(Waves("Brawlers, then rifles behind a shieldbearer."), 1).Say()); // told
        Assert.Equal("Wave 2 of 3, runners next", After(Waves(), 8, seen: 3).Say()); // met in an earlier try
        Assert.Equal("Wave 3 of 3, the last", After(Waves(), 13).Say());
    }
    [Fact] public void AWaveIsKnownOnceItHasBeenSeenAndNotBefore() { Assert.Equal(0, After(Waves(), 13).Seen); Assert.Equal(1, After(Waves(), 4, sees: true).Seen); Assert.Equal(3, After(Waves(), 13, sees: true).Seen); }
    [Fact] public void AnOrdinaryFightHasNoWaves()
    {
        var s = Waves(); s.Squads.RemoveRange(2, 3); var v = After(s, 1); Assert.False(v.Any); Assert.Equal("", v.Say()); Assert.Equal(0, v.Strength(new Tuning()));
    }
    [Fact] public void TheBarIsNeverWonWhileMoreIsComing()
    {
        var t = new Tuning(); for (int at = 0; at < 11; at++) Assert.True(After(Waves(), at).Strength(t) > 0); Assert.Equal(0, After(Waves(), 13).Strength(t));
        // A wave nobody has told the player about must not give its size away.
        var big = Waves(); big.Squads[^1] = big.Squads[^1] with { Count = 40 }; Assert.Equal(After(Waves(), 8).Strength(t), After(big, 8).Strength(t)); Assert.True(After(big, 8, seen: 3).Strength(t) > After(Waves(), 8, seen: 3).Strength(t));
    }
    [Fact] public void DecoysAreNoHintOfWhatComesAfterThem()
    {
        // Two decoys walk up first, and nobody knows about the rest: the bar starts level, and never looks won.
        var t = new Tuning(); var s = Waves(); s.Squads[1] = s.Squads[1] with { Kind = UnitKind.Decoy, Count = 2 }; var v = After(s, 1); float ours = 6 * t[UnitKind.Rifle].Cost; Assert.Equal(ours, v.Strength(t), 1f);
        var (us, them, late) = v.Shares(ours, 0, t); Assert.Equal(.5f, us, .01f); Assert.Equal(0, them); Assert.Equal(.5f, late, .01f);
        // Once a wave that fights has come, the next ones count like that one.
        Assert.Equal(Wave.Of(s)[1].Strength(t), After(s, 8).Strength(t), 1f);
    }
    [Fact] public void WhatIsComingCanAlwaysBeSeenOnTheBar()
    {
        // Every fight of the game, at every second, with an army so big that nothing else would show, and whatever the player already knows.
        var t = new Tuning(); int waves = 0;
        foreach (var s in Campaign.All.Concat(Challenges.All)) foreach (int seen in new[] { 0, 99 })
        {
            var v = new WaveWatch(s, seen); if (!v.Any) { Assert.Equal((1f, 0f, 0f), v.Shares(1e6f, 0, t)); continue; } waves++; float last = v.All[^1].At;
            for (float at = 0; at < last + 5; at++)
            {
                v.At((int)(at * World.Rate)); var (us, them, late) = v.Shares(1e6f, 0, t); Assert.Equal(1, us + them + late, .001f); if (v.Coming > 0) Assert.InRange(late, WaveWatch.Least, 1); else Assert.Equal(0, late);
                var (a, b, _) = v.Shares(0, 500, t); Assert.Equal(0, a); Assert.True(b > 0); // nobody of ours left
            }
        }
        Assert.True(waves > 4, "hardly any fight has waves, so this looked at nothing");
    }
    [Fact] public void AReplayCanGoBack() { var v = After(Waves(), 13); v.At(30); Assert.Equal(1, v.Here); v.At(8 * World.Rate); Assert.Equal(2, v.Here); }
    [Fact] public void FirstWaveStillOnItsWay() { var s = Waves(); s.Squads.RemoveAt(1); var v = After(s, 1); Assert.Equal(0, v.Here); Assert.Equal("2 waves to come", v.Say()); Assert.True(v.Strength(new Tuning()) > 0); }
}

/// <summary>Tap a key to switch, hold it to borrow: package keys, and the numbers of squads.</summary>
public class HeldKeyTests
{
    static readonly Package Kite = Packages.Kite(), Hold = Packages.HoldTheLine(), Circle = Packages.Encircle();
    /// <summary>A hand on the package keys, W for Hold the line and E for Encircle, as the battle does it: every key gives its package at once.</summary>
    sealed class Hand(params int[] units)
    {
        public readonly Dictionary<int, Package?> On = units.ToDictionary(u => u, _ => (Package?)Kite); readonly HeldPackages _keys = new(); public string All => string.Join(", ", On.OrderBy(x => x.Key).Select(x => x.Value?.Name ?? "Manual"));
        public Hand Down(string key, double at, params int[] who) { var p = key switch { "W" => Hold, "E" => Circle, _ => null }; if (who.Length == 0) who = On.Keys.ToArray(); _keys.Down(key, at, p, who.ToDictionary(u => u, u => On[u])); foreach (int u in who) On[u] = p; return this; }
        public Hand Up(string key, double at) => Back(_keys.Up(key, at, u => On[u])); public Hand Away(double at) => Back(_keys.UpAll(at, u => On[u])); Hand Back(Dictionary<int, Package?> back) { foreach (var (u, p) in back) On[u] = p; return this; } public bool Borrowed(int u, double at) => _keys.Borrowed(u, On[u], at);
    }
    [Fact] public void TapSwitchesAndHoldPutsBack()
    {
        Assert.Equal("Hold the line", new Hand(1).Down("W", 10).Up("W", 10.1).All); Assert.Equal("Kite", new Hand(1).Down("W", 10).Up("W", 10.5).All); Assert.Equal("Kite", new Hand(1).Down("manual", 10).Up("manual", 10.5).All); Assert.Equal("Encircle", new Hand(1).Down("W", 10).Down("E", 10.6).Up("E", 10.7).Up("W", 11).All);
        var h = new Hand(1).Down("W", 10); Assert.False(h.Borrowed(1, 10.1)); Assert.True(h.Borrowed(1, 10.5)); h.Down("E", 10.6).Up("E", 10.7); Assert.False(h.Borrowed(1, 10.8)); // the tap was for good
    }
    [Fact] public void LettingGoOfEverythingPutsBackOnlyWhatWasHeldLongEnough() => Assert.Equal("Kite, Encircle", new Hand(1, 2).Down("W", 0, 1).Down("E", 1, 2).Away(1.1).All);
    [Fact] public void RollingFromOneHeldKeyToTheNextGivesBackWhatWasThereBeforeBoth()
    {
        // The first key comes up while the second is down, as fingers do it, and that changes nothing yet. In the other order each gives back what it found.
        var h = new Hand(1).Down("W", 0).Down("E", .6).Up("W", 1); Assert.Equal("Encircle", h.All); Assert.Equal("Kite", h.Up("E", 1.4).All);
        h = new Hand(1).Down("W", 0).Down("E", .6).Up("E", 1); Assert.Equal("Hold the line", h.All); Assert.Equal("Kite", h.Up("W", 1.4).All);
        // Back and forth, three at once, and all of them let go because another window came to the front.
        Assert.Equal("Kite", new Hand(1).Down("W", 0).Down("E", .5).Up("W", 1).Down("W", 1.5).Up("E", 2).Up("W", 2.5).All); Assert.Equal("Kite", new Hand(1).Down("W", 0).Down("E", .5).Down("manual", 1).Up("W", 1.5).Up("E", 2).Up("manual", 2.5).All);
        Assert.Equal("Kite", new Hand(1).Down("W", 0).Down("E", .6).Away(1.2).All);
        // The first was only tapped, so it was for good, and the second gives that back.
        Assert.Equal("Hold the line", new Hand(1).Down("W", 0).Down("E", .2).Up("W", .3).Up("E", .8).All);
        // The same key twice: the squad was on Encircle for good before any of it.
        h = new Hand(1); h.On[1] = Circle; Assert.Equal("Encircle", h.Down("E", 0).Down("W", .5).Up("E", 1).Up("W", 1.5).All);
        // Two squads, and the second key went to one of them.
        h = new Hand(1, 2).Down("W", 0).Down("E", .6, 2).Up("W", 1); Assert.Equal("Kite, Encircle", h.All); Assert.Equal("Kite, Kite", h.Up("E", 1.4).All);
    }
    [Fact] public void APackageOnItsWayCountsAlready()
    {
        // Between two steps of the battle a hand can press one key and let go of another. What the next step is going to do counts then, not what a unit still runs.
        var w = new Scenario { Squads = { new(0, UnitKind.Rifle, 2, 10, 10), new(1, UnitKind.Depot, 1, 44, 28) } }.Build(new Tuning()); var (a, b) = (w.Units[0], w.Units[1]); void Give(Package? p, bool queue, params Unit[] who) => w.Issue(new(0, OrderKind.Idle, who.Select(u => u.Id).ToArray(), Queue: queue, SetsPackage: true, Package: p));
        Give(Hold, false, a, b); Give(Circle, false, b); Assert.Null(a.Package); Assert.Same(Hold, w.PackageToBe(a)); Assert.Same(Circle, w.PackageToBe(b)); Give(null, false, b); Assert.Null(w.PackageToBe(b)); w.Step(); Assert.Same(Hold, w.PackageToBe(a)); Assert.Null(b.Package);
        // One that waits for another order to be done is not on its way yet.
        w.Issue(new(0, OrderKind.Move, [a.Id], new(30, 10))); w.Step(); Give(Kite, true, a, b); Assert.Same(Hold, w.PackageToBe(a)); Assert.Same(Kite, w.PackageToBe(b));
    }

    [Fact] public void TwoPackagesOnOneKeyTakeTurns()
    {
        var guard = Packages.Guard(); var hunt = Packages.Headhunter(); var on = new Dictionary<int, Package?> { [1] = null, [2] = null, [3] = Kite }; var key = new SharedKey(); double at = 0; string Press(double wait, params int[] who) { at += wait; var p = key.Press(at, who, guard, hunt, u => on[u]); foreach (int u in who) on[u] = p; return p!.Name; }
        Assert.Equal("Guard", Press(1, 1, 2)); Assert.Equal("Headhunter", Press(1, 1, 2)); Assert.Equal("Guard", Press(.3, 1, 2)); Assert.Equal("Headhunter", Press(9, 1, 2));
        // Whoever hammers the key has pressed it once, however long they go on.
        for (int i = 0; i < 9; i++) Assert.Equal("Headhunter", Press(.12, 1, 2)); Assert.Equal("Guard", Press(.26, 1, 2)); Assert.Equal("Guard", Press(.1, 1, 2));
        // Somebody in the selection has something else: first everybody gets the upper one. Another squad right after the first is a press of its own.
        Assert.Equal("Guard", Press(1, 1, 2, 3)); Assert.Equal("Headhunter", Press(.1, 1)); Assert.Equal("Headhunter", Press(.1, 2)); Assert.Equal("Guard", Press(.1, 1, 2)); Assert.Equal("Headhunter", Press(1, 3));
        // With nothing on the upper half every press gives the lower one.
        Assert.Same(hunt, SharedKey.Next([1], null, hunt, u => on[u])); Assert.Same(guard, SharedKey.Next([], guard, hunt, u => on[u]));
    }

    /// <summary>A hand on the numbers of three squads. Squad 1 is selected to begin with, and the last thing that happened is told in numbers of squads.</summary>
    sealed class Numbers
    {
        readonly HeldSquads _keys = new(); public int Picked = 1; HashSet<int> Now => [Picked]; public Numbers Down(int g, double at) { _keys.Down(g, at, Now); Picked = g; return this; } public Numbers Order() { _keys.Ordered(); return this; }
        public Numbers Up(int g, double at) => Back(_keys.Up(g, at)); public Numbers Away(double at) => Back(_keys.UpAll(at)); Numbers Back(HashSet<int>? s) { if (s != null) Picked = s.Single(); return this; } public int Leads(double at) => _keys.Visiting(at) is var (_, back) ? back.Single() : 0;
    }
    [Fact] public void ASquadIsVisitedOnlyWhileItsNumberIsHeldAndOnlyForAnOrder()
    {
        Assert.Equal(1, new Numbers().Down(2, 0).Order().Up(2, .5).Picked); Assert.Equal(2, new Numbers().Down(2, 0).Up(2, .5).Picked); Assert.Equal(2, new Numbers().Down(2, 0).Order().Up(2, .2).Picked);
        var h = new Numbers().Down(2, 0); Assert.Equal(0, h.Leads(1)); Assert.Equal(1, h.Order().Leads(1)); Assert.Equal(0, h.Leads(.2));
    }
    [Fact] public void RollingFromOneNumberToTheNextLeadsBackToTheSquadBeforeBoth()
    {
        // Letting go of the first while a finger is on the second changes nothing yet: the second squad stays selected.
        var h = new Numbers().Down(2, 0).Order().Down(3, .6); Assert.Equal(0, h.Leads(1)); h.Order().Up(2, 1); Assert.Equal(3, h.Picked); Assert.Equal(1, h.Leads(1.1)); Assert.Equal(1, h.Up(3, 1.4).Picked);
        h = new Numbers().Down(2, 0).Order().Down(3, .6).Up(2, 1); Assert.Equal(1, h.Order().Up(3, 1.4).Picked); // its order comes after the first number is up
        h = new Numbers().Down(2, 0).Order().Down(3, .6).Order().Up(3, 1); Assert.Equal(2, h.Picked); Assert.Equal(1, h.Up(2, 1.4).Picked); Assert.Equal(1, new Numbers().Down(2, 0).Order().Down(3, .6).Order().Away(1).Picked);
        // A tap picks a squad for good, whatever is held down beside it, and so does a number that was held without an order.
        Assert.Equal(3, new Numbers().Down(2, 0).Order().Down(3, .6).Up(3, .7).Up(2, 1).Picked); Assert.Equal(3, new Numbers().Down(2, 0).Order().Down(3, .6).Up(2, 1).Up(3, 1.4).Picked); Assert.Equal(2, new Numbers().Down(2, 0).Down(3, .6).Order().Up(2, 1).Up(3, 1.4).Picked);
    }
}
