using System.Numerics; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

/// <summary>Rule pieces about places, friends, shared targets, habits and squads, and rules that are kept up for a while.</summary>
public class MoreRuleTests(ITestOutputHelper log)
{
    static readonly Package Statue = new() { Name = "Statue", Reflexes = { new(Act.HoldStill) } };
    static World Field(float w = 60, float h = 40) => new(new Map(w, h, []), new Tuning()) { TimeLimit = 9999 };
    static Unit Us(World w, float x, float y, UnitKind k = UnitKind.Rifle, Package? p = null) => w.Spawn(k, 0, new(x, y), p);
    static Unit Foe(World w, float x, float y, UnitKind k = UnitKind.Rifle, Package? p = null) => w.Spawn(k, 1, new(x, y), p ?? Statue, MathF.PI);
    static void Run(World w, float seconds) { for (int i = 0; i < seconds * World.Rate; i++) w.Step(); }
    static Rule R(Act a, float v = 0, params Condition[] c) => new(a, c) { Value = v };
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Package Do(params Rule[] r) => new() { Attack = r.ToList(), LeftAlone = r.Select(x => x.Clone()).ToList() };
    static void Send(World w, Unit u, OrderKind k, Vector2 at, int target = 0) => w.Issue(new(u.Team, k, [u.Id], at, target));
    static bool Fits(World w, Unit u, Cond k, float v = 0, UnitKind? t = null, float within = 0)
    {
        u.Package = new() { Reflexes = { R(Act.HoldStill, 0, new Condition(k, v, t, within)) } }; u.Phase = Phase.Ready; w.Step(); return u.RulePart == Part.Reflexes && u.RuleIndex == 0;
    }
    static float From(Unit u, float x, float y) => Vector2.Distance(u.Pos, new(x, y));

    // ---------------------------------------------------------------- places

    [Fact] public void AnEnemyNearWhereItWasSent()
    {
        var w = Field(); var u = Us(w, 5, 20); var f = Foe(w, 30, 20); w.NoFog = true;
        Assert.False(Fits(w, u, Cond.EnemyNearSpot, 8)); // never sent anywhere: the spot is where it started
        Send(w, u, OrderKind.Move, new(25, 20)); Assert.True(Fits(w, u, Cond.EnemyNearSpot, 8)); Assert.False(Fits(w, u, Cond.EnemyNearSpot, 4)); Assert.True(Fits(w, u, Cond.EnemyNearSpot, 8, UnitKind.Rifle)); Assert.False(Fits(w, u, Cond.EnemyNearSpot, 8, UnitKind.Lobber));
        // Told to stop, it has been sent to where it stands.
        Send(w, u, OrderKind.Idle, default); Assert.False(Fits(w, u, Cond.EnemyNearSpot, 8));
        // Told to attack somebody, the spot is where that enemy stood.
        Send(w, u, OrderKind.AttackUnit, default, f.Id); Assert.True(Fits(w, u, Cond.EnemyNearSpot, 1));
    }

    [Fact] public void AWholeSquadSharesOneSpotButEachHasItsOwnPlace()
    {
        var w = Field(); var us = Enumerable.Range(0, 9).Select(i => Us(w, 5 + i % 3, 20 + i / 3)).ToList(); w.Issue(new(0, OrderKind.Move, us.Select(u => u.Id).ToArray(), new(20, 20))); w.Step();
        Assert.All(us, u => Assert.Equal(new Vector2(20, 20), u.Spot)); Assert.Equal(9, us.Select(u => u.Place).Distinct().Count()); Run(w, 9); Assert.All(us, u => Assert.True(Vector2.Distance(u.Pos, u.Place) < .5f));
    }

    /// <summary>A unit that is still on its way has not strayed, however far it has to go. Somebody can lead it off that way, though, and then the leash counts from the nearest it has got.</summary>
    [Fact] public void OnItsWayItCountsFromTheNearestItHasGot()
    {
        var w = Field(); var u = Us(w, 10, 20); Send(w, u, OrderKind.Attack, new(20, 20)); w.Step(); Assert.False(Fits(w, u, Cond.FarFromSpot, 6)); Assert.InRange(u.SpotNearest, 9, 10);
        u.Pos = new(5, 20); Assert.False(Fits(w, u, Cond.FarFromSpot, 6)); u.Pos = new(3, 20); Assert.True(Fits(w, u, Cond.FarFromSpot, 6)); Assert.False(Fits(w, u, Cond.FarFromSpot, 8));
    }

    [Fact] public void StrayingOnlyCountsOnceItHasBeenThere()
    {
        var w = Field(); var u = Us(w, 5, 20); Send(w, u, OrderKind.Attack, new(20, 20)); w.Step(); Assert.False(Fits(w, u, Cond.FarFromSpot, 6));
        u.Package = null; Run(w, 6); Assert.True(From(u, 20, 20) < 1); Assert.False(Fits(w, u, Cond.FarFromSpot, 6)); u.Package = null; u.Pos = new(28, 20); Assert.True(Fits(w, u, Cond.FarFromSpot, 6)); Assert.False(Fits(w, u, Cond.FarFromSpot, 9));
    }

    [Fact] public void ALeash()
    {
        // The runner never fights back and keeps running. Without the leash the brawler follows it across the map.
        float Chases(bool leash)
        {
            var w = Field(90); w.NoFog = true; var p = leash ? Do(R(Act.BackToSpot, 0, C(Cond.FarFromSpot, 8)), R(Act.Shoot)) : Do(R(Act.Shoot)); p.Attack[0].For = leash ? 3 : 0; var u = Us(w, 20, 20, UnitKind.Brawler, p); var f = w.Spawn(UnitKind.Runner, 1, new(23, 20));
            Send(w, u, OrderKind.Attack, new(20.5f, 20)); float far = 0; for (int i = 0; i < 400; i++) { if (i % 10 == 0) Send(w, f, OrderKind.Move, new(MathF.Min(85, u.Pos.X + 4), 20)); w.Step(); far = MathF.Max(far, From(u, 20, 20)); } return far;
        }
        Assert.True(Chases(false) > 25); Assert.InRange(Chases(true), 7, 12);
    }

