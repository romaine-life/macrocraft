using System.Numerics; using Macrocraft.Sim;

/// <summary>Plays many whole games by themselves and says whether the mode is fair: who wins, how long it takes, whether it ends once it is decided, and whether a cheap trick at the start pays.</summary>
static class Whole
{
    static readonly Level[] Levels = Enum.GetValues<Level>(); static readonly Opening[] Openings = Enum.GetValues<Opening>();
    static readonly ParallelOptions Opt = new() { MaxDegreeOfParallelism = Environment.ProcessorCount };
    static PlanWhen W(PlanCond c, float v = 0) => new(c, v);
    static PlanLine Army(PlanAct a, params PlanWhen[] w) => new(a, w) { Squad = 1 };

    // ---------------------------------------------------------------- make-believe people

    /// <summary>Somebody with one of the plans that come with the game. The army lines stand in for their hands, and overtime is ordered every so many steps.</summary>
    public sealed record Person(string Name, int Overtime, params PlanLine[] Army);
    public static readonly Person[] People =
    [
        new("careless: 12 at a time, never defends, no overtime", 0, Army(PlanAct.March, W(PlanCond.Waiting, 12))),
        new("average: defends, attacks with 16, overtime once a minute", 1800, Army(PlanAct.BringHome, W(PlanCond.UnderAttack)), Army(PlanAct.March, W(PlanCond.Waiting, 16))),
        new("busy: defends, attacks with 20, overtime at once", 15, Army(PlanAct.BringHome, W(PlanCond.UnderAttack)), Army(PlanAct.March, W(PlanCond.Waiting, 20))),
        new("bold: goes with the first 6, later with 16", 1800, Army(PlanAct.March, W(PlanCond.Waiting, 6), W(PlanCond.Before, 300)), Army(PlanAct.BringHome, W(PlanCond.UnderAttack)), Army(PlanAct.March, W(PlanCond.Waiting, 16))),
        new("patient: stays at home until the game says to go", 1800, Army(PlanAct.BringHome, W(PlanCond.UnderAttack))),
    ];
    public static readonly List<BuildPlan> Ours = Skirmish.ForPlayer();
    public static BuildPlan Led(BuildPlan p, IEnumerable<PlanLine> army) { var c = p.Clone(); for (int i = 0; i < c.Lines.Count; i++) c.Lines[i].Pack = p.Lines[i].Pack; c.Lines.AddRange(army.Select(l => l.Clone())); return c; }
    /// <summary>They do what the game tells them: once it says that the time has come, they go with everything.</summary>
    static void Listen(World w)
    {
#if !BASE
        if (w.Tick % 30 == 0 && w.Bases[0].Plan is { } p && p.Lines[0].Do != PlanAct.AllOut && w.Finales().Any(f => f is not (Finale.Everything or Finale.TheirWorkers))) p.Lines.Insert(0, new(PlanAct.AllOut));
#endif
    }

    // ---------------------------------------------------------------- one game

    public sealed record Job(string Kind, string Us, string Them, Func<BuildPlan> A, Func<BuildPlan> B, int Seed, int Overtime = 0, Func<Hand>? Hand = null, bool Swap = false);
    /// <summary>Who won, after how many minutes, and since when it was plain who would.</summary>
    public sealed record Result(Job J, bool Won, float Mins, float Plain, bool Ended, string Note, List<(float Us, float Them)> Course);

    /// <summary>Set for the study of giving up: everybody plays on to the last depot.</summary>
    static bool _toTheEnd;
    /// <summary>What a side has that can fight or earn, each at what it cost and by how much health it has left.</summary>
    static float Strength(World w, int team) { float n = 0; foreach (var u in w.Units) if (u.Team == team && (!u.S.Building || u.Kind == UnitKind.Tower && u.Ready)) n += u.S.Cost * u.HpShare; return n; }

