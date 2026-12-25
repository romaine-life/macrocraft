using System.Diagnostics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;
public class LabTests(ITestOutputHelper log)
{
    static readonly Tuning T = new();
    public static IEnumerable<object[]> DrillIds => Drills.All.Select(d => new object[] { d.Id });
    static Batch Many(LabFight f, int n = 100) { var b = new Batch(f, T, n); b.Work.Wait(); return b; }

    [Theory, MemberData(nameof(DrillIds))] public void StarterFailsAndAnswerPasses(string id)
    {
        var d = Drills.All.First(x => x.Id == id); var bad = d.Fight(); var good = d.Fight(d.Answer); var b = Many(bad); var g = Many(good);
        log.WriteLine($"{d.Title}: starting package {b.PassRate:0%}, answer {g.PassRate:0%} of 100 varied runs");
        Assert.False(bad.Run(T).Passed, "the starting package already passes"); Assert.True(good.Run(T).Passed, "the answer does not pass");
        Assert.True(b.PassRate <= .5f, $"starting package passes {b.PassRate:0%}"); Assert.True(g.PassRate >= Drills.Sturdy, $"answer passes {g.PassRate:0%}");
    }

    /// <summary>Answers stay shut until a drill is solved, so a hint that leaves something out is a dead end.</summary>
    [Theory, MemberData(nameof(DrillIds))] public void TheHintsNameEverythingTheAnswerAdds(string id)
    {
        var d = Drills.All.First(x => x.Id == id); string said = string.Join(" ", d.Hints).ToLowerInvariant(); var missing = new List<string>();
        foreach (var part in Enum.GetValues<Part>()) foreach (var r in d.Answer[part])
        {
            if (d.Starter[part].Any(x => x.Do == r.Do && x.When.Select(w => (w.Kind, w.Type)).SequenceEqual(r.When.Select(w => (w.Kind, w.Type))))) continue;
            string act = RuleText.Acts[r.Do].Text; if (!said.Contains(act)) missing.Add($"the rule \"{act}\"");
            foreach (var w in r.When) { string c = RuleText.Conds[w.Kind].Text; string key = c.Split('{')[0].Trim(); if (!said.Contains(key)) missing.Add($"the condition \"{c}\" of \"{act}\""); }
        }
        log.WriteLine($"{d.Title}: {(missing.Count == 0 ? "complete" : string.Join(", ", missing))}"); if (Followed.Contains(id)) Assert.True(missing.Count == 0, $"{d.Title}: no hint names {string.Join(", ", missing)}");
    }
    static readonly string[] Followed = ["split", "dodge-or-hold", "stand-for-a-hound"];

    [Fact] public void OneLuckyRunSolvesNothing()
    {
        var d = Drills.All.First(x => x.Id == "stand-for-a-hound"); var used = d.Fight(d.Answer).Packages; Assert.False(d.Solved(Drills.Enough - 1, used)); Assert.True(d.Solved(Drills.Enough, used)); Assert.Equal(80, Drills.Enough);
    }

    [Fact] public void TheNextDrillIsOneThatIsNotSolvedYet()
    {
        var all = Drills.All; Assert.Equal(all[1], Drills.After(all[0], new HashSet<string>())); Assert.Equal(all[2], Drills.After(all[0], new HashSet<string> { all[0].Id, all[1].Id }));
        Assert.Equal(all[3], Drills.After(all[^1], all.Where((_, i) => i != 3).Select(x => x.Id).ToHashSet())); Assert.Null(Drills.After(all[^1], all.Select(x => x.Id).ToHashSet()));
    }

    [Fact] public void ALossCanBeOpenedAgainExactly()
    {
        var f = Drills.All.First(d => d.Id == "focus").Fight(); var b = Many(f); var loss = b.Failures[0]; var rec = new Recording();
        Assert.Equal(loss, f.Run(T, loss.Seed, rec)); Assert.Equal(1, rec.Frames[^1].Winner);
        int at = rec.TurningPoint(); Assert.InRange(at, 1, rec.Frames.Count - 2); Assert.Contains(rec.Frames[at].Units, u => u.Team == 0 && u.Rule >= 0);
    }

    [Fact] public void VariedRunsDiffer() { var b = Many(Drills.All[0].Fight(Drills.All[0].Answer), 20); Assert.True(b.Results.Select(r => r.Seconds).Distinct().Count() > 5); Assert.Equal(20, b.Results.Count); }

    [Fact] public async Task EditingDuringABatchDoesNotChangeIt()
    {
        var d = Drills.All[0]; var p = d.Answer.Clone(); var f = d.Fight(p); var b = new Batch(f, T); p.Attack.Clear(); await b.Work; Assert.Equal(Many(d.Fight(d.Answer)).Results, b.Results);
    }

    [Fact] public void ABatchCanBeStopped() { var b = new Batch(Drills.All[0].Fight(), T, 100000); b.Cancel(); Assert.ThrowsAny<Exception>(() => b.Work.Wait(5000)); Assert.False(b.Finished); }

    [Fact] public void EveryCampaignFightRunsInTheLab()
    {
        foreach (var s in Campaign.All) foreach (var o in Enum.GetValues<LabOrder>())
        { var f = new LabFight(s, null, o); for (int i = 0; i < f.Packages.Length; i++) if (s.Squads[i].Team == 0) f.Packages[i] = s.Given.FirstOrDefault(); var r = f.Run(T); Assert.True(r.Started > 0, s.Id); log.WriteLine($"{s.Title} {o}: {(r.Won ? "won" : "lost")} {r.Left}/{r.Started} in {r.Seconds:0}s"); }
    }

    [Fact] public void PackagesCanBeSwappedForOneSquadOnly()
    {
        var s = new Scenario { Squads = { new(0, UnitKind.Rifle, 4, 10, 10), new(0, UnitKind.Rifle, 4, 10, 10), new(1, UnitKind.Brawler, 2, 30, 10) } }; var f = new LabFight(s); f.Packages[1] = Packages.Kite();
        var w = f.Build(T); Assert.Equal(4, w.Units.Count(u => u.Package == f.Packages[1])); Assert.Equal(6, w.Units.Count(u => u.Package == null));
    }

    [Fact] public void EveryRulePieceCanBeChosen()
    {
        var cs = RuleGuide.Conditions.SelectMany(g => g.Pieces).Select(p => p.Kind).ToList(); var acts = RuleGuide.Aims.Concat(RuleGuide.Actions).SelectMany(g => g.Pieces).Select(p => p.Kind).ToList();
        Assert.Equal(Enum.GetValues<Cond>().Where(c => c != Cond.Always).Order(), cs.Order()); Assert.Equal(Enum.GetValues<Act>().Order(), acts.Order());
        foreach (var c in cs) Assert.DoesNotContain("{", RuleText.Describe(RuleGuide.New(c))); foreach (var a in acts) Assert.DoesNotContain("{", RuleText.DescribeAct(RuleGuide.New(a)));
        Assert.All(RuleGuide.Aims.SelectMany(g => g.Pieces), p => Assert.True(new Rule(p.Kind).IsAim)); Assert.All(RuleGuide.Actions.SelectMany(g => g.Pieces), p => Assert.False(new Rule(p.Kind).IsAim));
    }