    [Fact] public void BackToWhereItWasSent()
    {
        var w = Field(); var u = Us(w, 5, 20, p: Do(R(Act.BackToSpot))); Foe(w, 30, 32); w.NoFog = true; Send(w, u, OrderKind.Move, new(15, 20)); Run(w, 5); Assert.Equal(OrderKind.Idle, u.Order.Kind);
        u.Pos = new(22, 20); Assert.True(From(u, 30, 32) > 14); Run(w, 4); Assert.True(From(u, 15, 20) < .8f); Assert.Equal(-1, u.RuleIndex); // it goes back with nobody in sight, and once there the rule has nothing to do
    }

    [Fact] public void TheBase()
    {
        var w = Field(); w.NoFog = true; var u = Us(w, 50, 20); var f = Foe(w, 12, 20); Assert.False(Fits(w, u, Cond.EnemyNearBase, 20)); // no base here
        w.Spawn(UnitKind.Depot, 0, new(5, 20)); float gap = 7 - w.T[UnitKind.Depot].Radius - f.S.Radius; Assert.True(Fits(w, u, Cond.EnemyNearBase, gap + .1f)); Assert.False(Fits(w, u, Cond.EnemyNearBase, gap - .1f)); Assert.False(Fits(w, u, Cond.EnemyNearBase, 20, UnitKind.Lobber));
    }

    [Fact] public void GuardsComeHomeFromFarAway()
    {
        // Nobody is in sight of the guard itself, so an ordinary rule would not even be read.
        var w = Field(); w.Spawn(UnitKind.Depot, 0, new(5, 20)); Us(w, 8, 24, UnitKind.Rifle, Statue); var p = Do(R(Act.AimNearBase, 0, C(Cond.EnemyNearBase, 10)), R(Act.Shoot, 0, C(Cond.EnemyNearBase, 10))); var u = Us(w, 40, 20, UnitKind.Rifle, p); Run(w, 1); Assert.Equal(40, u.Pos.X, .1f);
        var f = Foe(w, 12, 20); f.Hp = 30; Run(w, 1); Assert.True(u.Pos.X < 39); Assert.Equal(1, u.RuleIndex); Run(w, 15); Assert.False(f.Alive); Assert.Equal(-1, u.RuleIndex);
    }

    // ---------------------------------------------------------------- friends and shared targets

    [Fact] public void FriendsByKind()
    {
        var w = Field(); var u = Us(w, 10, 20); var l = Us(w, 14, 20, UnitKind.Lobber); Us(w, 10, 22); float gap = World.Gap(u, l);
        Assert.True(Fits(w, u, Cond.FriendWithin, gap + .1f, UnitKind.Lobber)); Assert.False(Fits(w, u, Cond.FriendWithin, gap - .1f, UnitKind.Lobber)); Assert.True(Fits(w, u, Cond.FriendWithin, gap - .1f)); Assert.False(Fits(w, u, Cond.FriendWithin, 14, UnitKind.Medic));
        Assert.True(Fits(w, u, Cond.AlliesNear, 2, null, 9)); Assert.False(Fits(w, u, Cond.AlliesNear, 2, UnitKind.Lobber, 9)); Assert.True(Fits(w, u, Cond.FewerAlliesThan, 2, UnitKind.Lobber, 9)); Assert.False(Fits(w, l, Cond.FriendWithin, 14, UnitKind.Lobber)); // it is not its own friend
    }

    [Fact] public void AFriendUnderAttack()
    {
        var w = Field(); var u = Us(w, 10, 20); var l = Us(w, 14, 20, UnitKind.Lobber); l.Hp = 9999; Send(w, u, OrderKind.Hold, default); Send(w, l, OrderKind.Hold, default); Assert.False(Fits(w, u, Cond.FriendAttacked, 8, UnitKind.Lobber)); var b = w.Spawn(UnitKind.Brawler, 1, new(16, 20)); Run(w, 1.5f);
        Assert.True(Fits(w, u, Cond.FriendAttacked, 8, UnitKind.Lobber)); Assert.True(Fits(w, u, Cond.FriendAttacked, 8)); Assert.False(Fits(w, u, Cond.FriendAttacked, 8, UnitKind.Medic)); Assert.False(Fits(w, u, Cond.FriendAttacked, 2, UnitKind.Lobber));
        b.Hp = 0; Run(w, 1); Assert.True(Fits(w, u, Cond.FriendAttacked, 8, UnitKind.Lobber)); Run(w, 2); Assert.False(Fits(w, u, Cond.FriendAttacked, 8, UnitKind.Lobber));
    }

    [Fact] public void GoesToHelpAFriendOutOfItsOwnSight()
    {
        // The attacker is too far off for the rifle to see, but its side sees them. Somebody who only stands near the lobber is no reason to go.
        var w = Field(); var l = Us(w, 28, 20, UnitKind.Lobber, Statue); l.Hp = 9999; var u = Us(w, 41, 20, p: Packages.Bodyguard()); var f = Foe(w, 26, 20, UnitKind.Brawler); Assert.True(World.Gap(u, f) > u.S.Sight + 2); Run(w, 2); Assert.Equal(41, u.Pos.X, .1f);
        f.Package = Packages.Chaser(); Send(w, f, OrderKind.Attack, l.Pos); Run(w, 2); Assert.True(u.Pos.X < 39, $"still at {u.Pos.X}"); Assert.Equal(f.Id, u.Target); Assert.Equal(0, u.AimIndex);
    }

