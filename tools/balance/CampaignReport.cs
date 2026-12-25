using System.Diagnostics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>The design's central claim, fight by fight: hands alone usually lose, hands with a package usually win.</summary>
public static class CampaignReport
{
    public const float HandMax = .35f, PackageMin = .65f;

    public static int Run(int seeds, string[] only)
    {
        var t = new Tuning(); var sw = Stopwatch.StartNew(); int failed = 0;
        var fights = Campaign.All.Where(s => only.Length == 0 || only.Contains(s.Id)).ToList();
        Console.WriteLine($"Win rates over {seeds} fresh attempts, after hundreds of practice attempts. The fight never varies; the player's hands do.");
        Console.WriteLine($"PASS needs by hand (good) under {HandMax:P0} and hand + packages over {PackageMin:P0}. From fight 5 packages can be edited, so there the better of the two decides: hand + given or hand + edited.\n");
        Console.WriteLine($"{"",-17}{"attack-",8} | {"by hand",-33} | {"best given package",-27} | {"hand + given",-13} | {"hand + edited",-13} |");
        Console.WriteLine($"{"fight",-17}{"move",8} | {"casual",7}{"good",7}{"expert",7}{"(12 tries)",12} | {"alone",-27} | {"good",6}{"casual",7} | {"good",6}{"",7} | verdict");
        var notes = new List<string>();
        foreach (var s in fights)
        {
            var plain = Runner.Alone(s, t, _ => null);
            var good = Runner.Practise(s, t, BotSkill.Good, false, seeds);
            var casualHand = Runner.Practise(s, t, BotSkill.Casual, false, seeds, from: good.Liked); var expert = Runner.Practise(s, t, BotSkill.Expert, false, seeds, from: good.Liked);
            float dozen = Runner.DozenTries(s, t, BotSkill.Good, seeds);
            var alone = s.Given.Select(p => (p, o: Runner.Alone(s, t, _ => p))).OrderByDescending(x => x.o.Margin).FirstOrDefault();
            var with = Runner.Practise(s, t, BotSkill.Good, true, seeds); var casual = Runner.Practise(s, t, BotSkill.Casual, true, seeds, from: with.Liked);
            string sturdy = alone.p == null ? "" : $" ({Runner.Sturdy(s, t, _ => alone.p):P0})", mark = ""; float decides = with.Wins; Runner.Practised? edited = null; var offered = s;
            if (s.CanEdit)
            {
                // First with the worked answer from the tests; if that is not enough, with the best a short search can find.
                offered = Runner.Offering(s, Solutions.For.GetValueOrDefault(s.Id, []).Select(x => x.Package!).Where(p => p != null)); edited = Runner.Practise(offered, t, BotSkill.Good, true, seeds);
                if (edited.Wins <= PackageMin)
                {
                    var found = Runner.Offering(s, Search.Solve(s, t, 4).Best!.Packs); var second = Runner.Practise(found, t, BotSkill.Good, true, seeds);
                    if (second.Wins > edited.Wins) { edited = second; offered = found; mark = "*"; }
                }
                decides = MathF.Max(with.Wins, edited.Wins);
            }
            bool handOk = good.Wins < HandMax, pkgOk = decides > PackageMin, ok = handOk && pkgOk; if (!ok) failed++;
            string why = ok ? "PASS" : "FAIL: " + string.Join(", ", new[] { handOk ? null : "hands win too often", pkgOk ? null : "packages do not win enough" }.Where(x => x != null));
            Console.WriteLine($"{s.Id,-17}{(plain.Win ? "win" : "loss"),8} | {casualHand.Wins,7:P0}{good.Wins,7:P0}{expert.Wins,7:P0}{dozen,12:P0} | {(alone.p == null ? "-" : $"{alone.p.Name} {(alone.o.Win ? "win" : "loss")} {alone.o.Margin:0.00}{sturdy}"),-27} | {with.Wins,6:P0}{casual.Wins,7:P0} | {(edited == null ? "" : edited.Wins.ToString("P0")),6}{mark,-7} | {why}");
            notes.Add($"{s.Id}\n  by hand:       {good.Plan.Words(s.Given)}\n  with given:    {with.Plan.Words(s.Given)}" + (edited == null ? "" : $"\n  with edited:   {edited.Plan.Words(offered.Given)}"));
        }
        Console.WriteLine("\n(12 tries): the good player after only a dozen attempts; for information, not part of the verdict.\nalone: the fixed fight, how clear the result was, and in brackets the share of slightly shifted copies won.\nhand + edited: the worked answer from tests/Solutions.cs is on offer too; * means a short search found something better.");
        Console.WriteLine("\nThe plan each good player settled on:\n" + string.Join("\n", notes));
        Console.WriteLine($"\n{fights.Count - failed} of {fights.Count} pass. {Runner.Fights} fights in {sw.Elapsed.TotalSeconds:0}s on {Runner.Threads} threads.");
        return failed;
    }
}
