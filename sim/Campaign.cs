using System.Numerics;
namespace Macrocraft.Sim;

public static class Campaign
{
    static readonly Lazy<List<Scenario>> _all = new(() => new() { Overrun(), Ring(), TwoFronts(), ChangeOfPlan(), ShortLeash(), PickYourTarget(), TheBet(), StopRunning(), FalseFace(), Habits(), ThreeFronts(), HomeFire() });
    public static IReadOnlyList<Scenario> All => _all.Value;

    // ---- 1 to 4: packages are handed to you

    static Scenario Overrun() => new()
    {
        Id = "overrun", HandsFirst = true, Title = "Overrun", Width = 44, Height = 30,
        Brief = "Seven brawlers are coming for your eight rifles. A rifle that stands still reloads slowly, so move between shots.",
        Hint = "Right-click to move. Press A, then click, to attack. Try it by hand.",
        Lesson = "Shoot, step back while reloading, shoot again. That's a lot of clicking, so here is a package that does it: Kite. Press Q to give it to your squad, then attack.", Answers = [Fault.Package, Fault.Planted, Fault.Close, Fault.Still, Fault.Walk],
        Given = { Packages.Kite() },
        Squads = { new(0, UnitKind.Rifle, 8, 14, 15) { Group = 1 }, new(1, UnitKind.Brawler, 7, 37, 15) { Attack = new(12, 15), Delay = 2, Package = Packages.Chaser() } },
    };

    static Scenario Ring() => new()
    {
        Id = "ring", HandsFirst = true, Title = "All sides", Width = 44, Height = 30,
        Brief = "Six shieldbearers hold the road. Hitting one from a single side barely hurts. Every extra side you attack from adds damage.",
        Hint = "Shields only cover the front, and they turn slowly. Try to get round them by hand.",
        Lesson = "Your brawlers bunch up on the nearest side. Encircle sends each one to its own side of the same target. Press Q, then attack.", Answers = [Fault.Package, Fault.Shield, Fault.Aim],
        Given = { Packages.Encircle() },
        Squads = { new(0, UnitKind.Brawler, 8, 11, 15) { Group = 1 }, new(1, UnitKind.Shieldbearer, 6, 31, 15) { Attack = new(11, 15), Delay = 3, Package = Packages.Wall(), PerRow = 5 } },
    };

    static Scenario TwoFronts() => new()
    {
        Id = "two-fronts", Title = "Two fronts", Width = 46, Height = 62, Walls = [new(8, 29.5f, 30, 3)],
        Brief = "Two squads, two attacks, at the same moment and too far apart to watch both. You can only steer one squad at a time, so a package has to look after the other.",
        Hint = "Press 1 or 2 to pick a squad, and press the number twice to look at it. Space jumps to where you're being hit.",
        Lesson = "Give one squad Kite and send it to attack. Then your hands are free for the other.", Answers = [Fault.Package, Fault.Planted, Fault.Alone, Fault.Still, Fault.Unused, Fault.Late],
        Given = { Packages.Kite() },
        Squads =
        {
            new(0, UnitKind.Rifle, 6, 13, 14) { Group = 1 }, new(0, UnitKind.Rifle, 6, 13, 48) { Group = 2 },
            new(1, UnitKind.Brawler, 5, 38, 14) { Attack = new(12, 14), Delay = 2.5f, Package = Packages.Chaser() }, new(1, UnitKind.Brawler, 5, 38, 48) { Attack = new(12, 48), Delay = 2.5f, Package = Packages.Chaser() },
        },
    };

