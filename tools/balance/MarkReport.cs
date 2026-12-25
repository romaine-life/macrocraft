using System.Diagnostics; using System.Numerics; using System.Text.RegularExpressions; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>
/// Which marks each fight has, and how high their bars are. Every mark has to be earned here, by a simulated player or by a setup that is then left alone, and what the
/// usual answer earns anyway is no mark. The bars are not written by hand, so when a fight changes, running this again is all there is to do.
/// </summary>
public static class MarkReport
{
    public const string Help = """
        marks [write] [old] [quick] [for SECONDS] [fight ids...]   which marks every fight has, with a proof for each: how it is earned, and that the usual answer does not earn it
          write     put the result into sim/MasteryTable.cs (only the fights that were played)
          old       only fights that have changed since their marks were proved
          thin      only fights with fewer than two marks; with old, both
          quick     a quarter of the practice: about half a minute for a fight
          for 60    stop between two fights when the time is up
        marks check                            which fights have changed since; takes a few seconds
        """;
    const string File = "sim/MasteryTable.cs"; const int Copies = 8, Fresh = 24;
    /// <summary>A bar is set where practised play makes it about once in five attempts: hard, and sure to be possible.</summary>
    const float Fair = .2f, Rare = .1f, Free = 1 / 3f;

    readonly record struct Go(bool Won, Deeds D, float Worth, float Hp) { public bool Earns(MarkGoal g) => Won && D.Met(g); }
    /// <summary>One way of playing a fight: how it went for real if nothing in it varies, and how it went with shifted starts or other hands.</summary>
    sealed record Way(string Says, Go? Real, Go[] Rest) { public float Rate(MarkGoal g) => Rest.Count(x => x.Earns(g)) / (float)Rest.Length; public float Wins => Rest.Count(x => x.Won) / (float)Rest.Length; public BotPlan? Plan; }
    sealed record Found(MarkGoal Goal, float Rate, string How);
    sealed record Proof(Scenario S, List<Way> Usual, List<Found> Marks, Dictionary<Mark, string> Not, string Line);

    // ------------------------------------------------------------------ the command

    public static int Run(string[] args)
    {
        var all = Campaign.All.Concat(Challenges.All).ToList(); var t = new Tuning(); var clock = Stopwatch.StartNew(); if (args.Contains("check")) return Check(all); float seconds = float.MaxValue, effort = 1; var ids = new List<string>(); bool write = args.Contains("write"), old = args.Contains("old"), few = args.Contains("thin"); for (int i = 0; i < args.Length; i++) if (args[i] == "for") seconds = float.Parse(args[++i]); else if (args[i] == "quick") effort = .25f; else if (args[i] is not ("write" or "old" or "thin")) ids.Add(args[i]);
        var unknown = ids.Where(i => all.All(s => s.Id != i)).ToList(); if (unknown.Count > 0) { Console.WriteLine($"No fight called {string.Join(", ", unknown)}.\n{Help}"); return 1; }
        var fights = all.Where(s => ids.Count == 0 || ids.Contains(s.Id)).ToList(); int thin = 0, done = 0, at = 0; var notes = new List<string>(); Console.WriteLine($"{"fight",-18}{"army",5} | {"usual answer",-30} | {"by hand",-11} | {"lean",-10} | {"quick keys",-10} | {"hands off",-9} | {"clean",-16} | {"swift",-14} | marks");
        foreach (var s in fights)
        {
            // A run that is told how long it may take stops between two fights, and the next one goes on from there.
            if (done > 0 && clock.Elapsed.TotalSeconds * (done + 1) / done > seconds) break; at++; if ((old || few) && !(few && Thin(s) || old && Old(s, t))) continue; done++;
            var p = Prove(s, t, effort); if (p.Marks.Count < 2) thin++; Console.WriteLine($"{p.Line}   {clock.Elapsed.TotalSeconds:0}s"); if (write) Write(s, t, p.Marks.Select(m => m.Goal).ToArray());
            notes.Add($"{s.Title}\n" + string.Join("\n", p.Marks.Select(m => $"  {Mastery.Name(m.Goal.Mark)}: {Mastery.Asks(m.Goal, s)}. {m.How}").Concat(p.Not.Select(n => $"  no {Mastery.Name(n.Key)}: {n.Value}"))));
        }
        Console.WriteLine($"\nHow each is earned:\n{string.Join("\n", notes)}\n\n{(thin == 0 ? "Each has two or three marks" : $"{thin} with fewer than two marks")}. {clock.Elapsed.TotalSeconds:0}s on {Runner.Threads} threads, {Runner.Fights} fights.{(write ? $" Written to {File}." : "")}{(at < fights.Count ? $" Still to look at: {string.Join(' ', fights.Skip(at).Select(s => s.Id))}" : "")}"); return thin == 0 ? 0 : 1;
    }
    static string Where() { string dir = Directory.GetCurrentDirectory(); while (!System.IO.File.Exists(Path.Combine(dir, File))) dir = Path.GetDirectoryName(dir) ?? throw new FileNotFoundException("Run this from inside the project: " + File); return Path.Combine(dir, File); }
    /// <summary>What the file says right now, which is newer than what this program was built with if it has written to it since.</summary>
    static Dictionary<string, (uint Proved, string Line)> Said() => System.IO.File.ReadAllLines(Where()).Select(l => (l, m: Regex.Match(l, "\\[\"(.+?)\"\\] = \\(0x[0-9a-f]+, 0x([0-9a-f]+), \\[(.*)\\]\\),"))).Where(x => x.m.Success).ToDictionary(x => x.m.Groups[1].Value, x => (Convert.ToUInt32(x.m.Groups[2].Value, 16), x.l));
    static bool Old(Scenario s, Tuning t) => !Said().TryGetValue(s.Id, out var had) || had.Proved != Version(s, t);

    static bool Thin(Scenario s) => !Said().TryGetValue(s.Id, out var had) || Regex.Count(had.Line, "Mark\\.") < 2;

