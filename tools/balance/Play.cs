using System.Collections; using System.Globalization; using System.Numerics; using System.Reflection; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>Plays one fight from a script of orders without graphics: the quick way to ask "what happens if".</summary>
public static class Play
{
    public const string Help = """
        play <fight> "<steps>" [copies]     steps are separated by semicolons; copies repeats the fight with slightly shifted starts
          select 2 | select all             which squads the next steps are for (all at first)
          pack Kite | pack none             give them a package by name, as a hotkey would
          edit Kite attack 2 6              set the number in rule 2 of its Attack part to 6, for everyone who has it (attack, alone, reflex)
          attack 34,16 | move 10,20 | hold | stop
          hunt                              from now on, any idle squad attacks the nearest enemy
          wait 5 | until                    let time pass, or play to the end
          say | squads | card | why         print the score, each squad, what the end card says, or that and everything it tested
        """;

    /// <summary>Every fight in the game, wherever it is listed.</summary>
    internal static IEnumerable<Scenario> Fights() => typeof(Scenario).Assembly.GetTypes().SelectMany(t => t.GetMember("All", BindingFlags.Public | BindingFlags.Static))
        .Select(m => m is FieldInfo f ? f.GetValue(null) : m is PropertyInfo p ? p.GetValue(null) : null).OfType<IEnumerable>().SelectMany(e => e.OfType<Scenario>());

    public static int Run(string fight, string script, int copies)
    {
        var s = Fights().FirstOrDefault(x => x.Id == fight); if (s == null) { Console.WriteLine($"No fight called {fight}. There are: {string.Join(", ", Fights().Select(x => x.Id))}"); return 1; }
        try
        {
            if (copies <= 1) { One(s, script, 1, 0, true); return 0; }
            var ends = Runner.Map(Enumerable.Range(1, copies).ToList(), i => One(s, script + "; until", (ulong)i, .4f, false));
            Console.WriteLine($"{fight}: won {ends.Count(w => w.Winner == 0)} of {copies} shifted copies"); return 0;
        }
        catch (FormatException e) { Console.WriteLine(e.Message); return 1; }
    }

