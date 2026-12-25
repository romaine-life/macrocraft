using System.Numerics; using Macrocraft.Sim;

/// <summary>
/// Somebody who never opens the package editor. They give each squad a package as it was handed out, one plain order at the start, and change one package later on, or none.
/// Fights 5 to 8 ask for a rule of the player's own, so none of this may win them. HumanBot fights with quick hands and tries a few hundred plans; this one has slow hands and tries everything a person might.
/// The fight is always the fixed one. What varies is the person: when they press the keys, where they click, and which squad comes first.
/// </summary>
public sealed class LazyPlayer
{
    public enum Told { Nothing, Attack, Walk, Hold, /* right-click on the man with the flag */ Captain, /* step back first and attack then */ BackFirst }
    public enum SwapAt { Never, Time, Horn, /* the key is held down for as long as the horn is up or the charge is on */ WhileHorn }
    /// <summary>What one squad gets at the start.</summary>
    /// <param name="Pack">Its package, by its place in <see cref="Packs"/>, or -1 for none.</param>
    /// <param name="Mark">Where the click goes, by its place in <see cref="Marks"/>, or -1 for whoever is nearest to the squad then.</param>
    public readonly record struct Job(int Pack, Told Told, int Mark = -1);
    /// <param name="Later">Seconds between the keys and the click, or between the step back and the attack.</param>
    /// <param name="Again">A new attack click at whoever is nearest each time a squad stands about.</param>
    /// <param name="Briefed">Everything is given before the clock starts, while the briefing is open.</param>
    /// <param name="Who">Whose package is changed later on: a squad by its place in <see cref="Squads"/>, or -1 for all of them.</param>
    public sealed record Plan(Job[] Jobs, float Later = 0, bool Again = false, bool Briefed = false, SwapAt Swap = SwapAt.Never, float When = 0, int Who = -1, int To = -1)
    {
        public string Key => Later > 0 && Jobs.All(j => j.Told == Told.Nothing) ? (this with { Later = 0 }).Key : $"{string.Join(' ', Jobs.Select(j => $"{j.Pack},{(int)j.Told},{j.Mark}"))} {Later} {Again} {Briefed} {(int)Swap} {When} {Who} {To}";
    }
    /// <summary>A place somebody might click on. A block of enemies is clicked where it stands by then.</summary>
    public sealed record Mark(string Name, Vector2 At, int[] Foes, bool Ours = false);
    public readonly record struct End(bool Win, float Margin, float Secs);
    public sealed record Found(Plan Plan, int Won, int Of, float Margin) { public float Share => Won / (float)Math.Max(1, Of); }

    public readonly Scenario S; readonly Tuning _t; public readonly List<Package> Packs; public readonly int[] Squads; public readonly List<Mark> Marks = new();
    readonly bool _horns, _captains; readonly float _strong0 = .001f, _strong1 = .001f; readonly Vector2[] _homes; public long Fights, Ticks;
    /// <summary>Says how far it is, for whoever waits.</summary>
    public Action<string>? Tells;
    /// <summary>Clicks land up to this far beside the mark. Everything at the start is pressed between the first and the second of these.</summary>
    public const float Beside = 1.5f, Soonest = .3f, Latest = 3;

    /// <summary>What somebody can have on their keys in this fight who takes what is there: whatever the fights up to it have handed out, and the three that are on the keys in every fight that lets them bring packages.</summary>
    public static List<Package> OnKeys(Scenario s)
    {
        int at = Campaign.All.ToList().FindIndex(x => x.Id == s.Id); var all = s.Given.Concat(at < 0 ? [] : Campaign.All.Take(at).SelectMany(x => x.Given));
        if (s.CanEdit) all = all.Concat(HomeKeys.First.Select(n => Packages.Starter().First(p => p.Name == n))); return all.DistinctBy(p => p.Name).ToList();
    }
    /// <summary>Everything the lists offer by then as well: what no fight hands out, and the packages of enemies already beaten.</summary>
    public static List<Package> OnShelf(Scenario s)
    {
        int at = Campaign.All.ToList().FindIndex(x => x.Id == s.Id); bool Before(Scenario x, int n) { int i = Campaign.All.ToList().FindIndex(y => y.Id == x.Id); return i >= 0 && i < n; }
        var shelf = new Shelf(x => Before(x, at + 1), x => Before(x, at), Campaign.All.Take(Math.Max(0, at)).Select(x => x.Id).ToHashSet(), new HashSet<string>(), new HashSet<string>(), false);
        return OnKeys(s).Concat(shelf.Game().Concat(shelf.Foes()).Select(x => x.P)).DistinctBy(p => p.Name).ToList();
    }

