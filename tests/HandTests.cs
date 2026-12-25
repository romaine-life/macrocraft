using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions; using P = Macrocraft.Sim.Packages; using K = Macrocraft.Sim.UnitKind;
/// <summary>
/// Each unit with an ability must have a moment where a person's judgement beats its package, and a package that is still worth having when the player is busy elsewhere.
/// The person is a short script: it looks four times a second, reacts a quarter of a second late and aims a little off.
/// </summary>
public class HandTests(ITestOutputHelper log)
{
    static readonly Tuning T = new();
    static Squad Us(K k, int n, float x, Package? p = null) => new(0, k, n, x, 16) { Package = p, PerRow = 5 };
    static Squad Foe(K k, int n, float x, Package? p = null) => new(1, k, n, x, 16) { Package = p, Attack = new(10, 16), PerRow = 5 };
    static Package Shoot() => new() { Name = "Shoot", Attack = [new(Act.AimNearest), new(Act.Shoot)], LeftAlone = [new(Act.AimNearest), new(Act.Shoot)] };
    delegate void Hand(World w, List<Unit> us, Random r, Dictionary<int, int> memo);

    static bool Play(Hand? hand, int seed, Squad[] squads)
    {
        var w = new Scenario { Id = "hand", Width = 50, Height = 32, TimeLimit = 90, Squads = squads.ToList() }.Build(T, (ulong)seed, .5f, q => q.Package); var r = new Random(seed * 7919); var memo = new Dictionary<int, int>();
        for (; w.Winner < 0; w.Step())
        {
            var us = w.Units.Where(u => u.Team == 0).ToList(); if (w.Tick % 8 != 0 || us.Count == 0) continue; memo[Coming] = (int)squads.Where(q => q.Team == 1 && q.At > w.Time).Sum(q => q.Count * T[q.Kind].Cost);
            // Both kinds of player send everybody at the enemy, and again when a squad has run out of things to do.
            foreach (var g in us.Where(u => u.Order.Kind == OrderKind.Idle && !u.Helpless).GroupBy(u => u.Kind)) if (Near(w, Mid(g)) is { } e) w.Issue(new(0, OrderKind.Attack, Ids(g), e.Pos));
            hand?.Invoke(w, us, r, memo);
        }
        return w.Winner == 0;
    }
    /// <summary>In a hand's memory: what the enemies still to come are worth. The brief says that somebody is.</summary>
    const int Coming = -1;
    static int[] Ids(IEnumerable<Unit> us) => us.Select(u => u.Id).ToArray();
    static Vector2 Mid(IEnumerable<Unit> us) => us.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / us.Count();
    static Unit? Near(World w, Vector2 p) => w.Units.Where(u => u.Team == 1).MinBy(u => Vector2.Distance(u.Pos, p));
    int Wins(string name, Hand? hand, params Squad[] squads) { int n = 0; Parallel.For(1, 25, i => { if (Play(hand, i, squads)) Interlocked.Increment(ref n); }); log.WriteLine($"{name}: {n} of 24"); return n; }

