using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>What the player had on screen during a fight: the ground under the four corners of the picture, three times a second. A replay counts too, at the moment it shows.</summary>
public sealed class Looks
{
    /// <summary>Steps from one note to the next, and how far the camera has to jump in between to be noted all the same.</summary>
    public const int Every = 10; const float Elsewhere = 3;
    readonly Dictionary<int, List<Vector2[]>> _at = new(); int _slot = -1; Vector2 _mid;
    /// <summary>Whether there is anything new to note. It is asked on every picture, so that the corners are only worked out when they are needed.</summary>
    /// <param name="mid">Where the camera is.</param>
    public bool Due(int tick, Vector2 mid) => tick / Every != _slot || Vector2.Distance(mid, _mid) > Elsewhere;
    /// <param name="corners">The ground under the corners of the picture, in order round its edge.</param>
    public void See(int tick, Vector2 mid, params Vector2[] corners) { (_slot, _mid) = (tick / Every, mid); if (!_at.TryGetValue(_slot, out var all)) _at[_slot] = all = new(); all.Add(corners); }
    /// <summary>Somebody took over at this moment, so what was seen of the time after it belongs to a fight that is not going to happen.</summary>
    public void Forget(int from) { foreach (int k in _at.Keys.Where(k => k > from / Every).ToList()) _at.Remove(k); _slot = -1; }
    /// <summary>Whether a place on the ground was on screen at a moment.</summary>
    public bool Shows(int tick, Vector2 p) { if (_at.TryGetValue(tick / Every, out var all)) foreach (var c in all) if (Inside(c, p)) return true; return false; }
    static bool Inside(Vector2[] c, Vector2 p) { int side = 0; for (int i = 0; i < c.Length; i++) { var a = c[i]; var e = c[(i + 1) % c.Length] - a; int s = MathF.Sign(e.X * (p.Y - a.Y) - e.Y * (p.X - a.X)); if (s == 0) continue; if (side == 0) side = s; else if (s != side) return false; } return side != 0; }
    public Looks Copy() { var l = new Looks(); foreach (var (k, all) in _at) l._at[k] = all.ToList(); return l; }
}

/// <summary>How it is known that a rule did the work.</summary>
public enum Credit
{
    /// <summary>It is not known, so no rule is named.</summary>
    None,
    /// <summary>Without it, some would have got through the gate.</summary>
    Gate,
    /// <summary>Without it, the squad would have come out of it clearly worse.</summary>
    Alive,
    /// <summary>Without it, the squad would have done clearly less harm.</summary>
    Harm,
    /// <summary>Most of the harm was done by shots that it started.</summary>
    Shots,
}

/// <summary>Eight seconds of a fight that was won, about the squad the player saw least, and the sentence that goes with them.</summary>
public sealed class Away
{
    /// <summary>The number of the squad, and everybody who was ever in it.</summary>
    public int Squad; public IReadOnlySet<int> Members = new HashSet<int>();
    /// <summary>The first and the last frame of it.</summary>
    public int From, To;
    /// <summary>The share of these seconds, and of the whole fight, in which the squad was on screen.</summary>
    public float Seen, SeenInAll;
    /// <summary>Somebody of the squad who is there from beginning to end, for the camera to follow.</summary>
    public int Eye;
    /// <summary>The rule that did the work, the aim that went with it, and whose they are. The player's own package, for comparing and never for reading: they may be changing it by now.</summary>
    public Package? Package; public Rule? Rule, Aim; public Credit Credit;
    /// <summary>What the squad did in these seconds, and how many got through a gate anywhere.</summary>
    public int Killed, Lost, Through;
    /// <summary>"You weren't looking." Empty when they were.</summary>
    public string Lead = "";
    /// <summary>"Squad 2, 0:12: it had strayed too far, so it turned back. Nobody got through."</summary>
    public string Line = "";
    /// <summary>What would have happened without the rule, or empty when that is not certain or nothing to speak of.</summary>
    public string Without = "";
    public string Text => string.Join(" ", new[] { Lead, Line, Without }.Where(x => x != ""));
}

