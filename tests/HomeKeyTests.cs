using System.Text.Json; using System.Text.RegularExpressions; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
/// <summary>The four package keys mean the same in every fight, hold what the player put there, and are named rightly in every text.</summary>
public class HomeKeyTests(ITestOutputHelper log)
{
    static readonly List<Package> Shipped = Packages.Starter().Concat(Campaign.All.Concat(Challenges.All).SelectMany(s => s.Given)).DistinctBy(p => p.Name).ToList();
    static Func<string, Package?> Knowing(params Package[] mine) => n => mine.Concat(Shipped).FirstOrDefault(p => p.Name == n);
    static Package Copy(Package p, string? name = null) { var c = p.Clone(); c.Note = $"Made from {p.Name}."; c.Name = name ?? "My " + char.ToLowerInvariant(p.Name[0]) + p.Name[1..]; return c; }
    static int Home(Package p) => HomeKeys.Home(p, Shipped);
    static string Says(Dealt d) => string.Join(", ", d.Keys.Select((p, i) => $"{HomeKeys.Cap(i)} {p?.Name ?? "-"}")) + (d.Spare.Count == 0 ? "" : " and " + string.Join(", ", d.Spare.Select(p => p.Name)));
    static Scenario Fight(string id) => Campaign.All.Concat(Challenges.All).First(s => s.Id == id);
    // Fights made up for these checks, so that a fight of the campaign can lend something else tomorrow without touching them.
    static Scenario Made(string id, params Package[] given) { var s = new Scenario { Id = id, CanEdit = true }; s.Given.AddRange(given); return s; }
    static readonly Scenario Bet = Made("bet", Packages.Sidestep(), Packages.Press()), Habit = Made("habit", Packages.Press(), Packages.Sidestep()), Face = Made("face", Packages.Headhunter(), Packages.Press()), Two = Made("two", Packages.Guard(), Packages.Headhunter()),
        Run = Made("run", Packages.Kite()), Air = Made("air"), Fire = Made("fire", Packages.Kite(), Packages.HoldTheLine(), Packages.Encircle(), Packages.Bombard());
    // And three early ones, where only what is handed out is on a key.
    static readonly Scenario Early = HomeKeys.Spell([new() { Id = "early", Given = { Packages.Encircle() }, Lesson = "Some of them have to go round. Press {Encircle}, then attack." }])[0], Plan = new() { Id = "plan", Given = { Packages.Kite(), Packages.Press() } }, Fronts = new() { Id = "fronts", Given = { Packages.Kite(), Packages.Guard() } };
    static readonly Scenario Endless = EndlessRounds.Make(4, new Tuning()), Match = RivalMatch.Start(Rivals.All[0].Id, 5, new Tuning()).ScenarioAt(4), Game = Skirmish.Make(Level.General, Opening.Steady);
    /// <summary>Every fight there is, and enough rounds of those that go on.</summary>
    static List<Scenario> Everywhere() => [.. Campaign.All, .. Challenges.All, .. GroundGuide.All.Select(t => t.Fight), .. Enumerable.Range(1, 20).Select(i => EndlessRounds.Make(i, new Tuning())), .. Enum.GetValues<Level>().SelectMany(l => Enum.GetValues<Opening>().Select(o => Skirmish.Make(l, o))), .. Rivals.All.SelectMany(r => Enumerable.Range(0, 9).Select(i => RivalMatch.Start(r.Id, 5, new Tuning()).ScenarioAt(i)))];

    [Theory, InlineData("Kite", 0), InlineData("Press", 1), InlineData("Hold the line", 1), InlineData("Encircle", 2), InlineData("Guard", 3), InlineData("Long leash", 3), InlineData("Sidestep", 3), InlineData("Bombard", 3), InlineData("Headhunter", 3), InlineData("Bulwark", 3), InlineData("Fire as you go", 3), InlineData("Loose order", 3), InlineData("Roll in", 3), InlineData("Hook and haul", 3), InlineData("Patch up", 3), InlineData("Blackout", 3)]
    public void EveryPackageHasOneKey(string name, int key) => Assert.Equal(key, HomeKeys.Of(Shipped.Find(p => p.Name == name)!));

