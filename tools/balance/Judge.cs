using System.Diagnostics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>What "Is it fair?" of the player's own fights says about any fight: the game's, or one shared as a line of text.</summary>
public static class Judge
{
    public static int Run(string[] what)
    {
        var all = Campaign.All.Concat(Challenges.All).Select(s => (Name: s.Id, S: FightMaker.From(s))).Append((Name: "first", S: FightMaker.Fresh())).ToList();
        foreach (string x in what.Where(x => x.Contains("[F1:"))) { var (f, problem) = FightText.Read(x); if (f == null) { Console.WriteLine(problem); return 1; } all = [(f.Title, f)]; } if (what.Length > 0 && all.Count > 1) all = all.Where(f => what.Contains(f.Name)).ToList(); if (all.Count == 0) { Console.WriteLine("judge [fight ids... | \"line of text\"]"); return 1; }
        foreach (var (name, s) in all)
        {
            var t = Stopwatch.StartNew(); var r = new FightJudge(s, new Tuning()).Rule(); Console.WriteLine($"{name,-20} {r.Fit,-8} attack-move {r.Plain,4:0%}  package {r.Alone,4:0%}  hands {r.Hands,4:0%}  {r.Fights,4} fights {t.Elapsed.TotalSeconds,5:0.0} s  {r.Says}{(r.Does == "" ? "" : $" [{r.Does}]")}");
        }
        return 0;
    }
}