    [Fact] public void RuleUseAddsUp()
    {
        var d = Drills.All[0]; var f = d.Fight(d.Answer); var rec = new Recording(); f.Run(T, 0, rec); var use = RuleUse.Of(rec, d.Answer);
        Assert.Equal(1, use.Where(x => !d.Answer[x.Key.Part][x.Key.Rule].IsAim).Sum(x => x.Value), .001f);
    }

    [Fact] public void AHundredFightsAreQuick() { var sw = Stopwatch.StartNew(); Many(Drills.All[0].Fight(Drills.All[0].Answer)); log.WriteLine($"100 fights in {sw.ElapsedMilliseconds} ms"); Assert.True(sw.ElapsedMilliseconds < 5000); }

    [Fact] public void AMatchupSurvivesSavingAndAlwaysEnds()
    {
        foreach (var g in Enum.GetValues<Ground>())
        {
            var m = Matchup.Default(); m.Ground = g; m.Ours.Add(new() { Kind = UnitKind.Lobber, Count = 3, Package = Packages.Bombard() }); m.TheirOrder = LabOrder.LeftAlone;
            var a = m.Build().Run(T); var b = Matchup.FromJson(m.ToJson()).Build().Run(T); Assert.Equal(a, b); Assert.Equal(11, a.Started); Assert.Equal(6, a.EnemyStarted);
        }
        Assert.Equal(8, Matchup.FromJson("not a matchup").Ours[0].Count);
    }

    [Fact] public void TheTurningPointComesBeforeTheEndAndWhileBothSidesFight()
    {
        foreach (var d in Drills.All) { var rec = new Recording(); var end = d.Fight().Run(T, 0, rec); int at = rec.TurningPoint(end.Won ? 1 : 0); Assert.InRange(at, 1, rec.Frames.Count - 2); Assert.True(rec.Frames[at].Strength0 > 0 && rec.Frames[at].Strength1 > 0, d.Id); }
    }

    [Fact] public void SharedPathsDoNotChangeAResult()
    {
        // The same walled fight, alone and then after a hundred others have filled the shared paths.
        var m = Matchup.Default(); m.Ground = Ground.Choke; var f = m.Build(); var before = f.Run(T, 7); Many(f); Assert.Equal(before, f.Run(T, 7)); Assert.Equal(before, Many(f).Results.First(r => r.Seed == 7));
    }

    static void SameMind(IEnumerable<Thinking> all, Frame f, string where)
    {
        foreach (var th in all) { int i = Array.FindIndex(f.Units, u => u.Id == th.Unit); if (i < 0 || f.Units[i].Package == null) continue; var u = f.Units[i]; if (u.Rule != th.Follow || (u.Rule >= 0 && u.Part != th.FollowPart)) Assert.Fail($"{where} tick {f.Tick} {u.Kind}: did {u.Part} {u.Rule}, explained {th.FollowPart} {th.Follow}. {th.Doing}"); Honest(th, where, f.Tick); }
    }
    /// <summary>A followed rule must have everything its sentence asks for, and a skipped one must show what was missing.</summary>
    static readonly Dictionary<string, int> Odd = new();
    static void Honest(Thinking th, string where, int tick)
    {
        foreach (var part in Enum.GetValues<Part>()) for (int i = 0; i < th[part].Length; i++)
        {
            var t = th[part][i]; var r = th.Package![part][i]; void Must(bool ok) { if (!ok) Assert.Fail($"{where} tick {tick} {th.Kind}: \"{RuleText.Describe(r)}\" was {t.Verdict}: {string.Join(", ", t.Conds.Select(c => $"{c.Holds} ({c.Now})"))} {t.Why}"); } // The words are only put together when something is wrong. This runs for every rule of every unit in every step.
            // "Keep at it for 3 seconds" means exactly that the conditions no longer matter for so long, and then the explanation must say so.
            bool kept = r.For > 0 && (t.Why.StartsWith("Keeping at it for ") || t.Why.StartsWith("Still on for "));
            if (kept) { } else if (t.Verdict is Verdict.Followed or Verdict.Picked) Must(t.Conds.All(c => c.Holds)); else if (t.Verdict == Verdict.NotMet) Must(t.Conds.Any(c => !c.Holds)); else if (t.Verdict == Verdict.NothingToDo) { Must(t.Conds.All(c => c.Holds)); lock (Odd) { string k = $"{r.Do}: {t.Why}"; Odd[k] = Odd.GetValueOrDefault(k) + 1; } }
            if (t.Conds.Length > 0) Assert.Equal(r.When.Count + RuleText.Needs(r).Length, t.Conds.Length); foreach (var c in t.Conds) Must(c.Now != "" || r.When.Any(w => w.Kind == Cond.Always));
        }
    }

    /// <summary>Every kind of soldier with its usual packages, so every rule piece gets explained somewhere.</summary>
    static IEnumerable<(string, LabFight)> Every()
    {
        foreach (var k in Enum.GetValues<UnitKind>().Where(k => k.IsSoldier() && k is not (UnitKind.Rifle or UnitKind.Decoy)))
        {
            var m = new Matchup(); foreach (var (side, enemy) in new[] { (m.Ours, false), (m.Theirs, true) }) { side.Add(new() { Kind = k, Count = 4, Package = Packages.Usual(k, enemy) }); side.Add(new() { Kind = UnitKind.Rifle, Count = 5, Package = enemy ? Packages.Usual(UnitKind.Rifle, true) : Packages.LooseOrder() }); }
            yield return (k.ToString(), m.Build());
        }
        // Rules about places, friends, habits and squads, and rules that are kept up for a while, on both sides at once.
        foreach (var p in Packages.IdeasShipped().Append(Packages.FireAsYouGo()))
        {
            var kept = p.Clone(); kept.Reflexes.Add(new(Act.BackAway, new Condition(Cond.EnemyWithin, 1.5f), new Condition(Cond.HealthBelow, 60)) { Value = 5, For = 2 });
            var m = new Matchup(); m.Ours.Add(new() { Kind = UnitKind.Rifle, Count = 6, Package = p }); m.Ours.Add(new() { Kind = UnitKind.Lobber, Count = 2, Package = Packages.Bombard() }); m.Theirs.Add(new() { Kind = UnitKind.Runner, Count = 5, Package = Packages.Bait() }); m.Theirs.Add(new() { Kind = UnitKind.Brawler, Count = 4, Package = kept });
            yield return (p.Name, m.Build());
        }
    }

    [Fact] public void TheExplanationAlwaysMatchesWhatTheUnitDid()
    {
        Parallel.ForEach(Drills.All.SelectMany(d => new[] { (d.Id, d.Fight()), (d.Id + "+", d.Fight(d.Answer)) }).Concat(Campaign.All.Where(s => s.Id != "three-fronts").Select(s => (s.Id, new LabFight(s)))).Concat(Every()), x =>
        {
            var (name, f) = x; var r = new LabRun(f.Snapshot(), T, 3);
            while (!r.Over && r.W.Tick < 1200) { var got = new List<Thinking>(); r.W.Watching = (u, near) => got.Add(r.W.Think(u, near, u.Package)); r.Step(); SameMind(got, Frame.Of(r.W), name); }
            // Explaining must not have changed how the fight went.
            var plain = new LabRun(f.Snapshot(), T, 3); while (plain.W.Tick < r.W.Tick) plain.Step(); Assert.Equal(r.W.Units.Select(u => u.Pos), plain.W.Units.Select(u => u.Pos));
        });
    }