    public LazyPlayer(Scenario s, IEnumerable<Package>? packs = null, Tuning? t = null)
    {
        S = s; _t = t ?? new(); Packs = (packs ?? OnKeys(s)).ToList(); Squads = s.Squads.Where(q => q.Team == 0 && q.Group > 0 && q.Kind.IsSoldier()).Select(q => q.Group).Distinct().Order().ToArray();
        foreach (var q in s.Squads) if (_t[q.Kind].Damage > 0) { if (q.Team == 0) _strong0 += q.Count * _t[q.Kind].Cost; else _strong1 += q.Count * _t[q.Kind].Cost; }
        _captains = s.Squads.Any(q => q.Team == 1 && q.Captain != Flag.None); _horns = _captains;
        var w = s.Build(_t, 1); _homes = Squads.Select(g => Middle(w.StartGroups[g].Select(w.Get).OfType<Unit>())).ToArray(); int id = 1;
        void Add(Mark m) { if (Marks.TrueForAll(x => Vector2.Distance(x.At, m.At) > 2.5f)) Marks.Add(m); }
        foreach (var q in s.Squads.Where(q => q.At <= 0)) { var ids = Enumerable.Range(id, q.Count).ToArray(); id += q.Count; if (q.Team == 1) Add(new($"the {RuleText.TypeNames(q.Kind)}", new(q.X, q.Y), ids)); }
        // What the fight is about: a gate, home, a ring, or where walkers are going. Then where later ones come from, and where they are heading.
        foreach (var g in s.Gates) { var to = _homes.MinBy(h => g.Distance(h)); var by = g.Middle + Dir(new Vector2(s.Width, s.Height) / 2 - g.Middle) * 3; Add(new(s.Gates.Length > 1 ? $"the gate at {g.Middle.X:0},{g.Middle.Y:0}" : "the gate", by, [], true)); }
        if (s.Rally is { } home) Add(new("home", home, [], true)); foreach (var p in s.Spots) Add(new("the ring", p, [], true)); foreach (var (_, way) in s.Routes) Add(new("the end of their road", way[^1], [], true));
        foreach (var q in s.Squads.Where(q => q.Team == 1 && q.At > 0)) Add(new($"where the {RuleText.TypeNames(q.Kind)} will come from", new(q.X, q.Y), []));
        for (int i = 0; i < _homes.Length; i++) Add(new($"where squad {Squads[i]} stands", _homes[i], [], true));
    }
    static Vector2 Dir(Vector2 v) { float l = v.Length(); return l < 1e-5f ? default : v / l; }
    static Vector2 Middle(IEnumerable<Unit> us) { Vector2 m = default; int n = 0; foreach (var u in us) { m += u.Pos; n++; } return n == 0 ? default : m / n; }

    // ---------------------------------------------------------------- one fight

