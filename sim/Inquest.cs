using System.Numerics;
namespace Macrocraft.Sim;

/// <summary>Enemy squads that come at about the same time from about the same place: one attack, as a player would see it.</summary>
public sealed class Band
{
    public float At; public readonly List<int> Squads = new(); public readonly List<(UnitKind Kind, int Count)> Kinds = new(); public int Count => Kinds.Sum(k => k.Count);
    /// <summary>"rifles", or "shieldbearers and rifles".</summary>
    public string What => Join(Kinds.Select(k => k.Count == 1 ? RuleText.TypeNoun(k.Kind) : RuleText.TypeNames(k.Kind)).ToList());
    static string Join(List<string> x) => x.Count < 2 ? string.Concat(x) : string.Join(", ", x.Take(x.Count - 1)) + " and " + x[^1];

    public static List<Band> Of(Scenario s)
    {
        var all = new List<Band>(); Vector2 At(int i) => new(s.Squads[i].X, s.Squads[i].Y);
        foreach (int i in Enumerable.Range(0, s.Squads.Count).Where(i => s.Squads[i] is { Team: 1, Count: > 0 } q && q.Kind.IsSoldier()).OrderBy(i => s.Squads[i].At))
        {
            var q = s.Squads[i]; var w = all.Find(w => q.At - w.At <= 4 && w.Squads.Any(j => Vector2.Distance(At(i), At(j)) <= 10)); if (w == null) all.Add(w = new() { At = q.At });
            w.Squads.Add(i); int k = w.Kinds.FindIndex(x => x.Kind == q.Kind); if (k < 0) w.Kinds.Add((q.Kind, q.Count)); else w.Kinds[k] = (q.Kind, w.Kinds[k].Count + q.Count);
        }
        return all;
    }
}

/// <summary>The kinds of things that can decide a fight.</summary>
public enum Fault
{
    /// <summary>The package as a whole, or having none.</summary>
    Package,
    /// <summary>Let them come too close before backing off.</summary>
    Close,
    /// <summary>Backed away too far, so it hardly fired.</summary>
    Far,
    /// <summary>Closed in too far.</summary>
    Chaser,
    /// <summary>Any other rule that did harm.</summary>
    Rule,
    /// <summary>Hits went into the wrong units.</summary>
    Aim,
    /// <summary>Hits landed on the front of a shield.</summary>
    Shield,
    /// <summary>Stood still between shots.</summary>
    Planted,
    /// <summary>Moved away from somebody who hits harder on anyone moving away.</summary>
    Chase,
    /// <summary>Did not dodge shells.</summary>
    Shell,
    /// <summary>Dodged into shells that were aimed ahead.</summary>
    Led,
    /// <summary>Let kegs get close.</summary>
    Blast,
    /// <summary>Was pulled away by hooks.</summary>
    Hook,
    /// <summary>Fought inside a jammer's field.</summary>
    Jam,
    /// <summary>Stood there being hit without firing back.</summary>
    Still,
    /// <summary>Was hit while walking, not fighting.</summary>
    Walk,
    /// <summary>Had no orders.</summary>
    Alone,
    /// <summary>A squad that never fought.</summary>
    Unused,
    /// <summary>A squad that joined in when another was already gone.</summary>
    Late,
    /// <summary>Minerals that were never spent.</summary>
    Minerals,
    /// <summary>In a fight about something else than killing everyone: did not go for that, or was not where it had to be.</summary>
    Goal,
    /// <summary>Did what an enemy captain was waiting for, and was charged for it.</summary>
    Horn,
    /// <summary>Went in while gunners who watch were awake, or was not done when they woke.</summary>
    Awake,
}

/// <summary>What decided a fight, proven by playing it again without it.</summary>
/// <param name="Squad">The squad's number, or minus one for all of them.</param>
/// <param name="Gain">How much better the fight went without it, on average over the varied starts: 1 is all of one army.</param>
public sealed record Cause(Fault Kind, int Squad, int Band, string Package, string Text, float Gain)
{
    /// <summary>Just the first sentence, for where there is room for one line.</summary>
    public string Short => Text.Split(". ")[0].TrimEnd('.') + ".";
}

/// <summary>A suspected cause that was played again without: how much better the same fight went, and whether it was enough to name it. <see cref="Mean"/> is the average over the varied starts.</summary>
public sealed record Tryout(Cause Of, float First, bool Passed) { public Fault Kind => Of.Kind; public string Text => Of.Text; public float Mean => Of.Gain; }