    /// <summary>A different target for each hook, down a clear line, led by eye.</summary>
    static void Hooks(World w, List<Unit> us, Random r, Dictionary<int, int> memo)
    {
        Unit? by = null, pick = null; float bs = float.MinValue; var foes = w.Units.Where(u => u.Team == 1 && u.HookedBy == 0).ToList();
        foreach (var h in us) if (h.Kind == K.Harpooner && h.AbilityLeft <= 0 && !h.Helpless) foreach (var f in foes)
        {
            var d = f.Pos - h.Pos; float len = d.Length(); if (f.Kind is K.Keg or K.Decoy or K.Shieldbearer || memo.GetValueOrDefault(f.Id) > w.Tick || len > h.S.Reach - .4f || len < 2) continue; var dir = d / len;
            if (foes.Any(o => o != f && Vector2.Dot(o.Pos - h.Pos, dir) is var al && al > 0 && al < len && MathF.Abs((o.Pos - h.Pos).X * dir.Y - (o.Pos - h.Pos).Y * dir.X) < o.S.Radius + T.HookWidth + .1f)) continue;
            float v = f.S.Cost / f.S.Hp * 10 - f.Vel.Length() * .5f - len * .1f; if (v > bs) { bs = v; by = h; pick = f; }
        }
        if (pick == null) return; float fly = by!.S.Prepare + Vector2.Distance(by.Pos, pick.Pos) / T.HookSpeed; const float late = .25f;
        var at = pick.Pos - pick.Vel * late + pick.Vel * (late + fly) * (.8f + .4f * r.NextSingle()) + new Vector2(r.NextSingle() - .5f, r.NextSingle() - .5f) * .5f;
        w.Issue(new(0, OrderKind.Ability, Ids(us.Where(u => u.Kind == K.Harpooner)), at)); memo[pick.Id] = w.Tick + 45;
    }
    [Fact] public void HooksThrownByHandBeatThePackage()
    {
        Squad foe = Foe(K.Lobber, 4, 38, P.Gunner()); int none = Wins("no hooks", null, Us(K.Harpooner, 4, 12, Shoot()), foe), rule = Wins("Hook and haul", null, Us(K.Harpooner, 4, 12, P.HookAndHaul()), foe), hand = Wins("by hand", Hooks, Us(K.Harpooner, 4, 12, Shoot()), foe);
        Assert.InRange(none, 0, 6); Assert.InRange(rule, none + 6, 24); Assert.InRange(hand, rule + 5, 24);
    }
    [Fact] public void APackageHooksDecoysAndAPersonDoesNot()
    {
        Squad[] foe = [Foe(K.Decoy, 2, 34, P.Bait()), Foe(K.Lobber, 3, 38, P.Gunner())]; int rule = Wins("Hook and haul", null, [Us(K.Harpooner, 4, 12, P.HookAndHaul()), .. foe]), hand = Wins("by hand", Hooks, [Us(K.Harpooner, 4, 12, Shoot()), .. foe]);
        Assert.InRange(rule, 0, 8); Assert.InRange(hand, 18, 24);
    }

    [Fact] public void JammedUnitsCannotStepAsideSoAJammerOpensThemUpForHooks()
    {
        // The same money: a fourth harpooner, or a jammer.
        Squad foe = Foe(K.Rifle, 7, 38, P.LooseOrder()); int hooks = Wins("four harpooners", null, Us(K.Harpooner, 4, 12, P.HookAndHaul()), foe), both = Wins("three and a jammer", null, Us(K.Harpooner, 3, 12, P.HookAndHaul()), Us(K.Jammer, 1, 11, P.Blackout()), foe), hand = Wins("three and a jammer, hooks by hand", Hooks, Us(K.Harpooner, 3, 12, Shoot()), Us(K.Jammer, 1, 11, P.Blackout()), foe);
        Assert.InRange(hooks, 0, 2); Assert.InRange(both, 11, 24); Assert.InRange(hand, 19, 24);
    }

    /// <summary>One click on the jammer once half the squad has lost its package.</summary>
    static void KillTheJammer(World w, List<Unit> us, Random r, Dictionary<int, int> memo)
    {
        memo[0] = us.Count(u => u.Jammed) * 2 >= us.Count ? memo.GetValueOrDefault(0) + 1 : 0; if (memo[0] < 2 || memo.GetValueOrDefault(1) > w.Tick || w.Units.FirstOrDefault(u => u.Team == 1 && u.Kind == K.Jammer) is not { } j) return;
        w.Issue(new(0, OrderKind.AttackUnit, Ids(us), j.Pos, j.Id)); memo[1] = w.Tick + 48;
    }
    [Theory, InlineData(K.Brawler, 6), InlineData(K.Shieldbearer, 3)] public void AJammerTakesTheWheelAndOneClickTakesItBack(K with, int count)
    {
        Squad[] fight = [Us(K.Rifle, 10, 14, P.Kite()), Foe(with, count, 40, P.Chaser()), Foe(K.Jammer, 1, 42, P.Smother())];
        int alone = Wins("without the jammer", null, fight[0], fight[1]), off = Wins("hands off", null, fight), click = Wins("one click on the jammer", KillTheJammer, fight);
        Assert.InRange(alone, 20, 24); Assert.InRange(off, 0, 12); Assert.InRange(click, 19, 24);
    }

