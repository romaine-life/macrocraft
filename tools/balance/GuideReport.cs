using System.Diagnostics; using System.Numerics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>Works out who beats whom for the field guide and writes it to sim/StrengthsData.cs. "guide look" only shows the table, "guide check" says what is out of date, "guide ground" plays the four tables of its page about the ground, and "guide hand" plays them the way a player might.</summary>
public static class GuideReport
{
    /// <summary>Simple plans for the four tables, to see whether somebody who plays by hand can win them.</summary>
    static readonly (string Table, string Plan, Action<World, Scenario> Do)[] Plans =
    [
        ("guide-gate", "all by the gate, Hold the line", (w, s) => Go(w, Us(w), new(4.5f, 12.5f), Packages.HoldTheLine())),
        ("guide-gate", "all by the gate, Kite", (w, s) => Go(w, Us(w), new(4.5f, 12.5f), Packages.Kite())),
        ("guide-gate", "four by the gate, five stay on Kite", (w, s) => { Go(w, Us(w).Take(4), new(4, 12.5f), Packages.HoldTheLine()); Go(w, Us(w).Skip(4), new(8, 8), Packages.Kite()); }),
        ("guide-gate", "five by the gate, four stay on Kite", (w, s) => { Go(w, Us(w).Take(5), new(4, 12.5f), Packages.HoldTheLine()); Go(w, Us(w).Skip(5), new(8, 8), Packages.Kite()); }),
        ("guide-ring", "all go where the ring is", (w, s) => Go(w, Us(w), s.SpotAt(w.Time), Packages.HoldTheLine())),
        ("guide-ring", "the same on Kite", (w, s) => Go(w, Us(w), s.SpotAt(w.Time), Packages.Kite())),
        ("guide-walls", "rifles look round the corner", (w, s) => { Go(w, Us(w, UnitKind.Lobber), new(11, 13), Packages.Bombard()); Go(w, Us(w, UnitKind.Rifle), new(13.5f, 18.5f), Packages.HoldTheLine()); }),
        ("guide-walls", "rifles wait beside the lobbers, then look", (w, s) => { bool calm = w.Time > 16; Go(w, Us(w, UnitKind.Lobber), calm ? new(11, 13) : new(6, 12), Packages.Bombard()); Go(w, Us(w, UnitKind.Rifle), calm ? new(13.5f, 18.5f) : new(9, 13), Packages.HoldTheLine()); }),
        ("guide-walls", "the same on Kite", (w, s) => { bool calm = w.Time > 16; Go(w, Us(w, UnitKind.Lobber), calm ? new(11, 13) : new(6, 12), Packages.Bombard()); Go(w, Us(w, UnitKind.Rifle), calm ? new(13.5f, 18.5f) : new(9, 13), Packages.Kite()); }),
        ("guide-fog", "walk in on Kite", (w, s) => Go(w, Us(w), new(23, 15), Packages.Kite())),
        ("guide-fog", "wait on Hold the line, then walk in", (w, s) => Go(w, Us(w), w.Time < 6 ? new(4, 15) : new(23, 15), Packages.HoldTheLine())),
    ];
    static List<Unit> Us(World w, UnitKind? k = null) => w.Units.Where(u => u.Team == 0 && u.Alive && (k == null || u.Kind == k)).OrderBy(u => u.Id).ToList();
    static void Go(World w, IEnumerable<Unit> who, Vector2 to, Package p)
    {
        var l = who.ToList(); var other = l.Where(u => u.Package?.Name != p.Name).Select(u => u.Id).ToArray(); if (other.Length > 0) w.Issue(new(0, OrderKind.Idle, other, SetsPackage: true, Package: p)); var go = l.Where(u => Vector2.Distance(u.Pos, to) > 2.5f && (u.Order.Kind == OrderKind.Idle || Vector2.Distance(u.Order.Spot, to) > .5f)).Select(u => u.Id).ToArray(); if (go.Length > 0) w.Issue(new(0, OrderKind.Attack, go, to));
    }

    public static int Run(string[] args)
    {
        var t = new Tuning(); var clock = Stopwatch.StartNew(); const string file = "sim/StrengthsData.cs";
        if (args.Contains("check")) { var bad = Strengths.Stale(t); foreach (var b in bad) Console.WriteLine(b); Console.WriteLine(bad.Count == 0 ? "The field guide's numbers are up to date." : "Run it again without \"check\" to measure everything anew."); return bad.Count == 0 ? 0 : 1; }
        if (args.Contains("ground")) { foreach (var x in GroundGuide.All) for (ulong seed = 1; seed < 4; seed++) { var w = GroundGuide.Build(x.Fight, t, seed); for (int i = 0; i < 90 * 30 && w.Winner < 0; i++) { if (w.Tick % 45 == 0) GroundGuide.Lead(w, x.Fight); w.Step(); } Console.WriteLine($"{x.Name} {seed}: {w.Time:0} s, winner {w.Winner}, ours {w.Units.Count(u => u.Team == 0)}, theirs {w.Units.Count(u => u.Team == 1)}, through {w.Through.Count}, ring {w.HeldSeconds:0}, {w.GoalText()}"); } return 0; }
        if (args.Contains("hand")) { foreach (var (id, plan, act) in Plans) { var s = GroundGuide.All.First(x => x.Fight.Id == id).Fight; int won = 0, left = 0; float time = 0; string why = ""; const int runs = 16; for (ulong seed = 1; seed <= runs; seed++) { var w = GroundGuide.Build(s, t, seed); for (int i = 0; i < 180 * 30 && w.Winner < 0; i++) { if (w.Tick % 15 == 0) act(w, s); w.Step(); } if (w.Winner == 0) { won++; left += Us(w).Count; } else why = $"{w.Time:0} s, {Us(w).Count} left, {w.Units.Count(u => u.Team == 1)} of theirs, {w.Through.Count} through, {w.GoalText()}"; time += w.Time; } Console.WriteLine($"{id}: {plan}: won {won} of {runs}, {(won > 0 ? left / (float)won : 0):0.0} left, {time / runs:0} s. {(why == "" ? "" : "Lost one like this: " + why)}"); } return 0; }
        if (!File.Exists(file)) { Console.WriteLine("Run this from the top folder of the game."); return 1; }
        if (!args.Contains("look")) { File.WriteAllText(file, Strengths.Measure(t, Console.WriteLine)); Console.WriteLine($"{file} written in {clock.Elapsed.TotalSeconds:0} s."); return 0; }
        var kinds = Strengths.Kinds; Console.WriteLine("            " + string.Join("", kinds.Select(k => k.ToString()[..Math.Min(4, k.ToString().Length)].PadLeft(6))));
        foreach (var a in kinds) Console.WriteLine($"{a,-12}" + string.Join("", kinds.Select(b => (a == b ? "." : Strengths.Of(a, b)?.All.Wins.ToString() ?? "?").PadLeft(6))) + "   " + Strengths.ArmyThen(a));
        foreach (var f in Strengths.TwoFlags) foreach (var p in Strengths.TwoStances) Console.WriteLine($"{p.Name} against a {f}: {Strengths.Of(f, p.Name)?.All.Wins}"); return 0;
    }
}
