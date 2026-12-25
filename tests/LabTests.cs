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

    [Fact] public void ALossCanBeOpenedAgainExactly()
    {
        var f = Drills.All.First(d => d.Id == "focus").Fight(); var b = Many(f); var loss = b.Failures[0]; var rec = new Recording();
        Assert.Equal(loss, f.Run(T, loss.Seed, rec)); Assert.Equal(1, rec.Frames[^1].Winner);
        int at = rec.TurningPoint(); Assert.InRange(at, 1, rec.Frames.Count - 2); Assert.Contains(rec.Frames[at].Units, u => u.Team == 0 && u.Rule >= 0);
    }

    [Fact] public void VariedRunsDiffer() { var b = Many(Drills.All[0].Fight(Drills.All[0].Answer), 20); Assert.True(b.Results.Select(r => r.Seconds).Distinct().Count() > 5); Assert.Equal(20, b.Results.Count); }

    [Fact] public void EditingDuringABatchDoesNotChangeIt()
    {
        var d = Drills.All[0]; var p = d.Answer.Clone(); var f = d.Fight(p); var b = new Batch(f, T); p.Attack.Clear(); b.Work.Wait(); Assert.Equal(Many(d.Fight(d.Answer)).Results, b.Results);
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
        foreach (var d in Drills.All) { var rec = new Recording(); d.Fight().Run(T, 0, rec); int at = rec.TurningPoint(); Assert.InRange(at, 1, rec.Frames.Count - 2); Assert.True(rec.Frames[at].Strength0 > 0 && rec.Frames[at].Strength1 > 0, d.Id); }
    }

    [Fact] public void SharedPathsDoNotChangeAResult()
    {
        // The same walled fight, alone and then after a hundred others have filled the shared paths.
        var m = Matchup.Default(); m.Ground = Ground.Choke; var f = m.Build(); var before = f.Run(T, 7); Many(f); Assert.Equal(before, f.Run(T, 7)); Assert.Equal(before, Many(f).Results.First(r => r.Seed == 7));
    }

    static void SameMind(IEnumerable<Thinking> all, Frame f, string where)
    {
        foreach (var th in all) { int i = Array.FindIndex(f.Units, u => u.Id == th.Unit); if (i < 0 || f.Units[i].Package == null) continue; var u = f.Units[i]; Assert.True(u.Rule == th.Follow && (u.Rule < 0 || u.Part == th.FollowPart), $"{where} tick {f.Tick} {u.Kind}: did {u.Part} {u.Rule}, explained {th.FollowPart} {th.Follow}. {th.Doing}"); }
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
        foreach (var (name, f) in Drills.All.SelectMany(d => new[] { (d.Id, d.Fight()), (d.Id + "+", d.Fight(d.Answer)) }).Concat(Campaign.All.Where(s => s.Id != "three-fronts").Select(s => (s.Id, new LabFight(s)))).Concat(Every()))
        {
            var r = new LabRun(f.Snapshot(), T, 3);
            while (!r.Over && r.W.Tick < 1200) { var got = new List<Thinking>(); r.W.Watching = (u, near) => got.Add(r.W.Think(u, near, u.Package)); r.Step(); SameMind(got, Frame.Of(r.W), name); }
            // Explaining must not have changed how the fight went.
            var plain = new LabRun(f.Snapshot(), T, 3); while (plain.W.Tick < r.W.Tick) plain.Step(); Assert.Equal(r.W.Units.Select(u => u.Pos), plain.W.Units.Select(u => u.Pos));
        }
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
            for (; w.Winner < 0 && w.Tick < 5400;)
            {
                int k = w.Tick; foreach (int g in tags) { var us = Of(g); if (us.Length == 0) continue; var at = w.Get(us[0])!.Pos; if (k == 10 * g) w.Issue(new(0, OrderKind.Idle, us, SetsPackage: true, Package: kite)); if (k == 20 + g) w.Issue(new(0, OrderKind.Attack, us, at + new System.Numerics.Vector2(14, 0))); if (k == 260 + g) w.Issue(new(0, OrderKind.Idle, us, SetsPackage: true, Package: other)); if (k == 300) w.Issue(new(0, OrderKind.Move, us, at + new System.Numerics.Vector2(-3, 1))); if (k == 340) w.Issue(new(0, OrderKind.Idle, us, SetsPackage: true, Package: g == 1 ? null : kite)); if (k == 350) w.Issue(new(0, OrderKind.Attack, us, at + new System.Numerics.Vector2(20, 0))); }
                if (sc.Economy && k == 15) { var halls = w.Units.Where(u => u.Kind == UnitKind.Barracks).Select(u => u.Id).ToArray(); w.Issue(new(0, OrderKind.Idle, halls, SetsPackage: true, Package: other)); w.Issue(new(0, OrderKind.Idle, halls, Train: UnitKind.Rifle)); }
                w.Step();
            }
            var mine = kite.Clone(); var f = LabFight.AsPlayed(sc, w.Log.ToArray(), w.Tick, T, p => p.Name == kite.Name ? mine : p); Assert.True(f.FollowsPlayer); Assert.Contains(f.Packages, p => ReferenceEquals(p, mine)); Assert.True(f.Seats.Length > sc.Squads.Count, sc.Id); Assert.All(f.Seats.Skip(sc.Squads.Count), x => Assert.True(x.From > 1));
            var r = new LabRun(f.Snapshot(), T, 0); while (!r.Over && r.W.Tick < w.Tick) r.Step(); Assert.Equal((w.Winner, w.Tick), (r.W.Winner, r.W.Tick)); Assert.Equal(w.Units.Select(u => (u.Id, u.Pos, u.Hp)), r.W.Units.Select(u => (u.Id, u.Pos, u.Hp)));
            // Every unit knows which package it is running, and a package it switched to later can be changed by itself.
            var tried = f.Snapshot(); foreach (var rule in tried.Packages[Array.FindIndex(tried.Packages, p => p != null && p.Name == kite.Name)]!.Attack) rule.On = false; Assert.NotEqual(f.Fingerprint(), tried.Fingerprint()); log.WriteLine($"{sc.Id}: {w.Time:0.0}s, winner {w.Winner}, places {f.Seats.Length}, changed {tried.Run(T)}");
        }
    }

    [Fact] public void InTheLabEverySquadStaysOnItsOwnRoad()
    {
        foreach (var id in new[] { "two-fronts", "false-face", "three-fronts" })
        {
            var sc = Campaign.All.First(s => s.Id == id); var f = new LabFight(sc); for (int i = 0; i < sc.Squads.Count; i++) if (sc.Squads[i].Team == 0) f.Packages[i] = sc.Given[0]; var r = new LabRun(f.Snapshot(), T, 0);
            while (!r.Over && r.W.Time < 12) { r.Step(); foreach (var u in r.W.Units.Where(u => u.Team == 0 && u.Pos.X > 27 && u.Pos.X < 37)) Assert.True(MathF.Abs(u.Pos.Y - sc.Squads[r.SquadOf[u.Id]].Y) < 9, $"{id}: {u.Kind} of the squad at {sc.Squads[r.SquadOf[u.Id]].Y} is at {u.Pos}"); }
            Assert.All(r.W.Log.Where(c => c.Tick == 0), c => Assert.True(MathF.Abs(c.Cmd.Point.Y - r.W.GetAny(c.Cmd.Units[0])!.Start.Y) < 9)); Assert.Equal(sc.Squads.Count(s => s.Team == 0), r.W.Log.Count(c => c.Tick == 0));
            // One attack order to each squad and nothing more is what a player who lets go does. The lab must come out much the same.
            var w = sc.Build(T.Clone(), 1, 0, s => f.Packages[sc.Squads.IndexOf(s)]); foreach (var g in w.Units.Where(u => u.Team == 0).GroupBy(u => u.Tag).ToList()) { var foe = w.Units.Where(u => u.Team == 1 && MathF.Abs(u.Pos.Y - g.First().Pos.Y) < 9).MinBy(u => System.Numerics.Vector2.Distance(u.Pos, g.First().Pos))!; w.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), foe.Pos)); }
            while (w.Winner < 0) w.Step(); var lab = f.Run(T); log.WriteLine($"{id}: hands off {w.Winner} in {w.Time:0.0}s, in the lab {(lab.Won ? 0 : 1)} in {lab.Seconds:0.0}s"); Assert.Equal(w.Winner == 0, lab.Won); Assert.InRange(lab.Seconds, w.Time * .6f, w.Time * 1.6f);
        }
    }

    [Fact] public void ASweepFindsTheGoodRangeAndAdmitsLuck()
    {
        var d = Drills.All.First(x => x.Id == "step-back"); var p = d.Answer.Clone(); int at = p.Attack.FindIndex(r => r.Do == Act.BackAway); Assert.True(at >= 0); float now = p.Attack[at].Value;
        var s = new Sweep(d.Fight(p), T, [0], new(Part.Attack, at), Sweep.Range(1, 14, .25f, now), 40); s.Work.Wait(); Assert.Equal(s.Total, s.Done); int mine = Array.IndexOf(s.Values, now); Assert.Contains(mine, s.AsGood); Assert.DoesNotContain(0, s.AsGood); Assert.False(s.Beats(mine, mine)); Assert.Contains("as good as any", s.Verdict(now, v => v.ToString()));
        // The same runs as an ordinary test of that value.
        var b = new Batch(d.Fight(p), T, 40); b.Work.Wait(); Assert.Equal(b.PassRate, s.Pass(mine).Rate, 4);
        // A number that does nothing must not be given a winner.
        var idle = d.Fight(p); idle.Packages[0]!.Attack.Add(new(Act.Spread) { Value = 2, On = false }); var z = new Sweep(idle, T, [0], new(Part.Attack, idle.Packages[0]!.Attack.Count - 1), Sweep.Range(1, 3, .25f, 2), 20); z.Work.Wait(); Assert.Equal(z.Values.Length, z.AsGood.Length); Assert.DoesNotContain("best", z.Verdict(2, v => v.ToString()));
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
        var rng = new Random(1); for (int i = 0; i < 3000; i++) { var b = new byte[rng.Next(0, 60)]; rng.NextBytes(b); ShareText.Read("[M1:" + Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_') + "]"); }
    }

    /// <summary>Text shared today must still mean the same tomorrow, so new pieces may only be added at the end of these lists.</summary>
    [Fact] public void SharedTextKeepsItsMeaning()
    {
        Assert.Equal((28, 35, 20, 31, 12), ((int)Cond.NearWall, (int)Cond.MendingAbove, (int)Act.Continue, (int)Act.LowerField, (int)UnitKind.Jammer)); Assert.Equal((45, 37), ((int)Cond.NoSquadFighting, (int)Act.AimNearBase));
        var want = new Package { Name = "Old friend", Attack = { new Rule(Act.AimType, new Condition(Cond.EnemyWithin, 6.25f, UnitKind.Lobber)) { Type = UnitKind.Lobber }, new Rule(Act.AimNearest), new Rule(Act.BackAway, new Condition(Cond.Reloading), new Condition(Cond.EnemiesSeen, 3, UnitKind.Brawler, 7.5f)) { Value = 4.5f }, new Rule(Act.Shoot) }, Reflexes = { new Rule(Act.Sidestep, new Condition(Cond.HookComing)), new Rule(Act.Dodge, new Condition(Cond.ShellComing)) { On = false } } };
        var (p, problem) = ShareText.Read("Old friend [M1:Ck9sZCBmcmllbmQEAwkCAQcLAnECAAEACwMBwgICAQ4PASwC7gEHAQAAAhgBAR8BDwABFQGI3Q]"); Assert.True(p != null, problem); Assert.Equal(want.ToJson(), p!.ToJson());
    }
}