    [Fact] public void AimsAtWhoeverAttacksTheLobbers()
    {
        var w = Field(); var l = Us(w, 14, 24, UnitKind.Lobber, Statue); l.Hp = 9999; var u = Us(w, 10, 20, p: Do(R(Act.AimAttackers) is var r ? new Rule(r.Do) { Type = UnitKind.Lobber } : r, R(Act.AimNearest), R(Act.HoldStill)));
        var near = Foe(w, 13, 18); w.Step(); w.Step(); Assert.Equal(near.Id, u.Target); Assert.Equal(1, u.AimIndex); // nobody is hurting the lobber yet
        var b = w.Spawn(UnitKind.Brawler, 1, new(15, 25)); Run(w, 1); Assert.Equal(b.Id, u.Target); Assert.Equal(0, u.AimIndex);
    }

    [Fact] public void ARuleTakesCanvasForAGunThatIsShooting()
    {
        // Canvas never fires, but it stands there like a gun at work. Asking who attacks my friends must not give it away, or eyes would be no better than rules.
        var w = Field(); var l = Us(w, 14, 24, UnitKind.Lobber, Statue); l.Hp = 9999; var u = Us(w, 14, 20, p: Do(new Rule(Act.AimAttackers) { Type = UnitKind.Lobber }, R(Act.AimNearest), R(Act.HoldStill)));
        var near = Foe(w, 14, 17); var far = w.Spawn(UnitKind.Decoy, 1, new(26, 24)); Run(w, 1); Assert.Equal(near.Id, u.Target); Assert.Equal(1, u.AimIndex);
        var canvas = w.Spawn(UnitKind.Decoy, 1, new(22, 24)); Run(w, 1); Assert.Equal(canvas.Id, u.Target); Assert.Equal(0, u.AimIndex);
    }

    [Fact] public void NoMoreThanFourOnOne()
    {
        var w = Field(); var us = Enumerable.Range(0, 12).Select(i => Us(w, 10 + i % 2, 14 + i, p: Do(R(Act.AimShared, 4), R(Act.HoldStill)))).ToList(); foreach (var u in us) Send(w, u, OrderKind.Attack, new(30, 20)); for (int i = 0; i < 3; i++) Foe(w, 15, 17 + i * 3); Run(w, 1);
        Assert.Equal([4, 4, 4], us.GroupBy(u => u.Target).Select(g => g.Count()).Order());
    }

    [Fact] public void AimsAtWhoeverIsClosestToWhereItWasSent()
    {
        var w = Field(); w.NoFog = true; var u = Us(w, 10, 20, p: Do(R(Act.AimNearSpot), R(Act.HoldStill))); var near = Foe(w, 14, 20); var there = Foe(w, 30, 23); w.Step(); w.Step(); Assert.Equal(near.Id, u.Target); // before any order, the spot is where it started
        Send(w, u, OrderKind.Attack, new(30, 20)); w.Step(); w.Step(); Assert.Equal(there.Id, u.Target); Assert.Equal(0, u.AimIndex);
    }

    [Fact] public void AimingInABigFightMakesNoGarbage()
    {
        // With 75 on each side an aim rule may look at every pair of units. One small object for each pair would be tens of megabytes a step.
        foreach (var aim in Enum.GetValues<Act>().Where(a => new Rule(a).IsAim))
        {
            var w = Field(80, 50); var ids = new[] { new List<int>(), new List<int>() }; var p = new Package { Attack = { new(aim) { Value = 4 }, new(Act.AimNearest), new(Act.Shoot) } };
            for (int t = 0; t < 2; t++) for (int i = 0; i < 75; i++) ids[t].Add(w.Spawn(i % 5 == 0 ? UnitKind.Lobber : UnitKind.Rifle, t, new(t == 0 ? 33 - i / 12 * 1.2f : 47 + i / 12 * 1.2f, 18 + i % 12 * 1.2f), p).Id);
            for (int t = 0; t < 2; t++) w.Issue(new(t, OrderKind.Attack, ids[t].ToArray(), new(40, 25)));
            long most = 0; for (int i = 0; i < 90; i++) { long before = GC.GetAllocatedBytesForCurrentThread(); w.Step(); most = Math.Max(most, GC.GetAllocatedBytesForCurrentThread() - before); }
            log.WriteLine($"{aim}: at most {most / 1024} KB in a step"); Assert.True(most < 2_000_000, $"{aim} makes {most / 1024} KB of garbage in one step");
        }
    }

    // ---------------------------------------------------------------- shooting on the way

    [Fact] public void FiresOnTheWay()
    {
        (float X, float Dealt) Walk(Package? p) { var w = Field(); var u = Us(w, 5, 20, p: p); var f = Foe(w, 14, 23); f.Hp = 9999; Send(w, u, OrderKind.Move, new(40, 20)); Run(w, 5); return (u.Pos.X, w.DamageBy[0]); }
        var plain = Walk(null); var fire = Walk(new() { Reflexes = { R(Act.ShootInRange, 0, C(Cond.WeaponReady)) } }); var bare = Walk(new() { Reflexes = { R(Act.ShootInRange) } });
        Assert.Equal(0, plain.Dealt); Assert.True(fire.Dealt >= 30); Assert.InRange(fire.X, plain.X * .7f, plain.X * .97f);
        Assert.Equal(fire, bare); // it never waits for the weapon, so forgetting the condition does no harm
    }