    /// <summary>Nobody plays the same opening to the second twice, so each side starts with a little more or less money. A trick in the first minute is tried with what both really start with.</summary>
    static World SetUp(Job j)
    {
        var w = j.Swap ? Skirmish.Versus(j.B(), j.A(), (ulong)j.Seed, .6f) : Skirmish.Versus(j.A(), j.B(), (ulong)j.Seed, .6f); w.TimeLimit = 0;
        if (j.Kind == "tricks") { w.Bases[0].Suits = true; return w; } /* what they train by hand has a package, as in the game */ var luck = new Random(j.Seed * 31 + 7); for (int t = 0; t < 2; t++) w.Minerals[t] += luck.Next(0, 6) * 10; return w;
    }
    public static Result Play(Job j)
    {
        var w = SetUp(j); int us = j.Swap ? 1 : 0; var hand = j.Hand?.Invoke(); var even = new float[2]; var course = new List<(float, float)>();
#if !BASE
        if (_toTheEnd) for (int t = 0; t < 2; t++) w.Bases[t].Plan!.Lines.RemoveAll(l => l.Do == PlanAct.GiveUp);
#endif
        while (w.Winner < 0 && w.Time < 2400)
        {
            if (j.Overtime > 0 && w.Tick % j.Overtime == 0) foreach (var u in w.Units) if (u.Team == us && u.S.Building && (u.Making.Count > 0 || u.Kind == UnitKind.Depot) && u.OvertimeWait <= 0) w.Issue(new(us, OrderKind.Idle, [u.Id], Overtime: true));
            if (j.Kind != "levels") Listen(w); hand?.Act(w); w.Step();
            if (w.Tick % 30 == 0) { float a = Strength(w, 0), b = Strength(w, 1); if (a > b * .4f) even[0] = w.Time; if (b > a * .4f) even[1] = w.Time; course.Add(us == 0 ? (a, b) : (b, a)); }
        }
        bool ended = w.Winner >= 0, won = w.Winner == us; return new(j, won, w.Time / 60, (ended ? even[1 - w.Winner] : w.Time) / 60, ended, hand?.Note ?? "", course);
    }
    public static List<Result> Run(IEnumerable<Job> jobs) { var all = jobs.ToList(); var done = new Result[all.Count]; Parallel.For(0, all.Count, Opt, i => done[i] = Play(all[i])); return done.ToList(); }

    // ---------------------------------------------------------------- what is played

    static string Name(Level l, Opening o) => $"{l}-{o}";
    public static IEnumerable<Job> Ladder(int n, Level? only = null)
    {
        foreach (var (hi, lo) in new[] { (Level.Sergeant, Level.Recruit), (Level.General, Level.Sergeant) }) if (only == null || hi == only) foreach (var a in Openings) foreach (var b in Openings) for (int g = 0; g < n; g++)
            yield return new("levels", Name(hi, a), Name(lo, b), () => Skirmish.Enemy(hi, a), () => Skirmish.Enemy(lo, b), g + 1, Swap: g % 2 == 1);
    }
    public static IEnumerable<Job> Mirrors(int n)
    {
        foreach (var l in Levels) foreach (var a in Openings) foreach (var b in Openings) if (a < b) for (int g = 0; g < n; g++) yield return new("levels", Name(l, a), Name(l, b), () => Skirmish.Enemy(l, a), () => Skirmish.Enemy(l, b), g + 1, Swap: g % 2 == 1);
    }
    public static IEnumerable<Job> Persons(int n, string only = "")
    {
        for (int g = 0; g < n; g++) for (int q = 0; q < People.Length; q++) for (int p = 0; p < 3; p++) foreach (var l in Levels) foreach (var o in Openings)
        {
            var (who, plan) = (People[q], Ours[p]); string us = $"{q + 1}-{plan.Name}", them = Name(l, o); if (!$"{us} {them}".Contains(only)) continue;
            yield return new("people", us, them, () => Led(plan, who.Army), () => Skirmish.Enemy(l, o), g * 7 + q + 1, who.Overtime);
        }
    }

    // ---------------------------------------------------------------- cheap tricks at the start

