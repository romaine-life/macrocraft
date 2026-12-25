using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

/// <summary>What a unit does when nobody tells it anything, and that a package's numbers are there once.</summary>
public class LeftAloneTests(ITestOutputHelper log)
{
    static readonly Tuning T = new();
    static (World W, Unit Me) Lone(UnitKind k, Package? p, params Squad[] foes) { var w = new Scenario { Width = 80, Height = 40, Squads = [new(0, k, 1, 30, 20) { Group = 1, Package = p }, .. foes], TimeLimit = 999 }.Build(T.Clone(), 1, 0, s => s.Package); return (w, w.Units[0]); }
    static void Tell(World w, Unit u, OrderKind k, Vector2 at = default, bool loop = false) => w.Issue(new(u.Team, k, [u.Id], at, Loop: loop));
    static void Run(World w, float seconds, Action? each = null) { for (int i = 0; i < seconds * World.Rate; i++) { w.Step(); each?.Invoke(); } }
    /// <summary>The three ways a unit can come to be left alone: no package, a package that does the same as on Attack, and rules of its own.</summary>
    static IEnumerable<(string, Package?)> Minds() => [("no package", null), ("the same as Attack", new Package { Attack = { new(Act.AimNearest), new(Act.Shoot) }, AloneWithin = 6 }), ("separate rules", new Package { Attack = { new(Act.Shoot) }, LeftAlone = { new(Act.AimNearest), new(Act.Chase, new Condition(Cond.Reloading)) { Value = 1 }, new(Act.Shoot) } })];

    // ---------------------------------------------------------------- standing guard

    [Fact] public void ItWaitsUntilSomebodyIsCloseEnough()
    {
        foreach (float n in new[] { 3f, 6, 9 })
        {
            var p = new Package { Attack = { new(Act.AimNearest), new(Act.Shoot) }, AloneWithin = n };
            var (w, me) = Lone(UnitKind.Brawler, p, new Squad(1, UnitKind.Rifle, 1, 30 + n + 2, 20)); var foe = w.Units[1]; Tell(w, foe, OrderKind.Hold); foe.S = T[UnitKind.Decoy]; // sees it, and does nothing about it
            Run(w, 4); Assert.True(Vector2.Distance(me.Pos, new(30, 20)) < .5f, $"{n}: it went off by itself"); Assert.Equal(-1, me.RuleIndex);
            foe.Pos = foe.Prev = new(30 + n + .5f, 20); Run(w, .5f); Assert.True(me.Pos.X > 30.3f, $"{n}: nobody came"); Assert.Equal((Part.Attack, 1), (me.RulePart, me.RuleIndex));
        }
    }

    [Fact] public void ItNeverChasesAcrossTheMapAndComesBack()
    {
        foreach (var (what, mind) in Minds()) foreach (var k in new[] { UnitKind.Rifle, UnitKind.Brawler, UnitKind.Runner, UnitKind.Shieldbearer, UnitKind.Lobber, UnitKind.Harpooner })
        {
            // Somebody walks past and keeps going, no faster than it could follow.
            var (w, me) = Lone(k, mind?.Clone(), new Squad(1, UnitKind.Shieldbearer, 1, 30, 14)); var foe = w.Units[1]; foe.Hp = 1e6f; foe.S = T[UnitKind.Shieldbearer].Clone(); foe.S.Speed = me.S.Speed * .97f; foe.S.Damage = 0; Tell(w, foe, OrderKind.Move, new(74, 20));
            float far = 0; bool fought = false; Run(w, 30, () => { far = MathF.Max(far, Vector2.Distance(me.Pos, new(30, 20))); fought |= me.Phase != Phase.Ready; });
            float most = (mind is { AloneLikeAttack: true } ? 6 : T.AutoAcquire) + T.IdleChase + 1.5f; Assert.True(far <= most, $"{k}, {what}: went {far:0.0} away"); Assert.True(far > .5f || fought, $"{k}, {what}: never noticed");
            Assert.True(Vector2.Distance(me.Pos, new(30, 20)) < 1, $"{k}, {what}: stayed at {me.Pos}"); Assert.True(me.MoveTo == null, $"{k}, {what}: still walking");
        }
    }

