using System.Diagnostics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>Whole matches against each rival, by players who never change, players who answer, and simulated hands.</summary>
public static class RivalReport
{
    /// <summary>A player: which package each kind of unit gets, and what they do after losing a round.</summary>
    public sealed class Player
    {
        public string Name = ""; public Func<UnitKind, Package?> Start = _ => null; public bool Answers; public BotSkill? Hands; public readonly Dictionary<UnitKind, Package?> Now = new();
        public Package? For(UnitKind k) => Now.TryGetValue(k, out var p) ? p : Now[k] = Start(k);
    }
    public static Player Fixed(string name, Func<UnitKind, Package?> start, bool answers = false, BotSkill? hands = null) => new() { Name = name, Start = start, Answers = answers, Hands = hands };

    static World Hands(Scenario s, Tuning t, Player p, int seed, Recording rec)
    {
        var given = s.Squads.Where(q => q.Team == 0).Select(q => p.For(q.Kind)).Where(x => x != null).Select(x => x!).Distinct().ToList(); s.Given = given; var use = new Dictionary<int, PackageUse>(); foreach (var q in s.Squads.Where(q => q.Team == 0)) if (p.For(q.Kind) is { } x) use[HumanBot.KeyOf(q.Group, q.Kind, false)] = new(given.IndexOf(x));
        var w = s.Build(t, 1, 0, q => q.Team == 0 ? null : q.Package); var bot = new HumanBot(s, p.Hands!, new() { Use = use }, seed); var them = new RivalLeader(1, s); rec.Add(w); while (w.Winner < 0) { bot.Act(w); them.Act(w); w.Step(); rec.Add(w); } return w;
    }

    /// <summary>Plays one match to the end and returns it. The winner of each round is in <see cref="RivalMatch.Rounds"/>.</summary>
    public static RivalMatch Match(string who, Player p, Tuning t, int seed, Action<string>? say = null)
    {
        var m = RivalMatch.Start(who, seed, t); m.Take(new RivalMind(m, t).Think()); var r = new Random(seed * 31 + 5);
        while (!m.Over && m.Played < 15)
        {
            var s = m.Scenario(); var rec = new Recording(); int won; if (p.Hands != null) won = RivalFight.Judge(Hands(s, t, p, seed * 100 + m.Played, rec)); else { var x = RivalFight.Play(s, t, p.For, m.Theirs.GetValueOrDefault, (ulong)(seed * 100 + m.Played), rec: rec); won = x.Win == 1 ? 1 : x.Win == 0 ? 0 : -1; }
            var saw = RivalEyes.Habits(RivalEyes.Watch(rec), 0, t); float like = RivalMatch.Alike(m.Latest, saw); m.Finish(won, saw); say?.Invoke($"  round {m.Played}: {(won == 0 ? "player" : won == 1 ? m.Person.Name : "level")} ({m.You}-{m.Them})   {like:0.00} from the round before, the same {m.Same} times"); if (m.Over) break;
            if (m.Pondering) { var sw = Stopwatch.StartNew(); var th = new RivalMind(m, t).Think(); m.Take(th); if (th.Warm) say?.Invoke($"     tried out the new units, {th.Fights} fights, truly {Truth(m, p, t):P0}, {sw.ElapsedMilliseconds} ms"); else say?.Invoke($"     {(th.Says == "" ? "(no change)" : th.Says)}\n       practice {th.With}/{th.Of} with, {th.Without}/{th.Of} without; {th.Ideas} ideas, {th.Fights} fights, copy x{th.Tough:0.00}, truly {Truth(m, p, t):P0}, {sw.ElapsedMilliseconds} ms\n       beliefs: {string.Join(" ", th.Beliefs)}"); }
            if (won == 1 && p.Answers) { var note = Answer(m, p, t, r); say?.Invoke("     player: " + note); }
        }
        return m;
    }

    /// <summary>How often they now beat the player's real packages, which they never get to see.</summary>
    public static float Truth(RivalMatch m, Player p, Tuning t) { var s = m.Scenario(); return Runner.Map(Enumerable.Range(1, 40).ToList(), i => RivalFight.Play(s, t, p.For, m.Theirs.GetValueOrDefault, (ulong)i).Win).Average(); }

