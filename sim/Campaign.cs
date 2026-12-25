using System.Numerics;
namespace Macrocraft.Sim;

public static class Campaign
{
    static readonly Lazy<List<Scenario>> _all = new(() => new() { Overrun(), Ring(), TwoFronts(), ChangeOfPlan(), ShortLeash(), PickYourTarget(), TheBet(), StopRunning(), FalseFace(), Habits(), ThreeFronts(), HomeFire() });
    public static IReadOnlyList<Scenario> All => _all.Value;

    // ---- 1 to 4: packages are handed to you

    static Scenario Overrun() => new()
    {
        Id = "overrun", Title = "Overrun", Width = 44, Height = 30,
        Brief = "Six brawlers are coming for your eight rifles. A rifle that stands still reloads slowly, so move between shots.",
        Hint = "Right-click moves. A, then click, attacks. When your hands aren't enough, press Q to hand your squad the Kite package, then attack.",
        Lesson = "Press Q before you attack. Kite backs off while reloading and stops only to shoot.",
        Given = { Packages.Kite() },
        Squads = { new(0, UnitKind.Rifle, 8, 14, 15) { Group = 1 }, new(1, UnitKind.Brawler, 6, 37, 15) { Attack = new(12, 15), Delay = 2, Package = Packages.Chaser() } },
    };

    static Scenario Ring() => new()
    {
        Id = "ring", Title = "All sides", Width = 44, Height = 30,
        Brief = "Four shieldbearers hold the road. Hitting one from a single side barely hurts. Every extra side you attack from adds damage.",
        Hint = "Your brawlers bunch up when they attack. Encircle makes each one take its own side.",
        Lesson = "Encircle spreads your brawlers around one target at a time.",
        Given = { Packages.Encircle() },
        Squads = { new(0, UnitKind.Brawler, 7, 11, 15) { Group = 1 }, new(1, UnitKind.Shieldbearer, 5, 31, 15) { Attack = new(11, 15), Delay = 3, Package = Packages.Wall(), PerRow = 5 } },
    };

    static Scenario TwoFronts() => new()
    {
        Id = "two-fronts", Title = "Two fronts", Width = 46, Height = 62, Walls = [new(8, 29.5f, 30, 3)],
        Brief = "Two squads, two attacks, at the same moment and too far apart to watch both. You can micro one of them. Something has to look after the other.",
        Hint = "Press 1 or 2 to pick a squad, and press the number twice to look at it. Space jumps to where you're being hit.",
        Lesson = "Give one squad Kite and send it to attack. Then your hands are free for the other.",
        Given = { Packages.Kite() },
        Squads =
        {
            new(0, UnitKind.Rifle, 6, 13, 14) { Group = 1 }, new(0, UnitKind.Rifle, 6, 13, 48) { Group = 2 },
            new(1, UnitKind.Brawler, 4, 38, 14) { Attack = new(12, 14), Delay = 2.5f, Package = Packages.Chaser() }, new(1, UnitKind.Brawler, 4, 38, 48) { Attack = new(12, 48), Delay = 2.5f, Package = Packages.Chaser() },
        },
    };

    static Scenario ChangeOfPlan() => new()
    {
        Id = "change-of-plan", Title = "Change of plan", Width = 52, Height = 32,
        Brief = "First brawlers, then rifles, then runners. Backing away beats the first wave and gets you shot by the second.",
        Hint = "Q is Kite, W is Press. Switch as each wave arrives.",
        Lesson = "Kite the brawlers. Press the rifles, since they out-shoot you if you give ground. Then watch what the runners do.",
        Given = { Packages.Kite(), Packages.Press() },
        Squads =
        {
            new(0, UnitKind.Rifle, 10, 14, 16) { Group = 1, PerRow = 5 },
            new(1, UnitKind.Brawler, 5, 46, 16) { Attack = new(12, 16), Delay = 1, Package = Packages.Chaser() },
            new(1, UnitKind.Rifle, 8, 49, 16) { At = 17, Attack = new(12, 16), Package = Packages.Behind() },
            new(1, UnitKind.Runner, 6, 49, 16) { At = 34, Attack = new(12, 16), Package = Packages.Chaser() },
        },
    };

    // ---- 5 to 8: you edit

