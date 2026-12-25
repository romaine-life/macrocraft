using System.Diagnostics; using System.Globalization; using System.Numerics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>The short war on paper: which packages win which of its fights, and whether one of them wins too many.</summary>
public static class WarReport
{
    static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static Condition Reload => C(Cond.Reloading);
    static UnitKind Kind(string s) => Enum.TryParse<UnitKind>(s.Trim().TrimEnd('s'), true, out var k) ? k : throw new FormatException($"No unit called {s}");

    /// <summary>A rule in a word, such as back4.5, weak or rifle!. Only for trying things out.</summary>
    public static Rule Rule(string code)
    {
        int n = code.Length; while (n > 0 && (char.IsDigit(code[n - 1]) || code[n - 1] == '.')) n--; string w = code[..n]; float? v = n < code.Length ? float.Parse(code[n..], CultureInfo.InvariantCulture) : null;
        if (w.EndsWith('!')) return new(Act.AimType) { Type = Kind(w[..^1]) };
        Rule V(Act a, float d, params Condition[] c) => new(a, c) { Value = v ?? d };
        return w switch
        {
            "near" => new(Act.AimNearest), "weak" => new(Act.AimWeakest), "danger" => new(Act.AimMostDangerous), "squad" => new(Act.AimWithSquad), "fin" => new(Act.AimFinishable), "far" => new(Act.AimFarthest), "crowd" => new(Act.AimCrowd), "share" => V(Act.AimShared, 2),
            "back" => V(Act.BackAway, 4.5f, Reload), "step" => V(Act.Chase, 1.5f, Reload), "spread" => V(Act.Spread, 2, Reload), "side" => new(Act.Surround), "flank" => new(Act.Flank, C(Cond.TargetBeyond, 3)), "gather" => new(Act.Regroup, C(Cond.NoEnemyWithin, 6)), "wait" => new(Act.HoldStill, C(Cond.NoEnemyWithin, v ?? 6)),
            "hurt" => new(Act.BackAway, C(Cond.HealthBelow, v ?? 45)) { Value = 6 }, "bolt" => new(Act.BackAway, C(Cond.EnemyWithin, v ?? 2)) { Value = 7 }, "away" => V(Act.BackAway, 4), "shoo" => new(Act.BackAway, C(Cond.EnemyWithin, v ?? 3.5f, UnitKind.Brawler)) { Value = v ?? 3.5f }, "stand" => new(Act.Shoot, C(Cond.EnemyWithin, v ?? 5, UnitKind.Runner)), "still" => new(Act.HoldStill, Reload),
            "ahead" => new(Act.ShootAhead), "straight" => new(Act.ShootStraight), "learn" => new(Act.ShootAhead, C(Cond.EnemyDodgedInARow, v ?? 2)), "dodge" => new(Act.Dodge, C(Cond.ShellComing)), "hop" => new(Act.Sidestep, C(Cond.HookComing)), "fire" => new(Act.ShootInRange, C(Cond.WeaponReady)), "kegfirst" => new(Act.AimType, C(Cond.EnemyWithin, v ?? 8, UnitKind.Keg)) { Type = UnitKind.Keg },
            "fuse" => new(Act.LightFuse, C(Cond.EnemiesSeen, v ?? 3, null, 1.2f)), "hook" => new(Act.ThrowHook, C(Cond.AbilityReady), C(Cond.TargetClear), C(Cond.TargetBeyond, 2)), "hookahead" => new(Act.ThrowHookAhead, C(Cond.AbilityReady), C(Cond.TargetClear), C(Cond.TargetBeyond, 2)), "mend" => new(Act.MendWorst), "same" => new(Act.MendSame), "field" => new(Act.RaiseField, C(Cond.EnemiesSeen, 2, null, 9)), "tosquad" => new(Act.BackToSquad), "press" => V(Act.Chase, 1.5f),
            _ => throw new FormatException($"No rule called {code}"),
        };
    }
    static Package? Pack(string s) => s.Trim() is "none" ? null : WarRules.Package(s.Trim(), s.Trim() is "" or "plain" ? [] : s.Trim().Split('+').Select(Rule));