/// <summary>
/// Finds the moment to be proud of after a win: what the squad the player saw least did while they looked elsewhere, and the rule that did it.
/// A rule is only named when it was the one in use most, and when playing the same seconds again without it goes clearly worse, or most of the harm came from its shots.
/// </summary>
public sealed class WhileAway
{
    /// <summary>How long the picture is, in steps.</summary>
    public const int Long = 8 * World.Rate;
    /// <summary>On screen for no more of it than this, and the player was not looking. On screen for more than the second, and there is nothing to say about it.</summary>
    public const float NotLooking = .1f, Partly = .5f;
    /// <summary>A squad is on screen when more than this share of it is.</summary>
    public const float InView = .25f;
    /// <summary>The rule has to be what the squad did for at least this share of the time.</summary>
    const float InUse = .25f;
    /// <summary>The seconds are played again without the rule from three moments a little apart, so that luck does not decide.</summary>
    static readonly int[] Starts = [0, -12, 12];
    /// <summary>Trouble at a gate shows a little later than the mistake.</summary>
    const int GateLate = 5 * World.Rate;

    readonly Scenario _s; readonly Tuning _t; readonly List<(int Tick, Command Cmd)> _log = new(); readonly List<Frame> _f; readonly int _end; readonly List<(int G, IReadOnlySet<int> Ids, int From, int To)> _squads = new(); readonly Looks _looks; readonly Dictionary<Package, Package> _own = new(ReferenceEqualityComparer.Instance); CancellationToken _stop;
    /// <summary>Whether the fight came out the same when it was played again. If not, no rule is named. And how many times seconds of it were played again.</summary>
    public bool Matched; public int Runs;

    /// <summary>Everything it needs is copied here, so that it can work on another thread while the game goes on.</summary>
    /// <param name="end">The frame the fight ended on.</param>
    /// <param name="squads">The player's squads, and how they changed. A number means whoever had it at that moment.</param>
    public WhileAway(Scenario s, Tuning t, IReadOnlyList<(int Tick, Command Cmd)> log, Recording rec, int end, IReadOnlyList<SquadsAt> squads, Looks looks)
    {
        _s = s; _t = t.Clone(); _end = Math.Clamp(end, 0, rec.Frames.Count - 1); _f = rec.Frames.GetRange(0, _end + 1); _looks = looks.Copy();
        for (int i = 0; i < squads.Count; i++) foreach (var (g, ids) in squads[i].Squads.OrderBy(q => q.Key))
        {
            int from = squads[i].Tick, to = i + 1 < squads.Count ? squads[i + 1].Tick : _end, same = _squads.FindIndex(q => q.G == g && q.To == from && q.Ids.SetEquals(ids)); if (from > _end) continue;
            if (same >= 0) _squads[same] = _squads[same] with { To = Math.Min(to, _end) }; else _squads.Add((g, ids, from, Math.Min(to, _end)));
        }
        // The player can change a package while this runs, so it works with copies of what they were.
        Package Own(Package p) => _own.TryGetValue(p, out var c) ? c : _own[p] = p.Clone();
        foreach (var (tick, c) in log) if (tick <= _end) _log.Add((tick, c.Package == null ? c : c with { Package = Own(c.Package) }));
    }
    public Task<Away?> Start(CancellationToken stop = default) => Task.Run(() => { Away? a = null; SideWork.For(1, _ => a = Find(stop), stop); return a; }, stop);

    // ---------------------------------------------------------------- what happened, and who was looking

    /// <summary>One squad's fight, added up from the beginning, so that any stretch of it is one subtraction.</summary>
    sealed class Track
    {
        public int G, From, To; public IReadOnlySet<int> Ids = new HashSet<int>(); public float[] Dealt = [], Taken = [], Health = []; public int[] Killed = [], Lost = []; public bool[] Seen = []; public int[] There = []; public float Share;
        public float Busy(int a, int b) => Dealt[b] - Dealt[a] + Taken[b] - Taken[a];
        public float SeenFrom(int a, int b) { int n = 0, k = 0; for (int i = a / Looks.Every; i * Looks.Every < b; i++) if (There[i] > 0) { n++; if (Seen[i]) k++; } return n == 0 ? 1 : k / (float)n; }
    }
    int[] _through = [];