    [Fact] public void BackingOffIsAlwaysAllowedAndItReturnsAfterwards()
    {
        var (w, me) = Lone(UnitKind.Rifle, Packages.Kite(), new Squad(1, UnitKind.Brawler, 1, 40, 20) { Attack = new(30, 20), Package = Packages.Chaser() }); var foe = w.Units[1]; foe.S = foe.S.Clone(); foe.S.Speed = 2; foe.Hp = 200; float far = 0;
        Run(w, 12, () => { if (foe.Alive) far = MathF.Max(far, Vector2.Distance(me.Pos, new(30, 20))); }); Assert.True(far > T[UnitKind.Rifle].Range, $"held its ground instead of kiting: {far:0.0}"); Assert.True(me.Alive);
        foe.Hp = 0; Run(w, 14); Assert.True(Vector2.Distance(me.Pos, new(30, 20)) < 1, $"stayed at {me.Pos}");
    }

    [Fact] public void AStopOrAnArrivalMakesANewPost()
    {
        var (w, me) = Lone(UnitKind.Rifle, Packages.Kite(), new Squad(1, UnitKind.Depot, 1, 76, 36)); Tell(w, me, OrderKind.Move, new(20, 10)); Run(w, 8); Assert.True(Vector2.Distance(me.Pos, new(20, 10)) < .3f); Run(w, 4); Assert.True(Vector2.Distance(me.Pos, new(20, 10)) < .3f, "walked off again");
        Tell(w, me, OrderKind.Move, new(30, 20)); Run(w, 1.5f); Tell(w, me, OrderKind.Idle); w.Step(); var at = me.Pos; Run(w, 4); Assert.True(Vector2.Distance(me.Pos, at) < .3f, "went on after being told to stop");
    }

    [Fact] public void AnEnemyDancingOnTheLineDoesNotMakeItDither()
    {
        var p = new Package { Attack = { new(Act.AimNearest), new(Act.Shoot) }, AloneWithin = 6 }; var (w, me) = Lone(UnitKind.Rifle, p, new Squad(1, UnitKind.Rifle, 1, 39, 20)); var foe = w.Units[1]; foe.Hp = 1e6f; foe.S = foe.S.Clone(); foe.S.Damage = 0;
        int flips = 0; bool was = false; for (int i = 0; i < 20 * World.Rate; i++) { foe.Pos = foe.Prev = me.Pos + new Vector2(6 + me.S.Radius + foe.S.Radius + .4f * MathF.Sin(i * .4f), 0); w.Step(); if (me.Roused != was) { was = me.Roused; flips++; } } Assert.True(flips <= 1, $"changed its mind {flips} times");
    }

    [Fact] public void ItLetsGoOfSomebodyFarFromItsPostButShootsWhatIsInReach()
    {
        // Kited well away from its post, it still shoots an enemy next to it, and does not walk after one that is out of reach.
        var p = new Package { Attack = { new(Act.AimMostDangerous), new(Act.Shoot) }, AloneWithin = 6 }; var (w, me) = Lone(UnitKind.Rifle, p, new Squad(1, UnitKind.Rifle, 1, 60, 20)); var foe = w.Units[1]; foe.Hp = 1e6f; foe.S = foe.S.Clone(); foe.S.Damage = 0; Tell(w, foe, OrderKind.Hold); w.Step();
        me.Pos = me.Prev = new(56, 20); Run(w, 1); Assert.Equal(foe.Id, me.Target); Assert.True(foe.Hp < 1e6f, "did not shoot"); foe.Pos = foe.Prev = me.Pos + new Vector2(6.2f, 0); float x = me.Pos.X; Run(w, 3); Assert.True(me.Pos.X < x - 3, "did not go back");
    }

    [Fact] public void AHitFromAfarWakesTheWholeSquadButOnlyForAWhile()
    {
        foreach (var (what, mind) in Minds())
        {
            // A lobber stands farther off than they would notice by themselves, and shells them.
            var w = new Scenario { Width = 80, Height = 40, TimeLimit = 999, Squads = [new(0, UnitKind.Rifle, 3, 30, 20) { Group = 1, Package = mind?.Clone() }, new(1, UnitKind.Lobber, 1, 40.4f, 20)] }.Build(T.Clone(), 1, 0, s => s.Package);
            var foe = w.Units.Single(u => u.Team == 1); foe.S = foe.S.Clone(); foe.S.Damage = 1; foe.S.Speed = 0; foe.S.Splash = .5f; foe.Hp = 1e6f; var us = w.Units.Where(u => u.Team == 0).ToList(); var posts = us.Select(u => u.Pos).ToList(); var shot = new HashSet<int>();
            Run(w, 12, () => { foreach (var u in us) if (u.Phase != Phase.Ready && u.Target == foe.Id) shot.Add(u.Id); }); Assert.True(shot.Count == 3, $"{what}: only {shot.Count} of 3 answered the lobber");
            foe.Pos = foe.Prev = new(75, 20); Run(w, 12); for (int i = 0; i < 3; i++) Assert.True(Vector2.Distance(us[i].Pos, posts[i]) < 1.5f, $"{what}: stayed at {us[i].Pos}");
        }
    }

