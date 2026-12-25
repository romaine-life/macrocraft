using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>What the field guide says about the ground, and a small table for each thing on it that a player has to know about. The tables play by themselves in the guide, and can be fought by hand.</summary>
public static class GroundGuide
{
    /// <param name="Short">What it asks of you, in a few words.</param> <param name="Rule">What happens there, in one sentence.</param> <param name="Works">How it works.</param> <param name="Hand">What to do about it.</param> <param name="Marks">What its marks on the ground mean, in the order their signs are drawn.</param> <param name="Has">Whether a fight has one.</param>
    public sealed record Table(string Name, string Short, string Rule, Func<Tuning, string[]> Works, string[] Hand, string[] Marks, Scenario Fight, Func<Scenario, bool> Has);
    static Table[]? _all; public static Table[] All => _all ??= [Gate(), Ring(), Walls(), Fog()];
    static string N(float v) => v.ToString("0.##");

    static Table Gate() => new("Gate", "Keep them off the strip", "An enemy who sets foot on the painted strip is through, and out of the fight.", _ =>
        ["The line at the top of the screen says how many may still get through.", "Only soldiers count. A decoy that gets there means nothing.", "Rules can't see a gate. A package never knows what it is guarding."],
        ["Leave a few by the gate before you send the rest anywhere.", "They stop to fight whoever is close. Stand in their way, not beside it.", "The package Guard stays near the spot you sent it to."],
        ["The gate. The small map shows it too.", "It pulses: the next one through loses you the fight."],
        new()
        {
            Id = "guide-gate", Title = "The gate", Width = 28, Height = 23, Gates = [new(0, 8, 2, 9)], LetPast = 1, CanEdit = true, TimeLimit = 90,
            Brief = "Brawlers come for your rifles, and runners for the gate behind them. Only one may get through.", Hint = "Leave a few rifles by the gate before you send the others.", Given = { Packages.Kite(), Packages.Guard(), Packages.HoldTheLine() },
            Squads = { new(0, UnitKind.Rifle, 11, 9.5f, 7) { Group = 1, PerRow = 5, Package = Packages.Kite() }, new(1, UnitKind.Brawler, 3, 24, 6) { Attack = new(9, 7), Package = Packages.Encircle() }, new(1, UnitKind.Runner, 5, 23, 19.5f) { Attack = new(1, 13), Delay = 6, PerRow = 1, Package = Packages.Raider() } },
        }, s => s.Gates.Length > 0);

    static Table Ring() => new("Ring", "Stand in it", "The seconds count while at least half of your soldiers stand in the ring.", _ =>
        ["The seconds add up. You don't have to hold it in one go.", "Some rings move on. The white edge runs out like a clock.", "The fight is lost as soon as too little time is left."],
        ["Packages that back away walk out of the ring. Hold the line stays in it.", "Send half ahead when the ring is about to move.", "Beat them outside the ring first if there is time to spare."],
        ["Enough of yours stand in it. The seconds count.", "Too few of yours. Nothing counts.", "Where it goes next."],
        new()
        {
            Id = "guide-ring", Title = "The ring", Width = 28, Height = 23, Spots = [new(9.5f, 12), new(18.5f, 12)], SpotSize = 4.2f, SpotEvery = 12, HoldFor = 20, TimeLimit = 44, CanEdit = true,
            Brief = "Hold the ring for 20 seconds, all added up. It moves every 12.", Hint = "Send some of them ahead when the ring is about to move.", Given = { Packages.HoldTheLine(), Packages.Kite(), Packages.StandGuard() },
            Squads = { new(0, UnitKind.Rifle, 10, 8, 12) { Group = 1, PerRow = 5, Package = Packages.HoldTheLine() }, new(1, UnitKind.Brawler, 4, 25, 5) { Attack = new(9.5f, 12), Package = Packages.Encircle() }, new(1, UnitKind.Brawler, 4, 26, 19) { Attack = new(18.5f, 12), At = 13, Package = Packages.Encircle() } },
        }, s => s.Holds);

    static Table Walls() => new("Walls", "Only shells get over", "Rifles and hooks need a clear line. Shells fly over a wall.", t =>
        ["A wall hides whoever stands behind it, until one of yours looks round the corner.", "What one of yours sees, all of them can shell.", "In a gap only a few can fight at a time."],
        ["Keep lobbers behind a wall, and one unit where it can see round it.", "Being shelled from behind a wall? Go round it. Waiting only helps them.", "With few against many, fight in a gap. With many, go round."],
        ["One of your shells comes down here.", "One of theirs does. Walk out of it."],
        new()
        {
            Id = "guide-walls", Title = "Over the wall", Width = 28, Height = 23, Walls = [new(12.5f, 4, 2, 12)], CanEdit = true, TimeLimit = 120,
            Brief = "Your lobbers can't see over the wall, but your rifles can look round it.", Hint = "Keep the rifles where they see the enemy, and out of reach.", Given = { Packages.Bombard(), Packages.HoldTheLine(), Packages.Kite() },
            Squads = { new(0, UnitKind.Lobber, 2, 9, 10.5f) { Group = 1, PerRow = 2, Package = Packages.Bombard() }, new(0, UnitKind.Rifle, 5, 10, 19) { Group = 2, PerRow = 3, Package = Packages.HoldTheLine() }, new(1, UnitKind.Rifle, 4, 19, 8.5f) { PerRow = 2, Package = Packages.HoldTheLine() }, new(1, UnitKind.Rifle, 4, 20, 13) { PerRow = 2, Package = Packages.HoldTheLine() }, new(1, UnitKind.Brawler, 4, 26, 20) { At = 8, Attack = new(9, 12), Package = Packages.Encircle() } },
        }, s => s.Walls.Length > 0);

