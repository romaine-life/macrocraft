using System.Numerics; using Macrocraft.Sim; using Xunit;

/// <summary>Every condition and action, one by one, does what its sentence says.</summary>
public class RuleTests
{
    static readonly Package Statue = new() { Name = "Statue", Reflexes = { new(Act.HoldStill) } };
    static World Field(float w = 60, float h = 40, params Wall[] walls) => new(new Map(w, h, walls), new Tuning()) { TimeLimit = 9999 };
    static Unit Us(World w, float x, float y, UnitKind k = UnitKind.Rifle, Package? p = null) => w.Spawn(k, 0, new(x, y), p);
    static Unit Foe(World w, float x, float y, UnitKind k = UnitKind.Rifle, Package? p = null) => w.Spawn(k, 1, new(x, y), p ?? Statue, MathF.PI);
    static void Run(World w, float seconds) { for (int i = 0; i < seconds * World.Rate; i++) w.Step(); }
    static Package Do(params Rule[] r) => new() { Attack = r.ToList(), LeftAlone = r.Select(x => x.Clone()).ToList() };
    static Rule R(Act a, float v = 0, params Condition[] c) => new(a, c) { Value = v };
    static void Send(World w, Unit u, OrderKind k, Vector2 at, int target = 0) => w.Issue(new(u.Team, k, [u.Id], at, target));

    /// <summary>Whether a rule with this condition is the one in force after one more step.</summary>
    static bool Fits(World w, Unit u, Cond k, float v = 0, UnitKind? t = null, float within = 0)
    {
        u.Package = new() { Reflexes = { R(Act.HoldStill, 0, new Condition(k, v, t, within)) } }; u.Phase = Phase.Ready; w.Step(); return u.RulePart == Part.Reflexes && u.RuleIndex == 0;
    }

    // ---------------------------------------------------------------- conditions

    [Fact] public void Always() { var w = Field(); Assert.True(Fits(w, Us(w, 5, 5), Cond.Always)); }

    [Fact] public void WeaponReadyAndReloading()
    {
        var w = Field(); var u = Us(w, 5, 5); Assert.True(Fits(w, u, Cond.WeaponReady)); Assert.False(Fits(w, u, Cond.Reloading));
        u.Reload = 1; Assert.False(Fits(w, u, Cond.WeaponReady)); Assert.True(Fits(w, u, Cond.Reloading));
    }

    [Fact] public void MovedSinceShot()
    {
        var w = Field(); var u = Us(w, 5, 5, p: Do(R(Act.Shoot))); Foe(w, 9, 5, UnitKind.Depot); while (u.MovedSinceShot > 1) w.Step();
        Assert.False(Fits(w, u, Cond.MovedSinceShot)); u.Package = null; Send(w, u, OrderKind.Move, new(5, 9)); Run(w, .5f); Assert.True(Fits(w, u, Cond.MovedSinceShot));
    }

    [Fact] public void OwnHealth()
    {
        var w = Field(); var u = Us(w, 5, 5); u.Hp = u.S.Hp * .4f; Assert.True(Fits(w, u, Cond.HealthBelow, 45)); Assert.False(Fits(w, u, Cond.HealthBelow, 35)); Assert.True(Fits(w, u, Cond.HealthAbove, 35)); Assert.False(Fits(w, u, Cond.HealthAbove, 45));
    }

    [Fact] public void TargetedByCountsAttackers()
    {
        var w = Field(); var u = Us(w, 20, 20); u.Hp = 9999; for (int i = 0; i < 3; i++) w.Spawn(UnitKind.Rifle, 1, new(23, 18 + i * 2)); u.Package = Statue; Run(w, 1);
        Assert.True(Fits(w, u, Cond.TargetedBy, 3)); Assert.False(Fits(w, u, Cond.TargetedBy, 4));
    }

    [Fact] public void EnemyDistances()
    {
        var w = Field(); var u = Us(w, 10, 20); var f = Foe(w, 15, 20); float gap = World.Gap(u, f);
        Assert.True(Fits(w, u, Cond.EnemyWithin, gap + .1f)); Assert.False(Fits(w, u, Cond.EnemyWithin, gap - .1f)); Assert.False(Fits(w, u, Cond.NoEnemyWithin, gap + .1f)); Assert.True(Fits(w, u, Cond.NoEnemyWithin, gap - .1f));
        Assert.True(Fits(w, u, Cond.EnemyWithin, 8, UnitKind.Rifle)); Assert.False(Fits(w, u, Cond.EnemyWithin, 8, UnitKind.Runner)); Assert.True(Fits(w, u, Cond.NoEnemyWithin, 8, UnitKind.Runner));
    }

    [Fact] public void TargetDistanceKindAndHealth()
    {
        var w = Field(); var u = Us(w, 10, 20); var f = Foe(w, 15, 20, UnitKind.Brawler); float gap = World.Gap(u, f); f.Hp = f.S.Hp * .3f;
        Assert.True(Fits(w, u, Cond.TargetWithin, gap + .1f)); Assert.False(Fits(w, u, Cond.TargetWithin, gap - .1f)); Assert.True(Fits(w, u, Cond.TargetBeyond, gap - .1f)); Assert.False(Fits(w, u, Cond.TargetBeyond, gap + .1f));
        Assert.True(Fits(w, u, Cond.TargetIs, 0, UnitKind.Brawler)); Assert.False(Fits(w, u, Cond.TargetIs, 0, UnitKind.Rifle)); Assert.True(Fits(w, u, Cond.TargetIs));
        Assert.True(Fits(w, u, Cond.TargetHealthBelow, 35)); Assert.False(Fits(w, u, Cond.TargetHealthBelow, 25));
    }

    [Fact] public void ADecoyPassesForAHurtLobber()
    {
        var w = Field(); var u = Us(w, 10, 20); Foe(w, 15, 20, UnitKind.Decoy); Assert.True(Fits(w, u, Cond.TargetIs, 0, UnitKind.Lobber)); Assert.True(Fits(w, u, Cond.TargetHealthBelow, 20)); Assert.True(Fits(w, u, Cond.EnemyWithin, 8, UnitKind.Lobber));
    }

