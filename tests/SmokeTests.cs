using System.Numerics; using Macrocraft.Sim; using Xunit;
public class CoreTests
{
    static World Duel(Package? p, int rifles = 8, int brawlers = 6)
    {
        var s = new Scenario { Squads = { new(0, UnitKind.Rifle, rifles, 14, 15) { Package = p, Attack = new(34, 15) }, new(1, UnitKind.Brawler, brawlers, 34, 15) { Attack = new(12, 15) } } };
        return s.Build(new Tuning());
    }
    static World Play(World w) { while (w.Winner < 0) w.Step(); return w; }

    [Fact] public void KiteTurnsALostFight() { Assert.Equal(1, Play(Duel(null)).Winner); Assert.Equal(0, Play(Duel(Packages.Kite())).Winner); }

    [Fact] public void SameFightSameResult()
    {
        var a = Play(Duel(Packages.Kite())); var b = Play(Duel(Packages.Kite()));
        Assert.Equal(a.Tick, b.Tick); Assert.Equal(a.Units.Select(u => (u.Id, u.Pos, u.Hp)), b.Units.Select(u => (u.Id, u.Pos, u.Hp)));
    }

    [Fact] public void MoveOrderIsObeyedUnlessAReflexSaysOtherwise()
    {
        var w = Duel(Packages.Kite()); var u = w.Units.First(x => x.Team == 0);
        w.Issue(new(0, OrderKind.Move, [u.Id], new(5, 5))); for (int i = 0; i < 200; i++) w.Step();
        Assert.True(Vector2.Distance(u.Pos, new(5, 5)) < 1f);
        Assert.Equal(99, u.MovedSinceShot, 40f); // never stopped to shoot
    }

    [Fact] public void DirectOrderCancelsAShotAtOnce()
    {
        var w = Duel(null); while (!w.Units.Any(x => x.Team == 0 && x.Phase == Phase.Windup)) w.Step();
        var u = w.Units.First(x => x.Team == 0 && x.Phase == Phase.Windup); var at = u.Pos;
        w.Issue(new(0, OrderKind.Move, [u.Id], new(2, 2))); w.Step();
        Assert.True(Vector2.Distance(u.Pos, at) > 0.05f);
    }

    [Fact] public void PackagesSurviveSaving()
    {
        foreach (var p in new[] { Packages.Kite(), Packages.Press(), Packages.Encircle() }) Assert.Equal(p.ToJson(), Package.FromJson(p.ToJson()).ToJson());
    }

    [Fact] public void EveryRulePieceHasWords()
    {
        foreach (var c in Enum.GetValues<Cond>()) Assert.True(RuleText.Conds.ContainsKey(c), c.ToString());
        foreach (var a in Enum.GetValues<Act>()) Assert.True(RuleText.Acts.ContainsKey(a), a.ToString());
    }

    [Fact] public void UnitsWalkAroundWalls()
    {
        var s = new Scenario { Walls = [new(20, 0, 2, 24)], Squads = { new(0, UnitKind.Rifle, 6, 10, 8), new(1, UnitKind.Depot, 1, 44, 28) } };
        var w = s.Build(new Tuning()); var ids = w.Units.Where(u => u.Team == 0).Select(u => u.Id).ToArray();
        w.Issue(new(0, OrderKind.Move, ids, new(32, 8))); for (int i = 0; i < 900; i++) w.Step();
        Assert.All(w.Units.Where(u => u.Team == 0), u => Assert.True(Vector2.Distance(u.Pos, new(32, 8)) < 3.5f, u.Pos.ToString()));
    }
}
