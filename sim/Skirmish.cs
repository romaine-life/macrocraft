using System.Numerics;
namespace Macrocraft.Sim;

public enum Opening { Rush, Greedy, Steady }
public enum Level { Recruit, Sergeant, General }

/// <summary>A whole game against an enemy with its own base. Enemies differ only in their plans and packages, never in their rules.</summary>
public static class Skirmish
{
    const float W = 100, H = 64;
    static Vector2 Turn(Vector2 p) => new(W - p.X, H - p.Y);
    static Wall Turn(Wall w) => new(W - w.X - w.W, H - w.Y - w.H, w.W, w.H);
    /// <summary>Six patches in an arc around a depot.</summary>
    static IEnumerable<Vector2> Ore(Vector2 depot, float angle) => Enumerable.Range(0, 6).Select(i => { float a = angle * MathF.PI / 180 + (i - 2.5f) * .3f; return depot + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 7; });

    public static readonly Vector2 Home = new(13, 50);
    static readonly (Vector2 At, float Ore)[] Half = [(Home, 160), (new(13, 16), 190), (new(50, 9.5f), 270)];
    static readonly Wall[] HalfWalls = [new(0, 32, 11, 2), new(27, 45, 2, 19), new(28, 8, 2, 13), new(42, 21, 16, 2.5f)];

    public static string Id(Level l) => "skirmish-" + l.ToString().ToLowerInvariant();
    /// <summary>Sergeants were called Captains until soldiers with a flag took that name. Saves from before then still say so.</summary>
    public static string Renamed(string s) => s == "Captain" ? nameof(Level.Sergeant) : s == "skirmish-captain" ? Id(Level.Sergeant) : s.StartsWith("Captain's ") ? nameof(Level.Sergeant) + s["Captain".Length..] : s;

    public static Scenario Make(Level level, Opening opening) { var s = Make(Enemy(level, opening), Id(level)); s.Table = level switch { Level.Recruit => TableTop.Meadow, Level.Sergeant => TableTop.Desert, _ => TableTop.Snow }; return s; }
    public static Scenario Make(BuildPlan enemy, string id = "skirmish")
    {
        var s = new Scenario
        {
            Id = id, Title = "Skirmish", Width = W, Height = H, Walls = [.. HalfWalls, .. HalfWalls.Select(Turn)], CanEdit = true, Economy = true, FullBase = true, NodeSize = 700, StartMinerals = 100, TimeLimit = 0, EnemyPlan = enemy,
            Brief = "A depot, six workers and an enemy with the same. Build up, find them, and destroy every depot they have before they do it to you.",
            Hint = "Your build plan runs the base while you fight. Click a building, or press 5, to run it yourself. By hand is quicker, if you have the time.",
            Lesson = "Watch what they opened with. A rush is weak later, a greedy start is weak early, and a careful one gives you time.",
            Given = { Packages.Kite(), Packages.Encircle(), Packages.Bombard(), Packages.Press() },
            Sites = Half.Select(h => h.At).Concat(Half.Select(h => Turn(h.At))).ToList(),
            Minerals = Half.SelectMany(h => Ore(h.At, h.Ore)).Concat(Half.SelectMany(h => Ore(h.At, h.Ore)).Select(Turn)).ToList(),
            Squads = { new(0, UnitKind.Depot, 1, Home.X, Home.Y) { Group = 5 }, new(0, UnitKind.Worker, 6, Home.X - 3.5f, Home.Y + 1) { PerRow = 6 }, new(1, UnitKind.Depot, 1, W - Home.X, H - Home.Y), new(1, UnitKind.Worker, 6, W - Home.X + 3.5f, H - Home.Y - 1) { PerRow = 6 } },
        };
        return s;
    }

    /// <summary>Both sides run by plans, to see which beats which. A game that goes on for 25 minutes goes to whoever has more.</summary>
    public static World Versus(BuildPlan a, BuildPlan b, ulong seed = 1, float jitter = 0, Tuning? t = null) { var w = Make(b).Build(t ?? new Tuning(), seed, jitter); w.TimeLimit = 1500; w.Bases[0].Suits = false; /* that help is for a player */ w.SetPlan(0, a.Clone()); return w; }

    // ---------------------------------------------------------------- plans

