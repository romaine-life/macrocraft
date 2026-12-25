namespace Macrocraft.Sim;

/// <summary>How rule pieces are grouped and explained when choosing one.</summary>
public static class RuleGuide
{
    public sealed record Piece<T>(T Kind, string Help);
    public sealed record Group<T>(string Name, Piece<T>[] Pieces);
    static Piece<Cond> C(Cond k, string h) => new(k, h);
    static Piece<Act> A(Act k, string h) => new(k, h);

    public static readonly Group<Cond>[] Conditions =
    [
        new("Me", [C(Cond.Reloading, "Between shots."), C(Cond.WeaponReady, "Able to fire right now."), C(Cond.MovedSinceShot, "A rifle that has not moved since its shot reloads slowly."),
            C(Cond.HealthBelow, "Hurt."), C(Cond.HealthAbove, "Still healthy."), C(Cond.TargetedBy, "Enemies that are hitting or shooting at me now."), C(Cond.NearWall, "Little room left to back away.")]),
        new("My target", [C(Cond.TargetWithin, "Close enough."), C(Cond.TargetBeyond, "Too far."), C(Cond.TargetIs, "Only for one kind of unit."), C(Cond.TargetHealthBelow, "Nearly finished."),
            C(Cond.TargetComingAtMe, "Moving toward me, not away."), C(Cond.SurroundedOn, "Friends are already hitting it from several sides."), C(Cond.TargetCrowd, "Does not count the target itself."), C(Cond.TargetClear, "A hook takes the first enemy in its way."), C(Cond.FewerOnTarget, "Stops everybody piling onto one enemy.")]),
        new("Enemies nearby", [C(Cond.EnemyWithin, "At least one is this close."), C(Cond.NoEnemyWithin, "None is this close."), C(Cond.EnemiesSeen, "A crowd."), C(Cond.FewerEnemiesThan, "Only a few left."),
            C(Cond.TheyOutnumber, "Compares fighting strength, not heads."), C(Cond.WeOutnumber, "Compares fighting strength, not heads.")]),
        new("Places", [C(Cond.EnemyNearSpot, "Guards the spot you sent us to, not just ourselves."), C(Cond.FarFromSpot, "A leash. Only counts once I have been there, so I still fight on the way."), C(Cond.EnemyNearBase, "Any of your buildings, however far away I am.")]),
        new("Friends", [C(Cond.AlliesNear, "I am not alone."), C(Cond.FewerAlliesThan, "I have been separated."), C(Cond.FriendWithin, "Somebody to stay close to, or to look after."), C(Cond.FriendAttacked, "Hit a moment ago, or being aimed at."),
            C(Cond.SquadFighting, "Squads are your control groups. Lets one start and the other follow."), C(Cond.NoSquadFighting, "Nobody else is keeping them busy yet.")]),
        new("Charges", [C(Cond.EnemyCharging, "Their horn is up, or they are already running at you."), C(Cond.TargetWorn, "After a charge they are slow for a few seconds. A good moment to hit back.")]),
        new("Their habits", [C(Cond.TheyBackedOff, "They give ground whenever we get close. Standing to fight breaks the row."), C(Cond.TheyChased, "They follow whenever we give ground. Letting us go breaks the row.")]),
        new("Shells", [C(Cond.ShellComing, "A lobber has fired at me or right next to me."), C(Cond.EnemyAimedStraightInARow, "They expect us to hold still."), C(Cond.EnemyLedInARow, "They expect us to dodge."),
            C(Cond.EnemyDodgedInARow, "For lobbers: they dodge what we fire."), C(Cond.EnemyHeldInARow, "For lobbers: they do not dodge.")]),
        new("Hooks", [C(Cond.HookComing, "A harpooner is aiming along a line I stand on."), C(Cond.HooksSpent, "A good moment to go in."), C(Cond.AbilityReady, "For harpooners: the hook is wound in and ready.")]),
        new("Mending", [C(Cond.FriendHurt, "For medics: somebody needs me."), C(Cond.MendingAbove, "For medics: this one will be fine without me.")]),
        new("Time and luck", [C(Cond.FightingFor, "Counts from the first enemy seen."), C(Cond.Chance, "Flipped again for each shot, so you are hard to predict.")]),
    ];

    public static readonly Group<Act>[] Aims =
    [
        new("By distance", [A(Act.AimNearest, "The simplest choice."), A(Act.AimFarthest, "Reaches past the front line.")]),
        new("By health", [A(Act.AimWeakest, "Prefers enemies already in reach."), A(Act.AimFinishable, "Skipped when nobody in reach is that hurt.")]),
        new("By kind", [A(Act.AimType, "Skipped when there are none."), A(Act.AimMostDangerous, "Goes by looks, so a decoy can fool it.")]),
        new("Together", [A(Act.AimAttackers, "Looks after friends nearby. Skipped when nobody is hurting them."), A(Act.AimCrowd, "Whoever has the most enemies standing close to it."), A(Act.AimWithSquad, "Puts the squad's shots on one enemy."), A(Act.AimShared, "Spreads the squad's shots, so none are wasted on somebody already falling.")]),
        new("By place", [A(Act.AimNearSpot, "For guarding a spot."), A(Act.AimNearBase, "For coming home when it is raided.")]),
    ];

