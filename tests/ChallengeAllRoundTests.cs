using Macrocraft.Balance; using Macrocraft.Sim; using Xunit; using Xunit.Abstractions;

/// <summary>
/// A merge can take the catch out of a harder fight that nobody touched. On 2026-12-24 the captains changed, and one package on everybody suddenly won a fight that had needed a plan. No test said so.
/// Here a handful of the strongest single packages, each of a different sort, play every harder fight with nobody steering. On a PC with ten other things to do it took 22 seconds.
/// </summary>
public class ChallengeAllRoundTests(ITestOutputHelper log)
{
    /// <summary>By number in <see cref="Champions"/>. Every harder fight that any of the fifteen can win is won by at least one of these.</summary>
    static readonly int[] Few = [2, 6, 11, 12, 14];
    /// <summary>How many of them win a fight today. One more is news. Everywhere else a single one is. In Four roads the last of the five wins shifted copies and only just loses the fight as it is.</summary>
    static readonly Dictionary<string, int> Today = new() { ["you-know-this-one"] = 1, ["chase-me"] = 1, ["the-way-out"] = 1, ["four-gates"] = 1, ["the-big-one"] = 1 };
    /// <summary>No package may win more of the fights than this.</summary>
    const int Most = 5;

    static bool Won(Scenario s, Package p, ulong copy) => ChallengeSolutions.Run(s, s.Squads.Where(q => q.Team == 0 && q.Group > 0).Select(q => q.Group).Distinct().Select(g => new ChallengeSolutions.Step(0, g, p)).ToArray(), copy, copy == 1 ? 0 : .4f).Winner == 0;
    /// <summary>The fight as it is, and then one of two slightly shifted copies as well, so a lucky win is no alarm. Most are lost at once, which is what keeps this quick.</summary>
    static bool Wins(Scenario s, Package p) => Won(s, p, 1) && (Won(s, p, 2) || Won(s, p, 3));

    [Fact] public void NoSinglePackageStartsToWinAHarderFight()
    {
        var jobs = Challenges.All.SelectMany(s => Few.Select(n => (Fight: s, Pack: Champions.All[n - 1]))).ToList(); var won = new bool[jobs.Count];
        Parallel.For(0, jobs.Count, i => won[i] = Wins(jobs[i].Fight, jobs[i].Pack));
        var wins = jobs.Where((_, i) => won[i]).ToList(); var news = new List<string>();
        foreach (var g in wins.GroupBy(j => j.Fight)) { log.WriteLine($"{g.Key.Id}: {string.Join(", ", g.Select(j => j.Pack.Name))}"); if (g.Count() > Today.GetValueOrDefault(g.Key.Id)) news.Add($"\"{g.Key.Title}\" is won by {string.Join(" and ", g.Select(j => j.Pack.Name))} on everybody, with nobody steering. {Today.GetValueOrDefault(g.Key.Id)} of the {Few.Length} tried here did before. See the whole row with: tools/balance -- challenges 0 {g.Key.Id}"); }
        foreach (var g in wins.GroupBy(j => j.Pack).Where(g => g.Count() > Most)) news.Add($"{g.Key.Name} wins {g.Count()} of the {Challenges.All.Count} harder fights: {string.Join(", ", g.Select(j => j.Fight.Id))}. {Most} is the most any one package may win.");
        Assert.True(news.Count == 0, "Something these fights stand on has changed: a unit, the movement, a captain, or the fight itself.\n" + string.Join("\n", news));
    }
}