    static PlanWhen At(float minerals) => new(PlanCond.Minerals, minerals);
    static PlanWhen After(float secs) => new(PlanCond.After, secs);
    static PlanWhen Have(float n, UnitKind? k = null) => new(PlanCond.Have, n, k);
    static PlanWhen Seen(float n, UnitKind? k = null) => new(PlanCond.Seen, n, k);
    static PlanWhen Attacked => new(PlanCond.UnderAttack);
    static PlanLine Train(UnitKind k, int upTo, params PlanWhen[] w) => new(PlanAct.Train, w) { Make = k, UpTo = upTo };
    static PlanLine Build(UnitKind k, int upTo, Place at, params PlanWhen[] w) => new(PlanAct.Build, w) { Make = k, UpTo = upTo, Where = at };
    static PlanLine Learn(Doctrine d, params PlanWhen[] w) => new(PlanAct.Learn, w) { Doctrine = d };
    static PlanLine Join(UnitKind k, int squad, Package? p) => new(PlanAct.SendNew) { Make = k, Squad = squad, Package = p?.Name ?? "", Pack = p };
    static PlanLine Squad(PlanAct a, int squad, params PlanWhen[] w) => new(a, w) { Squad = squad };
    static PlanWhen Waiting(int n) => new(PlanCond.Waiting, n);
    static PlanWhen FewLeft(int n) => new(PlanCond.FewLeft, n);
    static PlanLine Worker(int n) => Train(UnitKind.Worker, n);

    static PlanWhen Dry(float percent) => new(PlanCond.Dry, percent);
    static PlanWhen Early(float secs) => new(PlanCond.Before, secs);
    static PlanWhen BeatenOff => new(PlanCond.BeatenOff);
    static PlanWhen Crowded(int n) => new(PlanCond.Crowded, n);

    // Every opening grows the same army in the same order. Which opening wins is then about money and timing, whatever the units happen to be worth.
    static PlanLine[] Guard => [Train(UnitKind.Rifle, 5), Train(UnitKind.Brawler, 2), Train(UnitKind.Rifle, 7)];
    static PlanLine[] Army =>
    [
        Train(UnitKind.Shieldbearer, 2), Train(UnitKind.Lobber, 1), Train(UnitKind.Rifle, 9), Train(UnitKind.Medic, 1), Train(UnitKind.Brawler, 4), Train(UnitKind.Lobber, 2), Train(UnitKind.Rifle, 12),
        Train(UnitKind.Shieldbearer, 4), Train(UnitKind.Medic, 2), Train(UnitKind.Lobber, 4), Train(UnitKind.Rifle, 18), Train(UnitKind.Brawler, 8), Train(UnitKind.Rifle, 60),
        // Nobody left to train because nobody more can be fed.
        Build(UnitKind.Depot, 4, Place.NearHome, Crowded(3)),
    ];
    static readonly UnitKind[] Soldiers = [UnitKind.Rifle, UnitKind.Brawler, UnitKind.Shieldbearer, UnitKind.Lobber, UnitKind.Medic];
    /// <summary>From here on nobody goes home any more. A game has to end some time.</summary>
    public const float AllOutAt = 630;
    /// <summary>And from here on even the workers go. After that nobody has a base worth sitting in, so it is over soon.</summary>
    public const float WorkersOutAt = 810;
    /// <summary>When the army goes out: in force, or straight after beating off an attack. Once the game has gone on long enough, or there is nothing left to mine, everybody goes for good.</summary>
    static PlanLine[] Orders(int force) => [new(PlanAct.AllOut, After(AllOutAt)), new(PlanAct.AllOut, Dry(5)), Squad(PlanAct.BringHome, 1, Attacked), Squad(PlanAct.March, 1, Waiting(force)), Squad(PlanAct.March, 1, BeatenOff, Waiting(8))];
    static IEnumerable<PlanLine> Joining(Func<UnitKind, Package?> pack) => Soldiers.Select(k => Join(k, 1, pack(k)));