    static int Check(List<Scenario> all)
    {
        var t = new Tuning(); var said = Said(); var old = new List<string>(); foreach (var s in all)
        {
            bool has = said.TryGetValue(s.Id, out var had); var marks = Regex.Matches(had.Line ?? "", "Mark\\.(\\w+)(?:, (\\d+))?").Select(m => m.Groups[1].Value + (m.Groups[2].Success ? " " + m.Groups[2].Value : "")).ToList(); string state = !has ? "never proved" : had.Proved != Version(s, t) ? "changed since" : marks.Count < 2 ? "fewer than two marks" : "up to date";
            if (state is "never proved" or "changed since") old.Add(s.Id); Console.WriteLine($"{s.Id,-18} {state,-22} {string.Join(", ", marks)}");
        }
        Console.WriteLine(old.Count == 0 ? "All proved." : $"{old.Count} to prove again: marks write {string.Join(' ', old)}   (or: marks write old)"); return old.Count == 0 ? 0 : 1;
    }

    /// <summary>The fight and the numbers of the game, and how the usual answers go: the rules of the game are code, so a change of those shows only when somebody plays.</summary>
    static uint Version(Scenario s, Tuning t) => Mastery.Hash(string.Join("|", Usual(s, t, false).Select(u => FormattableString.Invariant($"{u.Real!.Value.Won} {u.Real.Value.D.Lost} {u.Real.Value.D.Time} {u.Real.Value.Hp}"))), Mastery.Print(s, t));

    static void Write(Scenario s, Tuning t, MarkGoal[] goals)
    {
        string path = Where();
        // One line for each fight, in the order of the lists, so two people proving different fights do not get in each other's way.
        var lines = System.IO.File.ReadAllLines(path).ToList(); int from = lines.FindIndex(l => l == "    {"), to = lines.FindIndex(l => l == "    };"); var had = lines[(from + 1)..to].Select(l => (Id: Regex.Match(l, "\\[\"(.+?)\"\\]").Groups[1].Value, Line: l)).ToDictionary(x => x.Id, x => x.Line);
        had[s.Id] = $"        [\"{s.Id}\"] = (0x{Mastery.Print(s, t):x8}, 0x{Version(s, t):x8}, [{string.Join(", ", goals.Select(g => $"new(Mark.{g.Mark}{(g.Mark is not (Mark.ByHand or Mark.HandsOff) ? $", {g.Bar}" : "")})"))}]),";
        lines.RemoveRange(from + 1, to - from - 1); lines.InsertRange(from + 1, Campaign.All.Concat(Challenges.All).Where(x => had.ContainsKey(x.Id)).Select(x => had[x.Id])); System.IO.File.WriteAllLines(path, lines);
    }

    // ------------------------------------------------------------------ one fight