    [Fact] public void ShootingInRangeNeverWalksUpToAnybody()
    {
        var w = Field(); var u = Us(w, 5, 20, p: Do(R(Act.ShootInRange), R(Act.HoldStill))); var f = Foe(w, 13, 20); Send(w, u, OrderKind.Attack, new(40, 20)); Run(w, 2); Assert.Equal(5, u.Pos.X, .1f); Assert.Equal(1, u.RuleIndex);
        f.Pos = new(9.5f, 20); Run(w, 2); Assert.True(f.Hp < f.S.Hp); Assert.Equal(5, u.Pos.X, .1f);
    }

    // ---------------------------------------------------------------- keeping at it

    static (World W, Unit U, Unit F) Retreat(float keep)
    {
        var w = Field(); var rule = R(Act.BackAway, 9, C(Cond.EnemyWithin, 2)); rule.For = keep; var u = Us(w, 25, 20, p: Do(rule, R(Act.Shoot))); u.Hp = 9999; var f = Foe(w, 27, 20, UnitKind.Brawler); f.Hp = 9999; Send(w, u, OrderKind.Attack, new(50, 20)); w.Step(); return (w, u, f);
    }

    [Fact] public void AUnitThatLeavesStaysAway()
    {
        var (w, u, f) = Retreat(0); Run(w, 2); Assert.True(World.Gap(u, f) < 5.2f); // without it, it turns round as soon as it is clear
        (w, u, f) = Retreat(3); float far = 0; for (int i = 0; i < 2.8f * World.Rate; i++) { w.Step(); Assert.Equal(0, u.RuleIndex); Assert.NotNull(u.Keep.Rule); far = MathF.Max(far, World.Gap(u, f)); } Assert.True(far > 7.5f); Run(w, .4f); Assert.Null(u.Keep.Rule); Run(w, 1.5f); Assert.Equal(1, u.RuleIndex); Assert.True(World.Gap(u, f) < 6);
    }

    [Fact] public void KeepsItsTimeEvenOutOfSight()
    {
        var (w, u, f) = Retreat(6); Run(w, 1); f.Pos = new(55, 35); Run(w, 1); Assert.Null(w.SeenBy(0).FirstOrDefault()); Assert.NotNull(u.Keep.Rule); Assert.Equal(0, u.RuleIndex); float x = u.Pos.X; Run(w, 1); Assert.Equal(x, u.Pos.X, .01f); // it waits there instead of walking back
        Run(w, 4); Assert.Null(u.Keep.Rule); Assert.True(u.Pos.X > x);
    }

    [Fact] public void WhatBreaksIt()
    {
        var (w, u, _) = Retreat(8); Assert.NotNull(u.Keep.Rule); Send(w, u, OrderKind.Move, new(10, 30)); w.Step(); Assert.Null(u.Keep.Rule); // a new order
        (w, u, _) = Retreat(8); w.Issue(new(0, OrderKind.Idle, [u.Id], SetsPackage: true, Package: Packages.Press())); w.Step(); Assert.Null(u.Keep.Rule); // a new package
        (w, u, _) = Retreat(8); w.Issue(new(0, OrderKind.Attack, [u.Id], new(5, 5), Queue: true)); w.Step(); Assert.NotNull(u.Keep.Rule); // an order for later does not
        (w, u, _) = Retreat(8); var j = w.Spawn(UnitKind.Jammer, 1, u.Pos + new Vector2(0, 2)); w.Issue(new(1, OrderKind.Ability, [j.Id])); Run(w, 1.5f); if (u.Jammed) Assert.Null(u.Keep.Rule); // a jammer
    }

    [Fact] public void AnAbilityOrderBreaksItToo()
    {
        // The medic is keeping away from a brawler when its player points it at a hurt friend.
        (World, Unit) Leaving(UnitKind k) { var back = R(Act.BackAway, 9, C(Cond.EnemyWithin, 2)); back.For = 8; var w = Field(); var u = Us(w, 25, 20, k, new() { Attack = { back } }); u.Hp = 9999; Foe(w, 27, 20, UnitKind.Brawler); Send(w, u, OrderKind.Attack, new(50, 20)); w.Step(); Assert.NotNull(u.Keep.Rule); return (w, u); }
        var (w, m) = Leaving(UnitKind.Medic); var hurt = Us(w, 25, 32, UnitKind.Rifle, Statue); hurt.Hp = 20; float gap = World.Gap(m, hurt); w.Issue(new(0, OrderKind.Ability, [m.Id], default, hurt.Id)); w.Step(); Assert.Null(m.Keep.Rule);
        Run(w, 2); Assert.Equal(hurt.Id, m.MendId); Assert.True(World.Gap(m, hurt) < gap - 2);
        // A jammer told to raise its field stands where it is.
        (w, var j) = Leaving(UnitKind.Jammer); w.Issue(new(0, OrderKind.Ability, [j.Id])); w.Step(); Assert.Null(j.Keep.Rule); var at = j.Pos; Run(w, 1); Assert.True(j.FieldWanted); Assert.True(Vector2.Distance(at, j.Pos) < .3f);
    }

    [Fact] public void AChargeIsACommitmentToOneTarget()
    {
        var w = Field(); var charge = R(Act.Shoot, 0, C(Cond.TargetWithin, 5)); charge.For = 6; var u = Us(w, 20, 20, UnitKind.Brawler, Do(R(Act.AimNearest), charge, R(Act.HoldStill))); u.Hp = 9999; var a = Foe(w, 24, 20); a.Hp = 9999; Send(w, u, OrderKind.Attack, new(50, 20)); w.Step(); Assert.Equal(a.Id, u.Target); Assert.NotNull(u.Keep.Rule);
        var b = Foe(w, 22, 21.5f); a.Pos = new(29, 20); Run(w, 1); Assert.Equal(a.Id, u.Target); Assert.Equal(1, u.RuleIndex); // someone nearer turned up and the target got away, and it still goes for the first
        a.Hp = 0; w.Step(); w.Step(); Assert.Equal(b.Id, u.Target); // it is over when the target dies
    }

