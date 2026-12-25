namespace Macrocraft.Sim;

// One drill for each unit with an ability, and one for the rifles facing hooks. The squad to be edited comes first; friends that bring their own package keep it.
public static partial class Drills
{
    static List<Drill> Abilities() =>
    [
        new("step-aside", "Step out of a hook's path", "A harpooner shows its line for a moment before it throws. Step off that line in time and it catches nothing.",
            ["Watch for the pale line that appears before each throw.", "Stepping aside is a reflex: it can interrupt anything else.", "Add a reflex: if a hook is aimed at me, step out of the hook's path."],
            S("step-aside", "Step out of a hook's path", 44, 26, [], Us(UnitKind.Rifle, 7, 9, 13), Foe(UnitKind.Harpooner, 5, 30, 13, Packages.HookAndHaul())), new(1),
            P("Step back", "Backs off while reloading, hook or no hook.", R(Act.AimNearest), V(Act.BackAway, 4.5f, C(Cond.Reloading)), R(Act.Shoot)),
            Reflex(P("Step aside", "Backs off while reloading, and gets out of the way of hooks.", R(Act.AimNearest), V(Act.BackAway, 4.5f, C(Cond.Reloading)), R(Act.Shoot)), R(Act.Sidestep, C(Cond.HookComing)))),

        new("past-the-shield", "Throw past the shield", "A hook catches the first enemy on its line, a shield stops it, and a miss costs you five seconds.",
            ["Watch where your first hooks go.", "The shieldbearer is always nearest. Aim at the rifles first.", "Only throw when nobody stands between you and your target."],
            S("past-the-shield", "Throw past the shield", 44, 26, [], Us(UnitKind.Harpooner, 6, 9, 13), Foe(UnitKind.Shieldbearer, 1, 27, 12.25f, Packages.Chaser()), Foe(UnitKind.Rifle, 6, 31, 13, Packages.Kite())), new(1),
            P("Throw at the nearest", "Throws whenever the hook is ready.", R(Act.AimNearest), R(Act.ThrowHook), R(Act.Shoot)),
            P("Pick the catch", "Waits for a clear line to a rifle.", T(Act.AimType, UnitKind.Rifle), R(Act.ThrowHookAhead, C(Cond.AbilityReady), C(Cond.TargetClear), C(Cond.TargetBeyond, 2)), R(Act.Shoot))),

        new("kegs-apart", "Keep your kegs apart", "Kegs go off when they are hit, and one blast sets off every keg beside it. Ten in a bunch are one big bang in the wrong place.",
            ["Watch how many kegs reach the brawlers.", "Spread out on the way in, while no enemy is close.", "Add the Do rule \"spread out\", then give it the condition \"no enemy is closer than 4\"."],
            S("kegs-apart", "Keep your kegs apart", 44, 26, [], Us(UnitKind.Keg, 10, 9, 13), Foe(UnitKind.Brawler, 5, 32, 13, Packages.Chaser())), new(1),
            P("All together", "Every keg heads for the thickest crowd.", R(Act.AimCrowd), R(Act.Shoot)),
            P("Well apart", "Keeps a gap on the way in, then heads for the crowd.", R(Act.AimCrowd), V(Act.Spread, 1.75f, C(Cond.NoEnemyWithin, 4)), R(Act.Shoot))),

        new("one-patient", "Stay with one friend", "A medic's beam starts weak and grows the longer it stays on the same friend. Switching starts it over.",
            ["The beam gets thicker as it warms up. Watch how often it starts over.", "Keep mending the same friend, and only move on once it is nearly well.", "When you do move on, go to whoever is hurt worst."],
            S("one-patient", "Stay with one friend", 44, 26, [], Us(UnitKind.Medic, 2, 7, 13), Us(UnitKind.Shieldbearer, 3, 11, 13) with { Package = Packages.Chaser(), Group = 2 }, Foe(UnitKind.Brawler, 7, 32, 13, Packages.Chaser())), new(5),
            P("Whoever is nearest", "Mends the closest hurt friend.", R(Act.MendNearest), R(Act.BackToSquad)),
            P("See it through", "Stays with one friend until it is nearly well.", R(Act.BackToSquad, C(Cond.EnemyWithin, 1.25f)), R(Act.MendWorst, C(Cond.MendingAbove, 85)), R(Act.MendSame), R(Act.MendWorst), R(Act.BackToSquad))),

        new("lights-out", "Switch their packages off", "These rifles live by their package: they back away between shots. Inside a jammer's field, nobody's package works.",
            ["The field only helps if the rifles are inside it.", "Your jammer raises its field late and hangs back. Follow closer.", "Raise the field when an enemy is within 9.5, so that it covers them at once, and stay about 3 from your target."],
            S("lights-out", "Switch their packages off", 44, 26, [], Us(UnitKind.Jammer, 1, 9, 13), Us(UnitKind.Shieldbearer, 4, 11, 13) with { Package = Packages.Chaser(), Group = 2 }, Foe(UnitKind.Rifle, 11, 34, 13, Packages.Kite())), new(1),
            P("Hang back", "Raises its field when somebody comes close.", R(Act.RaiseField, C(Cond.EnemyWithin, 4)), V(Act.Chase, 6f)),
            P("In step", "Keeps up with the squad and raises its field in time.", R(Act.RaiseField, C(Cond.EnemyWithin, 9.5f)), V(Act.BackAway, 4, C(Cond.EnemyWithin, 2)), V(Act.Chase, 3))),

        new("name-the-rifles", "Save the horn for the rifles", "This squad has a captain of its own. When he blows his horn they all charge for 3 seconds, and for the 3 seconds after that they can hardly lift their arms. He needs 20 seconds before the next one.",
            ["Watch who they charge at, and who comes after that.", "The horn is spent on three brawlers, and your squad is worn out when the rifles arrive.", "In the first rule, change \"any enemy\" to rifles."],
            S("name-the-rifles", "Save the horn for the rifles", 50, 28, [], Us(UnitKind.Brawler, 9, 10, 14) with { Captain = Flag.Own }, Foe(UnitKind.Brawler, 3, 34, 14, Packages.Chaser()), Foe(UnitKind.Rifle, 8, 42, 14, Packages.Behind()) with { At = 4 }), new(1),
            P("Charge at anyone", "Blows the horn at the first enemy to come close.", R(Act.BlowHorn, C(Cond.EnemyWithin, 4)), R(Act.AimWithSquad), R(Act.AimNearest), R(Act.Surround)),
            P("Charge the rifles", "Keeps the horn until a rifle is close.", R(Act.BlowHorn, C(Cond.EnemyWithin, 4, UnitKind.Rifle)), R(Act.AimWithSquad), R(Act.AimNearest), R(Act.Surround))),
    ];
}
