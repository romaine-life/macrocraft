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
        ("The line", "Rifles with brawlers in front. Every fight asks whether to stand or to give ground.", [new(UnitKind.Rifle, 8), new(UnitKind.Brawler, 4)], V(Act.BackAway, 5.75f, Reload)),
        ("The battery", "Lobbers behind rifles. Every fight asks who jumps, and who sees it coming.", [new(UnitKind.Rifle, 7), new(UnitKind.Lobber, 3)], R(Act.Dodge, C(Cond.ShellComing))),
        ("The column", "A little of everything, and both questions at once. For people who have won a war before.", [new(UnitKind.Rifle, 7), new(UnitKind.Brawler, 3), new(UnitKind.Lobber, 2)], R(Act.Dodge, C(Cond.ShellComing))),
    ];
    /// <summary>Who joins both sides before which fight.</summary>
    static readonly (int Round, Troop[] Who)[][] Joins = [[(4, [new(UnitKind.Rifle, 4), new(UnitKind.Brawler, 2)])], [(4, [new(UnitKind.Rifle, 4), new(UnitKind.Lobber, 2)])], []];

    /// <summary>The seven, in the order they come.</summary>
    public static readonly WarEnemy[] Enemies =
    [
        new("rusk", "Rusk", "I'll meet you in the middle, and then I'll keep walking.", TableTop.Desert) { Beaten = "You stood where I wanted to stand. Fair enough.", Won = "Told you. Forward." },
        new("wick", "Wick", "Give me room. I go off easily.", TableTop.Desert) { Beaten = "I gave you room, and look what you did with it!", Won = "Ha! I told you to give me room." },
        new("tarn", "Tarn", "You won't get near me. People rarely do.", TableTop.Snow) { Beaten = "You got near me. I didn't enjoy it.", Won = "That was close enough." },
        new("burr", "Burr", "I don't move for weather, and I won't move for you.", TableTop.Snow) { Beaten = "You went around me. Nobody goes around me.", Won = "Still here." },
        new("fen", "Fen", "Please, take a step back. My dogs like that.", TableTop.Meadow) { Beaten = "You didn't run. They don't know what to do when nobody runs.", Won = "Everybody runs in the end." },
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

    // ---------------------------------------------------------------- what they run

    static Rule Weak => R(Act.AimWeakest); static Rule Together => R(Act.AimWithSquad); static Rule Danger => R(Act.AimMostDangerous); static Rule Sides => R(Act.Surround); static Rule Jump => R(Act.Dodge, C(Cond.ShellComing)); static Rule Ahead => R(Act.ShootAhead);
    static Rule Back(float v) => V(Act.BackAway, v, C(Cond.Reloading)); static Rule Step(float v = 1.5f) => V(Act.Chase, v, C(Cond.Reloading)); static Rule Apiece(float v = 2) => V(Act.Spread, v, C(Cond.Reloading)); static Rule Hurt => V(Act.BackAway, 6, C(Cond.HealthBelow, 45));

    /// <summary>How one of the seven fights with one of the armies: where, under which flag, and the rules each kind of unit has above "aim at the nearest" and "attack". A kind that isn't named has none.</summary>
    sealed record Setup(Flag Flag, params (UnitKind Kind, Rule[] Rules)[] Packs) { public Ground Ground { get; init; } }

    static Setup[] Line => [
        new(Flag.None, (UnitKind.Rifle, [Weak, Step()]), (UnitKind.Brawler, [Together, Sides])),
        new(Flag.None, (UnitKind.Rifle, [Weak, Apiece()])),
        new(Flag.None, (UnitKind.Rifle, [Weak, Back(4.5f)]), (UnitKind.Brawler, [Hurt])),
        new(Flag.Ram, (UnitKind.Rifle, [Step()]), (UnitKind.Brawler, [Sides])),
        new(Flag.Hound, (UnitKind.Rifle, [Danger, Step()]), (UnitKind.Brawler, [Weak])),
        new(Flag.Hound, (UnitKind.Rifle, [Weak, Apiece()]), (UnitKind.Brawler, [Sides])) ];
    static Setup[] Battery => [
        new(Flag.None, (UnitKind.Rifle, [Weak, Step()])),
        new(Flag.None, (UnitKind.Rifle, [Weak, Apiece()])),
        new(Flag.None, (UnitKind.Rifle, [Weak, Back(5.75f)]), (UnitKind.Lobber, [Ahead])),
        new(Flag.None, (UnitKind.Rifle, [Jump, Weak, Apiece()])),
        new(Flag.Hound, (UnitKind.Rifle, [Jump, Weak, Step()])),
        new(Flag.None, (UnitKind.Rifle, [Jump, Weak, Apiece()]), (UnitKind.Lobber, [Ahead])) ];
    static Setup[] Column => [
        new(Flag.None, (UnitKind.Rifle, [Weak, Step()]), (UnitKind.Brawler, [Together])),
        new(Flag.None, (UnitKind.Rifle, [Weak, Apiece()])),
        new(Flag.None, (UnitKind.Rifle, [Weak, Back(4.5f)]), (UnitKind.Lobber, [Ahead])),
        new(Flag.Ram, (UnitKind.Rifle, [Step()]), (UnitKind.Brawler, [Sides])),
        new(Flag.Hound, (UnitKind.Rifle, [Jump, Weak, Apiece()]), (UnitKind.Lobber, [Ahead])),
        new(Flag.Ram, (UnitKind.Rifle, [Jump, Weak, Apiece()]), (UnitKind.Lobber, [Ahead])) ];

    /// <summary>The last of the seven. They change one thing by what they saw: the flag their captain carries, or where their lobbers aim.</summary>
    (string Says, Setup With) Answer()
    {
        if (Start == 1)
        {
            var (jumped, seen) = Jumped; bool ahead = jumped * 2 >= seen && jumped > 0; string how = ahead ? "their lobbers aim where you're going" : "their lobbers aim right at you";
            return ($"{(seen == 0 ? "They saw no shell come near you" : ahead ? $"Your rifles jumped out of the way {In(jumped, seen)}" : $"Your rifles stayed where they were {In(seen - jumped, seen)}")}, so {how}.", new(Flag.None, (UnitKind.Rifle, [Jump, Weak, Back(5.75f)]), (UnitKind.Lobber, ahead ? [Ahead] : [])));
        }
        var (gave, of) = Gave; bool hound = gave * 2 >= of && gave > 0;
        return ($"{(of == 0 ? "They saw nothing of you" : hound ? $"Your rifles gave ground {In(gave, of)}" : $"Your rifles stood {In(of - gave, of)}")}, so their captain carries the {(hound ? "hound" : "ram")}.", new(hound ? Flag.Hound : Flag.Ram, (UnitKind.Rifle, Start == 2 ? [Jump, Weak, Apiece()] : [Weak, Apiece()])));
    }
    static string In(int n, int of) => of == 1 ? "in the only fight they saw" : n == of ? $"in all {of} fights" : $"in {n} of {of} fights";
    Setup At(int round) => round >= Fights - 1 ? Answer().With : (Start switch { 0 => Line, 1 => Battery, _ => Column })[round];

    /// <summary>What each kind of their units runs. After the fight all of it is opened.</summary>
    public Dictionary<UnitKind, Package> Packs(int round) { var s = At(round); return Kinds(round).ToDictionary(k => k, k => WarRules.Package($"{Enemies[round].Name}'s {RuleText.TypeNames(k)}", s.Packs.Where(x => x.Kind == k).SelectMany(x => x.Rules))); }
    /// <summary>The package of the kind there is most of.</summary>
    public Package Theirs(int round) => Packs(round)[Main];
    /// <summary>The flag their captain carries in a fight, if they have one.</summary>
    public Flag FlagOf(int round) => At(round).Flag;

    /// <summary>The fight to come, or another one: the same army on both sides, theirs with its packages, yours without. It is the same every time it is asked for.</summary>
    public Scenario Fight(Tuning t, int round = -1)
    {
        if (round < 0) round = Round; var e = Enemies[round]; var army = Army(round); var s = Lay(army, At(round).Ground, FlagOf(round), Packs(round), Kinds(Fights - 1));
        s.Table = e.Table; s.Title = $"Fight {round + 1}: {e.Name}"; s.Given = [Key(0), Key(1)]; s.KeysInOrder = true; s.Brief = $"The same army on both sides: {Troop.List(army)}."; return s;
    }

    /// <summary>How far apart the two armies start, and how long theirs waits before it sets off. Together they leave time to look at the flag and press a key.</summary>
    public const float Apart = 34, Wait = 2;
    /// <summary>The same army twice, seen in a mirror, on some ground. Only they may have a captain.</summary>
    /// <param name="numbers">The kinds of the whole war in the order of their squad numbers. Every kind keeps its number to the end, so fingers can learn it.</param>
    public static Scenario Lay(Troop[] army, Ground ground, Flag flag, Func<UnitKind, Package?> theirs, UnitKind[] numbers)
    {
        const float w = 56, h = 32, front = (w - Apart) / 2; var walls = Matchup.Layout(ground).Walls.Select(x => new Wall(x.X + 4, x.Y, x.W, x.H)).ToArray(); var s = new Scenario { Id = "shortwar", Width = w, Height = h, Walls = walls, TimeLimit = 90 };
        foreach (int team in new[] { 0, 1 })
        {
            float x = front; foreach (var a in army.OrderBy(a => Rank(a.Kind)))
            {
                int row = Math.Clamp((int)MathF.Ceiling(MathF.Sqrt(a.Count * 2.6f)), 1, 8); float deep = (a.Count + row - 1) / row * 1.2f; x -= deep / 2;
                s.Squads.Add(new(team, a.Kind, a.Count, team == 0 ? x : w - x, h / 2) { Package = team == 0 ? null : theirs(a.Kind), PerRow = row, Group = team == 0 ? Array.IndexOf(numbers, a.Kind) + 1 : 0, Attack = team == 0 ? null : new Vector2(front - 3, h / 2), Delay = Wait, Band = team == 1 && flag != Flag.None ? 1 : 0 }); x -= deep / 2 + .6f;
            }
        }
        // He walks with the biggest squad.
        if (flag != Flag.None) { int with = s.Squads.IndexOf(s.Squads.Where(q => q.Team == 1).MaxBy(q => q.Count)!); s.Squads[with] = s.Squads[with] with { Captain = flag }; } return s;
    }
    /// <summary>Whoever fights up close stands in front.</summary>
    static int Rank(UnitKind k) => k switch { UnitKind.Shieldbearer => 0, UnitKind.Brawler or UnitKind.Keg => 1, UnitKind.Runner or UnitKind.Decoy => 2, UnitKind.Rifle => 3, UnitKind.Lobber or UnitKind.Harpooner => 4, _ => 5 };
    static Scenario Lay(Troop[] army, Ground ground, Flag flag, Dictionary<UnitKind, Package> theirs, UnitKind[] numbers) => Lay(army, ground, flag, k => theirs.GetValueOrDefault(k), numbers);
}
