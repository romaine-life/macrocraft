using System.Numerics;
namespace Macrocraft.Sim;

public static class Campaign
{
    static readonly Lazy<List<Scenario>> _all = new(() => HomeKeys.Spell(new() { Overrun(), Ring(), TwoFronts(), ChangeOfPlan(), ShortLeash(), PickYourTarget(), TheBet(), StopRunning(), FalseFace(), Habits(), ThreeFronts(), HomeFire() }));
    public static IReadOnlyList<Scenario> All => _all.Value;

    // ---- 1 to 4: packages are handed to you

    /// <summary>
    /// The first minute of the game. Two brawlers in plain sight run at the squad, and it can deal with them. Then the rest come out of the fog, rank after rank.
    /// Stepping back between shots brings down more of them the faster it is done, and hands still run out. The gaps between the ranks are what makes it pay even for slow hands,
    /// and what keeps Kite sure to win even when it is pressed late: a fight that begins again at once has to leave time to find a key.
    /// </summary>
    static Scenario Overrun()
    {
        // The first rank is close enough to be seen from the start, clear of the briefing. They set off late enough to leave time for a key press when a retry starts at once.
        Squad Rank(int count, float x, float delay) => new(1, UnitKind.Brawler, count, x, 14) { Attack = new(13, 14), Delay = delay, PerRow = count, Package = Packages.Chaser() };
        return new()
        {
            Id = "overrun", HandsFirst = true, Title = "Overrun", Width = 48, Height = 28,
            Brief = "Brawlers! The ones you see are only the start. They have to reach you to hurt you. A rifle that stands still reloads slowly, so move between shots.",
            Hint = "Right-click to move. Press A, then click, to attack. Try it by hand.",
            Lesson = "Shoot, step back, shoot again. Hands get tired of that. A package called Kite doesn't. Press {Kite} to give it to your squad, then attack.", Answers = [Fault.Package, Fault.Planted, Fault.Close, Fault.Still, Fault.Walk],
            Given = { Packages.Kite() },
            Squads = { new(0, UnitKind.Rifle, 10, 15, 14) { Group = 1, PerRow = 5 }, Rank(2, 25, 2.9f), Rank(4, 35, 4.6f), Rank(3, 37.5f, 4.6f), Rank(4, 41, 4.6f) },
        };
    }

    /// <summary>
    /// What it is about: a shield stops nothing once six brawlers stand round it, and no hand can send fifteen of them to a side of their own at the same moment.
    /// The numbers belong together. Encircle has to win from any start, a plain attack has to lose from any, and good hands should win one time in four.
    /// They keep their ring until somebody touches it. When each of them set out at whoever came near, it was enough to step up to them and back once, and to fight them as they came.
    /// </summary>
    static Scenario Ring() => new()
    {
        Id = "ring", HandsFirst = true, Title = "All sides", Width = 42, Height = 28, Table = TableTop.Snow, ClearDay = true,
        Brief = "This time the brawlers are yours. Their shieldbearers stand in a ring, backs together, and a shield stops nearly everything that comes from the front. They stay there until you touch one of them. Then all of them come for you.",
        Hint = "Shields only cover the front, and they turn slowly. Try to get round them by hand.",
        Lesson = "On their own, brawlers crowd in on one side, right where the shields are. Encircle sends each one to a different side of the same enemy, and every side adds damage. Press {Encircle}, then attack.", Answers = [Fault.Package, Fault.Shield, Fault.Aim],
        Given = { Packages.Encircle() },
        Squads = { new(0, UnitKind.Brawler, 15, 13, 14) { Group = 1, PerRow = 5 }, new(1, UnitKind.Shieldbearer, 11, 28, 14) { Package = Packages.BackToBack(), Ring = 3 } },
    };

