namespace Macrocraft.Sim;

/// <summary>One change to one package, with the rules that went and came as the game words them.</summary>
/// <param name="Package">The whole package in its new order, with what went left in place: -1 gone, 0 as before, 1 new.</param>
public sealed record RivalChange(UnitKind Kind, string Says, List<string> Gone, List<string> Added, List<RivalLine> Package);
public sealed record RivalLine(int Mark, string Text);

/// <summary>What a rival made of the round they just lost.</summary>
public sealed class RivalThought
{
    /// <summary>Empty when nothing they tried was any better.</summary>
    public List<RivalChange> Changes { get; set; } = new(); public Dictionary<UnitKind, Package> Now { get; set; } = new();
    /// <summary>What they think the player does, right or wrong.</summary>
    public List<string> Beliefs { get; set; } = new();
    /// <summary>The habit the change depends on, or empty if switching off any one of them made no difference.</summary>
    public string Because { get; set; } = "";
    /// <summary>They were winning too easily, so this change makes them weaker on purpose.</summary>
    public bool Bored { get; set; }
    /// <summary>The change only takes back the last thing they did out of boredom.</summary>
    public bool Sobered { get; set; }
    /// <summary>Practice rounds won with the change and without it, each out of <see cref="Of"/>. Level rounds count as half.</summary>
    public float With { get; set; } public float Without { get; set; } public int Of { get; set; } public int Ideas { get; set; } public int Fights { get; set; }
    /// <summary>The packages stood in for the player's, for anyone who wants to see how good the copy is.</summary>
    public Dictionary<UnitKind, Package> Copy { get; set; } = new(); public float Tough { get; set; } = 1; public bool Waits { get; set; }
    public string Says => Changes.Count == 0 ? "" : (Bored ? $"They got bored of winning, so {Changes[0].Says}" : Sobered ? $"They've had their fun, so {Changes[0].Says}" : Because == "" ? RivalWords.Cap(Changes[0].Says) : $"They noticed {Because}, so {Changes[0].Says}") + "." + string.Concat(Changes.Skip(1).Select(c => " Also, " + c.Says + "."));
}

/// <summary>
/// How a rival thinks after losing: copy the player from what was seen, try readable changes against the copy, check that the one chosen
/// really helps, and find out which habit it depends on. A fixed number of fights, so the same round always leads to the same thought.
/// </summary>
public sealed class RivalMind
{
    public const int Checks = 40; const int MaxSpecial = 4;

    readonly RivalPerson _who; readonly Scenario _last, _next; readonly Tuning _t; readonly Random _r; readonly int _lead; readonly bool _won; int _fights, _ideas; Action<string>? _tell; CancellationToken _stop;
    readonly UnitKind[] _army, _foes; readonly Dictionary<UnitKind, Package> _old; readonly Dictionary<UnitKind, Habit> _seen; readonly Dictionary<UnitKind, Package>? _whim;
    sealed record Copied(Dictionary<UnitKind, Package> Packs, bool Waits, float Tough);
    sealed record Belief(About About, string Text, Func<Copied, Copied> Without); enum About { Step, Aim, Shells, Coming }
    sealed record Idea(UnitKind Kind, Func<Package, Package> Do, float Like, bool Over = false);

    /// <summary>Takes down everything needed from the match, so the thinking can go on beside it. What they saw of the player is all they get to know.</summary>
    public RivalMind(RivalMatch m, Tuning t)
    {
        int round = m.Played - 1; _who = m.Person; _last = m.ScenarioAt(round); _next = m.ScenarioAt(round + 1); _t = t; _lead = m.You - m.Them; _won = m.Rounds[round].Winner == 1; _r = new(m.Seed * 7919 + round * 31);
        _army = Kinds(_last); _foes = Kinds(_next); _old = m.Theirs.ToDictionary(x => x.Key, x => x.Value.Clone()); _seen = new(m.Seen); _whim = m.Whim;
    }
    static UnitKind[] Kinds(Scenario s) => s.Squads.Where(q => q.Team == 1).Select(q => q.Kind).Distinct().ToArray();