    [Fact] public void AReflexInterruptsOnlyForAMoment()
    {
        var w = Field(); var back = R(Act.BackAway, 9, C(Cond.EnemyWithin, 2)); back.For = 4; var p = Do(back, R(Act.Shoot)); p.Reflexes.Add(R(Act.HoldStill, 0, C(Cond.HealthBelow, 50))); var u = Us(w, 25, 20, p: p); var f = Foe(w, 27, 20, UnitKind.Brawler); Send(w, u, OrderKind.Attack, new(50, 20)); Run(w, .5f); Assert.Equal((Part.Attack, 0), (u.RulePart, u.RuleIndex));
        float left = u.Keep.Left; u.Hp = u.S.Hp * .3f; Run(w, .5f); Assert.Equal((Part.Reflexes, 0), (u.RulePart, u.RuleIndex)); Assert.Equal(left - .5f, u.Keep.Left, .05f); u.Hp = u.S.Hp; w.Step(); w.Step(); Assert.Equal((Part.Attack, 0), (u.RulePart, u.RuleIndex));
    }

    [Fact] public void AReflexThatIsKeptUpGivesTheRuleBelowItBack()
    {
        // Backing away for six seconds, and half a second of standing still in the middle of it.
        var w = Field(); var back = R(Act.BackAway, 9, C(Cond.EnemyWithin, 2)); back.For = 6; var freeze = R(Act.HoldStill, 0, C(Cond.HealthBelow, 50)); freeze.For = .5f; var p = Do(back, R(Act.Shoot)); p.Reflexes.Add(freeze);
        var u = Us(w, 25, 20, p: p); var f = Foe(w, 27, 20, UnitKind.Brawler); f.Hp = 9999; Send(w, u, OrderKind.Attack, new(50, 20)); Run(w, .3f); float left = u.Keep.Left; u.Hp = u.S.Hp * .3f; w.Step(); u.Hp = u.S.Hp; Assert.Equal((Part.Reflexes, 0), (u.RulePart, u.RuleIndex));
        Run(w, .4f); Assert.Equal((Part.Reflexes, 0), (u.RulePart, u.RuleIndex)); Assert.Equal(u.KeepReflex.Left, Frame.Of(w).Units.First(x => x.Id == u.Id).Kept); // the panel counts down whichever of the two it is busy with
        Run(w, .2f); Assert.Null(u.KeepReflex.Rule); Assert.Equal((Part.Attack, 0), (u.RulePart, u.RuleIndex)); Assert.Equal(left - .63f, u.Keep.Left, .07f); Assert.Equal(u.Keep.Left, Frame.Of(w).Units.First(x => x.Id == u.Id).Kept); // its own clock ran on meanwhile
        Assert.True(u.Vel.X < 0); Run(w, 1); Assert.True(World.Gap(u, f) > 5.5f); Send(w, u, OrderKind.Move, new(10, 30)); w.Step(); Assert.Null(u.Keep.Rule);
        // An order ends both at once.
        u.Hp = u.S.Hp * .3f; w.Step(); Assert.NotNull(u.KeepReflex.Rule); u.Hp = u.S.Hp; Send(w, u, OrderKind.Move, new(12, 30)); w.Step(); Assert.Null(u.KeepReflex.Rule);
    }

    [Fact] public void AKeptReflexGoesOnWhileMoving()
    {
        var back = R(Act.BackAway, 9, C(Cond.EnemyWithin, 2)); back.For = 3; var w = Field(); var u = Us(w, 25, 20, p: new() { Reflexes = { back } }); u.Hp = 9999; var f = Foe(w, 27, 20, UnitKind.Brawler); Send(w, u, OrderKind.Move, new(50, 20)); Run(w, 2.5f); Assert.True(u.Pos.X < 21); Assert.Equal((Part.Reflexes, 0), (u.RulePart, u.RuleIndex));
        f.Hp = 0; Run(w, .3f); Assert.True(u.Vel.X > 0); // with nobody left to back away from, the order goes on at once
    }

    // ---------------------------------------------------------------- squads

    [Fact] public void OneSquadWaitsForTheOther()
    {
        var w = Field(); w.NoFog = true; var a = Us(w, 20, 10); var b = Us(w, 20, 30); a.Tag = 1; b.Tag = 2; a.Hp = 9999; var f = Foe(w, 23, 10, UnitKind.Brawler, Packages.Chaser()); f.Hp = 9999;
        Assert.True(Fits(w, b, Cond.NoSquadFighting)); Assert.False(Fits(w, b, Cond.SquadFighting, .5f)); Run(w, 2);
        Assert.False(Fits(w, b, Cond.NoSquadFighting)); Assert.True(Fits(w, b, Cond.SquadFighting, 1)); Assert.False(Fits(w, b, Cond.SquadFighting, 5)); Assert.False(Fits(w, a, Cond.SquadFighting, .5f)); // its own fight does not count
        Run(w, 4); Assert.True(Fits(w, b, Cond.SquadFighting, 5)); f.Hp = 0; Run(w, 1); Assert.True(Fits(w, b, Cond.SquadFighting, 5)); Run(w, 2); Assert.False(Fits(w, b, Cond.SquadFighting, .5f));
        Assert.False(Fits(w, b, Cond.NoSquadFighting)); Run(w, 4); Assert.True(Fits(w, b, Cond.NoSquadFighting)); // a pause does not send it back to waiting, but a fight that is over does
    }

    static Vector2 Mid(IEnumerable<Unit> us) => us.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / us.Count();