    List<Track> Follow()
    {
        int n = _f.Count, slots = _end / Looks.Every + 1; var all = _squads.Select(q => new Track { G = q.G, From = q.From, To = q.To, Ids = q.Ids, Dealt = new float[n + 1], Taken = new float[n + 1], Health = new float[n], Killed = new int[n + 1], Lost = new int[n + 1], Seen = new bool[slots], There = new int[slots] }).ToList();
        _through = new int[n + 1]; var hitBy = new Dictionary<int, int>();
        for (int i = 0; i < n; i++)
        {
            var f = _f[i]; _through[i + 1] = _through[i]; foreach (var q in all) { q.Dealt[i + 1] = q.Dealt[i]; q.Taken[i + 1] = q.Taken[i]; q.Killed[i + 1] = q.Killed[i]; q.Lost[i + 1] = q.Lost[i]; }
            foreach (var e in f.Events) switch (e.Kind)
            {
                case EvKind.Hit: hitBy[e.Unit] = e.Other; foreach (var q in all) { if (q.Ids.Contains(e.Unit)) q.Taken[i + 1] += e.Value; else if (q.Ids.Contains(e.Other)) q.Dealt[i + 1] += e.Value; } break;
                case EvKind.Death: foreach (var q in all) if (q.Ids.Contains(e.Unit)) q.Lost[i + 1]++; else if (e.Other == 1 && hitBy.TryGetValue(e.Unit, out int by) && q.Ids.Contains(by)) q.Killed[i + 1]++; break;
                case EvKind.Through: _through[i + 1]++; break;
            }
            bool look = i % Looks.Every == 0; foreach (var q in all)
            {
                int there = 0, seen = 0; foreach (var u in f.Units) if (q.Ids.Contains(u.Id) && u.Kind.IsSoldier()) { q.Health[i] += u.Hp; there++; if (look && _looks.Shows(i, u.Pos)) seen++; }
                if (look) { q.There[i / Looks.Every] = there; q.Seen[i / Looks.Every] = there > 0 && seen > there * InView; }
            }
        }
        foreach (var q in all) q.Share = q.SeenFrom(q.From, q.To + 1); return all;
    }

    // ---------------------------------------------------------------- the choice

    sealed class Pick
    {
        public Track Q = null!; public int From, To, Killed, Lost; public float Worth; public Package? Pack; public Rule? Rule, Aim; public float Use; public Credit Credit; public string Without = "";
        public bool Good => Killed > 0 && Killed >= Lost;
        /// <summary>Something to be proud of: it brought somebody down and lost no more than that, or its rule is known to have saved something.</summary>
        public bool Tells => Good || Credit is Credit.Gate or Credit.Alive or Credit.Harm;
    }

    /// <summary>
    /// The same fight and the same looks always give the same answer. Nothing after a loss, with fewer than two squads, or when nobody but a squad they watched ever fought.
    /// Squads that were hardly on screen at all count as watched equally little, so the best moment of any of them is told. When there is nothing in it to be proud of, the next one that was not watched much is asked.
    /// </summary>
    public Away? Find(CancellationToken stop = default)
    {
        _stop = stop; if (_f[^1].Winner != 0 || _s.FullBase) return null;
        var all = Follow().Where(q => q.There.Any(n => n > 0)).ToList(); if (all.Select(q => q.G).Distinct().Count() < 2) return null;
        var fought = all.Where(q => q.Dealt[^1] > 0).OrderBy(q => q.Share).ThenByDescending(q => q.Busy(0, _f.Count)).ToList(); if (fought.Count == 0 || fought.Count == 1 && fought[0].Share > Partly) return null;
        int tries = 0; foreach (bool well in new[] { true, false })
        {
            var able = fought.Select(q => (Q: q, Picks: Picks(q, well))).Where(x => x.Picks.Count > 0).ToList(); while (able.Count > 0 && tries++ < 3)
            {
                float least = MathF.Max(NotLooking, able[0].Q.Share); var some = able.Where(x => x.Q.Share <= least).SelectMany(x => x.Picks).OrderByDescending(p => p.Worth).ToList(); var picks = Few(some, 6);
                foreach (var p in picks) Used(p); if (Test(picks) is { } best) return Tell(best); able.RemoveAll(x => x.Q.Share <= least || x.Q.Share > Partly);
            }
        }
        return null;
    }

