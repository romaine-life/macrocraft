namespace Macrocraft.Sim;

/// <summary>One change to one package, with the rules that went and came as the game words them.</summary>
/// <param name="Package">The whole package in its new order, with what went left in place: -1 gone, 0 as before, 1 new.</param>
public sealed record RivalChange(UnitKind Kind, string Says, List<string> Gone, List<string> Added, List<RivalLine> Package)
{
    /// <summary>What it was before, for the flag they took down. Older saves do not have it.</summary>
    public Package? Was { get; init; }
}
public sealed record RivalLine(int Mark, string Text, bool Reflex = false);

/// <summary>What a rival made of the round they just lost.</summary>
public sealed record RivalThought
{
    /// <summary>Empty when nothing they tried was any better.</summary>
    public List<RivalChange> Changes { get; set; } = new(); public Dictionary<UnitKind, Package> Now { get; set; } = new();
    /// <summary>What they think the player does, right or wrong.</summary>
    public List<string> Beliefs { get; set; } = new();
    /// <summary>For how many rounds running the player looked just like the round before. The longer, the surer they are.</summary>
    public int Same { get; set; }
    /// <summary>The habit the change depends on, or empty if switching off any one of them made no difference.</summary>
    public string Because { get; set; } = "";
    /// <summary>The one habit of yours that the change needs most, turned round: "your rifles backed away between shots". Empty if no single habit matters much.</summary>
    public string If { get; set; } = "";
    /// <summary>Practice rounds the change still won with that habit turned round, or with whichever habit cost it most. -1 if they know no habits.</summary>
    public float IfWon { get; set; } = -1; public Dictionary<UnitKind, Package> IfCopy { get; set; } = new(); public RivalOpening IfOpen { get; set; }
    /// <summary>They were winning too easily, so this change makes them weaker on purpose.</summary>
    public bool Bored { get; set; }
    /// <summary>One round from losing the match, with nothing that surely helps: this is the best of what is left, and it may be worth nothing.</summary>
    public bool Gamble { get; set; }
    /// <summary>The change only takes back the last thing they did out of boredom.</summary>
    public bool Sobered { get; set; }
    /// <summary>They took over the way the player was seen fighting, so there is no habit to name.</summary>
    public bool Stolen { get; set; }
    /// <summary>Nothing of their own helped, so from now on their units do what they think yours do, with rules they would never have picked themselves.</summary>
    public bool YourWay { get; set; }
    /// <summary>Nor did fighting your way, so they tried rules they can't stand, and at least one of the new ones is of that kind.</summary>
    public bool Reluctant { get; set; }
    /// <summary>What they have already does well enough on the ground that comes next, so they leave it alone.</summary>
    public bool Content { get; set; }
    /// <summary>They had nothing to answer and only tried out units that are new, which the player finds out about by meeting them.</summary>
    public bool Warm { get; set; }
    /// <summary>Practice rounds won with the change and without it, each out of <see cref="Of"/>. Level rounds count as half.</summary>
    public float With { get; set; } public float Without { get; set; } public int Of { get; set; } public int Ideas { get; set; } public int Fights { get; set; }
    /// <summary>The packages stood in for the player's, for anyone who wants to see how good the copy is.</summary>
    public Dictionary<UnitKind, Package> Copy { get; set; } = new(); public float Tough { get; set; } = 1; public RivalOpening Open { get; set; } [System.Text.Json.Serialization.JsonIgnore] public bool Waits => Open.Waits;
    public string Says => Changes.Count == 0 ? "" : (Bored ? $"They got bored of winning, so {Changes[0].Says}" : Sobered ? $"They've had their fun, so {Changes[0].Says}" : Gamble ? $"They have nothing to lose, so {Changes[0].Says}" : YourWay ? $"Nothing of their own helped, so {Changes[0].Says}" : Because == "" ? Reluctant ? $"They've stopped being picky, so {Changes[0].Says}" : RivalWords.Cap(Changes[0].Says) : $"They noticed {Because}, so {Changes[0].Says}") + "." + string.Concat(Changes.Skip(1).Select(c => " Also, " + c.Says + "."));
}

/// <summary>
/// How a rival thinks after losing: copy the player from what was seen, try readable changes against the copy, check that the one chosen
/// really helps, and find out which habit it depends on. A fixed number of fights, so the same round always leads to the same thought.
/// </summary>
public sealed class RivalMind
{
    /// <summary>How many practice rounds a change is judged by, and the number of the first of them.</summary>
    public const int Checks = 40, CheckedFrom = 9000; const int MaxSpecial = 4, MaxIdeas = 48;
    /// <summary>What a change has to add to the share of practice rounds won, and how often something must have been seen before they say so.</summary>
    const float Worth = 4f / Checks, Sure = .6f, Rare = .35f, Matters = 8f / Checks;

    readonly RivalPerson _who; readonly Scenario _last, _next; readonly Tuning _t; readonly Random _r; readonly int _lead; readonly bool _won, _fresh, _warm, _point; readonly float _aim, _even; readonly int _same; readonly List<List<Idea>> _close = new(); readonly HashSet<string> _tried = new(); bool _any; int _fights, _ideas; Action<string>? _tell; CancellationToken _stop;
    readonly UnitKind[] _army, _foes, _met, _new; readonly Dictionary<UnitKind, Package> _old; readonly Dictionary<UnitKind, Habit> _seen; readonly Dictionary<UnitKind, Package>? _whim;
    sealed record Copied(Dictionary<UnitKind, Package> Packs, RivalOpening Open, float Tough);
    /// <param name="If">The same habit turned round, as the end of a sentence starting with "If".</param>
    sealed record Belief(About About, string Text, string If, Func<Copied, Copied> Without, UnitKind? Kind = null); enum About { Step, Aim, Shells, Dodging, Coming }
    sealed record Idea(UnitKind Kind, Func<Package, Package> Do, float Like, bool Over = false, bool Stolen = false);