    static Proof Prove(Scenario s, Tuning t, float effort)
    {
        int army = Mastery.Army(s); var marks = new List<Found>(); var not = new Dictionary<Mark, string>(); string cHand = "", cOff = "", cClean = "", cSwift = ""; var hands = new List<(Way Way, string Who)>();
        // The usual answers: what the briefing and the advice lead to, and each package the fight gives, on everybody. A way that loses is no answer.
        var usual = Usual(s, t); var works = usual.Where(u => u.Real!.Value.Won || u.Wins >= .6f).ToList(); bool Easy(MarkGoal g) => works.Any(u => u.Real!.Value.Earns(g) || u.Rate(g) >= Free);

        var watch = Stopwatch.StartNew(); var took = new List<string>(); void Lap(string what) { took.Add($"{what} {watch.Elapsed.TotalSeconds:0}"); watch.Restart(); } Lap("usual");
        // By hand: nobody helps, so it only has to be possible.
        void Hand()
        {
            var g = new MarkGoal(Mark.ByHand); if (Easy(g)) { not[g.Mark] = "the usual answer needs no package"; cHand = "free"; }
            else
            {
                var none = Copy(s, []); var expert = Learn(none, t, BotSkill.Expert, effort, Win)[0]; float b = expert.Rate(g), a = 0; if (b > 0) { var good = Again(none, t, BotSkill.Good, expert); a = good.Rate(g); hands.Add((good, "By hand, a good player")); hands.Add((expert, "By hand, an expert")); } cHand = $"{a,4:P0} {b,4:P0}";
                if (a >= .05f || b >= Rare) marks.Insert(0, new(g, MathF.Max(a, b), $"Good hands do it in {a:P0} of attempts, expert hands in {b:P0}: {expert.Says}.")); else not[g.Mark] = $"good hands win {a:P0}, expert hands {b:P0}";
            }
        }
        if (!s.CanEdit) Hand(); Lap("hand");
        // Hands off: one setup, and nothing after it.
        var left = LeftAlone(s, t).Where(u => u.Real!.Value.Won || u.Wins >= .6f).ToList(); var free = left.FirstOrDefault(u => u.Real!.Value.Won && u.Wins >= .25f || u.Wins >= .6f); var alone = Setups(s, t, free != null ? 0 : effort);
        {
            var g = new MarkGoal(Mark.HandsOff); var best = alone.FirstOrDefault(); cOff = free != null ? "free" : best is not { Real.Won: true } ? "no" : $"{best.Rate(g):P0}";
            if (free != null) not[g.Mark] = $"comes for free: {free.Says} wins {free.Wins:P0} of shifted copies with nobody steering"; else if (best is { Real.Won: true } && best.Wins >= .4f) marks.Add(new(g, best.Wins, $"Wins, and wins {best.Wins:P0} of shifted copies: {best.Says}.")); else not[g.Mark] = best is not { Real.Won: true } ? "no setup won" : $"the best setup wins only {best.Wins:P0} of shifted copies";
        }
        Lap("alone");
        // Lean: where the player writes the rules. A win by hand has no rules at all, so a fight has one of the two and never both.
        string cLean = "-"; if (s.CanEdit)
        {
            var lean = Leanest(s, t, alone, Easy); string rules = works.Count == 0 ? "nothing" : string.Join("/", works.Select(u => u.Real!.Value.D.Rules).Distinct()); if (lean != null) { marks.Insert(0, lean with { How = $"{lean.How} The usual answer: {rules}." }); cLean = $"{lean.Goal.Bar} ({lean.Rate:P0})"; } else { not[Mark.Lean] = $"nothing wins with fewer rules than the usual answer ({rules})"; cLean = "no"; }
        }
        else not[Mark.Lean] = "the packages of this fight are given and can't be changed";
        if (s.CanEdit) { if (marks.All(m => m.Goal.Mark != Mark.Lean)) Hand(); else (cHand, not[Mark.ByHand]) = ("-", "Lean stands in for it where the player writes the rules"); }
        Lap("lean");
        // Quick keys: somebody at the keys, who gives a squad another package at the right moment. Dealing out different packages before the start is no feat, so the bar is above what that gets.
        string cKeys = "-"; var tools = (s.CanEdit ? s.Given.Concat(Worked(s)) : s.Given).Where(p => Mastery.Size(p) > 0).DistinctBy(Mastery.Spell).Take(4).ToList(); if (tools.Count < 2) not[Mark.QuickKeys] = "there is only one package";
        else if (Switched(s, t, tools, alone, g => Easy(g) || alone.Any(x => x.Real!.Value.Earns(g) || x.Rate(g) >= Free), effort) is { } keys) { marks.Add(keys); cKeys = $"{keys.Goal.Bar} ({keys.Rate:P0})"; } else { not[Mark.QuickKeys] = "switching gets no more packages a kill than dealing them out does, or the fight is lost over it"; cKeys = "no"; } Lap("keys");
        // Clean and swift: the bar goes where practised play, or a setup left alone, gets now and then and the usual answer does not. Expert hands try only if the fight would be left with a single mark.
        int need = 3 - marks.Count, fell = works.Count == 0 ? army : (int)works.Min(u => u.Real!.Value.Won ? u.Real.Value.D.Lost : u.Rest.Where(x => x.Won).Average(x => x.D.Lost)), few = s.Economy ? (int)(fell * .7f) : (int)(army * .4f); float clock = works.Count == 0 ? s.TimeLimit : works.Min(u => u.Real!.Value.Won ? u.Real.Value.D.Time : u.Rest.Where(x => x.Won).Min(x => x.D.Time)); bool timed = s.SurviveFor <= 0; Found? clean = null, swift = null;
        if (need > 0)
        {
            var offered = Copy(s, s.CanEdit ? s.Given.Concat(Worked(s)).Concat(alone.Take(2).SelectMany(a => a.Packs)).Concat(Packages.Starter()) : s.Given);
            void Look(BotSkill skill, string who) { var ways = Learn(offered, t, skill, effort, Care, Speed); clean ??= Barred(Mark.Clean, few, ways[0], who); if (timed) swift ??= Barred(Mark.Swift, (int)(clock * .9f), ways[1], who); }
            clean = Barred(Mark.Clean, few, null, ""); if (timed) swift = Barred(Mark.Swift, (int)(clock * .9f), null, ""); if (marks.Count + (clean != null ? 1 : 0) + (swift != null ? 1 : 0) < 2) Look(BotSkill.Good, "A good player"); if (marks.Count + (clean != null ? 1 : 0) + (swift != null ? 1 : 0) < 2) Look(BotSkill.Expert, "An expert");
        }
        cClean = Say(Mark.Clean, clean); cSwift = Say(Mark.Swift, swift); Lap("clean and swift");
        string Say(Mark m, Found? f)
        {
            if (f != null) { marks.Add(f); return $"{(m == Mark.Clean ? $"lose {f.Goal.Bar}" : PlanText.Clock(f.Goal.Bar))} ({f.Rate:P0})"; }
            not[m] = need <= 0 ? "not looked for: there are three already" : m == Mark.Clean ? $"nothing loses clearly fewer than the usual answer ({Usually(m)})" : !timed ? "the clock decides when this one is won" : $"nothing is clearly faster than the usual answer ({Usually(m)})"; return need <= 0 ? "-" : "no";
        }
        string Usually(Mark m) => works.Count == 0 ? "nothing" : string.Join("/", works.Select(u => m == Mark.Clean ? $"{(u.Real!.Value.Won ? u.Real.Value.D.Lost : u.Rest.Where(x => x.Won).Average(x => x.D.Lost)):0}" : PlanText.Clock(u.Real!.Value.Won ? u.Real.Value.D.Time : u.Rest.Where(x => x.Won).Average(x => x.D.Time))).Distinct());
        Found? Barred(Mark m, int most, Way? learnt, string who)
        {
            (int Bar, float Rate, string How)? best = null;
            foreach (var (way, by) in alone.Select(a => (Way: (Way?)a.Way, "")).Concat(hands.Select(h => (Way: (Way?)h.Way, h.Who))).Prepend((Way: learnt, who))) if (way != null && Bar(way) is { } x && (best == null || x.Bar < best.Value.Bar)) best = (x.Bar, x.Rate, by != "" ? $"{by} does it in {x.Rate:P0} of attempts: {way.Says}." : $"Left alone, this does it in {x.Rate:P0} of shifted copies: {way.Says}.");
            return best is { } b ? new(new(m, b.Bar), b.Rate, $"{b.How} The usual answer: {Usually(m)}.") : null;
            (int Bar, float Rate)? Bar(Way way)
            {
                (int, float)? tight = null; for (int i = 0; i <= most; i++) { var g = new MarkGoal(m, i); if (Easy(g)) break; float r = way.Rate(g); if (way.Real is { } real && !real.Earns(g)) continue; if (r >= Fair) return (i, r); if (r >= Rare) tight = (i, r); } return tight;
            }
        }
        // Three at most, always in the same order, so the same few names come back in every fight.
        marks.Sort((a, b) => a.Goal.Mark.CompareTo(b.Goal.Mark));
        foreach (var extra in marks.Skip(3).ToList()) { marks.Remove(extra); not[extra.Goal.Mark] = $"possible ({Mastery.Asks(extra.Goal, s)}), but three are enough"; }
        var top = works.FirstOrDefault(); string usualSays = top == null ? "none that works" : $"{top.Wins:P0}, loses {(top.Real!.Value.Won ? top.Real.Value.D.Lost : -1)}, {PlanText.Clock(top.Real.Value.D.Time)}, {works.Count} of {usual.Count}"; if (Environment.GetEnvironmentVariable("LAPS") != null) Console.WriteLine($"  {string.Join(", ", took)}");
        return new(s, usual, marks, not, $"{s.Id,-18}{army,5} | {usualSays,-30} | {cHand,-11} | {cLean,-10} | {cKeys,-10} | {cOff,-9} | {cClean,-16} | {cSwift,-14} | {string.Join(", ", marks.Select(m => Mastery.Name(m.Goal.Mark)))}");
    }