    /// <summary>The busiest stretches of a squad's fight, best first. One that was not seen counts for more, and one that cost most of the squad for less.</summary>
    /// <param name="well">Those in which it brought down at least as many as it lost, or the others.</param>
    List<Pick> Picks(Track q, bool well)
    {
        var all = new List<Pick>(); int last = Math.Max(0, _end - Long);
        for (int a = 0; ; a = Math.Min(a + 10, last))
        {
            int b = Math.Min(a + Long, _end); float busy = q.Busy(a, b + 1), seen = q.SeenFrom(a, b), had = q.Health[a], left = q.Health[b];
            int killed = q.Killed[b + 1] - q.Killed[a], lost = q.Lost[b + 1] - q.Lost[a];
            if (a >= q.From && b <= q.To && busy > 0 && q.Dealt[b + 1] > q.Dealt[a] && well == (killed >= lost) && Somebody(q, a, b) != 0) all.Add(new() { Q = q, From = a, To = b, Killed = killed, Lost = lost, Worth = busy * (killed > 0 ? 1 : .6f) * (had <= 0 ? .3f : .4f + .6f * Math.Clamp(left / had, 0, 1)) * (seen <= NotLooking ? 1 : .5f * (1 - seen) + .05f) });
            if (a >= last) break;
        }
        var best = new List<Pick>(); all = all.OrderByDescending(p => p.Worth).ToList(); foreach (var p in all) { if (best.Count == 5 || p.Worth < .4f * best.FirstOrDefault(p).Worth) break; if (best.All(x => Math.Abs(x.From - p.From) >= 75)) best.Add(p); }
        if (!best.Any(p => p.Good) && all.FirstOrDefault(p => p.Good) is { } good) best.Add(good); return best;
    }
    /// <summary>The best of them, and always one that can be told whatever is known about its rule, if there is one.</summary>
    static List<Pick> Few(List<Pick> all, int n) { var l = all.Take(n).ToList(); if (!l.Any(p => p.Good) && all.FirstOrDefault(p => p.Good) is { } good) l.Add(good); return l; }
    /// <summary>Somebody who lives through all of it: the one who stays closest to the middle of the squad.</summary>
    int Somebody(Track q, int a, int b)
    {
        var end = _f[b].Units.Where(u => q.Ids.Contains(u.Id) && u.Kind.IsSoldier()).Select(u => u.Id).ToHashSet(); var at = new List<(int Id, Vector2 Pos)>(); foreach (int i in new[] { a, (a + b) / 2, b }) { var here = _f[i].Units.Where(u => q.Ids.Contains(u.Id) && u.Kind.IsSoldier()).ToList(); if (here.Count == 0) return 0; var mid = here.Aggregate(Vector2.Zero, (s, u) => s + u.Pos) / here.Count; at.AddRange(here.Where(u => end.Contains(u.Id)).Select(u => (u.Id, u.Pos - mid))); }
        return at.GroupBy(x => x.Id).Where(g => g.Count() == 3).OrderBy(g => g.Sum(x => x.Pos.Length())).ThenBy(g => g.Key).Select(g => g.Key).FirstOrDefault();
    }

    /// <summary>The same rule may stand in more than one part of a package. To the player it is one rule.</summary>
    public static bool Alike(Rule a, Rule b) => a.Do == b.Do && a.Value == b.Value && a.Type == b.Type && a.For == b.For && a.When.Count == b.When.Count && a.When.Zip(b.When).All(x => x.First.Kind == x.Second.Kind && x.First.Value == x.Second.Value && x.First.Within == x.Second.Within && x.First.Type == x.Second.Type);

    /// <summary>The rule the squad followed most in these seconds, and the aim it had while it did.</summary>
    void Used(Pick p)
    {
        var q = p.Q; var use = new List<(Package P, Rule R, int N, Dictionary<(Part, int), int> Aim)>(); int all = 0;
        for (int i = p.From; i <= p.To; i++) foreach (var u in _f[i].Units)
        {
            if (!q.Ids.Contains(u.Id) || !u.Kind.IsSoldier()) continue; all++; if (u.Package is not { } was || Own(was) is not { } pack || u.Rule < 0 || u.Rule >= pack[u.Part].Count) continue; var r = pack[u.Part][u.Rule];
            int at = use.FindIndex(x => ReferenceEquals(x.P, was) && (ReferenceEquals(x.R, r) || Alike(x.R, r))); if (at < 0) { at = use.Count; use.Add((was, r, 0, new())); } var y = use[at]; use[at] = (y.P, y.R, y.N + 1, y.Aim); if (u.Aim >= 0) y.Aim[(u.Part, u.Aim)] = y.Aim.GetValueOrDefault((u.Part, u.Aim)) + 1;
        }
        if (use.Count == 0) return; var top = use.MaxBy(x => x.N); if (top.N < InUse * all) return;
        p.Pack = top.P; p.Rule = top.R; p.Use = top.N / (float)all; if (top.Aim.Count > 0) { var ((part, n), often) = top.Aim.MaxBy(x => x.Value); if (often * 2 > top.N && n < Own(top.P)![part].Count) p.Aim = Own(top.P)![part][n]; }
    }
    /// <summary>A package as it was during the fight. The ones a fight starts with belong to the fight and never change.</summary>
    Package? Own(Package p) => _own.TryGetValue(p, out var c) ? c : p;

    // ---------------------------------------------------------------- the proof

