using System.Diagnostics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>The best that somebody does who never opens the package editor, and how much one edited package changes that. For fights that ask for a rule of the player's own.</summary>
public static class LazyReport
{
    public const float Most = .35f, WithEdit = .85f;
    public const string Help = """
        lazy <fight> [tries]                        the best that somebody does who never opens the package editor: any package they have on any squad, one plain
                                                    order each, one change of package at any moment. PASS is under 35 %.
        lazy <fight> with "<package>" [for <squad>] plain orders with one edited package and no change later on, beside the package as it was
        lazy <fight> with "<one>" with "<another>"  a line for each of them
            <package> is a name, or a package as text ("Kite [M1:...]"), or a name with changes after it. The names of the rule pieces are in sim/Package.cs:
              "Long leash; 20 -> 6"                                                                a number, a kind of unit or a rule piece in place of another
              "Long leash; attack 1 = 6"                                                           the number (or the kind of unit) in one rule alone
              "Long leash; 20 -> *", "Long leash; attack 1 = *"                                    every value on the slider of that number, a line for each
              "Shield breaker; shieldbearer -> rifle"
              "Never dodge; + reflex Dodge if ShellComing and EnemyAimedStraightInARow 1"          one more rule, at the top
              "Hold the line; + attack 3 BackAway 4.5 if Reloading and TargetIs Brawler"           one more rule in third place
              "Always dodge; reflex 1 if EnemyAimedStraightInARow 1"                               one more condition for a rule
              "Kite; - attack 2; alone within 8"                                                   a rule less; left alone like Attack, once somebody is within 8
          shelf                                     also what the lists offer besides: packages no fight hands out, and those of beaten enemies
          wide 0.5 | wide 3                         look less hard and quicker, or harder and slower
          best                                      don't stop once it is clear that the fight is won, but look on for the very best
          keep                                      write down what came closest, in tests/LazyBook.cs, for the test that holds the fight to it (start it in the folder of the repository)
        """;

    public static int Run(string[] args)
    {
        var s = args.Length == 0 ? null : Play.Fights().FirstOrDefault(x => x.Id == args[0]); if (s == null) { Console.WriteLine(Help); return 1; }
        var clock = Stopwatch.StartNew(); int tries = 40; float wide = 1, enough = .6f; bool shelf = false, keep = false; var edits = new List<Package>(); int squad = 0;
        for (int i = 1; i < args.Length; i++) switch (args[i])
        {
            case "with": if (++i >= args.Length) { Console.WriteLine(Help); return 1; } try { edits.AddRange(Edits.Read(s, args[i], Search.Shipped())); } catch (FormatException e) { Console.WriteLine(e.Message); return 1; } break;
            case "for": squad = int.Parse(args[++i]); break; case "shelf": shelf = true; break; case "keep": keep = true; break; case "best": enough = 2; break; case "wide": wide = float.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break; default: tries = int.Parse(args[i]); break;
        }
        var packs = shelf ? LazyPlayer.OnShelf(s) : LazyPlayer.OnKeys(s); if (edits.Count > 0) return With(s, packs, edits, squad, tries, wide, clock);
        var me = new LazyPlayer(s, packs); Console.WriteLine($"{s.Id}: the best that somebody does who never opens the package editor. On the keys: {string.Join(", ", packs.Select(p => p.Name))}.");
        var all = me.Search(tries, wide: wide, enough: enough); var best = all[0];
        Console.WriteLine($"\n{(best.Share < Most ? "PASS" : "FAIL")}  {best.Share:P0} of {best.Of} fresh tries. PASS is under {Most:P0}, aim for under 20 %.{(best.Share >= enough - .1f ? " It stopped looking there; with the word best behind it, it looks on for the very best." : "")}\n"); foreach (var f in all.DistinctBy(f => Idea(f.Plan)).Take(6)) Console.WriteLine($"  {f.Share,5:P0} of {f.Of,3}  {me.Words(f.Plan)}");
        if (keep) Keep(s, me, all.DistinctBy(f => Idea(f.Plan)).Take(12)); Console.WriteLine($"\n{me.Fights} fights in {clock.Elapsed.TotalSeconds:0}s."); return best.Share < Most ? 0 : 2;
    }
    /// <summary>Plans that only differ in a second here or there are one idea.</summary>
    static string Idea(LazyPlayer.Plan p) => string.Join(' ', p.Jobs.Select(j => $"{j.Pack},{j.Told},{j.Mark}")) + p.Cue + p.Who + p.To;