    /// <summary>Someone with the lab open for a few minutes: twenty ideas for one squad, ten runs each against the packages they can now read, and the best one kept.</summary>
    static string Answer(RivalMatch m, Player p, Tuning t, Random r)
    {
        var s = m.Scenario(); var kinds = m.StageAt(m.Played).Army.Select(a => a.Kind).ToList(); var pool = Packages.Starter(); var tries = new List<(UnitKind K, Package? P)> { (kinds[0], p.For(kinds[0])) };
        for (int i = 0; i < 20; i++) { var k = kinds[r.Next(kinds.Count)]; var now = p.For(k) ?? Packages.Press(); var v = r.Next(4) == 0 ? pool[r.Next(pool.Count)].Clone() : Genes.Vary(r, now, pool); tries.Add((k, v.Alone(RuleText.Alone.Max))); }
        var got = Runner.Map(tries, x => Enumerable.Range(1, 10).Average(i => 1 - RivalFight.Play(s, t, k => k == x.K ? x.P : p.For(k), m.Theirs.GetValueOrDefault, (ulong)i).Score)); int best = Array.IndexOf(got, got.Max()); p.Now[tries[best].K] = tries[best].P; return best == 0 ? "changes nothing" : $"{tries[best].K}: {string.Join("; ", Genes.Words(tries[best].P!, ""))} ({got[best]:0.00}, was {got[0]:0.00})";
    }

    public static List<Player> Samples() =>
    [
        Fixed("as given", RivalMatch.First), Fixed("Kite", k => k == UnitKind.Lobber ? Packages.Bombard() : Packages.Kite()), Fixed("Press", k => k == UnitKind.Lobber ? Packages.Bombard() : k == UnitKind.Rifle ? Packages.Press() : Packages.Encircle()),
        Fixed("Headhunter", _ => Packages.Headhunter()), Fixed("nothing", _ => null),
    ];