    [Fact] public void ACopyBelongsWhereTheOriginalDoesAndANewOneGoesByHowItMoves()
    {
        var kite = Copy(Packages.Kite()); kite.Reflexes.Add(new(Act.Dodge, new Condition(Cond.ShellComing))); Assert.Equal(HomeKeys.Back, Home(kite)); Assert.Equal(HomeKeys.Lent, Home(Copy(Packages.Sidestep()))); Assert.Equal(HomeKeys.Back, Home(Copy(Packages.TimidKite())));
        Package New(params Rule[] r) => new() { Name = "New package", Attack = [new(Act.AimNearest), .. r, new(Act.Shoot)] }; Rule Back(float far) => new(Act.BackAway, new Condition(Cond.Reloading)) { Value = far };
        Assert.Equal(HomeKeys.Stand, Home(New())); Assert.Equal(HomeKeys.Back, Home(New(Back(5)))); Assert.Equal(HomeKeys.Stand, Home(New(new Rule(Act.Chase, new Condition(Cond.Reloading)) { Value = 1.5f }, Back(1.5f)))); Assert.Equal(HomeKeys.Round, Home(New(new Rule(Act.Surround)))); Assert.Equal(HomeKeys.Stand, Home(New(new Rule(Act.BackAway) { Value = 6, On = false })));
    }

    [Theory, InlineData("overrun", "Q Kite, W -, E -, R -"), InlineData("ring", "Q -, W -, E Encircle, R -"), InlineData("two-fronts", "Q Kite, W -, E Encircle, R -"), InlineData("change-of-plan", "Q Kite, W Hold the line, E -, R -")]
    public void TheFirstFourFightsHandOutTheirsOnTheRightKeys(string id, string keys)
    {
        Assert.Equal(keys, Says(HomeKeys.OutOfTheBox(Fight(id)))); var mine = Copy(Packages.Kite()); var four = new FourKeys(); four.Replace("Kite", mine.Name, Knowing(mine)); Assert.Equal(keys, Says(four.On(Fight(id), Knowing(mine)))); // nothing of the player's own yet
    }

    [Fact] public void InEveryLaterFightTheFirstThreeKeysMeanTheSameAndNothingLentIsOutOfReach()
    {
        foreach (var s in Everywhere().Where(s => s.CanEdit))
        {
            var d = HomeKeys.OutOfTheBox(s); for (int k = 0; k < 3; k++) Assert.True(d.Keys[k] is { } p && HomeKeys.Of(p) == k, $"{s.Title}: {Says(d)}");
            foreach (var g in s.Given) Assert.True(d.Keys.Concat(d.Spare).Any(p => p?.Name == g.Name), $"{s.Title} hands out {g.Name}: {Says(d)}"); Assert.Equal(d.Keys.Concat(d.Spare).Count(p => p != null), d.InOrder.Count); if (s.Given.Count > 0) Assert.Equal(s.Given[0].Name, d.InOrder[0].Name);
        }
        foreach (var s in Campaign.All.Concat(Challenges.All)) log.WriteLine($"{s.Title,-24}{Says(HomeKeys.OutOfTheBox(s))}");
    }