/// <summary>
/// Finds out what decided a fight by playing it again. The same orders always give the same fight, so a suspected cause can be tested:
/// take away that one thing, keep everything else, and see whether the result changes. A cause that makes no clear difference is not named,
/// and neither is one that only made a difference by luck: it has to hold up when everybody starts a small step from where they stood.
/// </summary>
public sealed partial class Inquest
{
    /// <summary>How many varied starts there are to a round, how many of the best suspects get to the first round, and how many of those to the second. The gain can differ a lot from start to start, so one round is not enough to be sure.</summary>
    const int Copies = 8, Finalists = 7, Last = 3; const float Shift = .3f;
    /// <summary>In a very big fight fewer suspects are tried, so the answer still comes within a few seconds, and in a huge one none. This is how much may be played again before that starts, counted in units times moments. It goes by the size of the fight and not by the clock, so the answer is the same on every PC.</summary>
    const long Work = 24_000_000; const int BigFinalists = 4, BigLast = 2, Fewest = 24;
    /// <summary>How much better the fight must go without it, for a cause to be worth naming.</summary>
    const float Clear = .2f;
    /// <summary>A cause that matters at least this much of what the biggest one does is about as good an answer, so then the most exact one is told.</summary>
    const float Near = .66f;

    readonly Scenario _s; readonly Tuning _t; readonly List<(int Tick, Command Cmd)> _log = new(); readonly LabFight? _lab; readonly ulong _seed; readonly Recording _rec = new(); readonly int _protect, _winner, _end;
    readonly List<Package> _offer; readonly bool[] _raider; readonly float _raiders; readonly List<Band> _bands; readonly int[] _bandOfSquad; readonly float _theirs; CancellationToken _stop;
    /// <summary>What was tested and how much better it went, best first. For tests and for finding out why a card says what it says.</summary>
    public readonly List<Tryout> Tried = new(); public int Runs; public bool Matched;

    /// <summary>A fight played with orders. Everything it needs is copied here, so it can be worked out on another thread while the game goes on.</summary>
    /// <param name="end">The frame the fight ended on.</param>
    /// <param name="offer">The packages the player had to hand.</param>
    public Inquest(Scenario s, Tuning t, IReadOnlyList<(int Tick, Command Cmd)> log, Recording rec, int end, IEnumerable<Package?> offer) : this(s, t, rec, end)
    {
        var copies = new Dictionary<Package, Package>(ReferenceEqualityComparer.Instance);
        Package Own(Package p) => copies.TryGetValue(p, out var c) ? c : copies[p] = p.Clone();
        foreach (var (tick, c) in log) if (tick <= end) _log.Add((tick, c.Package == null ? c : c with { Package = Own(c.Package) }));
        _offer = offer.Concat(s.Given).OfType<Package>().Select(Own).DistinctBy(p => p.Name).ToList();
    }
    /// <summary>A lab fight, where the lab gives the orders.</summary>
    public Inquest(LabFight f, Tuning t, ulong seed, Recording rec, IEnumerable<Package?> offer) : this(f.Scenario, t, rec, rec.Frames.Count - 1) { _lab = f.Snapshot(); _seed = seed; _offer = offer.OfType<Package>().Select(p => p.Clone()).DistinctBy(p => p.Name).ToList(); }
    Inquest(Scenario s, Tuning t, Recording rec, int end)
    {
        _s = s; _t = t.Clone(); _end = Math.Clamp(end, 0, rec.Frames.Count - 1); _rec.Frames.AddRange(rec.Frames.Take(_end + 1)); _rec.Names = rec.Names; _winner = _rec.Frames[^1].Winner; _offer = []; _bands = Band.Of(s);
        _bandOfSquad = s.Squads.Select((_, i) => _bands.FindIndex(w => w.Squads.Contains(i))).ToArray(); _theirs = MathF.Max(1, s.Squads.Where(q => q.Team == 1 && t[q.Kind].Damage > 0).Sum(q => q.Count * t[q.Kind].Cost));
        // Those who head for a gate: what they cost, all together.
        _raider = s.Squads.Select(q => q.Team == 1 && t[q.Kind].Damage > 0 && q.Attack is { } to && s.Gates.Any(g => g.Distance(to) < 3)).ToArray(); _raiders = s.Squads.Where((_, i) => _raider[i]).Sum(q => q.Count * t[q.Kind].Cost);
        _protect = _rec.Frames[0].Units.Zip(Placed(0)).Where(x => x.Second.Protect).Select(x => x.First.Id).FirstOrDefault();
    }
    IEnumerable<Squad> Placed(float at) => _s.Squads.Where(q => q.At <= at).SelectMany(q => Enumerable.Repeat(q, q.Count));