    public End Play(Plan p, int seed, Action<World>? watch = null)
    {
        Interlocked.Increment(ref Fights); var r = new Random(seed); var w = S.Build(_t, 1); var todo = new List<(float At, Action Do)>(); var groups = Squads.Select(g => w.StartGroups[g].ToArray()).ToArray(); int all = groups.Length; var everyone = groups.SelectMany(g => g).ToArray();
        float Between(float a, float b) => a + r.NextSingle() * (b - a); Vector2 Slip(Vector2 v) { float a = r.NextSingle() * MathF.Tau, d = MathF.Sqrt(r.NextSingle()) * Beside; return w.Map.Clamp(v + new Vector2(MathF.Cos(a), MathF.Sin(a)) * d, .5f); }
        int[] Alive(int[] ids) => ids.Where(i => w.Get(i) != null).ToArray();
        void Give(int[] ids, int pack) { if ((ids = Alive(ids)).Length > 0) w.Issue(new(0, OrderKind.Idle, ids, SetsPackage: true, Package: pack < 0 ? null : Packs[pack])); }
        Vector2 Nearest(int[] ids)
        {
            var mid = Middle(ids.Select(w.Get).OfType<Unit>()); Vector2? at = null; float bd = float.MaxValue; foreach (var e in w.SeenBy(0)) if (e.Alive && Vector2.Distance(e.Pos, mid) is var d && d < bd) { bd = d; at = e.Pos; }
            if (at == null) foreach (var m in Marks) if (m.Foes.Length > 0 && Vector2.Distance(m.At, mid) is var d && d < bd && d > 3) { bd = d; at = m.At; } return at ?? new Vector2(S.Width, S.Height) - mid;
        }
        Vector2 Where(int mark, int[] ids)
        {
            if (mark < 0) return Nearest(ids); var m = Marks[mark]; if (m.Foes.Length == 0) return m.At; var seen = m.Foes.Select(w.Get).OfType<Unit>().Where(u => w.Sees(0, u)).ToList(); return seen.Count > 0 ? Middle(seen) : m.Foes.Any(i => w.Get(i) != null) ? m.At : Nearest(ids);
        }
        void Tell(int[] ids, Told told, int mark)
        {
            if ((ids = Alive(ids)).Length == 0) return;
            switch (told)
            {
                case Told.Attack: w.Issue(new(0, OrderKind.Attack, ids, Slip(Where(mark, ids)))); break; case Told.Walk: w.Issue(new(0, OrderKind.Move, ids, Slip(Where(mark, ids)))); break; case Told.Hold: w.Issue(new(0, OrderKind.Hold, ids)); break;
                case Told.Captain: if (w.SeenBy(0).Where(u => u.IsCaptain).MinBy(u => Vector2.Distance(u.Pos, w.Get(ids[0])!.Pos)) is { } man) w.Issue(new(0, OrderKind.AttackUnit, ids, man.Pos, man.Id)); else w.Issue(new(0, OrderKind.Attack, ids, Slip(Nearest(ids)))); break;
                case Told.BackFirst: var mid = Middle(ids.Select(w.Get).OfType<Unit>()); w.Issue(new(0, OrderKind.Move, ids, Slip(mid + Dir(mid - Where(mark, ids)) * 8))); break;
            }
        }
        // One key and one click for everybody, where everybody gets the same. Otherwise squad by squad, in any order.
        var first = new List<Action>(); var second = new List<(int[] Ids, Job J)>();
        if (p.Jobs.All(j => j == p.Jobs[0]) && (p.Jobs[0].Told != Told.Attack || p.Jobs[0].Mark >= 0 || all == 1)) { if (p.Jobs[0].Pack >= 0) first.Add(() => Give(everyone, p.Jobs[0].Pack)); second.Add((everyone, p.Jobs[0])); }
        else foreach (int i in Enumerable.Range(0, all).OrderBy(_ => r.Next()).ToArray()) { int k = i; if (p.Jobs[k].Pack >= 0) first.Add(() => Give(groups[k], p.Jobs[k].Pack)); second.Add((groups[k], p.Jobs[k])); }
        second.RemoveAll(x => x.J.Told == Told.Nothing); var acts = new List<Action>(); bool two = p.Later > 0 || p.Jobs.Any(j => j.Told == Told.BackFirst);
        // With the click right after the key, each squad gets both before the next one has its turn.
        if (!two && first.Count == second.Count) for (int i = 0; i < first.Count; i++) { acts.Add(first[i]); var (ids, j) = second[i]; acts.Add(() => Tell(ids, j.Told, j.Mark)); }
        else { acts.AddRange(first); foreach (var (ids, j) in second) if (!two || j.Told == Told.BackFirst) acts.Add(() => Tell(ids, j.Told, j.Mark)); }
        var times = acts.Select(_ => p.Briefed ? 0 : Between(Soonest, Latest)).Order().ToArray(); for (int i = 0; i < acts.Count; i++) todo.Add((times[i], acts[i]));
        if (two) foreach (var (ids, j) in second) { float at = (p.Briefed ? 0 : Soonest + .5f) + MathF.Max(p.Later, j.Told == Told.BackFirst ? 2 : 0) + Between(0, 1.2f); todo.Add((at, () => Tell(ids, j.Told == Told.BackFirst ? Told.Attack : j.Told, j.Mark))); }
        int[] swaps = p.Who < 0 ? everyone : groups[p.Who]; if (p.Swap == SwapAt.Time) todo.Add((MathF.Max(.3f, p.When + Between(-.5f, .5f)), () => Give(swaps, p.To)));
        bool up = false, held = false; float hears = 0; int from = 0; var idle = new int[all];
        while (w.Winner < 0)
        {
            for (int i = 0; i < todo.Count; i++) if (todo[i].At <= w.Time) { var act = todo[i].Do; todo.RemoveAt(i--); act(); }
            if (p.Swap is SwapAt.Horn or SwapAt.WhileHorn)
            {
                bool now = false; foreach (var h in w.Horns) now |= h.Team == 1 && h.Raised; if (p.Swap == SwapAt.WhileHorn && !now) foreach (var u in w.Units) if (u.Team == 1 && u.Charge > 0) { now = true; break; }
                if (now != up) { up = now; hears = w.Time + Between(.3f, .7f); }
                if (up != held && w.Time >= hears && !(p.Swap == SwapAt.Horn && !up)) { held = up; if (held) Give(swaps, p.To); else if (p.Who >= 0) Give(swaps, p.Jobs[p.Who].Pack); else for (int i = 0; i < all; i++) Give(groups[i], p.Jobs[i].Pack); }
            }
            if (p.Again && w.Tick % 6 == 0 && todo.Count == 0) for (int i = 0; i < all; i++)
            {
                int n = 0, still = 0; foreach (int id in groups[i]) if (w.Get(id) is { } u) { n++; if (u.Order.Kind == OrderKind.Idle) still++; } if (n == 0 || still * 2 < n || p.Jobs[i].Told is Told.Hold or Told.Nothing) { idle[i] = 0; continue; }
                if (idle[i] == 0) idle[i] = w.Tick + (int)(Between(.5f, 1.5f) * World.Rate); else if (w.Tick >= idle[i] && w.SeenBy(0).Count + from >= 0) { idle[i] = 0; Tell(groups[i], Told.Attack, -1); }
            }
            w.Step(); watch?.Invoke(w);
        }
        Interlocked.Add(ref Ticks, w.Tick); float a = 0, b = w.AwayStrength[1]; foreach (var u in w.Units) if (u.Fights) { if (u.Team == 0) a += u.S.Cost * u.HpShare; else b += u.S.Cost * u.HpShare; } bool win = w.Winner == 0;
        return new(win, win ? .5f + .5f * Math.Clamp(a / _strong0, 0, 1) : .5f * Math.Clamp(1 - b / _strong1, 0, 1) * (w.Time >= w.TimeLimit ? .5f : 1), w.Time);
    }