    /// <summary>Somebody's hands: at most three clicks a second.</summary>
    public abstract class Hand
    {
        public string Note = ""; public abstract void Act(World w);
        protected static List<Unit> Mine(World w, params UnitKind[] k) => w.Units.Where(u => u.Team == 0 && k.Contains(u.Kind)).ToList();
        protected static Vector2 Middle(IEnumerable<Unit> us) { Vector2 a = default; int n = 0; foreach (var u in us) { a += u.Pos; n++; } return a / Math.Max(1, n); }
        /// <summary>Whom to go for next: workers first, then soldiers, whatever is going up, and at last the depot.</summary>
        protected static Unit? Prey(World w, Vector2 from, bool builders = false)
        {
            var near = w.Units.Where(e => e.Team == 1 && Vector2.Distance(e.Pos, w.Bases[1].Home) < 22).ToList();
            return near.Where(e => e.Kind == UnitKind.Worker && (!builders || e.Job >= 4)).MinBy(e => Vector2.Distance(e.Pos, from) + e.Hp / 12) ?? (builders ? Prey(w, from) : near.Where(e => e.Kind.IsSoldier()).MinBy(e => Vector2.Distance(e.Pos, from)) ?? near.Where(e => !e.Ready).MinBy(e => e.HpShare) ?? near.MinBy(e => e.Hp));
        }
    }
    /// <summary>Workers cross the map and fight. "Focus": all of them hit the same one, and whoever is badly hurt steps back for a moment. "Follow": every new worker goes after them, and nothing else is ever bought.</summary>
    public sealed class WorkerRush(int many, float at, bool focus, bool follow, bool builders = false, float until = 210) : Hand
    {
        readonly HashSet<int> _men = new(); readonly Dictionary<int, int> _back = new(); int _prey; bool _home;
        public override void Act(World w)
        {
            if (w.Tick % 10 != 0 || w.Time < at || _home) return; var all = Mine(w, UnitKind.Worker); var them = w.Bases[1].Home;
            foreach (var u in all) if ((follow || _men.Count < many) && _men.Add(u.Id)) w.Issue(new(0, OrderKind.Move, [u.Id], them + new Vector2(-4, 6)));
            var men = all.Where(u => _men.Contains(u.Id)).ToList(); if (Note == "" && w.Time > 150) Note = $"{all.Count} workers against {w.CountOf(UnitKind.Worker, 1)} at 2:30";
            // Whoever lives goes home once it is over.
            if (!follow && w.Time > until) { _home = true; if (men.Count > 0) w.Issue(new(0, OrderKind.Move, men.Select(u => u.Id).ToArray(), w.MineralNodes[0])); return; }
            var there = men.Where(u => Vector2.Distance(u.Pos, them) < 15).ToList(); if (there.Count < Math.Min(3, men.Count)) return;
            if (!focus) { foreach (var u in there) if (Prey(w, u.Pos, builders) is { } e && u.Order.Target != e.Id) w.Issue(new(0, OrderKind.AttackUnit, [u.Id], e.Pos, e.Id)); return; }
            // One hurt man at a time steps back, as fast as a quick hand could do it.
            foreach (var u in there) if (u.HpShare < .35f && !_back.ContainsKey(u.Id) && w.Units.Any(e => e.Team == 1 && World.Gap(e, u) < 1.5f)) { _back[u.Id] = w.Tick; var away = Vector2.Normalize(u.Pos - them); w.Issue(new(0, OrderKind.Move, [u.Id], w.Map.PushOut(u.Pos + away * 6, u.S.Radius))); return; }
            foreach (int id in _back.Keys.ToList()) if (w.Tick - _back[id] > 120) _back[id] = int.MaxValue;
            var fit = there.Where(u => !_back.TryGetValue(u.Id, out int t) || t == int.MaxValue).ToList(); if (fit.Count == 0) return; var mid = Middle(fit); var prey = w.Get(_prey); if (prey == null || Vector2.Distance(prey.Pos, mid) > 5) prey = Prey(w, mid, builders); if (prey == null) return;
            if (prey.Id != _prey || fit.Any(u => u.Order.Target != prey.Id)) { _prey = prey.Id; w.Issue(new(0, OrderKind.AttackUnit, fit.Select(u => u.Id).ToArray(), prey.Pos, prey.Id)); }
        }
    }
    /// <summary>Rifles who step back between shots go straight for the workers, the first few together and every other two after them.</summary>
    public sealed class Hunt(int first) : Hand
    {
        readonly HashSet<int> _out = new();
        public override void Act(World w)
        {
            if (w.Tick % 30 != 0) return; var men = Mine(w, UnitKind.Rifle); if (Note == "" && w.Time > 210) Note = $"{men.Count} rifles against {w.CountOf(UnitKind.Worker, 1)} workers at 3:30";
            var fresh = men.Where(u => !_out.Contains(u.Id)).ToList(); if (fresh.Count >= (_out.Count == 0 ? first : 2)) foreach (var u in fresh) _out.Add(u.Id);
            var go = men.Where(u => _out.Contains(u.Id)).ToList(); if (go.Count == 0) return; var mid = Middle(go); var prey = w.Units.Where(e => e.Team == 1 && e.Kind == UnitKind.Worker && w.Sees(0, e)).MinBy(e => Vector2.Distance(e.Pos, mid)) ?? w.Units.Where(e => e.Team == 1 && w.Sees(0, e)).MinBy(e => Vector2.Distance(e.Pos, mid));
            w.Issue(new(0, OrderKind.Attack, go.Select(u => u.Id).ToArray(), prey?.Pos ?? w.Bases[1].Home));
        }
    }
    /// <summary>One worker builds a barracks near their base, and everybody it trains attacks at once. "Along": five workers come too when the first soldier steps out.</summary>
    public sealed class Doorstep(bool along, UnitKind kind = UnitKind.Brawler) : Hand
    {
        int _builder; bool _went; readonly HashSet<int> _sent = new();
        public override void Act(World w)
        {
            if (w.Tick % 10 != 0) return; var them = w.Bases[1].Home; var spot = them + new Vector2(-17, 9); var workers = Mine(w, UnitKind.Worker);
            if (_builder == 0) { _builder = workers[0].Id; w.Issue(new(0, OrderKind.Move, [_builder], spot)); } var halls = Mine(w, UnitKind.Barracks);
            if (halls.Count == 0 && w.CountOf(UnitKind.Barracks, 0) == 0 && w.Minerals[0] >= 150 && w.Get(_builder) is { } b && Vector2.Distance(b.Pos, spot) < 8 && w.FindSpot(UnitKind.Barracks, 0, Place.Spot, spot) is { } at) w.Issue(new(0, OrderKind.Idle, [_builder], at, Build: UnitKind.Barracks));
            foreach (var h in halls) if (h.Ready && h.Making.Count < 2 && w.Minerals[0] >= w.T[kind].Cost) w.Issue(new(0, OrderKind.Idle, [h.Id], Train: kind)); var men = Mine(w, UnitKind.Brawler, UnitKind.Rifle);
            if (along && !_went && men.Count > 0) { _went = true; w.Issue(new(0, OrderKind.Attack, workers.Where(u => u.Id != _builder).Take(5).Select(u => u.Id).ToArray(), them)); }
            foreach (var u in men) if (_sent.Add(u.Id) || u.Order.Kind == OrderKind.Idle && w.Tick % 60 == 0) w.Issue(new(0, OrderKind.Attack, [u.Id], them)); if (Note == "" && w.Time > 180) Note = $"{men.Count} soldiers there at 3:00, theirs {w.Units.Count(u => u.Team == 1 && u.Kind.IsSoldier())}";
        }
    }
    static BuildPlan OnlyWorkers => new() { Name = "Only workers", Lines = { new(PlanAct.Train) { Make = UnitKind.Worker, UpTo = 60 } } };
    static BuildPlan Eight => new() { Name = "Eight workers", Lines = { new(PlanAct.Train) { Make = UnitKind.Worker, UpTo = 9 } } };
    static BuildPlan OnlyRifles => new() { Name = "Only rifles", Lines = { new(PlanAct.Train) { Make = UnitKind.Worker, UpTo = 8 }, new(PlanAct.Build) { Make = UnitKind.Barracks }, new(PlanAct.Train) { Make = UnitKind.Rifle, UpTo = 3 }, new(PlanAct.Train) { Make = UnitKind.Worker, UpTo = 11 }, new(PlanAct.Train) { Make = UnitKind.Rifle, UpTo = 40 } } };
    static BuildPlan Average(int plan) => Led(Ours[plan], People[1].Army);
    public static readonly (string Name, Func<BuildPlan> Plan, Func<Hand>? Hand)[] Tricks =
    [
        ("no trick, the Steady plan", () => Average(0), null), ("no trick, the Rush plan", () => Average(2), null),
        ("six workers, each at the nearest, all new ones follow", () => OnlyWorkers, () => new WorkerRush(6, 0, false, true)), ("six workers, all at one, all new ones follow", () => OnlyWorkers, () => new WorkerRush(6, 0, true, true)),
        ("six workers, all at one, while the Steady plan runs", () => Average(0), () => new WorkerRush(6, 0, true, false)), ("six workers after the builder, while the Rush plan runs", () => Average(2), () => new WorkerRush(6, 0, true, false, true)),
        ("two workers, all at one, while the Steady plan runs", () => Average(0), () => new WorkerRush(2, 0, true, false)), ("nine workers at 0:35, all new ones follow", () => OnlyWorkers, () => new WorkerRush(9, 35, true, true)),
        ("a barracks near their base", () => Eight, () => new Doorstep(false)), ("a barracks near their base, five workers along", () => Eight, () => new Doorstep(true)),
        ("a barracks near their base, only rifles", () => Eight, () => new Doorstep(false, UnitKind.Rifle)), ("the first three rifles go for their workers", () => OnlyRifles, () => new Hunt(3)), ("the first two rifles go for their workers", () => OnlyRifles, () => new Hunt(2)),
    ];
    static IEnumerable<Job> Cheap(int n, string only) { foreach (var (name, plan, hand) in Tricks) if (name.Contains(only)) foreach (var l in Levels) foreach (var o in Openings) for (int g = 0; g < n; g++) yield return new("tricks", name, Name(l, o), plan, () => Skirmish.Enemy(l, o), g + 1, 1800, hand); }