    static Scenario ShortLeash() => new()
    {
        Id = "short-leash", Title = "Short leash", Width = 46, Height = 32, CanEdit = true,
        Brief = "The package you're given backs off far too late. Open it and change one number.",
        Hint = "Press F4 to edit your packages. Every number in a rule is a slider.",
        Lesson = "Raise the distance in \"back away until\". Too short and they catch you. Too long and you stop shooting.",
        Given = { Packages.TimidKite() },
        Squads = { new(0, UnitKind.Rifle, 9, 14, 16) { Group = 1 }, new(1, UnitKind.Brawler, 7, 40, 16) { Attack = new(12, 16), Delay = 2, Package = Packages.Chaser() } },
    };

    static Scenario PickYourTarget() => new()
    {
        Id = "pick-your-target", Title = "Pick your target", Width = 52, Height = 34, CanEdit = true,
        Brief = "A line of shields in front, rifles behind it. Shots at the front of a shield mostly bounce off.",
        Hint = "Shields turn slowly and only cover the front. You have a squad that is quick on its feet.",
        Lesson = "Send the runners round the side with a rule that aims at rifles first, while your own rifles keep the shields facing them.",
        Given = { Packages.Kite(), Packages.Headhunter() },
        Squads =
        {
            new(0, UnitKind.Rifle, 8, 12, 17) { Group = 1 }, new(0, UnitKind.Runner, 7, 10, 27) { Group = 2 },
            new(1, UnitKind.Shieldbearer, 4, 36, 17) { Attack = new(12, 17), Delay = 4, Package = Packages.Wall() }, new(1, UnitKind.Rifle, 6, 41, 17) { Attack = new(16, 17), Delay = 4.5f, Package = Packages.Behind(), PerRow = 6 },
        },
    };

    static Scenario TheBet() => new()
    {
        Id = "the-bet", Title = "Dodge or hold", Width = 54, Height = 34, CanEdit = true,
        Brief = "Two batteries of lobbers, one behind the other. The first shoots straight at you. The second shoots where it expects you to jump. You can't see where a shell will land until it's too late.",
        Hint = "Dodging beats a straight shot. Holding still beats a guess. Rules can remember what the last few shells did.",
        Lesson = "Try a reflex: dodge if a shell is coming and their last shells were aimed straight. Otherwise stay put.",
        Given = { Packages.Sidestep(), Packages.Press() },
        Squads =
        {
            new(0, UnitKind.Rifle, 12, 12, 17) { Group = 1, PerRow = 6 },
            new(1, UnitKind.Lobber, 3, 28, 17) { Package = Packages.Straight(), PerRow = 3 }, new(1, UnitKind.Lobber, 4, 47, 17) { Package = Packages.Guesser() },
        },
    };

    static Scenario StopRunning() => new()
    {
        Id = "stop-running", Title = "Stop running", Width = 40, Height = 28, CanEdit = true,
        Brief = "Runners are faster than you, and they hit much harder when you run away. The brawlers behind them would love you to stand still.",
        Hint = "A rule can check what kind of enemy is close. Run from one kind, stand and shoot the other.",
        Lesson = "Put a rule above the kite: if a runner is within 3, aim at runners first and shoot. Kite only the brawlers.",
        Given = { Packages.Kite() },
        Squads =
        {
            new(0, UnitKind.Rifle, 10, 12, 14) { Group = 1, PerRow = 5 },
            new(1, UnitKind.Runner, 9, 34, 14) { Attack = new(12, 14), Delay = 2, Package = Packages.Chaser() }, new(1, UnitKind.Brawler, 5, 36, 14) { Attack = new(12, 14), Delay = 2, Package = Packages.Chaser() },
        },
    };

    // ---- 9 to 12: enemies that play you

    static Scenario FalseFace() => new()
    {
        Id = "false-face", Title = "False face", Width = 52, Height = 34, CanEdit = true,
        Brief = "Those lobbers look half dead and easy to finish. Look again. Some of them are canvas on a cart.",
        Hint = "Your rules see a decoy as a badly hurt lobber. You can see it's cloth. What does it never do?",
        Lesson = "Anything that aims at the weakest or most dangerous will chase the decoys. Aim at the nearest, or at a kind they don't pretend to be.",
        Given = { Packages.Headhunter(), Packages.Press() },
        Squads =
        {
            new(0, UnitKind.Rifle, 10, 11, 17) { Group = 1, PerRow = 5 },
            new(1, UnitKind.Decoy, 3, 33, 17) { Attack = new(14, 17), Delay = 2, Package = Packages.Bait() }, new(1, UnitKind.Rifle, 8, 39, 17) { Attack = new(12, 17), Delay = 3, Package = Packages.Behind() },
        },
    };