    /// <summary>Every action in turn, on every kind of unit that can use it, so none of the sentences escapes the check above.</summary>
    [Fact] public void EverySentenceSaysWhatTheActionNeeds()
    {
        var seen = new HashSet<Act>(); Odd.Clear();
        Parallel.ForEach(Enum.GetValues<Act>().SelectMany(act => Enum.GetValues<UnitKind>().Where(k => k.IsSoldier() && k != UnitKind.Decoy && RuleGuide.Suits(k, act)).Select(k => (act, k))), x =>
        {
            var (act, k) = x;
            var rule = RuleGuide.New(act); rule.Type = act == Act.AimType ? UnitKind.Lobber : act is Act.MendType or Act.AimAttackers ? UnitKind.Rifle : null; var p = new Package { Name = "One", Attack = rule.IsAim ? [rule, new(Act.AimNearest), new(Act.Shoot)] : [new(Act.AimNearest), rule, new(Act.Shoot)] }; if (act is Act.Dodge or Act.Sidestep) p = new() { Name = "One", Attack = { new(Act.Shoot) }, Reflexes = { rule } }; if (act == Act.LowerField) p.Attack.Insert(0, new(Act.RaiseField, [new(Cond.EnemyWithin, 6)]));
            var m = new Matchup { Ours = { new() { Kind = k, Count = 5, Package = p }, new() { Kind = UnitKind.Rifle, Count = 4, Package = Packages.Kite() } }, Theirs = { new() { Kind = UnitKind.Lobber, Count = 2, Package = Packages.Straight() }, new() { Kind = UnitKind.Harpooner, Count = 2, Package = Packages.HookAndHaul() }, new() { Kind = UnitKind.Brawler, Count = 4, Package = Packages.Chaser() } } };
            if (act == Act.AimNearBase) m.Ours.Add(new() { Kind = UnitKind.Depot, Count = 1 });
            var fight = m.Build(); if (act == Act.BlowHorn) fight.Scenario.Squads[0] = fight.Scenario.Squads[0] with { Captain = Flag.Own }; // the horn needs somebody to blow it
            var r = new LabRun(fight.Snapshot(), T, 2); while (!r.Over && r.W.Tick < 900) { var got = new List<Thinking>(); r.W.Watching = (u, near) => got.Add(r.W.Think(u, near, u.Package)); r.Step(); SameMind(got, Frame.Of(r.W), $"{act} on {k}"); foreach (var th in got) if (th.Kind == k && th.Team == 0) foreach (var part in Enum.GetValues<Part>()) for (int i = 0; i < th[part].Length; i++) if (th.Package![part][i].Do == act && th[part][i].Verdict is Verdict.Followed or Verdict.Picked) lock (seen) seen.Add(act); }
        });
        foreach (var (k, n) in Odd.OrderByDescending(x => x.Value)) log.WriteLine($"{n,6}  {k}"); Assert.Empty(Enum.GetValues<Act>().Except(seen));
    }

    [Fact] public void RulesReadAsOneStory()
    {
        Rule R(Act a, params Condition[] w) => new(a, w); Condition C(Cond k, float v = 0, UnitKind? t = null) => new(k, v, t); string[] Read(params Rule[] l) => l.Select((_, i) => RuleText.Describe(l, i)).ToArray();
        Assert.Equal(["Aim at the nearest", "If my weapon is reloading and any enemy is closer than 4.5, back away", "Otherwise, move in and attack"], Read([.. Packages.Kite().Attack]));
        Assert.Equal(["If a rifle is in sight, aim at it", "Otherwise, aim at the nearest", "Always move in and attack"], Read(new Rule(Act.AimType) { Type = UnitKind.Rifle }, R(Act.AimNearest), R(Act.Shoot)));
        Assert.Equal(["If any enemy is closer than 1.5, back away", "If I'm not behind my target yet, circle behind it", "Otherwise, move in and attack", "Never reached: hold still"], Read(new Rule(Act.BackAway) { Value = 1.5f }, R(Act.Flank), R(Act.Shoot), R(Act.HoldStill)));
        // What the player wrote is not said twice, and a rule that is off does not count.
        Assert.Equal(["If a shell is coming at me, dodge the shell"], Read(R(Act.Dodge, C(Cond.ShellComing)))); Assert.Equal(["If a shell is about to hit me, dodge the shell"], Read(R(Act.Dodge)));
        Assert.Equal("Always hold still", Read(new Rule(Act.Shoot) { On = false }, R(Act.HoldStill))[1]);
        foreach (var p in Packages.Starter()) foreach (var part in Enum.GetValues<Part>()) { var all = p[part].Select((_, i) => RuleText.Describe(p[part], i)).ToList(); foreach (var line in all) log.WriteLine($"{p.Name}, {part}: {line}"); Assert.True(all.Count(x => x.StartsWith("Otherwise, aim")) <= 1 && all.Count(x => x.StartsWith("Otherwise") && !x.StartsWith("Otherwise, aim")) <= 1, p.Name); Assert.DoesNotContain(all, x => x.StartsWith("Never")); }
    }

    [Fact] public void AMomentCanBeExplainedLater()
    {
        var f = Drills.All[0].Fight(Drills.All[0].Answer).Snapshot(); var rec = new Recording(); f.Run(T, 5, rec); int at = rec.Frames.Count / 2; SameMind(Moment.Of(f, T, 5, at).Values, rec.Frames[at], "later");
        var alt = f.Snapshot(); foreach (var p in alt.Packages) if (p != null) foreach (var r in p.Attack) r.On = false; var th = Moment.Of(f, T, 5, at, alt.Packages).Values.Where(x => x.Team == 0).ToList(); Assert.NotEmpty(th); Assert.All(th, x => Assert.Equal(-1, x.Follow));
    }

    [Fact] public void AFightPlayedByHandCanBeExplained()
    {
        var sc = Campaign.All[4]; var w = sc.Build(T.Clone()); var rec = new Recording(); rec.Add(w); var mine = w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray(); var kite = Packages.Kite();
        for (int i = 0; i < 400 && w.Winner < 0; i++) { if (i == 20) w.Issue(new(0, OrderKind.Idle, mine, SetsPackage: true, Package: kite)); if (i == 30) w.Issue(new(0, OrderKind.Attack, mine, new(38, 16))); if (i == 200) w.Issue(new(0, OrderKind.Move, mine, new(6, 16))); w.Step(); rec.Add(w); }
        foreach (int at in new[] { 1, 40, 190, 230, rec.Frames.Count - 1 }) { var got = Moment.Of(sc, T.Clone(), w.Log, rec.Frames[at]); Assert.NotNull(got); SameMind(got!.Values, rec.Frames[at], "by hand"); }
    }