    // The gate is too long to hold from one spot, and only the tower sees far enough to tell which end they are making for. So the south needs somebody who looks, and the north can't have them.
    static Scenario TwoFronts() => new()
    {
        Id = "two-fronts", Title = "Two fronts", Width = 46, Height = 64, Table = TableTop.Snow, Walls = [new(8, 29.5f, 30, 3)], Gates = [new(0, 37, 2, 22)], LetPast = 2,
        Brief = "Two attacks at once, and you can only watch one. In the north, brawlers come for your rifles. In the south, quick runners make for the gate behind your brawlers. It's a long gate, and they know it has two ends.",
        Hint = "Press 1 or 2 to pick a squad, and press the number twice to look at it. Runners stop for whoever stands in their way. Your tower sees them coming.",
        Nudge = "One of these two fights can run without you. Which one?",
        Lesson = "Send squad 1 to attack with Kite and stop watching it. Your eyes belong at the gate: send squad 2 to the end they run for, then back to the middle. Once the north is quiet, bring the rifles to the gate as well: the last ones come at both ends.", Answers = [Fault.Package, Fault.Planted, Fault.Alone, Fault.Still, Fault.Unused, Fault.Late, Fault.Chaser, Fault.Goal],
        Given = { Packages.Kite(), Packages.Encircle() },
        Squads =
        {
            new(0, UnitKind.Rifle, 8, 13, 14) { Group = 1 }, new(0, UnitKind.Brawler, 5, 5.5f, 48) { Group = 2, PerRow = 3 }, new(0, UnitKind.Tower, 1, 28, 48),
            // They stay on the rifles as long as they see any. Once the north has fallen, they walk on to the gate.
            new(1, UnitKind.Brawler, 4, 38, 14) { Attack = new(1, 39.5f), Delay = 2.5f, Package = Packages.Marauder() }, new(1, UnitKind.Brawler, 3, 38, 14) { At = 2, Attack = new(1, 39.5f), Delay = 2.5f, Package = Packages.Marauder() },
            // First at one end, then at the other. In the end at both, when the rifles are free to come down.
            new(1, UnitKind.Runner, 5, 43, 39.5f) { Attack = new(1, 39.5f), Delay = 5, Package = Packages.Raider() }, new(1, UnitKind.Runner, 6, 43, 56.5f) { At = 20, Attack = new(1, 56.5f), Package = Packages.Raider() },
            new(1, UnitKind.Runner, 3, 43, 39.5f) { At = 34, Attack = new(1, 39.5f), Package = Packages.Raider() }, new(1, UnitKind.Runner, 3, 43, 56.5f) { At = 34, Attack = new(1, 56.5f), Package = Packages.Raider() },
        },
    };

    /// <summary>The same brawlers under two flags, and opposite answers. The flags don't take turns: the last wave comes under a hound again, with a ram behind your back.</summary>
    static Scenario ChangeOfPlan() => new()
    {
        Id = "change-of-plan", Title = "Change of plan", Width = 64, Height = 32, Table = TableTop.Dusk,
        Brief = "The same brawlers, but now every band follows a captain with a flag. A ram charges when you stand your ground. A hound charges when you give ground.",
        Hint = "{Kite} is Kite: it backs away between shots. {Hold the line} is Hold the line: it stands and fights. Switch as often as you like. Your rules can't read a flag, but you can.",
        Nudge = "Every captain waits for one mistake, and his flag says which. Find the flag while they're still far off, and don't make it.",
        Lesson = "Kite beats a ram: press {Kite}. Hold the line beats a hound: press {Hold the line}. Look at every flag, to the very last. They don't take turns, and they don't all come from the front.", Answers = [Fault.Horn, Fault.Package, Fault.Planted, Fault.Close, Fault.Far],
        Given = { Packages.Kite(), Packages.HoldTheLine() },
        Squads =
        {
            new(0, UnitKind.Rifle, 13, 30, 16) { Group = 1, PerRow = 5 },
            // Close enough that the first flag can be read before the start. Every band walks the whole lane, so nobody is left standing out of sight.
            new(1, UnitKind.Brawler, 7, 41.4f, 16) { Attack = new(4, 16), Delay = 5, Package = Packages.Chaser(), Captain = Flag.Ram },
            new(1, UnitKind.Brawler, 5, 61, 16) { At = 13, Attack = new(4, 16), Package = Packages.Chaser(), Captain = Flag.Hound },
            new(1, UnitKind.Brawler, 6, 61, 16) { At = 27, Attack = new(4, 16), Package = Packages.Chaser(), Captain = Flag.Hound },
            new(1, UnitKind.Brawler, 4, 3, 16) { At = 27, Attack = new(60, 16), Delay = 8, Package = Packages.Chaser(), Captain = Flag.Ram },
        },
    };

