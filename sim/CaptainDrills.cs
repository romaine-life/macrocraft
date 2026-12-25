namespace Macrocraft.Sim;

// One drill for each flag: the same two armies, and opposite answers.
public static partial class Drills
{
    static List<Drill> Captains() =>
    [
        new("stand-for-a-hound", "Don't run from a hound", "One brawler carries a flag with a hound on it. When you give ground he blows his horn, and they all charge.",
            ["It's the same fight as the ram, with the other flag. Now backing away is what he's waiting for.", "They still have to move between shots, or they reload slowly. Change \"back away\" to \"close in\", to 1.5.", "Below that, add \"spread out\" to 2, also while \"my weapon is reloading\". And change the Aim rule to \"aim at the one with least health\"."],
            S("stand-for-a-hound", "Don't run from a hound", 48, 30, [], Us(UnitKind.Rifle, 11, 9, 15), Foe(UnitKind.Brawler, 8, 34, 15, Packages.Chaser()) with { Captain = Flag.Hound }), new(1),
            P("Keep your distance", "Backs away while reloading.", R(Act.AimNearest), V(Act.BackAway, 5.75f, C(Cond.Reloading)), R(Act.Shoot)),
            P("Give no ground", "Stays put, shuffles apart and shoots the weakest.", R(Act.AimWeakest), V(Act.Chase, 1.5f, C(Cond.Reloading)), V(Act.Spread, 2, C(Cond.Reloading)), R(Act.Shoot))),

        new("back-from-a-ram", "Don't stand for a ram", "This flag has a ram on it. He blows his horn when you stand your ground, and leaves you alone while you back away.",
            ["Watch what your rifles do just before the horn goes up.", "Stay out of reach between shots.", "Back away until 5.75 apart while reloading, above the rule that shoots."],
            S("back-from-a-ram", "Don't stand for a ram", 48, 30, [], Us(UnitKind.Rifle, 11, 9, 15), Foe(UnitKind.Brawler, 8, 34, 15, Packages.Chaser()) with { Captain = Flag.Ram }), new(1),
            P("Give no ground", "Stays put, shuffles apart and shoots the weakest.", R(Act.AimWeakest), V(Act.Chase, 1.5f, C(Cond.Reloading)), V(Act.Spread, 2, C(Cond.Reloading)), R(Act.Shoot)),
            P("Keep your distance", "Backs away while reloading.", R(Act.AimNearest), V(Act.BackAway, 5.75f, C(Cond.Reloading)), R(Act.Shoot))),
    ];
}
