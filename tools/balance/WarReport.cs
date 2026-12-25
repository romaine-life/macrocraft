using System.Diagnostics; using System.Globalization; using System.Numerics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>The short war on paper: which packages win which of its fights, and whether one of them wins too many.</summary>
public static partial class WarReport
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
        public static Way Of(Package? p) => new("plain") { Only = p }; Package? Only;
        public readonly (float From, Package? P)[] Steps = Text.Contains('?') ? [] : Text.Split('>').Select((x, i) => i == 0 ? (0f, Pack(x)) : (float.Parse(x[..x.IndexOf(':')], CultureInfo.InvariantCulture), Pack(x[(x.IndexOf(':') + 1)..]))).ToArray();
        // hound?a:b reads the flag of the nearest captain: a under a hound, b under a ram.
        public readonly (Package? Hound, Package? Ram)? ByFlag = Text.Contains('?') ? (Pack(Text[(Text.IndexOf('?') + 1)..Text.IndexOf(':')]), Pack(Text[(Text.IndexOf(':') + 1)..])) : null;
        public Package? First => Only ?? (ByFlag is { } f ? f.Ram : Steps[0].P);
    }
    sealed record Foe(string Name, Ground Ground, Flag Flag, Dictionary<UnitKind, Package?> Packs);

    static Dictionary<string, string> Parts(string line) => line.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Skip(1).Where(x => x.Contains('=')).ToDictionary(x => x[..x.IndexOf('=')].Trim(), x => x[(x.IndexOf('=') + 1)..].Trim());

    readonly record struct End(bool Win, float Left, float Secs);
    /// <summary>
    /// Plays one fight with a way for each kind of unit and nobody at the keyboard: everybody is sent at the nearest enemy, and again when they run out of things to do.
    /// A package that hangs on a flag is changed within half a second. The fight ends early once one side has next to nothing left.
    /// </summary>
    /// <param name="click">The kind of enemy that everybody is sent at by hand as soon as one is in sight.</param>
    static End Play(Scenario s, Tuning t, Dictionary<UnitKind, Way> ways, ulong seed, UnitKind? click = null, Spectator? eyes = null)
    {
        Interlocked.Increment(ref Runner.Fights); var plain = new Way("plain"); Way Of(UnitKind k) => ways.GetValueOrDefault(k, plain); var now = new Dictionary<UnitKind, Package?>(); var w = s.Build(t, seed, .4f, q => q.Team == 0 ? now[q.Kind] = Of(q.Kind).First : q.Package); var places = s.Squads.Where(q => q.Team == 1).Select(q => new Vector2(q.X, q.Y)).ToList();
        float Strength(int team) { float x = 0; foreach (var u in w.Units) if (u.Team == team && u.Kind.IsSoldier() && u.Kind != UnitKind.Decoy) x += u.S.Cost * u.HpShare; return x; } float all = Strength(0); int[] clicked = [];
        while (w.Winner < 0)
        {
            if (w.Tick % 15 == 0)
            {
                float a = Strength(0), b = Strength(1); if (a < .06f * all || b < .06f * all) return new(a > b, a > b ? a / all : 0, w.Time);
                Unit? prey = click == null ? null : w.SeenBy(0).Where(e => e.Kind == click).MinBy(e => e.Id);
                foreach (var g in w.Units.Where(u => u.Team == 0).GroupBy(u => u.Kind).ToList())
                {
                    var way = Of(g.Key); Package? want = way.First; Vector2 mid = default; foreach (var u in g) mid += u.Pos; mid /= g.Count();
                    if (way.ByFlag is { } f) { var h = w.Horns.Where(h => w.Get(h.Captain) != null).MinBy(h => Vector2.Distance(w.Get(h.Captain)!.Pos, mid)); want = h == null ? now[g.Key] : h.Flag == Flag.Hound ? f.Hound : f.Ram; } else if (way.Steps.Length > 1) foreach (var (from, p) in way.Steps) if (w.Time >= from) want = p;
                    if (!ReferenceEquals(want, now[g.Key])) { now[g.Key] = want; w.Issue(new(0, OrderKind.Idle, g.Select(u => u.Id).ToArray(), SetsPackage: true, Package: want)); }
                    if (prey != null) { if (g.Any(u => u.Order.Kind != OrderKind.AttackUnit)) w.Issue(new(0, OrderKind.AttackUnit, g.Select(u => u.Id).ToArray(), prey.Pos, prey.Id)); continue; }
                    var idle = g.Where(u => u.Order.Kind == OrderKind.Idle).Select(u => u.Id).ToArray(); if (idle.Length == 0) continue; places.RemoveAll(p => Vector2.Distance(p, mid) < 3);
                    var goal = w.SeenBy(0).Select(e => e.Pos).Concat(w.SeenBy(0).Count == 0 ? places : []).OrderBy(p => Vector2.DistanceSquared(p, mid)).Cast<Vector2?>().FirstOrDefault() ?? new Vector2(w.Rand() * s.Width, w.Rand() * s.Height); w.Issue(new(0, OrderKind.Attack, idle, goal));
                }
            }
            w.Step(); eyes?.See(Glimpse.Of(w));
        }
        return new(w.Winner == 0, w.Winner == 0 ? Strength(0) / all : 0, w.Time);
    }

    /// <summary>Reads armies, enemies and packages from a file and prints who wins against whom. For designing, without building anything again.</summary>
    public static int Try(string file, int starts, float secs)
    {
        var t = new Tuning(); var clock = Stopwatch.StartNew(); var army = new List<(int Round, Troop[] Who)>(); var foes = new List<Foe>(); var rows = new List<(string Name, Dictionary<UnitKind, Way> Ways, UnitKind? Click)>(); var grid = new List<(UnitKind Kind, Way[] Ways)>();
        foreach (var raw in File.ReadAllLines(file))
        {
            string line = raw.Split('#')[0].Trim(); if (line == "") continue; string verb = line.Split([' ', ';'], 2)[0], rest = line[verb.Length..].Trim();
            switch (verb)
            {
                case "army": foreach (var part in rest.Split('/')) { var a = part.Split(':'); army.Add((a.Length > 1 ? int.Parse(a[0]) : 1, a[^1].Split(',').Select(x => x.Trim().Split(' ')).Select(x => new Troop(Kind(x[1]), int.Parse(x[0]))).ToArray())); } break;
                case "foe": { var p = Parts(line); foes.Add(new(rest.Split(';')[0].Trim(), p.TryGetValue("ground", out var g) ? Enum.Parse<Ground>(g, true) : Ground.Open, p.TryGetValue("flag", out var f) ? Enum.Parse<Flag>(f, true) : Flag.None, p.Where(x => x.Key is not ("ground" or "flag" or "at")).ToDictionary(x => Kind(x.Key), x => Pack(x.Value)))); break; }
                case "row": { var p = Parts(line); rows.Add((rest.Split(';')[0].Trim(), p.Where(x => x.Key != "click").ToDictionary(x => Kind(x.Key), x => new Way(x.Value)), p.TryGetValue("click", out var c) ? Kind(c) : null)); break; }
                case "grid": grid.Add((Kind(rest.Split(';')[0]), rest[(rest.IndexOf(';') + 1)..].Split('|').Select(x => new Way(x.Trim())).ToArray())); break;
                default: throw new FormatException($"Don't know {verb}");
            }
        }
        if (grid.Count > 0) { IEnumerable<Dictionary<UnitKind, Way>> all = [new()]; foreach (var (k, ws) in grid) all = all.SelectMany(d => ws.Select(w => new Dictionary<UnitKind, Way>(d) { [k] = w })).ToList(); rows.AddRange(all.Select(d => (string.Join(" ", d.Values.Select(w => w.Text)), d, (UnitKind?)null))); }
        Troop[] At(int round) => army.Where(a => a.Round <= round).SelectMany(a => a.Who).GroupBy(a => a.Kind).Select(g => new Troop(g.Key, g.Sum(a => a.Count))).ToArray(); var numbers = At(99).Select(a => a.Kind).ToArray();
        var fights = foes.Select((f, i) => ShortWar.Lay(At(i + 1), f.Ground, f.Flag, k => f.Packs.TryGetValue(k, out var p) ? p : Pack("plain"), numbers)).ToList();
        int R = rows.Count, F = foes.Count; var win = new int[R, F]; var left = new float[R, F]; var time = new float[R, F]; var n = new int[R]; var still = Enumerable.Range(0, R).ToList(); double lap = 0;
        float Rate(int r, int f) => win[r, f] / (float)Math.Max(1, n[r]); int Good(int r) => Enumerable.Range(0, F).Count(f => Rate(r, f) >= .5f); float Sum(int r) => Enumerable.Range(0, F).Sum(f => Rate(r, f));
        for (int seed = 1; seed <= starts && (seed <= 2 || clock.Elapsed.TotalSeconds + lap < secs); seed++)
        {
            double before = clock.Elapsed.TotalSeconds; var jobs = still.SelectMany(r => Enumerable.Range(0, F).Select(f => (R: r, F: f))).ToList(); int sd = seed; var got = Runner.Map(jobs, j => Play(fights[j.F], t, rows[j.R].Ways, (ulong)sd, rows[j.R].Click));
            for (int i = 0; i < jobs.Count; i++) { var (r, f) = jobs[i]; if (got[i].Win) win[r, f]++; left[r, f] += got[i].Left; time[r, f] += got[i].Secs; } foreach (int r in still) n[r]++; lap = clock.Elapsed.TotalSeconds - before;
            // Only packages that win many fights, or do best in one of them, are worth more time.
            int keep = seed == 2 ? 24 : seed == 5 ? 16 : seed == 9 ? 12 : 0; if (keep == 0 || still.Count <= keep) continue; var good = still.OrderByDescending(Good).ThenByDescending(Sum).Take(keep - F).ToHashSet(); for (int f = 0; f < F; f++) { int at = f; foreach (int r in still.OrderByDescending(r => Rate(r, at)).ThenByDescending(r => left[r, at] / n[r]).Take(2)) good.Add(r); } still = still.Where(good.Contains).ToList();
        }
        int wide = Math.Min(64, rows.Max(r => r.Name.Length)); Console.WriteLine($"wins in 100 / army left in 100, seconds; the last column is how many of the fights it wins at least half the time. {Runner.Fights} fights in {clock.Elapsed.TotalSeconds:0}s\n{"".PadRight(wide)} {string.Concat(foes.Select((f, i) => $"{(i + 1) + " " + f.Name + (f.Flag == Flag.None ? "" : f.Flag == Flag.Hound ? "+H" : "+R"),12}"))}   won  starts");
        foreach (int r in Enumerable.Range(0, R).OrderByDescending(r => n[r] > 5).ThenByDescending(Good).ThenByDescending(Sum).Take(40))
            Console.WriteLine($"{(rows[r].Name.Length > wide ? rows[r].Name[..wide] : rows[r].Name).PadRight(wide)} {string.Concat(Enumerable.Range(0, F).Select(f => $"{$"{100 * Rate(r, f):0}/{100 * left[r, f] / n[r]:0} {time[r, f] / n[r]:0}s",12}"))}   {Good(r)}    {n[r]}");
        for (int f = 0; f < F; f++) { int at = f; var best = Enumerable.Range(0, R).Where(r => n[r] >= Math.Min(5, n.Max())).OrderByDescending(r => Rate(r, at)).ThenByDescending(r => left[r, at] / n[r]).Take(3); Console.WriteLine($"  best against {f + 1} {foes[f].Name}: {string.Join(" | ", best.Select(r => $"{rows[r].Name} {100 * Rate(r, at):0}/{100 * left[r, at] / n[r]:0}"))}"); }
        return 0;
    }

    public static int Run(string[] a)
    {
        if (a.Length > 1 && a[0] == "try") try { return Try(a[1], a.Length > 2 ? int.Parse(a[2]) : 24, a.Length > 3 ? float.Parse(a[3]) : 50); } catch (FormatException e) { Console.WriteLine(e.Message); return 1; }
        if (a.Length > 0 && a[0] == "help") { Console.WriteLine("war [army 1-3] [starts] [seconds]   the table: which packages win which fight\nwar play [army] [wars]              whole wars with three kinds of player\nwar try FILE [starts] [seconds]     armies, enemies and packages from a file"); return 1; }
        if (a.Length > 0 && a[0] == "play") return Wars(a.Length > 1 ? int.Parse(a[1]) - 1 : -1, a.Length > 2 ? int.Parse(a[2]) : 12);
        return Table(a.Length > 0 ? int.Parse(a[0]) - 1 : -1, a.Length > 1 ? int.Parse(a[1]) : 24, a.Length > 2 ? float.Parse(a[2]) : 50);
    }
}