    /// <summary>Takes down everything needed from the match, so the thinking can go on beside it. What they saw of the player is all they get to know.</summary>
    public RivalMind(RivalMatch m, Tuning t)
    {
        int round = m.Played - 1; _who = m.Person; _last = m.ScenarioAt(round); _next = m.ScenarioAt(round + 1); _t = t; _lead = m.You - m.Them; _won = round >= 0 && m.Rounds[round].Winner == 1; _point = m.You == m.Goal - 1; _new = m.NewAt(m.Played); _warm = round < 0 || (_won && !m.Bored); _fresh = m.StageAt(round) != m.StageAt(round + 1); _r = new(m.Seed * 7919 + round * 31);
        _army = Kinds(_last); _foes = Kinds(_next); _met = _foes.Intersect(_army).ToArray();
        // A bit better than even, more the further you are ahead, the closer you are to winning the match, and the longer you have fought the same way: then they know what is coming.
        float fair = t.RivalAim / 100; _aim = Math.Clamp((t.RivalAim + t.RivalAimStep * _lead + t.RivalAimWon * m.You + t.RivalAimSame * m.Same) / 100, MathF.Min(.5f, fair), MathF.Max(.95f, fair)); _even = Math.Clamp(.5f + (t.RivalAimStep * _lead + t.RivalAimSame * m.Same * .5f) / 100, .5f, .85f); _same = m.Same; _old = m.Theirs.ToDictionary(x => x.Key, x => x.Value.Clone()); _seen = new(m.Seen); _whim = m.Whim;
    }
    static UnitKind[] Kinds(Scenario s) => s.Squads.Where(q => q.Team == 1).Select(q => q.Kind).Distinct().ToArray();

    /// <param name="tell">Told what they are busy with, from another thread.</param>
    public RivalThought Think(Action<string>? tell = null, CancellationToken stop = default)
    {
        _tell = tell; _stop = stop; var old = _old; var copy = Look(); var beliefs = Beliefs(copy, _seen);
        WarmUp(copy, old); if (_warm) return Seen(copy, beliefs) with { Now = old, Warm = true, Fights = _fights };
        _tell?.Invoke("trying ideas"); var now = new Dictionary<UnitKind, Package>(old); var done = new List<Idea>(); float target = _aim, had = Many(_next, copy, now, 500, 20).Win; int most = _who.Two || _lead >= 2 ? 2 : 1;
        if (_won) return Loosen(copy, beliefs, now, had);
        // New units and new ground can turn things their way without any help. A round not won in the same setting always calls for something.
        if (_fresh && had >= target && Many(_next, copy, old, CheckedFrom, Checks).Win >= target) return Seen(copy, beliefs) with { Now = old, Content = true, Fights = _fights };
        while (done.Count < most && (done.Count == 0 || had < target - .08f)) { if (Find(copy, now, had, target, done) is not { } got) break; now = got.Ideas.Aggregate(now, Apply); had = got.Win; done.AddRange(got.Ideas); if (got.Ideas[0].Over || got.Ideas[0].Stolen) break; }
        var th = Seen(copy, beliefs) with { Now = old };
        // Out of ideas: first your way, and if they fight that way already or it is no better, anything at all, whether they like it or not.
        if (done.Count == 0 && YourWay(copy, old) is { } way) { th.YourWay = true; done.AddRange(way); now = way.Aggregate(now, Apply); }
        if (done.Count == 0) { _any = true; _tell?.Invoke("trying things they can't stand"); if (Find(copy, now, had, target, done) is { } odd) { done.AddRange(odd.Ideas); now = odd.Ideas.Aggregate(now, Apply); } }
        if (done.Count == 0 && _point && LastResort(copy, old) is { } risk) { th.Gamble = true; done.AddRange(risk); now = risk.Aggregate(now, Apply); }
        if (done.Count > 0)
        {
            _tell?.Invoke("making sure it works"); Dictionary<UnitKind, Package> Only(IEnumerable<Idea> l) => l.Aggregate(new Dictionary<UnitKind, Package>(old), Apply);
            var full = Many(_next, copy, now, CheckedFrom, Checks); var bare = Many(_next, copy, old, CheckedFrom, Checks);
            // With two changes, each has to earn its place: without it they must do worse. If one alone would hardly be worth it, the pair stays together.
            if (done.Count > 1 && !th.Gamble) foreach (var i in done.ToList()) { var rest = done.Where(x => x != i).ToList(); if (rest.Count == 0) break; var less = Many(_next, copy, Only(rest), CheckedFrom, Checks); if (full.Win - less.Win >= 2.5f / Checks || less.Win - bare.Win < Worth) continue; done = rest; now = Only(done); full = less; }
            th.With = full.Win * Checks; th.Without = bare.Win * Checks; th.Now = now;
            foreach (var g in done.GroupBy(i => i.Kind))
            {
                if (Different(old[g.Key], now[g.Key])) th.Changes.Add(Told(g.Key, old[g.Key], now[g.Key], g.Any(i => i.Over), g.Any(i => i.Stolen)));
            }
            th.Sobered = !th.YourWay && _whim != null && _whim.All(x => now.TryGetValue(x.Key, out var p) && !Different(x.Value, p));
            // The reason names the first change, so only that one is tested for it.
            th.Reluctant = !th.YourWay && done.Any(i => RivalWords.Diff(old[i.Kind], now[i.Kind]).Added.Any(r => _who.Likes(i.Kind, r) == null)); th.Stolen = done[0].Stolen; if (!th.Sobered && !th.Stolen && !th.Gamble && done.Select(i => i.Kind).Distinct().Count() == 1) { _tell?.Invoke("working out why"); th.Because = Why(copy, beliefs, old, now, done[0].Kind, full.Score - bare.Score); }
            if (th.Changes.Count > 0) Turned(th, copy, beliefs);
        }
        th.Ideas = _ideas; th.Fights = _fights; return th;
    }

    /// <summary>Only the first part of a thought: how they think the player fights. For showing a practice round when they are not about to change anything.</summary>
    public RivalThought Study(CancellationToken stop = default) { _stop = stop; var copy = Look(); return Seen(copy, Beliefs(copy, _seen)) with { Now = _old, Warm = true, Fights = _fights }; }
    RivalThought Seen(Copied copy, List<Belief> beliefs) => new() { Same = _same, Beliefs = beliefs.Select(b => RivalWords.Cap(b.Text) + ".").ToList(), Copy = copy.Packs, Tough = copy.Tough, Open = copy.Open, Of = Checks };
    /// <summary>The player as they see them. Units they have not seen the player use are assumed to run the package everybody starts with.</summary>
    Copied Look()
    {
        var copy = _seen.Count == 0 ? new Copied(new(), false, 1) : Imitate(_seen, _old); foreach (var k in _foes) if (_new.Contains(k) || !copy.Packs.ContainsKey(k)) copy.Packs[k] = Settle(RivalMatch.First(k)); return copy;
    }