    // ---- 5 to 8: you edit

    /// <summary>
    /// One straight road out of the gate, walled in by rock, and a side road that joins it a little way off. The guards have their orders when the fight begins, so whatever package they
    /// run they go after the carts, up to the far end; the hammers come out of the side road behind their backs. Only the leash in the package brings them home.
    /// </summary>
    static Scenario ShortLeash() => new()
    {
        Id = "short-leash", Title = "Short leash", Width = 48, Height = 36, Table = TableTop.Desert, CanEdit = true, Walls = [new(0, 0, 48, 10.5f), new(0, 21.5f, 13, 14.5f), new(19, 21.5f, 29, 14.5f)], Gates = [new(0, 11, 2, 10)], LetPast = 1,
        Brief = "Your guards have orders to hold the road, and decoys are dancing in front of them. Kite, Press and Encircle all fall for it. Long leash can call them back, but one number in it is wrong.",
        Hint = "Press F4 and open Long leash. Every number in it can be changed.",
        Nudge = "One line in Long leash says how far your guards may go. Press F4 and find it. Would you let them go that far?",
        Lesson = "Lower the number in \"I have strayed more than\". Your guards count from the last spot you sent them to, so don't send them up the road. No rule can see a gate: only you know what they are guarding.", Answers = [Fault.Rule, Fault.Chaser, Fault.Goal],
        Given = { Packages.LongLeash() },
        Squads =
        {
            new(0, UnitKind.Rifle, 9, 10, 16) { Group = 1, Attack = new(10, 16) },
            new(1, UnitKind.Decoy, 2, 19, 16) { Attack = new(44, 16), Package = Packages.ComeAlong() }, new(1, UnitKind.Brawler, 6, 16, 33) { Attack = new(1, 16), Delay = 13.5f, Package = Packages.Raider() },
        },
    };

    static Scenario PickYourTarget() => new()
    {
        Id = "pick-your-target", Title = "Pick your target", Width = 52, Height = 34, CanEdit = true, TimeLimit = 32,
        Brief = "A wall of shields blocks the road, with rifles shooting from behind it. Hits on the front of a shield mostly bounce off. More of them are on the way, so win this before the clock runs out.",
        Hint = "Press is for your rifles. Shield breaker is for your runners, who are quick enough to get round any wall.",
        Nudge = "The first line of Shield breaker says who your runners go for. Press F4 and read it. Is that who is killing you?",
        Lesson = "The shields hardly hurt you. The rifles behind them do. Open Shield breaker, click the word \"shieldbearer\" and pick \"rifle\". Then send both squads in together.", Answers = [Fault.Aim, Fault.Shield], LessonSquad = 2,
        Given = { Packages.Press(), Packages.ShieldBreaker() },
        Squads =
        {
            new(0, UnitKind.Rifle, 10, 12, 17) { Group = 1 }, new(0, UnitKind.Runner, 9, 13, 27) { Group = 2 },
            new(1, UnitKind.Shieldbearer, 5, 29, 17) { Package = Packages.Wall(), PerRow = 5 }, new(1, UnitKind.Rifle, 8, 33, 17) { Package = Packages.Behind(), PerRow = 8 },
        },
    };

    /// <summary>
    /// The same two batteries on both sides of the walls, in opposite order. The jump that saves one squad is what the guns of the other are waiting for, and halfway along it turns round.
    /// One package for everybody loses, one for each squad loses halfway, and a rule about their last shells loses too: it goes by the shells of both sides.
    /// </summary>
    static Scenario TheBet() => new()
    {
        Id = "the-bet", Title = "Dodge or hold", Width = 60, Height = 34, Table = TableTop.Snow, CanEdit = true, TimeLimit = 30, Walls = [new(13, 15.5f, 9, 3), new(30, 15.5f, 20, 3)],
        Brief = "Rows of lobbers stand on both sides of the walls. Some shoot straight at you. Others shoot where you would jump to. They pack up and leave when the clock runs out, so go and get them, on both sides at once.",
        Hint = "Jump away from a straight shot. Walk on under a guess, and it comes down behind you.",
        Nudge = "Always is wrong here, and so is never. Watch where the shells of each row come down, and give every squad the package for the guns in front of it.",
        Lesson = "Both sides of the walls have one row of each kind, but in opposite order. So the right package turns wrong halfway. Change it as soon as the first row in front of that squad is gone.", Answers = [Fault.Shell, Fault.Led, Fault.Package],
        Given = { Packages.AlwaysDodge(), Packages.NeverDodge() },
        Squads =
        {
            new(0, UnitKind.Rifle, 9, 8, 7) { Group = 1, PerRow = 5 }, new(0, UnitKind.Rifle, 9, 8, 27) { Group = 2, PerRow = 5 },
            new(1, UnitKind.Lobber, 6, 24, 7) { Package = Packages.Straight(), PerRow = 6 }, new(1, UnitKind.Lobber, 6, 42, 7) { Package = Packages.Guesser(), PerRow = 6 },
            new(1, UnitKind.Lobber, 6, 24, 27) { Package = Packages.Guesser(), PerRow = 6 }, new(1, UnitKind.Lobber, 6, 42, 27) { Package = Packages.Straight(), PerRow = 6 },
        },
    };