    /// <summary>What a plan is practised for: winning at all, bringing people home, and being quick about it.</summary>
    static float Win(Go x) => x.Worth;
    static float Care(Go x) => x.Won ? 1 + 1f / (1 + x.D.Lost) : x.Worth * .5f;
    static float Speed(Go x) => x.Won ? 1 + 1 / (1 + x.D.Time / 15) : x.Worth * .5f;

    static Scenario Copy(Scenario s, IEnumerable<Package> given) { var c = new Scenario(); foreach (var f in typeof(Scenario).GetFields().Where(f => !f.IsStatic)) f.SetValue(c, f.GetValue(s)); c.Given = given.DistinctBy(Genes.Text).ToList(); return c; }
    static Go Judge(Scenario s, World w, Deeds d)
    {
        int army = Math.Max(1, Mastery.Army(s)), foes = Math.Max(1, s.Squads.Where(q => q.Team == 1 && q.Kind.IsSoldier()).Sum(q => q.Count)); bool won = w.Winner == 0;
        return new(won, d, won ? 1 + .5f * Math.Clamp(1 - d.Lost / (float)army, 0, 1) : .5f * Math.Clamp(w.Bases[1].SoldiersLost / (float)foes, 0, 1) * (w.Time >= w.TimeLimit ? .5f : 1), w.Units.Sum(u => u.Hp));
    }

    // ------------------------------------------------------------------ the usual answers

    static IEnumerable<Package> Worked(Scenario s) => (Solutions.For.TryGetValue(s.Id, out var a) ? a.Select(x => x.Package) : ChallengeSolutions.For.TryGetValue(s.Id, out var b) ? b.Select(x => x.Package) : []).Where(p => p != null).Select(p => p!).DistinctBy(Genes.Text);
    /// <summary>The real fight, and if that is won, shifted copies of it. One that is lost for real can still count as an answer if it is only bad luck, so a few copies are played then as well.</summary>
    static Way Shifts(string says, Func<ulong, float, Go> play, bool all = true) { var real = play(1, 0); return new(says, real, !all ? [] : Runner.Map(Enumerable.Range(1, real.Won ? Copies : 3).ToList(), i => play((ulong)i, .4f))); }

    static List<Way> Usual(Scenario s, Tuning t, bool shifted = true)
    {
        var ways = new List<Way>(); Go Watched(Func<Action<World>, World> play) { var d = new Deeds(); return Judge(s, play(d.See), d); }
        if (Solutions.For.TryGetValue(s.Id, out var a)) ways.Add(Shifts("the worked answer", (seed, j) => Watched(see => Solutions.Run(s, seed, j, null, a, t, see)), shifted)); else if (ChallengeSolutions.For.TryGetValue(s.Id, out var b)) ways.Add(Shifts("the worked answer", (seed, j) => Watched(see => ChallengeSolutions.Run(s, b, seed, j, t, see)), shifted));
        foreach (var p in s.Given) ways.Add(Shifts($"{p.Name} for everyone", (seed, j) => { World? end = null; var d = new Deeds(); Runner.Alone(s, t, _ => p, seed, j, w => { d.See(w); end = w; }); return Judge(s, end!, d); }, shifted)); return ways;
    }

    // ------------------------------------------------------------------ fewer rules