    public static BuildPlan Rush(Func<UnitKind, Package?> pack) => new()
    {
        Name = "Rush", Note = "Few workers, soldiers at once. Win early or fall behind.",
        Lines =
        [
            Worker(8), Build(UnitKind.Barracks, 1, Place.NearHome), Worker(9), Train(UnitKind.Worker, 12, Seen(1, UnitKind.Tower)), Train(UnitKind.Brawler, 1), Train(UnitKind.Rifle, 3), Train(UnitKind.Brawler, 3), Train(UnitKind.Rifle, 5), Build(UnitKind.Barracks, 2, Place.NearHome), Worker(10),
            Train(UnitKind.Brawler, 4, Early(240)), Train(UnitKind.Rifle, 9, Early(240)), Worker(12), Build(UnitKind.Depot, 2, Place.NearHome), Worker(18), Build(UnitKind.Workshop, 1, Place.NearHome), Learn(Doctrine.LongBarrels),
            Build(UnitKind.Depot, 3, Place.NearHome, Dry(35)), .. Army, .. Joining(pack), Squad(PlanAct.March, 1, Waiting(6), Early(300)), .. Orders(18),
        ],
    };
    /// <summary>Before anything else, somewhere to train rifles, and a tower where they will come from. Enough to live through a rush, and not so much that a rush is hopeless. Once they are there, a tower would never be finished.</summary>
    static PlanLine[] Alarm(Func<PlanWhen[]> when) => [Build(UnitKind.Barracks, 1, Place.NearHome, when()), Train(UnitKind.Rifle, 2, when()), Build(UnitKind.Tower, 1, Place.Front, [.. when(), new(PlanCond.Quiet)]), Train(UnitKind.Rifle, 4, when())];
    /// <summary>With the first soldiers at the door and nobody at home, a tower is up sooner than a barracks and a rifle, and somebody who grows first has saved enough for one.</summary>
    static PlanLine Door => Build(UnitKind.Tower, 1, Place.AtMinerals, Attacked, Early(180));
    /// <summary>The look at them, and what a plan does if it finds brawlers.</summary>
    static bool IsAlarm(PlanLine l) => l.Do == PlanAct.Scout || l.When.Any(w => w.Kind == PlanCond.Seen && w.Type == UnitKind.Brawler);
    public static BuildPlan Greedy(Func<UnitKind, Package?> pack) => new()
    {
        Name = "Greedy", Note = "A second depot before any soldiers. Strong later, if it lives that long.",
        Lines =
        [
            new(PlanAct.HideWorkers), Door, Train(UnitKind.Rifle, 6, Attacked), new(PlanAct.Scout, After(60)), .. Alarm(() => [Seen(1, UnitKind.Brawler), Early(270)]), Worker(11), Build(UnitKind.Depot, 2, Place.NearHome), Build(UnitKind.Barracks, 1, Place.NearHome), Worker(17), Train(UnitKind.Rifle, 3), Build(UnitKind.Barracks, 2, Place.NearHome), Worker(23),
            .. Guard, Build(UnitKind.Workshop, 1, Place.NearHome), Build(UnitKind.Barracks, 3, Place.NearHome), Build(UnitKind.Depot, 3, Place.NearHome, Crowded(8)), Learn(Doctrine.LongBarrels), Train(UnitKind.Worker, 30, Have(3, UnitKind.Depot)),
            Build(UnitKind.Barracks, 5, Place.NearHome, Have(3, UnitKind.Depot)), Build(UnitKind.Depot, 4, Place.NearHome, Dry(35)), .. Army, .. Joining(pack), .. Orders(28),
        ],
    };
    public static BuildPlan Steady(Func<UnitKind, Package?> pack) => new()
    {
        Name = "Steady", Note = "Soldiers and towers first, then a second depot once it is safe.",
        Lines =
        [
            new(PlanAct.HideWorkers), Worker(8), Build(UnitKind.Barracks, 1, Place.NearHome), Worker(9), Train(UnitKind.Rifle, 3), Build(UnitKind.Tower, 1, Place.AtMinerals), Train(UnitKind.Rifle, 5), Worker(12), Build(UnitKind.Tower, 2, Place.AtMinerals), .. Guard,
            Build(UnitKind.Depot, 2, Place.NearHome), Worker(17), Build(UnitKind.Barracks, 2, Place.NearHome), Worker(20), Build(UnitKind.Workshop, 1, Place.NearHome), Train(UnitKind.Shieldbearer, 2), Train(UnitKind.Lobber, 1), Train(UnitKind.Rifle, 9), Learn(Doctrine.LongBarrels),
            Build(UnitKind.Barracks, 3, Place.NearHome), Build(UnitKind.Tower, 3, Place.AtMinerals), Build(UnitKind.Depot, 3, Place.NearHome, Dry(35)), .. Army, .. Joining(pack), .. Orders(22),
        ],
    };
    static BuildPlan Of(Opening o, Func<UnitKind, Package?> pack) => o switch { Opening.Rush => Rush(pack), Opening.Greedy => Greedy(pack), _ => Steady(pack) };