    const string Book = "tests/LazyBook.cs";
    /// <summary>Writes down what came closest, for the test that tries it again every time.</summary>
    static void Keep(Scenario s, LazyPlayer me, IEnumerable<LazyPlayer.Found> best)
    {
        if (!File.Exists(Book)) { Console.WriteLine($"\nNot kept: there is no {Book} here. Start this in the folder of the repository."); return; } string text = File.ReadAllText(Book), head = $"        [\"{s.Id}\"] = [";
        string now = head + "\n" + string.Concat(best.Select(f => $"            \"{me.Write(f.Plan).Replace("\\", "\\\\").Replace("\"", "\\\"")}\",\n")) + "        ],\n"; int at = text.IndexOf(head, StringComparison.Ordinal), end = at < 0 ? -1 : text.IndexOf("],\n", at, StringComparison.Ordinal);
        if (end < 0) { at = text.LastIndexOf("    };", StringComparison.Ordinal); now = $"        // {s.Title}\n{now}"; end = at - 3; } File.WriteAllText(Book, text[..at] + now + text[(end + 3)..]); Console.WriteLine($"\nWritten down in {Book} for OwnRuleTests.");
    }

    sealed class Rated { public Package Edit = null!, Was = null!; public LazyPlayer Me = null!; public LazyPlayer.Found Best = null!; public float[] Plain = []; public int Old; }

    static int With(Scenario s, List<Package> packs, List<Package> edits, int squad, int tries, float wide, Stopwatch clock)
    {
        var first = new LazyPlayer(s, packs); int n = first.Squads.Length, on = squad == 0 ? -1 : Array.IndexOf(first.Squads, squad), at = packs.Count; if (squad != 0 && on < 0) { Console.WriteLine($"There is no squad {squad}. Squads: {string.Join(", ", first.Squads)}"); return 1; } var plain = first.PlainOrders(); bool many = edits.Count > 1;
        Console.WriteLine($"{s.Id} with an edited package{(squad == 0 ? "" : $" for squad {squad}")}. Plain orders only, and no package changed later on.");
        var all = new List<Rated>(); foreach (var edit in edits)
        {
            // The one it was made from: the same name, or else whichever of them reads most like it.
            static IEnumerable<string> Rules(Package p) => Enum.GetValues<Part>().SelectMany(x => p[x].Select(r => $"{x} {r.Do} {RuleText.Describe(r)}").Concat(p[x].Select(r => $"{x} {r.Do}"))); string name = edit.Name.Split(';')[0].Trim();
            var was = packs.Find(p => p.Name == name) ?? packs.MaxBy(p => Rules(p).Intersect(Rules(edit)).Count())!; var mine = edit.Clone(); mine.Name = $"{was.Name} as edited"; var me = new LazyPlayer(s, packs.Append(mine)); all.Add(new() { Edit = edit, Was = was, Me = me, Old = packs.IndexOf(was), Plain = me.InTurn(plain.Select(o => Same(o, null)).ToList(), many ? 8 : tries, 300000).Select(f => f.Share).ToArray() });
        }
        // The most promising edit is looked at hardest. What wins with it is tried on the others, and only where that is not enough do they get a search of their own.
        var known = new List<LazyPlayer.Plan>(); foreach (var x in all.OrderByDescending(x => x.Plain.Max()).ThenBy(x => all.IndexOf(x)))
        {
            var found = known.Count == 0 ? null : x.Me.Fresh(known.Take(10).ToList(), 10, 400000); if (found == null || found[0].Share < WithEdit) found = x.Me.Search(many ? 12 : tries, at, on, false, wide * (many ? known.Count == 0 ? .5f : .15f : .6f), .9f).Concat(found ?? []).OrderByDescending(f => f.Share + f.Margin * .01f).ToList();
            known = known.Concat(found.Take(4).Select(f => f.Plan)).DistinctBy(p => p.Key).ToList(); var last = x.Plain.Select((share, i) => (share, i)).OrderByDescending(y => y.share).Take(2).Select(y => Same(plain[y.i], null)).Prepend(found[0].Plan).ToList(); x.Best = x.Me.Fresh(last, tries, 500000)[0];
        }
        if (many)
        {
            Console.WriteLine($"\n  {"best",5}{"plainest",10}{"as it was",11}   the edit   ->   the best plain orders for it"); foreach (var x in all)
            {
                // The packages as in the best orders found, and then the same single order for everybody.
                float plainest = MathF.Max(x.Plain.Max(), x.Best.Plan.Jobs.All(j => j.Pack == at) ? 0 : x.Me.InTurn(plain.Select(o => Same(o, x.Best.Plan)).ToList(), 12, 300000).Max(f => f.Share)); Console.WriteLine($"  {x.Best.Share,5:P0}{plainest,10:P0}{x.Me.InTurn([Before(x.Best.Plan, x)], 12, 500000)[0].Share,11:P0}   {x.Edit.Name}   ->   {x.Me.Words(x.Best.Plan)}");
            }
            int won = all.Count(x => x.Best.Share > CampaignReport.PackageMin); Console.WriteLine($"\n  {won} of {all.Count} win over {CampaignReport.PackageMin:P0}.\n  best: the best plain orders found, squad by squad. plainest: every squad gets the same single order, with the packages handed round as in the best, or the edit for everybody. as it was: the best orders again with the package unedited.");
        }
        else
        {
            var x = all[0]; bool two = x.Best.Plan.Jobs.Any(j => j.Pack != at); Console.WriteLine(); foreach (var line in Sentences(x.Edit)) Console.WriteLine("  " + line); var rows = plain.SelectMany(o => new[] { Same(o, x.Best.Plan), Before(Same(o, two ? x.Best.Plan : null), x) }).Append(Before(x.Best.Plan, x)).ToList(); var got = x.Me.InTurn(rows, tries, 300000);
            Console.WriteLine($"\n  {x.Best.Share,5:P0} with the edit    {x.Me.Words(x.Best.Plan)}\n  {got[^1].Share,5:P0} as it was        the very same orders with {x.Was.Name} as it is handed out\n");
            Console.WriteLine($"  {"everybody gets the same single order",-52}{(squad == 0 ? n == 1 ? "with the edit" : "all on the edit" : $"squad {squad} on the edit"),20}{(two ? "packages as above" : ""),20}{"as it was",12}");
            for (int i = 0; i < plain.Count; i++) Console.WriteLine($"  {x.Me.Does(plain[i]),-52}{x.Plain[i],20:P0}{(two ? got[i * 2].Share.ToString("P0") : ""),20}{got[i * 2 + 1].Share,12:P0}"); Console.WriteLine($"\n  The plainest orders win up to {MathF.Max(x.Plain.Max(), plain.Select((_, i) => got[i * 2].Share).Max()):P0}; aim for about {WithEdit:P0}.");
        }
        Console.WriteLine($"\n{all.Sum(x => x.Me.Fights)} fights in {clock.Elapsed.TotalSeconds:0}s."); return all.Exists(x => x.Best.Share >= WithEdit) ? 0 : 2;

        // Everybody gets the same order, and either everybody carries the edit (or its squad alone, and the others nothing) or the packages are handed round as in a plan.
        LazyPlayer.Plan Same(LazyPlayer.Job o, LazyPlayer.Plan? like) => new(Enumerable.Range(0, n).Select(i => o with { Pack = like != null ? like.Jobs[i].Pack : on < 0 || i == on ? at : -1 }).ToArray()); LazyPlayer.Plan Before(LazyPlayer.Plan p, Rated x) => p with { Jobs = p.Jobs.Select(j => j.Pack == at ? j with { Pack = x.Old } : j).ToArray() };
    }
    static IEnumerable<string> Sentences(Package p)
    {
        foreach (var part in Enum.GetValues<Part>()) if (part == Part.LeftAlone && p.AloneLikeAttack) yield return "Left alone: " + RuleText.DescribeAlone(p); else for (int i = 0; i < p[part].Count; i++) yield return $"{part}: {RuleText.Describe(p[part], i)}";
    }
}
