namespace Macrocraft.Sim;

/// <summary>Packages built on places, friends, habits and other squads: one plain idea each, to use as it is or to take apart.</summary>
public static partial class Packages
{
    static Rule Keep(float seconds, Rule r) { r.For = seconds; return r; }

    /// <summary>The player steers and the package shoots. The reflex is the point of it; the Attack rules are a Kite for when the player lets go.</summary>
    public static Package FireAsYouGo()
    {
        var p = Kite(); p.Name = "Fire as you go"; p.Note = "You steer, they shoot. Right-click to walk, and they fire on the way.";
        p.Reflexes.Add(R(Act.ShootInRange, C(Cond.WeaponReady))); return p;
    }

    /// <summary>If anything comes near my base or my spot, drop everything and deal with it.</summary>
    public static Package StandGuard() => Both("Stand guard", "Deals with whoever comes near your base or the spot you sent it to, then goes back there.",
        R(Act.AimNearBase, C(Cond.EnemyNearBase, 10)), R(Act.AimNearSpot), R(Act.Shoot, C(Cond.EnemyNearBase, 10)), R(Act.Shoot, C(Cond.EnemyNearSpot, 8)), R(Act.ShootInRange), R(Act.BackToSpot));

    /// <summary>If they have backed off three times, stop chasing.</summary>
    public static Package NotFooled() => Both("Not falling for it", "Stops chasing enemies who keep backing away, and goes back to where you sent it.",
        R(Act.AimNearest), Keep(4, R(Act.BackToSpot, C(Cond.TheyBackedOff, 3))), R(Act.Shoot));

    /// <summary>When hurt, get out and stay out for a few seconds.</summary>
    public static Package CatchBreath() => Both("Catch your breath", "When hurt and pressed, gets out and stays out for a few seconds.",
        R(Act.AimNearest), Keep(3, V(Act.BackAway, 8, C(Cond.HealthBelow, 50), C(Cond.EnemyWithin, 2.5f))), V(Act.BackAway, 4.5f, C(Cond.Reloading)), R(Act.Shoot));

    /// <summary>The second squad waits until the first is fighting, then goes round the side.</summary>
    public static Package SecondWave() => Both("Second wave", "Waits until another of your squads is fighting, then goes round behind them.",
        T(Act.AimType, UnitKind.Rifle), R(Act.AimNearest), R(Act.HoldStill, C(Cond.NoSquadFighting), C(Cond.NoEnemyWithin, 5)), R(Act.Shoot, C(Cond.TargetWithin, 1.5f)), R(Act.Flank), R(Act.Shoot));

    /// <summary>Kill whoever is hitting my lobbers. The rest is Press.</summary>
    public static Package Bodyguard()
    {
        var p = Press(); p.Name = "Bodyguard"; p.Note = "Turns on whoever attacks your lobbers, and presses forward otherwise."; p.Attack.Insert(0, T(Act.AimAttackers, UnitKind.Lobber));
        p.LeftAlone.Insert(0, T(Act.AimAttackers, UnitKind.Lobber)); p.LeftAlone.Insert(1, R(Act.Shoot, C(Cond.FriendAttacked, 14, UnitKind.Lobber))); return p;
    }

    /// <summary>No more than four of us on one target.</summary>
    public static Package ShareThemOut() => Both("Share them out", "Never more than four on the same enemy, so no shots go to waste.",
        V(Act.AimShared, 4), R(Act.AimNearest), V(Act.BackAway, 4.5f, C(Cond.Reloading)), R(Act.Shoot));

    /// <summary>The packages above that answer one idea each, for the player's list.</summary>
    public static List<Package> IdeasShipped() => new() { StandGuard(), NotFooled(), CatchBreath(), SecondWave(), Bodyguard(), ShareThemOut() };
}