    /// <summary>
    /// Tries out units that are new, against the packages everybody starts with, and settles on whatever in their style makes the closest fight,
    /// or makes up for part of your lead. Nobody gets a round for free that way, whatever the units are worth today.
    /// </summary>
    void WarmUp(Copied copy, Dictionary<UnitKind, Package> them)
    {
        foreach (var k in _new)
        {
            _tell?.Invoke($"trying out their {RivalWords.Name(k, One(k))}"); var first = _who.Opening(k); Package Named(Package p) { p.Name = first.Name; return Settle(p); }
            var ways = _who.Fresh(k).Select(p => (P: Named(p.Clone()), Like: .05f)).Concat(Ideas(k, first).Select(i => (P: Named(i.Do(first)), i.Like))).DistinctBy(x => x.P.ToJson()).OrderByDescending(x => x.Like + _r.NextSingle() * .2f).Take(MaxIdeas / 2).Append((P: first, Like: .1f)).ToList();
            const int few = 4, more = 28; Dictionary<UnitKind, Package> With(int i) => new(them) { [k] = ways[i].P }; var a = Rate(ways.Select((_, i) => (copy, With(i))).ToList(), _next, 300, few); float Off(float win, int i) => MathF.Abs(win - _even) - ways[i].Like;
            var near = Enumerable.Range(0, ways.Count).OrderBy(i => Off(a[i].Win, i)).Take(6).ToList(); var b = Rate(near.Select(i => (copy, With(i))).ToList(), _next, 320, more); int best = Enumerable.Range(0, near.Count).MinBy(j => Off((a[near[j]].Win * few + b[j].Win * more) / (few + more), near[j])); them[k] = ways[near[best]].P;
        }
    }

    /// <summary>With the match about to end, standing still is no answer. Of everything that came close, they take what did best in the practice rounds that count, as long as it does no harm there.</summary>
    List<Idea>? LastResort(Copied copy, Dictionary<UnitKind, Package> now)
    {
        _tell?.Invoke("looking for anything at all"); float bare = Many(_next, copy, now, CheckedFrom, Checks).Win; var sets = _close.Where(l => Different(now[l[0].Kind], l.Aggregate(now, Apply)[l[0].Kind])).ToList(); if (sets.Count == 0) return null;
        var got = Rate(sets.Select(l => (copy, l.Aggregate(now, Apply))).ToList(), _next, CheckedFrom, Checks); int best = Enumerable.Range(0, sets.Count).MaxBy(i => got[i].Score + sets[i].Average(x => x.Like)); return got[best].Win >= bare ? sets[best] : null;
    }

    /// <summary>Well ahead and bored: takes up something they enjoy that turns a sure win into about an even fight.</summary>
    RivalThought Loosen(Copied copy, List<Belief> beliefs, Dictionary<UnitKind, Package> now, float had)
    {
        var th = Seen(copy, beliefs) with { Now = now, Bored = true }; const float even = .45f;
        if (had > .6f)
        {
            var ideas = Some(AllIdeas(_met, now).Select(i => new List<Idea> { i }).ToList()).Select(l => l[0]).ToList(); _ideas = ideas.Count; const int few = 4, more = 8; var first = Rate(ideas.Select(i => (copy, Apply(now, i))).ToList(), _next, 500, few); var near = Enumerable.Range(0, ideas.Count).OrderBy(i => MathF.Abs(first[i].Score - .5f) - ideas[i].Like).Take(12).ToList();
            var second = Rate(near.Select(i => (copy, Apply(now, ideas[i]))).ToList(), _next, 520, more); var win = near.Select((i, j) => (I: i, Win: (first[i].Win * few + second[j].Win * more) / (few + more))).ToDictionary(x => x.I, x => x.Win);
            foreach (int i in near.Where(i => win[i] is > .15f and < .75f).OrderBy(i => MathF.Abs(win[i] - even) - ideas[i].Like).Take(3))
            {
                var next = Apply(now, ideas[i]); var with = Many(_next, copy, next, CheckedFrom, Checks); var bare = Many(_next, copy, now, CheckedFrom, Checks); if (bare.Win - with.Win < Worth || with.Win < .15f) continue;
                var k = ideas[i].Kind; th.Changes.Add(Told(k, now[k], next[k])); th.Now = next; th.With = with.Win * Checks; th.Without = bare.Win * Checks; Turned(th, copy, beliefs); break;
            }
        }
        th.Ideas = _ideas; th.Fights = _fights; return th;
    }

    bool One(UnitKind k) => _next.Squads.Where(q => q.Team == 1 && q.Kind == k).Sum(q => q.Count) == 1;
    RivalChange Told(UnitKind k, Package a, Package b, bool over = false, bool stolen = false) { var (gone, added) = RivalWords.Diff(a, b); return new(k, RivalWords.Says(k, a, b, over, stolen, One(k)), gone.Select(RuleText.Describe).ToList(), added.Select(RuleText.Describe).ToList(), RivalWords.Merge(a, b).Select(x => new RivalLine(x.Mark, RuleText.Describe(x.Rule), a.Reflexes.Contains(x.Rule) || b.Reflexes.Contains(x.Rule))).ToList()) { Was = a.Clone() }; }

    // ---------------------------------------------------------------- fights