    /// <param name="tell">Told what they are busy with, from another thread.</param>
    public RivalThought Think(Action<string>? tell = null, CancellationToken stop = default)
    {
        _tell = tell; _stop = stop; var old = _old; var copy = Imitate(_seen, old); var beliefs = Beliefs(copy, _seen);
        // Units they have not seen the player use are assumed to do the obvious thing.
        foreach (var k in _foes) copy.Packs.TryAdd(k, Plain(k));
        _tell?.Invoke("trying ideas"); var now = new Dictionary<UnitKind, Package>(old); var done = new List<Idea>(); float target = Math.Clamp(.58f + .07f * _lead, .5f, .85f), had = Many(_next, copy, now, 500, 20).Win; int most = _who.Two || _lead >= 2 ? 2 : 1;
        if (_won) return Loosen(copy, beliefs, now, had);
        while (done.Count < most && (done.Count == 0 || had < target - .08f)) { if (Find(copy, now, had, target, done) is not { } got) break; now = got.Ideas.Aggregate(now, Apply); had = got.Win; done.AddRange(got.Ideas); if (got.Ideas[0].Over) break; }
        var th = new RivalThought { Beliefs = beliefs.Select(b => RivalWords.Cap(b.Text) + ".").ToList(), Now = old, Copy = copy.Packs, Tough = copy.Tough, Waits = copy.Waits, Of = Checks };
        if (done.Count > 0)
        {
            _tell?.Invoke("making sure it works"); Dictionary<UnitKind, Package> Only(IEnumerable<Idea> l) => l.Aggregate(new Dictionary<UnitKind, Package>(old), Apply);
            var full = Many(_next, copy, now, 9000, Checks);
            // With two changes, each has to earn its place: without it they must do worse.
            if (done.Count > 1) foreach (var i in done.ToList()) { var rest = done.Where(x => x != i).ToList(); if (rest.Count == 0) break; var less = Many(_next, copy, Only(rest), 9000, Checks); if (full.Win - less.Win >= 2.5f / Checks) continue; done = rest; now = Only(done); full = less; }
            var bare = Many(_next, copy, old, 9000, Checks); th.With = full.Win * Checks; th.Without = bare.Win * Checks; th.Now = now;
            foreach (var g in done.GroupBy(i => i.Kind))
            {
                if (Different(old[g.Key], now[g.Key])) th.Changes.Add(Told(g.Key, old[g.Key], now[g.Key], g.Any(i => i.Over)));
            }
            th.Sobered = _whim != null && _whim.All(x => now.TryGetValue(x.Key, out var p) && !Different(x.Value, p));
            // The reason names the first change, so only that one is tested for it.
            if (!th.Sobered && done.Select(i => i.Kind).Distinct().Count() == 1) { _tell?.Invoke("working out why"); th.Because = Why(copy, beliefs, old, now, done[0].Kind, full.Score - bare.Score); }
        }
        th.Ideas = _ideas; th.Fights = _fights; return th;
    }

    /// <summary>Well ahead and bored: takes up something they enjoy that turns a sure win into about an even fight.</summary>
    RivalThought Loosen(Copied copy, List<Belief> beliefs, Dictionary<UnitKind, Package> now, float had)
    {
        var th = new RivalThought { Beliefs = beliefs.Select(b => RivalWords.Cap(b.Text) + ".").ToList(), Now = now, Copy = copy.Packs, Tough = copy.Tough, Waits = copy.Waits, Of = Checks, Bored = true }; const float even = .45f;
        if (had > .6f)
        {
            var ideas = AllIdeas(_foes, now); _ideas = ideas.Count; var got = Rate(ideas.Select(i => (copy, Apply(now, i))).ToList(), _next, 500, 10);
            foreach (int i in Enumerable.Range(0, ideas.Count).Where(i => got[i].Win is > .15f and < .75f).OrderBy(i => MathF.Abs(got[i].Win - even) - ideas[i].Like).Take(3))
            {
                var next = Apply(now, ideas[i]); var with = Many(_next, copy, next, 9000, Checks); var bare = Many(_next, copy, now, 9000, Checks); if (bare.Win - with.Win < 4f / Checks || with.Win < .15f) continue;
                var k = ideas[i].Kind; th.Changes.Add(Told(k, now[k], next[k])); th.Now = next; th.With = with.Win * Checks; th.Without = bare.Win * Checks; break;
            }
        }
        th.Ideas = _ideas; th.Fights = _fights; return th;
    }

    static RivalChange Told(UnitKind k, Package a, Package b, bool over = false) { var (gone, added) = RivalWords.Diff(a, b); return new(k, RivalWords.Says(k, a, b, over), gone.Select(RuleText.Describe).ToList(), added.Select(RuleText.Describe).ToList(), RivalWords.Merge(a, b).Select(x => new RivalLine(x.Mark, RuleText.Describe(x.Rule))).ToList()); }

