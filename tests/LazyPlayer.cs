using System.Globalization; using System.Numerics; using Macrocraft.Sim;

/// <summary>
/// Somebody who never opens the package editor. They give each squad a package as it was handed out and one plain order, and change one package later on, or none.
/// Fights 5 to 8 ask for a rule of the player's own, so none of this may win them. HumanBot fights with quick hands and tries a few hundred plans; this one has slow hands and tries everything a person might.
/// The fight is always the fixed one. What varies is the person: when they press the keys, where they click, and which squad comes first.
/// </summary>
public sealed class LazyPlayer
{
    public enum Told { Nothing, Attack, Walk, Hold, /* right-click on the man with the flag */ Captain, /* step back first and attack then */ BackFirst }
    /// <summary>What makes them change a package.</summary>
    public enum Cue { Never, Time, Horn, /* the key is held down for as long as a horn is up or a charge is on */ WhileHorn, /* a block of enemies is dead */ Gone, /* later ones come into sight */ Comes }

    /// <summary>What one squad gets.</summary>
    /// <param name="Pack">Its package, by its place in <see cref="Packs"/>, or -1 for none.</param>
    /// <param name="Mark">Where the click goes, by its place in <see cref="Marks"/>, or -1 for whoever is nearest to the squad then.</param>
    /// <param name="Wait">Seconds this squad is held back before the click, or steps back before it attacks.</param>
    public readonly record struct Job(int Pack, Told Told, int Mark = -1, float Wait = 0);
    /// <param name="Again">A new attack click at whoever is nearest each time a squad stands about.</param>
    /// <param name="Briefed">The package keys are pressed while the briefing is open, and the first click starts the clock.</param>
    /// <param name="First">The squad they always begin with, by its place in <see cref="Squads"/>. The others get theirs right after it, in turn. -1: in any order, whenever they get round to it.</param>
    /// <param name="Of">Which block of enemies the cue is about, by its place in <see cref="Marks"/>.</param>
    /// <param name="Who">Whose package is changed later on: a squad by its place in <see cref="Squads"/>, or -1 for all of them.</param>
    public sealed record Plan(Job[] Jobs, bool Again = false, bool Briefed = false, Cue Cue = Cue.Never, float When = 0, int Of = -1, int Who = -1, int To = -1, int First = -1)
    {
        /// <summary>What makes no difference is left out, so that the same plan is not tried twice.</summary>
        public string Key => $"{string.Join(' ', Jobs.Select(j => $"{j.Pack},{(int)j.Told},{j.Mark},{(j.Told == Told.Nothing ? 0 : j.Wait)}"))} {(Again && Jobs.Any(j => j.Told is not (Told.Nothing or Told.Hold)) ? 1 : 0)} {(Briefed ? 1 : 0)} {First} {(Cue == Cue.Never ? "" : $"{(int)Cue} {(Cue == Cue.Time ? When : Of)} {Who} {To}")}";
    }
    /// <summary>A place somebody might click on. A block of enemies is clicked where it stands by then.</summary>
    /// <param name="Each">A place of its own for every squad.</param>
    /// <param name="Late">Who comes from there later on.</param>
    public sealed record Mark(string Name, Vector2 At, int[] Foes, bool Ours = false, Vector2[]? Each = null, UnitKind? Late = null);
    public readonly record struct End(bool Win, float Margin, float Secs);
    public sealed record Found(Plan Plan, int Won, int Of, float Margin) { public float Share => Won / (float)Math.Max(1, Of); }

    public readonly Scenario S; readonly Tuning _t; public readonly List<Package> Packs; public readonly int[] Squads; public readonly List<Mark> Marks = new();
    readonly bool _captains; readonly float _strong0 = .001f, _strong1 = .001f; readonly Vector2[] _homes; readonly int _lastId;
    /// <summary>How many fights it took so far.</summary>
    public long Fights;
    /// <summary>Clicks land up to this far beside the mark. Everything at the start is pressed between the second and the third of these.</summary>
    public const float Beside = 1.5f, Soonest = .3f, Latest = 3;
    /// <summary>From one key or click to the next, where they come right after one another.</summary>
    const float Quick = .3f, Slow = .8f;