    public Task<Story> Start(CancellationToken stop = default) => Task.Run(() => Hold(stop), stop);

    /// <summary>Works out the story of the fight. The answer is always the same for the same fight.</summary>
    public Story Hold(CancellationToken stop = default)
    {
        _stop = stop; var story = Story.Of(_rec, _t, _winner, _protect); if (_s.FullBase || _bands.Count == 0 || _winner < 0) return story;
        var was = Play(0, null); Matched = Same(was.W); if (!Matched) return story;
        if (_s.HasObjective) { var goal = new Story(); was.W.TellGoal(goal); if (goal.Lines.Count > 0) story.Status = goal.Lines[0]; was.W.TellGoal(story); }
        bool close = story.Won && Close(); if (story.Won && !close) return story;
        var found = Test(Suspects(was.F).ToList(), was); Cause? cause = null; if (found is { } x) cause = new(x.S.Kind, x.S.Tag, x.S.Band, x.S.Pack?.Name ?? "", x.S.Say(), x.Gain);
        Tell(story, was.F, found?.S, cause, close); if (found is { } y && !story.Won) story.Line = Followed(was.F, y.S, story.TurnedAt); return story;
    }
    /// <summary>Won, but with little left.</summary>
    bool Close() { float all = MathF.Max(1, _rec.Frames.Max(f => f.Strength0)); return _rec.Frames[^1].Strength0 < .35f * all; }
    /// <summary>If the fight does not come out as it was recorded, nothing learned from playing it again can be trusted.</summary>
    bool Same(World w)
    {
        var f = _rec.Frames[^1]; if (w.Tick != f.Tick || w.Winner != f.Winner || w.Units.Count != f.Units.Length) return false;
        for (int i = 0; i < f.Units.Length; i++) if (w.Units[i].Id != f.Units[i].Id || w.Units[i].Pos != f.Units[i].Pos || w.Units[i].Hp != f.Units[i].Hp) return false; return true;
    }

    // ---------------------------------------------------------------- playing it again

    sealed class Run { public World W = null!; public Facts F = null!; public float Score; }

    [Flags] enum Hand { None, /* walking under fire turns into attacking */ Fight = 1, /* a squad that stands there being hit hits back */ Answer = 2, /* a squad with nothing to do joins the fight */ Join = 4, /* minerals are spent */ Spend = 8, /* the squad goes for the jammer once it is jammed */ Unjam = 16, /* clicks on one enemy become a plain attack */ Free = 32, /* the squad goes for whoever the fight is about, or guards them, or stays in the ring or by its gate */ Goal = 64, /* the enemy's horns stay silent */ Hush = 128, /* rules can tell canvas from a real gun */ Eyes = 256, /* watchers rest once, as soon as somebody comes within their reach */ Lull = 512, /* watchers who rest do not wake up */ Doze = 1024 }

    /// <summary>One thing taken away from a fight. Everything else, every order included, stays as it was.</summary>
    sealed record Change(int Tag, int Band, Func<Package?, Package?>? Swap, Hand Hands = 0)
    {
        /// <summary>Only for units that carry this, unless everyone counts.</summary>
        public Package? From; public bool Any = true;
        public bool On(int tag, int band, Package? p) => (Tag < 0 || tag == Tag) && (Band < 0 || band == Band) && (Any || ReferenceEquals(p, From));
    }