    /// <summary>What a moment is worth beside another one, by how the rule in it is known to have worked. "It attacked" is true of every squad, so that is worth the least.</summary>
    static float Worth(Pick p) => p.Worth * p.Credit switch { Credit.Gate => Most, Credit.Alive => 1.2f, Credit.Harm => 1, Credit.Shots => Plain(p) ? .5f : .8f, _ => .3f }; const float Most = 1.3f;
    /// <summary>The best of these moments that has something to tell, or nothing.</summary>
    Pick? Test(List<Pick> picks)
    {
        // Once through the whole fight, keeping a copy of every moment that is needed. If it does not come out as it did, nothing can be learned from it.
        var want = picks.Where(p => p.Rule != null).SelectMany(p => Starts.Select(d => Start(p, d))).ToHashSet(); var at = new Dictionary<int, World>(); var w = _s.Build(_t.Clone()); int next = 0;
        while (w.Tick < _end) { if ((w.Tick & 63) == 0) _stop.ThrowIfCancellationRequested(); if (want.Contains(w.Tick)) at[w.Tick] = w.Fork(w.Map); while (next < _log.Count && _log[next].Tick <= w.Tick) w.Issue(_log[next++].Cmd); w.Step(); }
        Matched = Same(w); Pick? best = null; float top = 0;
        foreach (var p in picks)
        {
            if (top >= p.Worth * Most) break; // They come best first, so none of the rest can do better.
            if (Matched && p.Rule != null) Prove(p, at); if (p.Credit == Credit.None) (p.Rule, p.Aim, p.Pack) = (null, null, null);
            float worth = Worth(p); if (p.Tells && worth > top) (best, top) = (p, worth);
        }
        return best;
    }
    static bool Plain(Pick p) => p.Rule!.Do is Act.Shoot && p.Rule.When.All(c => AwayWords.Silent(c.Kind)) && p.Aim is null or { Do: Act.AimNearest };
    static int Start(Pick p, int d) => Math.Clamp(p.From + d, 0, Math.Max(0, p.To - 60));
    bool Same(World w)
    {
        var f = _f[^1]; if (w.Tick != f.Tick || w.Winner != f.Winner || w.Units.Count != f.Units.Length) return false;
        for (int i = 0; i < f.Units.Length; i++) if (w.Units[i].Id != f.Units[i].Id || w.Units[i].Pos != f.Units[i].Pos || w.Units[i].Hp != f.Units[i].Hp) return false; return true;
    }

    /// <summary>How a squad came out of these seconds.</summary>
    public readonly record struct Outcome(float Had, float Left, float Dealt, int Lost, int Through, bool Decided);

    void Prove(Pick p, Dictionary<int, World> at)
    {
        var q = p.Q; bool gate = _s.Gates.Length > 0; var went = new List<(Outcome With, Outcome Not)>();
        foreach (int d in Starts)
        {
            int from = Start(p, d); if (!at.TryGetValue(from, out var w)) return; int late = gate ? Math.Min(p.To + GateLate, _end) : p.To; var was = new Outcome(q.Health[from], q.Health[p.To], q.Dealt[p.To + 1] - q.Dealt[from + 1], q.Lost[p.To + 1] - q.Lost[from + 1], _through[late + 1] - _through[from + 1], false);
            went.Add((was, Play(w.Fork(w.Map), _log, Own(p.Pack!)!, p.Rule!, q.Ids, p.To, late, _stop))); Runs++;
        }
        float had = MathF.Max(1, went[0].With.Had); int more = went.Min(x => x.Not.Through - x.With.Through), fewer = went.Min(x => x.Not.Lost - x.With.Lost); var kept = went.Select(x => (x.With.Left - x.Not.Left) / had).ToList(); var harm = went.Select(x => x.With.Dealt <= 0 ? 1 : x.Not.Dealt / x.With.Dealt).ToList();
        if (gate && more >= 1) { p.Credit = Credit.Gate; p.Without = went[0].With.Through > 0 ? "" : $"Without that rule, {AwayWords.Count(more)} would have."; }
        else if (kept.Min() >= .05f && kept.Average() >= .15f) { p.Credit = Credit.Alive; p.Without = fewer < 1 ? "" : $"Without that rule, {AwayWords.Count(fewer)}{(p.Lost > 0 ? " more" : "")} would have died."; }
        else if (harm.Max() <= .8f && harm.Average() <= .7f) { p.Credit = Credit.Harm; p.Without = harm.Max() <= .5f ? "Without that rule, it would have done less than half the harm." : ""; }
        else if (Shots(p) >= .6f) p.Credit = Credit.Shots;
    }