    [Fact] public void TargetComingAtMe()
    {
        var w = Field(); var u = Us(w, 10, 20); var f = w.Spawn(UnitKind.Brawler, 1, new(20, 20)); Send(w, f, OrderKind.Move, new(11, 20)); w.Step(); w.Step(); Assert.True(Fits(w, u, Cond.TargetComingAtMe));
        Send(w, f, OrderKind.Move, new(30, 20)); w.Step(); w.Step(); Assert.False(Fits(w, u, Cond.TargetComingAtMe)); Send(w, f, OrderKind.Hold, default); w.Step(); w.Step(); Assert.False(Fits(w, u, Cond.TargetComingAtMe));
    }

    [Fact] public void CountingEnemiesAndFriends()
    {
        var w = Field(); var u = Us(w, 20, 20); for (int i = 0; i < 3; i++) Foe(w, 25, 18 + i * 2); Foe(w, 25, 25, UnitKind.Brawler); Foe(w, 31, 20); for (int i = 0; i < 2; i++) Us(w, 18, 19 + i * 2, p: Statue); Us(w, 8, 20, p: Statue);
        Assert.True(Fits(w, u, Cond.EnemiesSeen, 4, null, 8)); Assert.False(Fits(w, u, Cond.EnemiesSeen, 5, null, 8)); Assert.True(Fits(w, u, Cond.EnemiesSeen, 5, null, 12)); Assert.True(Fits(w, u, Cond.EnemiesSeen, 3, UnitKind.Rifle, 8)); Assert.False(Fits(w, u, Cond.EnemiesSeen, 4, UnitKind.Rifle, 8));
        Assert.True(Fits(w, u, Cond.FewerEnemiesThan, 5, null, 8)); Assert.False(Fits(w, u, Cond.FewerEnemiesThan, 4, null, 8));
        Assert.True(Fits(w, u, Cond.AlliesNear, 2, null, 4)); Assert.False(Fits(w, u, Cond.AlliesNear, 3, null, 4)); Assert.True(Fits(w, u, Cond.FewerAlliesThan, 3, null, 4)); Assert.False(Fits(w, u, Cond.FewerAlliesThan, 2, null, 4));
    }

    [Fact] public void Strength()
    {
        var w = Field(); var u = Us(w, 20, 20); Us(w, 20, 22, p: Statue); var f = Foe(w, 25, 20); // two rifles against one
        Assert.True(Fits(w, u, Cond.WeOutnumber, 1.9f, null, 9)); Assert.False(Fits(w, u, Cond.WeOutnumber, 2.1f, null, 9)); Assert.False(Fits(w, u, Cond.TheyOutnumber, 1, null, 9));
        for (int i = 0; i < 4; i++) Foe(w, 26, 17 + i * 2); w.Step(); w.Step(); w.Step(); Assert.True(Fits(w, u, Cond.TheyOutnumber, 2.4f, null, 9)); Assert.False(Fits(w, u, Cond.TheyOutnumber, 2.6f, null, 9)); Assert.False(Fits(w, u, Cond.WeOutnumber, 1, null, 9));
    }

    [Fact] public void SurroundedOn()
    {
        var w = Field(); var u = Us(w, 20, 20); var f = Foe(w, 24, 20, UnitKind.Depot); Assert.False(Fits(w, u, Cond.SurroundedOn, 1), "nobody has touched it yet");
        var a = w.Spawn(UnitKind.Brawler, 0, new(24, 17.7f)); Run(w, .8f); Assert.True(Fits(w, u, Cond.SurroundedOn, 1)); Assert.False(Fits(w, u, Cond.SurroundedOn, 2));
        w.Spawn(UnitKind.Brawler, 0, new(24, 22.3f)); Run(w, .8f); Assert.True(Fits(w, u, Cond.SurroundedOn, 2)); Assert.False(Fits(w, u, Cond.SurroundedOn, 3));
    }

    [Fact] public void ShellComing()
    {
        var w = Field(); var u = Us(w, 20, 20); u.Hp = 9999; Assert.False(Fits(w, u, Cond.ShellComing)); Foe(w, 28, 20, UnitKind.Lobber, Do(R(Act.ShootStraight))); u.Package = Statue;
        while (w.Shells.Count == 0) w.Step(); Assert.True(Fits(w, u, Cond.ShellComing)); while (w.Shells.Count > 0) w.Step(); Assert.False(Fits(w, u, Cond.ShellComing));
    }

    [Fact] public void HowTheirShellsWereAimed()
    {
        var w = Field(); var u = Us(w, 20, 20); u.Hp = 9999; u.Package = Statue; var f = Foe(w, 28, 20, UnitKind.Lobber, Do(R(Act.ShootAhead))); void Land(int n) { while (n > 0) { w.Step(); n -= w.Events.Count(e => e.Kind == EvKind.ShellLanded); } }
        Assert.False(Fits(w, u, Cond.EnemyLedInARow, 1)); u.Package = Statue; Land(2); Assert.True(Fits(w, u, Cond.EnemyLedInARow, 2)); Assert.False(Fits(w, u, Cond.EnemyLedInARow, 3)); Assert.False(Fits(w, u, Cond.EnemyAimedStraightInARow, 1));
        f.Package = Do(R(Act.ShootStraight)); u.Package = Statue; Land(1); Assert.True(Fits(w, u, Cond.EnemyAimedStraightInARow, 1)); Assert.False(Fits(w, u, Cond.EnemyAimedStraightInARow, 2)); Assert.False(Fits(w, u, Cond.EnemyLedInARow, 1));
    }

    [Fact] public void WhetherTheyDodgedOurs()
    {
        var w = Field(); var gun = Us(w, 20, 20, UnitKind.Lobber, Do(R(Act.ShootStraight))); var f = Foe(w, 28, 20); f.Hp = 9999; var watch = Us(w, 5, 5); void Land(bool dodge) { while (w.Shells.Count == 0) w.Step(); if (dodge) { f.Package = null; Send(w, f, OrderKind.Move, f.Pos + new Vector2(0, f.Pos.Y > 20 ? -4 : 4)); } while (w.Shells.Count > 0) w.Step(); f.Package = Statue; }
        Land(false); Land(false); Assert.True(Fits(w, watch, Cond.EnemyHeldInARow, 2)); Assert.False(Fits(w, watch, Cond.EnemyHeldInARow, 3)); Assert.False(Fits(w, watch, Cond.EnemyDodgedInARow, 1));
        Land(true); Assert.True(Fits(w, watch, Cond.EnemyDodgedInARow, 1)); Assert.False(Fits(w, watch, Cond.EnemyDodgedInARow, 2)); Assert.False(Fits(w, watch, Cond.EnemyHeldInARow, 1));
    }

