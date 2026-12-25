using System.Numerics; using Macrocraft.Sim;
namespace Macrocraft.Balance;

/// <summary>How one fight ended. Margin runs from 0 (lost without a scratch on them) to 1 (won untouched).</summary>
public readonly record struct Outcome(bool Win, float Margin, float Secs)
{
    public static Outcome Of(World w, float start0, float start1)
    {
        // Whoever got through a gate has not been beaten, so they count as still standing.
        float a = 0, b = w.AwayStrength[1]; foreach (var u in w.Units) if (u.Fights) { if (u.Team == 0) a += u.S.Cost * u.HpShare; else b += u.S.Cost * u.HpShare; }
        bool win = w.Winner == 0;
        return new(win, win ? .5f + .5f * Math.Clamp(a / start0, 0, 1) : .5f * Math.Clamp(1 - b / start1, 0, 1) * (w.Time >= w.TimeLimit ? .5f : 1), w.Time);
    }
}

sealed class ByRef : IEqualityComparer<BotPlan> { public bool Equals(BotPlan? a, BotPlan? b) => ReferenceEquals(a, b); public int GetHashCode(BotPlan p) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(p); }

public static class Runner
{
    /// <summary>All the threads this run was given, or all but four of the PC's when nobody set a limit.</summary>
    public static readonly int Threads = Environment.GetEnvironmentVariable("DOTNET_PROCESSOR_COUNT") != null ? Environment.ProcessorCount : Math.Max(1, Environment.ProcessorCount - 4);
    static readonly ParallelOptions Opt = new() { MaxDegreeOfParallelism = Threads };
    public static long Fights;

    public static R[] Map<T, R>(IReadOnlyList<T> items, Func<T, R> f)
    {
        // Fights differ a lot in length, so each thread takes the next one as it comes free.
        var r = new R[items.Count]; int next = -1; Everyone(() => { int i; while ((i = Interlocked.Increment(ref next)) < items.Count) r[i] = f(items[i]); }); return r;
    }
    public static void Everyone(Action work) => Parallel.For(0, Threads, Opt, _ => work());

    /// <summary>The same fight with more packages to choose from.</summary>
    public static Scenario Offering(Scenario s, IEnumerable<Package> more)
    {
        var c = new Scenario(); foreach (var f in typeof(Scenario).GetFields().Where(f => !f.IsStatic)) f.SetValue(c, f.GetValue(s));
        c.Given = s.Given.Concat(more).DistinctBy(p => string.Join("|", Genes.Words(p, ""))).ToList(); return c;
    }

    /// <summary>Share of slightly shifted copies of the fight that are won unattended. Tells a sound package from a lucky one.</summary>
    public static float Sturdy(Scenario s, Tuning t, Func<Squad, Package?> pick, int tries = 24) => Map(Enumerable.Range(1, tries).ToList(), i => Alone(s, t, pick, (ulong)i, .4f).Win ? 1f : 0f).Average();

    static (float, float) Strengths(Scenario s, Tuning t)
    {
        float a = .001f, b = .001f; foreach (var q in s.Squads) if (t[q.Kind].Damage > 0) { if (q.Team == 0) a += q.Count * t[q.Kind].Cost; else b += q.Count * t[q.Kind].Cost; }
        return (a, b);
    }

    public static Outcome Bot(Scenario s, Tuning t, BotSkill skill, BotPlan plan, int seed)
    {
        Interlocked.Increment(ref Fights); var (a, b) = Strengths(s, t); return Outcome.Of(HumanBot.Play(s, t, skill, plan, seed), a, b);
    }

