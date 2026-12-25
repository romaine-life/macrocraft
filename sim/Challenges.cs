using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>
/// The second set of fights, for after the campaign. Each is about one thing, and they pull in opposite directions so that no package suits them all.
/// What decides each one is where you stand or whom you go for, not the exact number of units, so it survives changes to the unit numbers.
/// </summary>
public static class Challenges
{
    static readonly Lazy<List<Scenario>> _all = new(() => HomeKeys.Spell(new() { FollowTheRing(), StopThief(), TheStopper(), YouKnowThisOne(), ChaseMe(), TheSlowWalk(), NobodyGetsPast(), SaveSome(), SaveYourBreath(), SecondThoughts(), BeforeTheBell(), MindTheCorners(), DeadAir(), TheFlag(), TheWayOut(), FourGates(), TheBigOne() }));
    public static IReadOnlyList<Scenario> All => _all.Value;
    static readonly Lazy<List<Scenario>> _drafts = new(() => new() { });
    /// <summary>Not good enough yet, so only the balance tool can see them.</summary>
    public static IReadOnlyList<Scenario> Drafts => _drafts.Value;

    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Rule R(Act a, params Condition[] w) => new(a, w);
    static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v };
    static Rule T(Act a, UnitKind k, params Condition[] w) => new(a, w) { Type = k };
    static Package Same(string name, string note, params Rule[] r) => new() { Name = name, Note = note, Attack = r.ToList(), AloneWithin = RuleText.Alone.Max };

    // ---- packages only these enemies carry

    // These two sit where they are put and never follow, which is not what they do on Attack, so they keep rules of their own for being left alone.
    public static Package Nest() => new() { Name = "Nest", Note = "Sits still and shells anything that comes into range.", Attack = { R(Act.AimNearest), R(Act.ShootStraight) }, LeftAlone = { R(Act.AimNearest), R(Act.ShootStraight, C(Cond.TargetWithin, 9.5f)), R(Act.HoldStill) } };
    public static Package Sentry() => new() { Name = "Sentry", Note = "Holds its post. Shoots what comes near and never follows.", Attack = { R(Act.AimNearest), R(Act.Shoot) }, LeftAlone = { R(Act.AimNearest), R(Act.Shoot, C(Cond.TargetWithin, 5)), R(Act.HoldStill) } };
    public static Package Robber() => new() { Name = "Robber", Note = "Goes for whoever is carrying something. Turns on you only if you stand in its face.", Attack = { R(Act.AimNearest, C(Cond.EnemyWithin, 0.5f)), T(Act.AimType, UnitKind.Worker), R(Act.Shoot, C(Cond.TargetIs, 0, UnitKind.Worker)), R(Act.Shoot, C(Cond.TargetWithin, 0.5f)), R(Act.Continue), R(Act.Shoot) } };
    public static Package Wrecker() => new() { Name = "Wrecker", Note = "Wants the building and runs past everyone else. Fights only what is right in its way.", Attack = { R(Act.AimNearest, C(Cond.EnemyWithin, 0.5f)), T(Act.AimType, UnitKind.Depot), R(Act.Shoot, C(Cond.TargetIs, 0, UnitKind.Depot)), R(Act.Shoot, C(Cond.TargetWithin, 0.5f)), R(Act.Continue), R(Act.Shoot) } };

    public static Package Tumble() => Same("Tumble", "Rolls at whoever it sees, well apart from the others, and goes off once somebody is close.", R(Act.AimNearest), R(Act.LightFuse, C(Cond.EnemyWithin, 1)), V(Act.Spread, 1.75f, C(Cond.NoEnemyWithin, 2.5f)), R(Act.Shoot));

    /// <summary>Heads for where it was sent and fights only what stands in its face.</summary>
    public static Package SlipPast() => new() { Name = "Slip past", Note = "Runs for where it was sent. Fights only what stands right in its way.", Attack = { R(Act.AimNearest), R(Act.Shoot, C(Cond.TargetWithin, 0.4f)), R(Act.Continue), R(Act.Shoot) } };

    // ---- the fights

    /// <summary>A ring to hold that moves. Nothing a rule can see says where it is, so somebody has to drive.</summary>
    static Scenario FollowTheRing() => new()
    {
        Id = "follow-the-ring", Title = "Follow the ring", Width = 46, Height = 36, CanEdit = true, Walls = [new(21, 15.5f, 9, 3)],
        Brief = "Hold the ring with at least half your squad in it. Every 20 seconds it jumps to the other side, and they know where it's going.",
        Hint = "Winning the fight outside the ring counts for nothing. Your packages don't know where the ring is, so you'll have to drive.",
        Lesson = "A package that backs away backs out of the ring. Walk your squad to where it has to be, and give it a package that keeps shooting while it walks.", Answers = [Fault.Goal, Fault.Far],
        Given = { Packages.FireAsYouGo(), Packages.Press(), Packages.Kite() }, Spots = [new(15, 8), new(15, 28)], SpotEvery = 20, SpotSize = 5, HoldFor = 40, TimeLimit = 70,
        Squads =
        {
            new(0, UnitKind.Rifle, 12, 15, 8) { Group = 1, PerRow = 4 },
            new(1, UnitKind.Brawler, 6, 41, 10) { Attack = new(15, 8), Package = Packages.Chaser() }, new(1, UnitKind.Rifle, 4, 41, 26) { At = 16, Attack = new(15, 28), Package = Packages.Behind() },
            new(1, UnitKind.Brawler, 7, 41, 18) { At = 34, Attack = new(15, 8), Package = Packages.Chaser() }, new(1, UnitKind.Runner, 6, 41, 20) { At = 52, Attack = new(15, 28), Package = Packages.Chaser() },
        },
    };

    /// <summary>A trap for the obvious package: the flag says to back away, and straight back is where the guns are.</summary>
    static Scenario YouKnowThisOne() => new()
    {
        Id = "you-know-this-one", Title = "You know this one", About = "The usual, or so it looks", Width = 58, Height = 50, CanEdit = true, Walls = [new(15, 28, 2, 6), new(15, 41, 2, 6), new(34, 16, 7, 2)],
        Brief = "Eight brawlers under a ram flag are coming for ten rifles. Stand still and they charge, so you give ground: shoot, back away, shoot again. You know this one. What could go wrong?",
        Hint = "Your package decides when to back away. Where to is decided by where you stand.",
        Lesson = "There's a nest of lobbers behind you, and backing away takes you right into it. Walk up to the open ground in the north first. Then the brawlers come from the south, and you back away from both.", Answers = [Fault.Shell, Fault.Led],
        Given = { Packages.Kite(), Packages.Sidestep(), Packages.Headhunter() },
        Squads =
        {
            new(0, UnitKind.Rifle, 10, 27, 39) { Group = 1, PerRow = 5 },
            new(1, UnitKind.Brawler, 8, 49, 40) { Attack = new(24, 39), Delay = 1, Package = Packages.Chaser(), PerRow = 4, Captain = Flag.Ram, Band = 1 },
            new(1, UnitKind.Lobber, 5, 10, 38) { Package = Nest(), PerRow = 5 },
        },
    };

    /// <summary>A line to hold. They are not here to fight, so every step back is a step they gain.</summary>
    static Scenario NobodyGetsPast() => new()
    {
        Id = "nobody-gets-past", Title = "Nobody gets past", Width = 62, Height = 40, CanEdit = true, Walls = [new(30, 9, 2.5f, 7), new(30, 24, 2.5f, 7)],
        Brief = "Runners are making a dash for the ring behind you. They don't care about you at all. If more than three get there, you've lost.",
        Hint = "There are three ways through, but they all end in the same place. The waves come the same way every time.",
        Lesson = "Go out to meet them and they run round you. Backing away walks them home. Stand in front of the ring, stay there, and let them come to you.", Answers = [Fault.Far, Fault.Chase, Fault.Walk],
        Given = { Packages.Press(), Packages.Kite(), Packages.Encircle() }, LetPast = 3, One = "runner", Many = "runners",
        Squads =
        {
            new(0, UnitKind.Rifle, 9, 24, 5) { Group = 1 }, new(0, UnitKind.Rifle, 9, 24, 20) { Group = 2 }, new(0, UnitKind.Brawler, 6, 24, 34) { Group = 3 },
            new(1, UnitKind.Runner, 5, 58, 20) { March = [new(31, 20), new(4, 20)], Delay = 1, PerRow = 3 },
            new(1, UnitKind.Runner, 5, 58, 5) { At = 9, March = [new(31, 5), new(4, 20)], PerRow = 3 },
            new(1, UnitKind.Runner, 5, 58, 35) { At = 18, March = [new(31, 35), new(4, 20)], PerRow = 3 },
            new(1, UnitKind.Shieldbearer, 3, 56, 20) { At = 18, Attack = new(8, 20), Package = Packages.Wall() },
            new(1, UnitKind.Runner, 3, 58, 5) { At = 29, March = [new(31, 5), new(4, 20)], PerRow = 3 }, new(1, UnitKind.Runner, 3, 58, 35) { At = 29, March = [new(31, 35), new(4, 20)], PerRow = 3 },
            new(1, UnitKind.Runner, 7, 58, 20) { At = 40, March = [new(31, 20), new(4, 20)], PerRow = 5 },
        },
    };

    /// <summary>A chase. Shooting whoever is nearest means shooting the ones who stayed behind to be shot.</summary>
    static Scenario StopThief() => new()
    {
        Id = "stop-thief", Title = "Stop, thief", Width = 74, Height = 44, Table = TableTop.Dusk, CanEdit = true, Walls = [new(30, 14, 3, 16), new(48, 0, 3, 14), new(48, 30, 3, 14)],
        Brief = "Twelve thieves have your crystals and they're already running. A few of their friends have stayed behind to keep you busy.",
        Hint = "All but two have to be stopped. Something in your army is faster than they are.",
        Lesson = "The nearest enemy is the wrong one. Give the runners a package that goes for workers first, and let the rifles deal with whoever stayed behind.", Answers = [Fault.Goal, Fault.Aim, Fault.Package],
        Given = { Packages.Kite(), Packages.Press(), Packages.Headhunter() }, LetPast = 2, One = "thief", Many = "thieves",
        Squads =
        {
            new(0, UnitKind.Rifle, 8, 10, 22) { Group = 1 }, new(0, UnitKind.Runner, 7, 13, 32) { Group = 2 },
            new(1, UnitKind.Worker, 6, 23, 20) { March = [new(31, 10), new(49, 18), new(70, 7)], PerRow = 3 }, new(1, UnitKind.Worker, 6, 23, 25) { March = [new(31, 34), new(49, 26), new(70, 37)], PerRow = 3 },
            new(1, UnitKind.Brawler, 5, 19, 22) { Package = Packages.Chaser(), Attack = new(10, 22), Delay = .5f, PerRow = 5 },
            new(1, UnitKind.Rifle, 4, 40, 22) { Package = Sentry() },
        },
    };

    /// <summary>A choke, and the one thing the shields must not do is go after someone.</summary>
    static Scenario TheStopper() => new()
    {
        Id = "the-stopper", Title = "The stopper", Width = 60, Height = 34, Table = TableTop.Snow, CanEdit = true, Walls = [new(26, 0, 3, 15.2f), new(26, 18.8f, 3, 15.2f)],
        Brief = "They all want to reach the gate behind you, and there's only one gap they can come through. Your shields fit it exactly. Keep them out until the clock runs down.",
        Hint = "A cork is only useful in the bottle.",
        Lesson = "Shields that go after someone leave the gap open, and everyone else runs through it. Walk them into the gap, have them hold still, and shoot from behind them.", Answers = [Fault.Chaser, Fault.Package],
        Given = { Packages.Encircle(), Packages.Kite(), Packages.Bombard(), Packages.Bulwark() }, Gates = [new(4, 14, 6, 6)], LetPast = 2, SurviveFor = 55,
        Squads =
        {
            new(0, UnitKind.Shieldbearer, 5, 19, 17) { Group = 1, PerRow = 5 }, new(0, UnitKind.Rifle, 8, 15, 17) { Group = 2, PerRow = 8 }, new(0, UnitKind.Lobber, 2, 11, 17) { Group = 3 },
            new(1, UnitKind.Brawler, 5, 47, 6) { Attack = new(7, 17), Delay = 2, Package = Packages.Chaser(), PerRow = 5 }, new(1, UnitKind.Brawler, 5, 47, 28) { Attack = new(7, 17), Delay = 2, Package = Packages.Chaser(), PerRow = 5 },
            new(1, UnitKind.Runner, 6, 57, 4) { At = 10, Attack = new(7, 17), Package = SlipPast(), PerRow = 3 }, new(1, UnitKind.Runner, 6, 57, 30) { At = 10, Attack = new(7, 17), Package = SlipPast(), PerRow = 3 },
            new(1, UnitKind.Brawler, 5, 55, 5) { At = 19, Attack = new(7, 17), Package = SlipPast(), PerRow = 5 }, new(1, UnitKind.Brawler, 5, 55, 29) { At = 19, Attack = new(7, 17), Package = SlipPast(), PerRow = 5 },
            new(1, UnitKind.Runner, 6, 57, 4) { At = 32, Attack = new(7, 17), Package = SlipPast(), PerRow = 3 }, new(1, UnitKind.Runner, 6, 57, 30) { At = 32, Attack = new(7, 17), Package = SlipPast(), PerRow = 3 },
        },
    };

    /// <summary>Ambushes from out of sight. Whoever goes first sets them off, and the fastest go first unless somebody says otherwise.</summary>
    static Scenario MindTheCorners() => new()
    {
        Id = "mind-the-corners", Title = "Mind the corners", About = "An ambush", Width = 76, Height = 30, Table = TableTop.Desert, CanEdit = true, Walls = [new(17, 0, 2, 12.5f), new(32, 17.5f, 2, 12.5f), new(47, 0, 2, 12.5f)],
        Brief = "There's a camp at the end of this road, and nobody on it as far as you can see. You can't see round the corners.",
        Hint = "Kegs roll at whoever they see first. You have three corners and three shieldbearers. Save your seven rifles for the camp.",
        Lesson = "Attack all together and your rifles are first round every corner, because they walk faster than the shields. Send one shieldbearer ahead to each corner, and keep the rifles well back until the bang.", Answers = [Fault.Blast],
        Given = { Packages.Kite(), Packages.Press(), Packages.LooseOrder() },
        Squads =
        {
            new(0, UnitKind.Rifle, 7, 9, 15) { Group = 1, PerRow = 6 }, new(0, UnitKind.Shieldbearer, 1, 5, 12) { Group = 2 }, new(0, UnitKind.Shieldbearer, 1, 5, 15) { Group = 3 }, new(0, UnitKind.Shieldbearer, 1, 5, 18) { Group = 4 },
            new(1, UnitKind.Keg, 5, 21, 8) { Package = Tumble(), PerRow = 2 }, new(1, UnitKind.Keg, 5, 36, 22) { Package = Tumble(), PerRow = 2 }, new(1, UnitKind.Keg, 6, 51, 8) { Package = Tumble(), PerRow = 2 },
            new(1, UnitKind.Rifle, 4, 69, 15) { Package = Packages.Behind(), PerRow = 6 }, new(1, UnitKind.Brawler, 2, 66, 15) { Package = Sentry() },
        },
    };

    /// <summary>An escort, with bait on both sides of the road.</summary>
    static Scenario TheSlowWalk() => new()
    {
        Id = "the-slow-walk", Title = "The slow walk", Width = 76, Height = 32, Table = TableTop.Snow, CanEdit = true, Walls = [new(18, 0, 10, 9), new(18, 23, 10, 9), new(40, 0, 10, 10), new(38, 24, 14, 8), new(60, 9, 3, 14)],
        Brief = "The porter has a long way to go and won't hurry or stop for anyone. Get it to the marked ring alive.",
        Hint = "They want the porter, not you. Keep both squads right beside it all the way. The canvas lobbers on the hills are harmless, and a rule can tell your squads to leave them alone.",
        Lesson = "Canvas lobbers on the hillside can't hurt anyone, and a squad that runs after them isn't there when the porter needs it. Walk beside the porter, and give your squads a rule about whom to ignore.", Answers = [Fault.Goal, Fault.Aim],
        Given = { Packages.Press(), Packages.Encircle(), Packages.Kite() }, BringHome = 1,
        Squads =
        {
            new(0, UnitKind.Worker, 1, 8, 16) { Porter = true, March = [new(23, 16), new(45, 17), new(61, 27), new(71, 16)] },
            new(0, UnitKind.Rifle, 9, 12, 16) { Group = 1, PerRow = 5 }, new(0, UnitKind.Brawler, 6, 4, 16) { Group = 2, PerRow = 6 },
            new(1, UnitKind.Decoy, 2, 34, 5) { Attack = new(20, 14), Delay = 3, Package = Packages.Bait() },
            new(1, UnitKind.Runner, 5, 3, 28) { At = 12, Attack = new(20, 16), Package = Robber() },
            new(1, UnitKind.Decoy, 2, 34, 28) { At = 16, Attack = new(27, 17), Package = Packages.Bait() },
            new(1, UnitKind.Brawler, 4, 34, 4) { At = 22, Attack = new(30, 16), Package = Robber() },
            new(1, UnitKind.Decoy, 2, 56, 4) { At = 27, Attack = new(42, 14), Package = Packages.Bait() },
            new(1, UnitKind.Runner, 5, 20, 16) { At = 34, Attack = new(46, 17), Package = Robber() },
            new(1, UnitKind.Brawler, 3, 72, 4) { At = 40, Attack = new(56, 24), Package = Robber() },
        },
    };

    /// <summary>A race. The safe way to fight is too slow.</summary>
    static Scenario BeforeTheBell() => new()
    {
        Id = "before-the-bell", Title = "Before the bell", Width = 66, Height = 40, Table = TableTop.Desert, CanEdit = true, Walls = [new(22, 12, 24, 3), new(22, 25, 24, 3)],
        Brief = "Burn down their depot before time runs out. Nothing else counts, and more of them turn up every few seconds.",
        Hint = "Three roads lead there, and most of them are on the middle one. Units with a package ignore buildings unless a rule names them, or you click on one.",
        Lesson = "You can't kill everyone in time, so don't try. Keep the guards busy with one squad and walk the other round to the depot.", Answers = [Fault.Goal, Fault.Aim],
        Given = { Packages.Press(), Packages.Encircle(), Packages.Kite() }, TimeLimit = 75, One = "depot",
        Squads =
        {
            new(0, UnitKind.Rifle, 10, 9, 20) { Group = 1, PerRow = 5 }, new(0, UnitKind.Brawler, 6, 7, 30) { Group = 2 },
            new(1, UnitKind.Depot, 1, 59, 20) { Target = true },
            new(1, UnitKind.Shieldbearer, 5, 40, 20) { Package = Packages.Wall(), Attack = new(10, 20), Delay = 2, PerRow = 5 }, new(1, UnitKind.Rifle, 5, 45, 20) { Package = Packages.Behind(), Attack = new(12, 20), Delay = 2, PerRow = 5 },
            new(1, UnitKind.Lobber, 3, 56, 20) { Package = Nest() }, new(1, UnitKind.Rifle, 4, 48, 34) { Package = Sentry() }, new(1, UnitKind.Brawler, 3, 48, 6) { Package = Sentry() },
            new(1, UnitKind.Runner, 4, 62, 5) { At = 15, Attack = new(56, 20), Package = Packages.Chaser() }, new(1, UnitKind.Brawler, 3, 62, 35) { At = 25, Attack = new(56, 20), Package = Packages.Chaser() },
            new(1, UnitKind.Brawler, 4, 62, 5) { At = 35, Attack = new(56, 20), Package = Packages.Chaser() }, new(1, UnitKind.Runner, 6, 62, 35) { At = 43, Attack = new(56, 20), Package = Packages.Chaser() },
        },
    };

    /// <summary>A jammer. Inside its field no package works, so the player's hands have to deal with it.</summary>
    static Scenario DeadAir() => new()
    {
        Id = "dead-air", Title = "Dead air", About = "A jammer", Width = 64, Height = 38, Table = TableTop.Dusk, CanEdit = true, Walls = [new(26, 12.5f, 13, 2.5f), new(26, 25, 13, 2.5f), new(39, 4, 2.5f, 11)],
        Brief = "A jammer walks behind these brawlers. Inside its field your packages do nothing at all, and everyone goes back to standing there and shooting.",
        Hint = "Orders still work in there. Your runners are hiding behind the wall, and nobody has seen them yet.",
        Lesson = "Keep the runners hidden until the brawlers have gone past, then click the jammer itself. Until it's down, walk your rifles away from the brawlers by hand. After that the package can do its job again.", Answers = [Fault.Jam],
        Given = { Packages.Kite(), Packages.Press(), Packages.Encircle() },
        Squads =
        {
            new(0, UnitKind.Rifle, 11, 14, 19) { Group = 1, PerRow = 6 }, new(0, UnitKind.Runner, 6, 33, 9) { Group = 2, PerRow = 3 },
            new(1, UnitKind.Brawler, 13, 55, 19) { Attack = new(12, 19), Delay = 1, Package = Packages.Chaser(), PerRow = 7 }, new(1, UnitKind.Jammer, 1, 60, 19) { Attack = new(12, 19), Delay = 1.5f, Package = Packages.Smother() },
        },
    };

    /// <summary>Kegs are spent once. A package can't know that more are coming, so it uses them all on the first lot.</summary>
    static Scenario SaveSome() => new()
    {
        Id = "save-some", Title = "Save some", About = "Kegs, and none to waste", Width = 60, Height = 40, Table = TableTop.Desert, CanEdit = true, Walls = [new(27, 10, 4, 6), new(27, 24, 4, 6)],
        Brief = "Runners, in three packs, through the same gap. Your rifles can't stop even one pack. Your kegs can, but each goes off once.",
        Hint = "Squads 2, 3 and 4 are your kegs. On Manual they wait for you. F sends one at a time to the mouse.",
        Lesson = "Give every squad Roll in and they all go at the first pack, with nothing left for the next two. Send three for each pack, early enough to meet it in the gap. Keep everyone else well back, because one blast sets off every keg beside it.", Answers = [Fault.Package, Fault.Alone, Fault.Unused, Fault.Late],
        Given = { Packages.RollIn(), Packages.Press(), Packages.Kite() },
        Squads =
        {
            new(0, UnitKind.Rifle, 6, 15, 20) { Group = 1, PerRow = 6 }, new(0, UnitKind.Keg, 3, 9, 14) { Group = 2, PerRow = 3 }, new(0, UnitKind.Keg, 3, 9, 20) { Group = 3, PerRow = 3 }, new(0, UnitKind.Keg, 3, 9, 26) { Group = 4, PerRow = 3 },
            new(1, UnitKind.Runner, 8, 48, 20) { Attack = new(12, 20), Delay = 1.5f, Package = Packages.Chaser(), PerRow = 5 }, new(1, UnitKind.Runner, 8, 54, 20) { At = 13, Attack = new(12, 20), Package = Packages.Chaser(), PerRow = 5 },
            new(1, UnitKind.Runner, 10, 54, 20) { At = 26, Attack = new(12, 20), Package = Packages.Chaser(), PerRow = 5 },
        },
    };

    /// <summary>Two captains one after the other, and each shows both flags in turns. No package stands and backs off, so somebody has to read them.</summary>
    static Scenario SecondThoughts() => new()
    {
        Id = "second-thoughts", Title = "Second thoughts", About = "Captains who change their flag", Width = 54, Height = 34, CanEdit = true, Walls = [new(22, 3, 7, 5), new(24, 26, 7, 5)],
        Brief = "These captains keep changing their minds. After every charge the flag comes down and the other one goes up. Give them no chance to charge, and they do the same.",
        Hint = "Stand your ground under the hound, and back off under the ram. Changing a flag takes a second, and after that he watches you for a moment.",
        Lesson = "Every package is right for only half of this fight. Have one key for each flag, and press the other one when you see the cloth come down.", Answers = [Fault.Package, Fault.Horn, Fault.Close],
        Given = { Packages.Kite(), Packages.HoldTheLine() },
        Squads =
        {
            new(0, UnitKind.Rifle, 13, 10, 17) { Group = 1, PerRow = 6 },
            new(1, UnitKind.Brawler, 8, 40, 17) { Attack = new(10, 17), Package = Packages.Chaser(), PerRow = 5, Captain = Flag.Hound, Turns = true },
            new(1, UnitKind.Brawler, 8, 44, 17) { At = 14, Attack = new(10, 17), Package = Packages.Chaser(), PerRow = 5, Captain = Flag.Ram, Turns = true },
        },
    };
    /// <summary>A horn of your own, and two crowds four seconds apart. The first is there to be beaten without it.</summary>
    static Scenario SaveYourBreath() => new()
    {
        Id = "save-your-breath", Title = "Save your breath", About = "Your own captain, and one good blast", Width = 54, Height = 34, CanEdit = true, Walls = [new(22, 3, 7, 5), new(24, 26, 7, 5)],
        Brief = "This squad has a captain, and F blows his horn. They charge for 3 seconds, and after that they can hardly lift their arms for 3 more. Runners come first, then the rifles.",
        Hint = "He needs 20 seconds before he can blow it again, so one blast has to do.",
        Lesson = "Sound the charge goes off at the first enemy to come close, and that's a runner. Fight the runners without the horn, and blow it yourself when your squad is nearly on the rifles. Or change the rule so that it names them.", Answers = [Fault.Package, Fault.Rule, Fault.Alone, Fault.Walk],
        Given = { Packages.SoundTheCharge(), Packages.Encircle() },
        Squads =
        {
            new(0, UnitKind.Brawler, 9, 12, 17) { Group = 1, PerRow = 5, Captain = Flag.Own },
            new(1, UnitKind.Runner, 6, 36, 17) { Attack = new(10, 17), Package = Packages.Chaser(), PerRow = 6 }, new(1, UnitKind.Rifle, 9, 44, 17) { At = 4, Attack = new(10, 17), Package = Packages.Behind(), PerRow = 5 },
        },
    };

    /// <summary>The brawlers only want the medics, who are a little faster than they are. So the medics are worth more as bait than as medics.</summary>
    static Scenario ChaseMe() => new()
    {
        Id = "chase-me", Title = "Chase me", About = "They only want your medics", Width = 62, Height = 40, CanEdit = true, Walls = [new(14, 17, 4, 6), new(44, 17, 4, 6)],
        Brief = "Eighteen brawlers, far too many for eight rifles. But they only want your medics, and they'll walk past everyone else to get them.",
        Hint = "Medics are a little faster than brawlers. And whoever is busy chasing isn't hitting your rifles.",
        Lesson = "Lead them a dance. Walk the medics round and round your rifles by hand, never straight into a corner, while the rifles do the shooting. The moment the last medic falls, they turn on the rifles.", Answers = [Fault.Package, Fault.Alone, Fault.Walk],
        Given = { Packages.Press(), Packages.PatchUp(), Packages.Kite() },
        Squads =
        {
            new(0, UnitKind.Rifle, 8, 31, 20) { Group = 1, PerRow = 4 }, new(0, UnitKind.Medic, 3, 31, 26) { Group = 2, PerRow = 3 },
            new(1, UnitKind.Brawler, 18, 57, 20) { Attack = new(31, 24), Delay = 1, Package = Packages.MedicsFirst(), PerRow = 6 },
        },
    };

    /// <summary>Too many to stand against, under a flag that punishes backing off. Only the captain's death settles it, and no rule can tell a captain from anybody else.</summary>
    static Scenario TheFlag() => new()
    {
        Id = "the-flag", Title = "The one with the flag", About = "Take out their captain", Width = 98, Height = 40, CanEdit = true, Walls = [new(41, 12, 7, 3), new(41, 25, 7, 3)],
        Brief = "Fifteen brawlers under a hound flag. There are too many to stand against, and if you give ground they charge. All of that hangs on one captain, and he keeps well behind them.",
        Hint = "When the captain falls, nobody blows the horn. F throws a hook at the mouse and drags over the first one it hits.",
        Lesson = "Hide the harpooners behind the wall and let the brawlers walk past. The captain comes last, all alone. Pull him over, kill him, and backing off is safe again.", Answers = [Fault.Package, Fault.Far, Fault.Close, Fault.Chase, Fault.Aim, Fault.Horn],
        Given = { Packages.Kite(), Packages.HoldTheLine(), Packages.HookAndHaul() },
        Squads =
        {
            new(0, UnitKind.Rifle, 11, 32, 20) { Group = 1, PerRow = 6 }, new(0, UnitKind.Harpooner, 3, 34, 11) { Group = 2, PerRow = 3 },
            new(1, UnitKind.Brawler, 15, 76, 20) { Attack = new(18, 20), Delay = 1, Package = Packages.Chaser(), PerRow = 5, Band = 1 },
            new(1, UnitKind.Rifle, 1, 94, 20) { Attack = new(18, 20), Delay = 2, Package = Packages.Behind(), Captain = Flag.Hound, Band = 1 },
        },
    };

    /// <summary>Surrounded. Every side alone is weaker than you, and all of them together are not.</summary>
    static Scenario TheWayOut() => new()
    {
        Id = "the-way-out", Title = "The way out", About = "Surrounded", Width = 64, Height = 56, Table = TableTop.Snow, CanEdit = true,
        Walls = [new(20, 16, 9.5f, 2), new(34.5f, 16, 9.5f, 2), new(20, 38, 9.5f, 2), new(34.5f, 38, 9.5f, 2), new(20, 18, 2, 7.5f), new(20, 30.5f, 2, 7.5f), new(42, 18, 2, 7.5f), new(42, 30.5f, 2, 7.5f)],
        Brief = "They're outside all four gates and all coming in at once. Together they're too much for you.",
        Hint = "Together they are. One gate at a time they aren't.",
        Lesson = "Don't wait in the middle. Take everyone out through one gate and beat whoever is there. Then turn round: now the rest have to come through that same gate to reach you.", Answers = [Fault.Alone, Fault.Unused, Fault.Late, Fault.Still],
        Given = { Packages.Press(), Packages.Encircle(), Packages.Kite(), Packages.Bulwark() },
        Squads =
        {
            new(0, UnitKind.Rifle, 10, 32, 26) { Group = 1, PerRow = 5 }, new(0, UnitKind.Brawler, 6, 32, 30) { Group = 2, PerRow = 6 }, new(0, UnitKind.Shieldbearer, 4, 27, 28) { Group = 3 },
            new(1, UnitKind.Brawler, 6, 32, 3) { Attack = new(32, 28), Delay = 1, Package = Packages.Chaser(), PerRow = 6 }, new(1, UnitKind.Runner, 8, 32, 53) { Attack = new(32, 28), Delay = 2.5f, Package = Packages.Chaser(), PerRow = 8 },
            new(1, UnitKind.Rifle, 6, 58, 28) { Attack = new(32, 28), Delay = 1, Package = Packages.Behind(), PerRow = 6 },
            new(1, UnitKind.Shieldbearer, 3, 8, 28) { Attack = new(32, 28), Delay = 1, Package = Packages.Wall() }, new(1, UnitKind.Rifle, 3, 5, 28) { Attack = new(32, 28), Delay = 1, Package = Packages.Behind() },
        },
    };

    /// <summary>Four small fights at once, each wanting a different package.</summary>
    static Scenario FourGates() => new()
    {
        Id = "four-gates", Title = "Four roads", About = "Four fights at once", Width = 72, Height = 66, CanEdit = true, Walls = [new(4, 15.5f, 64, 1.5f), new(4, 32, 64, 1.5f), new(4, 48.5f, 64, 1.5f)],
        Brief = "Four roads and four squads, and none of them wants the same thing. You have four keys. That's not a coincidence.",
        Hint = "Set each squad up before you start. Then watch the one that's going worst.",
        Lesson = "Rifles against runners stand their ground. Rifles against brawlers back off. Runners against lobbers go straight in and dodge. Brawlers against shields surround.", Answers = [Fault.Package, Fault.Planted, Fault.Chase, Fault.Close, Fault.Far, Fault.Shell, Fault.Shield],
        Given = { Packages.Kite(), Packages.Encircle(), Packages.Headhunter(), Packages.Press() },
        Squads =
        {
            new(0, UnitKind.Rifle, 8, 14, 8) { Group = 1 }, new(0, UnitKind.Rifle, 7, 14, 24) { Group = 2 }, new(0, UnitKind.Runner, 9, 14, 41) { Group = 3 }, new(0, UnitKind.Brawler, 7, 14, 58) { Group = 4 },
            new(1, UnitKind.Runner, 12, 60, 8) { Attack = new(12, 8), Delay = 2, Package = Packages.Chaser() }, new(1, UnitKind.Brawler, 6, 58, 24) { Attack = new(12, 24), Delay = 2, Package = Packages.Chaser() },
            new(1, UnitKind.Lobber, 4, 58, 41) { Attack = new(18, 41), Delay = 2, Package = Packages.Gunner() }, new(1, UnitKind.Rifle, 3, 62, 41) { Attack = new(18, 41), Delay = 3, Package = Packages.Behind() },
            new(1, UnitKind.Shieldbearer, 5, 58, 58) { Attack = new(12, 58), Delay = 2, Package = Packages.Wall() }, new(1, UnitKind.Rifle, 2, 62, 58) { Attack = new(12, 58), Delay = 3, Package = Packages.Behind() },
        },
    };

    /// <summary>A very big battle. Hands cannot run eighty units, so what they carry decides it, and the hands have one thing to do: bring the runners round to the guns. Whoever walks forward in one heap walks into fourteen lobbers.</summary>
    static Scenario TheBigOne() => new()
    {
        Id = "the-big-one", Title = "The big one", About = "Eighty against eighty", Width = 84, Height = 56, Table = TableTop.Dusk, CanEdit = true, Walls = [new(38, 10, 4, 6), new(38, 40, 4, 6), new(42, 25, 3, 6)],
        Brief = "Eighty of yours and eighty of theirs. Fourteen of theirs are lobbers, in two groups at the back, and nothing pleases a lobber like a crowd. You can't steer eighty units by hand. You can decide what they know.",
        Hint = "Once the fight has started, nobody looks after their lobbers. And you have fourteen runners.",
        Lesson = "They want all of you in one heap. So stay where you are, shields in front, and let them come. A package for every squad keeps that going by itself, and your hands are free to take the runners along the edge and round to the lobbers.", Answers = [Fault.Package, Fault.Shell],
        Given = { Packages.Press(), Packages.Encircle(), Packages.Headhunter(), Packages.Bombard() },
        Squads =
        {
            new(0, UnitKind.Shieldbearer, 10, 20, 28) { Group = 1, PerRow = 10 }, new(0, UnitKind.Brawler, 14, 17, 28) { Group = 2, PerRow = 14 }, new(0, UnitKind.Rifle, 30, 12, 28) { Group = 3, PerRow = 15 }, new(0, UnitKind.Lobber, 6, 8, 28) { Group = 4, PerRow = 6 }, new(0, UnitKind.Runner, 14, 14, 48) { Group = 5, PerRow = 4 }, new(0, UnitKind.Medic, 6, 10, 28) { Group = 6, PerRow = 6 },
            new(1, UnitKind.Shieldbearer, 12, 62, 28) { Attack = new(14, 28), Delay = 2, Package = Packages.Wall(), PerRow = 12, Band = 1 }, new(1, UnitKind.Rifle, 20, 67, 28) { Attack = new(16, 28), Delay = 2.5f, Package = Packages.Behind(), PerRow = 10, Band = 1, Captain = Flag.Hound },
            new(1, UnitKind.Brawler, 14, 64, 10) { Attack = new(14, 24), Delay = 3, Package = Packages.Chaser(), PerRow = 7, Band = 2, Captain = Flag.Ram },
            new(1, UnitKind.Lobber, 7, 72, 19) { Attack = new(22, 20), Delay = 2.5f, Package = Packages.Gunner(), PerRow = 7 }, new(1, UnitKind.Lobber, 7, 72, 37) { Attack = new(22, 36), Delay = 2.5f, Package = Packages.Gunner(), PerRow = 7 },
            new(1, UnitKind.Runner, 20, 70, 48) { Attack = new(12, 30), Delay = 6, Package = Packages.Pack(), PerRow = 5 },
        },
    };
}