    /// <summary>Plays on from a moment with the same orders, but with one rule of a package switched off for one squad.</summary>
    /// <param name="to">Up to when the squad's own fight counts, and up to when those who get through do.</param>
    public static Outcome Play(World w, IReadOnlyList<(int Tick, Command Cmd)> log, Package pack, Rule rule, IReadOnlySet<int> squad, int to, int late, CancellationToken stop = default)
    {
        int next = 0; while (next < log.Count && log[next].Tick < w.Tick) next++; var less = pack.Clone(); foreach (var part in Enum.GetValues<Part>()) foreach (var r in less[part]) if (Alike(r, rule)) r.On = false;
        float had = Health(w), left = 0, dealt = 0; int lost = 0, through = 0; bool open = true;
        while (w.Tick < late && w.Winner < 0)
        {
            if ((w.Tick & 63) == 0) stop.ThrowIfCancellationRequested(); while (next < log.Count && log[next].Tick <= w.Tick) w.Issue(log[next++].Cmd);
            foreach (var u in w.Units) if (ReferenceEquals(u.Package, pack) && squad.Contains(u.Id)) Leave(u, less);
            w.Step(); foreach (var e in w.Events) if (e.Kind == EvKind.Through) through++; else if (!open) continue; else if (e.Kind == EvKind.Hit && !squad.Contains(e.Unit) && squad.Contains(e.Other)) dealt += e.Value; else if (e.Kind == EvKind.Death && squad.Contains(e.Unit)) lost++;
            if (open && w.Tick >= to) { open = false; left = Health(w); }
        }
        return new(had, open ? Health(w) : left, dealt, lost, through, w.Winner >= 0);
        float Health(World x) => x.Units.Where(u => squad.Contains(u.Id) && u.Kind.IsSoldier()).Sum(u => u.Hp);
        // Whatever else the unit was in the middle of goes on.
        static void Leave(Unit u, Package less) { Rule? Now(Part part, int i) => i >= 0 && i < less[part].Count && less[part][i].On ? less[part][i] : null; if (Now(u.RulePart, u.RuleIndex) == null) u.RuleIndex = -1; Same(ref u.Keep); Same(ref u.KeepReflex); u.Package = less; void Same(ref Upkeep k) { if (k.Rule != null) k.Rule = Now(k.Part, k.Index); } }
    }

    /// <summary>The share of the squad's hits in these seconds that came from shots started by the rule.</summary>
    float Shots(Pick p)
    {
        var q = p.Q; var by = new Dictionary<int, bool>(); float all = 0, its = 0;
        for (int i = Math.Max(0, p.From - 90); i <= p.To; i++)
        {
            foreach (var e in _f[i].Events) if (e.Kind is EvKind.Shot or EvKind.Melee or EvKind.ShellFired && q.Ids.Contains(e.Unit)) { int k = Array.FindIndex(_f[i].Units, u => u.Id == e.Unit); if (k < 0) continue; var u = _f[i].Units[k]; by[e.Unit] = ReferenceEquals(u.Package, p.Pack) && u.Rule >= 0 && Own(p.Pack!)![u.Part] is { } rules && u.Rule < rules.Count && Alike(rules[u.Rule], p.Rule!); }
            if (i >= p.From) foreach (var e in _f[i].Events) if (e.Kind == EvKind.Hit && q.Ids.Contains(e.Other) && !q.Ids.Contains(e.Unit)) { all += e.Value; if (by.GetValueOrDefault(e.Other)) its += e.Value; }
        }
        return all <= 0 ? 0 : its / all;
    }

    // ---------------------------------------------------------------- the sentence