    // ---------------------------------------------------------------- fights

    (float Win, float Score) Many(Scenario s, Copied you, Dictionary<UnitKind, Package> them, int from, int n) { var r = Rate([(you, them)], s, from, n); return r[0]; }
    (float Win, float Score)[] Rate(IReadOnlyList<(Copied You, Dictionary<UnitKind, Package> Them)> jobs, Scenario s, int from, int n)
    {
        var got = new (float Win, float Score)[jobs.Count * n];
        Everyone(got.Length, i => { var (you, them) = jobs[i / n]; got[i] = RivalFight.Play(s, _t, you.Packs.GetValueOrDefault, them.GetValueOrDefault, (ulong)(from + i % n), you.Waits, you.Tough, null, _stop); });
        return jobs.Select((_, j) => (got.Skip(j * n).Take(n).Average(x => x.Win), got.Skip(j * n).Take(n).Average(x => x.Score))).ToArray();
    }
    void Everyone(int count, Action<int> work) { _fights += count; SideWork.For(count, work, _stop); }

    // ---------------------------------------------------------------- copying the player

    static Rule R(Act a, params Condition[] w) => new(a, w); static Rule V(Act a, float v, params Condition[] w) => new(a, w) { Value = v }; static Condition C(Cond k, float v = 0, UnitKind? t = null, float w = 0) => new(k, v, t, w);
    static bool Melee(UnitKind k) => k is not (UnitKind.Rifle or UnitKind.Lobber);
    static Package Make(IEnumerable<Rule> r, bool dodge = false) { var p = new Package { Name = "You", Attack = r.ToList() }; if (dodge) p.Reflexes.Add(R(Act.Dodge, C(Cond.ShellComing))); return Settle(p); }
    static Package Plain(UnitKind k) => Make([R(Act.AimNearest), R(k == UnitKind.Lobber ? Act.ShootStraight : Act.Shoot)]);
    /// <summary>Left alone, their units do the same as when attacking.</summary>
    static Package Settle(Package p) { p.LeftAlone = p.Attack.Select(r => r.Clone()).ToList(); return p; }

    Copied Imitate(Dictionary<UnitKind, Habit> seen, Dictionary<UnitKind, Package> theirs)
    {
        _tell?.Invoke("working out what you do"); var packs = new Dictionary<UnitKind, Package>(); foreach (var k in _army) packs[k] = Plain(k); bool waits = seen.Values.Any(h => h.Came < .2f);
        foreach (var k in _army.OrderBy(k => k))
        {
            var h = seen.GetValueOrDefault(k) ?? new(); if (h.Shots < 4) continue; bool dodge = h.Dodge > .6f; var steps = new List<Rule?> { null };
            if (h.Back > .12f) foreach (float off in new[] { -1f, -.5f, 0, .5f, 1, 2 }) steps.Add(V(Act.BackAway, Math.Clamp(MathF.Round((h.BackTo + off) * 2) / 2, 1, 10), C(Cond.Reloading)));
            if (h.Forward > .12f && !Melee(k)) { steps.Add(V(Act.Chase, 1.5f, C(Cond.Reloading))); steps.Add(V(Act.Chase, 3, C(Cond.Reloading))); }
            Rule[] ends = k == UnitKind.Lobber ? [R(Act.ShootStraight), R(Act.ShootAhead)] : k == UnitKind.Brawler ? [R(Act.Shoot), R(Act.Surround)] : [R(Act.Shoot)]; Rule[][] aims = [[R(Act.AimNearest)], [R(Act.AimWeakest)], [R(Act.AimWithSquad), R(Act.AimNearest)]];
            var tries = (from st in steps from a in aims from e in ends select Make([.. a, .. st == null ? Array.Empty<Rule>() : [st], e], dodge)).ToList(); var off2 = new float[tries.Count * 2];
            Everyone(off2.Length, i => { var rec = new Recording(); var mine = new Dictionary<UnitKind, Package>(packs) { [k] = tries[i / 2] }; RivalFight.Play(_last, _t, mine.GetValueOrDefault, theirs.GetValueOrDefault, (ulong)(i % 2), waits, 1, rec, _stop); off2[i] = Habit.Apart(h, RivalEyes.Habits(RivalEyes.Watch(rec), 0, _t)[k]); });
            packs[k] = tries[Enumerable.Range(0, tries.Count).MinBy(i => off2[i * 2] + off2[i * 2 + 1])];
        }
        // The player just beat this army. A copy that would have lost to it is not doing the player justice.
        var copy = new Copied(packs, waits, 1); while (!_won && copy.Tough < 1.95f && Many(_last, copy, theirs, 300, 16).Win > .4f) copy = copy with { Tough = copy.Tough + .15f }; return copy;
    }