    /// <summary>What a critic counted by hand: how often a key that comes back in a later fight holds something else than it did.</summary>
    [Fact] public void AKeyThatComesBackHoldsTheSamePackage()
    {
        (int Other, int Back, int Means) Count(Func<Scenario, Package?[]> keys) { int other = 0, back = 0, means = 0; for (int k = 0; k < 4; k++) { Package? was = null; foreach (var s in Campaign.All.Concat(Challenges.All)) if (keys(s).ElementAtOrDefault(k) is { } p) { if (was != null) { back++; if (was.Name != p.Name) other++; if (HomeKeys.Of(was) != HomeKeys.Of(p)) means++; } was = p; } } return (other, back, means); }
        var before = Count(s => s.Given.ToArray()); var now = Count(s => HomeKeys.OutOfTheBox(s).Keys); var three = Count(s => HomeKeys.OutOfTheBox(s).Keys[..3]);
        log.WriteLine($"in the order they were listed: another package {before.Other} of {before.Back} times, another way to fight {before.Means}\non their own keys: {now.Other} of {now.Back}, another way to fight {now.Means}; without the fight's own key {three.Other} of {three.Back}");
        Assert.Equal(0, now.Means); Assert.True(three.Other * 3 < before.Other, $"{three.Other} of {three.Back}"); // a fight may bring its own way to stand, and that is all that ever changes on the first three
    }

    [Fact] public void WhatThePlayerMadeIsOnItsKeyInEveryLaterFight()
    {
        var kite = Copy(Packages.Kite()); var find = Knowing(kite); var four = new FourKeys(); four.Replace("Kite", kite.Name, find); int n = 0;
        foreach (var s in Everywhere().Where(s => s.CanEdit)) { Assert.Same(kite, four.On(s, find).Keys[HomeKeys.Back]); var stands = four.On(s, find).Keys[HomeKeys.Stand]!; Assert.True(stands.Name == "Press" || s.Given.Any(p => p.Name == stands.Name && HomeKeys.Of(p) == HomeKeys.Stand), $"{s.Title}: {stands.Name} is on the key of those who stand"); n++; }
        Assert.True(n > 60); // Until something else is put there, or it is renamed or thrown away.
        four.Renamed("My kite", "Dancer"); kite.Name = "Dancer"; Assert.Same(kite, four.On(Endless, find).Keys[0]); Assert.Equal("Kite", four.On(Endless, Knowing()).Keys[0]!.Name); four.Put(Game, 0, Packages.Headhunter(), find); Assert.Equal("Headhunter", four.On(Fight("home-fire"), find).Keys[0]!.Name); four.Put(Game, 0, null, find); Assert.Null(four.On(Match, find).Keys[0]);
    }

    [Fact] public void ACopyOfWhatAFightLendsIsLentFromThenOn()
    {
        var side = Copy(Packages.Sidestep()); var find = Knowing(side); var four = new FourKeys(); four.Replace("Sidestep", side.Name, find); Assert.Same(side, four.On(Bet, find).Keys[3]); Assert.Same(side, four.On(Habit, find).Keys[3]); Assert.Equal("Headhunter", four.On(Face, find).Keys[3]!.Name);
        // The original can be had back, and another copy can take over.
        four.Put(Habit, 3, Packages.Sidestep(), find); Assert.Equal("Sidestep", four.On(Bet, find).Keys[3]!.Name); var two = Copy(Packages.Sidestep(), "My sidestep 2"); find = Knowing(side, two); four.Put(Habit, 3, two, find); Assert.Same(two, four.On(Bet, find).Keys[3]);
    }

    [Fact] public void TheFourthKeyBelongsToTheFight()
    {
        var find = Knowing(); var four = new FourKeys(); four.Put(Run, 3, Packages.Guard(), find); Assert.Equal("Guard", four.On(Run, find).Keys[3]!.Name); Assert.Equal("Guard", four.On(Air, find).Keys[3]!.Name); Assert.Equal("Sidestep", four.On(Bet, find).Keys[3]!.Name);
        // Something else in place of what is lent stays in that fight, and what is lent is still a click away.
        four.Put(Bet, 3, Packages.Guard(), find); var d = four.On(Bet, find); Assert.Equal("Guard", d.Keys[3]!.Name); Assert.Equal("Sidestep", Assert.Single(d.Spare).Name); Assert.Equal("Sidestep", four.On(Habit, find).Keys[3]!.Name);
        // Two lent: the second one waits beside the first, and can change places with it.
        var s = Two; string[] given = ["Guard", "Headhunter"]; d = four.On(s, find); Assert.Equal(given[0], d.Keys[3]!.Name); Assert.Equal(given[1], d.Spare[0].Name);
        four.Put(s, 3, d.Spare[0], find); d = four.On(s, find); Assert.Equal(given[1], d.Keys[3]!.Name); Assert.Equal(given[0], d.Spare[0].Name); four.Put(s, 3, null, find); Assert.Null(four.On(s, find).Keys[3]); Assert.Equal(2, four.On(s, find).Spare.Count);
    }

