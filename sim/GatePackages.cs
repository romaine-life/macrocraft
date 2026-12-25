namespace Macrocraft.Sim;

// Packages for fights about a place: one that stays by it, and the enemies who want to get past or to lead you away.
public static partial class Packages
{
    // ---- given to the player

    /// <summary>Holds a place: shoots whoever comes near, stepping to and fro, and never strays from where it was sent.</summary>
    /// <param name="wakes">Left alone, how near an enemy has to come before it is worth a shot.</param>
    public static Package Guard(float leash = 5, float wakes = 6) => new()
    {
        Name = "Guard", Note = "Fights near the spot you left it on, and won't be led away.",
        Attack = { R(Act.BackToSpot, C(Cond.FarFromSpot, leash)), R(Act.AimNearest), V(Act.Chase, 1.5f, C(Cond.Reloading)), V(Act.BackAway, 1.5f, C(Cond.Reloading)), R(Act.Shoot) }, AloneWithin = wakes,
    };
    /// <summary>A Guard on far too long a leash, for the player to fix.</summary>
    public static Package LongLeash() { var p = Guard(20, 12); p.Name = "Long leash"; p.Note = "Walks back once it has strayed too far. How far is too far is up to you."; return p; }
    /// <summary>A Kite that walks where it was told instead of straight back: good for getting home with somebody at your heels, and bad for making them think again about charging.</summary>
    public static Package KeepMoving() => new() { Name = "Keep moving", Note = "Walks on between shots, to wherever you sent it.", Attack = { R(Act.AimWeakest), R(Act.Continue, C(Cond.Reloading)), R(Act.Shoot) } };

    // ---- the enemy's

    /// <summary>Wants to get where it was told to go. It fights only whoever comes close, and walks on when there is room.</summary>
    /// <param name="notice">How near somebody has to be before it stops to fight.</param>
    public static Package Raider(float notice = 3.5f) => new() { Name = "Raider", Note = "Fights whoever is close. Give it room and it makes for the gate instead.", Attack = { R(Act.AimNearest), R(Act.Shoot, C(Cond.EnemyWithin, notice)), R(Act.Continue) } };
    /// <summary>Runs home when somebody comes for it, and waits for them on the way.</summary>
    public static Package ComeAlong() => new() { Name = "Come along", Note = "Runs home when you come for it, and always waits for you to catch up.", Attack = { R(Act.BackToSpot, C(Cond.EnemyWithin, 6.5f)), V(Act.BackAway, 6.5f), V(Act.Chase, 7.5f) }, AloneWithin = 8 };
    /// <summary>Fights everybody it sees. Only when nobody is left does it walk on to where it was told to go.</summary>
    public static Package Marauder() => new() { Name = "Marauder", Note = "Fights everyone it sees. Once nobody is left, it makes for the gate.", Attack = Raider(13).Attack };
    /// <summary>Keeps just out of reach, so that whoever goes after it leaves the road open.</summary>
    public static Package Lure() => new() { Name = "Lure", Note = "Keeps just out of reach, so that whoever goes after it leaves the road open.", Attack = { V(Act.BackAway, 6.5f), V(Act.Chase, 7.5f) }, AloneWithin = 8 };
    /// <summary>A gun that wants to be chased.</summary>
    public static Package FallBack() => new()
    {
        Name = "Fall back", Note = "Shells you from far off, and gives way when you come for it.",
        Attack = { V(Act.BackAway, 7.5f), R(Act.AimNearest), R(Act.ShootStraight) }, AloneWithin = 11.5f,
    };
    /// <summary>Shoots what it can reach and keeps walking when nobody stands up to it.</summary>
    public static Package PushOn() => new() { Name = "Push on", Note = "Shoots what it can reach and walks on when nobody stands up to it.", Attack = { R(Act.AimWeakest), R(Act.Shoot, C(Cond.EnemyWithin, 5)), R(Act.Continue) } };
}
