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

    /// <summary>If anything comes near my base or my spot, or shoots at us from farther off, drop everything and deal with it.</summary>
    public static Package StandGuard() => P("Stand guard", "Deals with whoever comes near your base or the spot you sent it to, or hurts your units there. Then it goes back.", 14,
        R(Act.AimNearBase, C(Cond.EnemyNearBase, 10)), R(Act.AimAttackers), R(Act.AimNearSpot), R(Act.Shoot, C(Cond.EnemyNearBase, 10)), R(Act.Shoot, C(Cond.EnemyNearSpot, 8)), R(Act.Shoot, C(Cond.FriendAttacked, 8)), R(Act.ShootInRange), R(Act.BackToSpot));

    /// <summary>If they have backed off three times, stop chasing. But whoever backs off and shoots does not only lead us on.</summary>
    public static Package NotFooled() => P("Not falling for it", "Stops chasing enemies who only lead it on, and goes back to where you sent it. If they hurt it, it fights.", 14,
        R(Act.AimNearest), R(Act.Shoot, C(Cond.FriendAttacked, 14)), Keep(4, R(Act.BackToSpot, C(Cond.TheyBackedOff, 3))), R(Act.Shoot));

    /// <summary>When hurt, get out and stay out for a few seconds.</summary>
    public static Package CatchBreath() => P("Catch your breath", "When hurt and pressed, gets out and stays out for a few seconds.", 14,
        R(Act.AimNearest), Keep(3, V(Act.BackAway, 8, C(Cond.HealthBelow, 50), C(Cond.EnemyWithin, 2.5f))), V(Act.BackAway, 4.5f, C(Cond.Reloading)), R(Act.Shoot));

    /// <summary>
    /// The second squad leaves the first move to the others, then goes round the side. It has to lie in wait close by: coming from afar, it is too late.
    /// Attacked itself, or with no other squad left, it goes at once.
    /// </summary>
    public static Package SecondWave() => P("Second wave", "Told to attack, it waits until your other squads fight or somebody hits it, then goes round behind the enemy. Put it close by.", 14,
        R(Act.AimNearest), R(Act.HoldStill, C(Cond.NoSquadFighting), C(Cond.NoEnemyWithin, 5)), R(Act.Shoot, C(Cond.TargetWithin, 1.5f)), R(Act.Flank), R(Act.Shoot));

    /// <summary>Kill whoever is hitting my lobbers. The rest is Kite.</summary>
    public static Package Bodyguard() => P("Bodyguard", "Turns on whoever attacks your lobbers. Otherwise it fights like Kite.", 14,
        T(Act.AimAttackers, UnitKind.Lobber), R(Act.AimNearest), V(Act.BackAway, 4.5f, C(Cond.Reloading)), R(Act.Shoot));

    /// <summary>No more than a few of us on one target. Two shells are enough for almost anybody, so it is for lobbers. Rifles gain nothing by it.</summary>
    public static Package ShareThemOut() => P("Share them out", "For lobbers. Never more than two on the same enemy, so fewer shells go to waste.", 14,
        V(Act.AimShared, 2), R(Act.AimNearest), V(Act.BackAway, 6, C(Cond.Reloading)), R(Act.ShootStraight));

    /// <summary>The packages above that answer one idea each, for the player's list.</summary>
    public static List<Package> IdeasShipped() => new() { StandGuard(), NotFooled(), CatchBreath(), SecondWave(), Bodyguard(), ShareThemOut() };
}