    static Scenario ChangeOfPlan() => new()
    {
        Id = "change-of-plan", Title = "Change of plan", Width = 52, Height = 32, Table = TableTop.Dusk,
        Brief = "First brawlers, then rifles, then runners. Backing away beats the first wave and gets you shot by the second.",
        Hint = "Q is Kite, W is Press. Switch as each wave arrives.",
        Lesson = "Use Kite on the brawlers. Switch to Press for the rifles, because backing away from them only gets you shot. Then watch what the runners do.", Answers = [Fault.Package, Fault.Planted],
        Given = { Packages.Kite(), Packages.Press() },
        Squads =
        {
            new(0, UnitKind.Rifle, 10, 14, 16) { Group = 1, PerRow = 5 },
            new(1, UnitKind.Brawler, 4, 46, 16) { Attack = new(12, 16), Delay = 1, Package = Packages.Chaser() },
            new(1, UnitKind.Rifle, 7, 49, 16) { At = 17, Attack = new(12, 16), Package = Packages.Behind() },
            new(1, UnitKind.Runner, 6, 49, 16) { At = 34, Attack = new(12, 16), Package = Packages.Chaser() },
        },
    };

    // ---- 5 to 8: you edit

    static Scenario ShortLeash() => new()
    {
        Id = "short-leash", Title = "Short leash", Width = 46, Height = 32, Table = TableTop.Desert, CanEdit = true,
        Brief = "The package you're given backs off far too late. Open it and change one number.",
        Hint = "Press F4 to edit your packages. Every number in a rule is a slider.",
        Lesson = "Raise the number in \"any enemy is closer than\". Too low and they catch you. Too high and you stop shooting.", Answers = [Fault.Close],
        Given = { Packages.TimidKite() },
        Squads = { new(0, UnitKind.Rifle, 9, 14, 16) { Group = 1 }, new(1, UnitKind.Brawler, 8, 40, 16) { Attack = new(12, 16), Delay = 2, Package = Packages.Chaser() } },
    };

    static Scenario PickYourTarget() => new()
    {
        Id = "pick-your-target", Title = "Pick your target", Width = 52, Height = 34, CanEdit = true,
        Brief = "A line of shields in front, rifles behind it. Shots at the front of a shield mostly bounce off.",
        Hint = "Shields turn slowly and only cover the front. You have a squad that is quick on its feet.",
        Lesson = "Send the runners round the side with a rule that aims at rifles first, while your own rifles keep the shields facing them.", Answers = [Fault.Aim, Fault.Shield],
        Given = { Packages.Kite(), Packages.Headhunter() },
        Squads =
        {
            new(0, UnitKind.Rifle, 8, 12, 17) { Group = 1 }, new(0, UnitKind.Runner, 7, 10, 27) { Group = 2 },
            new(1, UnitKind.Shieldbearer, 4, 36, 17) { Attack = new(12, 17), Delay = 4, Package = Packages.Wall() }, new(1, UnitKind.Rifle, 6, 41, 17) { Attack = new(16, 17), Delay = 4.5f, Package = Packages.Behind(), PerRow = 6 },
        },
    };

    static Scenario TheBet() => new()
    {
        Id = "the-bet", Title = "Dodge or hold", Width = 54, Height = 34, Table = TableTop.Snow, CanEdit = true,
        Brief = "Two groups of lobbers, one behind the other. The first shoots straight at you. The second shoots where it expects you to jump. You can't see where a shell will land until it's too late.",
        Hint = "Dodging beats a straight shot. Holding still beats a guess. Rules can remember what the last few shells did.",
        Lesson = "Add a reflex, which is a rule that can interrupt all the others: dodge if a shell is coming and their last shells were aimed straight. Otherwise stay put.", Answers = [Fault.Shell, Fault.Led],
        Given = { Packages.Sidestep(), Packages.Press() },
        Squads =
        {
            new(0, UnitKind.Rifle, 12, 12, 17) { Group = 1, PerRow = 6 },
            new(1, UnitKind.Lobber, 4, 28, 17) { Package = Packages.Straight() }, new(1, UnitKind.Lobber, 4, 47, 17) { Package = Packages.Guesser() },
        },
    };

