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
        var notes = new List<string>(); var asks = new List<string>();
        foreach (var s in fights)
        {
            var plain = Runner.Alone(s, t, _ => null);
            var good = Runner.Practise(s, t, BotSkill.Good, false, seeds);
            var casualHand = Runner.Practise(s, t, BotSkill.Casual, false, seeds, from: good.Liked); var expert = Runner.Practise(s, t, BotSkill.Expert, false, seeds, from: good.Liked);
            float dozen = Runner.DozenTries(s, t, BotSkill.Good, seeds);
            var alone = s.Given.Select(p => (p, o: Runner.Alone(s, t, _ => p))).OrderByDescending(x => x.o.Margin).FirstOrDefault();
            var with = Runner.Practise(s, t, BotSkill.Good, true, seeds); var casual = Runner.Practise(s, t, BotSkill.Casual, true, seeds, from: with.Liked);
            string sturdy = alone.p == null ? "" : $" ({Runner.Sturdy(s, t, _ => alone.p):P0})", mark = ""; float decides = with.Wins; Runner.Practised? edited = null; var offered = s;
            if (s.OwnRule) (with, casual) = WithEverything(s, t, seeds, with, casual);
            if (s.CanEdit)
            {
                // First with the worked answer from the tests; if that is not enough, with the best a short search can find.
                offered = Runner.Offering(s, Solutions.For.GetValueOrDefault(s.Id, []).Select(x => x.Package!).Where(p => p != null)); edited = Runner.Practise(offered, t, BotSkill.Good, true, seeds);
                // Where the player has to find the rule, nobody else may find it for them.
                if (edited.Wins <= PackageMin && !s.OwnRule)
                {
                    var found = Runner.Offering(s, Search.Solve(s, t, 4).Best!.Packs); var second = Runner.Practise(found, t, BotSkill.Good, true, seeds);
                    if (second.Wins > edited.Wins) { edited = second; offered = found; mark = "*"; }
                }
                decides = MathF.Max(with.Wins, edited.Wins);
            }
            bool handOk = good.Wins < HandMax, pkgOk = decides > PackageMin, ok = handOk && pkgOk; if (!ok) failed++;
            string why = ok ? "PASS" : "FAIL: " + string.Join(", ", new[] { handOk ? null : "hands win too often", pkgOk ? null : "packages do not win enough" }.Where(x => x != null));
            if (s.OwnRule) { (bool own, why, string more) = OwnRule(s, t, seeds, good, with, casual, edited!, offered); if (own != ok) failed += own ? -1 : 1; asks.Add(more); }
            Console.WriteLine($"{s.Id,-17}{(plain.Win ? "win" : "loss"),8} | {casualHand.Wins,7:P0}{good.Wins,7:P0}{expert.Wins,7:P0}{dozen,12:P0} | {(alone.p == null ? "-" : $"{alone.p.Name} {(alone.o.Win ? "win" : "loss")} {alone.o.Margin:0.00}{sturdy}"),-27} | {with.Wins,6:P0}{casual.Wins,7:P0} | {(edited == null ? "" : edited.Wins.ToString("P0")),6}{mark,-7} | {why}");
            notes.Add($"{s.Id}\n  by hand:       {good.Plan.Words(s.Given)}\n  with given:    {with.Plan.Words(s.Given)}" + (edited == null ? "" : $"\n  with edited:   {edited.Plan.Words(offered.Given)}"));
        }
        Console.WriteLine("\n(12 tries): the good player after only a dozen attempts; for information, not part of the verdict.\nalone: the fixed fight, how clear the result was, and in brackets the share of slightly shifted copies won.\nhand + edited: the worked answer from tests/Solutions.cs is on offer too; * means a short search found something better.");
        if (asks.Count > 0) Console.WriteLine($"\nFights that ask for a rule of the player's own. PASS needs by hand, without the editor (Balance.dll lazy) and hand + everything handed out all under {HandMax:P0}, and with the edit over {PackageMin:P0} for the good and the casual player:\n" + string.Join("\n", asks));
        Console.WriteLine("\nThe plan each good player settled on:\n" + string.Join("\n", notes));
        Console.WriteLine($"\n{fights.Count - failed} of {fights.Count} pass. {Runner.Fights} fights in {sw.Elapsed.TotalSeconds:0}s on {Runner.Threads} threads.");
        return failed;
    }

    /// <summary>The same players with every package that can be on their keys by then, not only with what this fight lends: whichever of the two does better.</summary>
    static (Runner.Practised Good, Runner.Practised Casual) WithEverything(Scenario s, Tuning t, int seeds, Runner.Practised good, Runner.Practised casual)
    {
        var all = Runner.Offering(s, LazyPlayer.OnKeys(s)); var g = Runner.Practise(all, t, BotSkill.Good, true, seeds, effort: 90); var c = Runner.Practise(all, t, BotSkill.Casual, true, seeds, from: g.Liked); return (g.Wins > good.Wins ? g : good, c.Wins > casual.Wins ? c : casual);
    }

    /// <summary>The verdict on a fight that asks for a rule of the player's own. The rule is the worked answer in tests/Solutions.cs.</summary>
    static (bool Ok, string Why, string More) OwnRule(Scenario s, Tuning t, int seeds, Runner.Practised hand, Runner.Practised given, Runner.Practised casualGiven, Runner.Practised edited, Scenario offered)
    {
        var keys = LazyPlayer.OnKeys(s); var steps = Solutions.For.GetValueOrDefault(s.Id, []); var edits = LazyPlayer.Edited(steps, keys);
        if (edits.Count == 0) return (false, "FAIL: tests/Solutions.cs has no edited package for it", $"{s.Id}: tests/Solutions.cs has no edited package for it.");
        var lazy = new LazyPlayer(s, keys); var best = lazy.Search(Math.Min(seeds, 40))[0]; var casual = Runner.Practise(offered, t, BotSkill.Casual, true, seeds, from: edited.Liked);
        // The packages as in the worked answer and one plain order for everybody. Only if that is not enough, plain orders squad by squad.
        var me = new LazyPlayer(s, keys.Concat(edits)); var plain = me.Fresh(me.Fresh(me.Plainest(me.AsIn(steps)), 10, 600000).Take(3).Select(f => f.Plan).ToList(), 40, 700000)[0]; string words = "the same plain order for everybody " + $"{plain.Share:P0}", how = me.Words(plain.Plan); float most = plain.Share;
        if (most < LazyReport.WithEdit) { for (int i = 0; i < edits.Count; i++) { var f = me.Search(Math.Min(seeds, 40), keys.Count + i, swaps: false, wide: .5f, enough: .9f)[0]; if (f.Share > most) (most, how) = (f.Share, me.Words(f.Plan)); } words += $", plain orders squad by squad {most:P0}"; }
        var wrong = new List<string>(); if (hand.Wins >= HandMax) wrong.Add("won by hand"); if (best.Share >= HandMax) wrong.Add("won without the editor"); if (MathF.Max(given.Wins, casualGiven.Wins) >= HandMax) wrong.Add("won with what is handed out");
        if (edited.Wins <= PackageMin) wrong.Add("the edit does not win enough"); if (casual.Wins <= PackageMin) wrong.Add("the edit does not win enough for a casual player");
        string more = $"{s.Id}\n  by hand {hand.Wins:P0}, with everything handed out {given.Wins:P0} (casual {casualGiven.Wins:P0})\n  without the editor {best.Share:P0}: {lazy.Words(best.Plan)}\n  with the edit: good {edited.Wins:P0}, casual {casual.Wins:P0}, {words} (aim for about {LazyReport.WithEdit:P0}): {how}";
        return (wrong.Count == 0, wrong.Count > 0 ? "FAIL: " + string.Join(", ", wrong) : plain.Share < LazyReport.WithEdit - .05f ? $"PASS, but one plain order for everybody wins only {plain.Share:P0} with the edit" : "PASS", more);
    }
}
