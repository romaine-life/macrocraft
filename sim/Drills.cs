using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>A small exercise that teaches one idea: a fixed fight, a goal, a package that is not good enough, and one that is.</summary>
public sealed record Drill(string Id, string Title, string Idea, string[] Hints, Scenario Scenario, Goal Goal, Package Starter, Package Answer)
{
    public LabFight Fight(Package? p = null) { var f = new LabFight(Scenario, Goal); for (int i = 0; i < f.Packages.Length; i++) if (Taught(i)) f.Packages[i] = p ?? Starter; return f; }
    /// <summary>The rule whose number is the whole exercise, in the first drills. Their starting package has the rule already, with a bad number in it.</summary>
    public (Part Part, int Rule)? Knob { get; init; }
    /// <summary>What solving it adds to the player's packages.</summary>
    public Package[] Prizes => Drills.Rewards.TryGetValue(Id, out var more) ? [Answer, more] : [Answer];
    /// <summary>Friends that bring a package of their own are only there to help.</summary>
    bool Taught(int squad) => Scenario.Squads[squad] is { Team: 0, Package: null };
    /// <summary>
    /// Whether a win with these packages solves the drill. Trying other enemies is welcome, but beating an easier one teaches nothing. A package that
    /// comes out exactly like our answer counts, because nobody can read that answer or take it over before the drill is solved.
    /// </summary>
    public bool Counts(IReadOnlyList<Package?> used)
    {
        for (int i = 0; i < Scenario.Squads.Count; i++) if (Scenario.Squads[i].Team == 1 && Rules(used[i]) != Rules(Scenario.Squads[i].Package)) return false; return true;
        static string Rules(Package? p) { if (p == null) return ""; var c = p.Clone(); c.Name = c.Note = ""; return c.ToJson(); }
    }
    /// <summary>Whether a package that met the goal from this many of the hundred starts has solved the drill.</summary>
    public bool Solved(int pass, IReadOnlyList<Package?> used) => pass >= Drills.Enough && Counts(used);
    /// <summary>How many rules the answer needs. Fewer is something to brag about.</summary>
    public int Par => Size(Answer);
    static int Size(Package p) => Enum.GetValues<Part>().Sum(x => p[x].Count(r => r.On));
    /// <summary>How many rules the packages the player wrote have between them, each package counted once.</summary>
    public int Used(IReadOnlyList<Package?> used) => Enumerable.Range(0, Scenario.Squads.Count).Where(Taught).Select(i => used[i]).OfType<Package>().DistinctBy(p => p.ToJson()).Sum(Size);
    /// <summary>What to try next once a package is dependable: the same with fewer rules.</summary>
    public string Leaner(int rules) => rules > Par ? $"You used {rules} rules. {Par} are enough." : rules == Par ? $"With {rules} rules, as few as the answer." : $"With only {rules} {(rules == 1 ? "rule" : "rules")}, fewer than the answer.";
    /// <summary>The same fight without the package, for the player to give every order.</summary>
    public Scenario ByHand() => new() { Id = "hand-" + Id, Title = Title, Brief = (Scenario.Squads.Where((_, i) => Taught(i)).Any(q => MyHands.Sees(q.Kind)) ? "Show me what they should do. It runs at half speed, and clumsy is fine. Afterwards I write down what I saw as a package." : "No package this time, so every order is yours. It runs at half speed.") + $" Goal: {Goal.Words}", Width = Scenario.Width, Height = Scenario.Height, Walls = Scenario.Walls, TimeLimit = Scenario.TimeLimit, Squads = Scenario.Squads.Select((s, i) => s.Team == 0 && s.Group == 0 ? s with { Group = i + 1 } : s).ToList() };
}