    static Package? Best(UnitKind k) => k switch { UnitKind.Rifle => Veteran(), UnitKind.Shieldbearer => Packages.Encircle(), UnitKind.Medic => Packages.PatchUp(), _ => Packages.Usual(k, true) };

    /// <summary>What an enemy of this level opens with. Better enemies get better plans and packages, nothing else.</summary>
    public static BuildPlan Enemy(Level level, Opening o)
    {
        var p = Of(o, level switch { Level.Recruit => _ => null, Level.Sergeant => k => Packages.Usual(k, true), _ => Best });
        if (level == Level.Recruit) Dull(p, o); if (level == Level.General) Sharpen(p, o);
        // Each level brings something the one below never shows you.
        if (level == Level.Sergeant) Specials(p, p.Lines.FindIndex(l => l.Do == PlanAct.Train && l.Make == UnitKind.Lobber && l.UpTo == 2) + 1, (UnitKind.Keg, 2, Packages.Usual(UnitKind.Keg, true)));
        // Bought before the army stood, these cost a General the big fight against a Sergeant.
        if (level == Level.General) Specials(p, After4(p), (UnitKind.Harpooner, 2, Packages.Usual(UnitKind.Harpooner, true)), (UnitKind.Jammer, 1, Packages.Usual(UnitKind.Jammer, true)));
        // A Sergeant looks later than a General, and waits for the second soldier before he does something about it. With an eye for brawlers only, two early rifles beat him every time.
        if (level == Level.Sergeant) foreach (var l in p.Lines) { if (l.Do == PlanAct.Scout) l.When[0].Value = 75; foreach (var w in l.When) if (w.Kind == PlanCond.Seen && w.Type == UnitKind.Brawler) { w.Type = null; w.Value = 2; } }
        p.Lines.Insert(p.Lines.FindIndex(l => l.Do == PlanAct.HideWorkers || PlanText.IsArmyOrder(l.Do)), new(PlanAct.HitBack)); // first the ones who fight, then nobody else has to run
        p.Lines.Insert(0, Train(UnitKind.Worker, 14, new PlanWhen(PlanCond.Mobbed))); p.Lines.Add(new(PlanAct.GiveUp)); p.Name = $"{level}'s {o.ToString().ToLowerInvariant()}"; return p;
    }
    /// <summary>The place in a plan after its fourth lobber, when the army stands and there is money for something special.</summary>
    static int After4(BuildPlan p) => p.Lines.FindIndex(l => l.Do == PlanAct.Train && l.Make == UnitKind.Lobber && l.UpTo == 4) + 1;
    /// <summary>Adds units from the workshop.</summary>
    static void Specials(BuildPlan p, int at, params (UnitKind Kind, int Many, Package Pack)[] what)
    {
        foreach (var (k, n, pack) in what) { p.Lines.Insert(at++, Train(k, n)); p.Lines.Add(Join(k, 1, pack)); }
    }
    /// <summary>Keeps few workers and one barracks for a long time, never looks at you, forgets about improvements, and sends soldiers out late and in small groups.</summary>
    static void Dull(BuildPlan p, Opening o)
    {
        p.Lines.RemoveAll(l => l.Do is PlanAct.Learn or PlanAct.HideWorkers || IsAlarm(l)); if (o == Opening.Greedy) p.Lines.Insert(0, Worker(8)); // six alone were gone before anybody could help them
        foreach (var l in p.Lines)
        {
            if (l.Do == PlanAct.Train && l.Make == UnitKind.Worker) { if (l.UpTo > 8) l.When.Add(After(210)); l.UpTo = MathF.Min(l.UpTo, 12); } if (l.Make == UnitKind.Barracks) { if (l.UpTo > 1) l.When.Add(After(300)); l.UpTo = MathF.Min(l.UpTo, 2); }
            if (l.Do == PlanAct.Train && l.Make.IsSoldier()) l.UpTo = MathF.Max(1, MathF.Round(l.UpTo * .6f));
            if (l.Do != PlanAct.March) continue; foreach (var w in l.When) { if (w.Kind == PlanCond.Waiting) w.Value = MathF.Max(5, MathF.Ceiling(w.Value * .35f)); if (w.Kind == PlanCond.Before) w.Value = 480; } l.When.Add(After(o == Opening.Rush ? 240 : 330));
        }
        // Smaller numbers can make two lines say the same.
        var said = new HashSet<string>(); p.Lines.RemoveAll(l => l.Do is PlanAct.Train or PlanAct.Build && !said.Add(PlanText.Describe(l)));
    }
    /// <summary>Sends a worker to look, and answers what it finds: towers and rifles against a rush, and a quick second depot when they grow first or hide behind towers. Only a rush goes for them early.</summary>
    static void Sharpen(BuildPlan p, Opening o)
    {
        // A greedy opening is in danger from the first soldier it sees. Others can wait for two.
        PlanWhen[] Rushed() => [Seen(o == Opening.Greedy ? 1 : 2), Early(240)]; PlanWhen Towers() => Seen(1, UnitKind.Tower); PlanWhen Grow() => Seen(2, UnitKind.Depot);
        PlanLine[] Follow(Func<PlanWhen> when) => [Train(UnitKind.Worker, 12, when()), Build(UnitKind.Depot, 2, Place.NearHome, when(), Have(3)), Train(UnitKind.Worker, 17, when(), Have(2, UnitKind.Depot)), Build(UnitKind.Barracks, 2, Place.NearHome, when(), Have(2, UnitKind.Depot)), Train(UnitKind.Worker, 23, when(), Have(2, UnitKind.Depot))];
        p.Lines.RemoveAll(IsAlarm); /* a General has better ones */ var top = new List<PlanLine> { Train(UnitKind.Rifle, 10, Attacked) }; top.Add(new(PlanAct.Scout, After(o switch { Opening.Greedy => 60, Opening.Steady => 75, _ => 80 }))); /* a second depot goes up after the first look */ if (o != Opening.Rush) top.Add(new(PlanAct.Scout, After(175)));
        // Somebody who hides behind towers is not coming soon, so this is the moment to grow: a depot, workers for it, and a second barracks for what they bring in.
        top.AddRange(Follow(Towers));
        // One tower after the other: two at once were both still scaffolding when the workers had gone.
        if (o == Opening.Greedy) top.AddRange([.. Alarm(Rushed), Build(UnitKind.Tower, 2, Place.Front, [.. Rushed(), Have(1, UnitKind.Tower)]), Train(UnitKind.Rifle, 6, Rushed()), Build(UnitKind.Tower, 3, Place.Front, Attacked, Early(300), Have(2, UnitKind.Tower))]);
        // A steady opening has a tower and rifles anyway. A second tower puts off the second depot, and whoever sees it grows, so only a brawler this early is worth one.
        PlanWhen[] Coming() => [Seen(1, UnitKind.Brawler), Early(240)];
        if (o == Opening.Steady) top.AddRange([Build(UnitKind.Barracks, 1, Place.NearHome, Rushed()), Train(UnitKind.Rifle, 5, Rushed()), Build(UnitKind.Tower, 2, Place.Front, [.. Coming(), new(PlanCond.Quiet)]), Train(UnitKind.Rifle, 8, Coming())]);
        // An early attack on somebody greedy was tried and cost more than it won: they see it coming and stay ahead. So it is a race, unless this is a rush anyway.
        if (o == Opening.Rush) top.Add(Train(UnitKind.Rifle, 8, Grow(), Early(270))); else top.AddRange(Follow(Grow));
        // A tower helps most beside the soldiers it fights with.
        foreach (var l in p.Lines) if (l.Make == UnitKind.Tower && l.When is not [{ Kind: PlanCond.UnderAttack }, ..]) l.Where = Place.Front;
        if (p.Lines[0].Do != PlanAct.HideWorkers) p.Lines.Insert(0, new(PlanAct.HideWorkers)); p.Lines.InsertRange(o == Opening.Greedy ? 2 : 1, top);
        int army = p.Lines.FindIndex(l => l.Do == PlanAct.Train && l.Make == UnitKind.Rifle && l.UpTo == 12); p.Lines.Insert(army, Train(UnitKind.Brawler, 6, Seen(3, UnitKind.Lobber)));
        if (o == Opening.Rush) p.Lines.Insert(p.Lines.FindIndex(l => PlanText.IsArmyOrder(l.Do)), Squad(PlanAct.BringHome, 1, Seen(1, UnitKind.Tower), Early(330)));
        // A player can call overtime by hand, and nobody else has hands. So a General's plan does it, about as often as a busy person would.
        p.Lines.Add(new(PlanAct.Overtime) { UpTo = 120 });
        // Its later attacks have something to read: which flag the captain carries decides whether to stand or to step back.
        p.Lines.Add(Squad(PlanAct.Captain, 1, After(360)));
        if (o == Opening.Steady) p.Lines.InsertRange(p.Lines.FindIndex(l => l.Do == PlanAct.Train && l.Make == UnitKind.Lobber) + 1, [Build(UnitKind.Depot, 3, Place.NearHome, Crowded(8)), Train(UnitKind.Worker, 30, Have(3, UnitKind.Depot)), Build(UnitKind.Barracks, 5, Place.NearHome, Have(3, UnitKind.Depot))]);
        // Once the army stands, a few runners go after workers while the armies look at each other. Only for a while: replacing them for the rest of the game cost him every close one.
        p.Lines.Insert(After4(p), Train(UnitKind.Runner, 5, After(420), Early(600))); p.Lines.Add(Join(UnitKind.Runner, 2, Raider())); p.Lines.Add(Squad(PlanAct.Raid, 2, Waiting(5)));
    }
    /// <summary>A General's rifles: all on one target, never standing still between shots, and out of the way of shells.</summary>
    public static Package Veteran() => new()
    {
        Name = "Veteran", Note = "All on one target, always moving between shots, and jumps clear of shells.",
        Attack = { new(Act.AimWeakest), new(Act.BackAway, new Condition(Cond.Reloading)) { Value = 3.5f }, new(Act.Chase, new Condition(Cond.Reloading)) { Value = 2 }, new(Act.Shoot) },
        AloneWithin = 8, Reflexes = { new(Act.Dodge, new Condition(Cond.ShellComing)) },
    };
    /// <summary>Goes for workers and leaves when soldiers turn up.</summary>
    public static Package Raider() => new()
    {
        Name = "Raider", Note = "Goes for workers first.", Attack = { new(Act.AimType) { Type = UnitKind.Worker }, new(Act.AimWeakest), new(Act.Shoot) }, AloneWithin = 8,
    };