    readonly Dictionary<string, (float Win, float Score)> _known = new();
    /// <summary>The same question always has the same answer, so it is only worked out once.</summary>
    (float Win, float Score) Many(Scenario s, Copied you, Dictionary<UnitKind, Package> them, int from, int n)
    {
        static string All(Dictionary<UnitKind, Package> d) => string.Join(";", d.OrderBy(x => x.Key).Select(x => x.Key + x.Value.ToJson())); string key = $"{(s == _last ? 0 : 1)} {from} {n} {you.Open} {you.Tough} {All(you.Packs)} | {All(them)}";
        return _known.TryGetValue(key, out var r) ? r : _known[key] = Rate([(you, them)], s, from, n)[0];
    }
    (float Win, float Score)[] Rate(IReadOnlyList<(Copied You, Dictionary<UnitKind, Package> Them)> jobs, Scenario s, int from, int n)
    {
        var got = new (float Win, float Score)[jobs.Count * n];
        Everyone(got.Length, i => { var (you, them) = jobs[i / n]; got[i] = RivalFight.Play(s, _t, you.Packs.GetValueOrDefault, them.GetValueOrDefault, (ulong)(from + i % n), you.Open, you.Tough, null, _stop); });
        return jobs.Select((_, j) => (got.Skip(j * n).Take(n).Average(x => x.Win), got.Skip(j * n).Take(n).Average(x => x.Score))).ToArray();
    }
    void Everyone(int count, Action<int> work) { _fights += count; SideWork.For(count, work, _stop); }

    // ---------------------------------------------------------------- copying the player