    static Scenario StopRunning() => new()
    {
        Id = "stop-running", Title = "Stop running", Width = 34, Height = 20, Table = TableTop.Desert, CanEdit = true,
        Brief = "Runners are faster than you, and they hit much harder when you run away. The brawlers behind them would love you to stand still.",
        Hint = "A rule can check what kind of enemy is close. Run from one kind, stand and shoot the other.",
        Lesson = "Stand your ground, or even step in, while runners are close. Back away only when no runner is near.", Answers = [Fault.Chase, Fault.Far, Fault.Walk],
        Given = { Packages.Kite() },
        Squads =
        {
            new(0, UnitKind.Rifle, 11, 10, 10) { Group = 1, PerRow = 5 },
            new(1, UnitKind.Runner, 12, 30, 10) { Attack = new(8, 10), Delay = 1, Package = Packages.Chaser() }, new(1, UnitKind.Brawler, 3, 31, 10) { At = 14, Attack = new(8, 10), Package = Packages.Chaser() },
        },
    };

    // ---- 9 to 12: enemies that play you

    static Scenario FalseFace() => new()
    {
        Id = "false-face", Title = "False face", Width = 50, Height = 58, Table = TableTop.Dusk, CanEdit = true, Walls = [new(6, 28, 34, 2)],
        Brief = "Two roads again, and lobbers on both that look half dead and easy to finish. Look closer. They're canvas on a cart, with rifles behind them.",
        Hint = "Your rules see a decoy as a badly hurt lobber. You can see it's cloth. Your squad can't, and you can only watch one road.",
        Lesson = "Anything that aims at the weakest or the most dangerous will waste its shots on decoys. Aim at rifles first, or at the nearest.", Answers = [Fault.Aim],
        Given = { Packages.Headhunter(), Packages.Press() },
        Squads =
        {
            new(0, UnitKind.Rifle, 7, 11, 14) { Group = 1 }, new(0, UnitKind.Rifle, 7, 11, 44) { Group = 2 },
            new(1, UnitKind.Decoy, 2, 32, 14) { Attack = new(14, 14), Delay = 2, Package = Packages.Bait() }, new(1, UnitKind.Rifle, 7, 38, 14) { Attack = new(12, 14), Delay = 3, Package = Packages.Behind() },
            new(1, UnitKind.Decoy, 2, 32, 44) { Attack = new(14, 44), Delay = 2, Package = Packages.Bait() }, new(1, UnitKind.Rifle, 7, 38, 44) { Attack = new(12, 44), Delay = 3, Package = Packages.Behind() },
        },
    };

    static Scenario Habits() => new()
    {
        Id = "habits", Title = "They're watching you", Width = 54, Height = 34, Table = TableTop.Snow, CanEdit = true, Walls = [new(25, 11, 2.5f, 12)],
        Brief = "These gunners learn. Dodge twice and they start aiming where you're about to go. So teach them something that isn't true.",
        Hint = "They change after two dodges in a row, and change back when you hold. That works on them as well as it does for them.",
        Lesson = "Count along with them: dodge, dodge, then hold. A rule can ask how many of their last shells were aimed straight.", Answers = [Fault.Shell, Fault.Led],
        Given = { Packages.Sidestep(), Packages.Press() },
        Squads =
        {
            new(0, UnitKind.Rifle, 12, 9, 17) { Group = 1, PerRow = 6 },
            new(1, UnitKind.Lobber, 4, 44, 17) { Package = Packages.Gunner(), PerRow = 5, Attack = new(10, 17), Delay = 5 }, new(1, UnitKind.Rifle, 4, 38, 17) { Package = Packages.Behind(), PerRow = 5, Attack = new(10, 17), Delay = 7 },
        },
    };