    delegate Go Play(Func<Package?, Package?> cut, ulong seed, float jitter, Action<World>? also = null);
    /// <summary>Takes rules away from a way that wins, first all that never did anything, then one at a time for as long as it still wins for real and in enough shifted copies.</summary>
    static (int Rules, float Rate, string Says)? Trim(string says, IEnumerable<Package> packs, bool may, Play play)
    {
        var all = packs.DistinctBy(Mastery.Spell).ToList(); var names = all.Select(Mastery.Spell).ToList(); var off = new HashSet<(int P, Part X, int I)>(); var used = new HashSet<(int P, Part X, int I)>();
        Func<Package?, Package?> Without(IEnumerable<(int P, Part X, int I)> cut) { var had = all.Select((p, k) => { var c = p.Clone(); foreach (var (a, x, i) in cut) if (a == k) c[x][i].On = false; return c; }).ToList(); return p => p == null ? null : had[names.IndexOf(Mastery.Spell(p))]; }
        List<(int P, Part X, int I)> On() => all.SelectMany((p, k) => Enum.GetValues<Part>().SelectMany(x => Enumerable.Range(0, p[x].Count).Where(i => p[x][i].On && !off.Contains((k, x, i))).Select(i => (k, x, i)))).ToList();
        float Rate(IEnumerable<(int, Part, int)> cut, int copies) { var w = Without(cut); return Runner.Map(Enumerable.Range(1, copies).ToList(), i => play(w, (ulong)i, .4f).Won ? 1f : 0).Average(); }
        var whole = Without([]); if (!play(whole, 1, 0, w => { foreach (var u in w.Units) if (u.Team == 0 && u.RuleIndex >= 0 && u.Package is { } p && all.FindIndex(q => ReferenceEquals(whole(q), p) || Mastery.Spell(q) == Mastery.Spell(p)) is var k and >= 0) used.Add((k, u.RulePart, u.RuleIndex)); }).Won) return null;
        if (may)
        {
            var idle = On().Where(r => !used.Contains(r) && !all[r.P][r.X][r.I].IsAim).ToList(); if (idle.Count > 0 && play(Without(idle), 1, 0).Won) off.UnionWith(idle);
            // Most ways hang on one or two rules, so few are tried first: the best one alone, then with a second and a third. Only if that never wins, rules are taken away one at a time.
            var whole0 = On(); var keep = new List<(int, Part, int)>(); bool few = false; while (!few && keep.Count < 3 && whole0.Count > keep.Count + 1)
            {
                var next = whole0.Where(c => !keep.Contains(c)).ToList(); List<(int, Part, int)> But((int, Part, int) c) => off.Concat(whole0.Where(x => x != c && !keep.Contains(x))).ToList(); var got = Runner.Map(next, c => play(Without(But(c)), 1, 0));
                var win = Enumerable.Range(0, next.Count).Where(i => got[i].Won).OrderByDescending(i => got[i].Worth).Take(2).Select(i => (Cut: But(next[i]), Rate: Rate(But(next[i]), 4))).Where(x => x.Rate >= .4f).OrderByDescending(x => x.Rate).ToList();
                if (win.Count > 0) { off = win[0].Cut.ToHashSet(); few = true; } else keep.Add(next[Enumerable.Range(0, next.Count).MaxBy(i => got[i].Worth)]);
            }
            while (!few && On() is { Count: > 1 } on)
            {
                var got = Runner.Map(on, c => play(Without(off.Append(c)), 1, 0)); var next = Enumerable.Range(0, on.Count).Where(i => got[i].Won).OrderByDescending(i => got[i].Worth).Take(2).Select(i => (Cut: on[i], Rate: Rate(off.Append(on[i]), 4))).Where(x => x.Rate >= .4f).OrderByDescending(x => x.Rate).ToList();
                if (next.Count == 0) break; off.Add(next[0].Cut);
            }
        }
        float rate = Rate(off, Copies); if (rate < .3f) return null; var kept = Without(off); return (On().Count, rate, $"{says} with {string.Join(" and ", all.Select(p => kept(p)!).Where(p => Mastery.Size(p) > 0).Select(p => $"[{string.Join(" / ", Enum.GetValues<Part>().SelectMany(x => p[x].Where(r => r.On)).Select(RuleText.Describe))}]"))}");
    }

    /// <summary>Lean: the fewest rules that still do it.</summary>
    static Found? Leanest(Scenario s, Tuning t, List<Setup> alone, Func<MarkGoal, bool> easy)
    {
        Go Watched(Func<Action<World>, World> play, Action<World>? also) { var d = new Deeds(); return Judge(s, play(also == null ? d.See : w => { d.See(w); also(w); }), d); } var tries = new List<(int Rules, float Rate, string Says)?>(); var worked = Worked(s).ToList(); bool may = s.CanEdit;
        if (Solutions.For.TryGetValue(s.Id, out var a)) tries.Add(Trim("the worked answer", worked, may, (cut, seed, j, also) => Watched(see => Solutions.Run(s, seed, j, null, a.Select(x => x with { Package = cut(x.Package) }).ToArray(), t, see), also)));
        else if (ChallengeSolutions.For.TryGetValue(s.Id, out var b)) tries.Add(Trim("the worked answer", worked, may, (cut, seed, j, also) => Watched(see => ChallengeSolutions.Run(s, b.Select(x => x with { Package = cut(x.Package) }).ToArray(), seed, j, t, see), also)));
        foreach (var x in alone.Where(x => x.Real is { Won: true } && x.Wins >= .4f && x.Packs.Any()).OrderBy(x => x.Packs.DistinctBy(Mastery.Spell).Sum(Mastery.Size)).Take(may ? 1 : 3)) tries.Add(Trim("left alone, " + x.Says, x.Packs, may, (cut, seed, j, also) => Left(s, t, x.Parts.Select(p => p with { Pack = cut(p.Pack) }).ToArray(), seed, j, also)));
        var best = tries.Where(x => x != null).Select(x => x!.Value).OrderBy(x => x.Rules).ThenByDescending(x => x.Rate).FirstOrDefault(); if (best.Says == null) return null; var g = new MarkGoal(Mark.Lean, best.Rules); return easy(g) ? null : new(g, best.Rate, $"Wins, and wins {best.Rate:P0} of shifted copies: {best.Says}.");
    }

    // ------------------------------------------------------------------ switching

    /// <summary>Somebody at the keys. When an enemy who is nearly down stands in reach of a squad, the squad gets a package that has had no kill yet, and its own one back once that is done or has taken too long. One thing at a time, with a pause between two.</summary>
    sealed class Switcher
    {
        readonly Deeds _d = new(); readonly List<Package> _tools; readonly float _hold, _gap, _weak; int _squad = -1; float _next, _till; Package? _now, _back; public readonly string Says;
        public Switcher(List<Package> tools, int seed) { var r = new Random(seed); _tools = tools.OrderBy(_ => r.Next()).ToList(); _hold = 1 + r.NextSingle() * 3; _gap = .6f + r.NextSingle() * .8f; _weak = .25f + r.NextSingle() * .75f; Says = $"switches a squad when an enemy near it is down to {_weak:P0} of his health, for {_hold:0.0}s at most and {_gap:0.0}s apart"; }
        public void Act(World w)
        {
            _d.See(w); if (_squad >= 0 && (_d.Had(_now!) || w.Time > _till)) { Give(w, _squad, _back); _squad = -1; _next = w.Time + _gap; } if (_squad >= 0 || w.Tick % 6 != 0 || w.Time < _next || w.Winner >= 0 || _tools.All(_d.Had)) return;
            (int Squad, int Near, Unit One) best = default; foreach (var (g, ids) in w.StartGroups)
            {
                Unit? one = null; int near = 0; foreach (int id in ids) if (w.Get(id) is { } u && u.Kind.IsSoldier()) { one ??= u; if (w.Units.Any(e => e.Team == 1 && Mastery.Counts(e.Kind) && e.Hp <= e.S.Hp * _weak && Vector2.Distance(e.Pos, u.Pos) <= u.S.Range + 1)) near++; } if (one != null && near > best.Near) best = (g, near, one);
            }
            if (best.Near == 0 || _tools.FirstOrDefault(p => !_d.Had(p) && (best.One.Package == null || Mastery.Spell(best.One.Package) != Mastery.Spell(p))) is not { } tool) return; (_squad, _now, _back, _till) = (best.Squad, tool, best.One.Package, w.Time + _hold); Give(w, _squad, tool);
        }
        static void Give(World w, int squad, Package? p) => w.Issue(new(0, OrderKind.Idle, w.StartGroups[squad].ToArray(), SetsPackage: true, Package: p));
    }