    [Fact] public void WhoeverLiesInWaitComesOutWhenItIsAttacked()
    {
        // The other squad is alive but nowhere near a fight. An attack order alone does not end the wait. A lobber that shells them from out of reach does.
        var w = Field(80); w.NoFog = true; Us(w, 5, 5).Tag = 2; var us = Enumerable.Range(0, 6).Select(i => Us(w, 20, 17 + i, UnitKind.Brawler, Packages.SecondWave())).ToArray(); foreach (var u in us) u.Tag = 1;
        var gun = Foe(w, 60, 20, UnitKind.Lobber); w.Issue(new(0, OrderKind.Attack, us.Select(u => u.Id).ToArray(), new(60, 20))); Run(w, 5); Assert.InRange(Mid(us).X, 19.5f, 20.5f); Assert.All(us, u => Assert.Equal(1, u.RuleIndex));
        gun.Pos = new(31, 20); gun.Package = Do(R(Act.ShootInRange), R(Act.HoldStill)); Run(w, 7); Assert.True(us.Any(u => u.Hp < u.S.Hp)); Assert.False(gun.Alive, $"the lobber is still alive, and they are at {Mid(us)}");
    }

    [Fact] public void NobodyWaitsForASquadThatIsGone()
    {
        // With no other squad they go at once. Medics cannot start a fight, so they are nobody to wait for either.
        foreach (UnitKind? other in new UnitKind?[] { null, UnitKind.Medic, UnitKind.Rifle })
        {
            var w = Field(80); w.NoFog = true; var o = other is { } k ? Us(w, 5, 5, k) : null; if (o != null) o.Tag = 2; var u = Us(w, 20, 20, UnitKind.Brawler, Packages.SecondWave()); u.Tag = 1; Foe(w, 50, 20); Send(w, u, OrderKind.Attack, new(50, 20)); Run(w, 3);
            if (other != UnitKind.Rifle) { Assert.True(u.Pos.X > 26, $"{other}"); continue; }
            Assert.InRange(u.Pos.X, 19.8f, 20.2f); o!.Hp = 0; Run(w, 2); Assert.True(u.Pos.X > 24); // it stops waiting the moment the other squad is dead
        }
    }

    [Fact] public void StandGuardGoesForWhoeverShellsItAndComesBack()
    {
        // The guns stand farther off than the 8 that it keeps clear around its post.
        var w = Field(80); w.NoFog = true; var us = Enumerable.Range(0, 10).Select(i => Us(w, 20 + i % 2, 15 + i, UnitKind.Rifle, Packages.StandGuard())).ToArray(); var post = Mid(us);
        var guns = Enumerable.Range(0, 3).Select(i => Foe(w, 31, 17 + 3 * i, UnitKind.Lobber, Do(R(Act.ShootInRange), R(Act.HoldStill)))).ToArray(); Run(w, 25); Assert.All(guns, g => Assert.False(g.Alive)); Run(w, 8); Assert.InRange(Vector2.Distance(Mid(us.Where(u => u.Alive).ToArray()), post), 0, 2);
    }

    [Fact] public void NotFallingForItIsNoReasonToBeShotWithoutAnAnswer()
    {
        // Rifles that back off and shoot do not only lead them on.
        var w = Field(90); w.NoFog = true; var us = Enumerable.Range(0, 7).Select(i => Us(w, 20, 17 + i, UnitKind.Brawler, Packages.NotFooled())).ToArray(); var foes = Enumerable.Range(0, 4).Select(i => Foe(w, 34, 17 + 2 * i, UnitKind.Rifle, Packages.Kite())).ToArray();
        w.Issue(new(0, OrderKind.Attack, us.Select(u => u.Id).ToArray(), new(34, 20))); Run(w, 40); Assert.InRange(foes.Count(f => !f.Alive), 2, 4);
    }

    [Fact] public void ThePanelIsRightInTheStepAnOrderEnds()
    {
        // Its target dies and a move is next.
        var w = Field(); var u = Us(w, 20, 20, p: Do(R(Act.Shoot))); var f = Foe(w, 24, 20); f.Hp = 9999; Foe(w, 20, 31).Hp = 9999; Send(w, u, OrderKind.AttackUnit, default, f.Id); w.Step(); w.Issue(new(0, OrderKind.Move, [u.Id], new(45, 20), Queue: true));
        Thinking? said = null; w.Watching = (x, near) => { if (x == u) said = w.Think(x, near, x.Package); }; bool moved = false;
        for (int i = 0; i < 4 * World.Rate; i++) { if (i == 40) f.Hp = 0; w.Step(); moved |= u.Order.Kind == OrderKind.Move; Assert.True(u.RuleIndex == said!.Follow, $"at {w.Time:0.00}: the panel says {said.Follow} \"{said.Doing}\", it followed {u.RuleIndex}"); } Assert.True(moved);
    }

    [Fact] public void SquadsAreTheGroupsThePlayerMade()
    {
        var w = Field(); var us = Enumerable.Range(0, 4).Select(i => Us(w, 20 + i, 10)).ToList(); Assert.Single(us.Select(u => u.SquadKey).Distinct()); w.Issue(new(0, OrderKind.Idle, [us[0].Id, us[1].Id], Group: 3)); var order = us[0].Order; w.Step(); Assert.Equal([3, 3], us.Take(2).Select(u => u.SquadKey)); Assert.NotEqual(3, us[2].SquadKey); Assert.Equal(order, us[0].Order);
        // Blocks of enemies that arrive separately are separate squads.
        var s = new Scenario { Squads = { new(1, UnitKind.Rifle, 3, 10, 10), new(1, UnitKind.Rifle, 3, 10, 20), new(0, UnitKind.Rifle, 3, 30, 10) { Group = 1 }, new(0, UnitKind.Lobber, 3, 30, 14) { Group = 1 } } }.Build(new Tuning()); Assert.Equal(2, s.Units.Where(u => u.Team == 1).Select(u => u.SquadKey).Distinct().Count()); Assert.Single(s.Units.Where(u => u.Team == 0).Select(u => u.SquadKey).Distinct());
    }