    static Table Fog() => new("Fog", "You see what they see", "You only see enemies that one of your units can see.", t =>
        [$"A unit sees {N(t[UnitKind.Rifle].Sight)} around it, a lobber {N(t[UnitKind.Lobber].Sight)}, and nothing behind a wall.", "What one of yours sees, all of them know about. So do their packages.", "Buildings stay on the map once you have seen them. The same goes for the enemy."],
        ["Look before you walk in. One runner sees as much as ten rifles.", "Watch the small map. Their dots come out of the fog there first.", "Out of their sight, you can go round them."],
        ["One of yours sees this ground.", "Nobody does. Whoever is there doesn't show."],
        new()
        {
            Id = "guide-fog", Title = "Into the fog", Width = 28, Height = 23, Walls = [new(13, 3, 2, 8)], CanEdit = true, TimeLimit = 120, Table = TableTop.Dusk,
            Brief = "Somebody is out there. Find them before they find you.", Hint = "Look behind the wall before you walk past it.", Given = { Packages.Kite(), Packages.HoldTheLine(), Packages.Press() },
            Squads = { new(0, UnitKind.Rifle, 8, 4, 15) { Group = 1, PerRow = 4, Package = Packages.Kite() }, new(1, UnitKind.Runner, 5, 17.5f, 5) { Package = Packages.Usual(UnitKind.Runner, true) }, new(1, UnitKind.Brawler, 4, 25, 15) { Package = Packages.Usual(UnitKind.Brawler, true) } },
        }, _ => true);

    /// <summary>The few orders somebody gives while a table plays by itself. Asked every second and a half.</summary>
    public static void Lead(World w, Scenario s)
    {
        void Send(int group, Vector2 to) { var us = w.Units.Where(u => u.Team == 0 && u.Tag == group).ToList(); if (us.Count == 0) return; Vector2 mid = default; foreach (var u in us) mid += u.Pos; if (Vector2.Distance(mid / us.Count, to) > 1.2f && us.Any(u => u.Order.Kind == OrderKind.Idle || Vector2.Distance(u.Order.Spot, to) > 1.5f)) w.Issue(new(0, OrderKind.Attack, us.Select(u => u.Id).ToArray(), to)); }
        switch (s.Id)
        {
            // They go for whoever is in front of them, and nobody minds the gate.
            case "guide-gate": Send(1, new(13, 7)); break;
            case "guide-ring": Send(1, s.SpotAt(w.Time)); break;
            case "guide-walls": Send(2, new(15, 18.6f)); break;
            case "guide-fog": Send(1, new(23, 15)); break;
        }
    }
    /// <summary>A simple way to win each table by hand, much as its hint says. A test plays them, so that "Play it yourself" stays fair when units change.</summary>
    public static void ByHand(World w, Scenario s)
    {
        void Put(IEnumerable<Unit> who, Vector2 to, Package p)
        {
            var l = who.ToList(); var other = l.Where(u => u.Package?.Name != p.Name).Select(u => u.Id).ToArray(); if (other.Length > 0) w.Issue(new(0, OrderKind.Idle, other, SetsPackage: true, Package: p));
            var go = l.Where(u => Vector2.Distance(u.Pos, to) > 2.5f && (u.Order.Kind == OrderKind.Idle || Vector2.Distance(u.Order.Spot, to) > .5f)).Select(u => u.Id).ToArray(); if (go.Length > 0) w.Issue(new(0, OrderKind.Attack, go, to));
        }
        var us = w.Units.Where(u => u.Team == 0 && u.Alive).OrderBy(u => u.Id).ToList();
        switch (s.Id)
        {
            case "guide-gate": Put(us.Take(5), new(7, 13), Packages.Guard()); break;
            case "guide-ring": Put(us, s.SpotAt(w.Time), Packages.HoldTheLine()); break;
            // First the brawlers who come round the wall, then a look round the corner.
            case "guide-walls": { bool calm = w.Time > 16; Put(us.Where(u => u.Kind == UnitKind.Lobber), calm ? new(11, 13) : new(6, 12), Packages.Bombard()); Put(us.Where(u => u.Kind == UnitKind.Rifle), calm ? new(13.5f, 18.5f) : new(9, 13), Packages.Kite()); break; }
            case "guide-fog": Put(us, new(23, 15), Packages.Kite()); break;
        }
    }
    /// <summary>Plays a table to its end, by hand or the way the guide shows it.</summary>
    public static World Play(Scenario s, Tuning t, ulong seed, bool hand) { var w = Build(s, t, seed); for (int i = 0; i < (s.TimeLimit + 5) * World.Rate && w.Winner < 0; i++) { if (hand && w.Tick % 15 == 0) ByHand(w, s); else if (!hand && w.Tick % 45 == 0) Lead(w, s); w.Step(); } return w; }
    /// <summary>The way a table is shown: as it is set up, with the enemy hidden only where the fog is what it is about.</summary>
    public static World Build(Scenario s, Tuning t, ulong seed = 1) { var w = s.Build(t, seed); w.NoFog = false; return w; }
}
