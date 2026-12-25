using System.Numerics; using Macrocraft.Sim; using Xunit; using P = Macrocraft.Sim.Packages; using K = Macrocraft.Sim.UnitKind;
/// <summary>A captain of your own: he blows when he is told to, by hand or by a rule, and his men pay for it afterwards.</summary>
public class OwnHornTests
{
    static World Field(Package? p = null, int men = 5, K kind = K.Brawler, float foeAt = 40) => new Scenario { Id = "own", Width = 60, Height = 32, TimeLimit = 200, Squads = [new(0, kind, men, 12, 16) { Group = 1, Package = p, Captain = Flag.Own }, new(1, K.Shieldbearer, 1, foeAt, 16)] }.Build(new Tuning(), 1, 0, q => q.Package);
    static List<Unit> Us(World w) => w.Units.Where(u => u.Team == 0).ToList();
    static void Press(World w) => w.Issue(new(0, OrderKind.Ability, Us(w).Select(u => u.Id).ToArray(), new(30, 16)));
    static void Run(World w, float s) { for (int i = 0; i < s * World.Rate; i++) w.Step(); }
    static int Blown(World w, float s) { int n = 0; for (int i = 0; i < s * World.Rate; i++) { w.Step(); n += w.Events.Count(e => e.Kind == EvKind.HornBlown); } return n; }

    [Fact] public void OnePressMakesTheWholeSquadChargeAndThenWearsItOut()
    {
        var w = Field(); var t = w.T; Assert.All(Us(w), u => Assert.True(w.HornReady(u))); Press(w); Run(w, t.HornLift + .1f); Assert.All(Us(w), u => Assert.True(u.Charge > 0)); Run(w, t.ChargeTime); Assert.All(Us(w), u => { Assert.True(u.Worn > 0); Assert.True(u.Charge <= 0); }); Run(w, t.WornTime); Assert.All(Us(w), u => Assert.True(u.Worn <= 0));
    }
    [Fact] public void HeNeedsHisBreathBackBeforeHeCanBlowAgain()
    {
        var w = Field(); Press(w); Assert.Equal(1, Blown(w, 1)); Press(w); Assert.Equal(0, Blown(w, 3)); Assert.All(Us(w), u => Assert.False(w.HornReady(u))); Run(w, w.T.HornBreath); Assert.All(Us(w), u => Assert.True(w.HornReady(u))); Press(w); Assert.Equal(1, Blown(w, 1));
    }
    [Fact] public void TheHornDiesWithHim()
    {
        var w = Field(); Us(w).Single(u => u.IsCaptain).Hp = 0; Run(w, .1f); Assert.Equal(4, Us(w).Count); Assert.All(Us(w), u => Assert.False(w.HornReady(u))); Press(w); Assert.Equal(0, Blown(w, 2));
    }
    [Fact] public void KillingHimWhileHeLiftsItStopsTheCharge() { var w = Field(); Press(w); Run(w, w.T.HornLift / 2); Us(w).Single(u => u.IsCaptain).Hp = 0; Assert.Equal(0, Blown(w, 2)); Assert.All(Us(w), u => Assert.True(u.Charge <= 0)); }
    [Fact] public void HeNeverBlowsByHimself()
    {
        // Whatever the enemy does near him, standing or giving ground, he waits for a word.
        foreach (var p in new[] { P.HoldTheLine(), P.Kite() })
        {
            var w = new Scenario { Id = "own", Width = 60, Height = 32, TimeLimit = 60, Squads = [new(0, K.Brawler, 8, 20, 16) { Group = 1, Package = P.Encircle(), Captain = Flag.Own }, new(1, K.Rifle, 9, 34, 16) { Package = p, Attack = new(20, 16) }] }.Build(new Tuning(), 1, 0, q => q.Package);
            w.Issue(new(0, OrderKind.Attack, Us(w).Select(u => u.Id).ToArray(), new(34, 16))); Assert.Equal(0, Blown(w, 20));
        }
    }
    [Fact] public void BlowingLeavesTheirOrdersAlone()
    {
        // So a charge can also be used to get past somebody, or away.
        var w = Field(); var ids = Us(w).Select(u => u.Id).ToArray(); w.Issue(new(0, OrderKind.Move, ids, new(30, 4))); Run(w, .5f); Press(w); Run(w, 1); Assert.All(Us(w), u => Assert.Equal(OrderKind.Move, u.Order.Kind)); Assert.Contains(Us(w), u => u.Vel.Length() > u.S.Speed * 1.5f);
    }
    [Fact] public void AnyManCanCallForItByARuleAndOnlyWithSuchACaptain()
    {
        Package p = new() { Name = "Call", Attack = [new(Act.BlowHorn, new Condition(Cond.EnemyWithin, 6)), new(Act.AimNearest), new(Act.Shoot)] };
        var w = Field(p, foeAt: 30); w.Issue(new(0, OrderKind.Attack, Us(w).Select(u => u.Id).ToArray(), new(30, 16))); float near = 99; for (int i = 0; i < 300; i++) { w.Step(); if (w.Events.Any(e => e.Kind == EvKind.HornBlown)) { near = Us(w).Min(u => World.Gap(u, w.Units.First(x => x.Team == 1))); break; } } Assert.InRange(near, 2, 6);
        var none = new Scenario { Id = "own", Width = 60, Height = 32, TimeLimit = 200, Squads = [new(0, K.Brawler, 5, 24, 16) { Group = 1, Package = p }, new(1, K.Shieldbearer, 1, 30, 16)] }.Build(new Tuning(), 1, 0, q => q.Package); Assert.Equal(0, Blown(none, 5)); Assert.Contains(none.Events.Concat(w.Events), _ => true);
    }
    [Fact] public void AJammerStopsTheRuleButNotTheHand()
    {
        Package p = new() { Name = "Call", Attack = [new(Act.BlowHorn)], LeftAlone = [new(Act.BlowHorn)] }; var w = Field(p); foreach (var u in Us(w)) u.Jammed = true; var j = w.Spawn(K.Jammer, 1, new(16, 16)); j.FieldWanted = true; j.Field = 1; Assert.Equal(0, Blown(w, 1)); Press(w); Assert.Equal(1, Blown(w, 1));
    }
    [Fact] public void ReplaysStayExact()
    {
        var s = new Scenario { Id = "own", Width = 48, Height = 32, TimeLimit = 60, Squads = [new(0, K.Brawler, 8, 14, 16) { Group = 1, Package = P.Encircle(), Captain = Flag.Own }, new(1, K.Rifle, 10, 34, 16) { Attack = new(12, 16), Package = P.Kite() }] };
        var w = s.Build(new Tuning()); World? copy = null; (Vector2, float, float, float)[] Now(World x) => x.Units.Select(u => (u.Pos, u.Hp, u.Charge, u.Worn)).ToArray(); w.Issue(new(0, OrderKind.Attack, Us(w).Select(u => u.Id).ToArray(), new(34, 16)));
        for (int i = 0; i < 400 && w.Winner < 0; i++) { if (i == 90) Press(w); w.Step(); if (copy != null) { copy.Step(); Assert.Equal(Now(w), Now(copy)); } else if (w.Units.Any(u => u.Charge > 0)) copy = w.Fork(); } Assert.NotNull(copy); Assert.Equal(Now(w), Now(World.Rerun(s, new Tuning(), w.Log, w.Tick)));
    }
}
