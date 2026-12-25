using System.Diagnostics; using System.Globalization; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>Loses a fight with a script of orders, then looks for the last moment that one package key would still have won it.</summary>
public static class Chances
{
    public const string Help = """
        lastchance <fight> "<steps>" [packages]     the steps of "play"; packages is what else is on the keys, such as "Kite, Press"
          "answers" stands for the packages in this fight's worked answer.
          Shows for every key how late one press of it still wins: for sure (a third of a second to spare, and everybody nudged), and by luck.
        lastchance all [part of a name]             every fight, played with each of its own packages in turn and nothing else: what the result card would say
        """;

    public static int Run(string fight, string script, string more)
    {
        if (fight == "all") { All(script); return 0; }
        var s = Play.Fights().FirstOrDefault(x => x.Id == fight); if (s == null) { Console.WriteLine($"No fight called {fight}. There are: {string.Join(", ", Play.Fights().Select(x => x.Id))}"); return 1; }
        try
        {
            var w = Play.One(s, script + "; until", 1, 0, true); if (w.Winner == 0) { Console.WriteLine($"{fight}: won at {Clock(w.Tick)}, so there is nothing to look for."); return 0; }
            var known = Play.Known(s); var keys = w.Log.Select(l => l.Cmd.Package).OfType<Package>().Concat(s.Given).ToList();
            foreach (var n in more.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                if (n != "answers") keys.Add(known.TryGetValue(n, out var p) ? p : throw new FormatException($"No package called {n}. There are: {string.Join(", ", known.Keys)}"));
                else keys.AddRange(Solutions.For.GetValueOrDefault(fight, []).Select(x => x.Package).OfType<Package>().Select((p, i) => { p = p.Clone(); if (p.Name == "Answer") p.Name = $"Answer {i + 1}"; return p; }));
            Show(new(s, w.T, w.Log, keys.DistinctBy(p => p.Name))); return 0;
        }
        catch (FormatException e) { Console.WriteLine(e.Message); return 1; }
    }

    /// <summary>What a player who picks one package and never switches would read on the result card, fight by fight.</summary>
    static void All(string part)
    {
        int lost = 0, had = 0; double work = 0; foreach (var s in Play.Fights().Where(s => !s.Economy && s.Id.Contains(part))) foreach (var p in s.Given.Select(p => p.Name).Prepend("Manual"))
        {
            var w = Play.One(s, (p == "Manual" ? "" : $"pack {p}; ") + "hunt; until", 1, 0, true); if (w.Winner == 0) { Console.WriteLine($"{s.Id,-20}{p,-16}won"); continue; }
            lost++; var sw = Stopwatch.StartNew(); var look = new LastChance(new(s, w.T, w.Log, s.Given)); var c = look.Look(); double secs = sw.Elapsed.TotalSeconds; work += secs; if (c != null) had++;
            Console.WriteLine($"{s.Id,-20}{p,-16}lost {Clock(w.Tick)}   {(c == null ? "no press" : $"{Clock(c.Last)}, from {Clock(c.From)}: {Name(c.Package)} for {Who(c.Squad)}{(c.HandsOff ? ", then hands off" : "")}")}   ({look.Fights} fights, {secs:0.0} s)");
        }
        Console.WriteLine($"{lost} losses, {had} with a last chance. {work / Math.Max(1, lost):0.0} s of looking on average.");
    }

    static void Show(OrderBook book)
    {
        var sw = Stopwatch.StartNew(); var quick = new LastChance(book); var c = quick.Look(); double secs = sw.Elapsed.TotalSeconds; string id = book.Fight.Id;
        Console.WriteLine($"{id}: lost at {Clock(book.End)}. " + (c == null ? "No single key press would have won it." : $"Last chance {Clock(c.Last)}, from {Clock(c.From)}: {Name(c.Package)} for {Who(c.Squad)}{(c.HandsOff ? ", then hands off" : "")}.") + $"   ({quick.Fights} fights in {secs:0.0} s)");
        var full = new LastChance(book); full.Look(all: true);
        foreach (var t in full.Tries.Where(t => t.LastWin >= 0).OrderByDescending(t => t.Chance?.Last ?? -1).ThenByDescending(t => t.LastWin)) Console.WriteLine($"   {Name(t.Package),-20}{Who(t.Squad),-10}{(t.HandsOff ? "hands off" : ""),-11}{(t.Chance is { } x ? "until " + Clock(x.Last) : "never for sure"),-16}by luck until {Clock(t.LastWin)}");
        var none = full.Tries.GroupBy(t => Name(t.Package)).Where(g => g.All(t => t.LastWin < 0)).Select(g => g.Key).ToList(); if (none.Count > 0) Console.WriteLine($"   never: {string.Join(", ", none)}");
    }
    static string Name(Package? p) => p?.Name ?? "Manual";
    static string Who(int? squad) => squad == null ? "everyone" : squad == OrderBook.Loose ? "new units" : $"squad {squad}";
    static string Clock(int tick) => string.Create(CultureInfo.InvariantCulture, $"{tick / World.Rate / 60}:{tick / (float)World.Rate % 60:00.0}");
}