    [Fact] public void ChanceComesUpAsOftenAsItSays()
    {
        var w = Field(); int n = 0; for (int i = 0; i < 400; i++) { var u = Us(w, 5, 5); if (Fits(w, u, Cond.Chance, 30)) n++; w.Units.Clear(); } Assert.InRange(n, 85, 155);
        // One flip per shot: it does not change its mind in between.
        var a = Us(w, 5, 5); bool first = Fits(w, a, Cond.Chance, 50); for (int i = 0; i < 20; i++) Assert.Equal(first, Fits(w, a, Cond.Chance, 50));
    }

    /// <summary>With one coin for the whole list, the second of these rules would never come up. And the panel names the number that each rule went by.</summary>
    [Fact] public void EveryRuleFlipsItsOwnCoin()
    {
        var w = Field(); var n = new int[3]; var half = new Condition(Cond.Chance, 50); var p = new Package { Reflexes = { R(Act.HoldStill, 0, half), R(Act.HoldStill, 0, half), R(Act.HoldStill) } };
        for (int i = 0; i < 600; i++)
        {
            var u = Us(w, 5, 5); u.Package = p; w.Step(); Assert.Equal(Part.Reflexes, u.RulePart); n[u.RuleIndex]++; var told = w.Think(u, null, p).Rules[(int)Part.Reflexes]; w.Units.Clear(); if (i >= 40) continue;
            for (int k = 0; k < 2; k++) { var c = told[k].Conds[0]; Assert.Equal(c.Holds, float.Parse(System.Text.RegularExpressions.Regex.Match(c.Now, @"rolled ([\d.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) < 50); if (k == u.RuleIndex) Assert.True(c.Holds); }
        }
        Assert.InRange(n[0], 250, 350); Assert.InRange(n[1], 105, 195); Assert.InRange(n[2], 105, 195);
    }

    [Fact] public void FightingFor()
    {
        var w = Field(); var u = Us(w, 20, 20, p: Statue); Run(w, 4); Foe(w, 26, 20); Run(w, 2); Assert.False(Fits(w, u, Cond.FightingFor, 3)); u.Package = Statue; Run(w, 1.2f); Assert.True(Fits(w, u, Cond.FightingFor, 3));
    }

    [Theory] [InlineData(1f, false)] [InlineData(3f, true)] [InlineData(6f, true)]
    public void NearWall(float v, bool near)
    {
        var w = Field(60, 40, new Wall(15, 10, 1, 20)); var u = Us(w, 18, 20); Foe(w, 22, 20); Assert.Equal(near, Fits(w, u, Cond.NearWall, v)); // a thin wall about 1.6 behind
    }

    // ---------------------------------------------------------------- aim rules

    static Unit AimedAt(World w, Unit u, Rule aim) { u.Phase = Phase.Ready; u.Package = Do(aim, R(Act.Shoot)); u.Order = new() { Kind = OrderKind.Attack, Point = new(50, 20) }; w.Step(); return w.Get(u.Target)!; }

    [Fact] public void AimRules()
    {
        var w = Field(); var u = Us(w, 20, 20); var near = Foe(w, 23, 20, UnitKind.Brawler); var weak = Foe(w, 24, 18); weak.Hp = 8; var gun = Foe(w, 24, 22, UnitKind.Lobber); var dying = Foe(w, 24.5f, 21, UnitKind.Shieldbearer); dying.Hp = 5; dying.S = dying.S.Clone(); dying.Facing = 0; /* His shield is on the far side. */ var far = Foe(w, 25.4f, 20, UnitKind.Runner);
        Assert.Same(near, AimedAt(w, u, new(Act.AimNearest)));
        Assert.Same(gun, AimedAt(w, u, new(Act.AimMostDangerous)));
        Assert.Same(gun, AimedAt(w, u, new(Act.AimType) { Type = UnitKind.Lobber }));
        Assert.Same(dying, AimedAt(w, u, new(Act.AimFinishable)));
        Assert.Same(far, AimedAt(w, u, new(Act.AimFarthest)));
        Assert.Same(dying, AimedAt(w, u, new(Act.AimWeakest)));
    }

    [Fact] public void AShotThatAShieldTakesFinishesNobody()
    {
        // One shot is all it takes, unless a shield is in the way: his own, or that of somebody in front of him. Then he is no reason to leave the nearest one alone, and the explanation says so.
        (bool Him, bool Said, string Now) Told(bool behind, bool facing)
        {
            var w = Field(); var u = Us(w, 20, 20); var shield = Foe(w, 24, 20, UnitKind.Shieldbearer); shield.Facing = facing ? MathF.PI : 0; var hurt = behind ? Foe(w, 25.2f, 20) : shield; hurt.Hp = 5; Foe(w, 20, 23);
            Thinking? th = null; w.Watching = (x, near) => { if (x == u) th = w.Think(x, near, x.Package); }; bool him = AimedAt(w, u, new(Act.AimFinishable)) == hurt; var said = th![Part.Attack][0].Conds.Single(); return (him, said.Holds, said.Now);
        }
        Assert.Equal((true, true, "the shieldbearer has 5 health left"), Told(false, false)); Assert.Equal((true, true, "the rifle has 5 health left"), Told(true, false));
        Assert.Equal((false, false, "a shield covers whoever is that hurt"), Told(false, true)); Assert.Equal((false, false, "a shield covers whoever is that hurt"), Told(true, true));
    }

    [Fact] public void AimWithSquad()
    {
        var w = Field(); var u = Us(w, 20, 20); var near = Foe(w, 22, 20); var other = Foe(w, 24, 22); for (int i = 0; i < 3; i++) { var m = Us(w, 20, 22 + i, p: Statue); m.Target = other.Id; } Assert.Same(other, AimedAt(w, u, new(Act.AimWithSquad)));
    }

    [Fact] public void APackageWithOnlyAimRulesStillAims()
    {
        var w = Field(); var u = Us(w, 20, 20); Foe(w, 23, 20, UnitKind.Brawler); var gun = Foe(w, 24, 22, UnitKind.Lobber); u.Package = new() { Attack = { new(Act.AimMostDangerous) } }; Send(w, u, OrderKind.Attack, new(50, 20)); w.Step(); w.Step(); Assert.Equal(gun.Id, u.Target);
    }

    // ---------------------------------------------------------------- do rules

    [Fact] public void ShootMovesInAndFires() { var w = Field(); var u = Us(w, 10, 20, p: Do(R(Act.Shoot))); var f = Foe(w, 20, 20); Run(w, 4); Assert.True(f.Hp < f.S.Hp); Assert.True(World.Gap(u, f) <= u.S.Range + .06f); }

    [Fact] public void ShootStraightAndAhead()
    {
        Shell Fire(Act a, bool moving) { var w = Field(); Us(w, 20, 20, UnitKind.Lobber, Do(R(a))); var f = w.Spawn(UnitKind.Rifle, 1, new(28, 20), moving ? null : Statue); if (moving) Send(w, f, OrderKind.Move, new(28, 38)); while (w.Shells.Count == 0) w.Step(); return w.Shells[0]; }
        foreach (bool m in new[] { false, true }) { var s = Fire(Act.ShootStraight, m); Assert.Equal(s.VictimAt, s.Impact); }
        var still = Fire(Act.ShootAhead, false); Assert.True(still.Impact.X > still.VictimAt.X + 1); var run = Fire(Act.ShootAhead, true); Assert.True(run.Impact.Y > run.VictimAt.Y + 1);
    }

    [Fact] public void AimingAheadDoesNotStickToLaterShots()
    {
        // The rule only covers the first shell. After that the lobber fights without a rule, which means straight.
        var w = Field(); var u = Us(w, 20, 20, UnitKind.Lobber, new() { Attack = { new(Act.ShootAhead, new Condition(Cond.EnemyWithin, 9)) } }); var f = Foe(w, 28, 20); f.Hp = 9999; Send(w, u, OrderKind.Attack, new(21, 20));
        while (w.Shells.Count == 0) w.Step(); Assert.True(w.Shells[0].Ahead); u.Package!.Attack[0].When[0].Value = 1; while (w.Shells.Count > 0) w.Step(); while (w.Shells.Count == 0) w.Step(); Assert.False(w.Shells[0].Ahead);
    }

    [Theory] [InlineData(0f)] [InlineData(2f)] [InlineData(6f)]
    public void ChaseStopsAtTheDistance(float v) { var w = Field(); var u = Us(w, 10, 20, p: Do(R(Act.Chase, v), R(Act.HoldStill))); var f = Foe(w, 21, 20); Run(w, 6); Assert.InRange(World.Gap(u, f), Math.Max(0, v - .2f) - .01f, v + .1f); }

    [Theory] [InlineData(3f)] [InlineData(6f)] [InlineData(12f)]
    public void BackAwayReachesTheDistance(float v) { var w = Field(); var u = Us(w, 30, 20, p: Do(R(Act.BackAway, v), R(Act.HoldStill))); var f = Foe(w, 32, 20); w.NoFog = true; Run(w, 9); Assert.InRange(World.Gap(u, f), v - .05f, v + .5f); }

    [Fact] public void BackAwayMindsTheNearestInACrowd()
    {
        // Eight far enemies were made first. The ninth is right next to the unit, on the other side.
        var w = Field(); var u = Us(w, 30, 20, p: Do(R(Act.BackAway, 4))); for (int i = 0; i < 8; i++) Foe(w, 37.5f, 13 + i * 2); var close = Foe(w, 28, 20); float before = World.Gap(u, close); Run(w, .7f); Assert.True(World.Gap(u, close) > before + .8f, $"{before} then {World.Gap(u, close)}");
    }

    [Fact] public void BackToSquad() { var w = Field(); var u = Us(w, 30, 20, p: Do(R(Act.BackToSquad))); for (int i = 0; i < 4; i++) Us(w, 20, 17 + i * 2, p: Statue); w.NoFog = true; Foe(w, 32, 20); Run(w, 5); Assert.True(u.Pos.X < 21, u.Pos.ToString()); }
    [Fact] public void BackToStart() { var w = Field(); var u = Us(w, 20, 20); Send(w, u, OrderKind.Move, new(28, 20)); Run(w, 4); w.NoFog = true; Foe(w, 32, 20); u.Package = Do(R(Act.BackToStart)); Run(w, 4); Assert.True(Vector2.Distance(u.Pos, u.Start) < .8f); }
    [Fact] public void HoldStill() { var w = Field(); var u = Us(w, 20, 20, p: Do(R(Act.HoldStill))); var f = Foe(w, 24, 20); Run(w, 3); Assert.Equal(u.Start, u.Pos); Assert.Equal(f.S.Hp, f.Hp); }

    [Theory] [InlineData(20f)] [InlineData(1f)]
    public void DodgeGetsClearOfAStraightShell(float x) { var w = Field(); var u = Us(w, x, 20); u.Package = new() { Reflexes = { R(Act.Dodge, 0, new Condition(Cond.ShellComing)), new(Act.HoldStill) } }; Foe(w, x + 8, 20, UnitKind.Lobber, Do(R(Act.ShootStraight))); Run(w, 12); Assert.Equal(u.S.Hp, u.Hp); }

    [Fact] public void DodgeMindsTheFirstOfTwoShells()
    {
        // The second lobber fires while the first shell is in the air. The unit must still get out from under the first.
        var w = Field(); var u = Us(w, 20, 20); u.Package = new() { Reflexes = { R(Act.Dodge, 0, new Condition(Cond.ShellComing)), new(Act.HoldStill) } }; var a = Foe(w, 29, 20, UnitKind.Lobber, Do(R(Act.ShootStraight))); Foe(w, 20, 29.5f, UnitKind.Lobber, Do(R(Act.ShootStraight))).Reload = .25f; while (w.Shells.Count < 2) w.Step(); while (w.Shells.Count > 0) w.Step(); Assert.Equal(u.S.Hp, u.Hp);
    }

    [Fact] public void DodgeInterruptsAiming()
    {
        var w = Field(); var p = Do(R(Act.ShootStraight)); p.Reflexes.Add(R(Act.Dodge, 0, new Condition(Cond.ShellComing))); var u = Us(w, 20, 20, UnitKind.Lobber, p); Foe(w, 28, 20, UnitKind.Lobber, Do(R(Act.ShootStraight))); while (!w.Shells.Any(s => s.Team == 1)) w.Step(); u.Phase = Phase.Windup; u.PhaseLeft = .3f; w.Step(); Assert.Equal(Phase.Ready, u.Phase); Assert.True(u.Pos != u.Start);
    }

    [Fact] public void SurroundTakesMoreSidesThanWalkingUp()
    {
        float Best(Package? p) { var w = Field(); var f = Foe(w, 30, 20, UnitKind.Depot); f.S = f.S.Clone(); f.S.Radius = .55f; /* It must outlast the test, or whoever kills it sooner counts for less. */ f.S.Hp = f.Hp = 99999; for (int i = 0; i < 6; i++) { var u = Us(w, 24, 17 + i * 1.1f, UnitKind.Brawler, p); Send(w, u, OrderKind.Attack, new(30, 20)); } float sum = 0; for (int i = 0; i < 300; i++) { w.Step(); sum += w.Sides(f); } return sum / 300; }
        float with = Best(Packages.Encircle()), without = Best(null); Assert.True(with > without, $"{with} against {without}");
    }

    [Fact] public void Regroup()
    {
        var w = Field(); var p = Do(R(Act.Regroup), R(Act.HoldStill)); var us = Enumerable.Range(0, 5).Select(i => Us(w, 14 + i * 2.6f, 20, p: p)).ToList(); w.NoFog = true; Foe(w, 26.8f, 20); float Wide() => us.Max(a => us.Max(b => World.Gap(a, b))); float before = Wide(); Run(w, 5); Assert.True(Wide() < before * .6f, $"{before} then {Wide()}"); Assert.True(us[0].RuleIndex == 1, $"{us[0].Pos} {us[0].RuleIndex} {us[0].Phase} {us[0].Order.Kind} seen {w.SeenBy(0).Count}");
    }

    [Fact] public void Spread()
    {
        var w = Field(); var p = Do(R(Act.Spread, 2), R(Act.HoldStill)); var us = Enumerable.Range(0, 6).Select(i => Us(w, 20 + i % 3 * .8f, 20 + i / 3 * .8f, p: p)).ToList(); Foe(w, 27, 20); Run(w, 6); Assert.True(us.Min(a => us.Where(b => b != a).Min(b => World.Gap(a, b))) >= 1.9f); Assert.All(us, u => Assert.Equal(1, u.RuleIndex));
    }

    [Fact] public void FlankEndsBehind()
    {
        var w = Field(); var f = Foe(w, 30, 20, UnitKind.Brawler); var u = Us(w, 25, 20, p: Do(R(Act.Flank), R(Act.HoldStill))); Run(w, 6); var face = new Vector2(MathF.Cos(f.Facing), MathF.Sin(f.Facing)); Assert.True(Vector2.Dot(face, Vector2.Normalize(u.Pos - f.Pos)) < 0); Assert.Equal(1, u.RuleIndex);
    }

    [Fact] public void ContinueWalksOnPastAnEnemy() { var w = Field(); var u = Us(w, 20, 20, p: Do(R(Act.Continue))); Foe(w, 24, 23); Send(w, u, OrderKind.Attack, new(34, 20)); Run(w, 6); Assert.True(u.Pos.X > 33); }

    [Fact] public void ContinueFollowsTheUnitItWasToldToAttack()
    {
        var w = Field(); var u = Us(w, 20, 20, p: Do(R(Act.Continue))); var f = w.Spawn(UnitKind.Brawler, 1, new(24, 20)); Send(w, u, OrderKind.AttackUnit, f.Pos, f.Id); Send(w, f, OrderKind.Move, new(24, 38)); Run(w, 4); Assert.True(World.Gap(u, f) < 4.5f, $"{u.Pos} and {f.Pos}"); Assert.Equal(OrderKind.AttackUnit, u.Order.Kind);
    }

    // ---------------------------------------------------------------- orders

    [Fact] public void AQueuedMoveAfterAKillIsAMove()
    {
        var w = Field(); var u = Us(w, 20, 20, p: Do(R(Act.Shoot))); var f = Foe(w, 24, 20); var other = Foe(w, 24, 22); Send(w, u, OrderKind.AttackUnit, f.Pos, f.Id); w.Issue(new(0, OrderKind.Move, [u.Id], new(10, 20), Queue: true)); w.Step(); u.Reload = 0; u.Phase = Phase.Ready; f.Hp = 0; w.Step();
        for (int i = 0; i < 5; i++) { w.Step(); Assert.Equal(Phase.Ready, u.Phase); } Assert.True(u.Pos.X < 20);
    }

    [Fact] public void ARunnerOnHoldStaysPut() { var w = Field(); var u = Us(w, 20, 20, UnitKind.Runner); var f = Foe(w, 21, 20, UnitKind.Depot); f.S = f.S.Clone(); f.S.Radius = .5f; f.Pos = new(21.05f, 20); Send(w, u, OrderKind.Hold, default); Run(w, 4); Assert.True(f.Hp < f.S.Hp); Assert.True(Vector2.Distance(u.Pos, u.Start) < .1f, $"{u.Start} to {u.Pos}"); }

    [Fact] public void OnHoldItShootsWhoeverItCanHit()
    {
        // Whoever is nearest is too close for a lobber, or behind a wall. Somebody else in reach can be hit.
        int Hits(World w, Unit u, Unit want) { Send(w, u, OrderKind.Hold, default); int n = 0; for (int i = 0; i < 300; i++) { w.Step(); n += w.Events.Count(e => e.Unit == u.Id && e.Other == want.Id && e.Kind is EvKind.Shot or EvKind.ShellFired); } Assert.Equal(u.Start, u.Pos); return n; }
        var w = Field(); var gun = Us(w, 20, 20, UnitKind.Lobber); Foe(w, 21.6f, 20, UnitKind.Decoy).Hp = 9999; var far = Foe(w, 27, 20, UnitKind.Shieldbearer); Assert.True(Hits(w, gun, far) > 2);
        w = Field(60, 40, new Wall(22, 18, 1, 4)); w.NoFog = true; gun = Us(w, 20, 20); Foe(w, 24.2f, 20, UnitKind.Shieldbearer).Hp = 9999; far = Foe(w, 20, 25.5f, UnitKind.Shieldbearer); far.Hp = 9999; Assert.True(Hits(w, gun, far) > 5);
    }

    [Fact] public void StoppingABarracksKeepsItsRallyPoint()
    {
        var w = Field(); var b = Us(w, 20, 20, UnitKind.Barracks); Send(w, b, OrderKind.Move, new(30, 20)); w.Step(); Assert.Equal(new(30, 20), b.Rally); Send(w, b, OrderKind.Idle, default); Send(w, b, OrderKind.Hold, default); w.Step(); Assert.Equal(new(30, 20), b.Rally);
    }

    [Fact] public void DodgingWorksHoweverTwoShellsAreTimed()
    {
        int hurt = 0, n = 0; string which = ""; for (int gap = 0; gap < 40; gap += 2) for (int a = 0; a < 6; a++)
        {
            var w = Field(); var u = Us(w, 30, 20); u.Package = new() { Reflexes = { R(Act.Dodge, 0, new Condition(Cond.ShellComing)), new(Act.HoldStill) } }; Unit Gun(float ang, float d) { var g = Foe(w, 30 + MathF.Cos(ang) * d, 20 + MathF.Sin(ang) * d, UnitKind.Lobber, Statue); return g; } var one = Gun(0, 10.5f); var two = Gun(a, 7);
            void Shoot(Unit g) { g.Package = null; g.Target = u.Id; g.Phase = Phase.Windup; g.PhaseLeft = 0; g.Reload = 99; } Shoot(one); for (int i = 0; i < gap; i++) w.Step(); Shoot(two); Run(w, 2.5f); n++; if (u.Hp < u.S.Hp) { hurt++; which += $" gap{gap}/a{a}:{u.S.Hp - u.Hp:0}"; }
        }
        Assert.True(hurt == 0, $"hit in {hurt} of {n}: {which}");
    }

    // ---------------------------------------------------------------- kegs, harpooners, medics and jammers

    [Fact] public void AbilityReadyAndHooksSpent()
    {
        var w = Field(); var h = Us(w, 20, 20, UnitKind.Harpooner); var gun = Foe(w, 26, 20, UnitKind.Harpooner); Assert.True(Fits(w, h, Cond.AbilityReady)); Assert.False(Fits(w, h, Cond.HooksSpent)); h.AbilityLeft = 2; Assert.False(Fits(w, h, Cond.AbilityReady));
        gun.AbilityLeft = 3; Assert.True(Fits(w, h, Cond.HooksSpent)); Foe(w, 26, 24, UnitKind.Harpooner); Run(w, .2f); Assert.False(Fits(w, h, Cond.HooksSpent));
    }

    [Fact] public void TargetClear()
    {
        var w = Field(); var u = Us(w, 20, 20); var f = Foe(w, 26, 20); u.Target = f.Id; Assert.True(Fits(w, u, Cond.TargetClear)); var between = Foe(w, 23, 20); Run(w, .2f); u.Target = f.Id; Assert.False(Fits(w, u, Cond.TargetClear)); between.Pos = new(23, 24); Run(w, .1f); u.Target = f.Id; Assert.True(Fits(w, u, Cond.TargetClear));
    }

    [Fact] public void HookComing()
    {
        var w = Field(); var u = Us(w, 26, 20, p: Statue); var aside = Us(w, 26, 24, p: Statue); var h = Foe(w, 20, 20, UnitKind.Harpooner); w.Step(); w.Issue(new(1, OrderKind.Ability, [h.Id], u.Pos)); w.Step(); Assert.True(Fits(w, u, Cond.HookComing)); Assert.False(Fits(w, aside, Cond.HookComing));
    }

    [Fact] public void TargetCrowdAndAimCrowd()
    {
        var w = Field(); var u = Us(w, 20, 20); var alone = Foe(w, 23, 17); var mid = Foe(w, 26, 22); Foe(w, 27, 22); Foe(w, 26, 23); Run(w, .1f);
        u.Target = mid.Id; Assert.True(Fits(w, u, Cond.TargetCrowd, 2, null, 2)); Assert.False(Fits(w, u, Cond.TargetCrowd, 3, null, 2)); u.Target = alone.Id; Assert.False(Fits(w, u, Cond.TargetCrowd, 1, null, 2)); Assert.NotSame(alone, AimedAt(w, u, new(Act.AimCrowd)));
    }

    [Fact] public void FriendHurtAndMendingAbove()
    {
        var w = Field(); var m = Us(w, 20, 20, UnitKind.Medic); var f = Us(w, 24, 20, UnitKind.Shieldbearer, Statue); f.Hp = f.S.Hp * .5f; Assert.True(Fits(w, m, Cond.FriendHurt, 60, null, 6)); Assert.False(Fits(w, m, Cond.FriendHurt, 40, null, 6)); Assert.False(Fits(w, m, Cond.FriendHurt, 60, null, 2));
        m.Package = null; Run(w, .3f); Assert.True(m.Mending); Assert.True(Fits(w, m, Cond.MendingAbove, 45)); m.Package = null; Run(w, .1f); Assert.False(Fits(w, m, Cond.MendingAbove, 90));
    }

    [Fact] public void ThrowHookStraightAndAhead()
    {
        Vector2 Aim(Act a) { var w = Field(); var h = Us(w, 20, 20, UnitKind.Harpooner); var f = w.Spawn(UnitKind.Rifle, 1, new(26, 18)); Send(w, f, OrderKind.Move, new(26, 34)); Run(w, .3f); h.Package = Do(R(a)); w.Step(); Assert.True(h.HookAim > 0); return h.HookDir - Vector2.Normalize(f.Prev - h.Pos); }
        Assert.True(Aim(Act.ThrowHook).Length() < .05f); Assert.True(Aim(Act.ThrowHookAhead).Y > .15f);
        var w = Field(); var away = Us(w, 20, 20, UnitKind.Harpooner, Do(R(Act.ThrowHook), R(Act.HoldStill))); Foe(w, 31, 20); w.Step(); Assert.Equal(1, away.RuleIndex); // out of reach, so the next rule is read
    }

    /// <summary>Two hooks that land at the same moment both count, so being listed first does not win a duel.</summary>
    [Fact] public void HooksThatLandTogetherBothCatch()
    {
        var w = Field(); var a = Us(w, 20, 20, UnitKind.Harpooner, Statue); var b = Foe(w, 26.5f, 20, UnitKind.Harpooner); w.Issue(new(0, OrderKind.Ability, [a.Id], b.Pos)); w.Issue(new(1, OrderKind.Ability, [b.Id], a.Pos)); bool both = false;
        for (int i = 0; i < 45; i++) { w.Step(); both |= a.HookedBy == b.Id && b.HookedBy == a.Id; } Assert.True(both); Assert.Equal(a.S.Hp - a.Hp, b.S.Hp - b.Hp); Assert.True(World.Gap(a, b) < 1); Run(w, 3); Assert.False(a.Helpless || b.Helpless); Assert.Empty(w.Hooks);
    }

    /// <summary>A shell meant for where a unit stood is no longer its problem once it has been hooked away.</summary>
    [Fact] public void BeingHookedAwayForgetsTheShellsLeftBehind()
    {
        var w = Field(); var u = Us(w, 26, 20, p: Statue); var h = Foe(w, 20, 20, UnitKind.Harpooner); var gun = Foe(w, 34, 20, UnitKind.Lobber); w.Issue(new(1, OrderKind.Ability, [h.Id], u.Pos)); gun.Order = new() { Kind = OrderKind.AttackUnit, Target = u.Id }; gun.S = new() { Hp = 60, Range = 12, Sight = 14, Radius = .4f, Damage = 5, Splash = 1, Windup = .03f, Cooldown = 9, ShellSpeed = 4 };
        int i = 0; while (u.HookedBy == 0 && ++i < 90) w.Step(); Assert.True(u.HookedBy != 0); Assert.Null(u.Shell); w.Step(); Assert.Null(u.Shell);
    }

    [Fact] public void Sidestep()
    {
        var w = Field(); var u = Us(w, 26, 20); u.Package = new() { Reflexes = { new(Act.Sidestep), new(Act.HoldStill) } }; var h = Foe(w, 20, 20, UnitKind.Harpooner); w.Step(); Assert.Equal(1, u.RuleIndex); w.Issue(new(1, OrderKind.Ability, [h.Id], u.Pos)); Run(w, 1.5f); Assert.Equal(u.S.Hp, u.Hp);
    }

    [Fact] public void LightFuse() { var w = Field(); var k = Us(w, 20, 20, UnitKind.Keg, Do(R(Act.LightFuse, 0, new Condition(Cond.EnemyWithin, 2)))); var f = Foe(w, 22.4f, 20, UnitKind.Shieldbearer); Run(w, 1); Assert.Null(w.Get(k.Id)); Assert.True(f.Hp < f.S.Hp); }

    [Fact] public void WhoTheMedicMends()
    {
        int Mended(Rule r, int already = 0) { var w = Field(); w.NoFog = true; var m = Us(w, 20, 20, UnitKind.Medic, Do(r)); var near = Us(w, 21.5f, 20, UnitKind.Shieldbearer, Statue); var worst = Us(w, 23.5f, 20, UnitKind.Brawler, Statue); var gun = Us(w, 20, 23, UnitKind.Lobber, Statue); near.Hp *= .8f; worst.Hp *= .2f; gun.Hp *= .5f; Foe(w, 31, 20); m.MendId = already; Run(w, .3f); return m.Mending ? m.MendId : 0; }
        Assert.Equal(2, Mended(new(Act.MendNearest))); Assert.Equal(3, Mended(new(Act.MendWorst))); Assert.Equal(4, Mended(new(Act.MendType) { Type = UnitKind.Lobber })); Assert.Equal(4, Mended(new(Act.MendSame), 4)); Assert.Equal(2, Mended(new(Act.MendSame), 2));
    }

    [Fact] public void RaiseAndLowerTheField()
    {
        var w = Field(); var j = Us(w, 20, 20, UnitKind.Jammer, Do(R(Act.RaiseField), R(Act.HoldStill))); Foe(w, 26, 20); Run(w, 1.2f); Assert.True(j.Field >= 1); Assert.Equal(1, j.RuleIndex); j.Package = Do(R(Act.LowerField), R(Act.HoldStill)); Run(w, .2f); Assert.Equal(0, j.Field); Assert.Equal(1, j.RuleIndex);
    }

    [Fact] public void BlowHorn()
    {
        var s = new Scenario { Id = "t", Width = 60, Height = 40, TimeLimit = 60, Squads = [new(0, UnitKind.Brawler, 3, 20, 20) { Group = 1, Captain = Flag.Own, Package = Do(R(Act.BlowHorn, 0, new Condition(Cond.EnemyWithin, 9)), R(Act.HoldStill)) }, new(1, UnitKind.Shieldbearer, 1, 26, 20) { Package = Statue }] };
        var w = s.Build(new Tuning(), 1, 0, q => q.Package); bool blown = false; for (int i = 0; i < 30; i++) { w.Step(); blown |= w.Events.Any(e => e.Kind == EvKind.HornBlown); } Assert.True(blown); Assert.All(w.Units.Where(u => u.Team == 0), u => { Assert.True(u.Charge > 0); Assert.Equal(1, u.RuleIndex); });
        // Without a captain of its own the squad goes on to the next rule.
        var none = Field(); var u = Us(none, 20, 20, UnitKind.Brawler, Do(R(Act.BlowHorn), R(Act.HoldStill))); Foe(none, 26, 20); none.Step(); Assert.Equal(1, u.RuleIndex); Assert.True(u.Charge <= 0);
    }

    /// <summary>One package with a rule from another version must not cost the player the rest, nor itself.</summary>
    [Fact] public void APackageThatCannotBeReadIsKeptAndTheRestLoad()
    {
        string good = Packages.Kite().ToJson(), odd = good.Replace("\"AimNearest\"", "\"AimTallest\""); Assert.NotEqual(good, odd); var (read, unread) = Package.ReadAll([good, odd, "", good]);
        Assert.Equal(2, read.Count); Assert.Equal(good, read[0].ToJson()); Assert.Equal([odd, ""], unread);
    }

    /// <summary>Keys remember a package by name, so two different packages in the game must never share one.</summary>
    [Fact] public void PackagesWithTheSameNameAreTheSame()
    {
        var all = Packages.Starter().Concat(Campaign.All.SelectMany(s => s.Given)).Concat(Campaign.All.SelectMany(s => s.Squads).Select(q => q.Package).OfType<Package>());
        foreach (var g in all.GroupBy(p => p.Name)) Assert.True(g.Select(p => string.Join("|", p.Attack.Concat(p.LeftAlone).Concat(p.Reflexes).Select(RuleText.Describe))).Distinct().Count() == 1, g.Key);
    }

    [Fact] public void TargetPassing()
    {
        var w = Field(); var u = Us(w, 10, 20); var f = w.Spawn(UnitKind.Brawler, 1, new(16, 14)); Send(w, f, OrderKind.Move, new(16, 34)); w.Step(); w.Step(); Assert.True(Fits(w, u, Cond.TargetPassing));
        Send(w, f, OrderKind.Move, new(10.5f, 20)); w.Step(); w.Step(); Assert.False(Fits(w, u, Cond.TargetPassing)); Send(w, f, OrderKind.Hold, default); w.Step(); w.Step(); Assert.False(Fits(w, u, Cond.TargetPassing));
    }

    [Fact] public void GetInFront()
    {
        // It walks past; we end up ahead of it, not behind.
        var w = Field(); var f = w.Spawn(UnitKind.Shieldbearer, 1, new(20, 10)); var u = Us(w, 16, 16, p: Do(R(Act.GetInFront), R(Act.HoldStill))); Send(w, f, OrderKind.Move, new(20, 34)); Run(w, 3);
        Assert.True(u.Pos.Y > f.Pos.Y, $"{u.Pos} {f.Pos}"); Assert.True(Math.Abs(u.Pos.X - f.Pos.X) < 1.5f, $"{u.Pos} {f.Pos}");
    }

    [Fact] public void EveryPieceIsCoveredHere()
    {
        // This only reminds whoever adds a piece to add its test, above or in MoreRuleTests.
        Assert.Equal(48, Enum.GetValues<Cond>().Length); Assert.Equal(40, Enum.GetValues<Act>().Length);
    }

    [Theory, MemberData(nameof(LabTests.DrillIds), MemberType = typeof(LabTests))] public void ADrillIsSolvedWithYourOwnPackageAgainstItsOwnEnemy(string id)
    {
        var d = Drills.All.First(x => x.Id == id); var mine = d.Answer.Clone(); mine.Attack.Add(new(Act.Shoot)); var f = d.Fight(mine); Assert.True(d.Counts(f.Packages));
        // Somebody who follows the hints to the letter ends up with our very answer, and has solved it. Our answer itself stays shut until then.
        var renamed = d.Answer.Clone(); renamed.Name = "My own"; Assert.True(d.Counts(d.Fight(renamed).Packages));
        for (int i = 0; i < f.Packages.Length; i++) if (d.Scenario.Squads[i].Team == 1) { var was = f.Packages[i]; f.Packages[i] = new() { Attack = [new(Act.Shoot), new(Act.Shoot), new(Act.Shoot)] }; Assert.False(d.Counts(f.Packages)); f.Packages[i] = was; }
    }

    [Fact] public void EnemiesWhoGetAwayAreNotCountedAsBeaten()
    {
        var w = Challenges.All.First(x => x.Id == "stop-thief").Build(new Tuning()); var rec = new Recording(); rec.Add(w); int left = 0;
        while (w.Winner < 0) { int away = w.GotAway[1]; w.Step(); rec.Add(w); if (w.GotAway[1] > away && w.Events.All(e => e.Kind is not (EvKind.Hit or EvKind.Blocked))) { left++; Assert.Equal(rec.Frames[^2].Strength1, rec.Frames[^1].Strength1, 2f); } }
        Assert.Equal(1, w.Winner); Assert.True(left > 0); Assert.True(rec.TurningPoint() > 0, "the fight seemed to turn before it began");
    }

    [Fact] public void EditingAPackageDuringASkirmishChangesNeitherTheFightNorItsReplay()
    {
        var mine = Packages.Kite(); mine.Name = "Mine"; var t = new Tuning(); var sc = Skirmish.Make(Level.Sergeant, Opening.Rush); var w = sc.Build(t.Clone()); string State(World x) => string.Join("\n", x.Units.Select(u => $"{u.Id} {u.Kind} {u.Pos} {u.Hp} {u.Package?.Attack.Count}"));
        var plan = Skirmish.ForPlayer()[0].Clone(); plan.Lines.RemoveAll(l => l.Do == PlanAct.SendNew); plan.Lines.Insert(0, new(PlanAct.SendNew) { Make = UnitKind.Rifle, Squad = 1, Package = "Mine" });
        w.Issue(new(0, OrderKind.Idle, [], Plan: plan.With([mine]), StandingOn: true)); while (w.Winner < 0 && w.Tick < 200 * World.Rate && w.Units.Count(u => u.Team == 0 && u.Package?.Name == "Mine") < 3) w.Step();
        Assert.Contains(w.Units, u => u.Team == 0 && u.Package?.Name == "Mine"); string was = State(w); mine.Attack.Clear(); Assert.Equal(was, State(w)); Assert.Equal(was, State(World.Rerun(sc, t, w.Log, w.Tick)));
    }
}