    [Fact] public void AFightsOwnWayToStandOnlyGivesWayToThePlayers()
    {
        var press = Copy(Packages.Press()); var find = Knowing(press); var four = new FourKeys(); Assert.Equal("Hold the line", four.On(Endless, find).Keys[1]!.Name); four.Put(Endless, 1, Packages.Press(), find); Assert.Equal("Press", four.On(Endless, find).Keys[1]!.Name); // chosen, so it stays
        four = new(); four.Replace("Press", press.Name, find); var d = four.On(Endless, find); Assert.Same(press, d.Keys[1]); Assert.Contains(d.Keys.Skip(3).Concat(d.Spare), p => p?.Name == "Hold the line");
    }

    [Fact] public void AFightThatBringsBothWaysToStandLosesNeither()
    {
        var s = new Scenario { Id = "both", CanEdit = true, Given = { Packages.HoldTheLine(), Packages.Press() } }; Assert.Equal("Q Kite, W Press, E Encircle, R Hold the line", Says(HomeKeys.OutOfTheBox(s)));
        s = new Scenario { Id = "both", Given = { Packages.HoldTheLine(), Packages.Press(), Packages.Guard() } }; Assert.Equal("Q -, W Hold the line, E -, R Guard and Press", Says(HomeKeys.OutOfTheBox(s)));
        s.KeysInOrder = true; Assert.Equal("Q Hold the line, W Press, E Guard, R -", Says(HomeKeys.OutOfTheBox(s))); // where the player has decided about the keys
    }

    [Fact] public void PackagesFromTheLabFindTheirKeys()
    {
        var kite = Copy(Packages.Kite()); var other = Copy(Packages.Kite(), "My kite 2"); var find = Knowing(kite, other); var four = new FourKeys(); four.Replace("Kite", kite.Name, find); var d = four.On(Bet, find);
        Assert.Equal("Q My kite 2, W Press, E Encircle, R Sidestep", Says(HomeKeys.Seat(d, [other], Home))); Assert.Equal("Q My kite, W Press, E Encircle, R My kite 2 and Sidestep", Says(HomeKeys.Seat(d, [kite, other], Home))); // both are needed, so neither pushes the other off
        Assert.Equal("Q My kite, W Press, E Encircle, R Sidestep", Says(HomeKeys.Seat(d, [kite, Packages.Sidestep()], Home))); var many = new[] { kite, other, Packages.Guard(), Packages.Headhunter(), Packages.Bombard() }; var e = HomeKeys.Seat(d, many, Home); Assert.All(many, p => Assert.Contains(e.Keys.Concat(e.Spare), x => x?.Name == p.Name));
    }

    [Fact] public void ASaveWithFourKeysForEveryFightKeepsWhatThePlayerWrote()
    {
        var first = Copy(Packages.Kite()); var later = Copy(Packages.Kite(), "My kite 2"); var side = Copy(Packages.Sidestep()); var press = Copy(Packages.Press()); Package[] mine = [first, later, side, press];
        var old = new Dictionary<string, string[]> { ["overrun"] = ["Encircle"], ["bet"] = ["My sidestep", "Press", "My kite", ""], ["run"] = ["My kite", "Guard", "", "Gone"], ["fire"] = ["My kite 2", "My press", "Encircle", "Bombard"], ["endless"] = null!, ["nowhere"] = ["My press"] };
        var four = FourKeys.Carry(old, [.. Everywhere(), Bet, Run, Fire], mine, Shipped); var find = Knowing(mine); Assert.Equal("Q My kite 2, W My press, E Encircle, R My sidestep", Says(four.On(Habit, find))); Assert.Equal("Q My kite 2, W My press, E Encircle, R Guard", Says(four.On(Run, find)));
        Assert.Equal("Q Kite, W Press, E Encircle, R Headhunter", Says(FourKeys.Carry(new Dictionary<string, string[]>(), Everywhere(), [], Shipped).On(Face, Knowing())));
    }

