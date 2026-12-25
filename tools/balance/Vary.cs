using System.Globalization; using System.Numerics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>Tries other numbers for a fight without touching the campaign: each version is a line, and the columns are what should win it and what should not.</summary>
public static class Vary
{
    public const string Help = """
        vary <fight> "<changes>" ...        other numbers for a fight, one line for each version; "" is the fight as it is
          2 count=5 delay=4                 squad 2 as they are listed in the campaign: count, delay, at, x, y, to=12,16
          letpast=2 time=30 hold=40         the whole fight: how many may pass, the time limit, how long to hold out
          several changes to one version are separated by semicolons: "3 count=9; 2 count=2; letpast=2"
        """;

    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    static Vector2 P(string s) { var a = s.Split(','); return new(F(a[0]), F(a[1])); }

    static Scenario Version(Scenario from, string changes)
    {
        var c = new Scenario(); foreach (var f in typeof(Scenario).GetFields().Where(f => !f.IsStatic)) f.SetValue(c, f.GetValue(from)); c.Squads = from.Squads.ToList();
        foreach (var part in changes.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var words = part.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList(); int n = int.TryParse(words[0], out int k) ? k - 1 : -1; if (n >= 0) words.RemoveAt(0);
            foreach (var w in words)
            {
                var (key, v) = (w[..w.IndexOf('=')], w[(w.IndexOf('=') + 1)..]);
                if (n >= 0) c.Squads[n] = key switch { "count" => c.Squads[n] with { Count = int.Parse(v) }, "delay" => c.Squads[n] with { Delay = F(v) }, "at" => c.Squads[n] with { At = F(v) }, "x" => c.Squads[n] with { X = F(v) }, "y" => c.Squads[n] with { Y = F(v) }, "to" => c.Squads[n] with { Attack = P(v) }, _ => throw new ArgumentException($"No idea what {w} is") };
                else switch (key) { case "letpast": c.LetPast = int.Parse(v); break; case "time": c.TimeLimit = F(v); break; case "hold": c.SurviveFor = F(v); break; default: throw new ArgumentException($"No idea what {w} is"); }
            }
        }
        return c;
    }

    public static int Run(string id, string[] versions)
    {
        var from = Campaign.All.FirstOrDefault(s => s.Id == id); if (from == null || versions.Length == 0) { Console.WriteLine(Help); return 1; } var t = new Tuning(); var fights = versions.Select(v => Version(from, v)).ToList();
        var cols = new List<(string Name, Func<Scenario, ulong, float, bool> Win)> { ("ANSWER", (s, k, j) => Solutions.Run(s, k, j, null, Solutions.For[id]).Winner == 0), ("nothing", (s, k, j) => Runner.Untouched(s, t, k, j).Win), ("no pack", (s, k, j) => Runner.Alone(s, t, _ => null, k, j).Win) };
        foreach (var p in from.Given) { cols.Add((p.Name, (s, k, j) => Runner.Alone(s, t, _ => p, k, j).Win)); cols.Add((p.Name + " later", (s, k, j) => Runner.Alone(s, t, _ => p, 1, 0, null, j == 0 ? 0 : k * .25f).Win)); cols.Add((p.Name + " alone", (s, k, j) => Runner.Untouched(s, t, k, j, _ => p).Win)); }
        cols.Add(("all together", (s, k, j) => Runner.Alone(s, t, _ => null, k, j, together: true).Win));
        int plain = cols.Count; foreach (var p in Search.Shipped().Concat(Champions.All).Concat(Contenders.All).DistinctBy(p => p.Name)) cols.Add((p.Name, (s, k, j) => Runner.Alone(s, t, _ => p, k, j).Win));
        var got = Runner.Map(fights.SelectMany(f => cols.SelectMany(c => Enumerable.Range(0, 13).Select(k => (f, c, k)))).ToList(), x => x.c.Win(x.f, x.k == 0 ? 1 : (ulong)x.k, x.k == 0 ? 0 : .4f)).Chunk(13).ToArray();
        Console.WriteLine($"{id}: W won the fight as it is, then how many of 12 shifted copies (\"later\": of 12 moments, a quarter of a second apart, to begin)\n");
        for (int i = 0; i < fights.Count; i++)
        {
            string Say(int n) { var g = got[i * cols.Count + n]; return $"{cols[n].Name} {(g[0] ? "W" : "-")}{g.Skip(1).Count(w => w)}"; }
            int Copies(int n) => got[i * cols.Count + n].Skip(1).Count(w => w);
            Console.WriteLine(versions[i] == "" ? "as it is" : versions[i]); Console.WriteLine("   " + string.Join("  ", Enumerable.Range(0, plain).Select(Say)));
            Console.WriteLine($"   best single packages: {string.Join("  ", Enumerable.Range(plain, cols.Count - plain).OrderByDescending(Copies).Take(5).Select(Say))}. {Enumerable.Range(plain, cols.Count - plain).Count(n => Copies(n) >= 6)} of {cols.Count - plain} win half of them.");
        }
        return 0;
    }
}