    /// <param name="copy">Zero for the fight as it was, anything else for a start shifted a little, always the same way.</param>
    Run Play(int copy, Change? ch)
    {
        _stop.ThrowIfCancellationRequested(); Interlocked.Increment(ref Runs); LabRun? lab = null; World w; var placed = new Queue<int>();
        if (_lab != null) { lab = new(_lab, _t, copy == 0 ? _seed : _seed * 1000 + 7000 + (ulong)copy); w = lab.W; }
        else w = _s.Build(_t, copy == 0 ? 1 : (ulong)copy + 1, copy == 0 ? 0 : Shift, q => { placed.Enqueue(_s.Squads.FindIndex(x => ReferenceEquals(x, q))); return q.Package; });
        var f = new Facts(this, w, id => lab != null ? lab.SquadOf.GetValueOrDefault(id, -1) : placed.Count > 0 ? placed.Dequeue() : -1); int at = 0, cap = Math.Max(_end + 45 * World.Rate, (int)(_s.SurviveFor * World.Rate) + 2); var into = new Dictionary<Package, Package?>(ReferenceEqualityComparer.Instance); Package? bare = null;
        w.KnowsCanvas = ch != null && ch.Hands.HasFlag(Hand.Eyes);
        while (w.Winner < 0 && w.Tick < cap)
        {
            if ((w.Tick & 63) == 0) _stop.ThrowIfCancellationRequested();
            if (lab == null) while (at < _log.Count && _log[at].Tick <= w.Tick) w.Issue(_log[at++].Cmd);
            if (ch != null) Alter();
            // The player would not have stopped playing where the real fight ended.
            if (lab == null && w.Tick > _end && w.Tick % 45 == 0) Hunt(w);
            if (lab != null) lab.Step(); else w.Step(); f.See(w);
        }
        return new() { W = w, F = f, Score = Score(w, f) };

        void Alter()
        {
            // Nobody knows when the player would have given an order, so that varies too. It has to have been worth it whenever it came.
            int beat = copy == 0 ? 30 : 10 + 3 * copy;
            Dictionary<int, int>? by = null; if (ch!.Hands.HasFlag(Hand.Answer)) { by = new(); foreach (var u in w.Units) if (u.Team == 0 && f.HitLately(u)) by[u.Tag] = f.HitBy(u); }
            foreach (var u in w.Units)
            {
                if (u.Team != 0 || !u.Kind.IsSoldier()) continue; if (f.Held(u)) continue; var was = f.Carries(u); bool on = ch.On(u.Tag, f.Facing(u.Tag), was); var want = !on || ch.Swap == null ? was : Into(was);
                if (!ReferenceEquals(u.Package, want)) { u.Package = want; u.RuleIndex = u.AimIndex = -1; f.Put(u, want); }
                if (!on || ch.Hands == 0) continue; var o = u.Order.Kind; bool hit = f.HitLately(u);
                if (ch.Hands.HasFlag(Hand.Fight) && o == OrderKind.Move && hit) u.Order.Kind = OrderKind.Attack;
                if (ch.Hands.HasFlag(Hand.Free) && o == OrderKind.AttackUnit && w.Get(u.Order.Target) is { } aim) { u.Order.Kind = OrderKind.Attack; u.Order.Point = aim.Pos; }
                if (by != null && f.Stood(u, .3f) && by.TryGetValue(u.Tag, out int foe) && w.Get(foe) is { } that) { u.Order = new() { Kind = OrderKind.Attack, Point = that.Pos }; f.Put(u, null, 5 * World.Rate); u.Package = null; }
                if (ch.Hands.HasFlag(Hand.Unjam) && u.Jammed && w.Tick % 10 == 0 && w.SeenBy(0).Where(e => e.Kind == UnitKind.Jammer && e.Alive).MinBy(e => Vector2.DistanceSquared(e.Pos, u.Pos)) is { } jam) u.Order = new() { Kind = OrderKind.AttackUnit, Target = jam.Id };
            }
            if (ch.Hands.HasFlag(Hand.Join) && w.Tick % beat == 1) foreach (var g in w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && u.Order.Kind == OrderKind.Idle && ch.On(u.Tag, f.Facing(u.Tag), f.Carries(u))).GroupBy(u => u.Tag)) Send(w, g.ToList());
            if (ch.Hands.HasFlag(Hand.Goal) && w.Tick % 10 == 3) foreach (var u in w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && ch.On(u.Tag, f.Facing(u.Tag), f.Carries(u))).ToList())
            {
                Unit? Near(Vector2 to, Func<Unit, bool> which) => w.Units.Where(which).MinBy(e => Vector2.DistanceSquared(e.Pos, to));
                if (_s.Holds) { var spot = _s.SpotAt(w.Time); bool there = Vector2.Distance(u.Pos, spot) < .7f * _s.SpotSize; if (!there) u.Order = new() { Kind = OrderKind.Move, Point = spot }; else if (u.Order.Kind == OrderKind.Move) u.Order = new() { Kind = OrderKind.Attack, Point = spot }; }
                else if (Near(u.Pos, e => e.Team == 1 && (w.IsMarching(e.Id) || w.IsTarget(e.Id))) is { } goal) { if (u.Order.Kind != OrderKind.AttackUnit || u.Order.Target != goal.Id) u.Order = new() { Kind = OrderKind.AttackUnit, Target = goal.Id }; }
                else if (Near(u.Pos, e => e.Team == 0 && w.IsMarching(e.Id)) is { } ward) u.Order = new() { Kind = OrderKind.Attack, Point = Near(ward.Pos, e => e.Team == 1 && e.Fights) is { } foe && Vector2.Distance(foe.Pos, ward.Pos) < 9 ? foe.Pos : ward.Pos };
                else if (_s.HasPost(u.Start)) Stay(w, u); else Help(w, f, u);
            }
            if (ch.Hands.HasFlag(Hand.Hush)) w.Hush(1); if (ch.Hands.HasFlag(Hand.Lull)) w.Lull(1, false); if (ch.Hands.HasFlag(Hand.Doze)) w.Lull(1, true);
            if (ch.Hands.HasFlag(Hand.Spend) && w.Tick % 15 == 2) foreach (var b in w.Units.Where(u => u.Team == 0 && u.Kind == UnitKind.Barracks && u.Making.Count < 2).ToList()) w.Issue(new(0, OrderKind.Idle, [b.Id], Train: f.Favourite));
        }
        Package? Into(Package? p) { if (p == null) return bare ??= ch!.Swap!(null); return into.TryGetValue(p, out var x) ? x : into[p] = ch!.Swap!(p); }
    }
    void Hunt(World w)
    {
        if (_s.SurviveFor > 0 && _s.Rally == null) return;
        foreach (var g in w.Units.Where(u => u.Team == 0 && u.Kind.IsSoldier() && u.Order.Kind == OrderKind.Idle).GroupBy(u => u.Tag)) Send(w, g.ToList());
    }
    void Send(World w, List<Unit> us)
    {
        var mid = us.Aggregate(Vector2.Zero, (a, u) => a + u.Pos) / us.Count; var foe = w.Units.Where(u => u.Team == 1).MinBy(u => Vector2.DistanceSquared(u.Pos, mid));
        if ((_s.Rally ?? foe?.Pos) is { } to) w.Issue(new(0, OrderKind.Attack, us.Select(u => u.Id).ToArray(), to));
    }

    /// <summary>How a fight went, from minus one (lost, and they lost nobody) through zero to more than one (won, and nobody was lost).</summary>
    float Score(World w, Facts f)
    {
        float us = 0, them = 0; foreach (var u in w.Units) if (u.Fights && !u.S.Building && u.Kind != UnitKind.Worker) { if (u.Team == 0) us += u.S.Cost * MathF.Max(0, u.HpShare); else them += u.S.Cost * MathF.Max(0, u.HpShare); }
        if (w.Winner == 0) return .25f + us / MathF.Max(1, f.Ours);
        foreach (var q in _s.Squads) if (q.Team == 1 && q.At * World.Rate > w.Tick && _t[q.Kind].Damage > 0) them += q.Count * _t[q.Kind].Cost; them = MathF.Min(1, them / _theirs);
        if (_s.HasObjective) return -(.3f * them + .7f * Missing(w, f));
        // Holding out is lost late or not at all, so the last half of the time is what tells one loss from another.
        return _s.SurviveFor > 0 ? -Math.Clamp(2 * (1 - w.Time / _s.SurviveFor), .05f, 1) : -them;
    }
    /// <summary>How much of the fight's own goal was still to do, from nothing to all of it.</summary>
    float Missing(World w, Facts f)
    {
        // A gate falls to those who are after it. Beating anybody else, on some other road, doesn't keep it shut.
        if (_raiders > 0) return Math.Clamp(1 - f.Raided(w) / _raiders, 0, 1);
        if (_s.Holds) return Math.Clamp(1 - w.HeldSeconds / _s.HoldFor, 0, 1); if (_s.BringHome > 0) return 1 - f.Walked;
        if (_s.Squads.Any(q => q.Team == 1 && q.Target)) return Math.Clamp(w.Units.Where(u => w.IsTarget(u.Id)).Sum(u => u.HpShare) / _s.Squads.Where(q => q.Team == 1 && q.Target).Sum(q => q.Count), 0, 1);
        if (_s.SurviveFor > 0) return Math.Clamp(1 - w.Time / _s.SurviveFor, 0, 1); int all = Math.Max(1, _s.Squads.Where(q => q.Team == 1 && q.March != null).Sum(q => q.Count)); return Math.Clamp(1 - f.Caught / (float)all, 0, 1);
    }

    // ---------------------------------------------------------------- testing

    /// <summary>Something that may have decided the fight, what to say if it did, and the ways to take it away.</summary>
    sealed class Suspect
    {
        public Fault Kind; public int Tag, Band; public Package? Pack; public Change[] Ways = []; public Func<string> Say = null!;
        /// <summary>The frame it happened on, if it was one moment and not a habit. The fight turned there.</summary>
        public int? At;
        /// <summary>It has nothing to do with which package was carried.</summary>
        public bool Common;
        /// <summary>The rules of its package that it is about, if it is about rules, and the kind of enemy that was hit, if it is about that.</summary>
        public List<(Part Part, int Rule)> Lines = []; public UnitKind? Into; /// <summary>It is about a squad that had left its gate.</summary>
        public bool Strayed;
        /// <summary>How much of the trouble there was. It has to drop in the changed fight, or something else made the difference.</summary>
        public Func<Facts, float>? Much;
    }

    (Suspect S, float Gain)? Test(List<Suspect> all, Run was)
    {
        int room = (int)Math.Min(100_000, Work / Math.Max(1, _rec.Frames.Sum(f => (long)f.Units.Length))), finalists = Finalists, lasts = Last;
        if (all.Sum(s => s.Ways.Length) + (Finalists + Last + 2) * Copies > room)
        {
            // Those with the most harm to answer for come first. What isn't about being hit is always tried.
            finalists = BigFinalists; lasts = BigLast; int rounds = (finalists + lasts + 2) * Copies; if (Fewest + rounds > 2 * room) return null; int left = Math.Max(Fewest, room - rounds);
            float Harm(Suspect s) => s.Kind is Fault.Unused or Fault.Late or Fault.Alone or Fault.Goal or Fault.Minerals ? float.MaxValue : was.F.Sum(s.Tag, s.Band).Taken; all = all.OrderByDescending(Harm).TakeWhile(s => (left -= s.Ways.Length) >= 0).ToList();
        }
        var tries = all.SelectMany(s => s.Ways.Select(c => (S: s, C: c))).ToList(); var first = new float[tries.Count];
        SideWork.For(tries.Count, i => { var r = Play(0, tries[i].C); var m = tries[i].S.Much; first[i] = m != null && m(r.F) > .7f * m(was.F) ? -9 : r.Score - was.Score; }, _stop);
        // Each suspect goes on with whichever way of taking it away helped most.
        var best = Enumerable.Range(0, tries.Count).GroupBy(i => tries[i].S).Select(g => g.MaxBy(i => first[i])).Where(i => first[i] >= Clear * .6f).OrderByDescending(i => first[i] + .04f * Exact(tries[i].S)).Take(finalists).ToList();
        if (best.Count == 0) return null; var plain = new float[2 * Copies]; var gain = new float[best.Count, 2 * Copies]; float Mean(int b, int copies) { float sum = 0; for (int c = 0; c < copies; c++) sum += gain[b, c]; return sum / copies; }
        void Round(int from, List<int> who)
        {
            SideWork.For(Copies, i => plain[from + i] = Play(from + i + 1, null).Score, _stop);
            SideWork.For(who.Count * Copies, i => { int b = who[i / Copies], c = from + i % Copies; gain[b, c] = Play(c + 1, tries[best[b]].C).Score - plain[c]; }, _stop);
        }
        Round(0, Enumerable.Range(0, best.Count).ToList()); var last = Enumerable.Range(0, best.Count).Where(b => Mean(b, Copies) >= Clear * .7f).OrderByDescending(b => Mean(b, Copies) + .1f * Exact(tries[best[b]].S)).Take(lasts).ToList(); if (last.Count > 0) Round(Copies, last);
        var proven = new List<(Suspect S, float Gain)>();
        for (int b = 0; b < best.Count; b++)
        {
            var s = tries[best[b]].S; int copies = last.Contains(b) ? 2 * Copies : Copies; float mean = Mean(b, copies); int up = Enumerable.Range(0, copies).Count(c => gain[b, c] > .03f);
            bool ok = last.Contains(b) && mean >= Clear && up >= copies * 3 / 4; Tried.Add(new(new(s.Kind, s.Tag, s.Band, s.Pack?.Name ?? "", s.Say(), mean), first[best[b]], ok)); if (ok) proven.Add((s, mean)); if (last.Contains(b)) _tested.Add((s, mean, ok));
        }
        if (proven.Count == 0) return null; float most = proven.Max(x => x.Gain); return proven.Where(x => x.Gain >= Near * most).OrderByDescending(x => Exact(x.S)).ThenByDescending(x => _s.LessonSquad > 0 && x.S.Tag == _s.LessonSquad).ThenByDescending(x => x.Gain).First();
    }
}
