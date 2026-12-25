using System.Numerics;
namespace Macrocraft.Sim;

public enum Opening { Rush, Greedy, Steady }
public enum Level { Recruit, Captain, General }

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

    public static Scenario Make(Level level, Opening opening) => Make(Enemy(level, opening), Id(level));
    public static Scenario Make(BuildPlan enemy, string id = "skirmish")
    {
        var s = new Scenario
        {
            Id = id, Title = "Skirmish", Width = W, Height = H, Walls = [.. HalfWalls, .. HalfWalls.Select(Turn)], CanEdit = true, Economy = true, FullBase = true, NodeSize = 700, StartMinerals = 100, TimeLimit = 1500, EnemyPlan = enemy,
            Brief = "A depot, six workers and an enemy with the same. Build up, find them, and destroy every depot they have before they do it to you.",
            Hint = "Press B to build and click a building to train from it. Your build plan (F3) can do much of it for you, but a base run by hand is quicker.",
            Lesson = "Watch what they opened with. A rush is weak later, a greedy start is weak early, and a careful one gives you time.",
            Given = { Packages.Kite(), Packages.Encircle(), Packages.Bombard(), Packages.Press() },
            Sites = Half.Select(h => h.At).Concat(Half.Select(h => Turn(h.At))).ToList(),
            Minerals = Half.SelectMany(h => Ore(h.At, h.Ore)).Concat(Half.SelectMany(h => Ore(h.At, h.Ore)).Select(Turn)).ToList(),
            Squads = { new(0, UnitKind.Depot, 1, Home.X, Home.Y) { Group = 5 }, new(0, UnitKind.Worker, 6, Home.X - 3.5f, Home.Y + 1) { PerRow = 6 }, new(1, UnitKind.Depot, 1, W - Home.X, H - Home.Y), new(1, UnitKind.Worker, 6, W - Home.X + 3.5f, H - Home.Y - 1) { PerRow = 6 } },
        };
        return s;
    }

    /// <summary>Both sides run by plans, to see which beats which.</summary>
    public static World Versus(BuildPlan a, BuildPlan b, ulong seed = 1, float jitter = 0, Tuning? t = null) { var w = Make(b).Build(t ?? new Tuning(), seed, jitter); w.SetPlan(0, a.Clone()); return w; }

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
    static PlanLine[] Joining(Package? rifles, Package? brawlers, Package? shields, Package? lobbers) => [Join(UnitKind.Rifle, 1, rifles), Join(UnitKind.Brawler, 1, brawlers), Join(UnitKind.Shieldbearer, 1, shields), Join(UnitKind.Lobber, 1, lobbers)];

    public static BuildPlan Rush(Package? rifles = null, Package? brawlers = null, Package? shields = null, Package? lobbers = null) => new()
    {
        Name = "Rush", Note = "Few workers, two quick barracks. Win early or fall behind.",
        Lines =
        [
            Worker(7), Build(UnitKind.Barracks, 1, Place.NearHome), Worker(8), Build(UnitKind.Barracks, 2, Place.NearHome), Train(UnitKind.Brawler, 3), Train(UnitKind.Rifle, 5), Worker(10),
            Build(UnitKind.Depot, 2, Place.NearHome, After(300)), Train(UnitKind.Worker, 18, After(300)), Build(UnitKind.Workshop, 1, Place.NearHome, After(360)), Learn(Doctrine.LongBarrels),
            Train(UnitKind.Brawler, 5), Train(UnitKind.Rifle, 60), Build(UnitKind.Depot, 3, Place.NearHome, Dry(35)),
            .. Joining(rifles, brawlers, shields, lobbers), Squad(PlanAct.March, 1, Waiting(7), Early(300)), Squad(PlanAct.BringHome, 1, Attacked), Squad(PlanAct.March, 1, Waiting(16)),
        ],
    };
    public static BuildPlan Greedy(Package? rifles = null, Package? brawlers = null, Package? shields = null, Package? lobbers = null) => new()
    {
        Name = "Greedy", Note = "A second depot before any soldiers. Strong later, if it lives that long.",
        Lines =
        [
            new(PlanAct.HideWorkers), Train(UnitKind.Rifle, 6, Attacked), Worker(11), Build(UnitKind.Depot, 2, Place.NearHome), Build(UnitKind.Barracks, 1, Place.NearHome), Worker(18), Train(UnitKind.Rifle, 4), Build(UnitKind.Barracks, 2, Place.NearHome), Worker(23),
            Build(UnitKind.Workshop, 1, Place.NearHome), Train(UnitKind.Rifle, 12), Train(UnitKind.Shieldbearer, 3), Learn(Doctrine.LongBarrels), Build(UnitKind.Barracks, 4, Place.NearHome), Train(UnitKind.Lobber, 3), Train(UnitKind.Shieldbearer, 6), Build(UnitKind.Depot, 3, Place.NearHome, Dry(35)), Train(UnitKind.Rifle, 60),
            .. Joining(rifles, brawlers, shields, lobbers), Squad(PlanAct.BringHome, 1, Attacked), Squad(PlanAct.March, 1, Waiting(24)),
        ],
    };
    public static BuildPlan Steady(Package? rifles = null, Package? brawlers = null, Package? shields = null, Package? lobbers = null) => new()
    {
        Name = "Steady", Note = "Soldiers and a tower first, then a second depot once it is safe.",
        Lines =
        [
            new(PlanAct.HideWorkers), Worker(8), Build(UnitKind.Barracks, 1, Place.NearHome), Worker(9), Train(UnitKind.Rifle, 3), Build(UnitKind.Tower, 1, Place.AtMinerals), Train(UnitKind.Rifle, 6), Worker(12), Train(UnitKind.Brawler, 2), Build(UnitKind.Workshop, 1, Place.NearHome), Train(UnitKind.Rifle, 8), Train(UnitKind.Shieldbearer, 2), Train(UnitKind.Lobber, 2),
            Build(UnitKind.Depot, 2, Place.NearHome), Worker(20), Build(UnitKind.Barracks, 2, Place.NearHome), Learn(Doctrine.QuickLoaders), Train(UnitKind.Lobber, 4), Train(UnitKind.Shieldbearer, 5), Build(UnitKind.Depot, 3, Place.NearHome, Dry(35)), Train(UnitKind.Rifle, 60),
            .. Joining(rifles, brawlers, shields, lobbers), Squad(PlanAct.BringHome, 1, Attacked), Squad(PlanAct.March, 1, Waiting(20)),
        ],
    };

    /// <summary>What an enemy of this level opens with. Better enemies get better plans and packages, nothing else.</summary>
    public static BuildPlan Enemy(Level level, Opening o)
    {
        Func<Package?, Package?, Package?, Package?, BuildPlan> make = o switch { Opening.Rush => Rush, Opening.Greedy => Greedy, _ => Steady };
        var p = level == Level.Recruit ? make(null, null, null, null) : make(Packages.Press(), Packages.Press(), Packages.Encircle(), Packages.Gunner());
        if (level == Level.Recruit)
        {
            // Keeps few workers, forgets about improvements, and sends soldiers out in dribs and drabs.
            p.Lines.RemoveAll(l => l.Do is PlanAct.Learn or PlanAct.HideWorkers); foreach (var l in p.Lines) { if (l.Do == PlanAct.Train && l.Make == UnitKind.Worker) l.UpTo = MathF.Min(l.UpTo, 11); if (l.Make == UnitKind.Barracks) l.UpTo = MathF.Min(l.UpTo, o == Opening.Rush ? 2 : 1); foreach (var w in l.When) if (w.Kind == PlanCond.Waiting) w.Value = MathF.Max(5, w.Value * .4f); }
        }
        if (level == Level.General) Sharpen(p);
        p.Name = $"{level}'s {o.ToString().ToLowerInvariant()}"; return p;
    }
    static void Sharpen(BuildPlan p)
    {
        int army = p.Lines.FindIndex(l => l.Do == PlanAct.Train && l.Make == UnitKind.Rifle && l.UpTo >= 60);
        p.Lines.InsertRange(army, [
            Train(UnitKind.Brawler, 8, Seen(3, UnitKind.Lobber)), Train(UnitKind.Runner, 4, After(200)), Build(UnitKind.Barracks, 4, Place.NearHome, new PlanWhen(PlanCond.Have, 18, UnitKind.Worker)), Build(UnitKind.Tower, 2, Place.AtMinerals, Seen(2, UnitKind.Runner))]);
        p.Lines.Add(Join(UnitKind.Runner, 2, Raider())); p.Lines.Add(Squad(PlanAct.Raid, 2, Waiting(4)));
    }
    /// <summary>Goes for workers and leaves when soldiers turn up.</summary>
    public static Package Raider() => new()
    {
        Name = "Raider", Note = "Goes for workers first.", Attack = { new(Act.AimType) { Type = UnitKind.Worker }, new(Act.AimWeakest), new(Act.Shoot) }, LeftAlone = { new(Act.AimWeakest), new(Act.Shoot, new Condition(Cond.EnemyWithin, 7)) },
    };

    public static string Describe(Level l) => l switch { Level.Recruit => "Slow to grow and doesn't think much.", Level.Captain => "Sound plans and simple packages.", _ => "Grows fast, reacts to what it sees and raids your workers." };
    public static string Describe(Opening o) => o switch { Opening.Rush => "Soldiers at your door in under three minutes.", Opening.Greedy => "A second depot first. Weak early, strong late.", _ => "Guards itself, then grows, then comes in force." };

    /// <summary>The plans that come with the game, without the lines that would move an army.</summary>
    public static List<BuildPlan> ForPlayer()
    {
        var list = new List<BuildPlan> { Steady(), Greedy(), Rush(), new() { Name = "Barracks only", Note = "Keeps workers and rifles coming. For fights where nothing can be built.", Lines = { Worker(9), Train(UnitKind.Rifle, 40) } } };
        foreach (var p in list) p.Lines.RemoveAll(l => PlanText.IsArmyOrder(l.Do)); return list;
    }
}