    static Rule R(Act a, params Condition[] w) => new(a, w); static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v }; static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    /// <summary>Kinds whose job is an ability, not blows. How a player runs them does not show in shots, so rivals assume the usual.</summary>
    public static bool Special(UnitKind k) => k is UnitKind.Keg or UnitKind.Harpooner or UnitKind.Medic or UnitKind.Jammer or UnitKind.Decoy;
    static bool Melee(UnitKind k) => k is not (UnitKind.Rifle or UnitKind.Lobber);
    static Package Make(IEnumerable<Rule> r, bool dodge = false) { var p = new Package { Name = "You", Attack = r.ToList() }; if (dodge) p.Reflexes.Add(R(Act.Dodge, C(Cond.ShellComing))); return Settle(p); }
    static Package Plain(UnitKind k) => Special(k) ? Settle(Packages.Usual(k, false)) : Make([R(Act.AimNearest), R(k == UnitKind.Lobber ? Act.ShootStraight : Act.Shoot)]);
    /// <summary>Left alone, their units do the same as when attacking.</summary>
    static Package Settle(Package p) => p.Alone(RuleText.Alone.Max);

    float Came(Dictionary<UnitKind, Habit> seen) => _army.Where(seen.ContainsKey).Select(k => seen[k].Came).DefaultIfEmpty(Habit.Unsure).Average();
    Copied Imitate(Dictionary<UnitKind, Habit> seen, Dictionary<UnitKind, Package> theirs)
    {
        _tell?.Invoke("working out what you do"); var packs = new Dictionary<UnitKind, Package>(); foreach (var k in _army) packs[k] = Plain(k); var there = _army.Where(seen.ContainsKey).Select(k => seen[k]).DefaultIfEmpty(new()).ToList(); float aside = there.Average(h => h.Aside);
        // Off to one side they are met there, whether the player went on from it or let them come.
        var open = MathF.Abs(aside) >= Habit.Far ? new RivalOpening(false, MathF.Round(there.Average(h => h.Along)), MathF.Round(aside)) : new RivalOpening(Came(seen) < Habit.Waits);
        foreach (var k in _army.Where(k => !Special(k)).OrderBy(k => k))
        {
            var h = seen.GetValueOrDefault(k) ?? new(); if (h.Shots < 4) continue; bool[] dodges = h.Dodge > .6f ? [true, false] : [false]; var steps = new List<Rule[]> { Array.Empty<Rule>() }; var reload = C(Cond.Reloading); // two steps together: whoever cannot go on forward shuffles apart or gives way, and never stands still, which is what makes a rifle reload fast
            if (h.Back > .12f) foreach (float off in new[] { -1f, -.5f, 0, .5f, 1, 2 }) { var away = V(Act.BackAway, Math.Clamp(MathF.Round((h.BackTo + off) * 2) / 2, 1, 10), reload); steps.Add([away]); if (h.Side > .12f && off is 0 or 1) steps.Add([away, V(Act.Spread, 2, reload)]); }
            if (h.Forward > .12f && !Melee(k)) foreach (float to in new[] { 1.5f, 3 }) { var on = V(Act.Chase, to, reload); steps.Add([on]); steps.Add([on, V(Act.Spread, 2, reload)]); steps.Add([on, V(Act.BackAway, to, reload)]); } if (h.Side > .25f && !Melee(k)) steps.Add([V(Act.Spread, 2, reload)]);
            if (Melee(k) && (h.Side > .12f || h.Back > .12f)) { steps.Add([V(Act.Spread, 2, reload)]); steps.Add([V(Act.Chase, 1.5f, reload), V(Act.Spread, 2, reload)]); } // stepping apart between blows looks like backing away, and like jumping out of the way of shells
            Rule[] ends = k == UnitKind.Lobber ? [R(Act.ShootStraight), R(Act.ShootAhead)] : k == UnitKind.Brawler ? [R(Act.Shoot), R(Act.Surround)] : [R(Act.Shoot)]; var aims = new List<Rule[]> { new[] { R(Act.AimNearest) }, new[] { R(Act.AimWeakest) }, new[] { R(Act.AimWithSquad), R(Act.AimNearest) } }; if (h.Nearest < .7f && h.Weakest < .8f) foreach (var (o, share) in h.Picks) if (share >= Sure) aims.Add([new Rule(Act.AimType) { Type = o }, R(Act.AimNearest)]); // whoever stands in front gets shot first anyway
            // One look at every way of fighting, then two more at the ones that came close.
            var tries = (from st in steps from a in aims from e in ends from d in dodges select Make([.. a, .. st, e], d)).ToList(); var apart = new float[tries.Count];
            void Look(int i, ulong seed) { var eyes = new Spectator(0, _t); var mine = new Dictionary<UnitKind, Package>(packs) { [k] = tries[i] }; RivalFight.Play(_last, _t, mine.GetValueOrDefault, theirs.GetValueOrDefault, seed, open, 1, null, _stop, eyes); var x = eyes.Habits()[k]; apart[i] += Habit.Apart(h, x) + (h.Dodge < 0 || x.Dodge < 0 ? 0 : MathF.Abs(h.Dodge - x.Dodge) * .8f); }
            Everyone(tries.Count, i => Look(i, 0)); var near = Enumerable.Range(0, tries.Count).OrderBy(i => apart[i]).Take(12).ToList(); for (ulong seed = 1; seed <= 2; seed++) Everyone(near.Count, i => Look(near[i], seed)); packs[k] = tries[near.MinBy(i => apart[i])];
        }
        // The player just beat this army, or has just lost to it twice running. A copy that would have done the opposite gets more or less health until it wouldn't.
        var copy = new Copied(packs, open, 1); Copied At(int step) => copy with { Tough = 1 + step * (_won ? -.07f : .15f) }; bool Fits(int step) { float w = Many(_last, At(step), theirs, 300, 16).Win; return _won ? w >= .7f : w <= .4f; }
        if (Fits(0)) return copy; int low = 0, high = _won ? 6 : 10; while (high - low > 1) { int mid = (low + high) / 2; if (Fits(mid)) high = mid; else low = mid; } return At(high);
    }

    static Copied Swap(Copied c, UnitKind k, Func<Rule, bool> drop, Rule? put, bool aim = false)
    {
        var p = c.Packs[k].Clone(); p.Attack.RemoveAll(r => drop(r)); if (put != null) p.Attack.Insert(aim ? 0 : p.Attack.FindLastIndex(r => r.IsAim) + 1, put.Clone()); return c with { Packs = new(c.Packs) { [k] = Settle(p) } };
    }
    static bool Between(Rule r) => !r.IsAim && r.When.Count == 1 && r.When[0].Kind == Cond.Reloading;

    /// <summary>What the copy does and the player was plainly seen doing, each with a version of the copy that does not. Where the copy and what was seen disagree, or it was seen only now and then, they say nothing.</summary>
    List<Belief> Beliefs(Copied copy, Dictionary<UnitKind, Habit> seen)
    {
        var l = new List<Belief>(); string N(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        foreach (var k in _army)
        {
            if (Special(k) || One(k) || seen.GetValueOrDefault(k) is not { Shots: >= 4 } h) continue; // one unit alone is no way of fighting
            var p = copy.Packs[k]; string who = "your " + RuleText.TypeNames(k); var step = p.Attack.Find(Between); var aim = p.Attack[0]; var end = p.Attack[^1];
            void Say(bool sure, About about, string what, string turned, Func<Copied, Copied> without) { if (sure) l.Add(new(about, $"{who} {what}", $"{who} {turned}", without, k)); } string stay = Melee(k) ? "kept at it between blows" : "stood still between shots";
            if (step?.Do == Act.BackAway) Say(h.Back >= .25f && h.Back > h.Forward, About.Step, $"back away until about {N(step.Value)} apart {(Melee(k) ? "between blows" : "between shots")}", stay, c => Swap(c, k, Between, null));
            else if (step?.Do == Act.Chase) Say(h.Forward >= .25f && h.Forward > h.Back, About.Step, $"step forward {(Melee(k) ? "between blows" : "between shots")}", stay, c => Swap(c, k, Between, null));
            else if (step?.Do == Act.Spread) Say(h.Side >= .25f, About.Step, $"shuffle apart {(Melee(k) ? "between blows" : "between shots")}", stay, c => Swap(c, k, Between, null)); else if (!Melee(k)) Say(h.Still >= Sure, About.Step, "stand still between shots", "backed away between shots", c => Swap(c, k, Between, V(Act.BackAway, 4.5f, C(Cond.Reloading))));
            if (aim.Do == Act.AimWeakest) Say(h.Weakest >= Sure && h.Weakest > h.Nearest, About.Aim, "pick on whoever has the least health", "went for whoever is nearest", c => Swap(c, k, r => r.IsAim, R(Act.AimNearest), true)); else if (aim.Do == Act.AimWithSquad) Say(h.Together >= Sure, About.Aim, "all go for the same target", "each went for whoever is nearest", c => Swap(c, k, r => r.Do == Act.AimWithSquad, null));
            else if (aim.Do == Act.AimType) Say(true, About.Aim, $"go for {RuleText.TypeNames(aim.Type)} first", "went for whoever is nearest", c => Swap(c, k, r => r.Do == Act.AimType, null)); else Say(h.Nearest >= Sure, About.Aim, "go for whoever is nearest", "picked on whoever has the least health", c => Swap(c, k, r => r.IsAim, R(Act.AimWeakest), true));
            if (end.Do == Act.ShootAhead) Say(h.Ahead >= Sure, About.Shells, "aim where they expect a dodge", "aimed straight", c => Swap(c, k, r => r.Do == Act.ShootAhead, R(Act.ShootStraight))); else if (end.Do == Act.ShootStraight) Say(h.Ahead is >= 0 and <= Rare, About.Shells, "aim straight", "aimed where they expect a dodge", c => Swap(c, k, r => r.Do == Act.ShootStraight, R(Act.ShootAhead)));
            bool dodges = p.Reflexes.Count > 0; Say(dodges || h.Dodge is >= 0 and <= Rare, About.Dodging, dodges ? "are seldom still there when a shell lands" : "are usually still there when a shell lands", dodges ? "didn't jump out of the way of shells" : "jumped out of the way of shells", c => { var q = c.Packs[k].Clone(); q.Reflexes.Clear(); if (!dodges) q.Reflexes.Add(R(Act.Dodge, C(Cond.ShellComing))); return c with { Packs = new(c.Packs) { [k] = q } }; });
        }
        if (seen.Values.Any(h => h.Shots >= 4)) { if (copy.Open.Aside != 0) l.Add(new(About.Coming, "you go off to one side and fight there", "you met them in the middle", c => c with { Open = default })); else if (copy.Open.Waits) l.Add(new(About.Coming, "you wait for them to come to you", "you came out to meet them", c => c with { Open = false })); else if (Came(seen) > Habit.Comes) l.Add(new(About.Coming, "you come out to meet them", "you waited for them to come to you", c => c with { Open = true })); }
        return l;
    }

    /// <summary>The habit that, once switched off, takes away most of what the change was worth. Less than half is not a reason.</summary>
    string Why(Copied copy, List<Belief> beliefs, Dictionary<UnitKind, Package> old, Dictionary<UnitKind, Package> now, UnitKind changed, float gain)
    {
        if (gain < .08f || beliefs.Count == 0) return ""; const int n = 16; var others = beliefs.Select(b => b.Without(copy)).ToList(); var got = Rate(others.SelectMany(c => new[] { (c, now), (c, old) }).ToList(), _next, CheckedFrom, n);
        // Several habits can pass. Only one that has to do with the change is told, or it would sound made up even when it is true. Coming out or waiting, which changes the whole fight, comes up only when nothing more exact will do.
        var (gone, added) = RivalWords.Diff(old[changed], now[changed]); var rules = added.Count > 0 ? added : gone;
        return beliefs.Select((b, i) => (b, Gain: got[i * 2].Score - got[i * 2 + 1].Score)).Where(x => x.Gain < gain * .5f && rules.Any(r => Answers(r, x.b))).OrderBy(x => x.b.About == About.Coming).ThenBy(x => x.Gain).FirstOrDefault().b?.Text ?? "";
    }
    /// <summary>Plays the change against the player with each habit turned round, and writes down the one that costs it most. That is as good as a hint, and it is meant to be one.</summary>
    void Turned(RivalThought th, Copied copy, List<Belief> beliefs)
    {
        if (beliefs.Count == 0) return; var others = beliefs.Select(b => b.Without(copy)).ToList(); var quick = Rate(others.Select(c => (c, th.Now)).ToList(), _next, CheckedFrom, 12); float least = float.MaxValue; int worst = -1;
        foreach (int i in Enumerable.Range(0, others.Count).OrderBy(i => quick[i].Score).Take(2)) { float win = Many(_next, others[i], th.Now, CheckedFrom, Checks).Win; if (win < least) (least, worst) = (win, i); }
        th.IfWon = least * Checks; if (th.With - th.IfWon < Matters * Checks) return; th.If = beliefs[worst].If; th.IfCopy = others[worst].Packs; th.IfOpen = others[worst].Open;
    }
    /// <summary>Whether a rule is a natural answer to a habit, so that a player would see the point of naming the two together.</summary>
    static bool Answers(Rule r, Belief b)
    {
        // Where their shells go depends on who dodges, and whether they dodge depends on where shells go.
        if (r.Do is Act.ShootAhead or Act.ShootStraight || r.When.Any(c => c.Kind is Cond.EnemyDodgedInARow or Cond.EnemyHeldInARow)) return b.About == About.Dodging;
        if (r.Do is Act.Dodge or Act.Spread || r.When.Any(c => c.Kind is Cond.ShellComing or Cond.EnemyAimedStraightInARow)) return b.About == About.Shells;
        // Going for one kind of unit first has to do with how that kind moves.
        if (r.Do == Act.AimType) return b.About is About.Step or About.Dodging && b.Kind == r.Type;
        // Pulling the hurt ones out, or changing who stands in front, plays on whom the player picks.
        if (r.When.Any(c => c.Kind is Cond.HealthBelow or Cond.HealthAbove or Cond.TargetedBy)) return b.About == About.Aim;
        return b.About == About.Step || (b.About == About.Coming && !r.IsAim);
    }

    // ---------------------------------------------------------------- ideas

    static Dictionary<UnitKind, Package> Apply(Dictionary<UnitKind, Package> d, Idea i) => new(d) { [i.Kind] = i.Do(d[i.Kind]) };

    /// <summary>Every single change they could make now, before any has been tried.</summary>
    public List<RivalChange> Possible() => AllIdeas(_met, _old).Select(i => Told(i.Kind, _old[i.Kind], i.Do(_old[i.Kind]))).ToList();
    List<Idea> AllIdeas(IEnumerable<UnitKind> kinds, Dictionary<UnitKind, Package> now) => kinds.SelectMany(k => Ideas(k, now[k])).Where(i => Different(now[i.Kind], i.Do(now[i.Kind]))).DistinctBy(i => i.Kind + i.Do(now[i.Kind]).ToJson()).ToList();

    (List<Idea> Ideas, float Win)? Find(Copied copy, Dictionary<UnitKind, Package> now, float had, float target, List<Idea> done)
    {
        // Only units the player has already met: a change to something never seen could not be read as one. A second change goes to the same units, so both can be told as one story.
        var kinds = done.Count > 0 ? [done[0].Kind] : _met; var one = AllIdeas(kinds, now).Select(i => new List<Idea> { i }).ToList(); if (_who.Steals && done.Count == 0) one.AddRange(kinds.Select(k => Steal(k, copy, now)).Where(i => i != null).Select(i => new List<Idea> { i! })); if (Best(one, out var close) is { } got) return got; if (done.Count > 0) return null;
        // No single change is enough: build a second one on those that came closest.
        var two = new List<List<Idea>>(); foreach (var i in close) two.AddRange(AllIdeas([i[0].Kind], Apply(now, i[0])).Where(x => Different(now[x.Kind], x.Do(i[0].Do(now[x.Kind])))).Select(x => new List<Idea> { i[0], x }));
        return Best(two, out _) ?? Best(kinds.SelectMany(k => _who.Fresh(k).Select(p => new List<Idea> { new(k, o => { var q = p.Clone(); q.Name = o.Name; q.Note = o.Note; return Settle(q); }, 0, true) })).ToList(), out _);

        (List<Idea>, float)? Best(List<List<Idea>> sets, out List<List<Idea>> closest)
        {
            Dictionary<UnitKind, Package> With(List<Idea> l) => l.Aggregate(now, Apply); sets = Some(sets.Where(l => !_tried.Contains(Key(l))).ToList()); closest = new(); if (sets.Count == 0) return null; _ideas += sets.Count; foreach (var l in sets) _tried.Add(Key(l)); string Key(List<Idea> l) => l[0].Kind + With(l)[l[0].Kind].ToJson(); float Like(List<Idea> l) => l.Average(i => i.Like);
            // Narrowed down in steps: a few fights for every idea, more for those that look promising.
            float[] whim = sets.Select(_ => _r.NextSingle() * .1f).ToArray(), won = new float[sets.Count], score = new float[sets.Count]; int fought = 0; var left = Enumerable.Range(0, sets.Count).ToList();
            foreach (var (take, fights) in new[] { (sets.Count, 2), (20, 4), (8, 12) })
            {
                left = left.OrderByDescending(i => score[i] / Math.Max(1, fought) + Like(sets[i]) + whim[i]).Take(take).ToList(); var got = Rate(left.Select(i => (copy, With(sets[i]))).ToList(), _next, 500 + fought, fights);
                for (int j = 0; j < left.Count; j++) { won[left[j]] += got[j].Win * fights; score[left[j]] += got[j].Score * fights; } fought += fights;
            }
            float Win(int i) => won[i] / fought; closest = left.OrderByDescending(i => score[i]).Take(4).Select(i => sets[i]).ToList(); if (_point) _close.AddRange(closest);
            // Not the strongest idea but the one closest to a fair fight, leaning toward what this rival enjoys. Then it has to prove itself twice, on starts it was not chosen for.
            foreach (int i in left.Where(i => Win(i) >= had + .1f).OrderBy(i => MathF.Abs(Win(i) - target) - Like(sets[i]) - whim[i]).Take(4))
            {
                var next = With(sets[i]); var with = Many(_next, copy, next, 7000, 24); if (with.Win - Many(_next, copy, now, 7000, 24).Win < .1f) continue;
                with = Many(_next, copy, next, CheckedFrom, Checks); if (with.Win - Many(_next, copy, now, CheckedFrom, Checks).Win >= Worth) return (sets[i], with.Win);
            }
            return null;
        }
    }
    /// <summary>Nobody tries everything. What they enjoy always gets a try, and the rest is what happens to come to mind.</summary>
    List<List<Idea>> Some(List<List<Idea>> sets) => sets.Count <= MaxIdeas ? sets : sets.Select(l => (l, Keen: l.Average(i => i.Like) + _r.NextSingle() * .2f)).OrderByDescending(x => x.Keen).Take(MaxIdeas).Select(x => x.l).ToList();
    /// <summary>Doing what the player's own units were seen doing, as far as this rival can stomach it.</summary>
    /// <param name="all">Rules they can't stand too.</param>
    Idea? Steal(UnitKind k, Copied copy, Dictionary<UnitKind, Package> now, bool all = false)
    {
        if (Special(k) || _seen.GetValueOrDefault(k) is not { Shots: >= 4 } || copy.Packs[k] is not { } yours || !Different(now[k], yours) || (!all && yours.Attack.Concat(yours.Reflexes).Any(r => _who.Likes(k, r) == null))) return null;
        return new(k, o => { var q = yours.Clone(); q.Name = o.Name; q.Note = o.Note; return Settle(q); }, .05f, false, true);
    }
    /// <summary>Every unit they have seen you use does what they think yours do. Only if that goes better than what they have.</summary>
    List<Idea>? YourWay(Copied copy, Dictionary<UnitKind, Package> now)
    {
        _tell?.Invoke("trying it your way"); var way = _met.Select(k => Steal(k, copy, now, true)).OfType<Idea>().ToList(); if (way.Count == 0) return null;
        return Many(_next, copy, way.Aggregate(now, Apply), CheckedFrom, Checks).Win - Many(_next, copy, now, CheckedFrom, Checks).Win >= Worth ? way : null;
    }
    static bool Different(Package a, Package b) { var (g, n) = RivalWords.Diff(a, b); return g.Count + n.Count > 0; }

    /// <summary>Every change this rival might make to one kind of unit: each is one step a person could follow.</summary>
    List<Idea> Ideas(UnitKind k, Package now)
    {
        var l = new List<Idea>(); bool melee = Melee(k), lob = k == UnitKind.Lobber; var foes = _foes; bool shells = foes.Contains(UnitKind.Lobber); var reload = C(Cond.Reloading);
        void Add(Rule? r, Func<Package, Package> f) { float like = 0; if (r != null) { if (_who.Likes(k, r) is { } x) like = x; else if (!_any) return; } l.Add(new(k, p => Settle(f(p.Clone())), like)); }
        void Reflex(Rule r) => Add(r, p => { p.Reflexes.RemoveAll(x => x.Do == r.Do); p.Reflexes.Add(r.Clone()); return p; });
        // Whom to go for.
        void Aim(Rule r) => Add(r, p => { p.Attack.RemoveAll(x => x.IsAim); p.Attack.Insert(0, r.Clone()); if (r.Do is Act.AimWithSquad or Act.AimType or Act.AimFinishable or Act.AimFarthest) p.Attack.Insert(1, R(Act.AimNearest)); return p; });
        if (Special(k)) { Unusual(); return l; }
        Aim(R(Act.AimNearest)); Aim(R(Act.AimWeakest)); Aim(R(Act.AimWithSquad)); Aim(R(Act.AimFinishable)); if (foes.Length > 1) { Aim(R(Act.AimMostDangerous)); foreach (var o in foes) Aim(new Rule(Act.AimType) { Type = o }); } if (!melee) Aim(R(Act.AimFarthest));
        // What to do between shots.
        void Step(Rule? r) => Add(r, p => { p.Attack.RemoveAll(x => !x.IsAim && x.When.Count > 0 && x.When[0].Kind == Cond.Reloading); if (r != null) p.Attack.Insert(p.Attack.Count - 1, r.Clone()); return p; });
        Step(null); foreach (float d in melee ? [2f, 3] : lob ? [4f, 6, 8] : new[] { 2f, 3, 4, 5, 6, 7 }) Step(V(Act.BackAway, d, reload)); if (!melee) foreach (float d in new[] { 1f, 2.5f, 4 }) Step(V(Act.Chase, d, reload)); if (k == UnitKind.Rifle) foreach (float d in new[] { 3f, 5 }) { Step(V(Act.BackAway, d, reload, C(Cond.TargetComingAtMe))); Step(V(Act.BackAway, d, reload, C(Cond.Chance, 50))); }
        // How to finish.
        void End(Rule r) => Add(r, p => { p.Attack[^1] = r.Clone(); return p; }); if (lob) { End(R(Act.ShootStraight)); End(R(Act.ShootAhead)); } else End(R(Act.Shoot)); if (k == UnitKind.Brawler) End(R(Act.Surround));
        // Special cases, tried before the rest.
        void Case(Rule r) => Add(r, p =>
        {
            int same = p.Attack.FindIndex(x => x.Do == r.Do && x.When.Count == r.When.Count && x.When.Zip(r.When).All(z => z.First.Kind == z.Second.Kind && z.First.Type == z.Second.Type)); if (same >= 0) { p.Attack[same] = r.Clone(); return p; }
            var special = p.Attack.Where(x => !x.IsAim && x.When.Count > 0 && x.When[0].Kind != Cond.Reloading).ToList(); if (special.Count >= MaxSpecial) p.Attack.Remove(special[^1]); p.Attack.Insert(p.Attack.FindLastIndex(x => x.IsAim) + 1, r.Clone()); return p;
        });
        foreach (float h in new[] { 30f, 50 }) { Case(V(Act.BackAway, 7, C(Cond.HealthBelow, h))); Case(R(Act.BackToSquad, C(Cond.HealthBelow, h))); }
        foreach (float h in new[] { 40f, 60 }) Case(V(Act.Chase, 0, C(Cond.TargetHealthBelow, h))); foreach (float d in new[] { 4f, 6, 8 }) { Case(R(Act.HoldStill, C(Cond.NoEnemyWithin, d))); Case(R(Act.Regroup, C(Cond.NoEnemyWithin, d))); }
        Case(V(Act.BackAway, 7, C(Cond.TheyOutnumber, 1.5f, null, 9))); Case(V(Act.Chase, 1, C(Cond.WeOutnumber, 1.3f, null, 9))); Case(R(Act.BackToSquad, C(Cond.FewerAlliesThan, 3, null, 4))); foreach (float s in new[] { 4f, 8 }) Case(V(Act.Chase, 1, C(Cond.FightingFor, s)));
        if (!lob) Case(R(Act.Flank, C(Cond.TargetWithin, 4))); if (!lob && foes.Contains(UnitKind.Shieldbearer)) Case(R(Act.Flank, C(Cond.TargetIs, 0, UnitKind.Shieldbearer)));
        foreach (var o in foes.Where(o => Melee(o) && !melee)) foreach (float d in new[] { 2f, 3.5f }) Case(V(Act.BackAway, d + 2, C(Cond.EnemyWithin, d, o)));
        if (shells) { Case(V(Act.Spread, 1.5f, C(Cond.EnemyWithin, 11, UnitKind.Lobber))); Case(V(Act.Chase, 1, C(Cond.TargetIs, 0, UnitKind.Lobber))); }
        if (lob) { Case(R(Act.ShootAhead, C(Cond.EnemyDodgedInARow, 1))); Case(R(Act.ShootAhead, C(Cond.Chance, 50))); Case(R(Act.ShootStraight, C(Cond.EnemyHeldInARow, 1))); }
        if (foes.Contains(UnitKind.Harpooner)) Reflex(R(Act.Sidestep, C(Cond.HookComing)));
        if (foes.Contains(UnitKind.Keg)) { Case(V(Act.Spread, 1.75f, C(Cond.EnemyWithin, 8, UnitKind.Keg))); if (!melee) foreach (float d in new[] { 3f, 5 }) Case(V(Act.BackAway, d + 2, C(Cond.EnemyWithin, d, UnitKind.Keg))); }
        if (shells) { Reflex(R(Act.Dodge, C(Cond.ShellComing))); Reflex(R(Act.Dodge, C(Cond.ShellComing), C(Cond.EnemyAimedStraightInARow, 1))); Reflex(R(Act.Dodge, C(Cond.ShellComing), C(Cond.Chance, 50))); } if (now.Reflexes.Count > 0) Add(null, p => { p.Reflexes.Clear(); return p; });
        // Dropping a special case that has outlived its use.
        foreach (var r in now.Attack.Where(x => !x.IsAim && x.When.Count > 0 && x.When[0].Kind != Cond.Reloading).Select(RuleText.Describe)) Add(null, p => { p.Attack.RemoveAll(x => RuleText.Describe(x) == r); return p; });
        return l;

        void Unusual()
        {
            if (k == UnitKind.Medic)
            {
                void Mend(params Rule[] order) => Add(order[0], p => { p.Attack.RemoveAll(x => x.Do is Act.MendWorst or Act.MendNearest or Act.MendSame or Act.MendType); p.Attack.InsertRange(Math.Max(0, p.Attack.Count - 1), order.Select(r => r.Clone())); return p; });
                Mend(R(Act.MendWorst)); Mend(R(Act.MendNearest)); foreach (float h in new[] { 70f, 85 }) Mend(R(Act.MendWorst, C(Cond.MendingAbove, h)), R(Act.MendSame), R(Act.MendWorst)); foreach (var o in foes.Where(o => o != k)) Mend(new Rule(Act.MendType) { Type = o }, R(Act.MendWorst));
                foreach (float d in new[] { 1.5f, 3 }) { Case(V(Act.BackAway, d + 2, C(Cond.EnemyWithin, d))); Case(R(Act.BackToSquad, C(Cond.EnemyWithin, d))); } return;
            }
            Aim(R(Act.AimNearest)); Aim(R(Act.AimWeakest)); Aim(R(Act.AimMostDangerous)); foreach (var o in foes) Aim(new Rule(Act.AimType) { Type = o });
            if (k == UnitKind.Keg) { Aim(R(Act.AimCrowd)); foreach (float n in new[] { 2f, 3, 4 }) Case(R(Act.LightFuse, C(Cond.EnemiesSeen, n, null, 1.5f))); Case(V(Act.Spread, 1.75f, C(Cond.NoEnemyWithin, 4))); foreach (float d in new[] { 5f, 8 }) Case(R(Act.HoldStill, C(Cond.NoEnemyWithin, d))); }
            if (k == UnitKind.Harpooner)
            {
                void Hook(Act a, float beyond) => Add(R(a), p => { p.Attack.RemoveAll(x => x.Do is Act.ThrowHook or Act.ThrowHookAhead); p.Attack.Insert(p.Attack.FindLastIndex(x => x.IsAim) + 1, R(a, C(Cond.AbilityReady), C(Cond.TargetClear), C(Cond.TargetBeyond, beyond))); return p; });
                foreach (float b in new[] { 2f, 4 }) { Hook(Act.ThrowHook, b); Hook(Act.ThrowHookAhead, b); } foreach (float d in new[] { 3f, 5 }) Case(V(Act.BackAway, d, C(Cond.Reloading)));
            }
        }
    }
}