    // ---------------------------------------------------------------- what comes out

    static string Share(IEnumerable<Result> r) { var l = r.ToList(); return l.Count == 0 ? "  -" : $"{l.Count(x => x.Won) * 100f / l.Count,3:0}"; }
    static float At(IEnumerable<float> v, float share) { var l = v.OrderBy(x => x).ToList(); return l.Count == 0 ? 0 : l[Math.Min(l.Count - 1, (int)(l.Count * share))]; }
    static void Lengths(string what, List<Result> r)
    {
        if (r.Count == 0) return; int In(float a, float b) => r.Count(x => x.Ended && x.Mins >= a && x.Mins < b) * 100 / r.Count;
        Console.WriteLine($"{what}: {r.Count} games. Under 4 minutes {In(0, 4)}%, 4 to 6 {In(4, 6)}%, 6 to 15 {In(6, 15)}%, over 15 {100 - In(0, 15)}%. Half are over by {At(r.Select(x => x.Mins), .5f):0.0}, nine in ten by {At(r.Select(x => x.Mins), .9f):0.0}, the longest {r.Max(x => x.Mins):0.0}. Went on after it was plain who wins: half {At(r.Select(x => x.Mins - x.Plain), .5f):0.0}, nine in ten under {At(r.Select(x => x.Mins - x.Plain), .9f):0.0} minutes.");
        foreach (var x in r.Where(x => x.Mins > 16 || !x.Ended).OrderByDescending(x => x.Mins).Take(6)) Console.WriteLine($"    {(x.Ended ? $"{x.Mins:0.0} minutes" : "never ended")}: {x.J.Us} against {x.J.Them}, seed {x.J.Seed}{(x.J.Swap ? ", sides changed" : "")}, {(x.Won ? "won" : "lost")}, plain at {x.Plain:0.0}");
    }
    public static int Report(string[] args)
    {
        int n = args.Length > 1 ? int.Parse(args[1]) : 4; string only = args.Length > 2 ? args[2] : ""; string what = args[0]; var clock = System.Diagnostics.Stopwatch.StartNew();
        if (what is "ladder" or "fair")
        {
            var r = Run(Ladder(n, Enum.TryParse(only, out Level l1) ? l1 : null)); Console.WriteLine($"A better level against the one below, {n} games each, how often the better one wins (in brackets the minutes)");
            foreach (var g in r.GroupBy(x => x.J.Us)) Console.WriteLine($"  {g.Key,-16} " + string.Join("   ", g.GroupBy(x => x.J.Them).Select(h => $"{h.Key} {Share(h)}% ({h.Average(x => x.Mins),4:0.0})"))); foreach (var g in r.GroupBy(x => x.J.Us.Split('-')[0])) Console.WriteLine($"  {g.Key} in all: {Share(g)}%");
            Lengths("  How long", r);
        }
        if (what is "mirrors" or "fair")
        {
            var r = Run(Mirrors(n)); Console.WriteLine($"Openings of one level against each other, {n} games each, how often the first wins"); foreach (var g in r.GroupBy(x => x.J.Us.Split('-')[0])) Console.WriteLine($"  {g.Key,-9} " + string.Join("   ", g.GroupBy(x => (x.J.Us.Split('-')[1], x.J.Them.Split('-')[1])).Select(h => $"{h.Key.Item1} against {h.Key.Item2} {Share(h)}% ({h.Average(x => x.Mins),4:0.0})"))); Lengths("  How long", r);
        }
        if (what is "people" or "fair") Persons_(Run(Persons(n, only)), n);
        if (what is "tricks" or "fair")
        {
            var r = Run(Cheap(n, only)); Console.WriteLine($"Tricks at the start, {n} games each, how often they win against Rush/Greedy/Steady of each level");
            foreach (var g in r.GroupBy(x => x.J.Us)) { Console.WriteLine($"  {g.Key,-56} " + string.Join("  ", Levels.Select(l => $"{l} {string.Join("/", Openings.Select(o => Share(g.Where(x => x.J.Them == Name(l, o)))))}")) + $"   in all {Share(g)}%   {g.Average(x => x.Mins):0.0} min"); if (only != "") foreach (var x in g) Console.WriteLine($"      {x.J.Them} {(x.Won ? "won" : "lost")} at {x.Mins:0.0}: {x.Note}"); }
        }
        Console.WriteLine($"({clock.Elapsed.TotalSeconds:0} s)"); return 0;
    }
    /// <summary>When may somebody give up? Plays everything to the last depot and then asks for each rule how often it would have been wrong, and how many minutes it would have saved.</summary>
    public static int Quitting(int n)
    {
        _toTheEnd = true; var r = Run(Ladder(n).Concat(Mirrors(n)).Concat(Persons(n)).Concat(Cheap(n, ""))).Where(x => x.Ended).ToList(); Console.WriteLine($"{r.Count} games to the last depot. Each rule: how often somebody would have given up who won, how many of the games would have ended by it, and the minutes saved in those (half, nine in ten)");
        foreach (int least in new[] { 300, 600, 900 }) foreach (int below in new[] { 15, 20, 25, 30, 35, 40 }) foreach (int hold in new[] { 10, 20, 30 })
        {
            int wrong = 0, right = 0; var saved = new List<float>(); foreach (var x in r)
            {
                // Only the computer gives up. Of two computers, either may.
                bool people = x.J.Kind != "levels"; int us = 0, them = 0; for (int i = 0; i < x.Course.Count; i++)
                {
                    var (a, b) = x.Course[i]; them = a >= least && b * 100 < a * below ? them + 1 : 0; us = !people && b >= least && a * 100 < b * below ? us + 1 : 0;
                    if (them > hold || us > hold) { bool usWin = them > hold; if (usWin == x.Won) { right++; saved.Add(x.Mins - (i + 1) / 60f); } else wrong++; break; }
                }
            }
            Console.WriteLine($"  below {below}% for {hold} s, winner has {least}: wrong {wrong}, right {right * 100 / r.Count}% of the games, saves {At(saved, .5f):0.0} and {At(saved, .9f):0.0}");
        }
        return 0;
    }
    /// <summary>"trace Rush-General 1 six workers, all at one": what both sides have, every few seconds.</summary>
    public static int Trace(string[] args)
    {
        string them = args[1], only = args.Length > 3 ? args[3] : ""; int seed = int.Parse(args[2]); float step = args.Length > 4 ? float.Parse(args[4]) : 5, until = args.Length > 5 ? float.Parse(args[5]) : 150, from = args.Length > 6 ? float.Parse(args[6]) : 0; var j = Cheap(seed, only).Concat(Persons(seed)).Concat(Ladder(seed)).Concat(Mirrors(seed)).First(x => x.Seed == seed && x.Them == them && x.Us.Contains(only)); Console.WriteLine($"{j.Us} against {j.Them}{(j.Swap ? ", sides changed: the first is on the right" : "")}");
        var w = SetUp(j); var hand = j.Hand?.Invoke();
        while (w.Winner < 0 && w.Time < until)
        {
            if (j.Overtime > 0 && w.Tick % j.Overtime == 0) foreach (var u in w.Units) if (u.Team == 0 && u.S.Building && (u.Making.Count > 0 || u.Kind == UnitKind.Depot) && u.OvertimeWait <= 0) w.Issue(new(0, OrderKind.Idle, [u.Id], Overtime: true));
            if (j.Kind != "levels") Listen(w); hand?.Act(w); w.Step(); if (w.Time < from) continue; foreach (var e in w.Events) if (e.Kind == EvKind.Built) Console.WriteLine($"      {PlanText.Clock(w.Time)} side {e.Other} finished {(e.Value > 0 ? "a doctrine" : w.GetAny(e.Unit)!.Kind)}");
            if (w.Tick % (int)(step * World.Rate) == 0) Console.WriteLine($"{PlanText.Clock(w.Time),5} " + string.Join("   |  ", new[] { 0, 1 }.Select(t => { var k = w.Units.Where(u => u.Team == t && u.Kind == UnitKind.Worker).ToList(); var men = w.Units.Where(u => u.Team == t && u.Kind.IsSoldier()).ToList(); return $"{k.Count,2} workers ({k.Sum(u => u.Hp),3:0} hp, {k.Count(u => u.Order.Kind == OrderKind.AttackUnit),2} fight, {k.Count(u => u.Hiding)} hide, {k.Count(u => u.Job is > 0 and < 4),2} mine) {string.Join(" ", men.GroupBy(u => u.Kind).OrderBy(g => g.Key).Select(g => $"{g.Count()}{g.Key.ToString()[..2]}"))} {(men.Count(u => u.Mission != null) is > 0 and var o ? $"({o} out)" : "")} {w.CountOf(UnitKind.Barracks, t)}b {w.CountOf(UnitKind.Tower, t)}t {w.Units.Count(u => u.Team == t && u.Kind == UnitKind.Depot)}d {w.Minerals[t],4:0} saved, mined {w.Bases[t].Mined,5:0}"; })));
        }
        Console.WriteLine($"winner {w.Winner} at {PlanText.Clock(w.Time)}"); if (w.Winner < 0) foreach (var u in w.Units) Console.WriteLine($"   side {u.Team} {u.Kind} at {u.Pos.X:0},{u.Pos.Y:0} hp {u.Hp:0} {u.Order.Kind} to {u.Order.Point.X:0},{u.Order.Point.Y:0} {u.Mission} job {u.Job}{(u.Ready ? "" : " going up")} squad {u.Squad} target {w.GetAny(u.Target)?.Kind} fire {u.Fire?.Kind} goes to {u.MoveTo} with {u.Package?.Name} rule {u.RuleIndex} aim {u.AimIndex} {u.RulePart} {u.Phase} closer {(w.Tick - u.CloserAt) / 30}s"); return 0;
    }
    static void Persons_(List<Result> r, int n)
    {
        Console.WriteLine($"Make-believe people with the game's plans, {n} games each, how often they win against Rush/Greedy/Steady of each level");
        for (int q = 0; q < People.Length; q++) foreach (var p in Ours.Take(3)) { var mine = r.Where(x => x.J.Us == $"{q + 1}-{p.Name}").ToList(); if (mine.Count > 0) Console.WriteLine($"  {(p == Ours[0] ? People[q].Name : ""),-58} {p.Name,-7} " + string.Join("  ", Levels.Select(l => $"{l} {string.Join("/", Openings.Select(o => Share(mine.Where(x => x.J.Them == Name(l, o)))))}"))); }
        foreach (var p in Ours.Take(3)) { var mine = r.Where(x => x.J.Us.EndsWith("-" + p.Name)).ToList(); if (mine.Count > 0) Console.WriteLine($"  {"everybody",-58} {p.Name,-7} " + string.Join("  ", Levels.Select(l => $"{l} {string.Join("/", Openings.Select(o => Share(mine.Where(x => x.J.Them == Name(l, o)))))}"))); }
        foreach (var l in Levels) { var those = r.Where(x => x.J.Them.StartsWith(l.ToString())).ToList(); if (those.Count > 0) Console.WriteLine($"  Against a {l}: {Share(those)}% won. " + string.Join(", ", People.Select((q, i) => $"{q.Name.Split(':')[0]} {Share(those.Where(x => x.J.Us.StartsWith($"{i + 1}-")))}%")) + ". " + string.Join(", ", Ours.Take(3).Select(p => $"with {p.Name} {Share(those.Where(x => x.J.Us.EndsWith("-" + p.Name)))}%"))); }
        Lengths("  How long", r);
    }
}
