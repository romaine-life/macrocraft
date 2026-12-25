using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>A small exercise that teaches one idea: a fixed fight, a goal, a package that is not good enough, and one that is.</summary>
public sealed record Drill(string Id, string Title, string Idea, string[] Hints, Scenario Scenario, Goal Goal, Package Starter, Package Answer)
{
    public LabFight Fight(Package? p = null) { var f = new LabFight(Scenario, Goal); for (int i = 0; i < f.Packages.Length; i++) if (Taught(i)) f.Packages[i] = p ?? Starter; return f; }
    /// <summary>Friends that bring a package of their own are only there to help.</summary>
    bool Taught(int squad) => Scenario.Squads[squad] is { Team: 0, Package: null };
    /// <summary>Whether a win with these packages solves the drill. Trying other enemies is welcome, but beating an easier one teaches nothing, and neither does taking over the answer.</summary>
    public bool Counts(IReadOnlyList<Package?> used)
    {
        bool own = false; for (int i = 0; i < Scenario.Squads.Count; i++) if (Scenario.Squads[i].Team == 1 && Rules(used[i]) != Rules(Scenario.Squads[i].Package)) return false; else own |= Taught(i) && Rules(used[i]) != Rules(Answer); return own;
        static string Rules(Package? p) { if (p == null) return ""; var c = p.Clone(); c.Name = c.Note = ""; return c.ToJson(); }
    }
}

