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
        Console.WriteLine("(12 tries) is the good player after only a dozen attempts: for information, not part of the verdict.");
        Console.WriteLine($"PASS needs by hand (good) under {HandMax:P0} and hand + packages over {PackageMin:P0}.\n");
        Console.WriteLine($"{"",-17}{"attack-",8} | {"by hand",-33} | {"best given package",-28} | {"hand + packages",-15}");
        Console.WriteLine($"{"fight",-17}{"move",8} | {"casual",7}{"good",7}{"expert",7}{"(12 tries)",12} | {"alone",-28} | {"good",6}{"casual",8} | verdict");
        var notes = new List<string>();
        foreach (var s in fights)
        {
            var plain = Runner.Alone(s, t, _ => null);
            var good = Runner.Practise(s, t, BotSkill.Good, false, seeds);
            var casualHand = Runner.Practise(s, t, BotSkill.Casual, false, seeds, from: good.Liked); var expert = Runner.Practise(s, t, BotSkill.Expert, false, seeds, from: good.Liked); float dozen = Runner.DozenTries(s, t, BotSkill.Good, seeds);
            var alone = s.Given.Select(p => (p, o: Runner.Alone(s, t, _ => p))).OrderByDescending(x => x.o.Margin).FirstOrDefault();
            var with = Runner.Practise(s, t, BotSkill.Good, true, seeds); var casual = Runner.Practise(s, t, BotSkill.Casual, true, seeds, from: with.Liked);
            string sturdy = alone.p == null ? "" : $" ({Runner.Sturdy(s, t, _ => alone.p):P0})";
            bool handOk = good.Wins < HandMax, pkgOk = with.Wins > PackageMin, ok = handOk && pkgOk; if (!ok) failed++;
            string why = ok ? "PASS" : "FAIL: " + string.Join(", ", new[] { handOk ? null : "hands win too often", pkgOk ? null : s.CanEdit ? "given packages not enough (editing is unlocked)" : "packages do not win enough" }.Where(x => x != null));
            Console.WriteLine($"{s.Id,-17}{(plain.Win ? "win" : "loss"),8} | {casualHand.Wins,7:P0}{good.Wins,7:P0}{expert.Wins,7:P0}{dozen,12:P0} | {(alone.p == null ? "-" : $"{alone.p.Name} {(alone.o.Win ? "win" : "loss")} {alone.o.Margin:0.00}{sturdy}"),-28} | {with.Wins,6:P0}{casual.Wins,8:P0} | {why}");
            notes.Add($"{s.Id}\n  by hand:       {good.Plan.Words(s.Given)}\n  with packages: {with.Plan.Words(s.Given)}");
        }
        Console.WriteLine("\n\"alone\" shows the fixed fight, how clear the result was, and in brackets the share of slightly shifted copies won.\n\nThe plan each good player settled on:\n" + string.Join("\n", notes));
        Console.WriteLine($"\n{fights.Count - failed} of {fights.Count} pass. {Runner.Fights} fights in {sw.Elapsed.TotalSeconds:0}s on {Runner.Threads} threads.");
        return failed;
    }
}