    [Fact] public void RulesAboutOtherPlacesCountBeforeAnybodyIsClose()
    {
        // The leash and the distance are about what comes to the unit. A rule that watches the base sends it there all the same.
        var p = new Package { Attack = { new(Act.AimNearBase, new Condition(Cond.EnemyNearBase, 8)), new(Act.Shoot) }, AloneWithin = 3 };
        foreach (bool raid in new[] { false, true })
        {
            var w = new Scenario { Width = 80, Height = 40, TimeLimit = 999, Squads = [new(0, UnitKind.Rifle, 1, 30, 20) { Package = p }, new(0, UnitKind.Depot, 1, 55, 20), new(1, UnitKind.Decoy, 1, raid ? 50 : 38, 20)] }.Build(T.Clone(), 1, 0, s => s.Package); var me = w.Units[0]; w.Units[2].Hp = 1e6f; w.Units[2].S = w.Units[2].S.Clone(); w.Units[2].S.Speed = 0;
            Run(w, 10); Assert.True(raid == me.Pos.X > 40, $"{(raid ? "stayed away from its base" : "went for somebody it should ignore")}: at {me.Pos}");
        }
    }

    // ---------------------------------------------------------------- one number, once

    [Fact] public void OneNumberCountsWhetherItAttacksOrIsLeftAlone()
    {
        foreach (float v in new[] { 1.5f, 3, 4.5f }) foreach (bool told in new[] { true, false }) foreach (float gap in new[] { v - .3f, v + .3f })
        {
            var p = Packages.Kite(v); var (w, me) = Lone(UnitKind.Rifle, p, new Squad(1, UnitKind.Brawler, 1, 45, 20)); var foe = w.Units[1]; Tell(w, foe, OrderKind.Hold); if (told) Tell(w, me, OrderKind.Attack, new(60, 20)); foe.Pos = foe.Prev = me.Pos + new Vector2(gap + me.S.Radius + foe.S.Radius, 0); me.Reload = 1; Run(w, .1f);
            Assert.Equal(gap < v, me.RuleIndex >= 0 && p[me.RulePart][me.RuleIndex].Do == Act.BackAway);
        }
    }

    /// <summary>Exactly what the version before this one saved and shared.</summary>
    const string OldKite = """{ "Name": "My loose kite", "Note": "", "Attack": [ { "When": [], "Do": "AimNearest", "Value": 0, "Type": null, "On": true }, { "When": [ { "Kind": "Reloading", "Value": 0, "Within": 0, "Type": null } ], "Do": "BackAway", "Value": 1.25, "Type": null, "On": true }, { "When": [], "Do": "Shoot", "Value": 0, "Type": null, "On": true } ], "LeftAlone": [ { "When": [], "Do": "AimNearest", "Value": 0, "Type": null, "On": true }, { "When": [ { "Kind": "Reloading", "Value": 0, "Within": 0, "Type": null } ], "Do": "BackAway", "Value": 1.25, "Type": null, "On": true }, { "When": [ { "Kind": "EnemyWithin", "Value": 6, "Within": 0, "Type": null } ], "Do": "Shoot", "Value": 0, "Type": null, "On": true } ], "Reflexes": [] }""",
        OldBulwark = """{ "Name": "Bulwark", "Note": "", "Attack": [ { "When": [], "Do": "AimNearest", "Value": 0, "Type": null, "On": true }, { "When": [], "Do": "Shoot", "Value": 0, "Type": null, "On": true } ], "LeftAlone": [ { "When": [ { "Kind": "EnemyWithin", "Value": 2, "Within": 0, "Type": null } ], "Do": "Shoot", "Value": 0, "Type": null, "On": true }, { "When": [], "Do": "HoldStill", "Value": 0, "Type": null, "On": true } ], "Reflexes": [] }""";