    [Fact] public void TheKeysSurviveTheSaveFile()
    {
        var kite = Copy(Packages.Kite()); var find = Knowing(kite); var four = new FourKeys(); four.Replace("Kite", kite.Name, find); four.Put(Bet, 3, Packages.Guard(), find); var back = JsonSerializer.Deserialize<FourKeys>(JsonSerializer.Serialize(four))!; foreach (var s in Everywhere().Append(Bet)) Assert.Equal(Says(four.On(s, find)), Says(back.On(s, find)));
        Assert.Equal("Q Kite, W Press, E Encircle, R Sidestep", Says(JsonSerializer.Deserialize<FourKeys>("""{"Names":[null,"Nobody"],"There":{"bet":"Nobody"}}""")!.On(Bet, Knowing())));
    }

    [Fact] public void AnotherTryFindsAPackageThatWasOnlyAClickAway()
    {
        var bul = Copy(Packages.Bulwark()); Package?[] keys = [Packages.Kite(), null, null, Packages.Bombard(), Packages.Bulwark()]; Assert.Same(keys[4], LastTry.Find(new(4, "Bulwark"), keys)); keys[4] = bul; Assert.Same(bul, LastTry.Find(new(4, "Bulwark"), keys));
    }

    // ---- texts

    static IEnumerable<(Scenario S, string Text)> Texts() => Everywhere().SelectMany(s => new[] { s.Title, s.Brief, s.Hint, s.Lesson, s.About ?? "", s.GoalName }.Where(t => t != "").Select(t => (s, t)));