    /// <summary>Quick keys: the highest number of packages that get a kill each, by somebody who steers as in one of the ways that win and switches on top of that.</summary>
    static Found? Switched(Scenario s, Tuning t, List<Package> tools, List<Setup> alone, Func<MarkGoal, bool> easy, float effort)
    {
        Go Seen(Func<Action<World>, World> play, Action<World> also) { var d = new Deeds(); return Judge(s, play(w => { d.See(w); also(w); }), d); } var bases = new List<(string Says, Func<ulong, float, Action<World>, Go> Play)>();
        if (Solutions.For.TryGetValue(s.Id, out var a)) bases.Add(("the worked answer", (seed, j, also) => Seen(see => Solutions.Run(s, seed, j, null, a, t, see), also))); else if (ChallengeSolutions.For.TryGetValue(s.Id, out var b)) bases.Add(("the worked answer", (seed, j, also) => Seen(see => ChallengeSolutions.Run(s, b, seed, j, t, see), also)));
        bases.AddRange(alone.Where(x => x.Real is { Won: true }).Take(2).Select(x => (x.Says, (Func<ulong, float, Action<World>, Go>)((seed, j, also) => Left(s, t, x.Parts, seed, j, also))))); int each = 8 + (int)(8 * effort);
        var tries = bases.SelectMany(x => Enumerable.Range(1, each).Select(k => (Base: x, K: k))).ToList(); var got = Runner.Map(tries, x => x.Base.Play(1, 0, new Switcher(tools, x.K).Act)); var best = Enumerable.Range(0, tries.Count).Where(i => got[i].Won && got[i].D.Felled > 1).OrderByDescending(i => got[i].D.Felled).ThenByDescending(i => got[i].Worth).Take(2).ToList(); if (best.Count == 0) return null;
        var ways = best.Select(i => (Real: got[i], Way: Shifts($"{tries[i].Base.Says}; and {new Switcher(tools, tries[i].K).Says}", (seed, j) => tries[i].Base.Play(seed, j, new Switcher(tools, tries[i].K).Act)))).ToList();
        for (int n = tools.Count; n > 1; n--) { var g = new MarkGoal(Mark.QuickKeys, n); if (easy(g)) return null; if (ways.Where(x => x.Real.Earns(g)).Select(x => x.Way).MaxBy(x => x.Rate(g)) is { } way && way.Rate(g) >= Fair) return new(g, way.Rate(g), $"Wins, and does it in {way.Rate(g):P0} of shifted copies: {way.Says}."); } return null;
    }

    // ------------------------------------------------------------------ setups that are left alone

    readonly record struct Order(bool Attack, Vector2 To);
    /// <summary>What one squad is given before the clock starts: a package, and orders one after the other.</summary>
    sealed record Deal(int Group, Package? Pack, Order[] Orders);
    sealed record Setup(Way Way, Deal[] Parts) { public IEnumerable<Package> Packs => Parts.Where(x => x.Pack != null).Select(x => x.Pack!); public string Says => Way.Says; public Go? Real => Way.Real; public float Wins => Way.Wins; public float Rate(MarkGoal g) => Way.Rate(g); }