    /// <summary>What a player does with one kind of unit: a package from the start, others from some second on, or one for each flag.</summary>
    sealed record Way(string Text)
    {
        public readonly (float From, Package? P)[] Steps = Text.Contains('?') ? [] : Text.Split('>').Select((x, i) => i == 0 ? (0f, Pack(x)) : (float.Parse(x[..x.IndexOf(':')], CultureInfo.InvariantCulture), Pack(x[(x.IndexOf(':') + 1)..]))).ToArray();
        // hound?a:b reads the flag of the nearest captain: a under a hound, b under a ram.
        public readonly (Package? Hound, Package? Ram)? ByFlag = Text.Contains('?') ? (Pack(Text[(Text.IndexOf('?') + 1)..Text.IndexOf(':')]), Pack(Text[(Text.IndexOf(':') + 1)..])) : null;
        public Package? First => ByFlag is { } f ? f.Ram : Steps[0].P;
    }
    sealed record Foe(string Name, Ground Ground, Flag Flag, Dictionary<UnitKind, Package?> Packs);

    static Dictionary<string, string> Parts(string line) => line.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Skip(1).Where(x => x.Contains('=')).ToDictionary(x => x[..x.IndexOf('=')].Trim(), x => x[(x.IndexOf('=') + 1)..].Trim());

