using System.Numerics;
namespace Macrocraft.Sim;

public sealed partial class ShortWar
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Rule T(Act a, UnitKind k, params Condition[] w) => new(a, w) { Type = k };
    static readonly Condition Reload = C(Cond.Reloading);

    /// <summary>The three armies to pick from: a name, a sentence, who is there from the first fight on, and the rule that comes with them.</summary>
    public static readonly (string Name, string About, Troop[] Army, Rule Own)[] Starts =
    [
        ("The line", "Rifles with brawlers in front, good at a distance and slow to break.", [new(UnitKind.Rifle, 8), new(UnitKind.Brawler, 4)], V(Act.BackAway, 4.5f, Reload)),
        ("The pack", "Brawlers and runners, who have to get close to do anything.", [new(UnitKind.Brawler, 7), new(UnitKind.Runner, 5)], R(Act.AimWithSquad)),
        ("The battery", "Lobbers behind rifles, deadly to anybody who bunches up.", [new(UnitKind.Rifle, 6), new(UnitKind.Lobber, 3)], R(Act.Dodge, C(Cond.ShellComing))),
    ];
    /// <summary>Who joins both sides before which fight.</summary>
    static readonly (int Round, Troop[] Who)[][] Joins =
    [
        [(2, [new(UnitKind.Lobber, 2)]), (4, [new(UnitKind.Rifle, 4)])], [(2, [new(UnitKind.Rifle, 4)]), (4, [new(UnitKind.Brawler, 3)])], [(2, [new(UnitKind.Runner, 4)]), (4, [new(UnitKind.Rifle, 4)])],
    ];

    /// <summary>The seven, in the order they come.</summary>
    public static readonly WarEnemy[] Enemies =
    [
        new("rusk", "Rusk", "I'll meet you in the middle, and then I'll keep walking.", TableTop.Desert) { Beaten = "You stood where I wanted to stand. Fair enough.", Won = "Told you. Forward." },
        new("fen", "Fen", "Come as close as you like, I'll be a little further back.", TableTop.Meadow) { Beaten = "You hurried, and it worked. Hm.", Won = "You came to me. Thank you." },
        new("burr", "Burr", "I don't move for weather, and I won't move for you.", TableTop.Snow) { Beaten = "You went around me. Nobody goes around me.", Won = "Still here." },
        new("wick", "Wick", "Mind the kegs, they're as short-tempered as I am.", TableTop.Desert) { Beaten = "All that powder, and you just stepped aside!", Won = "Ha! Did you hear that one?" },
        new("tarn", "Tarn", "You won't get near me. People rarely do.", TableTop.Snow) { Beaten = "You got near me. I didn't enjoy it.", Won = "That was close enough." },
        new("quill", "Quill", "Half of what you see is true, and I forget which half.", TableTop.Dusk) { Beaten = "You read me. Rude, but well done.", Won = "The coin says hello." },
        new("vane", "Vane", "I watched all six, and I took notes.", TableTop.Dusk) { Beaten = "That one wasn't in my notes.", Won = "You did exactly what I wrote down." },
    ];

    /// <summary>What both sides bring to a fight.</summary>
    public Troop[] Army(int round)
    {
        var l = Starts[Start].Army.ToList(); foreach (var (_, who) in Joins[Start].Where(j => j.Round <= round)) foreach (var a in who) { int i = l.FindIndex(x => x.Kind == a.Kind); if (i < 0) l.Add(a); else l[i] = a with { Count = a.Count + l[i].Count }; } return l.ToArray();
    }
    UnitKind[] Kinds(int round) => Army(round).Select(a => a.Kind).ToArray();
    /// <summary>Who joins both sides before this fight, as a sentence without its full stop. Empty when nobody does.</summary>
    public string News(int round) => Joins[Start].Where(j => j.Round == round).SelectMany(j => j.Who).ToArray() is { Length: > 0 } who ? $"{Troop.List(who)} {(who.Sum(a => a.Count) == 1 ? "joins" : "join")} both sides" : "";

    /// <summary>The package that is opened after the fight: the one of the kind there is most of.</summary>
    public Package Theirs(int round) => Packs(round)[Starts[Start].Army[0].Kind].Clone();
    /// <summary>What each kind of their units runs.</summary>
    public Dictionary<UnitKind, Package> Packs(int round)
    {
        var e = Enemies[round]; var d = Kinds(round).ToDictionary(k => k, k => Pack(e, k)); if (round == Fights - 1) Answer().Do(d); foreach (var p in d.Values) p.LeftAlone = p.Attack.Select(r => r.Clone()).ToList(); return d;
    }
    static Package Pack(WarEnemy e, UnitKind k)
    {
        Rule[] r = (e.Id, k) switch
        {
            ("fen", UnitKind.Rifle) => [R(Act.AimWithSquad), R(Act.AimNearest), V(Act.BackAway, 4.5f, Reload), R(Act.Shoot)],
            ("burr", _) => [R(Act.AimWithSquad), R(Act.AimNearest), R(Act.Surround)],
            ("wick", UnitKind.Rifle) => [R(Act.AimWeakest), V(Act.Spread, 1.75f, Reload), R(Act.Shoot)],
            ("tarn", _) => [R(Act.AimWeakest), V(Act.BackAway, 6, C(Cond.HealthBelow, 45)), V(Act.BackAway, 4.5f, Reload), R(Act.Shoot)],
            ("quill", _) => [R(Act.AimMostDangerous), V(Act.Chase, 2, Reload), R(Act.Shoot)],
            ("vane", UnitKind.Rifle) => [R(Act.AimWeakest), V(Act.Spread, 1.75f, Reload), R(Act.Shoot)],
            _ => [R(Act.AimNearest), V(Act.Chase, 1.5f, Reload), R(Act.Shoot)],
        };
        return new() { Name = $"{e.Name}'s {RuleText.TypeNames(k)}", Attack = r.ToList() };
    }

    /// <summary>The fight to come, or another one: the same army on both sides, theirs with its packages, yours without. It is the same every time it is asked for.</summary>
    public Scenario Fight(Tuning t, int round = -1)
    {
        if (round < 0) round = Round; var e = Enemies[round]; var army = Army(round); var s = Lay(army, Ground.Open, Flag.None, Packs(round), Kinds(Fights - 1));
        s.Table = e.Table; s.Title = $"Fight {round + 1}: {e.Name}"; s.Given = [Key(0), Key(1)]; s.Brief = $"The same army on both sides: {Troop.List(army)}."; return s;
    }

    /// <summary>The same army twice, seen in a mirror, on some ground. Only they may have a captain.</summary>
    /// <param name="numbers">The kinds of the whole war in the order of their squad numbers. Every kind keeps its number to the end, so fingers can learn it.</param>
    public static Scenario Lay(Troop[] army, Ground ground, Flag flag, Func<UnitKind, Package?> theirs, UnitKind[] numbers)
    {
        var m = new Matchup { Ground = ground, TheirOrder = LabOrder.Attack, TheirFlag = flag }; foreach (var a in army) { m.Ours.Add(new() { Kind = a.Kind, Count = a.Count }); m.Theirs.Add(new() { Kind = a.Kind, Count = a.Count, Package = theirs(a.Kind) }); }
        var s = m.Build().Scenario; s.Id = "shortwar"; s.TimeLimit = 90; s.CanEdit = false; for (int i = 0; i < s.Squads.Count; i++) if (s.Squads[i].Team == 0) s.Squads[i] = s.Squads[i] with { Group = Array.IndexOf(numbers, s.Squads[i].Kind) + 1 }; return s;
    }
    static Scenario Lay(Troop[] army, Ground ground, Flag flag, Dictionary<UnitKind, Package> theirs, UnitKind[] numbers) => Lay(army, ground, flag, k => theirs.GetValueOrDefault(k), numbers);
}