    static Scenario StopRunning() => new()
    {
        Id = "stop-running", Title = "Stop running", Width = 54, Height = 36, Table = TableTop.Desert, CanEdit = true, SurviveFor = 35, Gates = [new(0, 3, 2, 10)], LetPast = 1, Rally = new(6, 8),
        Brief = "Your squad is caught in the open, a long way from its gate, with a pack at its heels. Runners are racing for that gate. Be home before they are.",
        Hint = "{Keep moving} is Keep moving: walk on between shots. {Hold the line} is Hold the line: stand and fight. You'll hear a horn just before the pack charges.",
        Nudge = "First comes the horn, then the charge. The moment between them is yours. What could your soldiers do with it?",
        Lesson = "Send them home with Keep moving on {Keep moving}. When their captain blows his horn, stand with Hold the line on {Hold the line} until he lowers it: he only charges people who run. Or shoot him first, and nobody charges.", Answers = [Fault.Horn, Fault.Goal, Fault.Far, Fault.Walk, Fault.Package, Fault.Planted],
        Given = { Packages.KeepMoving(), Packages.HoldTheLine() },
        Squads =
        {
            new(0, UnitKind.Rifle, 12, 32, 22) { Group = 1, PerRow = 5 },
            new(1, UnitKind.Brawler, 9, 39, 26) { Attack = new(6, 8), PerRow = 3, Package = Packages.Chaser(), Captain = Flag.Hound },
            new(1, UnitKind.Runner, 5, 52, 3) { At = 11, Attack = new(1, 8), Package = Packages.Raider() },
        },
    };

    // ---- 9 to 12: enemies that play you

    /// <summary>
    /// What it is about: to a rule, canvas is a gun. Eyes know better, so the hands belong to the hooks and the packages to everybody else.
    /// Nobody is lured out of this line. The guards used to run at whoever came near, and one step up to them and back brought them out one by one. Now they stay where they are until somebody touches a gun, and then all of them come together.
    /// There are four hooks for three real guns, so one may miss, and there is a spot from which all three can be reached. The guns let people come that near, so there is time to look and to point.
    /// The guards stand far enough back that all the hooks can be thrown before they are in the way of the ropes.
    /// </summary>
    static Scenario FalseFace() => new()
    {
        Id = "false-face", Title = "False face", Width = 44, Height = 30, Table = TableTop.Dusk, CanEdit = true, ClearDay = true,
        Brief = "Ten guns, holding their fire until somebody comes near. Only three are real. The rest are canvas on a cart, with a straw man at the back. You can tell which are which. Your rules can't. The guards behind them wait until you touch a gun. Then they all come.",
        Hint = "A harpooner drags whoever it hooks right out of the line. F throws one hook at the mouse, from whoever is ready and closest to it.",
        Nudge = "To your rules, every gun in that row is real. You can see which ones are canvas. So who should aim the hooks?",
        Lesson = "Give the rifles Kite on {Kite}, and walk the harpooners up to the row first. Point at a real gun and press F, once for each of the three. The first hook brings all the guards, so have the rifles close behind.", Answers = [Fault.Aim, Fault.Package, Fault.Shell],
        Given = { Packages.Kite(), Packages.HookAndHaul() },
        Squads =
        [
            // The hands have the harpooners to look after, so the rifles on either side of them have to manage alone.
            new(0, UnitKind.Rifle, 6, 12, 9) { Group = 1, PerRow = 3 }, new(0, UnitKind.Harpooner, 4, 12.2f, 15) { Group = 2 }, new(0, UnitKind.Rifle, 6, 12, 21) { Group = 3, PerRow = 3 },
            // A one is a gun and a nought is canvas. Canvas looks like a badly hurt gun crew, so it is what rules go for first.
            .. "0011001000".Select((c, i) => new Squad(1, c == '1' ? UnitKind.Lobber : UnitKind.Decoy, 1, i % 2 == 0 ? 22 : 22.6f, 6.45f + 1.9f * i) { Package = c == '1' ? Packages.QuietGun() : Packages.Canvas() }),
            new(1, UnitKind.Brawler, 6, 31, 10) { PerRow = 6, Package = Packages.GunGuard() }, new(1, UnitKind.Brawler, 7, 31, 20) { PerRow = 7, Package = Packages.GunGuard() },
        ],
    };