    [Fact] public void OldSavesLoadWithEachNumberOnce()
    {
        var (all, bad) = Package.ReadAll([OldKite, OldBulwark, OldKite.Replace("1.25, \"Type\": null, \"On\": true }, { \"When\": [ { \"Kind\": \"EnemyWithin\"", "4.5, \"Type\": null, \"On\": true }, { \"When\": [ { \"Kind\": \"EnemyWithin\"")]); Assert.Empty(bad);
        // The same rules twice become one list; anything the player made different on purpose stays as it was.
        Assert.Equal(6, all[0].AloneWithin); Assert.Empty(all[0].LeftAlone); Assert.Equal(Packages.TimidKite().Attack.Select(RuleText.Describe), all[0].Attack.Select(RuleText.Describe));
        Assert.Equal(0, all[1].AloneWithin); Assert.Equal(2, all[1].LeftAlone.Count); Assert.Equal(0, all[2].AloneWithin); Assert.Equal((1.25f, 4.5f), (all[2].Attack[1].Value, all[2].LeftAlone[1].Value));
        // Rules written out on purpose in this version are not joined up behind the player's back.
        var own = Packages.Kite().AloneByItself(); Assert.Equal(3, own.LeftAlone.Count); var back = Package.ReadAll([own.ToJson(), Packages.Kite(4).ToJson()]).Read; Assert.Equal(own.ToJson(), back[0].ToJson()); Assert.Equal(Packages.Kite(4).ToJson(), back[1].ToJson());
    }

    [Fact] public void OldSharedTextLoadsAndNewTextKeepsTheDistance()
    {
        var (old, why) = ShareText.Read("Loose kite [M1:Ckxvb3NlIGtpdGUDAAEACwMAfQECAQcBAAMAAQALAwB9AQIBBwEBBwMCWABUig]"); Assert.True(old != null, why); Assert.Equal((6f, 0, 1.25f), (old!.AloneWithin, old.LeftAlone.Count, old.Attack[1].Value));
        var (wall, _) = ShareText.Read("Bulwark [M1:B0J1bHdhcmsCAAEABwEAAgcBAQcDAMgOAQAAXmQ]"); Assert.Equal((0f, 2), (wall!.AloneWithin, wall.LeftAlone.Count));
        foreach (float n in new[] { 1, 6, 7.25f, 14 }) { var p = Packages.Kite().Alone(n); Assert.Equal(n, ShareText.Read(ShareText.Write(p)).Package!.AloneWithin); }
    }

    [Fact] public void WritingSeparateRulesStartsFromTheSameBehaviour()
    {
        foreach (var p in Shipped.Where(p => p.AloneLikeAttack))
        {
            var own = p.Clone().AloneByItself(); Assert.False(own.AloneLikeAttack); Assert.Equal(p.Attack.Select(r => r.Do), own.LeftAlone.Select(r => r.Do));
            // Going back to its spot, for one, never waited for an enemy to come close, so it is copied without the distance.
            foreach (var (a, b) in p.Attack.Zip(own.LeftAlone)) Assert.True((RuleText.Describe(a) == RuleText.Describe(b)) == (a.IsAim || a.Do == Act.BackAway || World.SeesFar(a)), $"{p.Name}: {RuleText.Describe(b)}");
            Assert.Equal(p.ToJson(), own.Alone().ToJson());
        }
    }

    /// <summary>Every package that comes with the game: the player's, the enemy's, and those of the drills.</summary>
    static List<Package> Shipped => Packages.Starter().Concat(Campaign.All.Concat(Challenges.All).Concat(Challenges.Drafts).SelectMany(s => s.Given.Concat(s.Squads.Where(q => q.Package != null).Select(q => q.Package!)))).Concat(Drills.All.SelectMany(d => new[] { d.Starter, d.Answer })).Concat(Enum.GetValues<UnitKind>().Where(k => k.IsSoldier()).SelectMany(k => new[] { Packages.Usual(k, true), Packages.Usual(k, false) })).Concat([Skirmish.Veteran(), Skirmish.Raider()]).DistinctBy(p => p.Name).ToList();

    /// <summary>No package that comes with the game may write the same rules out twice.</summary>
    [Fact] public void EveryPackageInTheGameSaysThingsOnce()
    {
        foreach (var p in Shipped) { Assert.False(!p.AloneLikeAttack && p.Clone().JoinUp().AloneLikeAttack, $"{p.Name} has its Attack rules twice. Use AloneWithin."); Assert.False(p.AloneLikeAttack && p.LeftAlone.Count > 0, $"{p.Name} has Left alone rules that are never read."); }
        log.WriteLine("separate: " + string.Join(", ", Shipped.Where(p => !p.AloneLikeAttack).Select(p => p.Name)));
    }

    // ---------------------------------------------------------------- the fight that teaches it