    /// <summary>A text that names a package key has to name the package that is on it, in the same breath: "Q is Kite", or "Kite. Press Q to give it to your squad".</summary>
    /// <param name="d">What is on the keys, if not what is there out of the box.</param>
    static string? Wrong(Scenario s, string text, Dealt? d = null)
    {
        if (text.Contains('{') || text.Contains('}')) return "names a package that is on no key there";
        var k = new KeyMap(); for (int i = 0; i < 4; i++) k.Put("package" + (i + 1), $"[{i}]"); d ??= HomeKeys.OutOfTheBox(s); string said = k.InWords(Regex.Replace(text, "[Tt]he small tile under R", "[4]"));
        // "Press" is also a word. Before a key, a number or a thing to press it is not the package.
        var names = Shipped.Concat(s.Given).Select(p => p.Name).Distinct().SelectMany(n => Regex.Matches(said, $@"\b{Regex.Escape(n)}\b{(n == "Press" ? @"(?! (\[|\w\b|F\d|the\b|it\b|any\b))" : "")}").Select(m => (n, m.Index))).ToList();
        foreach (Match m in Regex.Matches(said, @"\[(\d)\]( is )?"))
        {
            int at = int.Parse(m.Groups[1].Value); string cap = at < 4 ? HomeKeys.Cap(at) : "the small tile"; var on = at < 4 ? [d.Keys[at]] : d.Spare.ToArray<Package?>(); if (on.All(p => p == null)) return $"names {cap}, and there is nothing on it";
            var after = names.Where(n => n.Index > m.Index).OrderBy(n => n.Index).ToList(); var before = names.Where(n => n.Index < m.Index).OrderBy(n => -n.Index).ToList(); string? meant = m.Groups[2].Success || before.Count == 0 ? after.Select(n => n.n).FirstOrDefault() : before[0].n;
            if (meant == null || !on.Any(p => p != null && (p.Name == meant || HomeKeys.MadeFrom(p) == meant))) return $"says {cap} for {meant ?? "no package at all"}, and {string.Join(" and ", on.Select(p => p?.Name))} is on it";
        }
        return null;
    }
    [Fact] public void NoTextOfAnyFightNamesAWrongKey() { var bad = Texts().Select(x => (x.S, x.Text, Why: Wrong(x.S, x.Text))).Where(x => x.Why != null).ToList(); Assert.True(bad.Count == 0, string.Join("\n", bad.Select(x => $"{x.S.Title} {x.Why}: {x.Text}"))); }

    [Fact] public void AWrongKeyIsNoticed()
    {
        var ring = Early; var plan = Plan; Assert.Null(Wrong(ring, "Encircle does it. Press E, then attack.")); Assert.NotNull(Wrong(ring, "Encircle does it. Press Q, then attack.")); Assert.NotNull(Wrong(plan, "Q is Press, W is Kite.")); Assert.Null(Wrong(plan, "Q is Kite, W is Press. Press A, then click."));
        Assert.NotNull(Wrong(plan, "Kite is good. Press W to have it.")); Assert.Null(Wrong(plan, "Switch to Press for the rifles. Press W for that.")); Assert.NotNull(Wrong(plan, "Press E for Encircle.")); Assert.NotNull(Wrong(plan, "Press Q now.") is { } why && why.Contains("no package") ? why : null); Assert.NotNull(Wrong(plan, "Press {Guard}."));
    }
    /// <summary>Whoever changes Press keeps their own version on its key, so the package a fight lends for that key is only a click away. The text then has to say so.</summary>
    [Fact] public void ATextNamesTheKeyThatIsReallyThere()
    {
        var press = Copy(Packages.Press()); var find = Knowing(press); var four = new FourKeys(); four.Replace("Press", press.Name, find); var run = Fight("stop-running"); string Hint() => HomeKeys.Spell(run.Hint, four.On(run, find)); string Lesson() => HomeKeys.Spell(run.Lesson, four.On(run, find));
        Assert.Equal(run.Hint, HomeKeys.Spell(run.Hint, HomeKeys.OutOfTheBox(run))); Assert.StartsWith("R is Keep moving: walk on between shots. W is Hold the line", run.Hint);
        Assert.Equal("Q Kite, W My press, E Encircle, R Keep moving and Hold the line", Says(four.On(run, find))); Assert.StartsWith("R is Keep moving: walk on between shots. The small tile under R is Hold the line", Hint()); Assert.Contains("with Hold the line on the small tile under R until", Lesson());
        // A right-click lets the two change places.
        four.Put(run, HomeKeys.Lent, Packages.HoldTheLine(), find); Assert.StartsWith("The small tile under R is Keep moving: walk on between shots. R is Hold the line", Hint()); Assert.Contains("with Keep moving on the small tile under R. When", Lesson());
        // Their own version of it counts, whatever it is called, and so does one they have taken off its key.
        var early = HomeKeys.Spell([new() { Id = "early2", CanEdit = true, Given = { Packages.Encircle() }, Lesson = "Go round them. Press {Encircle}, then attack." }])[0]; var round = Copy(Packages.Encircle(), "Spider"); four.Replace("Encircle", round.Name, Knowing(round)); Assert.Equal("Go round them. Press E, then attack.", HomeKeys.Spell(early.Lesson, four.On(early, Knowing(round))));
        four.Put(early, HomeKeys.Round, null, Knowing(round)); Assert.Equal("Go round them. Press the key you give Encircle, then attack.", HomeKeys.Spell(early.Lesson, four.On(early, Knowing(round))));
    }
    [Fact] public void WhateverThePlayerDoesToTheirKeysNoTextNamesAWrongOne()
    {
        var mine = Shipped.Select(p => Copy(p)).ToArray(); var find = Knowing(mine); int n = 0; var bad = new List<string>();
        foreach (var s in Campaign.All.Concat(Challenges.All))
        {
            var nothing = new Dealt(new Package?[4], [], []); var k = new KeyMap(); for (int i = 0; i < 4; i++) k.Put("package" + (i + 1), $"[{i}]"); foreach (string t in new[] { s.Brief, s.Hint, s.Lesson }) if (Regex.IsMatch(k.InWords(HomeKeys.Spell(t, nothing)), @"\[\d\]")) bad.Add($"{s.Title} has a key written out, so it can't be looked up: {t}");
            var hands = new List<FourKeys> { new() }; void Hand(Action<FourKeys> change) { var four = new FourKeys(); change(four); hands.Add(four); }
            foreach (string name in HomeKeys.First.Concat(s.Given.Select(g => g.Name)).Distinct()) Hand(f => f.Replace(name, mine.First(m => HomeKeys.MadeFrom(m) == name).Name, find)); for (int key = 0; key < 4; key++) { int at = key; Hand(f => f.Put(s, at, null, find)); foreach (var p in s.Given.Append(Packages.Bombard())) { Hand(f => f.Put(s, at, p, find)); Hand(f => { f.Replace("Press", "My press", find); f.Put(s, at, p, find); }); } }
            foreach (var four in hands) { var d = four.On(s, find); foreach (string t in new[] { s.Brief, s.Hint, s.Lesson }.Where(t => t != "")) { n++; if (Wrong(s, HomeKeys.Spell(t, d), d) is { } why) bad.Add($"{s.Title} with {Says(d)} {why}: {HomeKeys.Spell(t, d)}"); } }
        }
        log.WriteLine($"{n} texts read"); Assert.True(n > 1000); Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)));
    }
    [Fact] public void ATextCanAskForTheKeyOfAPackage()
    {
        Assert.Equal("Encircle. Press E.", HomeKeys.Spell("Encircle. Press {Encircle}.", Early)); Assert.Equal("R is Guard, Q is Kite.", HomeKeys.Spell("{Guard} is Guard, {Kite} is Kite.", Fronts)); Assert.Equal("{Press}", HomeKeys.Spell("{Press}", Early)); Assert.Equal("Press W", HomeKeys.Spell("Press {Press}", Bet));
        Assert.Contains("Press E", Early.Lesson); var k = new KeyMap(); k.Put("package3", "Mouse"); Assert.Contains("Press Mouse, then attack", k.InWords(Early.Lesson));
    }

    /// <summary>A base run by hand: whoever comes out of the barracks starts with the player's version, and the same orders still give the same fight.</summary>
    [Fact] public void SoldiersTrainedByHandStartWithThePlayersVersion()
    {
        var mine = Packages.Kite().Clone(); mine.Name = "My kite"; var s = Skirmish.Make(new BuildPlan(), "test"); s.StartMinerals = 2000; s.Suited = new() { [UnitKind.Rifle] = mine }; var w = s.Build(new Tuning(), 1); void Run(int secs) { for (int i = 0; i < secs * World.Rate; i++) w.Step(); }
        w.Issue(new(0, OrderKind.Idle, [], w.FindSpot(UnitKind.Barracks, 0, Macrocraft.Sim.Place.NearHome)!.Value, Build: UnitKind.Barracks)); Run(40); var b = w.Units.First(u => u.Kind == UnitKind.Barracks && u.Team == 0);
        foreach (var k in new[] { UnitKind.Rifle, UnitKind.Brawler }) w.Issue(new(0, OrderKind.Idle, [b.Id], Train: k)); Run(45); Package? Has(World x, UnitKind k) => x.Units.Single(u => u.Team == 0 && u.Kind == k).Package;
        Assert.Same(mine, Has(w, UnitKind.Rifle)); Assert.Equal("Encircle", Has(w, UnitKind.Brawler)!.Name); Assert.Same(mine, Has(World.Rerun(s, w.T, w.Log, w.Tick), UnitKind.Rifle));
    }
}