    /// <summary>The player puts these on a key, and nobody else is on it any more.</summary>
    static void Key(World w, int key, params Unit[] who) { w.Issue(SquadNumbers.Order(key, who.Select(u => u.Id).ToArray())); w.Step(); }
    [Fact] public void TheWholeArmyOnOneMoreKeyIsStillTwoSquads()
    {
        var w = Field(); w.NoFog = true; var a = Enumerable.Range(0, 5).Select(i => Us(w, 20 + i, 10)).ToArray(); var b = Enumerable.Range(0, 3).Select(i => Us(w, 20 + i, 30)).ToArray(); foreach (var u in a) u.Tag = 1; foreach (var u in b) u.Tag = 2; string Keys() => string.Join(" ", a.Concat(b).Select(u => u.SquadKey));
        Key(w, 4, [.. a, .. b]); Assert.Equal("1 1 1 1 1 2 2 2", Keys());
        // So whoever waits for the other squad to start still has one to wait for.
        Assert.True(Fits(w, a[0], Cond.NoSquadFighting));
        // Part of a squad on a key of its own is a squad of its own.
        Key(w, 5, b[0]); Assert.Equal("1 1 1 1 1 5 2 2", Keys());
        // Losses move nobody, not even when the bigger group is down to the same few.
        a[4].Hp = 0; w.Step(); Assert.Equal("1 1 1 1 1 5 2 2", Keys());
        // A key that is set again holds only the new ones. The others are still in the big group.
        Key(w, 1, a[0], a[1]); Assert.Equal((1, 1, 4, 4), (a[0].SquadKey, a[1].SquadKey, a[2].SquadKey, a[3].SquadKey));
        // Whoever is in no group is with those who arrived together, and whoever comes later starts in the group he came with.
        Key(w, 5); Key(w, 2); Key(w, 4); Assert.Equal(b[0].SquadKey, b[2].SquadKey); Assert.True(b[0].SquadKey >= 1000); var late = Us(w, 25, 30); late.Tag = 2; Assert.Equal(2, late.SquadKey);
    }
    [Fact] public void AFightIsToldWhoIsOnEveryKeyThatChanged()
    {
        var g = new ControlGroups(); List<(int, string)> Change(Action a) { var was = g.Last; a(); return g.Since(was).Select(x => (x.Group, string.Join(" ", x.Units))).ToList(); }
        Assert.Equal([(1, "1 2 3")], Change(() => g.Set(1, [3, 1, 2]))); g.Set(2, [4, 5]);
        Assert.Equal([(1, "1 2 3 6")], Change(() => g.Add(1, [6]))); // the whole group, not only who was added
        Assert.Equal([(2, ""), (3, "4 5")], Change(() => g.Set(3, [4, 5], steal: true))); // and the one they were taken from, which is gone now
        Assert.Empty(Change(() => g.Set(3, [5, 4])));
    }

    // ---------------------------------------------------------------- habits

    /// <summary>A person who steps up to the brawlers, steps back, and does that as often as asked.</summary>
    static void StepBack(World w, Unit[] mine, Unit foe, int times)
    {
        for (int k = 0; k < times; k++) { foreach (var u in mine) Send(w, u, OrderKind.Move, new(foe.Pos.X - 4.5f, u.Pos.Y)); Run(w, .9f); foreach (var u in mine) Send(w, u, OrderKind.Move, new(foe.Pos.X - 12, u.Pos.Y)); Run(w, .9f); }
    }

    [Fact] public void BackingAwayInARow()
    {
        var w = Field(); var mine = Enumerable.Range(0, 4).Select(i => Us(w, 20, 18 + i)).ToArray(); var foe = Foe(w, 30, 20); foe.Hp = 9999; int Row() => mine.Max(u => u.Backed);
        StepBack(w, mine, foe, 1); Assert.Equal(1, Row()); StepBack(w, mine, foe, 1); Assert.Equal(2, Row()); Assert.False(Fits(w, foe, Cond.TheyBackedOff, 3)); StepBack(w, mine, foe, 1); Assert.Equal(3, Row());
        foreach (var u in mine) Send(w, u, OrderKind.Move, new(foe.Pos.X - 4, u.Pos.Y)); Run(w, 1.5f); Assert.True(Fits(w, foe, Cond.TheyBackedOff, 3)); foe.Package = Statue; Run(w, 2.5f); Assert.Equal(0, Row()); Assert.False(Fits(w, foe, Cond.TheyBackedOff, 1)); // this time they stayed
    }

    [Fact] public void ChasingInARow()
    {
        // We step back again and again. The brawler comes along each time, until it is told to stay.
        var w = Field(80); var u = Us(w, 50, 20); u.Hp = 9999; var f = w.Spawn(UnitKind.Brawler, 1, new(53, 20), Packages.Chaser()); f.Hp = 9999; Send(w, f, OrderKind.Attack, new(5, 20));
        for (int k = 1; k <= 3; k++) { Send(w, u, OrderKind.Move, u.Pos - new Vector2(2.5f, 0)); Run(w, 1); Assert.Equal(k, f.Chased); Send(w, u, OrderKind.Idle, default); Run(w, .5f); } Assert.True(Fits(w, u, Cond.TheyChased, 3)); Assert.False(Fits(w, u, Cond.TheyChased, 4));
        u.Package = null; Send(w, f, OrderKind.Hold, default); Send(w, u, OrderKind.Move, u.Pos - new Vector2(6, 0)); Run(w, 1.5f); Assert.Equal(0, f.Chased);
    }

