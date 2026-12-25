using Macrocraft.Balance;
// dotnet run -c Release --project tools/balance -- campaign [attempts] [fight ids...]
System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
var rest = args.Skip(1).ToArray(); int Num(int i, int d) => rest.Length > i && int.TryParse(rest[i], out int v) ? v : d;
switch (args.FirstOrDefault())
{
    case "campaign": CampaignReport.Run(Num(0, 60), rest.Where(a => !int.TryParse(a, out _)).ToArray()); return 0;
    case "ship": Search.Ship(); return 0;
    case "hunt": Search.Run(Num(0, 40), false); return 0;
    case "search": Search.Run(Num(0, 60)); return 0;
    default: Console.WriteLine("campaign [attempts] [fight ids...]   search [seconds]   matchups"); return 1;
}