    /// <summary>Two squads on their own, switched by hand, and a base that trains: whatever happened, the lab must play the same fight.</summary>
    [Fact] public void TheLabPlaysTheVeryFightThatWasPlayed()
    {
        foreach (var sc in Campaign.All)
        {
            var w = sc.Build(T.Clone()); var kite = sc.Given[0].Clone(); var other = (sc.Given.Count > 1 ? sc.Given[1] : Packages.Press()).Clone(); int[] Of(int tag) => w.Units.Where(u => u.Team == 0 && u.Tag == tag).Select(u => u.Id).ToArray(); var tags = w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).Select(u => u.Tag).Distinct().ToList();
            // The other package comes after 260 ticks, or once a third of them are down: against eighteen guns nobody lives that long.
            int Mine() => w.Units.Count(u => u.Team == 0 && u.Kind.IsSoldier()); int half = 260, began = Mine();
            for (; w.Winner < 0 && w.Tick < 5400;)
            {
                int k = w.Tick; if (k < half && Mine() * 3 <= began * 2) half = k; foreach (int g in tags) { var us = Of(g); if (us.Length == 0) continue; var at = w.Get(us[0])!.Pos; if (k == 10 * g) w.Issue(new(0, OrderKind.Idle, us, SetsPackage: true, Package: kite)); if (k == 20 + g) w.Issue(new(0, OrderKind.Attack, us, at + new System.Numerics.Vector2(14, 0))); if (k == half + g) w.Issue(new(0, OrderKind.Idle, us, SetsPackage: true, Package: other)); if (k == half + 40) w.Issue(new(0, OrderKind.Move, us, at + new System.Numerics.Vector2(-3, 1))); if (k == half + 80) w.Issue(new(0, OrderKind.Idle, us, SetsPackage: true, Package: g == 1 ? null : kite)); if (k == half + 90) w.Issue(new(0, OrderKind.Attack, us, at + new System.Numerics.Vector2(20, 0))); }
                if (sc.Economy && k == 15) { var halls = w.Units.Where(u => u.Kind == UnitKind.Barracks).Select(u => u.Id).ToArray(); w.Issue(new(0, OrderKind.Idle, halls, SetsPackage: true, Package: other)); w.Issue(new(0, OrderKind.Idle, halls, Train: UnitKind.Rifle)); }
                w.Step();
            }
            var mine = kite.Clone(); var f = LabFight.AsPlayed(sc, w.Log.ToArray(), w.Tick, T, p => p.Name == kite.Name ? mine : p); Assert.True(f.FollowsPlayer); Assert.Contains(f.Packages, p => ReferenceEquals(p, mine)); Assert.True(f.Seats.Length > sc.Squads.Count, sc.Id); Assert.All(f.Seats.Skip(sc.Squads.Count), x => Assert.True(x.From > 1));
            var r = new LabRun(f.Snapshot(), T, 0); while (!r.Over && r.W.Tick < w.Tick) r.Step(); Assert.Equal((w.Winner, w.Tick), (r.W.Winner, r.W.Tick)); Assert.Equal(w.Units.Select(u => (u.Id, u.Pos, u.Hp)), r.W.Units.Select(u => (u.Id, u.Pos, u.Hp)));
            // Every unit knows which package it is running, and a package it switched to later can be changed by itself.
            var tried = f.Snapshot(); foreach (var rule in tried.Packages[Array.FindIndex(tried.Packages, p => p != null && p.Name == kite.Name)]!.Attack) rule.On = false; Assert.NotEqual(f.Fingerprint(), tried.Fingerprint()); log.WriteLine($"{sc.Id}: {w.Time:0.0}s, winner {w.Winner}, places {f.Seats.Length}, changed {tried.Run(T)}");
        }
    }

    [Fact] public void ChangingAPackageLearnedFromAnEnemyChangesNothingAboutThem()
    {
        // What the player learned from an enemy is the very object that this enemy fights with.
        foreach (var s in Campaign.All)
            foreach (var theirs in s.Squads.Where(q => q.Team == 1).Select(q => q.Package).OfType<Package>())
            {
                var f = new LabFight(s, null, LabOrder.Attack); var before = f.Packages.ToArray(); Assert.Empty(f.Ours(theirs)); f.Replace(theirs, Packages.Kite()); Assert.Equal(before, f.Packages);
                // Once a squad of ours has it too, only that one is meant.
                int at = s.Squads.FindIndex(q => q.Team == 0); f.Packages[at] = theirs; Assert.Equal([at], f.Ours(theirs)); var mine = Packages.Kite(); f.Replace(theirs, mine); Assert.Equal([at], f.Ours(mine)); before[at] = mine; Assert.Equal(before, f.Packages);
            }
    }

    [Fact] public void InTheLabABaseTrainsByItsStandingOrders()
    {
        var sc = Campaign.All.First(s => s.Id == "home-fire"); LabFight Fight(BuildPlan? plan) { var f = new LabFight(sc, null, LabOrder.LeftAlone) { Plan = plan }; for (int i = 0; i < f.Packages.Length; i++) if (sc.Squads[i].Team == 0) f.Packages[i] = Packages.Kite(); return f; }
        static BuildPlan Rifles(int most) => new() { Name = "Rifles", Lines = { new(PlanAct.Train) { Make = UnitKind.Rifle, UpTo = most } } };
        // Whoever was trained counts, also those who fell since.
        var trained = new Dictionary<LabRun, HashSet<int>>(); int Made(LabRun r) => trained[r].Count;
        LabRun Watch(LabFight f)
        {
            var r = new LabRun(f.Snapshot(), T, 0); var ids = trained[r] = [];
            while (!r.Over && r.W.Tick < 60 * 30) { r.Step(); foreach (var u in r.W.Units) if (u is { Team: 0, Kind: UnitKind.Rifle } && sc.Squads[r.SquadOf[u.Id]].Kind.IsBuilding()) ids.Add(u.Id); }
            return r;
        }
        var none = Watch(Fight(null)); var some = Watch(Fight(Rifles(40))); Assert.Equal(0, Made(none)); Assert.True(Made(some) >= 3, $"only {Made(some)} trained in a minute"); Assert.NotEqual(Fight(Rifles(40)).Fingerprint(), Fight(Rifles(12)).Fingerprint());
        // A trained unit runs the package of the building that made it, and the lab knows which one that is.
        foreach (var u in some.W.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Rifle)) { Assert.True(some.SeatOf.TryGetValue(u.Id, out int seat)); Assert.Same(some.Fight.Packages[seat], u.Package); }

        // In a fight as it was played, a plan set in the lab takes the place of the player's, and the rest of their orders stay.
        var w = sc.Build(T.Clone()); w.Issue(new(0, OrderKind.Idle, [], Plan: Rifles(9))); while (w.Winner < 0 && w.Tick < 60 * 30) w.Step(); var played = LabFight.AsPlayed(sc, w.Log.ToArray(), w.Tick, T); Assert.Equal(9, played.PlanPlayed!.Lines[0].UpTo);
        int before = Made(Watch(played)); Assert.True(before > 0); played.Plan = Rifles(1); Assert.True(Made(Watch(played)) < before);
    }

    [Fact] public void PackagesThatAPlanHandsOutCanBeChangedInTheLab()
    {
        var sc = Skirmish.Make(Level.Recruit, Opening.Steady); sc.StartMinerals = 900; static BuildPlan Plan(Package p) => new() { Name = "Rifles", Lines = { new(PlanAct.Build) { Make = UnitKind.Barracks, UpTo = 1 }, new(PlanAct.Train) { Make = UnitKind.Rifle, UpTo = 6 }, new(PlanAct.SendNew) { Make = UnitKind.Rifle, Squad = 1, Package = p.Name, Pack = p } } };
        LabRun Watch(LabFight f) { var r = new LabRun(f.Snapshot(), T, 0); while (!r.Over && r.W.Tick < 120 * 30) r.Step(); return r; } var kite = Packages.Kite(); var f = new LabFight(sc, null, LabOrder.LeftAlone) { Plan = Plan(kite) };
        var (place, kinds) = Assert.Single(f.Trained); Assert.Same(kite, f.Packages[place]); Assert.Equal([UnitKind.Rifle], kinds); Assert.True(f.Seats[place].Trained);
        void AllRun(LabRun r, Package want) { var made = r.W.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Rifle).ToList(); Assert.True(made.Count >= 3, $"only {made.Count} trained"); foreach (var u in made) { Assert.Equal(place, r.SeatOf[u.Id]); Assert.Same(r.Fight.Packages[place], u.Package); Assert.Equal(want.ToJson(), u.Package!.ToJson()); } }
        AllRun(Watch(f), kite); string before = f.Fingerprint(); f.Packages[place] = Packages.Press(); Assert.NotEqual(before, f.Fingerprint()); AllRun(Watch(f), Packages.Press()); Assert.Equal("Press", f.NameNow("Kite"));

        // The same in a fight as it was played: unchanged it comes out the same, and a change reaches the units the plan sorted.
        var w = sc.Build(T.Clone()); w.Issue(new(0, OrderKind.Idle, [], Plan: Plan(kite))); while (w.Winner < 0 && w.Tick < 120 * 30) w.Step(); var played = LabFight.AsPlayed(sc, w.Log.ToArray(), w.Tick, T); place = Assert.Single(played.Trained).Place;
        var same = Watch(played); AllRun(same, kite); Assert.Equal(w.Units.Select(u => (u.Id, u.Pos, u.Hp)), same.W.Units.Select(u => (u.Id, u.Pos, u.Hp))); played.Packages[place] = Packages.Press(); AllRun(Watch(played), Packages.Press());
    }

    [Fact] public void InTheLabEverySquadStaysOnItsOwnRoad()
    {
        foreach (var id in new[] { "two-fronts", "three-fronts" })
        {
            var sc = Campaign.All.First(s => s.Id == id); var f = new LabFight(sc); for (int i = 0; i < sc.Squads.Count; i++) if (sc.Squads[i].Team == 0) f.Packages[i] = sc.Given[0]; var r = new LabRun(f.Snapshot(), T, 0);
            while (!r.Over && r.W.Time < 12) { r.Step(); foreach (var u in r.W.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && u.Pos.X > 27 && u.Pos.X < 37)) Assert.True(ReferenceEquals(sc.Squads.Where(q => q.Team == 0 && q.Kind.IsSoldier()).MinBy(q => MathF.Abs(u.Pos.Y - q.Y)), sc.Squads[r.SquadOf[u.Id]]), $"{id}: {u.Kind} of the squad at {sc.Squads[r.SquadOf[u.Id]].Y} is at {u.Pos}"); }
            Assert.All(r.W.Log.Where(c => c.Tick == 0), c => Assert.True(MathF.Abs(c.Cmd.Point.Y - r.W.GetAny(c.Cmd.Units[0])!.Start.Y) < 9)); Assert.Equal(sc.Squads.Count(s => s.Team == 0 && s.Kind.IsSoldier() && !sc.HasPost(new(s.X, s.Y))), r.W.Log.Count(c => c.Tick == 0 && c.Cmd.Units.Length > 1));
            // One attack order to each squad and nothing more is what a player who lets go does, to its own post if it has a gate behind it. The lab must come out much the same.
            var w = sc.Build(T.Clone(), 1, 0, s => f.Packages[sc.Squads.IndexOf(s)]); foreach (var g in w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).GroupBy(u => u.Tag).ToList()) { if (sc.HasPost(g.First().Start)) { foreach (var u in g) w.Issue(new(0, OrderKind.Attack, [u.Id], u.Start)); continue; } var foe = w.Units.Where(u => u.Team == 1 && MathF.Abs(u.Pos.Y - g.First().Pos.Y) < 9).MinBy(u => System.Numerics.Vector2.Distance(u.Pos, g.First().Pos))!; w.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), foe.Pos)); }
            // Without hands a fight can also end in a stand-off, with the last enemies out of sight. The lab then sends the squad on, so the two are compared at that moment instead.
            bool StandOff() => w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).All(u => u.Order.Kind == OrderKind.Idle && u.SinceEnemy > 3); (int Us, int Them) Left(World x) => (x.Units.Count(u => u.Alive && u.Team == 0), x.Units.Count(u => u.Alive && u.Team == 1));
            while (w.Winner < 0 && !StandOff()) w.Step();
            if (w.Winner < 0)
            {
                var same = new LabRun(f.Snapshot(), T, 0); while (!same.Over && same.W.Tick < w.Tick) same.Step(); var (a, b) = (Left(w), Left(same.W)); log.WriteLine($"{id}: a stand-off after {w.Time:0.0}s with {a.Us} against {a.Them} left, in the lab {b.Us} against {b.Them}");
                Assert.InRange(b.Us, a.Us - 3, a.Us + 3); Assert.InRange(b.Them, a.Them - 3, a.Them + 3); continue;
            }
            var lab = f.Run(T); log.WriteLine($"{id}: hands off {w.Winner} in {w.Time:0.0}s, in the lab {(lab.Won ? 0 : 1)} in {lab.Seconds:0.0}s"); Assert.Equal(w.Winner == 0, lab.Won); Assert.InRange(lab.Seconds, w.Time * .6f, w.Time * 1.6f);
        }
    }

    [Fact] public async Task ASweepFindsTheGoodRangeAndAdmitsLuck()
    {
        var d = Drills.All.First(x => x.Id == "step-back"); var p = d.Answer.Clone(); int at = p.Attack.FindIndex(r => r.Do == Act.BackAway); Assert.True(at >= 0); float now = p.Attack[at].Value;
        var s = new Sweep(d.Fight(p), T, [0], new(Part.Attack, at), Sweep.Range(1, 14, .25f, now), 40); await s.Work; Assert.Equal(s.Total, s.Done); int mine = Array.IndexOf(s.Values, now); Assert.Contains(mine, s.AsGood); Assert.DoesNotContain(0, s.AsGood); Assert.False(s.Beats(mine, mine)); Assert.Contains("as good as any", s.Verdict(now, v => v.ToString()));
        // The same runs as an ordinary test of that value.
        var b = new Batch(d.Fight(p), T, 40); await b.Work; Assert.Equal(b.PassRate, s.Pass(mine).Rate, 4);
        // A number that does nothing must not be given a winner.
        var idle = d.Fight(p); idle.Packages[0]!.Attack.Add(new(Act.Spread) { Value = 2, On = false }); var z = new Sweep(idle, T, [0], new(Part.Attack, idle.Packages[0]!.Attack.Count - 1), Sweep.Range(1, 3, .25f, 2), 20); await z.Work; Assert.Equal(z.Values.Length, z.AsGood.Length); Assert.DoesNotContain("best", z.Verdict(2, v => v.ToString()));
    }

    [Fact] public void TheScoreSaysHowSureItIs()
    {
        // A hundred runs of an even fight are easily ten points off. A sure win needs no such words, and the same package twice is never called better or worse.
        var even = Many(new Matchup { Ours = { new() { Kind = UnitKind.Rifle, Count = 8 } }, Theirs = { new() { Kind = UnitKind.Rifle, Count = 8 } } }.Build()); Assert.InRange(even.GiveOrTake, 7, 11); Assert.False(even.Differs(Many(even.Fight)));
        var d = Drills.All[0]; var good = Many(d.Fight(d.Answer)); var bad = Many(d.Fight(new Package { Name = "Stand and shoot", Attack = { new(Act.AimNearest), new(Act.Shoot) } })); Assert.Equal(0, bad.GiveOrTake); Assert.True(good.Differs(bad)); Assert.True(bad.Differs(good));
    }
    [Fact] public void SweepValuesFitTheSlider() { var v = Sweep.Range(1, 14, .5f, 4.5f); Assert.Contains(4.5f, v); Assert.True(v.Length <= 14); Assert.Equal(1, v[0]); Assert.Equal(14, v[^1]); Assert.All(v, x => Assert.Equal(0, (x - 1) % .5f, 3)); Assert.Equal([0f, 1, 2], Sweep.Range(0, 2, 1, 1)); }

    [Fact] public void EveryPackageSurvivesBeingSharedAsText()
    {
        var all = Packages.Starter().Concat(Campaign.All.SelectMany(s => s.Given.Concat(s.Squads.Where(q => q.Package != null).Select(q => q.Package!)))).Concat(Drills.All.SelectMany(d => new[] { d.Starter, d.Answer })).Concat(Enum.GetValues<UnitKind>().Where(k => k.IsSoldier()).SelectMany(k => new[] { Packages.Usual(k, true), Packages.Usual(k, false) })).ToList();
        // Every rule piece there is, whether or not a shipped package uses it.
        var odd = new Package { Name = "Everything" }; foreach (var a in Enum.GetValues<Act>()) { var r = RuleGuide.New(a); foreach (var c in Enum.GetValues<Cond>().Skip((int)a % 7).Take(8)) r.When.Add(RuleGuide.New(c)); r.On = (int)a % 3 != 0; (r.IsAim ? odd.Attack : odd.Reflexes).Add(r); } all.Add(odd); all.Add(new() { Name = "Nothing at all" });
        foreach (var p in all)
        {
            string text = ShareText.Write(p); Assert.DoesNotContain('\n', text); var (back, problem) = ShareText.Read(text); Assert.True(back != null, $"{p.Name}: {problem}"); Assert.Equal(p.Name, back!.Name);
            foreach (var part in Enum.GetValues<Part>()) Assert.Equal(p[part].Select(r => (RuleText.Describe(r), r.On, r.Value, r.Type)), back[part].Select(r => (RuleText.Describe(r), r.On, r.Value, r.Type)));
        }
        // Short enough for a chat message.
        Assert.All(Packages.Starter(), p => Assert.InRange(ShareText.Write(p).Length, 10, 220));
    }

    /// <summary>In a fight of the player's own a squad may start with a package. The lab tests the fight as it starts, and only squads that start with nothing get what is on the keys.</summary>
    [Fact] public void ASquadThatStartsWithAPackageKeepsItInTheLab()
    {
        var s = FightMaker.Fresh(); s.Squads.Add(new(0, UnitKind.Rifle, 4, 9, 20) { Group = 2, Package = Packages.Press() }); s.Squads.Add(new(0, UnitKind.Barracks, 1, 4, 14)); var f = new LabFight(s); f.Deal([Packages.Encircle(), Packages.Kite()]);
        Assert.Equal(["Kite", "Chaser", "Chaser", "Press", "Kite"], f.Packages.Select(p => p?.Name)); f = new LabFight(s); f.Deal([]); Assert.Equal([null, "Chaser", "Chaser", "Press", null], f.Packages.Select(p => p?.Name));
        // It is not a small thing: with the other package this would be another fight.
        foreach (var x in Campaign.All.Concat(Challenges.All)) { var g = new LabFight(x); g.Deal(Packages.Starter()); for (int i = 0; i < x.Squads.Count; i++) if (x.Squads[i].Package is { } own) Assert.Same(own, g.Packages[i]); }
    }

    /// <summary>"Change the matchup" goes on from what the lab has made of it, and not from where it began.</summary>
    [Fact] public void AMatchupTakesOverWhatTheLabMadeOfIt()
    {
        // The squads don't stand in the order they were chosen in: fighters are in front.
        var m = new Matchup { Ours = { new() { Kind = UnitKind.Lobber, Count = 2, Package = Packages.Gunner() }, new() { Kind = UnitKind.Rifle, Count = 8, Package = Packages.Kite() }, new() { Kind = UnitKind.Brawler, Count = 3 } }, Theirs = { new() { Kind = UnitKind.Rifle, Count = 4, Package = Packages.Press() }, new() { Kind = UnitKind.Brawler, Count = 6, Package = Packages.Chaser() } } };
        var saved = Matchup.FromJson(m.ToJson()); var f = m.Build(); int At(int team, UnitKind k) => f.Scenario.Squads.FindIndex(q => q.Team == team && q.Kind == k); var mine = Packages.Kite(); mine.Name = "My kite"; mine.Attack[1].Value = 2; f.Packages[At(0, UnitKind.Rifle)] = mine; f.Packages[At(0, UnitKind.Lobber)] = null; f.Packages[At(1, UnitKind.Rifle)] = Packages.Kite(); f.Order = LabOrder.LeftAlone;
        Assert.True(saved.Take(f)); Assert.Equal([null, "My kite", null], saved.Ours.Select(e => e.Package?.Name)); Assert.Equal(["Kite", "Chaser"], saved.Theirs.Select(e => e.Package?.Name)); Assert.Equal(LabOrder.LeftAlone, saved.OurOrder); Assert.Equal(f.Fingerprint(), Matchup.FromJson(saved.ToJson()).Build().Fingerprint());
        // A practice fight goes by the same name. It has other squads, so it leaves the matchup alone.
        var other = new Matchup { Ours = { new() { Kind = UnitKind.Rifle, Count = 7 } }, Theirs = m.Theirs }; string was = saved.ToJson(); Assert.False(saved.Take(other.Build())); Assert.False(saved.Take(new LabFight(Campaign.All[0]))); Assert.Equal(was, saved.ToJson());
    }

    /// <summary>The game must be able to read whatever it writes, and nothing stops a player at forty rules.</summary>
    [Fact] public void ALongPackageSurvivesBeingSharedToo()
    {
        foreach (int n in new[] { 40, 41, 255 })
        {
            var p = new Package { Name = "Long", Attack = Enumerable.Range(0, n).Select(i => new Rule(Act.BackAway, new Condition(Cond.EnemyWithin, 1 + i % 9)) { Value = 1 + i % 7 }).ToList(), AloneWithin = 6 }; p.Attack[0].When = Enumerable.Range(0, Math.Min(n, 255)).Select(i => new Condition(Cond.Reloading)).ToList();
            var (back, problem) = ShareText.Read(ShareText.Write(p)); Assert.True(back != null, $"{n} rules: {problem}"); Assert.Equal(p.ToJson(), back!.ToJson());
            var s = FightMaker.Fresh(); s.Given = [p]; var (fight, why) = FightText.Read(FightText.Write(s)); Assert.True(fight != null, $"{n} rules in a fight: {why}"); Assert.Equal(n, fight!.Given[0].Attack.Count);
        }
    }

    /// <summary>Text can be spoiled and still carry the right sum, if somebody means to. Whatever comes out of it has to be a package like any other.</summary>
    [Fact] public void SpoiledTextNeverBreaksAnything()
    {
        var rng = new Random(1); var good = Packages.IdeasShipped().Concat(Packages.Starter()).Select(p => Bytes(ShareText.Write(p))).ToList(); int read = 0; const int tries = 4000;
        for (int i = 0; i < tries; i++)
        {
            byte[] b; if (i % 4 == 0) { b = new byte[rng.Next(4, 60)]; rng.NextBytes(b); if (i % 8 == 0) { b[0] = 1; b[1] = (byte)'x'; b[2] = (byte)rng.Next(4); } }
            else { b = good[rng.Next(good.Count)][..^2]; for (int k = rng.Next(1, 4); k > 0; k--) b[rng.Next(b.Length)] = (byte)rng.Next(256); if (rng.Next(5) == 0) b = b[..rng.Next(4, b.Length)]; }
            var (p, problem) = ShareText.Read(Text(b)); if (p == null) { Assert.EndsWith(".", problem); continue; }
            read++; Assert.Equal(p.ToJson(), ShareText.Read(ShareText.Write(p)).Package?.ToJson()); foreach (var part in Enum.GetValues<Part>()) foreach (var r in p[part]) { Assert.NotEqual("", RuleText.Describe(r)); Assert.True(float.IsFinite(r.Value) && float.IsFinite(r.For)); }
        }
        log.WriteLine($"{read} of {tries} could be read"); Assert.InRange(read, tries / 20, tries); // Otherwise all of them stopped at the sum, and nothing behind it was tried.
        static byte[] Bytes(string s) { string x = s[(s.IndexOf(':') + 1)..^1].Replace('-', '+').Replace('_', '/'); return Convert.FromBase64String(x.PadRight((x.Length + 3) / 4 * 4, '=')); }
        static string Text(byte[] b) { int c = 0xffff; foreach (byte x in b) { c ^= x << 8; for (int k = 0; k < 8; k++) c = (c & 0x8000) != 0 ? (c << 1 ^ 0x1021) & 0xffff : c << 1 & 0xffff; } return "[M1:" + Convert.ToBase64String([.. b, (byte)(c >> 8), (byte)c]).TrimEnd('=').Replace('+', '-').Replace('/', '_') + "]"; }
    }

    [Fact] public void BadTextIsRefusedInPlainWords()
    {
        string good = ShareText.Write(Packages.Kite());
        foreach (string s in new[] { "hello", "[M1:", "[M1:]", "Kite [M1:????]", good[..^4], good[..(good.Length / 2)], "{\"Name\":\"x\"}", "https://example.com/a?b=[M1:AAAA]" }) { var (p, why) = ShareText.Read(s); Assert.True(p == null, s); Assert.EndsWith(".", why.TrimEnd(']').Replace("...", ".")); Assert.DoesNotContain("xception", why); }
        Assert.Equal((null, ""), ShareText.Read("  \n ")); Assert.Equal((null, ""), ShareText.Read(null));
        // One changed letter anywhere in the code is noticed.
        int from = good.IndexOf(':') + 1; for (int i = from; i < good.Length - 1; i++) { var c = good.ToCharArray(); c[i] = c[i] == 'A' ? 'B' : 'A'; var (p, _) = ShareText.Read(new(c)); if (p != null) Assert.Equal(ShareText.Write(p), good); }
        Assert.Contains("newer", ShareText.Read(good.Replace("[M1:", "[M2:")).Problem);
        // Wrapped, quoted and padded text still works.
        Assert.NotNull(ShareText.Read("> try this one: " + good[..30] + "\r\n> " + good[30..] + "  thanks!").Package);
    }

    /// <summary>Text shared today must still mean the same tomorrow, so new pieces may only be added at the end of these lists.</summary>
    [Fact] public void ASolvedDrillSaysWhetherFewerRulesWouldDo()
    {
        var d = Drills.All.First(x => x.Id == "step-back"); Assert.Equal(3, d.Par); var p = d.Answer.Clone(); p.Attack.Insert(0, new(Act.AimWeakest)); p.Attack.Add(new(Act.Spread) { Value = 2, On = false }); p.LeftAlone.Add(new(Act.Shoot));
        Assert.Equal(5, d.Used(d.Fight(p).Packages)); Assert.Equal("You used 5 rules. 3 are enough.", d.Leaner(5)); Assert.Equal("With 3 rules, as few as the answer.", d.Leaner(3)); Assert.Equal("With only 1 rule, fewer than the answer.", d.Leaner(1));
        // Two squads that share a package have one package between them, and friends who bring their own don't count.
        foreach (var x in Drills.All) { Assert.Equal(x.Par, x.Used(x.Fight(x.Answer).Packages)); Assert.Equal(x.Par, x.Used(x.Fight(x.Answer).Snapshot().Packages)); }
    }

    [Fact] public void MistakesAreSeenBeforeTheFightAndNobodyIsWronglyAccused()
    {
        static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v }; string Of(Package p, int i, UnitKind k = UnitKind.Rifle) => Slips.Of(p, Part.Attack, i, k, T); Package P(params Rule[] r) => new() { Name = "Try", Attack = [new(Act.AimNearest), .. r, new(Act.Shoot)] };
        Assert.Equal("Rifles reach 5. Backing off at 6, they hardly ever get to shoot.", Of(P(V(Act.BackAway, 6)), 1)); Assert.Equal("Brawlers have to get close to hit. With this they hardly ever do.", Of(P(V(Act.BackAway, 6)), 1, UnitKind.Brawler));
        Assert.Equal("", Of(P(V(Act.BackAway, 4.5f)), 1)); Assert.Equal("", Of(P(V(Act.BackAway, 6, new Condition(Cond.Reloading))), 1)); Assert.Equal("", Of(P(V(Act.BackAway, 6)), 1, UnitKind.Lobber)); Assert.Equal("", Of(P(new Rule(Act.Shoot, new Condition(Cond.WeaponReady)), V(Act.BackAway, 6)), 2));
        const string clash = "These can't both be true, so this rule is never followed."; Assert.Equal(clash, Of(P(new Rule(Act.HoldStill, new(Cond.WeaponReady), new(Cond.Reloading))), 1)); Assert.Equal(clash, Of(P(V(Act.BackAway, 3, new Condition(Cond.NoEnemyWithin, 4))), 1)); Assert.Equal("", Of(P(V(Act.BackAway, 6, new Condition(Cond.NoEnemyWithin, 4), new Condition(Cond.Reloading))), 1));
        // The claim about never shooting, measured: a handful of shots, where the same rifles fire dozens once the distance is right.
        int Shots(float back) { var m = new Matchup { Ours = { new() { Kind = UnitKind.Rifle, Count = 8, Package = P(V(Act.BackAway, back)) } }, Theirs = { new() { Kind = UnitKind.Brawler, Count = 5 } } }; var r = new LabRun(m.Build().Snapshot(), T, 0); int n = 0; while (!r.Over && r.W.Tick < 30 * 20) { r.Step(); n += r.W.Events.Count(e => e.Kind == EvKind.Shot); } return n; }
        int never = Shots(6), fine = Shots(4.5f); log.WriteLine($"shots in 20 seconds: {never} backing off at 6, {fine} at 4.5"); Assert.True(never * 5 < fine, $"{never} against {fine}");
        // Nothing the game itself hands out may be marked.
        foreach (var k in Enum.GetValues<UnitKind>().Where(k => k.IsSoldier())) foreach (bool enemy in new[] { false, true }) Clean(Packages.Usual(k, enemy), k); foreach (var d in Drills.All) { Clean(d.Answer, d.Scenario.Squads.First(s => s.Team == 0 && s.Package == null).Kind); Clean(d.Starter, d.Scenario.Squads.First(s => s.Team == 0 && s.Package == null).Kind); }
        foreach (var s in Campaign.All.Concat(Challenges.All)) foreach (var q in s.Squads) if (q.Package is { } p) Clean(p, q.Kind); foreach (var p in Packages.IdeasShipped()) Clean(p, UnitKind.Rifle);
        static void Clean(Package? p, UnitKind k) { if (p != null) foreach (var part in Enum.GetValues<Part>()) for (int i = 0; i < p[part].Count; i++) Assert.True(Slips.Of(p, part, i, k, T) == "", $"{p.Name} for {k}: {RuleText.Describe(p[part][i])}: {Slips.Of(p, part, i, k, T)}"); }
    }

    [Fact] public void EveryPieceHasItsOwnNumberInSharedText()
    {
        foreach (var all in new[] { Enum.GetValues<Cond>().Cast<Enum>(), Enum.GetValues<Act>().Cast<Enum>(), Enum.GetValues<UnitKind>().Cast<Enum>() }) { var n = all.Select(ShareText.Number).ToList(); Assert.All(all, x => Assert.True(ShareText.Number(x) >= 0, $"{x} needs a place at the end of the list in ShareText.cs, or packages that use it can't be shared.")); Assert.Equal(n.Count, n.Distinct().Count()); }
    }

    [Fact] public void SharedTextKeepsItsMeaning()
    {
        int N(Enum x) => ShareText.Number(x); Assert.Equal((28, 35, 45, 47), (N(Cond.NearWall), N(Cond.MendingAbove), N(Cond.NoSquadFighting), N(Cond.TargetWorn))); Assert.Equal((20, 31, 37, 12), (N(Act.Continue), N(Act.LowerField), N(Act.AimNearBase), N(UnitKind.Jammer))); Assert.Equal((48, 38, 39), (N(Cond.TargetPassing), N(Act.GetInFront), N(Act.BlowHorn)));
        var want = new Package { Name = "Old friend", Attack = { new Rule(Act.AimType, new Condition(Cond.EnemyWithin, 6.25f, UnitKind.Lobber)) { Type = UnitKind.Lobber }, new Rule(Act.AimNearest), new Rule(Act.BackAway, new Condition(Cond.Reloading), new Condition(Cond.EnemiesSeen, 3, UnitKind.Brawler, 7.5f)) { Value = 4.5f }, new Rule(Act.Shoot) }, Reflexes = { new Rule(Act.Sidestep, new Condition(Cond.HookComing)), new Rule(Act.Dodge, new Condition(Cond.ShellComing)) { On = false } } };
        var (p, problem) = ShareText.Read("Old friend [M1:Ck9sZCBmcmllbmQEAwkCAQcLAnECAAEACwMBwgICAQ4PASwC7gEHAQAAAhgBAR8BDwABFQGI3Q]"); Assert.True(p != null, problem); Assert.Equal(want.ToJson(), p!.ToJson());
    }

    [Fact] public async Task EveryRuleCanSayWhatItIsWorth()
    {
        var d = Drills.All.First(x => x.Id == "step-back"); var p = d.Answer.Clone(); p.Attack.Add(new(Act.Spread) { Value = 2, On = false }); p.LeftAlone.Add(new(Act.AimNearest)); var f = d.Fight(p); var b = Many(f, 40); var w = new Worth(f, T, [0], b.Results); await w.Work; var all = w.Known.ToList(); Assert.Equal(p.Attack.Count + 1, all.Count);
        var back = all.First(x => x.Part == Part.Attack && p.Attack[x.Rule].Do == Act.BackAway); log.WriteLine(string.Join("\n", all.Select(x => $"{x.Part} {x.Rule}: {x.Label}. {x.Tip(true)}"))); Assert.Equal(Worth.Side.Helps, back.Verdict); Assert.True(back.Clear); Assert.StartsWith("Without it: ", back.Label); Assert.Equal(b.Results.Count(r => r.Passed), back.As);
        // A rule below the one that takes every case, or in a part that never applies, changes nothing.
        Assert.All(all.Where(x => !x.On || x.Part == Part.LeftAlone), x => { Assert.Equal(Worth.Side.Nothing, x.Verdict); Assert.Equal(x.As, x.Other); }); Assert.Equal(d.Answer.ToJson(), d.Answer.Clone().ToJson()); Assert.False(p.Attack[^1].On);
    }

    [Fact] public void AWorthIsOnlyClaimedWhenItIsMoreThanLuck()
    {
        LabResult R(int i, bool pass, int left = 4, int foes = 0) => new((ulong)i, pass, pass, left, 8, foes, 8, .5f, 20); Worth.Of J(bool on, Func<int, bool> now, Func<int, bool> other) => Worth.Judge(Part.Attack, 0, on, Enumerable.Range(0, 100).Select(i => R(i, now(i))).ToList(), Enumerable.Range(0, 100).Select(i => R(i, other(i))).ToList());
        Assert.Equal("Makes no difference", J(true, i => i < 50, i => i < 47).Label); Assert.Equal("Without it: 20%", J(true, i => i < 90, i => i < 20).Label); Assert.Equal("Better without: 90%", J(true, i => i < 20, i => i < 90).Label); Assert.Equal("With it: 90%", J(false, i => i < 20, i => i < 90).Label); Assert.Equal("Worse with it: 20%", J(false, i => i < 90, i => i < 20).Label);
        var little = Worth.Judge(Part.Attack, 0, true, Enumerable.Range(0, 100).Select(i => R(i, false, 0, 2 + i % 2)).ToList(), Enumerable.Range(0, 100).Select(i => R(i, false, 0, 5 + i % 2)).ToList()); Assert.Equal("Helps a little", little.Label); Assert.Contains("they had 5.5 instead of 2.5", little.Tip(true));
    }

    [Theory, InlineData(UnitKind.Rifle), InlineData(UnitKind.Medic)] public async Task APackageCanBeTriedAgainstEveryone(UnitKind k)
    {
        var a = new AllRound(k, Packages.Usual(k, false), T, 8); await a.Work; Assert.Equal(a.Total, a.Done); log.WriteLine(string.Join("\n", a.Rows.Select(r => $"{r.Foe.Name}: {string.Join(" and ", r.Fight.Ours.Select(e => $"{e.Count} {e.Kind}"))} v {string.Join(" and ", r.Fight.Theirs.Select(e => $"{e.Count} {e.Kind}"))}: {r.Rate:0%}, no package {r.BareRate:0%}")) + "\n" + a.Verdict()); Assert.All(a.Rows, r => Assert.Equal(8, r.N)); Assert.EndsWith(".", a.Verdict());
        // Both sides cost about the same, and what is tested is what opens in the lab.
        int Cost(List<Matchup.Entry> l) => l.Sum(e => e.Count * (int)T[e.Kind].Cost); Assert.All(a.Rows, r => Assert.InRange(Cost(r.Fight.Theirs), Cost(r.Fight.Ours) * .75f, Cost(r.Fight.Ours) * 1.3f)); var row = a.Rows[2]; Assert.Equal(row.Rate, Many(AllRound.Setup(k, Packages.Usual(k, false), row.Foe, T).Build(), 8).WinRate, 4);
    }
    [Fact] public void TheRightUnitIsGuessedForAPackage() { foreach (var k in new[] { UnitKind.Rifle, UnitKind.Brawler, UnitKind.Lobber, UnitKind.Harpooner, UnitKind.Medic, UnitKind.Jammer }) Assert.Equal(k, AllRound.For(Packages.Usual(k, false))); }
}