    public static readonly Group<Act>[] Actions =
    [
        new("Shoot or strike", [A(Act.Shoot, "Works for every unit."), A(Act.ShootInRange, "Never walks up to anybody. As a reflex, they fire on the way while you steer."), A(Act.ShootStraight, "For lobbers: aims where the target is."), A(Act.ShootAhead, "For lobbers: aims where the target is heading, or would dodge to.")]),
        new("Get closer", [A(Act.Chase, "Skipped once that close."), A(Act.Flank, "Gets behind a shield."), A(Act.Surround, "For brawlers: more sides attacked, more damage.")]),
        new("Get away", [A(Act.BackAway, "Skipped once that far apart."), A(Act.Dodge, "Skipped when no shell is about to hit."), A(Act.Sidestep, "Skipped when no hook is aimed at me."), A(Act.BackToSpot, "The last place you clicked. Skipped once there."), A(Act.BackToStart, "All the way home.")]),
        new("Stay together or apart", [A(Act.BackToSquad, "Puts friends between me and the enemy."), A(Act.Regroup, "Skipped once everyone is close."), A(Act.Spread, "So one shell cannot hit us all.")]),
        new("Abilities", [A(Act.ThrowHook, "Hits whoever is still standing there when it lands."), A(Act.ThrowHookAhead, "For targets on the move."), A(Act.LightFuse, "For kegs: go off in a moment, without touching anyone."), A(Act.RaiseField, "For jammers: packages stop working inside it, for both sides. Skipped once it is up."), A(Act.LowerField, "For jammers: walk at full speed again.")]),
        new("Mend", [A(Act.MendWorst, "Changes its mind a lot, and each change starts the beam weak again."), A(Act.MendSame, "The beam grows stronger the longer it stays on one friend."), A(Act.MendNearest, "Less walking about."), A(Act.MendType, "Hurt worst first, but only that kind.")]),
        new("Wait", [A(Act.HoldStill, "Do nothing for now."), A(Act.Continue, "Carry on with the last order.")]),
    ];

    /// <summary>Pieces that only do something for certain units. All the others suit everybody.</summary>
    static readonly Dictionary<Act, UnitKind[]> ActsFor = new()
    {
        [Act.ShootStraight] = [UnitKind.Lobber], [Act.ShootAhead] = [UnitKind.Lobber], [Act.ThrowHook] = [UnitKind.Harpooner], [Act.ThrowHookAhead] = [UnitKind.Harpooner], [Act.LightFuse] = [UnitKind.Keg], [Act.RaiseField] = [UnitKind.Jammer], [Act.LowerField] = [UnitKind.Jammer],
        [Act.MendWorst] = [UnitKind.Medic], [Act.MendSame] = [UnitKind.Medic], [Act.MendNearest] = [UnitKind.Medic], [Act.MendType] = [UnitKind.Medic],
    };
    static readonly Dictionary<Cond, UnitKind[]> CondsFor = new()
    {
        [Cond.EnemyDodgedInARow] = [UnitKind.Lobber], [Cond.EnemyHeldInARow] = [UnitKind.Lobber], [Cond.AbilityReady] = [UnitKind.Harpooner], [Cond.TargetClear] = [UnitKind.Harpooner], [Cond.FriendHurt] = [UnitKind.Medic], [Cond.MendingAbove] = [UnitKind.Medic], [Cond.MovedSinceShot] = [UnitKind.Rifle],
    };
    /// <summary>Whether a piece can matter to a kind of unit. Without a kind, every piece does.</summary>
    public static bool Suits(UnitKind? k, Act a) => k is not { } u || !ActsFor.TryGetValue(a, out var only) || only.Contains(u);
    public static bool Suits(UnitKind? k, Cond c) => k is not { } u || !CondsFor.TryGetValue(c, out var only) || only.Contains(u);

    /// <summary>Pieces for special plans. A list of choices keeps them back until everything is asked for, so the usual ones are easy to find.</summary>
    static readonly Cond[] SpecialConds = [Cond.FewerOnTarget, Cond.TargetCrowd, Cond.SurroundedOn, Cond.NearWall, Cond.FewerAlliesThan, Cond.FewerEnemiesThan, Cond.EnemyNearBase, Cond.TheyBackedOff, Cond.TheyChased, Cond.SquadFighting, Cond.NoSquadFighting];
    static readonly Act[] SpecialActs = [Act.AimCrowd, Act.AimShared, Act.AimNearSpot, Act.AimNearBase];
    public static bool Usual(Act a) => !SpecialActs.Contains(a);
    public static bool Usual(Cond c) => !SpecialConds.Contains(c);

    /// <summary>A new piece with sensible starting numbers.</summary>
    public static Condition New(Cond k) { var i = RuleText.Conds[k]; return new(k, i.Default, k == Cond.TargetIs ? UnitKind.Brawler : k is Cond.FriendWithin or Cond.FriendAttacked ? UnitKind.Lobber : null, i.WithinDefault); }
    public static Rule New(Act a) => new(a) { Value = RuleText.Acts[a].Default, Type = a is Act.AimType or Act.AimAttackers ? UnitKind.Lobber : a == Act.MendType ? UnitKind.Brawler : null };
    /// <summary>Kinds a rule can name. A decoy is left out because it passes for a lobber.</summary>
    public static readonly UnitKind[] Kinds = [UnitKind.Rifle, UnitKind.Brawler, UnitKind.Lobber, UnitKind.Runner, UnitKind.Shieldbearer, UnitKind.Keg, UnitKind.Harpooner, UnitKind.Medic, UnitKind.Jammer, UnitKind.Worker, UnitKind.Depot, UnitKind.Barracks];

    public static string PartTitle(Part p) => p switch { Part.Attack => "Attack", Part.LeftAlone => "Left alone", _ => "Reflexes" };
    public static string PartHelp(Part p) => p switch
    {
        Part.Attack => "What the unit does when you tell it to attack.",
        Part.LeftAlone => "What it does when it has no orders and sees an enemy.",
        _ => "Checked first, always, even while you are moving the unit yourself. Leave empty to stay in full control.",
    };
}