    static Scenario Habits() => new()
    {
        Id = "habits", Title = "They're watching you", Width = 54, Height = 34, CanEdit = true, Walls = [new(25, 11, 2.5f, 12)],
        Brief = "These gunners learn. Dodge twice and they start leading you. So let them learn something that isn't true.",
        Hint = "They change after two dodges in a row, and change back when you hold. That works on them as well as it does for them.",
        Lesson = "Count along with them: dodge, dodge, then hold. A rule can ask how many of their last shells were aimed straight.",
        Given = { Packages.Sidestep(), Packages.Bombard() },
        Squads =
        {
            new(0, UnitKind.Rifle, 9, 9, 17) { Group = 1, PerRow = 5 }, new(0, UnitKind.Lobber, 2, 6, 17) { Group = 2 },
            new(1, UnitKind.Lobber, 5, 44, 17) { Package = Packages.Gunner(), PerRow = 5, Attack = new(10, 17), Delay = 5 }, new(1, UnitKind.Rifle, 6, 38, 17) { Package = Packages.Behind(), PerRow = 5, Attack = new(10, 17), Delay = 7 },
        },
    };

    static Scenario ThreeFronts() => new()
    {
        Id = "three-fronts", Title = "Three fronts", Width = 70, Height = 56, CanEdit = true, Walls = [new(26, 18, 26, 2), new(26, 36, 26, 2)],
        Brief = "Three roads, three kinds of trouble, one pair of hands. Set each squad up for what's coming down its road.",
        Hint = "Look before you start: the fight is the same every time, so what you learn from losing stays true.",
        Lesson = "The lobbers need you most. Give the other two squads packages you trust and leave them to it.",
        Given = { Packages.Kite(), Packages.Encircle(), Packages.Sidestep(), Packages.Press() },
        Squads =
        {
            new(0, UnitKind.Rifle, 7, 14, 9) { Group = 1 }, new(0, UnitKind.Brawler, 6, 14, 28) { Group = 2 }, new(0, UnitKind.Rifle, 8, 14, 47) { Group = 3 },
            new(1, UnitKind.Brawler, 6, 60, 9) { Attack = new(12, 9), Delay = 2, Package = Packages.Chaser() }, new(1, UnitKind.Shieldbearer, 5, 60, 28) { Attack = new(12, 28), Delay = 2, Package = Packages.Wall() }, new(1, UnitKind.Lobber, 4, 56, 47) { Attack = new(20, 47), Delay = 4, Package = Packages.Gunner() }, new(1, UnitKind.Runner, 5, 60, 47) { Attack = new(12, 47), Delay = 10, Package = Packages.Pack() },
        },
    };

    static Scenario HomeFire() => new()
    {
        Id = "home-fire", Title = "Home fire", Width = 64, Height = 40, CanEdit = true, Walls = [new(24, 0, 2, 13), new(24, 27, 2, 13)],
        Brief = "A long siege. Hold the gap until help arrives.",
        Hint = "Packages hold the line while you're busy.",
        Lesson = "No one package fits every wave.",
        Given = { Packages.Kite(), Packages.Press(), Packages.Encircle(), Packages.Bombard() }, SurviveFor = 100,
        Squads =
        {
            new(0, UnitKind.Rifle, 10, 14, 20) { Group = 1, PerRow = 5 }, new(0, UnitKind.Shieldbearer, 3, 19, 20) { Group = 2 }, new(0, UnitKind.Lobber, 2, 10, 20) { Group = 3 },
            new(1, UnitKind.Brawler, 5, 58, 20) { Attack = new(12, 20), Delay = 3, Package = Packages.Chaser() }, new(1, UnitKind.Runner, 8, 60, 20) { At = 25, Attack = new(12, 20), Package = Packages.Pack() },
            new(1, UnitKind.Shieldbearer, 3, 56, 20) { At = 45, Attack = new(12, 20), Package = Packages.Wall() }, new(1, UnitKind.Rifle, 6, 60, 20) { At = 46, Attack = new(12, 20), Package = Packages.Behind() }, new(1, UnitKind.Lobber, 3, 60, 20) { At = 70, Attack = new(20, 20), Package = Packages.Gunner() }, new(1, UnitKind.Brawler, 6, 58, 20) { At = 72, Attack = new(12, 20), Package = Packages.Chaser() },
        },
    };
}