    Away Tell(Pick p)
    {
        var q = p.Q; var a = new Away { Squad = q.G, Members = q.Ids, From = p.From, To = p.To, Seen = q.SeenFrom(p.From, p.To), SeenInAll = q.Share, Eye = Somebody(q, p.From, p.To), Package = p.Pack, Rule = p.Rule, Aim = p.Aim, Credit = p.Credit, Killed = q.Killed[p.To + 1] - q.Killed[p.From], Lost = q.Lost[p.To + 1] - q.Lost[p.From], Through = _through[p.To + 1] - _through[p.From], Without = p.Without };
        a.Lead = a.Seen <= NotLooking ? "You weren't looking." : a.Seen <= Partly ? "You only saw part of this." : "";
        var us = _f[p.From].Units.Where(u => q.Ids.Contains(u.Id) && u.Kind.IsSoldier()).ToList(); bool close = us.Count(u => Words.Close(u.Kind, _t)) * 2 > us.Count;
        // That nobody got through is only said of a squad that stood at a gate, with somebody there to stop, and only when it has nothing better to show. In a fight that lets a few past it is only said when nobody got through in all of it, because the result above it tells of the others.
        bool held = _through[^1] == 0 && (p.Credit == Credit.Gate || _s.Gates.Length > 0 && a.Killed == 0 && a.Lost == 0 && AtGate(q, p)); string end = held ? "Nobody got through." : AwayWords.Result(a.Killed, a.Lost, us.Count); if (p.Credit == Credit.Gate && !held) a.Without = "";
        a.Line = $"Squad {q.G}, {Story.Clock(p.From)}: {(p.Rule == null ? "" : AwayWords.Say(p.Rule, p.Aim, close) + ". ")}{(p.Rule == null && end.Length > 0 ? char.ToLowerInvariant(end[0]) + end[1..] : end)}"; return a;
    }
    /// <summary>Most of the squad was near a gate in the middle of it, and so was an enemy.</summary>
    bool AtGate(Track q, Pick p)
    {
        const float near = 10; var f = _f[(p.From + p.To) / 2]; int all = 0, here = 0; bool foe = false; foreach (var u in f.Units) if (u.Kind.IsSoldier()) { bool at = _s.Gates.Any(g => g.Distance(u.Pos) < near); if (q.Ids.Contains(u.Id)) { all++; if (at) here++; } else if (u.Team == 1 && at) foe = true; } return foe && here * 2 > all;
    }
}