    /// <summary>Plays one fight with a way for each kind of unit and nobody at the keyboard. A package that hangs on a flag is changed about half a second after the flag that matters does.</summary>
    static Outcome Play(Scenario s, Tuning t, Dictionary<UnitKind, Way> ways, ulong seed)
    {
        var plain = new Way("plain"); Way Of(UnitKind k) => ways.GetValueOrDefault(k, plain); var now = new Dictionary<UnitKind, Package?>(); bool changes = ways.Values.Any(w => w.ByFlag != null || w.Steps.Length > 1);
        return Runner.Alone(s, t, q => now[q.Kind] = Of(q.Kind).First, seed, .4f, !changes ? null : w =>
        {
            if (w.Tick % 15 != 0 || w.Winner >= 0) return;
            foreach (var g in w.Units.Where(u => u.Team == 0).GroupBy(u => u.Kind).ToList())
            {
                var way = Of(g.Key); Package? want = way.First;
                if (way.ByFlag is { } f) { Vector2 mid = default; foreach (var u in g) mid += u.Pos; mid /= g.Count(); var h = w.Horns.Where(h => w.Get(h.Captain) != null).MinBy(h => Vector2.Distance(w.Get(h.Captain)!.Pos, mid)); want = h == null ? now[g.Key] : h.Flag == Flag.Hound ? f.Hound : f.Ram; }
                else foreach (var (from, p) in way.Steps) if (w.Time >= from) want = p;
                if (!ReferenceEquals(want, now[g.Key])) { now[g.Key] = want; w.Issue(new(0, OrderKind.Idle, g.Select(u => u.Id).ToArray(), SetsPackage: true, Package: want)); w.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), w.Units.Where(u => u.Team == 1).MinBy(e => Vector2.DistanceSquared(e.Pos, g.First().Pos))!.Pos)); }
            }
        });
    }

    /// <summary>Reads armies, enemies and packages from a file and prints who wins against whom. For designing, without building anything again.</summary>
    public static int Try(string file, int starts, float secs)
    {
        var t = new Tuning(); var clock = Stopwatch.StartNew(); var army = new List<(int Round, Troop[] Who)>(); var foes = new List<Foe>(); var rows = new List<(string Name, Dictionary<UnitKind, Way> Ways)>(); var grid = new List<(UnitKind Kind, Way[] Ways)>();
        foreach (var raw in File.ReadAllLines(file))
        {
            string line = raw.Split('#')[0].Trim(); if (line == "") continue; string verb = line.Split([' ', ';'], 2)[0], rest = line[verb.Length..].Trim();
            switch (verb)
            {
                case "army": foreach (var part in rest.Split('/')) { var a = part.Split(':'); army.Add((a.Length > 1 ? int.Parse(a[0]) : 1, a[^1].Split(',').Select(x => x.Trim().Split(' ')).Select(x => new Troop(Kind(x[1]), int.Parse(x[0]))).ToArray())); } break;
                case "foe": { var p = Parts(line); foes.Add(new(rest.Split(';')[0].Trim(), p.TryGetValue("ground", out var g) ? Enum.Parse<Ground>(g, true) : Ground.Open, p.TryGetValue("flag", out var f) ? Enum.Parse<Flag>(f, true) : Flag.None, p.Where(x => x.Key is not ("ground" or "flag" or "at")).ToDictionary(x => Kind(x.Key), x => Pack(x.Value)))); break; }
                case "row": { var p = Parts(line); rows.Add((rest.Split(';')[0].Trim(), p.ToDictionary(x => Kind(x.Key), x => new Way(x.Value)))); break; }
                case "grid": grid.Add((Kind(rest.Split(';')[0]), rest[(rest.IndexOf(';') + 1)..].Split('|').Select(x => new Way(x.Trim())).ToArray())); break;
                default: throw new FormatException($"Don't know {verb}");
            }
        }
        if (grid.Count > 0) { IEnumerable<Dictionary<UnitKind, Way>> all = [new()]; foreach (var (k, ws) in grid) all = all.SelectMany(d => ws.Select(w => new Dictionary<UnitKind, Way>(d) { [k] = w })).ToList(); rows.AddRange(all.Select(d => (string.Join(" ", d.Values.Select(w => w.Text)), d))); }
        Troop[] At(int round) => army.Where(a => a.Round <= round).SelectMany(a => a.Who).GroupBy(a => a.Kind).Select(g => new Troop(g.Key, g.Sum(a => a.Count))).ToArray(); var numbers = At(99).Select(a => a.Kind).ToArray();
        var fights = foes.Select((f, i) => ShortWar.Lay(At(i + 1), f.Ground, f.Flag, k => f.Packs.TryGetValue(k, out var p) ? p : Pack("plain"), numbers)).ToList();
        var win = new int[rows.Count, foes.Count]; var left = new float[rows.Count, foes.Count]; var time = new float[rows.Count, foes.Count]; int done = 0;
        for (int seed = 1; seed <= starts && (seed <= 2 || clock.Elapsed.TotalSeconds * (seed + 1f) / seed < secs); seed++)
        {
            var jobs = Enumerable.Range(0, rows.Count).SelectMany(r => Enumerable.Range(0, foes.Count).Select(f => (R: r, F: f))).ToList(); int sd = seed; var got = Runner.Map(jobs, j => Play(fights[j.F], t, rows[j.R].Ways, (ulong)sd));
            for (int i = 0; i < jobs.Count; i++) { var (r, f) = jobs[i]; if (got[i].Win) { win[r, f]++; left[r, f] += (got[i].Margin - .5f) * 2; } time[r, f] += got[i].Secs; } done++;
        }
        int wide = Math.Min(70, rows.Max(r => r.Name.Length)); Console.WriteLine($"{done} shifted starts each: wins in 100 / army left in 100, seconds. {Runner.Fights} fights in {clock.Elapsed.TotalSeconds:0}s\n{"".PadRight(wide)} {string.Concat(foes.Select((f, i) => $"{(i + 1) + " " + f.Name + (f.Flag == Flag.None ? "" : f.Flag == Flag.Hound ? "+H" : "+R"),12}"))}   won");
        foreach (int r in Enumerable.Range(0, rows.Count).OrderByDescending(r => Enumerable.Range(0, foes.Count).Count(f => win[r, f] * 2 >= done)).ThenByDescending(r => Enumerable.Range(0, foes.Count).Sum(f => win[r, f])))
            Console.WriteLine($"{(rows[r].Name.Length > wide ? rows[r].Name[..wide] : rows[r].Name).PadRight(wide)} {string.Concat(Enumerable.Range(0, foes.Count).Select(f => $"{$"{100 * win[r, f] / done}/{100 * left[r, f] / done:0} {time[r, f] / done:0}s",12}"))}   {Enumerable.Range(0, foes.Count).Count(f => win[r, f] * 2 >= done)}");
        return 0;
    }

    public static int Run(string[] a)
    {
        if (a.Length > 1 && a[0] == "try") try { return Try(a[1], a.Length > 2 ? int.Parse(a[2]) : 24, a.Length > 3 ? float.Parse(a[3]) : 50); } catch (FormatException e) { Console.WriteLine(e.Message); return 1; }
        Console.WriteLine("war try FILE [starts] [seconds]"); return 1;
    }
}