    /// <summary>What somebody can have on their keys in this fight who takes what is there: whatever the fights up to it have handed out, and the three that are on the keys in every fight that lets them bring packages.</summary>
    public static List<Package> OnKeys(Scenario s)
    {
        int at = Campaign.All.ToList().FindIndex(x => x.Id == s.Id); var all = s.Given.Concat(at < 0 ? [] : Campaign.All.Take(at).SelectMany(x => x.Given));
        if (s.CanEdit) all = all.Concat(HomeKeys.First.Select(n => Packages.Starter().First(p => p.Name == n))); return all.DistinctBy(p => p.Name).ToList();
    }
    /// <summary>Everything the lists offer by then as well: what no fight hands out, and the packages of enemies already beaten.</summary>
    public static List<Package> OnShelf(Scenario s)
    {
        var all = Campaign.All.ToList(); int at = all.FindIndex(x => x.Id == s.Id); bool Before(Scenario x, int n) { int i = all.FindIndex(y => y.Id == x.Id); return i >= 0 && i < n; }
        var shelf = new Shelf(x => Before(x, at + 1), x => Before(x, at), all.Take(Math.Max(0, at)).Select(x => x.Id).ToHashSet(), new HashSet<string>(), new HashSet<string>(), false);
        return OnKeys(s).Concat(shelf.Game().Concat(shelf.Foes()).Select(x => x.P)).DistinctBy(p => p.Name).ToList();
    }