    /// <summary>
    /// The first fight where the player edits: with what it hands out the squad loses, and one number changed once wins, whether the squad is sent
    /// somewhere close by or nowhere at all, and just the same with separate rules that have the number too. Which number it is, and which values win, is left open, so the fight can be redesigned.
    /// </summary>
    [Fact] public void OneEditIsEnoughHoweverTheSquadIsSent()
    {
        var sc = Campaign.All.First(s => s.CanEdit); var given = Assert.Single(sc.Given); var us = sc.Squads.First(q => q.Team == 0); (string, float?)[] ways = [("no order at all", null), ("a click close by", 4), ("a click a little farther", 6)];
        bool Win(Package p, float? ahead) { var w = sc.Build(T.Clone()); int[] ids = w.StartGroups[us.Group].ToArray(); w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: p)); if (ahead is { } x) w.Issue(new(0, OrderKind.Attack, ids, new(us.X + x, us.Y))); while (w.Winner < 0) w.Step(); return w.Winner == 0; }
        foreach (var (what, x) in ways) Assert.False(Win(given, x), $"{given.Name} as it is handed out wins with {what}");
        var good = new List<string>();
        for (int i = 0; i < given.Attack.Count; i++) for (int c = -1; c < given.Attack[i].When.Count; c++)
        {
            var spot = new Sweep.Spot(Part.Attack, i, c); var r = given.Attack[i]; var info = c < 0 ? RuleText.Acts[r.Do] : RuleText.Conds[r.When[c].Kind]; if (info.Max <= info.Min) continue;
            foreach (float v in Sweep.Range(info.Min, info.Max, info.Step, spot.Get(given), 20))
            {
                var p = given.Clone(); spot.Set(p, v); if (!ways.All(x => Win(p, x.Item2))) continue;
                foreach (var (what, x) in ways) Assert.True(Win(p.Clone().AloneByItself(), x), $"{v} in rule {i + 1} wins, but not when Left alone has rules of its own with that number, with {what}"); good.Add($"{v} in rule {i + 1}");
            }
        }
        log.WriteLine("One edit that wins every way: " + string.Join(", ", good)); Assert.NotEmpty(good);
    }

    /// <summary>A leash written into the rules is the only one, so the number the player sets there is the one that counts.</summary>
    [Fact] public void ALeashInTheRulesReplacesTheBuiltInOne()
    {
        foreach (bool own in new[] { false, true }) foreach (float n in new[] { 4f, 8, 16 })
        {
            // Somebody keeps just out of reach and leads it away.
            var p = Packages.Guard(n, 9); if (own) p.AloneByItself(); var (w, me) = Lone(UnitKind.Rifle, p, new Squad(1, UnitKind.Decoy, 1, 36, 20)); var foe = w.Units[1]; foe.Hp = 1e6f; float far = 0;
            Run(w, 25, () => { var way = me.Pos + new Vector2(8, 0); foe.Pos = foe.Prev = way with { X = MathF.Min(78, way.X) }; far = MathF.Max(far, Vector2.Distance(me.Pos, new(30, 20))); }); Assert.InRange(far, n - .5f, n + 1);
        }
    }

    // ---------------------------------------------------------------- nobody left to wait for

    [Fact] public void AWaveThatFindsNobodyComesLookingButACampStaysPut()
    {
        Scenario Far(bool wave) => new() { Width = 90, Height = 40, TimeLimit = 60, Squads = { new(0, UnitKind.Rifle, 6, 10, 20) { Group = 1 }, new(1, UnitKind.Brawler, 1, 60, 20) { Attack = wave ? new(62, 20) : null } } };
        var w = Far(true).Build(T.Clone()); while (w.Winner < 0) w.Step(); Assert.Equal(0, w.Winner); Assert.InRange(w.Time, T.Standoff, 50);
        w = Far(false).Build(T.Clone()); while (w.Winner < 0) w.Step(); Assert.Equal(1, w.Winner); Assert.Equal(60, w.Time, 0);
    }

    [Fact] public void TheExplanationSaysWhatItIsWaitingFor()
    {
        var (w, me) = Lone(UnitKind.Rifle, Packages.Kite(), new Squad(1, UnitKind.Rifle, 1, 39, 20)); var foe = w.Units[1]; Tell(w, foe, OrderKind.Hold); Thinking? th = null; w.Watching = (u, near) => { if (u == me) th = w.Think(u, near, u.Package); }; Run(w, 1);
        Assert.Contains("nobody is within 6", th!.Doing); Assert.Null(th.Reading); foe.Pos = foe.Prev = new(35.5f, 20); Run(w, .3f); Assert.Equal(Part.Attack, th!.Reading); Assert.Equal(6, th.AloneWithin); Assert.Contains("of Attack", th.Doing);
    }
}