    // ---------------------------------------------------------------- trying everything

    static R[] Map<T, R>(IReadOnlyList<T> items, Func<T, R> f)
    {
        var got = new R[items.Count]; int next = -1; int threads = Math.Max(1, Environment.ProcessorCount); Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, _ => { int i; while ((i = Interlocked.Increment(ref next)) < got.Length) got[i] = f(items[i]); }); return got;
    }
    sealed class Tally { public Plan P = null!; public int Won, Of; public float Margin, Longest; public float Worth => (Won + Margin * .5f) / Of; }
    readonly Dictionary<string, Tally> _seen = new();

    /// <summary>The same people for every plan, so that one plan does not look better than another only because its player was quicker.</summary>
    void Try(IEnumerable<Plan> plans, int tries)
    {
        var all = new List<Tally>(); foreach (var p in plans) { if (!_seen.TryGetValue(p.Key, out var y)) _seen[p.Key] = y = new() { P = p }; if (!all.Contains(y)) all.Add(y); } var jobs = all.SelectMany(y => Enumerable.Range(y.Of + 1, tries).Select(n => (y, n))).ToList();
        var got = Map(jobs, j => Play(j.y.P, j.n)); for (int i = 0; i < got.Length; i++) { var y = jobs[i].y; y.Of++; y.Margin += got[i].Margin; y.Longest = MathF.Max(y.Longest, got[i].Secs); if (got[i].Win) y.Won++; }
    }
    List<Tally> Best(int n, int least = 1) => _seen.Values.Where(y => y.Of >= least).OrderByDescending(y => y.Worth).ThenBy(y => y.P.Key, StringComparer.Ordinal).Take(n).ToList();

    /// <summary>What one order for everybody can be, without a place that nobody would click on.</summary>
    IEnumerable<(Told Told, int Mark)> Orders()
    {
        yield return (Told.Nothing, -1); yield return (Told.Hold, -1); yield return (Told.Attack, -1); yield return (Told.BackFirst, -1); if (_captains) yield return (Told.Captain, -1);
        for (int m = 0; m < Marks.Count; m++) { yield return (Told.Attack, m); if (Marks[m].Ours) yield return (Told.Walk, m); }
    }
    IEnumerable<int[]> Shares(int squads) { if (squads == 0) { yield return []; yield break; } foreach (var rest in Shares(squads - 1)) for (int k = -1; k < Packs.Count; k++) yield return [.. rest, k]; }

    /// <summary>Tries wide with few tries each, goes on with what does best, and gives the best twenty new tries that nobody has practised on.</summary>
    /// <param name="fresh">New tries for each of the best twenty. The best three of those get three times as many again.</param>
    /// <param name="may">Leaves out plans that do not fit, such as those without an edited package.</param>
    /// <param name="swaps">Whether a package may be changed later on.</param>
    /// <param name="wide">How many plans to begin with, and how hard to look after that: 1 is the usual.</param>
    public List<Found> Search(int fresh = 40, Func<Plan, bool>? may = null, bool swaps = true, float wide = 1)
    {
        var dice = new Random(4711); int Many(int n) => Math.Max(4, (int)(n * wide)); bool May(Plan p) => may == null || may(p); _seen.Clear();
        // Every way of handing the packages round, with every order that everybody gets alike.
        var start = Shares(Squads.Length).SelectMany(s => Orders().Select(o => new Plan(s.Select(k => new Job(k, o.Told, o.Mark)).ToArray()))).Where(May).ToList(); int most = Many(1200);
        if (start.Count > most) start = start.Where(p => p.Jobs.All(j => j.Pack == p.Jobs[0].Pack)).Concat(start.OrderBy(_ => dice.Next())).Distinct().Take(most).ToList();
        Tells?.Invoke($"{start.Count} plans"); Try(start, 2); Tells?.Invoke("tried"); Try(Best(Many(60)).Select(y => y.P), 2); Grow(3);
        if (swaps)
        {
            // Changing a package can save a plan that is lost without it, so the swap is tried on many: the best ones, and the best one of every way of handing the packages round.
            var on = Best(10).Concat(_seen.Values.OrderByDescending(y => y.Worth).DistinctBy(y => string.Join(',', y.P.Jobs.Select(j => j.Pack))).Take(14)).Distinct().Select(y => y).ToList(); var with = new List<Plan>();
            foreach (var y in on) foreach (int who in Squads.Length == 1 ? [-1] : Enumerable.Range(-1, Squads.Length + 1)) for (int to = -1; to < Packs.Count; to++)
            {
                if (y.P.Jobs.Where((_, i) => who < 0 || who == i).All(j => j.Pack == to)) continue; for (float at = 3; at < y.Longest - 2; at += 2) with.Add(y.P with { Swap = SwapAt.Time, When = at, Who = who, To = to });
                if (_horns) { with.Add(y.P with { Swap = SwapAt.Horn, Who = who, To = to }); with.Add(y.P with { Swap = SwapAt.WhileHorn, Who = who, To = to }); }
            }
            Tells?.Invoke($"{with.Count} swaps"); Try(with.Where(May).OrderBy(p => p.Swap == SwapAt.Time ? 1 : 0).ThenBy(_ => dice.Next()).Take(Many(1000)), 1); Try(Best(Many(80)).Select(y => y.P), 3); Grow(3);
        }
        Tells?.Invoke("the best"); Try(Best(Many(40)).Select(y => y.P), 6); var top = Best(20, 6).Select(y => y.P).ToList();
        var again = Fresh(top, fresh, 100000); var last = Fresh(again.Take(3).Select(f => f.Plan).ToList(), fresh * 3, 200000); return last.Concat(again.Skip(3)).ToList();

        void Grow(int rounds) { for (int i = 0; i < rounds; i++) { var on = Best(16); Try(on.SelectMany(y => Enumerable.Range(0, Many(8)).Select(_ => Change(y.P, dice, swaps, y.Longest))).Where(May), 2); Try(Best(Many(30)).Select(y => y.P), 3); } }
    }
    /// <summary>How plans do with people nobody has seen before, the best first.</summary>
    public List<Found> Fresh(IReadOnlyList<Plan> plans, int tries, int seed)
    {
        var jobs = plans.SelectMany(p => Enumerable.Range(seed, tries).Select(n => (p, n))).ToList(); var got = Map(jobs, j => Play(j.p, j.n));
        return plans.Select((p, i) => { var mine = got.Skip(i * tries).Take(tries).ToList(); return new Found(p, mine.Count(e => e.Win), tries, mine.Average(e => e.Margin)); }).OrderByDescending(f => f.Share + f.Margin * .01f).ToList();
    }

    Plan Change(Plan p, Random r, bool swaps, float secs)
    {
        var jobs = p.Jobs.ToArray(); var orders = Orders().ToList(); int one = r.Next(jobs.Length);
        switch (r.Next(swaps ? 9 : 6))
        {
            case 0: { var o = orders[r.Next(orders.Count)]; jobs[one] = jobs[one] with { Told = o.Told, Mark = o.Mark }; return p with { Jobs = jobs }; }
            case 1: { var o = orders[r.Next(orders.Count)]; for (int i = 0; i < jobs.Length; i++) jobs[i] = jobs[i] with { Told = o.Told, Mark = o.Mark }; return p with { Jobs = jobs }; }
            case 2: jobs[one] = jobs[one] with { Pack = r.Next(-1, Packs.Count) }; return p with { Jobs = jobs };
            case 3: return p with { Later = p.Later > 0 && r.Next(2) == 0 ? 0 : 1 + r.Next(12) }; case 4: return p with { Again = !p.Again }; case 5: return p with { Briefed = !p.Briefed };
            case 6: if (p.Swap == SwapAt.Time) return p with { When = MathF.Max(1, p.When + (r.Next(2) * 2 - 1) * (1 + r.Next(3)) * .5f) }; goto default;
            case 7: if (p.Swap != SwapAt.Never) return p with { To = r.Next(-1, Packs.Count) }; goto default;
            default: return p with { Swap = _horns && r.Next(2) == 0 ? r.Next(2) == 0 ? SwapAt.Horn : SwapAt.WhileHorn : SwapAt.Time, When = 2 + r.Next(Math.Max(1, (int)(secs * 2) - 6)) * .5f, Who = jobs.Length == 1 ? -1 : r.Next(-1, jobs.Length), To = r.Next(-1, Packs.Count) };
        }
    }

    // ---------------------------------------------------------------- in words

    string On(int pack) => pack < 0 ? "no package" : Packs[pack].Name; string At(int mark) => mark < 0 ? "whoever is nearest" : Marks[mark].Name;
    string Does(Told t, int mark) => t switch { Told.Nothing => "no order", Told.Attack => $"attack click at {At(mark)}", Told.Walk => $"right-click to {At(mark)}", Told.Hold => "Hold (H)", Told.Captain => "right-click on their captain", _ => "step back, then attack whoever is nearest" };
    public string Words(Plan p)
    {
        var s = new List<string>(); string Name(int i) => $"squad {Squads[i]}"; bool alike = p.Jobs.All(j => (j.Told, j.Mark) == (p.Jobs[0].Told, p.Jobs[0].Mark)), same = p.Jobs.All(j => j.Pack == p.Jobs[0].Pack);
        s.Add(same ? (p.Jobs.Length > 1 ? "everybody on " : "") + On(p.Jobs[0].Pack) : string.Join(", ", p.Jobs.Select((j, i) => $"{Name(i)} on {On(j.Pack)}")));
        s.Add((alike ? (p.Jobs.Length > 1 && p.Jobs[0].Told != Told.Nothing ? "all: " : "") + Does(p.Jobs[0].Told, p.Jobs[0].Mark) : string.Join(", ", p.Jobs.Select((j, i) => $"{Name(i)} {Does(j.Told, j.Mark)}"))) + (p.Later > 0 && p.Jobs.Any(j => j.Told != Told.Nothing) ? $" after {p.Later:0.#} s" : "") + (p.Briefed ? ", all of it in the briefing" : ""));
        if (p.Swap != SwapAt.Never) s.Add($"{(p.Swap == SwapAt.Time ? $"at {p.When:0.#} s" : p.Swap == SwapAt.Horn ? "at the first horn" : "while a horn is up")} {(p.Who < 0 ? p.Jobs.Length > 1 ? "everybody to " : "" : Name(p.Who) + " to ")}{On(p.To)}"); if (p.Again) s.Add("a new attack click whenever they stand about"); return string.Join("; ", s);
    }
}
