using Macrocraft.Balance; using Macrocraft.Sim;
// dotnet run -c Release --project tools/balance -- <command>; the commands are listed at the bottom.
System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
var rest = args.Skip(1).ToArray(); int Num(int i, int d) => rest.Length > i && int.TryParse(rest[i], out int v) ? v : d;
switch (args.FirstOrDefault())
{
    case "campaign": CampaignReport.Run(Num(0, 60), rest.Where(a => !int.TryParse(a, out _)).ToArray()); return 0;
    case "play": if (rest.Length < 2) { Console.WriteLine(Play.Help); return 1; } return rest.ElementAtOrDefault(2) == "late" ? Play.Late(rest[0], rest[1], Num(3, 3)) : Play.Run(rest[0], rest[1], Num(2, 1));
    case "lastchance": if (rest.Length < 2) { Console.WriteLine(Chances.Help); return 1; } return Chances.Run(rest[0], rest[1], rest.Length > 2 ? rest[2] : "");
    case "lazy": return LazyReport.Run(rest);
    case "march": return March.Run(rest);
    case "judge": return Judge.Run(rest);
    case "ship": Search.Ship(rest); return 0;
    case "solve": Search.Fights(Num(0, 40), rest.Where(a => !int.TryParse(a, out _)).ToArray()); return 0;
    case "challenges": return ChallengeReport.Run(Num(0, 0), rest.Where(a => !int.TryParse(a, out _)).ToArray());
    case "trace": ChallengeReport.Trace(rest[0], Num(1, 5), rest.Contains("plain"), (ulong)Num(2, 0), rest.FirstOrDefault(a => a.StartsWith("all="))?[4..]); return 0;
    case "endless": EndlessReport.Run(rest); return 0;
    case "war": return WarReport.Run(rest);
    case "plan": foreach (var id in rest.Where(a => !int.TryParse(a, out _))) PlanSearch.Run(id, Num(0, 30)); return 0;
    case "hunt": Search.Run(Num(0, 40), false, rest.Contains("harder")); return 0;
    case "marks": return MarkReport.Run(rest);
    case "vary": return Vary.Run(rest.FirstOrDefault() ?? "", rest.Skip(1).ToArray());
    case "deep": Deep.Hunt(Num(0, 45), Num(1, 0)); return 0;
    case "mixes": foreach (var id in rest) Deep.Mixes(id); return 0;
    case "search": Search.Run(Num(0, 60)); return 0;
    case "captains": CaptainProbe.Run(rest); return 0;
    case "guide": return GuideReport.Run(rest);
    case "dare": return Dare.Run(rest, rest.Select(a => int.TryParse(a, out int n) ? n : 0).FirstOrDefault(n => n > 0, EveryFight.Starts));
    case "rival": RivalReport.Run(rest.FirstOrDefault() ?? "show", Num(1, 1), rest.ElementAtOrDefault(2) ?? "", (int)Num(3, -1)); return 0;
    default: 
        Console.WriteLine("lastchance <fight> \"<steps>\" [packages]   after a loss, the last moment one package key would still have won it");
        Console.WriteLine("campaign [attempts] [fight ids...]  win rates by hand and with packages, and a verdict for each fight");
        Console.WriteLine("lazy <fight> [tries]                 the best that somebody does who never opens the package editor; lazy alone explains, also how to try an edit");
        Console.WriteLine("march [names...]                    how squads move: time, distance, jams, how close together; march film NAME FILE [every] [pictures] draws one");
        Console.WriteLine("judge [fight ids... or a line]      what the player's own fights would say about it: too easy, too hard or right");
        Console.WriteLine("ship [quick] [fight ids...]         simple, shipped and past-champion packages against each fight, unattended; quick: only what the fights hand out");
        Console.WriteLine("solve [seconds] [fight ids...]      different answers to each fight");
        Console.WriteLine("challenges [attempts] [fight ids...] the later fights: quick check, or with attempts the simulated player too");
        Console.WriteLine("plan [seconds] [fight ids...]       looks for a better worked answer to a later fight");
        Console.WriteLine("trace fight [seconds] [plain]       tells one later fight every few seconds");
        Console.WriteLine("hunt [seconds] [harder]             one package that wins every fight, of the campaign or of the harder ones");
        Console.WriteLine("deep [seconds] [copies]             a faster hunt over the campaign alone; with copies, each fight has to be won when shifted too");
        Console.WriteLine("vary <fight> \"<changes>\" ...        other numbers for a fight: what should win it and what should not (vary alone explains)");
        Console.WriteLine("marks [write] [fight ids...]         the marks of mastery of every fight, each with a proof; write puts them into the game; marks check says which are out of date");
        Console.WriteLine("mixes <fight ids...>                a package of its own for each squad: which ones work on which road");
        Console.WriteLine("search [seconds]                    solve, then hunt");
        Console.WriteLine("captains [us=11] [them=6] [react] [Name=value...]   the same two armies under each flag");
        Console.WriteLine("guide [look|check]                  who beats whom for the field guide: measure and write it down, show it, or say what is out of date");
        Console.WriteLine("war                                 the short war: which packages win which of its seven fights");
        Console.WriteLine("dare <packages...|everyone> [campaign|fight ids...] [starts]   one package in every fight with nobody steering, as \"Every fight\" on the packages page counts it");
        Console.WriteLine("rival show|score|mirror [matches]    whole matches against the three rivals"); return 1;
}