    static Scenario Habits() => new()
    {
        Id = "habits", Title = "They're watching you", Width = 50, Height = 32, Table = TableTop.Snow, CanEdit = true, TimeLimit = 25, ClearDay = true,
        Brief = "Guns that reach about twice as far as you do. Half of them shell the spot you stand on, the other half the spot you'd run to. And they leave in 25 seconds. But the gunners watch you, and they learn.",
        Hint = "The red line is how far they reach. Watch their eyes when you cross it and turn back.",
        Nudge = "Step over the red line, and turn back when they fire. What does that do to their eyes?",
        Lesson = "Each time you cross the red line and turn back, their eyes sink a little. When they shut, the guns rest for a few seconds. That's your moment: go in with everybody. By hand that takes too long, so use Press on {Press}.", Answers = [Fault.Awake, Fault.Shell, Fault.Led, Fault.Package, Fault.Planted],
        Given = { Packages.Press(), Packages.Sidestep() },
        Squads = { new(0, UnitKind.Rifle, 15, 16, 16) { Group = 1, PerRow = 8 }, new(1, UnitKind.Lobber, 9, 33, 16) { Package = Packages.Watcher(), PerRow = 9 }, new(1, UnitKind.Lobber, 9, 37, 16) { Package = Packages.Watcher(), PerRow = 9 } },
    };

    /// <summary>North: stay. South: go. Those two run on packages. The middle starts easy and then goes dark, and only hands get it back.</summary>
    static Scenario ThreeFronts() => new()
    {
        Id = "three-fronts", Title = "Three fronts", Width = 70, Height = 56, CanEdit = true, Walls = [new(22, 18, 48, 2), new(8, 36, 62, 2), new(24, 8, 30, 1.5f)], Gates = [new(0, 4, 2, 10), new(0, 23, 2, 10)],
        Brief = "Three roads, one pair of hands. In the north a gun will try to draw you away from the gate. In the south, guns roll up behind two guards. In the middle it starts easy. One of these roads will need you in person, and you don't get to pick when.",
        Hint = "Get two roads to run without you. Then you're free when the third one calls.",
        Lesson = "Near a jammer your packages go silent, but your clicks still count. Set up the north and the south so well that you can keep your eyes on the middle.",
        Answers = [Fault.Package, Fault.Jam, Fault.Aim, Fault.Planted, Fault.Still, Fault.Shell, Fault.Unused, Fault.Late, Fault.Chaser, Fault.Goal],
        Given = { Packages.Kite(), Packages.Guard(), Packages.Headhunter(), Packages.Press() },
        Squads =
        {
            new(0, UnitKind.Rifle, 8, 14, 9) { Group = 1 }, new(0, UnitKind.Rifle, 12, 16, 28) { Group = 2, PerRow = 6 }, new(0, UnitKind.Runner, 10, 16, 47) { Group = 3 },
            // North: a gun that wants to be chased, and four who go through the gate as soon as somebody does.
            new(1, UnitKind.Lobber, 1, 40, 4) { Attack = new(12, 6), Package = Packages.FallBack() }, new(1, UnitKind.Brawler, 4, 60, 13) { Attack = new(1, 9), Delay = 4, Package = Packages.Raider() },
            // The middle: four that a good package beats alone, so you look away. Then shields, with two jammers right behind them.
            new(1, UnitKind.Brawler, 4, 48, 28) { Attack = new(1, 28), Delay = 1, Package = Packages.Chaser() }, new(1, UnitKind.Shieldbearer, 4, 60, 28) { Attack = new(1, 28), Delay = 3, Package = Packages.Chaser() }, new(1, UnitKind.Jammer, 2, 62, 28) { Attack = new(1, 28), Delay = 3, Package = Packages.Smother() },
            // The south: whoever fights the guards gets shelled. Left alone, the guns roll on to the northern gate.
            new(1, UnitKind.Lobber, 3, 52, 47) { Attack = new(1, 9), Delay = 2, Package = Packages.Gunner() }, new(1, UnitKind.Brawler, 2, 47, 47) { Attack = new(36, 47), Delay = 2, Package = Packages.Chaser() },
        },
    };

