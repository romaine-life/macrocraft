using System.Diagnostics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>Works out who beats whom for the field guide and writes it to sim/StrengthsData.cs. "guide look" only shows the table, "guide check" says what is out of date, and "guide ground" plays the four tables of its page about the ground.</summary>
public static class GuideReport
{
    public static int Run(string[] args)
    {
        var t = new Tuning(); var clock = Stopwatch.StartNew(); const string file = "sim/StrengthsData.cs";
        if (args.Contains("check")) { var bad = Strengths.Stale(t); foreach (var b in bad) Console.WriteLine(b); Console.WriteLine(bad.Count == 0 ? "The field guide's numbers are up to date." : "Run it again without \"check\" to measure everything anew."); return bad.Count == 0 ? 0 : 1; }
        if (args.Contains("ground")) { foreach (var x in GroundGuide.All) for (ulong seed = 1; seed < 4; seed++) { var w = GroundGuide.Build(x.Fight, t, seed); for (int i = 0; i < 90 * 30 && w.Winner < 0; i++) { if (w.Tick % 45 == 0) GroundGuide.Lead(w, x.Fight); w.Step(); } Console.WriteLine($"{x.Name} {seed}: {w.Time:0} s, winner {w.Winner}, ours {w.Units.Count(u => u.Team == 0)}, theirs {w.Units.Count(u => u.Team == 1)}, through {w.Through.Count}, ring {w.HeldSeconds:0}, {w.GoalText()}"); } return 0; }
        if (!File.Exists(file)) { Console.WriteLine("Run this from the top folder of the game."); return 1; }
        if (!args.Contains("look")) { File.WriteAllText(file, Strengths.Measure(t, Console.WriteLine)); Console.WriteLine($"{file} written in {clock.Elapsed.TotalSeconds:0} s."); return 0; }
        var kinds = Strengths.Kinds; Console.WriteLine("            " + string.Join("", kinds.Select(k => k.ToString()[..Math.Min(4, k.ToString().Length)].PadLeft(6))));
        foreach (var a in kinds) Console.WriteLine($"{a,-12}" + string.Join("", kinds.Select(b => (a == b ? "." : Strengths.Of(a, b)?.All.Wins.ToString() ?? "?").PadLeft(6))) + "   " + Strengths.ArmyThen(a));
        foreach (var f in Strengths.TwoFlags) foreach (var p in Strengths.TwoStances) Console.WriteLine($"{p.Name} against a {f}: {Strengths.Of(f, p.Name)?.All.Wins}"); return 0;
    }
}