    internal static World One(Scenario s, string script, ulong seed, float jitter, bool talk)
    {
        var t = new Tuning(); var w = s.Build(t, seed, jitter); var rec = new Recording(); if (talk) rec.Add(w);
        var known = Known(s);
        int squad = 0; bool hunt = false;
        IEnumerable<Unit> Mine() => w.Units.Where(u => u.Team == 0 && u.Alive && !u.S.Building && u.Kind != UnitKind.Worker);
        int[] Chosen() => Mine().Where(u => squad == 0 || u.Tag == squad).Select(u => u.Id).ToArray();
        void Step()
        {
            if (hunt && w.Tick % 45 == 0)
                foreach (var g in Mine().Where(u => u.Order.Kind == OrderKind.Idle).GroupBy(u => u.Tag))
                {
                    var mid = g.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / g.Count(); var foe = w.Units.Where(u => u.Team == 1).MinBy(u => Vector2.Distance(u.Pos, mid));
                    if ((s.Rally ?? foe?.Pos) is { } at) w.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), at));
                }
            w.Step(); if (talk) rec.Add(w);
        }
        foreach (var raw in script.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            int cut = raw.IndexOf(' '); string verb = cut < 0 ? raw : raw[..cut], arg = cut < 0 ? "" : raw[(cut + 1)..].Trim();
            switch (verb)
            {
                case "select": squad = arg == "all" ? 0 : int.Parse(arg); if (squad > 0 && !w.StartGroups.ContainsKey(squad)) throw new FormatException($"There is no squad {squad}. Squads: {string.Join(", ", w.StartGroups.Keys)}"); break;
                case "pack": w.Issue(new(0, OrderKind.Idle, Chosen(), SetsPackage: true, Package: arg == "none" ? null : Find(arg))); break;
                case "edit":
                {
                    var a = arg.Split(' '); if (a.Length < 4) throw new FormatException("edit needs a package, a part, a rule number and a value"); var part = a[^3] switch { "attack" => Part.Attack, "alone" => Part.LeftAlone, "reflex" => Part.Reflexes, var x => throw new FormatException($"No part called {x}") };
                    var rules = Find(string.Join(' ', a[..^3]))[part]; int n = int.Parse(a[^2]); if (n < 1 || n > rules.Count) throw new FormatException($"That part has {rules.Count} rules"); rules[n - 1].Value = F(a[^1]); break;
                }
                case "attack": w.Issue(new(0, OrderKind.Attack, Chosen(), P(arg))); break;
                case "move": w.Issue(new(0, OrderKind.Move, Chosen(), P(arg))); break;
                case "hold": w.Issue(new(0, OrderKind.Hold, Chosen())); break;
                case "stop": w.Issue(new(0, OrderKind.Idle, Chosen())); break;
                case "hunt": hunt = true; break;
                case "wait": { float to = w.Time + F(arg); while (w.Winner < 0 && w.Time < to) Step(); break; }
                case "until": while (w.Winner < 0) Step(); break;
                case "say": if (talk) Console.WriteLine($"{w.Time,6:0.0}s  {(w.Winner < 0 ? "still fighting" : w.Winner == 0 ? "WON" : "LOST")}  yours: {Side(0)}   theirs: {Side(1)}"); break;
                case "squads": if (talk) foreach (var g in Mine().GroupBy(u => u.Tag).OrderBy(g => g.Key)) { var m = g.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / g.Count(); Console.WriteLine($"         squad {g.Key}: {g.Count()} left at {g.Average(u => u.HpShare):P0} health, around {m.X:0},{m.Y:0}, {string.Join("/", g.Select(u => u.Package?.Name ?? "Manual").Distinct())}, {string.Join("/", g.Select(u => u.Order.Kind).Distinct())}"); } break;
                case "card": case "why":
                    if (!talk) break; if (w.Winner < 0) { Console.WriteLine("         The card comes at the end of the fight."); break; }
                    var q = new Inquest(s, t, w.Log, rec, rec.Frames.Count - 1, w.Log.Select(l => l.Cmd.Package)); var clock = System.Diagnostics.Stopwatch.StartNew(); var story = q.Hold(); foreach (var l in story.Lines) Console.WriteLine("         " + l); if (story.Advice != null) Console.WriteLine("         > " + story.Advice);
                    if (verb == "why") { Console.WriteLine($"         turned at {story.TurnedAt / 30f:0.0}s. {q.Runs} replays in {clock.ElapsedMilliseconds} ms.{(q.Matched ? "" : " The replay did not match.")}"); foreach (var (kind, text, first, mean, ok) in q.Tried.OrderByDescending(x => x.Mean)) Console.WriteLine($"           {(ok ? "yes" : "no "),-4}{kind,-9} first {first:+0.00;-0.00} mean {mean:+0.00;-0.00}  {text}"); }
                    break;
                default: throw new FormatException($"Unknown step \"{raw}\".\n{Help}");
            }
        }
        return w;

        Package Find(string name) => known.TryGetValue(name, out var p) ? p : throw new FormatException($"No package called {name}. There are: {string.Join(", ", known.Keys)}");
        string Side(int team) => string.Join(", ", w.Units.Where(u => u.Team == team && u.Alive).GroupBy(u => u.Kind).Select(g => $"{g.Count()} {t[g.Key].Name.ToLowerInvariant()}")) is { Length: > 0 } x ? x : "nobody";
    }
    internal static Dictionary<string, Package> Known(Scenario s) => Search.Shipped().Concat(s.Given).GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Last().Clone(), StringComparer.OrdinalIgnoreCase);
    static float F(string x) => float.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : throw new FormatException($"\"{x}\" is not a number");
    static Vector2 P(string x) { var a = x.Split(','); if (a.Length != 2) throw new FormatException($"\"{x}\" is not a place; write it as 34,16"); return new(F(a[0]), F(a[1])); }
}