    static Scenario HomeFire() => new()
    {
        Id = "home-fire", Title = "Home fire", Width = 68, Height = 42, Table = TableTop.Dusk, CanEdit = true, Economy = true, Walls = [new(32, 0, 2, 14), new(32, 28, 2, 14)],
        Brief = "Your first base, and night is falling. Keep the depot standing for three minutes. The waves keep growing, so your army has to grow too, and every wave follows a captain's flag. You can't watch the barracks and the road at once.",
        Hint = "Click a barracks and press Z, X, C or V to train. F3 shows a build plan that can do it for you. F2 picks your whole army, new soldiers too.",
        Lesson = "Press Y before you start, and the build plan trains your army. That leaves your eyes free for the flags. A hound and a ram want opposite things from you, and the last wave brings both.", Answers = [Fault.Minerals, Fault.Horn, Fault.Package, Fault.Planted, Fault.Far, Fault.Chase, Fault.Rule],
        Given = { Packages.Kite(), Packages.HoldTheLine(), Packages.Encircle(), Packages.Bombard() }, SurviveFor = 180, StartMinerals = 200, Rally = new(26, 21),
        Minerals = { new(3, 13), new(2.4f, 15.5f), new(2.2f, 18), new(2.2f, 24), new(2.4f, 26.5f), new(3, 29) },
        Squads =
        {
            new(0, UnitKind.Depot, 1, 9, 21) { Protect = true, Group = 5 }, new(0, UnitKind.Barracks, 1, 15, 12) { Group = 4 }, new(0, UnitKind.Barracks, 1, 15, 30) { Group = 4 }, new(0, UnitKind.Worker, 6, 6, 21) { PerRow = 6 },
            new(0, UnitKind.Rifle, 8, 25, 21) { Group = 1, PerRow = 4 },
            // The same men come back under the other flag, so neither who they are nor how many tells you what to do.
            new(1, UnitKind.Brawler, 4, 62, 21) { At = 12, Attack = new(9, 21), Package = Packages.Chaser(), Captain = Flag.Hound },
            new(1, UnitKind.Brawler, 5, 62, 21) { At = 38, Attack = new(9, 21), Package = Packages.Chaser(), PerRow = 5, Captain = Flag.Ram },
            new(1, UnitKind.Runner, 8, 62, 21) { At = 64, Attack = new(9, 21), Package = Packages.Chaser(), PerRow = 5, Captain = Flag.Ram },
            new(1, UnitKind.Brawler, 7, 62, 21) { At = 90, Attack = new(9, 21), Package = Packages.Chaser(), PerRow = 5, Captain = Flag.Hound },
            new(1, UnitKind.Runner, 8, 62, 21) { At = 115, Attack = new(9, 21), Package = Packages.Chaser(), PerRow = 5, Captain = Flag.Hound },
            // The last wave is two in one. The second half follows close behind, and it wants the opposite.
            new(1, UnitKind.Brawler, 6, 62, 21) { At = 139, Attack = new(9, 21), Package = Packages.Chaser(), PerRow = 5, Captain = Flag.Ram }, new(1, UnitKind.Brawler, 7, 64, 21) { At = 139, Delay = 8, Attack = new(9, 21), Package = Packages.Chaser(), PerRow = 5, Captain = Flag.Hound },
        },
    };
}