    public static string Describe(Level l) => l switch { Level.Recruit => "Slow to grow, and attacks in small groups.", Level.Sergeant => "Sound plans and simple packages.", _ => "Better packages and overtime, a look at your base before it decides, and later a captain with a flag." };
    public static string Describe(Opening o, Level l) => o switch { Opening.Rush => l == Level.Recruit ? "Soldiers at your door after about four minutes." : "Soldiers at your door in under three minutes.", Opening.Greedy => "A second depot first. Weak early, strong late.", _ => "Guards itself, then grows, then comes in force." };

    static Package? Hand(UnitKind k) => Packages.Usual(k, false);
    /// <summary>The plans that come with the game, without the lines that would move an army.</summary>
    public static List<BuildPlan> ForPlayer()
    {
        var list = new List<BuildPlan> { Steady(Hand), Greedy(Hand), Rush(Hand), new() { Name = "Barracks only", Note = "Keeps workers and rifles coming. For fights where nothing can be built.", Lines = { Worker(9), Train(UnitKind.Rifle, 40) } } };
        foreach (var p in list) p.Lines.RemoveAll(l => PlanText.IsArmyOrder(l.Do));
        // The careful plan has a look at them, which also shows a new player that looking is possible and what it tells.
        list[0].Lines.Insert(1, new(PlanAct.Scout, After(75)));
        // A player's greedy plan is a little more careful than an enemy's.
        list[1].Lines.FindLast(IsAlarm)!.UpTo = 7; return list;
    }
}
