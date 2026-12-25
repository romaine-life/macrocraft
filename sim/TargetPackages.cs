namespace Macrocraft.Sim;

// Packages about whom to go for.
public static partial class Packages
{
    /// <summary>Does what its name says, which is the trouble with it: it goes for the shields while whoever stands behind them shoots. One word in it has to change.</summary>
    public static Package ShieldBreaker() => new()
    {
        Name = "Shield breaker", Note = "Goes for shieldbearers first, whoever else is about.",
        Attack = { T(Act.AimType, UnitKind.Shieldbearer), R(Act.AimNearest), R(Act.Shoot) },
        LeftAlone = { T(Act.AimType, UnitKind.Shieldbearer), R(Act.AimNearest), R(Act.Shoot, C(Cond.EnemyWithin, 6)) },
    };
}