    static Copied Swap(Copied c, UnitKind k, Func<Rule, bool> drop, Rule? put, bool aim = false)
    {
        var p = c.Packs[k].Clone(); p.Attack.RemoveAll(r => drop(r)); if (put != null) p.Attack.Insert(aim ? 0 : p.Attack.FindLastIndex(r => r.IsAim) + 1, put.Clone()); return c with { Packs = new(c.Packs) { [k] = Settle(p) } };
    }
    static bool Between(Rule r) => !r.IsAim && r.When.Count == 1 && r.When[0].Kind == Cond.Reloading;

    /// <summary>What the copy does that the player was seen doing, each with a version of the copy that does not.</summary>
    List<Belief> Beliefs(Copied copy, Dictionary<UnitKind, Habit> seen)
    {
        var l = new List<Belief>(); string N(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        foreach (var k in _army)
        {
            if (seen.GetValueOrDefault(k) is not { Shots: >= 4 } h) continue; var p = copy.Packs[k]; string who = "your " + RuleText.TypeNames(k); var step = p.Attack.Find(Between); var end = p.Attack[^1];
            if (step?.Do == Act.BackAway) l.Add(new(About.Step, $"{who} back away until about {N(step.Value)} apart {(Melee(k) ? "between blows" : "between shots")}", c => Swap(c, k, Between, null)));
            else if (step?.Do == Act.Chase) l.Add(new(About.Step, $"{who} step forward between shots", c => Swap(c, k, Between, null)));
            else if (!Melee(k)) l.Add(new(About.Step, $"{who} stand still between shots", c => Swap(c, k, Between, V(Act.BackAway, 4.5f, C(Cond.Reloading)))));
            if (h.Nearest >= 0) l.Add(p.Attack[0].Do switch
            {
                Act.AimWeakest => new(About.Aim, $"{who} pick on whoever has the least health", c => Swap(c, k, r => r.IsAim, R(Act.AimNearest), true)), Act.AimWithSquad => new(About.Aim, $"{who} all go for the same target", c => Swap(c, k, r => r.Do == Act.AimWithSquad, null)),
                _ => new(About.Aim, $"{who} go for whoever is nearest", c => Swap(c, k, r => r.IsAim, R(Act.AimWeakest), true)),
            });
            if (end.Do == Act.Surround) l.Add(new(About.Step, $"{who} spread around their target", c => Swap(c, k, r => r.Do == Act.Surround, R(Act.Shoot))));
            if (end.Do == Act.ShootAhead) l.Add(new(About.Shells, $"{who} aim where they expect a dodge", c => Swap(c, k, r => r.Do == Act.ShootAhead, R(Act.ShootStraight)))); else if (end.Do == Act.ShootStraight && h.Ahead >= 0) l.Add(new(About.Shells, $"{who} aim straight", c => Swap(c, k, r => r.Do == Act.ShootStraight, R(Act.ShootAhead))));
            if (h.Dodge >= 0) { bool d = p.Reflexes.Count > 0; l.Add(new(About.Shells, d ? $"{who} jump away from shells" : $"{who} rarely dodge a shell", c => { var q = c.Packs[k].Clone(); q.Reflexes.Clear(); if (!d) q.Reflexes.Add(R(Act.Dodge, C(Cond.ShellComing))); return c with { Packs = new(c.Packs) { [k] = q } }; })); }
        }
        if (seen.Values.FirstOrDefault(h => h.Shots >= 4) is { } any) { if (copy.Waits) l.Add(new(About.Coming, "you wait for them to come to you", c => c with { Waits = false })); else if (any.Came > .35f) l.Add(new(About.Coming, "you come out to meet them", c => c with { Waits = true })); }
        return l;
    }

    /// <summary>The habit that, once switched off, takes away most of what the change was worth. Less than half is not a reason.</summary>
    string Why(Copied copy, List<Belief> beliefs, Dictionary<UnitKind, Package> old, Dictionary<UnitKind, Package> now, UnitKind changed, float gain)
    {
        if (gain < .08f || beliefs.Count == 0) return ""; const int n = 24; var others = beliefs.Select(b => b.Without(copy)).ToList(); var got = Rate(others.SelectMany(c => new[] { (c, now), (c, old) }).ToList(), _next, 9000, n);
        // Several habits can pass. The one that has to do with the change is told first, and coming out or waiting, which changes the whole fight, only when nothing more exact will do.
        var (gone, added) = RivalWords.Diff(old[changed], now[changed]); var about = gone.Concat(added).SelectMany(Answers).ToHashSet();
        return beliefs.Select((b, i) => (b, Gain: got[i * 2].Score - got[i * 2 + 1].Score)).Where(x => x.Gain < gain * .5f).OrderBy(x => x.b.About == About.Coming).ThenByDescending(x => about.Contains(x.b.About)).ThenBy(x => x.Gain).FirstOrDefault().b?.Text ?? "";
    }
    /// <summary>The sort of habit a rule is a natural answer to.</summary>
    static IEnumerable<About> Answers(Rule r)
    {
        if (r.Do is Act.Dodge or Act.ShootAhead or Act.ShootStraight or Act.Spread || r.When.Any(c => c.Kind is Cond.ShellComing or Cond.EnemyDodgedInARow or Cond.EnemyHeldInARow)) yield return About.Shells;
        // Pulling the hurt ones out, or changing who stands in front, plays on whom the player picks.
        if (r.When.Any(c => c.Kind is Cond.HealthBelow or Cond.HealthAbove or Cond.TargetedBy)) yield return About.Aim; else if (r.Do is Act.BackAway or Act.Chase or Act.HoldStill or Act.Flank or Act.Surround or Act.Regroup or Act.BackToSquad) yield return About.Step;
    }

    // ---------------------------------------------------------------- ideas

    static Dictionary<UnitKind, Package> Apply(Dictionary<UnitKind, Package> d, Idea i) => new(d) { [i.Kind] = i.Do(d[i.Kind]) };

    List<Idea> AllIdeas(IEnumerable<UnitKind> kinds, Dictionary<UnitKind, Package> now) => kinds.SelectMany(k => Ideas(k, now[k])).Where(i => Different(now[i.Kind], i.Do(now[i.Kind]))).DistinctBy(i => i.Kind + i.Do(now[i.Kind]).ToJson()).ToList();

    (List<Idea> Ideas, float Win)? Find(Copied copy, Dictionary<UnitKind, Package> now, float had, float target, List<Idea> done)
    {
        // A second change goes to the same units, so both can be told as one story.
        var kinds = done.Count > 0 ? [done[0].Kind] : _foes; var one = AllIdeas(kinds, now).Select(i => new List<Idea> { i }).ToList(); if (Best(one, out var close) is { } got) return got; if (done.Count > 0) return null;
        // No single change is enough: build a second one on those that came closest.
        var two = new List<List<Idea>>(); foreach (var i in close) two.AddRange(AllIdeas([i[0].Kind], Apply(now, i[0])).Where(x => Different(now[x.Kind], x.Do(i[0].Do(now[x.Kind])))).Select(x => new List<Idea> { i[0], x }));
        return Best(two, out _) ?? Best(kinds.SelectMany(k => _who.Fresh(k).Select(p => new List<Idea> { new(k, o => { var q = p.Clone(); q.Name = o.Name; q.Note = o.Note; return Settle(q); }, 0, true) })).ToList(), out _);

        (List<Idea>, float)? Best(List<List<Idea>> sets, out List<List<Idea>> closest)
        {
            closest = new(); if (sets.Count == 0) return null; _ideas += sets.Count; Dictionary<UnitKind, Package> With(List<Idea> l) => l.Aggregate(now, Apply); float Like(List<Idea> l) => l.Average(i => i.Like);
            float[] whim = sets.Select(_ => _r.NextSingle() * .1f).ToArray(); var first = Rate(sets.Select(i => (copy, With(i))).ToList(), _next, 500, 5); closest = Enumerable.Range(0, sets.Count).OrderByDescending(i => first[i].Score).Take(4).Select(i => sets[i]).ToList();
            var top = Enumerable.Range(0, sets.Count).OrderByDescending(i => first[i].Score + Like(sets[i]) + whim[i]).Take(12).ToList(); var second = Rate(top.Select(i => (copy, With(sets[i]))).ToList(), _next, 520, 15);
            float Win(int j) => (first[top[j]].Win * 5 + second[j].Win * 15) / 20;
            // Not the strongest idea but the one closest to a fair fight, leaning toward what this rival enjoys. Then it has to prove itself twice, on starts it was not chosen for.
            foreach (int j in Enumerable.Range(0, top.Count).Where(j => Win(j) >= had + .1f).OrderBy(j => MathF.Abs(Win(j) - target) - Like(sets[top[j]]) - whim[top[j]]).Take(4))
            {
                var next = With(sets[top[j]]); var with = Many(_next, copy, next, 7000, Checks); var without = Many(_next, copy, now, 7000, Checks); if (with.Win - without.Win < 4f / Checks) continue;
                if (Many(_next, copy, next, 9000, Checks).Win - Many(_next, copy, now, 9000, Checks).Win >= 3f / Checks) return (sets[top[j]], with.Win);
            }
            return null;
        }
    }
    static bool Different(Package a, Package b) { var (g, n) = RivalWords.Diff(a, b); return g.Count + n.Count > 0; }

    /// <summary>Every change this rival might make to one kind of unit: each is one step a person could follow.</summary>
    IEnumerable<Idea> Ideas(UnitKind k, Package now)
    {
        var l = new List<Idea>(); bool melee = Melee(k), lob = k == UnitKind.Lobber; var foes = _foes; bool shells = foes.Contains(UnitKind.Lobber); var reload = C(Cond.Reloading);
        void Add(Rule? r, Func<Package, Package> f) { float like = 0; if (r != null) { if (_who.Likes(k, r) is not { } x) return; like = x; } l.Add(new(k, p => Settle(f(p.Clone())), like)); }
        // Whom to go for.
        void Aim(Rule r) => Add(r, p => { p.Attack.RemoveAll(x => x.IsAim); p.Attack.Insert(0, r.Clone()); if (r.Do is Act.AimWithSquad or Act.AimType or Act.AimFinishable or Act.AimFarthest) p.Attack.Insert(1, R(Act.AimNearest)); return p; });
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
        Case(V(Act.BackAway, 7, C(Cond.TheyOutnumber, 1.5f))); Case(V(Act.Chase, 1, C(Cond.WeOutnumber, 1.3f))); Case(R(Act.BackToSquad, C(Cond.FewerAlliesThan, 3, null, 4))); foreach (float s in new[] { 4f, 8 }) Case(V(Act.Chase, 1, C(Cond.FightingFor, s)));
        if (!lob) Case(R(Act.Flank, C(Cond.TargetWithin, 4))); if (!lob && foes.Contains(UnitKind.Shieldbearer)) Case(R(Act.Flank, C(Cond.TargetIs, 0, UnitKind.Shieldbearer)));
        foreach (var o in foes.Where(o => Melee(o) && !melee)) foreach (float d in new[] { 2f, 3.5f }) Case(V(Act.BackAway, d + 2, C(Cond.EnemyWithin, d, o)));
        if (shells) { Case(V(Act.Spread, 1.5f, C(Cond.EnemyWithin, 11, UnitKind.Lobber))); Case(V(Act.Chase, 1, C(Cond.TargetIs, 0, UnitKind.Lobber))); }
        if (lob) { Case(R(Act.ShootAhead, C(Cond.EnemyDodgedInARow, 1))); Case(R(Act.ShootAhead, C(Cond.Chance, 50))); Case(R(Act.ShootStraight, C(Cond.EnemyHeldInARow, 1))); }
        if (shells) { void Reflex(Rule r) => Add(r, p => { p.Reflexes.Clear(); p.Reflexes.Add(r.Clone()); return p; }); Reflex(R(Act.Dodge, C(Cond.ShellComing))); Reflex(R(Act.Dodge, C(Cond.ShellComing), C(Cond.EnemyAimedStraightInARow, 1))); Reflex(R(Act.Dodge, C(Cond.ShellComing), C(Cond.Chance, 50))); if (now.Reflexes.Count > 0) Add(null, p => { p.Reflexes.Clear(); return p; }); }
        // Dropping a special case that has outlived its use.
        foreach (var r in now.Attack.Where(x => !x.IsAim && x.When.Count > 0 && x.When[0].Kind != Cond.Reloading).Select(RuleText.Describe)) Add(null, p => { p.Attack.RemoveAll(x => RuleText.Describe(x) == r); return p; });
        return l;
    }
}