    [Fact] public void OnlyWhatWasSeenCounts()
    {
        var w = Field(); var foe = Foe(w, 45, 20); var u = Us(w, 5, 20); for (int k = 0; k < 4; k++) { Send(w, u, OrderKind.Move, new(9, 20)); Run(w, 1); Send(w, u, OrderKind.Move, new(5, 20)); Run(w, 1); } Assert.Equal(0, u.Backed); // it danced, but nobody was near enough to see
    }

    [Fact] public void HabitsAreForgotten() { var w = Field(); var mine = new[] { Us(w, 20, 20) }; var foe = Foe(w, 30, 20); StepBack(w, mine, foe, 3); Assert.Equal(3, mine[0].Backed); Send(w, mine[0], OrderKind.Move, new(18, 20)); Run(w, w.T.HabitForget + 1); Assert.False(Fits(w, foe, Cond.TheyBackedOff, 1)); }

    /// <summary>
    /// The bait, done by hand. These brawlers stop chasing and walk home for four seconds once the other side has backed away three times in a row. A
    /// person with rifles steps back that often on purpose, goes after them the moment they turn round, and does it all again when they come back.
    /// </summary>
    (int Left, float Free, float Taken) Bait(int steps, bool habit)
    {
        var w = Field(80); w.TimeLimit = 60; var home = R(Act.BackToSpot, 0, C(Cond.TheyBackedOff, 3)); home.For = 4; var p = habit ? Do(R(Act.AimNearest), home, R(Act.Shoot)) : Do(R(Act.AimNearest), R(Act.Shoot));
        var mine = Enumerable.Range(0, 7).Select(i => Us(w, 34, 17 + i)).ToList(); var foes = Enumerable.Range(0, 5).Select(i => w.Spawn(UnitKind.Brawler, 1, new(46, 17 + i), p, MathF.PI)).ToList(); w.Issue(new(1, OrderKind.Attack, foes.Select(f => f.Id).ToArray(), new(44, 20)));
        void All(OrderKind k, Vector2 at) => w.Issue(new(0, k, mine.Where(u => u.Alive).Select(u => u.Id).ToArray(), at)); int done = 0, next = 0, leaving = 0; float free = 0, taken = 0; bool after = false;
        while (w.Winner < 0)
        {
            var us = mine.Where(u => u.Alive).ToList(); var them = foes.Where(f => f.Alive).ToList(); float gap = them.SelectMany(f => us.Select(u => World.Gap(u, f))).DefaultIfEmpty(99).Min(); var at = us.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / Math.Max(1, us.Count); leaving = them.Count > 0 && them.Average(f => f.Vel.X) > 1 ? leaving + 1 : 0;
            if (w.Tick >= next && done < steps && gap < 5) { All(OrderKind.Move, at - new Vector2(2.4f, 0)); done++; next = w.Tick + 33; } // one step back takes a second, with a breath in between
            else if (!after && done >= steps && (leaving > 8 || w.Tick >= next)) { All(OrderKind.Attack, new(44, 20)); after = true; } // it takes a person a moment to see them turn
            else if (after && steps > 0 && leaving == 0 && gap < 3.5f && w.Tick > next + 90) { done = 0; after = false; next = w.Tick; }
            float ours = w.DamageBy[0], theirs = w.DamageBy[1]; w.Step(); if (them.Any(f => f.Alive) && them.Where(f => f.Alive).All(f => f.Keep.Rule != null)) { free += w.DamageBy[0] - ours; taken += w.DamageBy[1] - theirs; }
        }
        log.WriteLine($"{steps} steps back, brawlers {(habit ? "with" : "without")} the rule: {mine.Count(u => u.Alive)} of 7 rifles and {foes.Count(f => f.Alive)} of 5 brawlers left, {free:0} damage dealt and {taken:0} taken while they walked home"); return (mine.Count(u => u.Alive), free, taken);
    }

    [Fact] public void APatternCanBeFedOnPurposeAndThenBroken()
    {
        var baited = Bait(3, true); Assert.True(baited.Free > 80); Assert.Equal(0, baited.Taken); Assert.True(baited.Left >= 5); // they turn their backs, and pay for it
        Assert.True(Bait(2, true).Left <= 2); Assert.True(Bait(0, true).Left <= 2); Assert.True(Bait(3, false).Left <= 2); // too few steps, a plain fight, or brawlers who don't care, and the rifles lose
    }

    [Fact] public void ThePiecesSurviveSharingAndSaving()
    {
        var p = new Package { Name = "All of them" }; foreach (var c in Enum.GetValues<Cond>().Where(c => c != Cond.Always)) { var r = R(Act.BackAway, 6, RuleGuide.New(c)); r.For = 2.5f; p.Attack.Add(r); if (p.Attack.Count == 38) break; }
        foreach (var a in Enum.GetValues<Act>()) { var r = RuleGuide.New(a); if (RuleText.CanKeep(a)) r.For = 4; p.LeftAlone.Add(r); } var (q, problem) = ShareText.Read(ShareText.Write(p)); Assert.True(q != null, problem); Assert.Equal(p.ToJson(), q!.ToJson()); Assert.Equal(p.ToJson(), Package.FromJson(p.ToJson()).ToJson()); Assert.Equal(p.ToJson(), p.Clone().ToJson());
        // An action with nothing to keep up never gets a time, whatever the text says.
        var odd = new Package { Attack = { new Rule(Act.Dodge) { For = 5 }, new Rule(Act.AimNearest) { For = 5 } } }; Assert.All(ShareText.Read(ShareText.Write(odd)).Package!.Attack, r => Assert.Equal(0, r.For));
    }
}