    static Scenario ThreeFronts() => new()
    {
        Id = "three-fronts", Title = "Three fronts", Width = 70, Height = 56, CanEdit = true, Walls = [new(26, 18, 26, 2), new(26, 36, 26, 2)],
        Brief = "Three roads, three kinds of trouble, one pair of hands. Set each squad up for what's coming down its road.",
        Hint = "Look before you start: the fight is the same every time, so what you learn from losing stays true.",
        Lesson = "The lobbers need you most. Give the other two squads packages you trust and leave them to it.", Answers = [Fault.Package, Fault.Planted, Fault.Still, Fault.Unused, Fault.Late],
        Given = { Packages.Kite(), Packages.Encircle(), Packages.Sidestep(), Packages.Press() },
        Squads =
        {
            new(0, UnitKind.Rifle, 7, 14, 9) { Group = 1 }, new(0, UnitKind.Brawler, 6, 14, 28) { Group = 2 }, new(0, UnitKind.Rifle, 9, 14, 47) { Group = 3 },
            new(1, UnitKind.Brawler, 6, 60, 9) { Attack = new(12, 9), Delay = 2, Package = Packages.Chaser() }, new(1, UnitKind.Shieldbearer, 5, 60, 28) { Attack = new(12, 28), Delay = 2, Package = Packages.Wall() }, new(1, UnitKind.Lobber, 3, 56, 47) { Attack = new(20, 47), Delay = 4, Package = Packages.Gunner() }, new(1, UnitKind.Runner, 5, 60, 47) { Attack = new(12, 47), Delay = 10, Package = Packages.Pack() },
        },
    };

    static Scenario HomeFire() => new()
    {
        Id = "home-fire", Title = "Home fire", Width = 68, Height = 42, Table = TableTop.Dusk, CanEdit = true, Economy = true, Walls = [new(32, 0, 2, 14), new(32, 28, 2, 14)],
        Brief = "Your first base. Hold for three minutes. The waves keep growing, so your army has to grow too, and every second spent on the barracks is a second away from the front.",
        Hint = "Click a barracks and press Z, X, C or V to train. F3 shows your build plan, which trains units for you. New units join with whatever package their barracks was given.",
        Lesson = "Start a build plan early so money never sits idle, and give each barracks a package so reinforcements arrive ready to fight.", Answers = [Fault.Minerals, Fault.Package, Fault.Planted],
        Given = { Packages.Kite(), Packages.Press(), Packages.Encircle(), Packages.Bombard() }, SurviveFor = 180, StartMinerals = 200, Rally = new(26, 21),
        Minerals = { new(3, 13), new(2.4f, 15.5f), new(2.2f, 18), new(2.2f, 24), new(2.4f, 26.5f), new(3, 29) },
        Squads =
        {
            new(0, UnitKind.Depot, 1, 9, 21) { Protect = true, Group = 5 }, new(0, UnitKind.Barracks, 1, 15, 12) { Group = 4 }, new(0, UnitKind.Barracks, 1, 15, 30) { Group = 4 }, new(0, UnitKind.Worker, 6, 6, 21) { PerRow = 6 },
            new(0, UnitKind.Rifle, 8, 25, 21) { Group = 1, PerRow = 4 },
            new(1, UnitKind.Brawler, 2, 62, 21) { At = 12, Attack = new(9, 21), Package = Packages.Chaser() },
            new(1, UnitKind.Runner, 5, 64, 21) { At = 38, Attack = new(9, 21), Package = Packages.Chaser() },
            new(1, UnitKind.Brawler, 5, 62, 21) { At = 62, Attack = new(9, 21), Package = Packages.Chaser() },
            new(1, UnitKind.Shieldbearer, 3, 62, 21) { At = 92, Attack = new(9, 21), Package = Packages.Wall() }, new(1, UnitKind.Rifle, 5, 65, 21) { At = 93, Attack = new(9, 21), Package = Packages.Behind(), PerRow = 6 },
            new(1, UnitKind.Runner, 10, 64, 21) { At = 122, Attack = new(9, 21), Package = Packages.Chaser(), PerRow = 5 },
            new(1, UnitKind.Brawler, 8, 62, 21) { At = 146, Attack = new(9, 21), Package = Packages.Chaser() }, new(1, UnitKind.Lobber, 3, 65, 21) { At = 147, Attack = new(9, 21), Package = Packages.Gunner() },
        },
    };
}