    /// <summary>The beam goes onto whoever will fall soonest, judged by who is being hit by how many. Before the lines meet, onto the friend in front.</summary>
    static void Mend(World w, List<Unit> us, Random r, Dictionary<int, int> memo)
    {
        var medics = us.Where(u => u.Kind == K.Medic).ToList(); var friends = us.Where(u => u.Kind != K.Medic).ToList(); var foes = w.Units.Where(u => u.Team == 1).ToList(); if (medics.Count == 0 || friends.Count == 0 || foes.Count == 0) return;
        float Left(Unit f) { float hit = 0; foreach (var e in foes) if (e.Target == f.Id && Vector2.Distance(e.Pos, f.Pos) < e.S.Range + 2.5f) hit += e.S.Damage / MathF.Max(.3f, e.S.Cooldown); return hit > 0 ? f.Hp / hit : 60 + foes.Min(e => Vector2.Distance(e.Pos, f.Pos)) + f.HpShare * 20; }
        var best = friends.MinBy(Left)!; var now = friends.Find(f => f.Id == memo.GetValueOrDefault(0)); if (now != null && (w.Tick - memo[1] < 45 || Left(best) > Left(now) * .55f)) return;
        w.Issue(new(0, OrderKind.Ability, Ids(medics), best.Pos, best.Id)); memo[0] = best.Id; memo[1] = w.Tick;
    }
    [Fact] public void SeeingWhoIsAboutToFallBeatsTheMedicPackage()
    {
        Package idle = new() { Name = "Idle", Attack = [new(Act.BackToSquad)], LeftAlone = [new(Act.BackToSquad)] };
        Squad[] line = [Us(K.Shieldbearer, 4, 14, P.Chaser()), Foe(K.Brawler, 10, 38, P.Chaser())]; int none = Wins("shield line, medics doing nothing", null, [Us(K.Medic, 2, 10, idle), .. line]), rule = Wins("shield line, Patch up", null, [Us(K.Medic, 2, 10, P.PatchUp()), .. line]);
        Assert.InRange(rule, none + 6, 24);
        Squad[] brawl = [Us(K.Brawler, 6, 14, P.Encircle()), Foe(K.Brawler, 8, 38, P.Encircle())]; rule = Wins("brawl, Patch up", null, [Us(K.Medic, 2, 10, P.PatchUp()), .. brawl]); int hand = Wins("brawl, by hand", Mend, [Us(K.Medic, 2, 10, P.PatchUp()), .. brawl]);
        Assert.InRange(hand, rule + 5, 24);
    }

    /// <summary>One press of the ability key every 0.8 seconds, for as long as three or more enemies are close. The rest of the kegs wait.</summary>
    static void OneAtATime(World w, List<Unit> us, Random r, Dictionary<int, int> memo)
    {
        var kegs = us.Where(u => u.Kind == K.Keg).ToList(); if (kegs.Count == 0) return; if (memo.TryAdd(0, 1)) w.Issue(new(0, OrderKind.Hold, Ids(kegs)));
        var rifles = us.Where(u => u.Kind != K.Keg).ToList(); var home = rifles.Count > 0 ? Mid(rifles) : Mid(kegs); var close = w.Units.Where(e => e.Team == 1 && Vector2.Distance(e.Pos, home) < 9).ToList(); if (close.Count < 3 || w.Tick - memo.GetValueOrDefault(1, -999) < 24) return;
        var on = close.MinBy(e => Vector2.Distance(e.Pos, Mid(close)))!; w.Issue(new(0, OrderKind.Ability, Ids(kegs), on.Pos, on.Id)); memo[1] = w.Tick;
    }
    [Fact] public void SavingKegsForLaterWavesBeatsSpendingThemAll()
    {
        Squad brawlers = Foe(K.Brawler, 6, 38, P.Chaser()); int none = Wins("one crowd, no package", null, Us(K.Keg, 10, 10), brawlers), rule = Wins("one crowd, Roll in", null, Us(K.Keg, 10, 10, P.RollIn()), brawlers); Assert.InRange(rule, none + 8, 24);
        Squad[] waves = [Us(K.Keg, 9, 8, P.RollIn()), Us(K.Rifle, 6, 13, P.Kite()), .. Enumerable.Range(0, 3).Select(i => Foe(K.Runner, 8, 44, P.Chaser()) with { At = i * 12 })];
        rule = Wins("three waves, Roll in", null, waves); int hand = Wins("three waves, one keg at a time", OneAtATime, waves); Assert.InRange(rule, 0, 8); Assert.InRange(hand, 16, 24);
    }