/// <summary>A rule told as something that happened: "it had strayed too far, so it turned back". "It" is the squad and "they" are the enemy.</summary>
public static class AwayWords
{
    static readonly string[] Numbers = ["nobody", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten"];
    public static string Count(int n) => n >= 0 && n < Numbers.Length ? Numbers[n] : n.ToString();
    /// <param name="had">How many there were at the beginning.</param>
    public static string Result(int killed, int lost, int had) => killed > 0 ? $"It took down {Count(killed)} and lost {Count(lost)}." : lost == 0 ? "It lost nobody." : had > lost ? Capital($"{Count(had - lost)} of {Count(had)} came through.") : $"It lost {Count(lost)}.";
    static string Capital(string s) => char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>Conditions that explain nothing by themselves.</summary>
    public static bool Silent(Cond c) => c is Cond.Always or Cond.WeaponReady or Cond.MovedSinceShot or Cond.AbilityReady or Cond.TargetClear;
    /// <summary>What was the case, or null if it does not explain anything.</summary>
    public static string? Because(Condition c)
    {
        string many = c.Type is { } k ? "the " + RuleText.TypeNames(k) : "they", friend = RuleText.KindWord("f", c.Type); int n = (int)MathF.Round(c.Value); string of = c.Type is { } t ? RuleText.TypeNames(t) : "of them";
        return c.Kind switch
        {
            Cond.EnemyWithin => c.Value <= 7 ? many + " came close" : many + " were near", Cond.NoEnemyWithin => c.Type is { } x ? $"no {RuleText.TypeNoun(x)} was close" : "nobody was close",
            Cond.TargetWithin => c.Value <= 7 ? "they came close" : "they were near", Cond.TargetBeyond => "they were still too far off", Cond.TargetIs => $"it was up against {RuleText.TypeNames(c.Type)}", Cond.TargetHealthBelow => "its target was badly hurt", Cond.TargetComingAtMe => "they came straight at it",
            Cond.EnemiesSeen => $"there {(n == 1 ? "was" : "were")} {Count(n)} or more {of}", Cond.FewerEnemiesThan => $"there were fewer than {Count(n)} {of}", Cond.AlliesNear => "it had friends around it", Cond.FewerAlliesThan => "it had too few friends around it",
            Cond.WeOutnumber => c.Value >= 1 ? "it was the stronger side" : "it was strong enough", Cond.TheyOutnumber => c.Value >= 1 ? "they were the stronger side" : "they were nearly as strong", Cond.SurroundedOn => "its target was surrounded",
            Cond.ShellComing => "shells were coming in", Cond.EnemyDodgedInARow => "they kept dodging", Cond.EnemyHeldInARow => "they had stopped dodging", Cond.EnemyLedInARow => "their shells were aimed ahead of it", Cond.EnemyAimedStraightInARow => "their shells were aimed straight at it",
            Cond.FightingFor => $"the fight had gone on for {n} seconds", Cond.NearWall => "there was a wall behind it", Cond.HookComing => "a hook was coming", Cond.HooksSpent => "their hooks were all thrown", Cond.TargetCrowd => "they stood close together",
            Cond.FriendHurt => "a friend was hurt", Cond.MendingAbove => "the first one was well enough again", Cond.EnemyNearSpot => many + " came near its post", Cond.FarFromSpot => "it had strayed too far", Cond.EnemyNearBase => many + " came near the base",
            Cond.FriendWithin => friend + " was close by", Cond.FriendAttacked => friend + " was under attack", Cond.TheyBackedOff => "they kept backing away", Cond.TheyChased => "they kept chasing", Cond.SquadFighting => "another squad was fighting", Cond.NoSquadFighting => "the other squads had yet to start",
            Cond.EnemyCharging => "they charged", Cond.TargetWorn => "they were worn out from charging", Cond.TargetPassing => "they were running past it", _ => null
        };
    }
    /// <summary>When it happened, for conditions that come back again and again.</summary>
    public static string? When(Condition c, bool close) => c.Kind switch { Cond.Reloading => close ? "between blows" : "between shots", Cond.Chance => "now and then", _ => null };
    /// <summary>Who it was, for conditions that are about one soldier and not about the squad.</summary>
    public static string? Who(Condition c) => c.Kind switch { Cond.HealthBelow => $"whoever was below {RuleText.Num(c.Value)}% health", Cond.HealthAbove => $"whoever was above {RuleText.Num(c.Value)}% health", Cond.TargetedBy => $"whoever had {Count((int)MathF.Round(c.Value))} or more on them", _ => null };

    /// <summary>What it did, or null for an Aim rule.</summary>
    public static string? Did(Rule r, Rule? aim, bool close) => r.Do switch
    {
        Act.Shoot => Aimed(aim), Act.ShootInRange => close ? "hit whoever was in reach" : "fired at whoever was in range", Act.ShootAhead => r.Value > 0 ? "fired behind them, where they would jump" : "fired where they would dodge", Act.ShootStraight => "fired straight at them", Act.Chase => "closed in", Act.BackAway => "backed away",
        Act.BackToSquad => "pulled back together", Act.BackToStart => "ran back to where it started", Act.HoldStill => "held still", Act.Dodge => "jumped out of the way", Act.Surround => "spread round them and attacked", Act.Regroup => "waited for everyone to gather", Act.Spread => "spread out", Act.Flank => "circled behind them", Act.Continue => "kept going",
        Act.ThrowHook => "threw its hooks", Act.ThrowHookAhead => "threw its hooks where they were heading", Act.Sidestep => "stepped out of the way", Act.LightFuse => "lit its fuses", Act.MendWorst => "mended whoever was worst off", Act.MendNearest => "mended whoever was nearest", Act.MendType => $"mended its {RuleText.KindWord("ks", r.Type)}", Act.MendSame => "kept mending the same friend",
        Act.RaiseField => "raised its field", Act.LowerField => "lowered its field", Act.BackToSpot => "turned back", Act.GetInFront => "cut them off", Act.BlowHorn => "blew its horn", _ => null
    };
    /// <summary>Attacking is told by who was attacked first, because that is what the player chose.</summary>
    static string Aimed(Rule? aim) => aim?.Do switch
    {
        Act.AimNearest => "attacked whoever was nearest", Act.AimWeakest => "went for whoever was weakest", Act.AimMostDangerous => "went for the most dangerous first", Act.AimType => $"went for the {RuleText.TypeNames(aim.Type)} first", Act.AimWithSquad => "all went for the same one", Act.AimFarthest => "went for the farthest in range", Act.AimFinishable => "finished off whoever was nearly down",
        Act.AimCrowd => "went for the thickest crowd", Act.AimAttackers => "went for whoever attacked its friends", Act.AimShared => "shared them out", Act.AimNearSpot => "went for whoever was closest to its post", Act.AimNearBase => "went for whoever was closest to the base", _ => "attacked"
    };

    /// <summary>One rule in one clause, without a full stop. The player's own order of conditions decides which one is told.</summary>
    public static string Say(Rule r, Rule? aim, bool close)
    {
        string? because = r.When.Select(Because).FirstOrDefault(x => x != null), when = r.When.Select(c => When(c, close)).FirstOrDefault(x => x != null), who = r.When.Select(Who).FirstOrDefault(x => x != null) ?? "it", did = Did(r, aim, close) ?? "kept at it";
        // A dodge and a way back say why by themselves.
        because ??= r.Do switch { Act.Dodge => "shells were coming in", Act.Sidestep => "a hook was coming", Act.BackToSpot => "it had strayed too far", Act.BackToSquad => "it was strung out", Act.GetInFront => "they were running past it", _ => null };
        return because != null ? $"{because}, so {(when != null ? when + " " : "")}{who} {did}" : when != null ? $"{when} {who} {did}" : $"{who} {did}";
    }
}