    public LazyPlayer(Scenario s, IEnumerable<Package>? packs = null, Tuning? t = null)
    {
        S = s; _t = t ?? new(); Packs = (packs ?? OnKeys(s)).ToList(); Squads = s.Squads.Where(q => q.Team == 0 && q.Group > 0 && q.Kind.IsSoldier()).Select(q => q.Group).Distinct().Order().ToArray();
        foreach (var q in s.Squads) if (_t[q.Kind].Damage > 0) { if (q.Team == 0) _strong0 += q.Count * _t[q.Kind].Cost; else _strong1 += q.Count * _t[q.Kind].Cost; }
        _captains = s.Squads.Any(q => q.Team == 1 && q.Captain != Flag.None); var w = s.Build(_t, 1); _homes = Squads.Select(g => Middle(w.StartGroups[g].Select(w.Get).OfType<Unit>())).ToArray(); int id = 1;
        void Add(Mark m) { if (m.Foes.Length > 0 || m.Each != null || m.Late != null || Marks.TrueForAll(x => x.Each != null || Vector2.Distance(x.At, m.At) > 2.5f)) Marks.Add(m); }
        // Where there are several blocks of one kind, a name alone does not say which.
        string Name(Squad q) => $"the {RuleText.TypeNames(q.Kind)}{(s.Squads.Count(x => x.Team == 1 && x.Kind == q.Kind) > 1 ? $" at {q.X:0},{q.Y:0}" : "")}"; var foes = s.Squads.Where(q => q.Team == 1).ToList();
        foreach (var q in s.Squads.Where(q => q.At <= 0)) { var ids = Enumerable.Range(id, q.Count).ToArray(); id += q.Count; if (q.Team == 1) Add(new(Name(q), new(q.X, q.Y), ids)); } _lastId = id - 1;
        // Straight ahead, as far as the enemy stands: the click of somebody who doesn't know yet who waits in the dark.
        if (foes.Count > 0)
        {
            Vector2 them = default; foreach (var q in foes) them += new Vector2(q.X, q.Y) / foes.Count; Vector2 Ahead(Vector2 h) => MathF.Abs(them.X - h.X) >= MathF.Abs(them.Y - h.Y) ? new(them.X, h.Y) : new(h.X, them.Y);
            if (_homes.Any(h => Marks.TrueForAll(m => m.Foes.Length == 0 || Vector2.Distance(m.At, Ahead(h)) > 2.5f))) Add(new("straight ahead", default, [], Each: _homes.Select(Ahead).ToArray()));
        }
        // What the fight is about: a gate, home, a ring, or where walkers are going. Then where later ones come from.
        foreach (var g in s.Gates) Add(new(s.Gates.Length > 1 ? $"the gate at {g.Middle.X:0},{g.Middle.Y:0}" : "the gate", g.Middle + Dir(new Vector2(s.Width, s.Height) / 2 - g.Middle) * 3, [], true));
        if (s.Rally is { } home) Add(new("home", home, [], true)); foreach (var p in s.Spots) Add(new("the ring", p, [], true)); foreach (var (_, way) in s.Routes) Add(new("the end of their road", way[^1], [], true));
        foreach (var q in foes.Where(q => q.At > 0)) Add(new($"where {Name(q)} come from at {q.At:0} s", new(q.X, q.Y), [], Late: q.Kind));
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
        Vector2 Where(int mark, int[] ids, int squad)
        {
            if (mark < 0) return Nearest(ids); var m = Marks[mark]; if (m.Each != null) return m.Each[Math.Max(0, squad)]; if (m.Foes.Length == 0) return m.At; var seen = m.Foes.Select(w.Get).OfType<Unit>().Where(u => w.Sees(0, u)).ToList(); return seen.Count > 0 ? Middle(seen) : m.Foes.Any(i => w.Get(i) != null) ? m.At : Nearest(ids);
        }
        void Tell(int[] ids, Told told, int mark, int squad)
        {
            if ((ids = Alive(ids)).Length == 0) return;
            switch (told)
            {
                case Told.Attack: w.Issue(new(0, OrderKind.Attack, ids, Slip(Where(mark, ids, squad)))); break; case Told.Walk: w.Issue(new(0, OrderKind.Move, ids, Slip(Where(mark, ids, squad)))); break; case Told.Hold: w.Issue(new(0, OrderKind.Hold, ids)); break;
                case Told.Captain: if (w.SeenBy(0).Where(u => u.IsCaptain).MinBy(u => Vector2.Distance(u.Pos, w.Get(ids[0])!.Pos)) is { } man) w.Issue(new(0, OrderKind.AttackUnit, ids, man.Pos, man.Id)); else w.Issue(new(0, OrderKind.Attack, ids, Slip(Nearest(ids)))); break;
                case Told.BackFirst: var mid = Middle(ids.Select(w.Get).OfType<Unit>()); w.Issue(new(0, OrderKind.Move, ids, Slip(mid + Dir(mid - Where(mark, ids, squad)) * 8))); break;
            }
        }
        // One key and one click for everybody, where everybody gets the same. Otherwise squad by squad, in any order, either all the keys first or each squad's key and click together.
        var who = new List<(int[] Ids, Job J, int Squad)>(); var first = p.Jobs[0];
        if (p.Jobs.All(j => j == first) && (all == 1 || first.Told != Told.Attack || first.Mark >= 0 && Marks[first.Mark].Each == null)) who.Add((everyone, first, all == 1 ? 0 : -1)); else foreach (int i in p.First >= 0 ? Enumerable.Range(p.First, all).Select(i => i % all).ToArray() : Enumerable.Range(0, all).OrderBy(_ => r.Next()).ToArray()) who.Add((groups[i], p.Jobs[i], i));
        var keys = new List<Action>(); var clicks = new List<Action>(); var hands = new List<Action>(); bool pairs = r.Next(2) == 0;
        foreach (var (ids, j, squad) in who)
        {
            if (j.Pack >= 0) { Action key = () => Give(ids, j.Pack); keys.Add(key); if (pairs) hands.Add(key); } if (j.Told == Told.Nothing) continue;
            if (j.Told == Told.BackFirst) todo.Add((MathF.Max(2, j.Wait) + (p.Briefed ? 0 : Soonest + .5f) + Between(0, 1.2f), () => Tell(ids, Told.Attack, j.Mark, squad))); else if (j.Wait > 0) { todo.Add((j.Wait + Between(0, 1.2f), () => Tell(ids, j.Told, j.Mark, squad))); continue; }
            Action click = () => Tell(ids, j.Told, j.Mark, squad); clicks.Add(click); if (pairs) hands.Add(click);
        }
        if (p.Briefed) { foreach (var a in keys) todo.Add((0, a)); hands = clicks; } else if (!pairs) hands = [.. keys, .. clicks];
        var times = hands.Select((_, i) => p.Briefed && i == 0 ? 0 : p.First < 0 ? Between(Soonest, Latest) : Between(Quick, Slow)).ToArray(); if (p.First < 0) Array.Sort(times); else for (int i = 1; i < times.Length; i++) times[i] += times[i - 1];
        for (int i = 0; i < hands.Count; i++) todo.Add((times[i], hands[i]));
        int[] swaps = p.Who < 0 ? everyone : groups[p.Who]; if (p.Cue == Cue.Time) todo.Add((MathF.Max(.3f, p.When + Between(-.5f, .5f)), () => Give(swaps, p.To)));
        bool up = false, held = false, told = false; float hears = 0; var idle = new int[all];
        while (w.Winner < 0)
        {
            for (int i = 0; i < todo.Count; i++) if (todo[i].At <= w.Time) { var act = todo[i].Do; todo.RemoveAt(i--); act(); }
            if (p.Cue is Cue.Horn or Cue.WhileHorn)
            {
                bool now = false; foreach (var h in w.Horns) now |= h.Team == 1 && h.Raised; if (p.Cue == Cue.WhileHorn && !now) foreach (var u in w.Units) if (u.Team == 1 && u.Charge > 0) { now = true; break; }
                if (now != up) { up = now; hears = w.Time + Between(.3f, .7f); }
                if (up != held && w.Time >= hears && !(p.Cue == Cue.Horn && !up)) { held = up; if (held) Give(swaps, p.To); else if (p.Who >= 0) Give(swaps, p.Jobs[p.Who].Pack); else for (int i = 0; i < all; i++) Give(groups[i], p.Jobs[i].Pack); }
            }
            else if (p.Cue is Cue.Gone or Cue.Comes && !told)
            {
                var m = Marks[p.Of]; bool now = false; if (p.Cue == Cue.Gone) { int left = 0; foreach (int id in m.Foes) if (w.Get(id) != null) left++; now = left * 6 <= m.Foes.Length; } else foreach (var u in w.SeenBy(0)) if (u.Kind == m.Late && u.Id > _lastId) { now = true; break; }
                if (now) { told = true; todo.Add((w.Time + Between(.3f, 1.2f), () => Give(swaps, p.To))); }
            }
            if (p.Again && w.Tick % 6 == 0 && w.Time > Latest) for (int i = 0; i < all; i++)
            {
                if (p.Jobs[i] is { Told: Told.Hold or Told.Nothing } || w.Time < p.Jobs[i].Wait + 1.5f) continue; int n = 0, still = 0; foreach (int id in groups[i]) if (w.Get(id) is { } u) { n++; if (u.Order.Kind == OrderKind.Idle) still++; } if (n == 0 || still * 2 < n) { idle[i] = 0; continue; }
                if (idle[i] == 0) idle[i] = w.Tick + (int)(Between(.5f, 1.5f) * World.Rate); else if (w.Tick >= idle[i]) { idle[i] = 0; Tell(groups[i], Told.Attack, -1, i); }
            }
            w.Step(); watch?.Invoke(w);
        }
        return Ended(w);
    }