    // ---- a captain of your own

    static Squad Band(Package? p) => Us(K.Brawler, 9, 12, p) with { Captain = Flag.Own };
    /// <summary>F once two in five of the squad are nearly in reach of somebody a charge can hurt, seen twice in a row, and not before most of what the enemy still has is here.</summary>
    static void Blow(World w, List<Unit> us, Random r, Dictionary<int, int> memo)
    {
        static float Worth(IEnumerable<Unit> l) => l.Where(e => e.S.Damage > 0).Sum(e => e.S.Cost * e.HpShare);
        var at = Mid(us); var seen = w.SeenBy(0); bool now = us.Exists(w.HornReady) && us.Count(u => seen.Any(e => e.S.FrontBlock <= 0 && World.Gap(u, e) < 3)) * 5 >= us.Count * 2 && Worth(seen.Where(e => Vector2.Distance(e.Pos, at) < 8)) >= .6f * (Worth(w.Units.Where(u => u.Team == 1)) + memo[Coming]);
        memo[0] = now ? memo.GetValueOrDefault(0) + 1 : 0; if (memo[0] == 2) w.Issue(new(0, OrderKind.Ability, Ids(us), at));
    }
    [Fact] public void TheHornIsABetTheHandWinsMoreOften()
    {
        Squad[] twice = [Foe(K.Runner, 6, 36, P.Chaser()), Foe(K.Rifle, 9, 44, P.Behind()) with { At = 4 }], once = [Foe(K.Rifle, 9, 36, P.Behind())];
        int none = Wins("two crowds, never blown", null, [Band(null), .. twice]), rule = Wins("two crowds, Sound the charge", null, [Band(P.SoundTheCharge()), .. twice]), hand = Wins("two crowds, by hand", Blow, [Band(null), .. twice]);
        Assert.InRange(none, 0, 4); Assert.InRange(rule, 0, 10); Assert.InRange(hand, 19, 24);
        none = Wins("one crowd, never blown", null, [Band(P.Encircle()), .. once]); rule = Wins("one crowd, Sound the charge", null, [Band(P.SoundTheCharge()), .. once]); Assert.InRange(rule, none + 10, 24);
    }
    /// <summary>What the enemy can do about it: keep backing off as one line, or put shields in front.</summary>
    [Fact] public void AChargeIntoRiflesThatKeepBackingOffOrIntoShieldsIsWasted()
    {
        Squad[] kiting = [Foe(K.Rifle, 13, 38, P.Kite())], behind = [Foe(K.Shieldbearer, 2, 32, P.Chaser()), Foe(K.Rifle, 9, 36, P.Behind())];
        foreach (var (name, foes) in new[] { ("rifles that back off", kiting), ("rifles behind two shields", behind) }) { Assert.InRange(Wins(name + ", Sound the charge", null, [Band(P.SoundTheCharge()), .. foes]), 0, 5); foreach (var p in new[] { P.Encircle(), null }) Assert.InRange(Wins(name + $", {p?.Name ?? "no package"}, by hand", Blow, [Band(p), .. foes]), 0, 5); }
    }
}