    static Go Left(Scenario s, Tuning t, Deal[] parts, ulong seed, float jitter, Action<World>? also = null)
    {
        Interlocked.Increment(ref Runner.Fights); var w = s.Build(t, seed, jitter, q => q.Team == 0 ? null : q.Package); var d = new Deeds(); if (s.Economy) w.Issue(new(0, OrderKind.Idle, [], Standing: [new() { Make = UnitKind.Worker, AtMinerals = 50, UpTo = 9 }, new() { Make = UnitKind.Rifle, AtMinerals = 50, UpTo = 60 }]));
        foreach (var p in parts) if (w.StartGroups.TryGetValue(p.Group, out var g)) { var ids = g.ToArray(); w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: p.Pack)); for (int i = 0; i < p.Orders.Length; i++) w.Issue(new(0, p.Orders[i].Attack ? OrderKind.Attack : OrderKind.Move, ids, p.Orders[i].To, Queue: i > 0)); }
        while (w.Winner < 0) { w.Step(); d.See(w); also?.Invoke(w); } return Judge(s, w, d);
    }
    static Way Tried(Scenario s, Tuning t, Deal[] parts, string? says = null) => Shifts(says ?? string.Join("; ", parts.Select(p => Says(s, p))), (seed, j) => Left(s, t, parts, seed, j));
    static string Says(Scenario s, Deal p)
    {
        string who = s.Squads.First(q => q.Group == p.Group && q.Team == 0) is var q0 && q0.Kind.IsBuilding() ? "new units" : $"squad {p.Group}", pack = p.Pack == null ? "no package" : p.Pack.Name is "Found" or "Answer" ? $"[{string.Join(" / ", p.Pack.Attack.Select(r => RuleText.Describe(r)))}{(p.Pack.Reflexes.Count > 0 ? " / reflex: " + string.Join(" / ", p.Pack.Reflexes.Select(r => RuleText.Describe(r))) : "")}]" : p.Pack.Name;
        return $"{who} {pack}{(p.Orders.Length == 0 ? "" : ", " + string.Join(" then ", p.Orders.Select(o => $"{(o.Attack ? "attack" : "move")} {o.To.X:0},{o.To.Y:0}")))}";
    }

    static List<Squad> Squads(Scenario s) => s.Squads.Where(q => q.Team == 0 && q.Group > 0 && (q.Kind.IsSoldier() || q.Kind == UnitKind.Barracks)).DistinctBy(q => q.Group).OrderBy(q => q.Group).ToList();
    static IEnumerable<Squad> Road(Scenario s, Squad q) => s.Squads.Where(e => e.Team == 1 && e.Kind.IsSoldier()).OrderBy(e => e.At > 0 ? e.At : 0).ThenBy(e => Vector2.Distance(new(e.X, e.Y), new(q.X, q.Y)));
    static Vector2 At(Squad q) => new(q.X, q.Y);
    /// <summary>One plain order: at whoever starts nearest, or for a squad with a gate behind it, stay and look after that.</summary>
    static Order[] Plain(Scenario s, Squad q) => q.Kind.IsBuilding() ? [] : [new(true, s.HasPost(At(q)) ? At(q) : s.Rally ?? Road(s, q).Where(e => e.At <= 0).Select(At).DefaultIfEmpty(Road(s, q).Select(At).FirstOrDefault()).MinBy(p => Vector2.Distance(p, At(q))))];

    /// <summary>The usual answers again, cut down to their first seconds: if one of them still wins, hands off is no feat here.</summary>
    static List<Way> LeftAlone(Scenario s, Tuning t)
    {
        var squads = Squads(s); var ways = s.Given.Select(p => Tried(s, t, squads.Select(q => new Deal(q.Group, p, Plain(s, q))).ToArray(), $"{p.Name} for everyone and one attack order")).ToList();
        if (Solutions.For.TryGetValue(s.Id, out var a)) { var first = a.Where(x => x.At <= Mastery.HandsOnFor).ToList(); if (first.Count > 0) ways.Add(Tried(s, t, first.Select(x => new Deal(x.Group, x.Package, x.Move is { } m ? x.Attack is { } to ? [new(false, m), new(true, to)] : [new(false, m)] : x.Attack is { } at ? [new(true, at)] : squads.Find(q => q.Group == x.Group) is { } q ? Plain(s, q) : [])).ToArray(), "the first orders of the worked answer")); }
        if (ChallengeSolutions.For.TryGetValue(s.Id, out var b)) { var first = b.Where(x => x.At <= 0 && !x.Ring && !x.Lead && x.With == null && x.Kill == null && x.Hook == null).ToList(); if (first.Count > 0) ways.Add(Tried(s, t, first.Select(x => new Deal(x.Group, x.Package, x.Move is { } m ? x.Attack is { } to ? [new(false, m), new(true, to)] : [new(false, m)] : x.Attack is { } at ? [new(true, at)] : x.Stay ? [] : squads.Find(q => q.Group == x.Group) is { } q ? Plain(s, q) : [])).ToArray(), "the first orders of the worked answer")); } return ways;
    }

    /// <summary>Looks for setups that win with nobody at the keys, the way somebody in the lab would: packages that exist first, then changed ones, and other places to send people.</summary>
    static List<Setup> Setups(Scenario s, Tuning t, float effort)
    {
        var squads = Squads(s); var shelf = (s.CanEdit ? s.Given.Concat(Worked(s)).Concat(Packages.Starter()).Concat(Contenders.Plain).Concat(Champions.All) : s.Given).DistinctBy(Genes.Text).ToList(); var foes = s.Squads.Where(q => q.Team == 1 && q.Kind.IsSoldier()).Select(At).ToList(); var worked = Worked(s).ToList();
        Order[] Some(Random r, Squad q)
        {
            if (q.Kind.IsBuilding()) return []; Vector2 Any() => r.Next(3) switch { 0 => foes[r.Next(foes.Count)], 1 => At(q) + new Vector2(r.NextSingle() - .5f, r.NextSingle() - .5f) * 16, _ => new(3 + r.NextSingle() * (s.Width - 6), 3 + r.NextSingle() * (s.Height - 6)) };
            return r.Next(7) switch { 0 => [], 1 => [new(true, At(q))], 2 => Plain(s, q), 3 => Road(s, q).Select(e => new Order(true, At(e))).Distinct().Take(4).ToArray(), 4 => [new(false, Any())], 5 => [new(false, Any()), new(true, Any())], _ => [new(true, Any()), new(true, Any())] };
        }
        // Every idea is played once for real: most are bad, and one look tells. The few that stand out, by winning well, by losing few or by being quick, are then played with shifted starts.
        var pool = new List<(Deal[] X, Go Real)>(); void Try(List<Deal[]> xs) { var got = Runner.Map(xs, x => Left(s, t, x, 1, 0)); for (int i = 0; i < xs.Count; i++) pool.Add((xs[i], got[i])); }
        var todo = shelf.Select(p => squads.Select(q => new Deal(q.Group, p, Plain(s, q))).ToArray()).ToList(); foreach (var p in s.Given.Concat(worked).Distinct()) { todo.Add(squads.Select(q => new Deal(q.Group, p, [])).ToArray()); todo.Add(squads.Select(q => new Deal(q.Group, p, Road(s, q).Select(e => new Order(true, At(e))).Distinct().Take(4).ToArray())).ToArray()); }
        if (squads.Count > 1 && s.Given.Concat(worked).DistinctBy(Mastery.Spell).ToList() is { Count: > 1 } some) for (int i = 0; i < 16; i++) { var r = new Random(77 + i); todo.Add(squads.Select(q => new Deal(q.Group, some[r.Next(some.Count)], r.Next(3) > 0 ? Plain(s, q) : Some(r, q))).ToArray()); } Try(todo);
        for (int round = 0; round < (int)(16 * effort); round++)
        {
            var best = pool.OrderByDescending(p => p.Real.Worth).Take(12).ToList(); if (best.Count(p => p.Real.Won) >= 6) break; todo = [];
            for (int i = 0; i < 18; i++)
            {
                var r = new Random(round * 1009 + i * 13 + 5); var from = best[Math.Min(r.Next(best.Count), r.Next(best.Count))].X.ToArray(); int n = r.Next(1, 3);
                for (int j = 0; j < n; j++) { int at = r.Next(from.Length); var q = squads.First(q => q.Group == from[at].Group); if (q.Kind.IsBuilding() || r.Next(2) == 0) from[at] = from[at] with { Pack = s.CanEdit && from[at].Pack is { } had && r.Next(2) == 0 ? Genes.Vary(r, had, shelf) : shelf[r.Next(shelf.Count)] }; else from[at] = from[at] with { Orders = Some(r, q) }; }
                todo.Add(from);
            }
            Try(todo);
        }
        var won = pool.Where(p => p.Real.Won).ToList(); return won.OrderByDescending(p => p.Real.Worth).Take(2).Concat(won.OrderBy(p => p.Real.D.Lost).ThenBy(p => p.Real.D.Time).Take(2)).Concat(won.OrderBy(p => p.Real.D.Time).Take(2)).Concat(won.OrderBy(p => p.Real.D.Rules).ThenByDescending(p => p.Real.Worth).Take(1)).Concat(won.OrderByDescending(p => p.Real.D.Felled).ThenByDescending(p => p.Real.Worth).Take(1)).DistinctBy(p => p.X)
            .Select(p => new Setup(Tried(s, t, p.X), p.X)).OrderByDescending(x => x.Wins).ToList();
    }

    // ------------------------------------------------------------------ a player who practises

    static Go Hands(Scenario s, Tuning t, BotSkill k, BotPlan p, int seed)
    {
        Interlocked.Increment(ref Runner.Fights); var w = s.Build(t, 1, 0, q => q.Team == 0 ? null : q.Package); var bot = new HumanBot(s, k, p, seed); var d = new Deeds(); while (w.Winner < 0) { bot.Act(w); w.Step(); d.See(w); } return Judge(s, w, d);
    }

    /// <summary>The same plan in other hands.</summary>
    static Way Again(Scenario s, Tuning t, BotSkill skill, Way way) => new(way.Says, null, Runner.Map(Enumerable.Range(100000, Fresh).ToList(), x => Hands(s, t, skill, way.Plan!, x))) { Plan = way.Plan };

    /// <summary>Tries many plans, keeps those that do best at each of the aims, and is then scored on attempts it has not practised. The fight is the real one; only the hands vary. Returns the best way for each aim.</summary>
    static Way[] Learn(Scenario s, Tuning t, BotSkill skill, float effort, params Func<Go, float>[] aims)
    {
        var r = new Random(s.Id.Length * 31 + 3); var keys = Runner.Keys(s); int n = s.Given.Count, many = 12 + (int)(48 * effort), each = 6 / aims.Length; var start = new List<BotPlan>(); var seen = new Dictionary<BotPlan, (float[] V, int N)>(new ByRef()); int seed = 1; bool won = false;
        for (int i = 0; i < n; i++) { int k = i; var p = new BotPlan { Use = keys.ToDictionary(x => x, _ => new PackageUse(k)), Standing = s.Economy }; start.Add(p); if (i < 6) start.Add(p with { Wait = true }); }
        start.AddRange([new(), new() { Wait = true }, new() { Step = StepWay.Forward, Focus = FocusOn.Weakest }, new() { Step = StepWay.None, Room = 0 }, new() { Merge = true, Focus = FocusOn.Weakest }, new() { Wait = true, Step = StepWay.None, Room = 5, Focus = FocusOn.Weakest }]);
        if (s.HasObjective) foreach (var p in start.ToList()) { start.Add(p with { Goal = true }); if (s.Squads.Any(q => q.Target)) start.Add(p with { Goal = true, Wait = false, Side = start.Count % 2 * 2 - 1, SideOf = start.Count / 2 % 3 }); }
        int first = start.Count; while (start.Count < many) start.Add(start[r.Next(first)].Mutate(r, keys, n, s.Economy));
        void Try(IReadOnlyList<BotPlan> ps, int tries) { var jobs = ps.SelectMany(p => Enumerable.Range(seed, tries).Select(x => (p, x))).ToList(); seed += tries; var got = Runner.Map(jobs, j => Hands(s, t, skill, j.p, j.x)); won |= got.Any(x => x.Won); for (int i = 0; i < jobs.Count; i++) { var (v, c) = seen.TryGetValue(jobs[i].p, out var had) ? had : (new float[aims.Length], 0); for (int a = 0; a < aims.Length; a++) v[a] += aims[a](got[i]); seen[jobs[i].p] = (v, c + 1); } }
        List<BotPlan> Best(int a, int k, int least = 1) => seen.Where(x => x.Value.N >= least).OrderByDescending(x => x.Value.V[a] / x.Value.N).Take(k).Select(x => x.Key).ToList();
        List<BotPlan> Tops(int k) => Enumerable.Range(0, aims.Length).SelectMany(a => Best(a, k)).Distinct().ToList();
        if (start.Count > many + 8) start = start.OrderBy(_ => r.Next()).Take(many + 8).ToList(); Try(start, 2); Try(Tops(2 * each), 2); if (!won && n == 0) return aims.Select(_ => new Way("", null, [default])).ToArray(); // Sixty tries by hand and not one win: more will not help.
        for (int round = 0; round < Math.Max(1, (int)(4 * effort)); round++) { Try(Tops(each), 2); var from = Tops(each); Try(Enumerable.Range(0, many / 2).Select(i => from[i % from.Count].Mutate(r, keys, n, s.Economy)).ToList(), 3); } Try(Tops(3), 8);
        return aims.Select((_, a) => { var best = Best(a, 1, 8)[0]; return new Way(best.Words(s.Given), null, Runner.Map(Enumerable.Range(100000, Fresh).ToList(), x => Hands(s, t, skill, best, x))) { Plan = best }; }).ToArray();
    }
}