public static partial class Drills
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Rule T(Act a, UnitKind t, params Condition[] w) => new(a, w) { Type = t };
    static Package P(string name, string note, params Rule[] attack) => new() { Name = name, Note = note, Attack = attack.ToList(), AloneWithin = Package.UsualAlone };
    static Package Reflex(Package p, params Rule[] r) { p.Reflexes.AddRange(r); return p; }
    static Scenario S(string id, string title, float w, float h, Wall[] walls, params Squad[] squads) => new() { Id = "drill-" + id, Title = title, Width = w, Height = h, Walls = walls, Squads = squads.ToList(), TimeLimit = 90, CanEdit = true };
    static Squad Us(UnitKind k, int n, float x, float y) => new(0, k, n, x, y) { Group = 1 };
    static Squad Foe(UnitKind k, int n, float x, float y, Package? p = null) => new(1, k, n, x, y) { Package = p, Attack = new(8, 13) };

    /// <summary>Share of varied runs a package must pass to count as dependable.</summary>
    public const float Sturdy = 0.8f;
    /// <summary>The same share of the hundred starts the lab plays. One lucky run solves nothing.</summary>
    public const int Enough = (int)(Sturdy * 100);
    /// <summary>The next drill that isn't solved yet. After the last one it looks from the front again, and there is none once all are solved.</summary>
    public static Drill? After(Drill d, ICollection<string> solved) { int at = All.ToList().IndexOf(d); return All.Skip(at + 1).Concat(All.Take(Math.Max(0, at))).FirstOrDefault(x => !solved.Contains(x.Id)); }
    /// <summary>What the drills are about, in the order they are best taken.</summary>
    public static readonly (string Title, string Note, string[] Ids)[] Chapters =
    [
        ("Distance", "How far to stand, and who gets to choose.", ["step-back", "catch-kiter", "shield-wall", "cannot-outrun"]),
        ("Choosing", "Whom to shoot, whom to run from, and when to wait.", ["decoy", "focus", "fight-or-run", "wait-for-the-rest"]),
        ("Together", "Where everyone stands matters more than how hard they hit.", ["every-side", "kegs-apart", "split", "lead-them-on"]),
        ("Reading them", "Watch what they do, then do what beats it.", ["step-aside", "dodge-or-hold", "back-from-a-ram", "stand-for-a-hound"]),
        ("Specialists", "Units with a trick of their own.", ["past-the-shield", "one-patient", "lights-out"]),
    ];
    static List<Drill> Sorted() { var all = Make().Concat(Abilities()).Concat(Captains()).ToList(); var order = Chapters.SelectMany(c => c.Ids).ToList(); return all.OrderBy(d => order.IndexOf(d.Id) is var i and >= 0 ? i : 999).ToList(); }
    public static readonly IReadOnlyList<Drill> All = Sorted();

    static List<Drill> Make() =>
    [
        // The first three have their rule already, with a bad number in it, so the first thing anybody does here is drag.
        new("step-back", "Step back between shots", "A rifle that stands still reloads slowly. Moving between shots fixes that and keeps the brawlers off you. Your rifles know this, but they wait far too long.",
            ["The brawlers only hit what is right next to them. When should your rifles start to back off?", "A bigger number means they back off sooner.", "Try a distance of about 4.5: too far for them to hit you, near enough to keep shooting."],
            S("step-back", "Step back between shots", 40, 26, [], Us(UnitKind.Rifle, 8, 10, 13), Foe(UnitKind.Brawler, 5, 28, 13)), new(6, 30),
            P("First steps", "Backs off while reloading, but only at the last moment.", R(Act.AimNearest), V(Act.BackAway, 1, C(Cond.Reloading)), R(Act.Shoot)),
            P("Step back", "Backs off while reloading.", R(Act.AimNearest), V(Act.BackAway, 4.5f, C(Cond.Reloading)), R(Act.Shoot))) { Knob = (Part.Attack, 1) },

        new("catch-kiter", "Catch a unit that keeps backing off", "These rifles back away between shots, so they choose the distance and it drags on. Yours close in while they reload, but only on somebody very far away.",
            ["Watch the gap between the two lines. Who decides how wide it is?", "Your rifles only close in on somebody farther away than this number, and nobody ever is. Bring it down.", "Their own number is 4.5: when you are closer than that, they give way. Get inside it, to about 4."],
            S("catch-kiter", "Catch a unit that keeps backing off", 44, 26, [], Us(UnitKind.Rifle, 9, 12.5f, 13), Foe(UnitKind.Rifle, 8, 31.5f, 13, Packages.Kite())), new(4, 12),
            P("Follow them", "Closes in while reloading, but only on somebody very far away.", R(Act.AimNearest), V(Act.Chase, 12, C(Cond.Reloading)), R(Act.Shoot)),
            P("Close in", "Steps forward while reloading.", R(Act.AimNearest), V(Act.Chase, 4, C(Cond.Reloading)), R(Act.Shoot))) { Knob = (Part.Attack, 1) },

        new("shield-wall", "Get around the shields", "A shield stops most of a shot from the front, but shieldbearers turn slowly. Your rifles walk round behind them whenever they aren't backing away.",
            ["Blue sparks are blocked shots. Watch how many there are.", "Your rifles hardly ever get round, because they are busy backing away. What was right against brawlers is far too much here.", "Bring the number down to about 1.5."],
            S("shield-wall", "Get around the shields", 26, 16, [], Us(UnitKind.Rifle, 8, 7, 8), Foe(UnitKind.Shieldbearer, 5, 18, 8) with { Attack = new(6, 8) }), new(6),
            P("Round the back", "Goes round behind them when it isn't backing away.", R(Act.AimNearest), V(Act.BackAway, 4.5f), R(Act.Flank), R(Act.Shoot)),
            P("Get around", "Backs away only from what is right next to it, and circles behind.", R(Act.AimNearest), V(Act.BackAway, 1.5f), R(Act.Flank), R(Act.Shoot))) { Knob = (Part.Attack, 1) },

        new("dodge-or-hold", "Dodge or hold", "Two lobbers, one each. Theirs aims where you stand until you dodge twice, then it aims where you will dodge to.",
            ["Dodging is a reflex: it can interrupt anything else.", "If you dodge every shell, the third one lands where you dodged to.", "Above the dodge, add the reflex \"hold still\" with two conditions: \"a shell is coming at me\", and \"their last 2 shells were aimed ahead\", brought down to 1."],
            S("dodge-or-hold", "Dodge or hold", 44, 26, [], Us(UnitKind.Lobber, 1, 10, 13), Foe(UnitKind.Lobber, 1, 30, 13, Guesser())), new(1),
            Reflex(P("Dodge them all", "Shoots straight, and dodges every shell.", R(Act.AimNearest), R(Act.ShootStraight)), R(Act.Dodge, C(Cond.ShellComing))),
            Reflex(P("Read the shells", "Dodges until they start aiming ahead.", R(Act.AimNearest), R(Act.ShootStraight)), R(Act.HoldStill, C(Cond.ShellComing), C(Cond.EnemyLedInARow, 1)), R(Act.Dodge, C(Cond.ShellComing)))),

        new("decoy", "Leave the decoy alone", "To your rules a decoy looks like a badly hurt lobber: the best target on the field. It cannot hurt you.",
            ["Which of your rules would pick a decoy?", "Aim at the units that are really shooting.", "Change the Aim rule to \"aim at one kind first\", and choose rifles."],
            S("decoy", "Leave the decoy alone", 44, 26, [], Us(UnitKind.Rifle, 8, 10, 13), Foe(UnitKind.Decoy, 3, 24, 13), Foe(UnitKind.Rifle, 6, 29, 13)), new(5),
            P("Shoot the weak", "Goes for whoever has least health.", R(Act.AimWeakest), V(Act.Chase, 2.5f, C(Cond.Reloading)), R(Act.Shoot)),
            P("Rifles first", "Ignores the bait.", T(Act.AimType, UnitKind.Rifle), V(Act.Chase, 2.5f, C(Cond.Reloading)), R(Act.Shoot))),

        new("cannot-outrun", "Some you cannot outrun", "Runners are faster than you, and hit much harder when you turn your back on them. Stepping away is just what they want.",
            ["Watch who the runners are hitting: whoever is walking away.", "You still have to move between shots, or you reload slowly. Just not away from them.", "Take out \"back away\", and add the Do rule \"close in\" with the condition \"my weapon is reloading\". Set its distance to 0."],
            S("cannot-outrun", "Some you cannot outrun", 40, 26, [], Us(UnitKind.Rifle, 10, 10, 13), Foe(UnitKind.Runner, 12, 30, 13)), new(5),
            P("Step back", "Backs off while reloading.", R(Act.AimNearest), V(Act.BackAway, 4.5f, C(Cond.Reloading)), R(Act.Shoot)),
            P("Step in", "Steps toward them while reloading.", R(Act.AimNearest), V(Act.Chase, 0, C(Cond.Reloading)), R(Act.Shoot))),

        new("fight-or-run", "Fight some, run from others", "Runners first, then brawlers. You cannot outrun a runner, and you should not stand next to a brawler. One package has to handle both.",
            ["Which of the two can you outrun?", "Step back from brawlers only: give that rule the condition \"any enemy is closer than\", then click \"any enemy\" and choose brawlers.", "For everyone else, put \"close in\" below it, with the condition \"my weapon is reloading\" and a distance of 0."],
            S("fight-or-run", "Fight some, run from others", 40, 26, [], Us(UnitKind.Rifle, 9, 10, 13), Foe(UnitKind.Runner, 10, 30, 13), Foe(UnitKind.Brawler, 4, 34, 13) with { At = 10 }), new(4),
            P("Step back", "Backs off from everyone while reloading.", R(Act.AimNearest), V(Act.BackAway, 4.5f, C(Cond.Reloading)), R(Act.Shoot)),
            P("Know who it is", "Backs off from brawlers, and closes in on the rest.", R(Act.AimNearest), V(Act.BackAway, 4.5f, C(Cond.Reloading), C(Cond.EnemyWithin, 4.5f, UnitKind.Brawler)), V(Act.Chase, 0, C(Cond.Reloading)), R(Act.Shoot))),

        new("wait-for-the-rest", "Wait for the rest", "Half of your brawlers come late. Five against seven is a bad fight, and ten against seven is a good one. Give ground until everyone is here.",
            ["Your first five have to notice that they are too few.", "Add the Do rule \"back away\" and move it to the top. Give it the condition \"they are at least 1.5 times as strong\".", "Seven against five is less than 1.5 times as strong, so your brawlers still think they can win. Turn the 1.5 in \"they are at least 1.5 times as strong\" down to 1.2."],
            S("wait-for-the-rest", "Wait for the rest", 48, 26, [], Us(UnitKind.Brawler, 5, 18, 13), Us(UnitKind.Brawler, 5, 5, 9) with { At = 8 }, Foe(UnitKind.Brawler, 7, 40, 13, Packages.Chaser())), new(5),
            P("Rush in", "Hits whoever is nearest.", R(Act.AimNearest), R(Act.Shoot)),
            P("Not without the others", "Gives ground while they are stronger.", R(Act.AimNearest), V(Act.BackAway, 6, C(Cond.TheyOutnumber, 1.2f, null, 9)), R(Act.Shoot))),

        new("every-side", "Take every side", "A shield only faces one way, and brawlers hit harder the more sides they attack from. Six of yours against four shields.",
            ["Watch where your brawlers stand. How many are hitting the front of a shield?", "Change \"move in and attack\" to \"take a free side\", so nobody stands where a friend already is.", "Sides only add up if you are all on the same one. Put the Aim rule \"aim where my squad aims\" at the top."],
            S("every-side", "Take every side", 40, 26, [], Us(UnitKind.Brawler, 6, 10, 13), Foe(UnitKind.Shieldbearer, 4, 28, 13, Packages.Chaser())), new(3),
            P("Rush in", "Hits whoever is nearest.", R(Act.AimNearest), R(Act.Shoot)),
            P("Every side", "One target, attacked from all around.", R(Act.AimWithSquad), R(Act.AimNearest), R(Act.Surround))),

        new("lead-them-on", "Lead them on", "Brawlers run at whoever is nearest. That is a habit, and you can use it: your decoys are quicker than they are.",
            ["Whom do the brawlers run after? It should never be your rifles.", "A decoy helps by being chased, not by being hit. Give it the Do rule \"back away\", and move that rule above \"close in\".", "Stay just out of reach. Back away when an enemy is closer than 2, and close in when your target is farther than 3."],
            S("lead-them-on", "Lead them on", 44, 26, [], Us(UnitKind.Decoy, 4, 14, 9), Us(UnitKind.Rifle, 5, 8, 13) with { Package = Packages.Kite(), Group = 2 }, Foe(UnitKind.Brawler, 6, 32, 13, Packages.Chaser())), new(5),
            P("Walk right up", "Goes and stands next to the nearest enemy.", R(Act.AimNearest), V(Act.Chase, 0)),
            P("Just ahead of them", "Stays near enough to be chased and too far to be hit.", R(Act.AimNearest), V(Act.BackAway, 2), V(Act.Chase, 3))),

        new("focus", "Outnumbered: shoot together", "Nine rifles against your eight. A dead rifle stops shooting, a hurt one does not, so put your shots together.",
            ["Everyone shooting whoever is nearest spreads the damage out.", "Change the aim rule so your squad agrees on a target.", "Add \"aim where my squad aims\" at the top, and keep a rule below it for the first shot, such as the one with least health."],
            S("focus", "Outnumbered: shoot together", 44, 26, [], Us(UnitKind.Rifle, 8, 12, 13) with { PerRow = 8 }, Foe(UnitKind.Rifle, 9, 28, 13) with { PerRow = 8 }), new(1),
            P("Each to their own", "Shoots the nearest, stepping in between shots.", R(Act.AimNearest), V(Act.Chase, 2.5f, C(Cond.Reloading)), R(Act.Shoot)),
            P("Together", "The squad agrees on a target.", R(Act.AimWithSquad), R(Act.AimWeakest), V(Act.Chase, 2.5f, C(Cond.Reloading)), R(Act.Shoot))),

        new("split", "Split against shells", "One shell can hit a whole squad that walks in close together.",
            ["How many of your rifles does one shell hit?", "Spread out on the way in, while your target is still far.", "Let them spread out only while \"my target is farther than 5\". Below that, add \"close in\" to 2 with the condition \"my weapon is reloading\", so they press on together at the end."],
            S("split", "Split against shells", 44, 26, [], Us(UnitKind.Rifle, 8, 8, 13), Foe(UnitKind.Lobber, 4, 32, 13, P("Shell them", "Shoots straight at the nearest.", R(Act.AimNearest), R(Act.ShootStraight)))), new(2),
            P("Bunch up", "Everyone walks in together.", R(Act.AimNearest), R(Act.Shoot)),
            P("Spread, then press", "Keeps a gap on the way in, then closes.", R(Act.AimNearest), V(Act.Spread, 2f, C(Cond.TargetBeyond, 5)), V(Act.Chase, 2f, C(Cond.Reloading)), R(Act.Shoot))),
    ];

    /// <summary>Aims straight until it sees two dodges in a row, then aims where the next dodge would go.</summary>
    static Package Guesser() => P("Second guesser", "Aims ahead once you have dodged twice.", R(Act.AimNearest), R(Act.ShootAhead, C(Cond.EnemyDodgedInARow, 2)), R(Act.ShootStraight));
}