    /// <summary>
    /// Nobody at the keyboard: every squad is told to attack the nearest known enemy and, whenever it stands idle, the next one. One with a gate behind it is told to attack from where it stands.
    /// It sees only what the side sees, plus where enemies start.
    /// </summary>
    /// <param name="late">Seconds before the first key is pressed: the package and the order both come then.</param>
    /// <param name="together">Select everybody, attack: the whole army goes for one enemy after the other, and nobody stays behind to look after a gate.</param>
    public static Outcome Alone(Scenario s, Tuning t, Func<Squad, Package?> pick, ulong seed = 1, float jitter = 0, Action<World>? watch = null, float late = 0, bool together = false)
    {
        Interlocked.Increment(ref Fights); var w = s.Build(t, seed, jitter, q => q.Team == 0 ? late > 0 ? null : pick(q) : q.Package); var (a, b) = Strengths(s, t);
        if (late > 0)
        {
            while (w.Winner < 0 && w.Time < late) { w.Step(); watch?.Invoke(w); }
            foreach (var q in s.Squads) if (q.Team == 0 && pick(q) is { } p && w.Units.Where(u => u.Team == 0 && u.Tag == q.Group && u.Kind == q.Kind).Select(u => u.Id).ToArray() is { Length: > 0 } ids) w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: p));
        }
        var places = s.Squads.Where(q => q.Team == 1).Select(q => new Vector2(q.X, q.Y)).ToList(); var idle = new Dictionary<int, List<Unit>>();
        if (s.Economy) w.Issue(new(0, OrderKind.Idle, [], Standing: [new() { Make = UnitKind.Worker, AtMinerals = 50, UpTo = 9 }, new() { Make = UnitKind.Rifle, AtMinerals = 50, UpTo = 60 }]));
        Vector2? ring = null;
        while (w.Winner < 0)
        {
            // With a ring to hold: one attack order at it each time it moves, and nothing else.
            if (s.Holds) { if (s.SpotAt(w.Time) != ring) { ring = s.SpotAt(w.Time); foreach (var g in w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier()).GroupBy(u => u.Tag)) w.Issue(new(0, OrderKind.Attack, g.Select(u => u.Id).ToArray(), ring.Value)); } }
            else if (w.Tick % 15 == 0)
            {
                foreach (var l in idle.Values) l.Clear();
                foreach (var u in w.Units) if (u.Team == 0 && u.Kind.IsSoldier() && (together || u.Order.Kind == OrderKind.Idle)) { int of = together ? 0 : u.Tag; if (!idle.TryGetValue(of, out var l)) idle[of] = l = new(); l.Add(u); }
                // The army goes on once most of it has arrived.
                if (together && idle.TryGetValue(0, out var army) && army.Count(u => u.Order.Kind == OrderKind.Idle) * 2 < army.Count) army.Clear();
                foreach (var l in idle.Values)
                {
                    if (l.Count == 0 || !together && w.MindPost(s, l, w.SeenBy(0))) continue; Vector2 mid = default; foreach (var u in l) mid += u.Pos; mid /= l.Count;
                    places.RemoveAll(p => l.Any(u => Vector2.Distance(u.Pos, p) < 3));
                    Vector2? goal = null; float bd = float.MaxValue;
                    foreach (var e in w.SeenBy(0)) { float d = Vector2.Distance(e.Pos, mid); if (d < bd) { bd = d; goal = e.Pos; } }
                    if (goal == null) foreach (var p in places) { float d = Vector2.Distance(p, mid); if (d < bd) { bd = d; goal = p; } }
                    if (w.SeenBy(0).Count == 0 && s.SurviveFor > 0) continue; // holding out: stay put until something comes
                    w.Issue(new(0, OrderKind.Attack, l.Select(u => u.Id).ToArray(), goal ?? new Vector2(w.Rand() * s.Width, w.Rand() * s.Height)));
                }
            }
            w.Step(); watch?.Invoke(w);
        }
        return Outcome.Of(w, a, b);
    }

    /// <summary>Nobody touches anything: no orders and no packages. This must never win a fight.</summary>
    public static Outcome Untouched(Scenario s, Tuning t, ulong seed = 1, float jitter = 0, Func<Squad, Package?>? pick = null) { Interlocked.Increment(ref Fights); var w = s.Build(t, seed, jitter, q => q.Team == 0 ? pick?.Invoke(q) : q.Package); var (a, b) = Strengths(s, t); while (w.Winner < 0) w.Step(); return Outcome.Of(w, a, b); }

    static bool OwnCaptain(Scenario s) => s.Squads.Any(q => q is { Team: 0, Captain: Flag.Own });
    public static List<int> Keys(Scenario s) => s.Squads.Where(q => q.Team == 0 && q.Kind.IsSoldier()).SelectMany(q => new[] { HumanBot.KeyOf(q.Group, q.Kind, false), HumanBot.KeyOf(q.Group, q.Kind, true) }).Concat(s.Economy ? s.Squads.Where(q => q.Kind == UnitKind.Barracks).SelectMany(q => World.FromBarracks.SelectMany(k => new[] { HumanBot.KeyOf(q.Group, k, false), HumanBot.KeyOf(q.Group, k, true) })) : []).Distinct().ToList();

    public sealed record Practised(BotPlan Plan, float Wins, float Margin, List<BotPlan> Liked);

    /// <summary>
    /// A player who retries until they find what works for them: tries many plans, keeps the promising ones, then is scored on
    /// fights they have not practised. Scoring on fresh seeds stops a lucky plan from flattering the result.
    /// </summary>
    public static Practised Practise(Scenario s, Tuning t, BotSkill skill, bool packages, int score, int effort = 45, int salt = 1, IReadOnlyList<BotPlan>? from = null)
    {
        var r = new Random(salt * 7919 + s.Id.Length * 31 + (packages ? 5 : 0)); var keys = Keys(s); int n = packages ? s.Given.Count : 0;
        var start = new List<BotPlan>();
        if (packages) for (int i = 0; i < n; i++) { int k = i; var p = new BotPlan { Use = keys.ToDictionary(x => x, _ => new PackageUse(k)), Standing = s.Economy }; start.Add(p); start.Add(p with { Dodge = false }); start.Add(p with { Wait = true }); }
        // Whoever sees a captain's flag tries one package for hounds and another for everybody else.
        if (packages && s.Squads.Any(q => q.Team == 1 && q.Captain == Flag.Hound)) for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) if (i != j) { var u = new PackageUse(i, j, SwapWhen.FacingHound); start.Add(new() { Use = keys.ToDictionary(x => x, _ => u), Standing = s.Economy, Wait = s.Economy }); }
        // A horn that sounds before a charge is there to be answered, so everybody tries another package for as long as it is up.
        if (packages && s.Squads.Any(q => q.Team == 1 && q.Captain != Flag.None)) for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) if (i != j) { var u = new PackageUse(i, j, SwapWhen.HornUp); start.Add(new BotPlan { Use = keys.ToDictionary(x => x, _ => u) }); }
        // Whoever has seen where the shells of each battery come down leaves the dodging to the packages, sends every squad down a road of its own, and gives it the package for the battery in front.
        if (s.Squads.Any(q => q.Team == 1 && HumanBot.Guesses(q.Package)))
        {
            for (int i = 0; i < Math.Min(n, 4); i++) for (int j = 0; j < Math.Min(n, 4); j++) { int a = i, b = j; if (a != b) start.Add(new() { Use = keys.ToDictionary(x => x, _ => new PackageUse(a, b, SwapWhen.FacingGuessers)), Dodge = false, Together = false, OwnRoad = true }); }
            start.Add(new() { Together = false, OwnRoad = true }); start.Add(new() { Together = false, OwnRoad = true, Step = StepWay.Forward }); start.Add(new() { Together = false, OwnRoad = true, Step = StepWay.None, Room = 0 });
        }
        start.Add(new()); start.Add(new() { Wait = true }); start.Add(new() { Step = StepWay.Forward, Focus = FocusOn.Weakest }); start.Add(new() { Step = StepWay.None, Room = 0 }); start.Add(new() { Merge = true, Focus = FocusOn.Weakest });
        if (keys.Any(k => k % 100 == (int)UnitKind.Keg)) foreach (var p in start.ToList()) start.Add(p with { Ration = false }); // all kegs at once is a plan too
        if (OwnCaptain(s)) start = start.SelectMany(p => new[] { 1, 4, 7 }.Select(c => p with { HornCount = c })).ToList(); // for whom to keep the horn
        var seen = new Dictionary<BotPlan, (float W, float M, int N)>(new ByRef()); int seed = 1;
        void Try(IReadOnlyList<BotPlan> ps, int tries)
        {
            var jobs = ps.SelectMany(p => Enumerable.Range(seed, tries).Select(x => (p, x))).ToList(); seed += tries;
            var got = Map(jobs, j => Bot(s, t, skill, j.p, j.x));
            for (int i = 0; i < jobs.Count; i++) { var (w, m, c) = seen.GetValueOrDefault(jobs[i].p); seen[jobs[i].p] = (w + (got[i].Win ? 1 : 0), m + got[i].Margin, c + 1); }
        }
        float Worth(BotPlan p) { var (w, m, c) = seen[p]; return (w + m * .5f) / c; }
        List<BotPlan> Best(int k) => seen.Keys.OrderByDescending(Worth).Take(k).ToList(); BotPlan Winner() => seen.Where(x => x.Value.N >= 12).OrderByDescending(x => Worth(x.Key)).First().Key;
        // A second player can start from what the first one learned, which saves most of the search.
        if (from != null) { start.AddRange(from.Where(p => p.Feints == 0 && p.Stride == 0)); effort = start.Count; }
        if (s.HasObjective) foreach (var p in start.ToList()) { start.Add(p with { Goal = true }); if (s.Squads.Any(q => q.Target)) start.Add(p with { Goal = true, Wait = false, Side = start.Count % 2 * 2 - 1, SideOf = start.Count / 2 % 3 }); }
        while (start.Count < effort) start.Add(start[r.Next(Math.Min(start.Count, 12))].Mutate(r, keys, n, s.Economy));
        Try(start, 3);
        for (int round = 0; round < (from == null ? 3 : 1); round++) { var top = Best(6); Try(top, 4); Try(Enumerable.Range(0, effort / 3).Select(i => Best(6)[i % Math.Min(6, seen.Count)].Mutate(r, keys, n, s.Economy)).ToList(), 4); }
        Try(Best(8), 12); var best = Winner(); var liked = Best(10);

        // More ideas, in every fight alike, for whatever works so far. Each has tries and dice of its own, so nobody forgets a plan because of it, and it is kept only when it wins more of the same 24 starts.
        void Idea(int dice, Func<BotPlan, bool> has, Func<BotPlan, Random, BotPlan> add)
        {
            seen.Clear(); var d = new Random(salt * dice + s.Id.Length * 31 + (packages ? 5 : 0));
            Try((from ?? []).Where(has).Concat(Enumerable.Range(0, from == null ? effort / 2 : 8).Select(i => add(liked[i % liked.Count], d))).ToList(), 3);
            for (int round = 0; round < (from == null ? 3 : 1); round++) { Try(Best(4), 4); var top = Best(4); Try(Enumerable.Range(0, 10).Select(i => top[i % top.Count].Mutate(d, keys, n, s.Economy)).ToList(), 4); }
            Try(Best(4), 12); var other = Winner(); liked.AddRange(Best(4)); seen.Clear(); Try([best, other], 24); if (Worth(other) > Worth(best)) best = other;
        }
        Idea(104729, p => p.Feints > 0 && p.Stride == 0, (p, d) => p.Feigning(d)); // First turn back a few times on purpose.
        Idea(15485863, p => p.Stride > 0, (p, d) => p.Striding(d)); // Click attack again before the weapons are loaded.
        var fresh = Map(Enumerable.Range(100000, score).ToList(), x => Bot(s, t, skill, best, x));
        return new(best, fresh.Count(o => o.Win) / (float)score, fresh.Average(o => o.Margin), liked);
    }

    /// <summary>
    /// A normal player rather than a perfectionist: each of many players tries eight plans once, gives the best two another go or two,
    /// then plays one attempt that counts. Tells the lead how hard a fight feels in the first quarter of an hour.
    /// </summary>
    public static float DozenTries(Scenario s, Tuning t, BotSkill skill, int players)
    {
        var keys = Keys(s);
        return Map(Enumerable.Range(0, players).ToList(), who =>
        {
            var r = new Random(who * 101 + 17); int seed = 500000 + who * 100; var tried = new List<(BotPlan P, float M)>();
            float Go(BotPlan p) { var o = Bot(s, t, skill, p, seed++); return (o.Win ? 1 : 0) + o.Margin; }
            // The last of the eight is the best so far, but with a few turns back on purpose first.
            for (int i = 0; i < 8; i++) { var p = new BotPlan { Wait = i % 2 == 1, HornCount = OwnCaptain(s) ? 1 + i % 3 * 3 : 0 }; if (i == 7) p = tried.MaxBy(x => x.M).P.Feigning(r); else if (i > 1) p = (i < 5 ? p : tried.MaxBy(x => x.M).P).Mutate(r, keys, 0, s.Economy); tried.Add((p, Go(p))); }
            var best = tried.OrderByDescending(x => x.M).Take(2).Select(x => (x.P, M: (x.M + Go(x.P) + Go(x.P)) / 3)).MaxBy(x => x.M).P;
            return Bot(s, t, skill, best, seed).Win ? 1f : 0f;
        }).Average();
    }
}