public static partial class Drills
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Rule T(Act a, UnitKind t, params Condition[] w) => new(a, w) { Type = t };
    static Package P(string name, string note, params Rule[] attack) => new() { Name = name, Note = note, Attack = attack.ToList() };
    static Package Reflex(Package p, params Rule[] r) { p.Reflexes.AddRange(r); return p; }
    static Scenario S(string id, string title, float w, float h, Wall[] walls, params Squad[] squads) => new() { Id = "drill-" + id, Title = title, Width = w, Height = h, Walls = walls, Squads = squads.ToList(), TimeLimit = 90, CanEdit = true };
    static Squad Us(UnitKind k, int n, float x, float y) => new(0, k, n, x, y) { Group = 1 };
    static Squad Foe(UnitKind k, int n, float x, float y, Package? p = null) => new(1, k, n, x, y) { Package = p, Attack = new(8, 13) };

    /// <summary>Share of varied runs a package must pass to count as dependable.</summary>
    public const float Sturdy = 0.8f;
    public static readonly IReadOnlyList<Drill> All = [.. Make(), .. Abilities()];

    static List<Drill> Make() =>
    [
        new("step-back", "Step back between shots", "A rifle that stands still reloads slowly. Moving between shots fixes that and keeps the brawlers off you.",
            ["What should a rifle do while its weapon is reloading?", "Add a rule above the shooting rule: if my weapon is reloading, back away."],
            S("step-back", "Step back between shots", 40, 26, [], Us(UnitKind.Rifle, 8, 10, 13), Foe(UnitKind.Brawler, 5, 28, 13)), new(6),
            P("Stand and shoot", "Shoots the nearest enemy and never moves.", R(Act.AimNearest), R(Act.Shoot)),
            P("Step back", "Backs off while reloading.", R(Act.AimNearest), V(Act.BackAway, 4.5f, C(Cond.Reloading)), R(Act.Shoot))),

        new("catch-kiter", "Catch a unit that keeps backing off", "These rifles back away between shots. If you only shoot, they choose the distance. Close it while you reload.",
            ["Your rifles have nothing to do while they reload.", "Add a rule above the shooting rule: if my weapon is reloading, close in until 2 apart."],
            S("catch-kiter", "Catch a unit that keeps backing off", 44, 26, [], Us(UnitKind.Rifle, 8, 9, 13), Foe(UnitKind.Rifle, 8, 28, 13, Packages.Kite())), new(2),
            P("Stand and shoot", "Shoots the nearest enemy.", R(Act.AimNearest), R(Act.Shoot)),
            P("Close in", "Steps forward while reloading.", R(Act.AimWeakest), V(Act.Chase, 2f, C(Cond.Reloading)), R(Act.Shoot))),

        new("shield-wall", "Get around the shields", "A shield stops most of a shot from the front, but shieldbearers turn slowly. Backing off is not enough in a small arena.",
            ["Blue sparks are blocked shots. Watch how many there are.", "Shoot from behind: circle behind the target first.", "Keep a rule that backs away when one gets very close, or you will be caught while circling."],
            S("shield-wall", "Get around the shields", 26, 16, [], Us(UnitKind.Rifle, 8, 7, 8), Foe(UnitKind.Shieldbearer, 5, 18, 8) with { Attack = new(6, 8) }), new(6),
            P("Step back", "Backs off while reloading.", R(Act.AimNearest), V(Act.BackAway, 4.5f, C(Cond.Reloading)), R(Act.Shoot)),
            P("Get around", "Circles behind before shooting.", R(Act.AimNearest), V(Act.BackAway, 1.5f), R(Act.Flank), R(Act.Shoot))),

        new("dodge-or-hold", "Dodge or hold", "Two lobbers, one each. Theirs aims where you stand until you dodge twice, then it aims where you will dodge to.",
            ["Dodging is a reflex: it can interrupt anything else.", "If you dodge every shell, the third one lands where you dodged to.", "Above the dodge, add a reflex that holds still if their last shell was aimed ahead."],
            S("dodge-or-hold", "Dodge or hold", 44, 26, [], Us(UnitKind.Lobber, 1, 10, 13), Foe(UnitKind.Lobber, 1, 30, 13, Guesser())), new(1),
            Reflex(P("Always dodge", "Dodges every shell.", R(Act.AimNearest), R(Act.ShootStraight)), R(Act.Dodge, C(Cond.ShellComing))),
            Reflex(P("Read the shells", "Dodges until they start aiming ahead.", R(Act.AimNearest), R(Act.ShootStraight)), R(Act.HoldStill, C(Cond.ShellComing), C(Cond.EnemyLedInARow, 1)), R(Act.Dodge, C(Cond.ShellComing)))),

        new("decoy", "Leave the decoy alone", "To your rules a decoy looks like a badly hurt lobber: the best target on the field. It cannot hurt you.",
            ["Which of your rules would pick a decoy?", "Aim at the units that are really shooting."],
            S("decoy", "Leave the decoy alone", 44, 26, [], Us(UnitKind.Rifle, 8, 10, 13), Foe(UnitKind.Decoy, 3, 24, 13), Foe(UnitKind.Rifle, 6, 29, 13)), new(5),
            P("Shoot the weak", "Goes for whoever has least health.", R(Act.AimWeakest), V(Act.Chase, 2.5f, C(Cond.Reloading)), R(Act.Shoot)),
            P("Rifles first", "Ignores the bait.", T(Act.AimType, UnitKind.Rifle), V(Act.Chase, 2.5f, C(Cond.Reloading)), R(Act.Shoot))),

        new("stop-running", "Know when to stop running", "Backing away is safe but slow. Once they are few, stand and finish it.",
            ["Win sooner without losing more.", "Only back away while there are enough of them to be a threat.", "Add 'three or more enemies are within' to the rule that backs away."],
            S("stop-running", "Know when to stop running", 40, 26, [], Us(UnitKind.Rifle, 8, 10, 13), Foe(UnitKind.Brawler, 6, 28, 13)), new(5, 20),
            P("Always running", "Keeps far away the whole time.", R(Act.AimNearest), V(Act.BackAway, 7f), R(Act.Shoot)),
            P("Run, then finish", "Stops backing off when few are left.", R(Act.AimNearest), V(Act.BackAway, 4.5f, C(Cond.Reloading), C(Cond.EnemiesSeen, 3, null, 10)), V(Act.Chase, 3f, C(Cond.Reloading)), R(Act.Shoot))),

        new("focus", "Outnumbered: shoot together", "Nine rifles against your eight. A dead rifle stops shooting, a hurt one does not, so put your shots together.",
            ["Everyone shooting whoever is nearest spreads the damage out.", "Change the aim rule so your squad agrees on a target.", "Aiming at what most of the squad aims at works well, with the weakest as the fallback."],
            S("focus", "Outnumbered: shoot together", 44, 26, [], Us(UnitKind.Rifle, 8, 12, 13), Foe(UnitKind.Rifle, 9, 28, 13)), new(1),
            P("Each to their own", "Shoots the nearest, stepping in between shots.", R(Act.AimNearest), V(Act.Chase, 2.5f, C(Cond.Reloading)), R(Act.Shoot)),
            P("Together", "The squad agrees on a target.", R(Act.AimWithSquad), R(Act.AimWeakest), V(Act.Chase, 2.5f, C(Cond.Reloading)), R(Act.Shoot))),

        new("split", "Split against shells", "One shell can hit a whole squad that walks in close together.",
            ["How many of your rifles does one shell hit?", "Spread out on the way in, while your target is still far.", "Once you are close, stop spreading and press the attack."],
            S("split", "Split against shells", 44, 26, [], Us(UnitKind.Rifle, 8, 8, 13), Foe(UnitKind.Lobber, 4, 32, 13, P("Shell them", "Shoots straight at the nearest.", R(Act.AimNearest), R(Act.ShootStraight)))), new(2),
            P("Bunch up", "Everyone walks in together.", R(Act.AimNearest), R(Act.Shoot)),
            P("Spread, then press", "Keeps a gap on the way in, then closes.", R(Act.AimNearest), V(Act.Spread, 2f, C(Cond.TargetBeyond, 5)), V(Act.Chase, 2f, C(Cond.Reloading)), R(Act.Shoot))),
    ];

    /// <summary>Aims straight until it sees two dodges in a row, then aims where the next dodge would go.</summary>
    static Package Guesser() => P("Guesser", "Aims ahead once you have dodged twice.", R(Act.AimNearest), R(Act.ShootAhead, C(Cond.EnemyDodgedInARow, 2)), R(Act.ShootStraight));
}