    /// <summary>How it ended, and how close it was: up to a half for a loss, and from there to one for a win that cost nobody.</summary>
    End Ended(World w)
    {
        float a = 0, b = w.AwayStrength[1]; foreach (var u in w.Units) if (u.Fights) { if (u.Team == 0) a += u.S.Cost * u.HpShare; else b += u.S.Cost * u.HpShare; } if (w.Winner == 0) return new(true, .5f + .5f * Math.Clamp(a / _strong0, 0, 1), w.Time);
        // Where the clock is the enemy, having held for longer is closer. Where nobody meant there to be a clock, running out of time means that nothing happened.
        float beaten = Math.Clamp(1 - b / _strong1, 0, 1), near = S.SurviveFor > 0 ? (beaten + Math.Clamp(w.Time / S.SurviveFor, 0, 1)) / 2 : w.Time >= w.TimeLimit && w.TimeLimit >= 200 ? beaten / 2 : beaten; return new(false, .5f * near, w.Time);
    }

    // ---------------------------------------------------------------- trying everything

    static R[] Map<T, R>(IReadOnlyList<T> items, Func<T, R> f)
    {
        var got = new R[items.Count]; int next = -1, threads = Math.Max(1, Environment.ProcessorCount); Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, _ => { int i; while ((i = Interlocked.Increment(ref next)) < got.Length) got[i] = f(items[i]); }); return got;
    }
    sealed class Tally { public Plan P = null!; public int Won, Of; public float Margin, Longest; public float Sum => Won + Margin * .5f; }
    readonly Dictionary<string, Tally> _seen = new(); float _usual;
    /// <summary>A plan that was lucky once is not yet better than one that is good all the time, so the usual counts as another try and a half.</summary>
    float Worth(Tally y) => (y.Sum + _usual * 1.5f) / (y.Of + 1.5f);

    /// <summary>The same people for every plan, so that one plan does not look better than another only because its player was quicker.</summary>
    void Try(IEnumerable<Plan> plans, int tries)
    {
        var all = new List<Tally>(); var twice = new HashSet<string>(); foreach (var p in plans) if (twice.Add(p.Key)) { if (!_seen.TryGetValue(p.Key, out var y)) _seen[p.Key] = y = new() { P = p }; all.Add(y); }
        var jobs = all.SelectMany(y => Enumerable.Range(y.Of + 1, tries).Select(n => (y, n))).ToList(); var got = Map(jobs, j => Play(j.y.P, j.n));
        for (int i = 0; i < got.Length; i++) { var y = jobs[i].y; y.Of++; y.Margin += got[i].Margin; y.Longest = MathF.Max(y.Longest, got[i].Secs); if (got[i].Win) y.Won++; } if (_seen.Count > 0) _usual = _seen.Values.Average(y => y.Sum / y.Of);
    }
    List<Tally> Best(int n, int least = 1) => _seen.Values.Where(y => y.Of >= least).OrderByDescending(Worth).ThenBy(y => y.P.Key, StringComparer.Ordinal).Take(n).ToList();
    /// <summary>More and more tries for fewer and fewer plans.</summary>
    void Sift(int keep, params int[] tries) { foreach (int n in tries) { Try(Best(keep).Select(y => y.P), n); keep = Math.Max(5, keep / 2); } }

    /// <summary>What a squad can be told, without a place that nobody would click on.</summary>
    IEnumerable<(Told Told, int Mark)> Orders()
    {
        yield return (Told.Nothing, -1); yield return (Told.Hold, -1); yield return (Told.Attack, -1); yield return (Told.BackFirst, -1); if (_captains) yield return (Told.Captain, -1);
        for (int m = 0; m < Marks.Count; m++) { yield return (Told.Attack, m); if (Marks[m].Ours) yield return (Told.Walk, m); }
    }
    static readonly float[] Waits = [2, 4, 6, 8, 11];

    /// <summary>Tries wide with few tries each, goes on with what does best, and gives the best twenty new tries that nobody has practised on.</summary>
    /// <param name="fresh">New tries for each of the best twenty. The best three of those get three times as many again.</param>
    /// <param name="with">A package that somebody has to carry, by its place in <see cref="Packs"/>, for an edited one. -1 if it doesn't matter.</param>
    /// <param name="on">The squad that has to carry it, by its place in <see cref="Squads"/>, or -1 for any.</param>
    /// <param name="swaps">Whether a package may be changed later on.</param>
    /// <param name="wide">How many fights to spend: 1 is the usual, about eight thousand, and .1 is about eight hundred, for a test.</param>
    /// <param name="enough">Stop looking once a plan wins this share of two dozen tries. Above 1: look on for the very best.</param>
    public List<Found> Search(int fresh = 40, int with = -1, int on = -1, bool swaps = true, float wide = 1, float enough = .6f)
    {
        var dice = new Random(4711); int n = Squads.Length; int Many(int x) => Math.Max(5, (int)(x * wide)); _seen.Clear(); _usual = 0; var orders = Orders().ToList(); T Any<T>(IReadOnlyList<T> l) => l[dice.Next(l.Count)];
        // Nobody changes to the package that is there already.
        bool May(Plan p) => (p.Cue == Cue.Never || p.Jobs.Where((_, i) => p.Who < 0 || p.Who == i).Any(j => j.Pack != p.To)) && (with < 0 || (on >= 0 ? p.Jobs[on].Pack == with : p.Jobs.Any(j => j.Pack == with))); int[] PacksFor(int squad) => on == squad ? [with] : Enumerable.Range(-1, Packs.Count + 1).ToArray();
        // An edited package that anybody may carry is dealt out to every second squad.
        var jobs = Enumerable.Range(0, n).Select(i => PacksFor(i).Concat(with >= 0 && on < 0 && n > 1 ? Enumerable.Repeat(with, Packs.Count) : []).SelectMany(k => orders.Select(o => new Job(k, o.Told, o.Mark))).ToArray()).ToArray();

        // Everybody alike, then every way of handing the packages round with the three plainest orders: in any order, or with the keys in the briefing and one squad right after the other.
        int ahead = Marks.FindIndex(m => m.Each != null), main = Marks.FindIndex(m => m.Ours), foe = Marks.FindIndex(m => m.Foes.Length > 0);
        var alike = PacksFor(Math.Max(0, on)).SelectMany(k => orders.Select(o => new Plan(Enumerable.Repeat(new Job(k, o.Told, o.Mark), n).ToArray())));
        var plain = new[] { new Job(0, Told.Attack), ahead >= 0 ? new Job(0, Told.Attack, ahead) : new(0, Told.Nothing), S.HasObjective && main >= 0 ? new Job(0, Told.Attack, main) : foe >= 0 ? new(0, Told.Attack, foe) : new(0, Told.Hold) };
        IEnumerable<int[]> Shares(int m) { if (m == 0) { yield return []; yield break; } foreach (var rest in Shares(m - 1)) foreach (int k in PacksFor(m - 1)) yield return [.. rest, k]; }
        var round = n == 1 ? [] : Shares(n).SelectMany(s => plain.SelectMany(o => Enumerable.Range(-1, n + 1).Select(f => new Plan(s.Select(k => o with { Pack = k }).ToArray(), Briefed: f >= 0, First: f)))).Where(May).OrderBy(_ => dice.Next()).Take(Many(700)).ToList();
        Try(alike.Where(May).OrderBy(_ => dice.Next()).Take(Many(300)).Concat(round), 1);

        // Then every squad with every package and order, whatever the others happen to do at the time. What is good for a squad shows in the average, so even three squads do not need every mixture.
        int most = jobs.Max(l => l.Length), rounds = Math.Max(1, (int)MathF.Round(Many(900) / (float)most)); var mixed = new List<Plan>();
        for (int k = 0; k < rounds; k++) { var deals = jobs.Select(l => l.OrderBy(_ => dice.Next()).ToArray()).ToArray(); for (int i = 0; i < most && (rounds > 1 || i < Many(900)); i++) mixed.Add(new(deals.Select(d => d[i % d.Length]).ToArray(), dice.Next(2) == 0, dice.Next(3) == 0, First: dice.Next(2) == 0 ? -1 : dice.Next(n))); }
        Try(mixed.Where(May), 1);
        if (n > 1)
        {
            var sum = jobs.Select(_ => new Dictionary<Job, (float Sum, int Of)>()).ToArray(); foreach (var y in _seen.Values) for (int i = 0; i < n; i++) { var (s, of) = sum[i].GetValueOrDefault(y.P.Jobs[i]); sum[i][y.P.Jobs[i]] = (s + y.Sum, of + y.Of); }
            var good = sum.Select(d => d.OrderByDescending(x => (x.Value.Sum + _usual * 2) / (x.Value.Of + 2)).ThenBy(x => x.Key.ToString(), StringComparer.Ordinal).Take(n == 2 ? 8 : 6).Select(x => x.Key).ToArray()).ToArray();
            IEnumerable<Job[]> Mix(int m) { if (m == 0) { yield return []; yield break; } foreach (var rest in Mix(m - 1)) foreach (var j in good[m - 1]) yield return [.. rest, j]; }
            Try(Mix(n).Select((j, i) => new Plan(j, i % 2 == 0)).Where(May).OrderBy(_ => dice.Next()).Take(Many(130)), 2);
        }
        int growth = wide < .3f ? 1 : 3; Sift(Many(150), 1, 2, 3); Grow(growth);
        if (swaps && !Sure())
        {
            // Changing a package can save a plan that is lost without it, so the swap is tried on many: the best ones, and the best one of every way of handing the packages round.
            var bases = Best(6).Concat(_seen.Values.Where(y => y.Of > 1).OrderByDescending(Worth).DistinctBy(y => string.Join(',', y.P.Jobs.Select(j => j.Pack))).Take(12)).Distinct().ToList(); var later = new List<Plan>();
            foreach (var y in bases) foreach (int who in n == 1 ? [-1] : Enumerable.Range(-1, n + 1)) for (int to = -1; to < Packs.Count; to++) foreach (var (cue, when, of) in Cues(y.Longest, 3)) later.Add(y.P with { Cue = cue, When = when, Of = of, Who = who, To = to });
            Try(later.Where(May).OrderBy(_ => dice.Next()).Take(Many(1300)), 1); Sift(Many(160), 1, 2, 3); Grow(growth);
        }
        Sift(Many(60), 4, 6); int finals = Math.Min(20, Many(60)); var top = Best(finals, 6).Select(y => y.P).ToList(); if (top.Count == 0) top = Best(finals).Select(y => y.P).ToList();
        var again = Fresh(top, fresh, 100000); var last = Fresh(again.Take(3).Select(f => f.Plan).ToList(), fresh * 3, 200000); return last.Concat(again.Skip(3)).ToList();

        // Once somebody wins that often, the answer is known.
        bool Sure()
        {
            if (enough > 1) return false; bool Good(Tally y) => y.Won >= y.Of * enough; var top = Best(6).Where(Good).ToList(); Try(top.Where(y => y.Of < 10).Select(y => y.P), 8); Try(top.Where(y => y.Of < 24 && Good(y)).Select(y => y.P), 14); return Best(12).Exists(y => y.Of >= 22 && Good(y));
        }
        void Grow(int times) { for (int i = 0; i < times && !Sure(); i++) { var parents = Best(Math.Min(14, Many(60))); Try(parents.SelectMany(y => Enumerable.Range(0, Many(14)).Select(_ => Change(y))).Where(May), 2); Sift(Many(40), 2, 3); } }
        IEnumerable<(Cue Cue, float When, int Of)> Cues(float secs, float step)
        {
            for (float at = 2.5f; at < secs - 1; at += step) yield return (Cue.Time, at, -1); if (_captains) { yield return (Cue.Horn, 0, -1); yield return (Cue.WhileHorn, 0, -1); }
            for (int m = 0; m < Marks.Count; m++) if (Marks[m].Foes.Length > 1) yield return (Cue.Gone, 0, m); else if (Marks[m].Late != null) yield return (Cue.Comes, 0, m);
        }
        // One thing changed: what somebody tries next who has just lost with it.
        Plan Change(Tally y)
        {
            var p = y.P; var js = p.Jobs.ToArray(); int one = dice.Next(n); bool everybody = n > 1 && dice.Next(3) == 0; Plan All(Func<Job, Job> f) { for (int i = 0; i < n; i++) if (everybody || i == one) js[i] = f(js[i]); return p with { Jobs = js }; }
            switch (dice.Next(swaps ? 11 : 7))
            {
                case 0: { var o = Any(orders); return All(j => j with { Told = o.Told, Mark = o.Mark }); }
                case 1: { int k = Any(jobs[everybody ? Math.Max(on, 0) : one]).Pack; return All(j => j with { Pack = k }); }
                case 2: { float wait = dice.Next(3) == 0 ? 0 : Any(Waits); return All(j => j with { Wait = wait }); }
                case 3: return p with { Again = !p.Again }; case 4: return dice.Next(2) == 0 ? p with { Briefed = !p.Briefed } : p with { First = dice.Next(-1, n) };
                // What this squad did in another good plan.
                case 5: js[one] = Any(Best(14)).P.Jobs[one]; return p with { Jobs = js };
                case 6: js[one] = Any(jobs[one]); return p with { Jobs = js };
                case 7: if (p.Cue == Cue.Time) return p with { When = MathF.Max(1, p.When + (dice.Next(2) * 2 - 1) * (1 + dice.Next(4)) * .5f) }; goto default;
                case 8: if (p.Cue != Cue.Never) return p with { To = dice.Next(-1, Packs.Count) }; goto default;
                case 9: if (p.Cue != Cue.Never && n > 1) return p with { Who = dice.Next(-1, n) }; goto default;
                default: { var all = Cues(y.Longest, 1).ToList(); var c = all.Count > 0 ? Any(all) : (Cue: Cue.Time, When: 2f, Of: -1); return p with { Cue = c.Cue, When = c.When, Of = c.Of, Who = p.Cue != Cue.Never ? p.Who : n == 1 ? -1 : dice.Next(-1, n), To = p.Cue != Cue.Never ? p.To : dice.Next(-1, Packs.Count) }; }
            }
        }
    }
    /// <summary>How plans do with people nobody has seen before, the best first.</summary>
    public List<Found> Fresh(IReadOnlyList<Plan> plans, int tries, int seed) => InTurn(plans, tries, seed).OrderByDescending(f => f.Share + f.Margin * .01f).ToList();
    /// <summary>The same, in the order they were given.</summary>
    public List<Found> InTurn(IReadOnlyList<Plan> plans, int tries, int seed)
    {
        var jobs = plans.SelectMany(p => Enumerable.Range(seed, tries).Select(n => (p, n))).ToList(); var got = Map(jobs, j => Play(j.p, j.n)); return plans.Select((p, i) => { var mine = got.Skip(i * tries).Take(tries).ToList(); return new Found(p, mine.Count(e => e.Win), tries, mine.Average(e => e.Margin)); }).ToList();
    }

    /// <summary>The plainest orders there are, the same single one for every squad. The packages come from <paramref name="packs"/>, squad by squad.</summary>
    public List<Plan> Plainest(params int[] packs) => PlainOrders().Select(o => new Plan(packs.Select(k => o with { Pack = k }).ToArray())).ToList();
    /// <summary>The same key and the same order for everybody: every package, and none, with no order at all, an attack click at whoever is nearest, one straight ahead, and one at what the fight is about.</summary>
    public List<Plan> Alike()
    {
        var orders = new List<Job> { new(-1, Told.Nothing), new(-1, Told.Attack) }; int ahead = Marks.FindIndex(m => m.Each != null), main = Marks.FindIndex(m => m.Ours); if (ahead >= 0) orders.Add(new(-1, Told.Attack, ahead)); if (S.HasObjective && main >= 0) orders.Add(new(-1, Told.Attack, main));
        return Enumerable.Range(-1, Packs.Count + 1).SelectMany(k => orders.Select(o => new Plan(Enumerable.Repeat(o with { Pack = k }, Squads.Length).ToArray()))).ToList();
    }
    /// <summary>Which package every squad has in a worked answer, by its place in <see cref="Packs"/>. They go by their rules, because a changed package often keeps its name.</summary>
    public int[] AsIn(Solutions.Step[] steps) => Squads.Select(g => steps.FirstOrDefault(x => (x.Group == g || x.Group == 0) && x.Package != null)?.Package is { } p ? Packs.FindIndex(q => Same(p, q)) : -1).ToArray();
    /// <summary>The packages of a worked answer that nobody hands out: what the player writes themselves.</summary>
    public static List<Package> Edited(IEnumerable<Solutions.Step> steps, List<Package> keys)
    {
        var l = new List<Package>(); foreach (var p in steps.Select(x => x.Package).OfType<Package>()) if (!keys.Concat(l).Any(q => Same(p, q))) l.Add(p); return l;
    }
    /// <summary>Whether two packages have the same rules, whatever they are called.</summary>
    public static bool Same(Package a, Package b) { static string Rules(Package p) { var c = p.Clone(); c.Name = c.Note = ""; return c.ToJson(); } return Rules(a) == Rules(b); }
    public List<Job> PlainOrders()
    {
        var l = new List<Job> { new(-1, Told.Nothing), new(-1, Told.Hold), new(-1, Told.Attack) }; for (int m = 0; m < Marks.Count; m++) if (Squads.Length == 1 || !Marks[m].Name.StartsWith("where squad")) l.Add(new(-1, Told.Attack, m)); return l;
    }

    // ---------------------------------------------------------------- in words

    /// <summary>A plan as one line of text for LazyBook.cs. Packages go by their names, because more and more of them are on the keys.</summary>
    public string Write(Plan p)
    {
        string Name(int pack) => pack < 0 ? "-" : Packs[pack].Name; static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        return string.Join(" & ", p.Jobs.Select(j => $"{Name(j.Pack)}|{j.Told}|{j.Mark}|{N(j.Wait)}")) + (p.Again ? "; again" : "") + (p.Briefed ? "; briefed" : "") + (p.First < 0 ? "" : $"; first {p.First}") + (p.Cue == Cue.Never ? "" : $"; {p.Cue}|{N(p.When)}|{p.Of}|{p.Who}|{Name(p.To)}");
    }
    /// <returns>Nothing if the fight has changed so much since then that the plan makes no sense in it any more.</returns>
    public Plan? Read(string text)
    {
        var parts = text.Split("; "); int Pack(string name) => name == "-" ? -1 : Packs.FindIndex(p => p.Name == name) is >= 0 and var i ? i : -2; static float F(string v) => float.Parse(v, CultureInfo.InvariantCulture);
        var jobs = parts[0].Split(" & ").Select(j => j.Split('|')).Select(j => new Job(Pack(j[0]), Enum.Parse<Told>(j[1]), int.Parse(j[2]), F(j[3]))).ToArray(); var p = new Plan(jobs, parts.Contains("again"), parts.Contains("briefed"));
        if (parts.FirstOrDefault(x => x.StartsWith("first ")) is { } f) p = p with { First = int.Parse(f[6..]) }; if (parts.FirstOrDefault(x => x.Contains('|') && x != parts[0]) is { } cue) { var c = cue.Split('|'); p = p with { Cue = Enum.Parse<Cue>(c[0]), When = F(c[1]), Of = int.Parse(c[2]), Who = int.Parse(c[3]), To = Pack(c[4]) }; }
        return jobs.Length != Squads.Length || jobs.Any(j => j.Pack < -1 || j.Mark >= Marks.Count) || p.To < -1 || p.Who >= jobs.Length || p.First >= jobs.Length || p.Of >= Marks.Count || p.Cue is Cue.Gone or Cue.Comes && p.Of < 0 ? null : p;
    }


    string On(int pack) => pack < 0 ? "no package" : Packs[pack].Name; string At(int mark) => mark < 0 ? "at whoever is nearest" : Marks[mark].Each != null ? Marks[mark].Name : $"at {Marks[mark].Name}";
    public string Does(Job j) => (j.Told switch { Told.Nothing => "no order", Told.Attack => $"attack click {At(j.Mark)}", Told.Walk => $"right-click {At(j.Mark)}", Told.Hold => "Hold (H)", Told.Captain => "right-click on their captain", _ => $"step back, then attack {At(j.Mark)}" }) + (j.Told != Told.Nothing && j.Wait > 0 ? $" {(j.Told == Told.BackFirst ? "after" : "only after")} {j.Wait:0.#} s" : "");
    public string Words(Plan p)
    {
        var s = new List<string>(); string Name(int i) => $"squad {Squads[i]}"; bool one = p.Jobs.Length == 1, alike = p.Jobs.All(j => (j with { Pack = 0 }) == (p.Jobs[0] with { Pack = 0 })), same = p.Jobs.All(j => j.Pack == p.Jobs[0].Pack);
        s.Add(same ? (one ? "" : "everybody on ") + On(p.Jobs[0].Pack) : string.Join(", ", p.Jobs.Select((j, i) => $"{Name(i)} on {On(j.Pack)}")));
        s.Add((alike ? (one || p.Jobs[0].Told == Told.Nothing ? "" : "all: ") + Does(p.Jobs[0]) : string.Join(", ", p.Jobs.Select((j, i) => $"{Name(i)} {Does(j)}"))) + (p.Briefed ? ", keys pressed in the briefing" : "") + (p.First < 0 ? "" : one ? ", quickly" : $", {Name(p.First)} first and the {(p.Jobs.Length == 2 ? "other" : "others")} right after it"));
        if (p.Cue != Cue.Never) s.Add($"{p.Cue switch { Cue.Time => $"at {p.When:0.#} s", Cue.Horn => "at the first horn", Cue.WhileHorn => "while a horn is up", Cue.Gone => $"once {Marks[p.Of].Name} are dead", _ => $"once the later {RuleText.TypeNames(Marks[p.Of].Late)} are seen" }} {(p.Who < 0 ? one ? "" : "everybody to " : Name(p.Who) + " to ")}{On(p.To)}"); if (p.Again) s.Add("a new attack click whenever they stand about"); return string.Join("; ", s);
    }
}