    public static void Run(string mode, int seeds, string only = "", int pick = -1)
    {
        var t = new Tuning(); SideWork.Threads = 4; var all = Rivals.All.Where(r => only == "" || r.Id == only).ToList();
        if (mode == "show") foreach (var who in all) foreach (var p in new[] { Samples()[0], Fixed("Kite, answers", Samples()[0].Start, true) }) { Console.WriteLine($"\n== {who.Name} against {p.Name}"); Match(who.Id, p, t, seeds, Console.WriteLine); }
        if (mode == "mirror") foreach (var who in all) for (int i = 0; i < 9; i += 3) { var m = RivalMatch.Start(who.Id); var s = m.ScenarioAt(i); foreach (var (k, _) in m.StageAt(i).Army) m.Theirs.TryAdd(k, who.Opening(k)); s = m.ScenarioAt(i); var g = Runner.Map(Enumerable.Range(0, 60).ToList(), x => RivalFight.Play(s, t, m.Theirs.GetValueOrDefault, m.Theirs.GetValueOrDefault, (ulong)x).Win); Console.WriteLine($"{who.Name} stage {i / 3 + 1}: the same packages on both sides, they win {g.Average():P0}, level {g.Count(x => x == .5f)}"); }
        // Armies that could end a match for Fen: how often nobody gets anywhere, between the packages everybody starts with, Fen's own, and what Fen might turn to.
        if (mode == "stall")
        {
            const UnitKind R = UnitKind.Rifle, S = UnitKind.Shieldbearer, L = UnitKind.Lobber, M = UnitKind.Medic, B = UnitKind.Brawler; var fen = Rivals.Get("fen");
            foreach (var army in new (UnitKind, int)[][] { [(R, 6), (S, 2), (M, 2)], [(R, 6), (S, 2), (M, 1)], [(R, 8), (S, 2), (M, 1)], [(R, 6), (S, 2), (L, 2), (M, 1)], [(R, 6), (S, 2), (L, 2), (M, 2)], [(R, 8), (M, 2)], [(R, 6), (L, 2), (M, 2)], [(R, 6), (S, 2), (B, 4), (M, 2)] })
            {
                var m = new Matchup { Ground = Ground.Open }; foreach (var (k, n) in army) { m.Ours.Add(new() { Kind = k, Count = n }); m.Theirs.Add(new() { Kind = k, Count = n }); } var s = m.Build().Scenario; s.TimeLimit = 90; var line = "";
                foreach (var (name, a, b) in new (string, Func<UnitKind, Package?>, Func<UnitKind, Package?>)[] { ("start v start", RivalMatch.First, RivalMatch.First), ("start v Fen", RivalMatch.First, fen.Opening), ("Fen v Fen", fen.Opening, fen.Opening), ("start v fresh", RivalMatch.First, k => fen.Fresh(k)[0]) })
                { var g = Runner.Map(Enumerable.Range(0, 24).ToList(), x => { var w = s.Build(t, (ulong)x + 1, x == 0 ? 0 : LabFight.Shift, q => q.Team == 0 ? a(q.Kind) : b(q.Kind)); var l0 = new RivalLeader(0, s); var l1 = new RivalLeader(1, s); while (w.Winner < 0) { l0.Act(w); l1.Act(w); w.Step(); } return (Who: RivalFight.Judge(w), w.Time); }); line += $"   {name}: them {g.Count(x => x.Who == 1) / 24f:P0}, level {g.Count(x => x.Who < 0) / 24f:P0}, {g.Average(x => x.Time):0} s"; }
                Console.WriteLine($"{string.Join("+", army.Select(x => x.Item2 + " " + x.Item1)),-48}{line}");
            }
        }
        // How long a first round takes to get going: the first hit, the first death and the end, for a few armies and for starting closer together.
        if (mode == "slow")
        {
            const UnitKind R = UnitKind.Rifle, S = UnitKind.Shieldbearer, B = UnitKind.Brawler, L = UnitKind.Lobber;
            foreach (var who in all) foreach (var army in who.Id != "fen" ? new[] { who.Stages[0].Army } : [who.Stages[0].Army, [(R, 8), (S, 1)], [(R, 6), (S, 1)], [(R, 8), (S, 2)], [(R, 8)], [(R, 6), (B, 2)]]) foreach (float closer in new[] { 0f, 3, 5 })
            {
                var m = new Matchup { Ground = Ground.Open }; foreach (var (k, n) in army) { m.Ours.Add(new() { Kind = k, Count = n }); m.Theirs.Add(new() { Kind = k, Count = n }); } var s = m.Build().Scenario; s.TimeLimit = 90; for (int i = 0; i < s.Squads.Count; i++) s.Squads[i] = s.Squads[i] with { X = s.Squads[i].X + (s.Squads[i].Team == 0 ? closer : -closer) };
                var g = Runner.Map(Enumerable.Range(0, 24).ToList(), x => { var w = s.Build(t, (ulong)x + 1, x == 0 ? 0 : LabFight.Shift, q => q.Team == 0 ? RivalMatch.First(q.Kind) : who.Opening(q.Kind)); var a = new RivalLeader(0, s); var b = new RivalLeader(1, s); float hit = -1, dead = -1; int n = w.Units.Count; while (w.Winner < 0) { a.Act(w); b.Act(w); w.Step(); if (hit < 0 && w.Units.Any(u => u.HpShare < 1)) hit = w.Time; if (dead < 0 && w.Units.Count < n) dead = w.Time; } return (hit, dead, w.Time, Who: RivalFight.Judge(w)); });
                Console.WriteLine($"{who.Name,-6}{string.Join("+", army.Select(x => x.Count + " " + x.Kind)),-26} {closer} closer:  first hit {g.Average(x => x.hit):0.0} s, first death {g.Average(x => x.dead):0.0} s, end {g.Average(x => x.Time):0} s, they win {g.Count(x => x.Who == 1) / 24f:P0}, level {g.Count(x => x.Who < 0) / 24f:P0}");
            }
        }
        // One package from the shelf on every unit, never touched and nobody steering. It must not win a match. With a number, only that package, and every round in words.
        if (mode == "still")
        {
            var shelf = new[] { Packages.HoldTheLine(), Packages.Press(), Packages.Kite(), Packages.Headhunter(), Packages.LooseOrder(), Packages.Encircle(), Packages.Bombard() }.Where((_, i) => pick < 0 || i == pick).ToList();
            foreach (var who in all) foreach (var p in shelf) { var line = new List<string>(); int won = 0; for (int i = 1; i <= seeds; i++) { var sw = Stopwatch.StartNew(); var m = Match(who.Id, Fixed(p.Name, _ => p), t, i, pick < 0 ? null : Console.WriteLine); if (m.You >= m.Goal) won++; line.Add($"{m.You}-{m.Them}{(m.Rounds.Any(r => r.Change.StartsWith("Nothing of their own")) ? " your way" : "")}{(m.Rounds.Any(r => r.Change.Contains("being picky")) ? " anything" : "")} {sw.Elapsed.TotalSeconds:0}s"); } Console.WriteLine($"{who.Name,-6} {p.Name,-14} won {won} of {seeds}:  {string.Join("   ", line)}"); }
        }
        // What one thought costs the rest of the game: memory churn stops every thread for a moment, the picture included.
        if (mode == "cost") foreach (var who in all) for (int i = 0; i <= 6; i += 3)
        {
            var m = RivalMatch.Start(who.Id); for (int r = 0; r < i; r++) m.Finish(-1, new()); m.Take(new() { Warm = true }); var rec = new Recording(); RivalFight.Play(m.Scenario(), t, RivalMatch.First, m.Theirs.GetValueOrDefault, 3, rec: rec); m.Finish(0, RivalEyes.Habits(rec, 0, t));
            GC.Collect(); long bytes = GC.GetTotalAllocatedBytes(); int small = GC.CollectionCount(0), big = GC.CollectionCount(2); var pause = GC.GetTotalPauseDuration(); var sw = Stopwatch.StartNew(); var th = new RivalMind(m, t).Think(); sw.Stop(); var stopped = GC.GetTotalPauseDuration() - pause;
            Console.WriteLine($"{who.Name} round {i + 2}: {th.Fights} fights in {sw.ElapsedMilliseconds} ms, {(GC.GetTotalAllocatedBytes() - bytes) / 1e6:0} MB used and dropped, {GC.CollectionCount(0) - small} clean-ups ({GC.CollectionCount(2) - big} large), everything stood still for {stopped.TotalMilliseconds:0} ms, about {stopped.TotalMilliseconds / Math.Max(1, GC.CollectionCount(0) - small):0.0} ms each");
        }
        // A round between two people who have changed nothing yet: their first packages against the player's, and the winner of each stage.
        if (mode == "open") foreach (var who in all) for (int i = 0; i < 9; i += 3) { var m = RivalMatch.Start(who.Id); foreach (var (k, _) in m.StageAt(i).Army) m.Theirs.TryAdd(k, who.Opening(k)); var s = m.ScenarioAt(i); var g = Runner.Map(Enumerable.Range(0, 40).ToList(), x => RivalFight.Play(s, t, RivalMatch.First, m.Theirs.GetValueOrDefault, (ulong)x).Win); Console.WriteLine($"{who.Name} stage {i / 3 + 1}: first packages on both sides, they win {g.Average():P0}, level {g.Count(x => x == .5f)}"); }
        if (mode == "matrix")
        {
            Rule R(Act a, params Condition[] w) => new(a, w); Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v }; var rl = new Condition(Cond.Reloading);
            var steps = new (string, Rule?)[] { ("stand", null), ("fwd1", V(Act.Chase, 1, rl)), ("fwd3", V(Act.Chase, 3, rl)), ("back2", V(Act.BackAway, 2, rl)), ("back3", V(Act.BackAway, 3, rl)), ("back4.5", V(Act.BackAway, 4.5f, rl)), ("back6", V(Act.BackAway, 6, rl)), ("hold5", R(Act.HoldStill, new Condition(Cond.NoEnemyWithin, 5))) };
            var ps = (from a in new[] { Act.AimNearest, Act.AimWeakest, Act.AimWithSquad } from st in steps select (N: a.ToString()[3..6] + "/" + st.Item1, P: new Package { Attack = st.Item2 == null ? [R(a), R(Act.Shoot)] : [R(a), st.Item2, R(Act.Shoot)] })).ToList(); foreach (var x in ps) x.P.Alone(RuleText.Alone.Max);
            var m = RivalMatch.Start("rusk"); var s = m.Scenario(); Console.WriteLine("rows win this % against columns, 8 rifles each\n" + new string(' ', 12) + string.Join("", ps.Select(p => $"{p.N[(p.N.IndexOf('/') + 1)..],8}")));
            foreach (var a in ps) { var g = Runner.Map(ps, b => Enumerable.Range(1, 12).Average(i => 1 - RivalFight.Play(s, t, _ => a.P, _ => b.P, (ulong)i).Win)); Console.WriteLine($"{a.N,-12}" + string.Join("", g.Select(v => $"{v * 100,8:0}")) + $"   avg {g.Average() * 100:0}"); }
        }
        if (mode == "armies")
        {
            // How open the race is: whether every way to run an army has another that beats it.
            Rule R(Act a, params Condition[] w) => new(a, w); Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v }; Condition C(Cond k, float v = 0, UnitKind? u = null) => new(k, v, u); var rl = C(Cond.Reloading); T Pick<T>(Random r, params T[] l) => l[r.Next(l.Length)];
            Package Some(UnitKind k, Random r, UnitKind[] army)
            {
                var p = new Package(); var aim = r.Next(5); if (aim == 0) p.Attack.Add(R(Act.AimNearest)); else if (aim == 1) p.Attack.Add(R(Act.AimWeakest)); else if (aim == 2) { p.Attack.Add(R(Act.AimWithSquad)); p.Attack.Add(R(Act.AimNearest)); } else { p.Attack.Add(new Rule(Act.AimType) { Type = Pick(r, army) }); p.Attack.Add(R(Act.AimWeakest)); }
                if (r.Next(4) == 0) p.Attack.Add(V(Act.BackAway, 7, C(Cond.HealthBelow, 40))); if (r.Next(5) == 0) p.Attack.Add(R(Act.HoldStill, C(Cond.NoEnemyWithin, Pick(r, 5f, 8)))); if (r.Next(5) == 0) p.Attack.Add(R(Act.Regroup, C(Cond.NoEnemyWithin, 6)));
                if (k is UnitKind.Rifle or UnitKind.Lobber) { var st = Pick(r, V(Act.Chase, 1, rl), V(Act.Chase, 2.5f, rl), V(Act.BackAway, 3, rl), V(Act.BackAway, 4.5f, rl), V(Act.BackAway, 6, rl), null); if (st != null) p.Attack.Add(st); p.Attack.Add(R(k == UnitKind.Lobber ? Pick(r, Act.ShootAhead, Act.ShootStraight) : Act.Shoot)); } else p.Attack.Add(R(k == UnitKind.Brawler ? Pick(r, Act.Surround, Act.Shoot) : Act.Shoot));
                if (army.Contains(UnitKind.Lobber) && r.Next(2) == 0) p.Reflexes.Add(R(Act.Dodge, C(Cond.ShellComing))); return p.Alone(RuleText.Alone.Max);
            }
            const UnitKind Ri = UnitKind.Rifle, Br = UnitKind.Brawler, Lo = UnitKind.Lobber, Ru = UnitKind.Runner, Sh = UnitKind.Shieldbearer;
            foreach (var (g, army) in new (Ground, (UnitKind, int)[])[] { (Ground.Open, [(Ri, 8)]), (Ground.Pillars, [(Ri, 8)]), (Ground.Open, [(Br, 6)]), (Ground.Open, [(Ru, 10)]), (Ground.Open, [(Lo, 4)]), (Ground.Open, [(Ri, 6), (Br, 4)]), (Ground.Open, [(Ri, 6), (Ru, 6)]), (Ground.Open, [(Ri, 6), (Lo, 2)]), (Ground.Open, [(Ri, 6), (Sh, 2)]), (Ground.Open, [(Br, 4), (Lo, 2)]), (Ground.Open, [(Ru, 6), (Lo, 3)]), (Ground.Open, [(Sh, 3), (Lo, 3)]), (Ground.Open, [(Ri, 6), (Br, 4), (Ru, 5)]), (Ground.Open, [(Ri, 6), (Sh, 2), (Lo, 2)]), (Ground.Open, [(Ri, 6), (Lo, 2), (Ru, 5)]), (Ground.Choke, [(Ri, 6), (Sh, 2), (Lo, 2)]) })
            {
                var m = new Matchup { Ground = g }; foreach (var (k, n) in army) { m.Ours.Add(new() { Kind = k, Count = n }); m.Theirs.Add(new() { Kind = k, Count = n }); } var s = m.Build().Scenario; s.TimeLimit = 90; var kinds = army.Select(a => a.Item1).ToArray();
                var ps = Enumerable.Range(0, 26).Select(i => { var r = new Random(i * 17 + 3); return kinds.ToDictionary(k => k, k => Some(k, r, kinds)); }).ToList(); var pairs = (from a in Enumerable.Range(0, ps.Count) from b in Enumerable.Range(0, ps.Count) where a < b select (a, b)).ToList(); var win = new float[ps.Count, ps.Count]; var secs = Stopwatch.StartNew(); int level = 0;
                var got = Runner.Map(pairs, x => Enumerable.Range(1, 6).Average(i => { var w = RivalFight.Play(s, t, ps[x.b].GetValueOrDefault, ps[x.a].GetValueOrDefault, (ulong)i).Win; if (w == .5f) Interlocked.Increment(ref level); return w; })); for (int i = 0; i < pairs.Count; i++) { win[pairs[i].a, pairs[i].b] = got[i]; win[pairs[i].b, pairs[i].a] = 1 - got[i]; }
                var counter = Enumerable.Range(0, ps.Count).Select(i => Enumerable.Range(0, ps.Count).Max(j => win[j, i])).ToList(); var avg = Enumerable.Range(0, ps.Count).Select(i => Enumerable.Range(0, ps.Count).Average(j => win[i, j])).ToList(); int top = avg.IndexOf(avg.Max());
                Console.WriteLine($"{g,-8}{string.Join("+", army.Select(a => a.Item2 + " " + a.Item1)),-34} best counter to the best {counter[top]:P0}, to the hardest {counter.Min():P0}, unbeaten {counter.Count(c => c < .6f)}, best wins {avg.Max():P0}, level {level / (6f * pairs.Count):P0}, {secs.Elapsed.TotalSeconds:0}s   {string.Join(" | ", kinds.Select(k => string.Join("; ", Genes.Words(ps[top][k], ""))))}");
            }
        }
        if (mode == "score")
        {
            Console.WriteLine($"{seeds} matches each. rounds won by the player - by the rival, share of matches the player won\n");
            foreach (var who in all) foreach (var make in Samples().SelectMany(p => new[] { (p.Name, p.Start, false, (BotSkill?)null), (p.Name, p.Start, true, null), (p.Name, p.Start, false, BotSkill.Good) }).Where((_, i) => pick < 0 || (pick < 10 ? i % 3 == pick : i == pick - 10))) // 0 to 2: one kind of player with every package. From 10: one line of the table, counted from the top.
            {
                int you = 0, them = 0, won = 0; for (int i = 1; i <= seeds; i++) { var m = Match(who.Id, Fixed(make.Name, make.Start, make.Item3, make.Item4), t, i); you += m.You; them += m.Them; if (m.You >= m.Goal) won++; if (pick >= 10) Console.WriteLine($"  match {i}: {m.You}-{m.Them}"); }
                Console.WriteLine($"{who.Name,-6} {make.Name,-11}{(make.Item3 ? "answers" : make.Item4 != null ? "good hands" : "never changes"),-14} {(float)you / seeds:0.0} - {(float)them / seeds:0.0}   {(float)won / seeds:P0}");
            }
        }
    }
}
